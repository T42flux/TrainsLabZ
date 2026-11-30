namespace TrainzLab.Engine;

/// <summary>Restore of the world+0xcc0 deferred-owner set and the manager-release context that
/// produced it.
///
/// The set is transient native state: the per-vehicle deferral 0x5467f0 removes the owner from
/// the published DriverView/WorldList view, sets the car's +0x22c deferred bit and +0xb30 age,
/// dispatches its member endpoint and inserts the element. A later process restoring the save
/// must reconstruct those SAME stores and the set membership, but it must NOT run the deferral
/// again: that would re-dispatch the member endpoint, re-run the forget/unregister and reset the
/// age. The manager-release receiver context (0x571b08) is restored beside the set so the
/// elements are accounted for by a release that already happened (the Cleanup send it committed
/// is never repeated), and the set cannot be silently cleared or fabricated.</summary>
public sealed partial class TrainSim
{
    /// <summary>Restore the deferred-owner set, its release context and the lifecycle counters.
    /// Called after the composition installed the world and after the saved clone managers are
    /// active, so a deferred car's identity/geometry/endpoint owners exist.</summary>
    internal int RestoreDeferredOwnerContext(SnapshotNativeContinuation snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        var cars=Trains.SelectMany(t=>t.Vehicles)
            .Concat(_activeCloneManagers.Concat(QuickDriveRetainedCloneTombstones).SelectMany(clone=>clone.Members))
            .Distinct().ToDictionary(v=>v.SourceKey,StringComparer.Ordinal);
        // The process-global membership serial is one native counter (0xf24f18). Continue it
        // from the saved next value so a later add/remove keeps the same serial sequence; a
        // save that predates the field leaves the counter where the composition left it.
        if(snapshot.World.MembershipSerialNext>0)
            NativeMembershipSerial.Reset(snapshot.World.MembershipSerialNext);
        // The release context: resolve each released manager and re-record it without invoking
        // the receiver (no second Cleanup send, no second deferral).
        _managerReleaseEvents.Clear();
        _deletedSourceVehicles83.Clear();
        foreach(string key in snapshot.World.DeletedVehicles??[])
        {
            if(!cars.ContainsKey(key)||!snapshot.World.DeferredOwners.Any(d=>d.Car==key))
                throw new InvalidDataException("World.DeleteVehicle restore lost its deferred native car.");
            _deletedSourceVehicles83.Add(key);
        }
        foreach(var saved in snapshot.World.ManagerReleases)
        {
            var manager=Trains.FirstOrDefault(t=>t.ConsistIndex==saved.ConsistIndex) ??
                throw new InvalidDataException(
                    "Saved manager-release context names unknown consist "+saved.ConsistIndex+".");
            _managerReleaseEvents.Add(new NativeManagerReleaseEvent
            {
                Manager=manager,
                ManagerIdentity=saved.ManagerIdentity,
                Members=saved.Members.ToArray(),
                CleanupMessages=saved.CleanupMessages,
            });
        }
        _managerReleases=snapshot.World.ManagerReleaseCount;
        _managerReleaseCleanupMessages=snapshot.World.ManagerReleaseCleanupMessages;
        _lastReleasedMemberIdentities=snapshot.World.ManagerReleases.Count==0
            ?Array.Empty<uint>()
            :snapshot.World.ManagerReleases[^1].Members
                .Select(key=>cars.TryGetValue(key,out var car)?car.NativeIdentity:0u)
                .Where(identity=>identity!=0)
                .ToArray();
        // Reconstruct each element exactly: stores first, then the set membership. The insert is
        // the native std::set insert of the already-deferred element, not the deferral routine.
        foreach(var saved in snapshot.World.DeferredOwners)
        {
            if(!cars.TryGetValue(saved.Car,out var car))
                throw new InvalidDataException(
                    "Saved deferred-owner car '"+saved.Car+"' is not in the restored world.");
            if(car.NativeIdentity!=saved.Identity)
                throw new InvalidDataException(
                    "Saved deferred-owner identity differs for car '"+saved.Car+"'.");
            if(_deferredVehicles.ContainsKey(car))
                throw new InvalidDataException(
                    "A restored deferred-owner element for car '"+saved.Car+"' already exists.");
            var motion=car.SourceGeometry?.Motion ??
                throw new NotSupportedException(
                    "No motion owner (vehicle+0x8c/+0xb30) for deferred-owner car '"+saved.Car+"'.");
            if(!_messageEndpoints.ContainsKey(car))
                // A released manager's chains are not composed in the new process, but the
                // element's own +0x218 endpoint is a per-car owner keyed by the car identity:
                // the retire dispatch must reach a real endpoint, not a null sink.
                _messageEndpoints[car]=CreateSourceVehicleEndpoint(car.NativeIdentity);
            motion.MotionBlockerWord=saved.Age;
            car.ObjectFlags.Receiver(car.ObjectFlags.ClearBits(
                NativeDeferredOwnerRecord.DeferredFlag|NativeDeferredOwnerRecord.RetiredFlag));
            car.ObjectFlags.Receiver(car.ObjectFlags.SetBits(
                saved.Flags&(NativeDeferredOwnerRecord.DeferredFlag|
                    NativeDeferredOwnerRecord.RetiredFlag)));
            var record=new NativeDeferredOwnerRecord{Identity=car.NativeIdentity,Owner=car};
            record.Dispatch=_=>
            {
                _deferredDispatchCount++;
                _deferredRetireDispatches++;
                if(_messageEndpoints.TryGetValue(car,out var endpoint))endpoint.Dispatch();
            };
            record.Destroy=_=>EraseDeferredVehicle(car);
            _deferredOwnerQueue.Insert(record);
            _deferredVehicles[car]=record;
        }
        _deferredDispatchCount=snapshot.World.DeferredDispatchCount;
        _deferredRetireDispatches=snapshot.World.DeferredRetireDispatches;
        return snapshot.World.DeferredOwners.Count;
    }

    /// <summary>Manager-release receivers restored without re-running them.</summary>
    public int RestoredManagerReleases => _managerReleaseEvents.Count;
    /// <summary>Deferral/retire endpoint dispatches, restored and continued.</summary>
    public int DeferredDispatchCount => _deferredDispatchCount;
    /// <summary>Retire-threshold dispatches (age above 0x10), restored and continued.</summary>
    public int DeferredRetireDispatches => _deferredRetireDispatches;
}
