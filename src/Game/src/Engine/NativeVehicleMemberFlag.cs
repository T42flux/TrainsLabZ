namespace TrainzLab.Engine;

/// <summary>The member-flag store at vehicle +0xac0.
///
/// The decoded member-flag publication (native 0x56a388) walks the manager's +0x1d0 member
/// list and calls a GOT-resolved receiver with (member, flag). That receiver was resolved by
/// reading the captured image's own GOT slot (the function is native 0x51d7a0):
///
/// <code>
/// void FUN_0052d7a0(int vehicle, byte flag) { *(byte *)(vehicle + 0xac0) = flag; }
/// </code>
///
/// So the chain's per-member MemberFlagReceiver is the car's +0xac0 byte store - not a
/// script callback. The publication compares the manager byte (+0x190) before publishing,
/// and the receiver stores the (already byte-truncated) value; this class owns the field and
/// its receiver.</summary>
public sealed class NativeVehicleMemberFlag
{
    /// <summary>The +0xac0 member flag as last published to this car.</summary>
    public byte Flag { get; private set; }

    /// <summary>The receiver 0x56a388 calls for this member: store the published byte.</summary>
    public Action<byte> Receiver => value => Flag = value;

    /// <summary>Read the current store.</summary>
    public byte Read() => Flag;
}
