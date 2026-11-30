namespace TrainzLab.Engine;

/// <summary>BridgeSpec height admission from 0x5d8ee0. The original loader sets
/// the positive/negative byte without clearing the other byte; constructor
/// state and the later resource producer remain explicit owner inputs.</summary>
public readonly record struct NativeBridgeProjectionFlags(byte Positive, byte Negative)
{
    public NativeBridgeProjectionFlags ApplyHeight(float height) => height > 0
        ? this with { Positive = 1 } : height < 0 ? this with { Negative = 1 } : this;

    /// <summary>0x60b360 bridge child attachment sets composite bit 1 and
    /// replaces bit 2 with the current asset's positive/negative admission.</summary>
    public byte AttachKnot(byte flags)
    {
        byte admission = Negative != 0 ? (byte)1 : Positive;
        return (byte)((flags | 2) & ~4 | ((admission & 1) << 2));
    }
}
