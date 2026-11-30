namespace TrainzLab.Engine;

/// <summary>Admitted manager refresh at 0x580390..0x580424. It occurs after
/// that world's vehicle commits. Reset only the two enable bytes; distances
/// and speed stores persist unless a subsequent query replaces them. Manager
/// admission, object classification and traversal are separate owners.</summary>
public static class NativeMovementLimitRefresh
{
    public static void Refresh(IEnumerable<NativeMovementLimits> members,Action<bool> scan)
    {
        foreach(var limits in members){limits.RearEnabled=false;limits.FrontEnabled=false;}
        scan(true);
        scan(false);
    }
}
