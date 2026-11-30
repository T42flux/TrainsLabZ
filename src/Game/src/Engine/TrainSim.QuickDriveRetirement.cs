namespace TrainzLab.Engine;

public sealed partial class TrainSim
{
    private Func<IReadOnlyList<TrainVehicle>,NativeQuickDriveAdmissionStep>? _prepareQuickDriveRetirement;
    private readonly List<NativeManagerClone> _quickDriveRetiredClones=[];
    public IReadOnlyList<NativeManagerClone> QuickDriveRetainedCloneTombstones=>_quickDriveRetiredClones;
    public bool IsQuickDriveRetiredClone(NativeManagerClone clone)=>_quickDriveRetiredClones.Contains(clone);

    public void BindQuickDriveRetirement(Func<IReadOnlyList<TrainVehicle>,NativeQuickDriveAdmissionStep> prepare)
    {
        ArgumentNullException.ThrowIfNull(prepare);
        if(_prepareQuickDriveRetirement is not null)throw new InvalidOperationException("Retain the QuickDrive retirement publication owner.");
        _prepareQuickDriveRetirement=prepare;
    }

    /// <summary>Restore a released clone's retained identity/member container,
    /// without dispatching Cleanup again or admitting it to the frame schedule.</summary>
    internal void RestoreQuickDriveRetiredClone(NativeManagerClone clone)
    {
        if(clone.Members.Any(c=>c.SourceGeometry?.Motion.MotionBlockerWord is not >=1))
            throw new InvalidDataException("A released clone contains a live movement owner.");
        if(!_quickDriveRetiredClones.Contains(clone))_quickDriveRetiredClones.Add(clone);
        _retiredCloneManagers.Add(clone);_activeCloneManagers.Remove(clone);
        _deferredSplitClones.Remove(clone);
        RefreshFollowupMaps();
    }

    private IReadOnlyList<TrainVehicle> QuickDriveManagerMembers(object manager)=>manager switch
    {
        Train train when ManagerMembership is not null&&ManagerMembership.Owners.TryGetValue(train,out var owner)=>owner.Members.Ordered,
        NativeManagerClone clone=>clone.Members,
        _=>throw new InvalidDataException("No current native manager member owner for QuickDrive deletion."),
    };

    /// <summary>ConsistDataHandler.DeleteLastConsist: delete every CURRENT
    /// manager containing an initially created car, then the original manager.
    /// World.DeleteTrain's wrapper0x414af4 checks permission0x1419c0 with
    /// context0/allow1, then calls0x571b08(manager,1,0). Coupled foreign cars
    /// belong to that current manager and follow the same source operation.</summary>
    public bool TryDeleteQuickDrivePlacement(IReadOnlyList<TrainVehicle> initialCars,
        Train originalManager,out string reason)
    {
        reason="";
        try
        {
            if(NativeWorld is null||NativeWorldRefusal is not null||ManagerMembership is null||LiveVehicleContacts is null)
                throw new InvalidOperationException("QuickDrive deletion requires the installed native normal-session owners.");
            if(_worldPermission.Active!=0&&_worldPermission.Unrestricted==0)
                throw new InvalidOperationException("The native world permission owner denied DeleteTrain.");
            if(initialCars.Count==0||initialCars.Distinct().Count()!=initialCars.Count||
                initialCars.Any(c=>!_quickDriveOrigins.ContainsKey(c))||!Trains.Contains(originalManager))
                throw new InvalidDataException("QuickDrive deletion has no original created-car identities.");
            var managers=new List<object>();
            foreach(var car in initialCars)
            {
                if(car.SourceGeometry?.Motion.MotionBlockerWord is >=1)continue;
                var manager=ManagerOfCar(car)??throw new InvalidDataException("Created car lost its native current manager.");
                if(!managers.Contains(manager))managers.Add(manager);
            }
            if(!originalManager.Consumed&&!managers.Contains(originalManager))managers.Add(originalManager);
            return TryReleaseQuickDriveManagers(managers,out reason);
        }
        catch(Exception exception)when(exception is InvalidDataException or InvalidOperationException or NotSupportedException)
        {reason=exception.Message;return false;}
    }

