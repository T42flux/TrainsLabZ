namespace TrainzLab.Engine;

/// <summary>The first post callback's gated +0x8f4 publication (native 0x557a14).
///
/// Decoded exactly, with the branch direction verified against the capture:
///
///  * gate == 0  -> every cache's value becomes uRam00557e60, which reads as **0.0**;
///  * gate != 0  -> every cache's value becomes **1.0** (0x3f800000) and vehicle+0xb1c is
///    stored with a table constant;
///  * when the accumulate byte (vehicle+0x8f0) is set, each cache's accumulator adds the
///    head cache's current value; otherwise the accumulator is set to that value directly and
///    the dirty byte is set.
///
/// The captured cars hold 0.0 values with the dirty bit set and +0xb1c = 0 - exactly the
/// gate==0 branch - and their lists hold 2 or 4 caches with the accumulate byte set. The
/// cache list itself is owned by the consuming sound-side service; this owner publishes into
/// whatever caches it is given and never invents a count.</summary>
public sealed class NativeVehicleFlagPublication
{
    public sealed class Cache
    {
        /// <summary>cache[0]: the published value.</summary>
        public float Value { get; set; }
        /// <summary>cache[1]: the accumulator.</summary>
        public float Accumulator { get; set; }
        /// <summary>cache[2]: the dirty byte.</summary>
        public byte Dirty { get; set; }
    }

    /// <summary>vehicle+0x8f0: accumulator mode byte (1 on every captured car).</summary>
    public byte AccumulatorFlag { get; set; }

    /// <summary>vehicle+0xb1c: the mode constant stored only by the gate!=0 branch.</summary>
    public int ModeConstant { get; private set; }
    public bool InTunnel { get; private set; }

    public List<Cache> Caches { get; } = new();

    /// <summary>The decoded publication. Returns the value written to the caches.</summary>
    public float Publish(bool gateZero, int modeConstant)
    {
        InTunnel = !gateZero;
        float value = gateZero ? 0f : 1f;
        foreach (Cache cache in Caches)
        {
            cache.Value = value;
            float head = Caches.Count > 0 ? Caches[0].Value : value;
            if (AccumulatorFlag != 0)
                cache.Accumulator += head;
            else
            {
                cache.Accumulator = head;
                cache.Dirty = 1;
            }
        }
        if (!gateZero) ModeConstant = modeConstant;
        return value;
    }
}
