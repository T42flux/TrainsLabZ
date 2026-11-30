namespace TrainzLab.Engine;

/// <summary>The decoded audio-receiver enable helper (native 0x288718).
///
/// The receiver object's enable byte is +0x64: if the requested value equals the stored one
/// the helper returns without any other effect. Otherwise it stores the value and either
/// (enabled != 0) calls the receiver's enable hook (native 0x2883a8) or (enabled == 0) walks
/// the timed-value node list at +0x28: every node's value at +0 is set to 0.0; when the
/// wrapper byte at +0x1c+8 is nonzero the node's accumulator at +4 becomes accumulator +
/// wrapper value, otherwise the accumulator is set to the wrapper value and the node's dirty
/// byte at +8 becomes 1; the list is followed through +0x10.
///
/// The receiver slot (member+0xbc8) is null on all 81 captured cars, so the helper is dormant
/// in the capture; the owner is real so a script/window-supplied receiver can be attached.
/// </summary>
public sealed class NativeAudioReceiver
{
    public sealed class TimedValue
    {
        public float Value;   // +0
        public float Accum;   // +4
        public byte Dirty;    // +8
        public TimedValue? Next; // +0x10
    }

    /// <summary>+0x64: the stored enable byte.</summary>
    public byte Enabled { get; private set; }

    /// <summary>The wrapper the disable path reads: byte at +0x1c+8 (accumulate flag) and the
    /// pointer at +0x1c+0xc whose first float is the wrapper value.</summary>
    public bool WrapperAccumulates { get; set; }
    public float WrapperValue { get; set; }

    /// <summary>+0x28 timed-value list head.</summary>
    public TimedValue? TimedHead { get; set; }

    /// <summary>The native enable hook (0x2883a8) call count for verification.</summary>
    public int EnableCalls { get; private set; }
    public Action? OnEnable { get; set; }

    /// <summary>Decoded 0x288718(receiver, enabled).</summary>
    public void SetEnabled(byte enabled)
    {
        if(Enabled==enabled)return;
        Enabled=enabled;
        if(enabled!=0)
        {
            EnableCalls++;
            OnEnable?.Invoke();
            return;
        }
        for(var node=TimedHead;node is not null;node=node.Next)
        {
            node.Value=0f;
            if(WrapperAccumulates)
                node.Accum+=WrapperValue;
            else
            {
                node.Accum=WrapperValue;
                node.Dirty=1;
            }
        }
    }
}
