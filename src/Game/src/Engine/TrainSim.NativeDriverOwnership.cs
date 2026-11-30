namespace TrainzLab.Engine;

public sealed partial class TrainSim
{
    private NativeDriverOwnership? nativeDriverOwnership;
    private uint? nativeDriverOwnershipObservedFrame;
    public bool HasSourceDriverOwnership=>nativeDriverOwnership is not null;

    internal void InitializeNativeDriverOwnership(bool fresh,NativeDriverOwnership.State? restored)
    {
        nativeDriverOwnership=restored is not null?NativeDriverOwnership.Restore(restored):fresh?new(){ScriptActorsAdmitted=true}:null;
        nativeDriverOwnershipObservedFrame=null;
        if(nativeDriverOwnership is null)return;
        nativeDriverOwnership.ReferenceChanged=NativeDriverReferenceChanged;
        foreach(var driver in NativeDrivers.Drivers.Where(d=>d.SourceVmOwned))
            RegisterNativeLocalDriver(driver);
    }
    private static uint DriverManagerIdentity(object manager)=>manager switch
    {Train train=>train.NativeIdentity,NativeManagerClone clone=>clone.ManagerIdentity,
        _=>throw new ArgumentException("Driver owner requires an actual native Train manager.",nameof(manager))};
    private void RegisterNativeDriverManager(object manager)
    {
        nativeDriverOwnership?.RegisterManager(DriverManagerIdentity(manager),
            manager is not NativeManagerClone clone||clone.WorldLink.WorldList is not null);
    }
    private void ValidateNativeDriverManagerRetirement(object manager)
    {
        if(nativeDriverOwnership is not {} ownership)return;
        ownership.SynchronizeClient(_worldPermission.Active,_worldPermission.Unrestricted);
        nativeDriverOwnershipObservedFrame=null;
        SynchronizeNativeDriverLocations();
        ownership.ValidateManagerRetirement(DriverManagerIdentity(manager));
    }
    private void RetireNativeDriverManager(object manager)
        =>nativeDriverOwnership?.RetireManager(DriverManagerIdentity(manager));
    internal void RegisterNativeLocalDriver(DriverAssignment driver)
    {
        if(!driver.SourceVmOwned)return;
        if(nativeDriverOwnership is not {} ownership)return;
        // Original World.AddDriverCharacter admits driver+70 to world+814
        // through779488 before list registration842598. That admission
        // registers the embedded script endpoint, independently of list IDs.
        if(ownership.ScriptActorsAdmitted&&driver.NativeScriptIdentity is null)
            driver.NativeScriptIdentity=(IdentityPool??throw new InvalidOperationException("Source script-group admission requires the live identity allocator.")).Allocate();
        ownership.RegisterLocalDriver(driver.IdentityKey,driver.NativeScriptIdentity);
        nativeDriverOwnershipObservedFrame=null;
    }
    internal void RemoveNativeLocalDriver(DriverAssignment driver)
    {nativeDriverOwnership?.RemoveDriver(driver.IdentityKey);nativeDriverOwnershipObservedFrame=null;}
    internal void NativeDriverLocationsChanged()
    {nativeDriverOwnershipObservedFrame=null;SynchronizeNativeDriverLocations();}
    private void SynchronizeNativeDriverLocations()
    {
        if(nativeDriverOwnership is not {} ownership)return;
        uint frame=_frameCount?.Value??0;
        if(nativeDriverOwnershipObservedFrame==frame)return;
        foreach(var train in Trains.Where(t=>t.NativeIdentity!=0))RegisterNativeDriverManager(train);
        foreach(var clone in _activeCloneManagers)RegisterNativeDriverManager(clone);
        foreach(var driver in NativeDrivers.Drivers.Where(d=>d.SourceVmOwned))
        {
            RegisterNativeLocalDriver(driver);
            uint managerId=0;bool primary=false;
            if(driver.VehicleKey is {} key)
            {
                var car=Trains.SelectMany(t=>t.Vehicles).Concat(_activeCloneManagers.SelectMany(c=>c.Members))
                    .FirstOrDefault(c=>c.SourceKey==key);
                // Source585fb0 only appends manager driver lists for locomotive
                // classification40000; the partition uses the separate+2cc.
                if(car?.Spec.Powered==true&&ManagerOfCar(car) is {} manager)
                {
                    if(car.Spec.OriginalDccDisabledByte is not byte disabled)
                        throw new InvalidDataException("Source driver location has no original+2cc specification byte.");
                    RegisterNativeDriverManager(manager);managerId=DriverManagerIdentity(manager);primary=(disabled^1)!=0;
                }
            }
            ownership.MoveDriver(driver.IdentityKey,managerId,primary);
        }
        nativeDriverOwnershipObservedFrame=frame;
    }
    /// <summary>Actual per-manager registered local-client reference. Legacy
    /// saves without its optional context retain their historical absent slot.</summary>
    public NativeScriptOwnerReference DriverOwnerFor(object manager)
    {
        if(nativeDriverOwnership is not {} ownership)return _driverOwner;
        ownership.SynchronizeClient(_worldPermission.Active,_worldPermission.Unrestricted);
        RegisterNativeDriverManager(manager);SynchronizeNativeDriverLocations();
        return ownership.Reference(DriverManagerIdentity(manager));
    }
    private NativeManagerDeferredSlot SourceDriverDeferred(object manager,NativeManagerDeferredSlot legacy)
    {
        if(nativeDriverOwnership is not {} ownership)return legacy;
        RegisterNativeDriverManager(manager);return ownership.Deferred(DriverManagerIdentity(manager));
    }
    private bool SourceDriverDeferredReady(object manager)
    {
        if(nativeDriverOwnership is not {} ownership)return _driverOwner.ExpiredAdmission()!=0;
        ownership.SynchronizeClient(_worldPermission.Active,_worldPermission.Unrestricted);
        RegisterNativeDriverManager(manager);return ownership.Ready(DriverManagerIdentity(manager));
    }
    private void ApplySourceDriverDeferred(object manager,NativeManagerDeferredSlot? legacy,string name)
    {
        if(nativeDriverOwnership is not {} ownership){ApplyDeferred(legacy,name);return;}
        ownership.SynchronizeClient(_worldPermission.Active,_worldPermission.Unrestricted);
        RegisterNativeDriverManager(manager);SynchronizeNativeDriverLocations();
        uint id=DriverManagerIdentity(manager);ownership.PrepareDeferred(id);ownership.Deferred(id).Run();
    }
    internal NativeDriverOwnership.State? CaptureNativeDriverOwnership()
    {SynchronizeNativeDriverLocations();return nativeDriverOwnership?.Capture();}
    private void NativeDriverReferenceChanged(uint identity,uint previous,uint current)
    {
        object manager=Trains.FirstOrDefault(t=>t.NativeIdentity==identity) as object??
            _activeCloneManagers.FirstOrDefault(c=>c.ManagerIdentity==identity)??
            throw new InvalidDataException("Changed source driver reference has no actual manager.");
        var state=manager switch{Train train=>train.Physics.EngineControls.Graph.State,
            NativeManagerClone clone=>clone.State,_=>throw new InvalidDataException("Unknown driver manager owner.")};
        global::TrainzLab.Engine.NativeDriverReferenceChanged.Apply(state,previous!=0,current!=0,
            nativeDriverOwnership!.Ready(identity),nativeDriverOwnership.FirstPrimaryDriver(identity),null);
    }
}
