namespace TrainzLab.Engine;

/// <summary>Vehicle wrapper slots +0x48/+0x4c (0x51e698/0x51e6d0).
/// Manager +0x1d4 counts powered members; +0x1ec is the stopped notification
/// flag. Neither is the driver's control mode or movement-freeze +0x1f4.
/// RawManagerMode/QueryMode retain their historical API names for existing
/// replay tools. Dynamic membership/notification lifecycles remain owners.</summary>
public readonly record struct NativeDccGradeOwner(bool HasControls,
    bool HasManager, int RawManagerMode, byte RawManagerHold)
{
    public int QueryPoweredCount() => HasControls && HasManager ? RawManagerMode : 0;
    public int QueryMode() => QueryPoweredCount();
    public byte QueryHold() => HasControls && HasManager ? RawManagerHold : (byte)0;
}
