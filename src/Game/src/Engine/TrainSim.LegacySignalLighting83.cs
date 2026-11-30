namespace TrainzLab.Engine;

public sealed partial class TrainSim
{
    internal NativeLegacySignalLighting83? LegacySignalLighting83 {get;private set;}

    internal bool NativeSignalPermissionReady83=>_worldPermission.Active==0||_worldPermission.Unrestricted!=0;

    internal void BindLegacySignalLighting83(IReadOnlyList<NativeSignalScheduleOwner> schedules)
    {
        if(LegacySignalLighting83 is not null)
            throw new InvalidOperationException("Legacy signal lighting is already bound to a native world.");
        LegacySignalLighting83=new(schedules,_worldPermission);
    }

    internal void ClearLegacySignalLighting83()=>LegacySignalLighting83=null;
}
