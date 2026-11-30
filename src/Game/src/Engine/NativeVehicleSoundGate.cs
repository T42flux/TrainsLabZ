namespace TrainzLab.Engine;

/// <summary>member +0xb5f: the gate for the speed-sound helper (native 0x5299e8).
/// SecondPost calls the helper only when this byte is 0; it is 0 on all 81 captured cars, so
/// the captured session always enters the helper (with a null voice path).</summary>
public sealed class NativeVehicleSoundGate
{
    public byte Value { get; private set; }
    public Action<byte> Receiver => value => Value = value;
    public bool SuppressesHelper => Value != 0;
}
