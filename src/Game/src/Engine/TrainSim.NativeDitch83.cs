namespace TrainzLab.Engine;

public sealed partial class TrainSim
{
    /// <summary>Original manager56a238 permission wrapper and56a1d0 byte
    /// publication to the current member container. No synthetic message or
    /// throttle/ownership change accompanies a ditch-light toggle.</summary>
    public bool SetNativeDitchLights83(TrainVehicle car,bool enabled)
    {
        if(!TryCurrentQuickDriveVehicle(car.SourceKey,out var current,out _)||!ReferenceEquals(car,current))return false;
        var owner=ManagerOfCar(car);
        IReadOnlyList<TrainVehicle> members;NativeManagerState state;
        if(owner is NativeManagerClone clone){members=clone.Members;state=clone.State;}
        else if(owner is Train train&&ManagerMembership is{}membership&&membership.Owners.TryGetValue(train,out var roster))
        {members=roster.Members.Ordered;state=train.Physics.EngineControls.Graph.State;}
        else return false;
        if(members.Any(member=>{var permission=VehiclePermission(member);return permission.Active&&!permission.Authorised;}))return false;
        byte flag=(byte)(enabled?1:0);
        if(state.DitchFlag==flag)return true;
        state.DitchFlag=flag;
        foreach(var member in members)member.DitchFlashing=enabled;
        return true;
    }
}
