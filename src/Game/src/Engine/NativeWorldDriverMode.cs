namespace TrainzLab.Engine;

/// <summary>The world-level driver-mode flag at world +0xbc5.
///
/// The manager main phase computes its desired mode from
/// `*(byte *)(*(int *)(manager + 0x1bc) + 0xbc5)`, and the captured managers' `+0x1bc` is
/// the world object itself: all 14 captured managers point at the same world and its +0xbc5
/// byte is 0. So the chain's per-manager DriverMode owner is a byte on the world, not on the
/// consist - one flag shared by every manager.
///
/// The store owns the byte and its receiver; the application's driver/control owner writes
/// it (the captured session has it 0). The composition reads it for every manager, which is
/// why the flag is a single owner on the world rather than a per-manager callback.</summary>
public sealed class NativeWorldDriverMode
{
    /// <summary>The world +0xbc5 driver-mode byte.</summary>
    public byte Mode { get; private set; }

    /// <summary>The receiver for the owning control/driver service.</summary>
    public Action<byte> Receiver => value => Mode = value;

    /// <summary>Read the current flag (the chain's Manager.DriverMode surface).</summary>
    public byte Read() => Mode;
}