    private bool TryReleaseQuickDriveManagers(IReadOnlyList<object> managers,out string reason)
    {
        reason="";
        NativeQuickDriveAdmissionStep? publication=null;
        bool publishing=false;
        try
        {
            if(NativeWorld is null||NativeWorldRefusal is not null||ManagerMembership is null||LiveVehicleContacts is null)
                throw new InvalidOperationException("DeleteTrain requires the installed native normal-session owners.");
            if(_worldPermission.Active!=0&&_worldPermission.Unrestricted==0)
                throw new InvalidOperationException("The native world permission owner denied DeleteTrain.");
            var cars=managers.SelectMany(QuickDriveManagerMembers).Distinct().ToArray();
            if(cars.Length==0)return true;
            // All owning endpoints are checked before scene publication or the
            // first native receiver. The scene callback commits first so a
            // rejected/throwing publication cannot half-release a manager.
            foreach(var manager in managers)
            {
                foreach(var car in QuickDriveManagerMembers(manager))ValidateDeferredMember(car);
                if(manager is Train train&&!_emptySteps.ContainsKey(train)||
                    manager is NativeManagerClone clone&&!_cloneEmptySteps.ContainsKey(clone))
                    throw new InvalidDataException("DeleteTrain has no actual manager Cleanup endpoint.");
            }
            publication=_prepareQuickDriveRetirement?.Invoke(cars);
            if(publication is not null){publishing=true;publication.Commit();}
            foreach(var manager in managers)
            {
                if(manager is Train train)NativeWorld.ReleaseQuickDriveManager(train);
                else ReleaseQuickDriveClone((NativeManagerClone)manager);
            }
            LiveVehicleContacts.RetireQuickDriveVehicles(cars);
            foreach(var registry in _managerRegistries.Values.Distinct())
                foreach(var car in cars)NativeSourceRegistryFactory.RetireVehicle(registry,car.SourceKey);
            RetireSignalQueryCoordinates83(cars);
            MembershipGeneration++;
            return true;
        }
        catch(Exception exception)when(exception is InvalidDataException or InvalidOperationException or NotSupportedException)
        {
            if(publishing)publication!.Rollback();
            reason=exception.Message;return false;
        }
    }

    private void ReleaseQuickDriveClone(NativeManagerClone clone)
    {
        var members=clone.Members.ToArray();
        foreach(var car in members)_releasingMembers.Add(car);
        try{foreach(var car in members)AddDeferredVehicle(car);}
        finally{foreach(var car in members)_releasingMembers.Remove(car);}
        _cloneEmptySteps[clone].SendCleanup();
        _managerReleaseCleanupMessages++;_managerReleases++;
        _lastReleasedMemberIdentities=members.Select(c=>c.NativeIdentity).ToArray();
        _managerReleaseEvents.Add(new NativeManagerReleaseEvent
        {
            Manager=clone.Source,ManagerIdentity=clone.ManagerIdentity,
            Members=members.Select(c=>c.SourceKey).ToArray(),CleanupMessages=1,
        });
        RestoreQuickDriveRetiredClone(clone);
        // Paused deletion can retire a manager without advancing the frame
        // word used by the driver-location cache. Reconcile its current
        // membership now: the actual source actor/location and retained car
        // link survive, while ManagerOfCar no longer names this retired clone.
        // Keep this at the live release boundary, not staged clone restore.
        NativeDriverLocationsChanged();
    }

    /// <summary>Trackside.BeginTrackSearch(bool), native0x4b981c: current
    /// centre coordinate; false reverses link distance and direction. It does
    /// not return a coupler endpoint. ConsistDataHandler chooses first/last
    /// CURRENT manager member before deleting and recreating the template.</summary>
    public NativeTrackCoordinate QuickDriveReverseTrackSearch(Train originalManager,bool forward)
    {
        if(ManagerMembership is null||AuthoredGeometry is null||originalManager.Consumed||
            !ManagerMembership.Owners.TryGetValue(originalManager,out var owner)||owner.Members.Count==0)
            throw new InvalidDataException("The last placed native manager is no longer live.");
        var members=owner.Members.Ordered;var car=forward?members[0]:members[^1];
        var coordinate=car.SourceGeometry?.Coordinate??throw new InvalidDataException("No native track search owner.");
        if(forward)return coordinate;
        if(!AuthoredGeometry.Route.Route.TryLength(coordinate.Edge,out float length))
            throw new InvalidDataException("Reverse track search lost its authored link.");
        return coordinate with{Flipped=!coordinate.Flipped,Distance=coordinate.Distance<length?length-coordinate.Distance:0f};
    }

    internal bool QuickDriveDeletedMessagePosted(uint managerIdentity)=>_worldMessageRouter is {} router&&
        router.ReadyMessages.Any(m=>m.Source==managerIdentity&&m.Major=="Train"&&m.Minor=="Deleted");
}
