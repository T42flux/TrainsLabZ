namespace TrainzLab.Engine;

/// <summary>The decoded manager clone (native 0x56e0e8), the split's linchpin producer.
///
/// The clone is a full live-manager object: a fresh manager identity, its own
/// manager graph state copied from the parent in the measured order (the 13 scalar fields,
/// the 13-word Current and Target follow-up position records and the +0x1e8 word), then the
/// recorded seeds: empty member list/declared count, membership serial Next(), WorldList slot
/// -1 with no world link, mode 1 and control type 1 (from world+0xbc5/+0xbc4), PostPending 1,
/// +0x2c0 0, and the parent's class marker (+0x208, a class byte with thresholds
/// (0,63,128,191) mapping groups 9/17/1) so the split-off manager stays in the parent group.
/// The DriverView creation notify fires once (the original passes the listener and 600/500 to
/// the driver-view vtable slot).
/// </summary>
public sealed class NativeManagerClone
{
    public required Train Source { get; init; }
    /// <summary>The clone manager identity bound into member links on the rebind.</summary>
    public required uint ManagerIdentity { get; init; }
    public required NativeManagerState State { get; init; }
    public required string Name { get; init; }
    /// <summary>+0x208 class marker copied from the parent.</summary>
    public required byte ClassMarker { get; init; }
    /// <summary>+0x18c (the 13-field copy order's first word after the byte).</summary>
    public uint Word18c { get; init; }
    /// <summary>+0x190/+0x191/+0x192 copied bytes.</summary>
    public required (byte A,byte B,byte C) Flags190 { get; init; }
    /// <summary>+0x1e8 copied word.</summary>
    public uint Word1e8 { get; init; }
    /// <summary>The 3-word +0x14 record copy.</summary>
    public required uint[] Record14 { get; init; }
    /// <summary>manager+0xc/+0x10 world-list link (slot -1 until published).</summary>
    public NativeManagerWorldListLink WorldLink { get; } = new();
    public int WorldListSlot => WorldLink.Slot;
    /// <summary>Membership change serial (Next()).</summary>
    public required int MembershipSerial { get; init; }
    /// <summary>manager+0xd8 mode seed (from world+0xbc5 = 1).</summary>
    public uint Mode { get; init; } = 1;
    /// <summary>manager+0x1b4 control type seed (from world+0xbc4 = 1).</summary>
    public uint ControlType { get; init; } = 1;
    /// <summary>manager+0x2c0 seed.</summary>
    public uint Word2c0 { get; init; }
    /// <summary>manager+0x1f5 seed.</summary>
    public byte PostPending { get; init; } = 1;
    /// <summary>destination+0x14: the publication node the rebind parent store targets.</summary>
    public NativeManagerPublicationNode PublicationOwner { get; } = new();
    /// <summary>The copied 13-word Current position record (manager+0xf0).</summary>
    public NativeConsistFollowup.Position CurrentRecord { get; } = new();
    /// <summary>The copied 13-word Target position record (manager+0x124).</summary>
    public NativeConsistFollowup.Position TargetRecord { get; } = new();
    /// <summary>The empty member list the transfer populates.</summary>
    public List<TrainVehicle> Members { get; } = [];
    public int DeclaredMemberCount => 0;
    /// <summary>DriverView creation notify count (listener/camera constants 600/500 decoded).</summary>
    public int DriverViewNotifies { get; private set; }
    public void NotifyDriverViewCreated() => DriverViewNotifies++;
    /// <summary>Set by the world+0x814 deferred-split flush (0x75d7f4): the clone is now a
    /// manager in the world's active order.</summary>
    public bool Activated { get; private set; }
    public void Activate() => Activated=true;
    /// <summary>Frames the clone manager has been stepped in the world's active order.</summary>
    public int Steps { get; private set; }
    public void Step() => Steps++;

    /// <summary>How many of the measured copy fields were captured by the factory.</summary>
    public const int CopiedFieldCount = 40;
}
