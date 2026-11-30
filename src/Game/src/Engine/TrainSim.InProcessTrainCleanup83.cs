namespace TrainzLab.Engine;

public sealed partial class TrainSim
{
    private Action<uint>? inProcessTrainCleanup83;
    internal void BindInProcessTrainCleanup83(Action<uint>? receiver)=>inProcessTrainCleanup83=receiver;
    internal void UnbindInProcessTrainCleanup98(Action<uint> receiver)
    {
        if(inProcessTrainCleanup83!=receiver)return;
        inProcessTrainCleanup83=null;
        DirectScriptTargetsOwned83=false;
    }
    private void InvokeInProcessTrainCleanup83(uint manager)
    {
        // Run-to-return at the original synchronous Train/Cleanup point,
        // before DriverView's Deleted post. Interpreter worlds retain their
        // existing receiver ownership; this is the direct C# script owner.
        if(!DirectScriptTargetsOwned83)return;
        (inProcessTrainCleanup83??throw new InvalidOperationException(
            "The direct Train/Cleanup source receiver is not bound."))(manager);
    }
    // DeleteTrain571b08 sends the same Cleanup after5467f0 has deferred every
    // member, while the original member container is still retained. This is
    // distinct from the empty changed-manager schedule's Cleanup.
    internal bool IsInProcessWholeManagerRelease119(uint identity)
    {
        if(_worldPermission.Active!=0)
            throw new NotSupportedException("Remote Train/Cleanup permit reference destruction requires its actual peer owner.");
        var manager=ResolveNativePriorityManager(identity);var members=manager.Members;
        return members.Count>0&&members.All(car=>car.SourceGeometry?.Motion.MotionBlockerWord>=1&&
            _deferredVehicles.TryGetValue(car,out var retained)&&ReferenceEquals(retained.Owner,car)&&
            ReferenceEquals(ManagerOfCar(car),manager.Key));
    }
    internal void ValidateInProcessTrainCleanup83(uint manager)
    {
        if(_worldPermission.Active!=0)
            throw new NotSupportedException("Remote Train/Cleanup permit reference destruction requires its actual peer owner.");
        if(ResolveNativePriorityManager(manager).Members.Count!=0)
            throw new InvalidDataException("Retired direct schedule still has physical members on its old manager.");
    }
}
