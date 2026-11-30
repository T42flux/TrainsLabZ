namespace TrainzLab.Engine;

/// <summary>vehicle+0x22c: the object flags word. The decoded deferred-owner retire helper
/// (0x51fadc over the world+0xcc0 set) sets bit 30 once the element ages past 16 frames; the
/// coupler break endpoint's "Vehicle"/"Decoupled" rule skips the message only when both sides
/// carry bit 30, and NativeManagerSplit.Services.ObjectFlags reads the same word.</summary>
public sealed class NativeVehicleObjectFlags
{
    public uint Value { get; private set; }

    public Action<uint> Receiver => value => Value=value;

    public uint SetBits(uint bits) => Value|=bits;

    /// <summary>Clear bits (the port releases the deferral bit 0 and retire bit 30 when the
    /// native object destructor would have destroyed the whole flags word).</summary>
    public uint ClearBits(uint bits) => Value&=~bits;

    public bool Has(uint bit) => (Value&bit)!=0;
}
