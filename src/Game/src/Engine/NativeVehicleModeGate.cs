namespace TrainzLab.Engine;

/// <summary>vehicle +0xb5d: the byte that, together with manager mode == 2, selects
/// FirstPost's mode-2 helper (native 0x545b30).
///
/// The captured cars read 0 and the captured managers are in mode 1, so the branch is not
/// taken in normal captured play. The store owns the byte and its receiver (the manager
/// control owner writes it); when the branch would be taken the chain names the unbound
/// helper rather than calling an empty callback.</summary>
public sealed class NativeVehicleModeGate
{
    /// <summary>vehicle +0xb5d.</summary>
    public byte Value { get; private set; }

    public Action<byte> Receiver => value => Value = value;

    public bool Read() => Value != 0;
}
