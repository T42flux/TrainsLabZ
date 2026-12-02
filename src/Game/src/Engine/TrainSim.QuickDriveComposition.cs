namespace TrainzLab.Engine;

public sealed partial class TrainSim
{
    private NativeQuickDriveAdmissionStep PrepareQuickDriveComposition(NativeQuickDrivePlacementPlan plan,
        IReadOnlyDictionary<TrainVehicle,NativeVehicleControlOwner> controls,
        Dictionary<TrainVehicle,NativeMovementLimits> limits,
        Dictionary<TrainVehicle,NativeTraversalFailure.State> failures,
        Dictionary<TrainVehicle,NativeManagerTrackContacts> contacts,
        Func<IReadOnlyList<TrainVehicle>> order,Action<IReadOnlyList<TrainVehicle>> setOrder)
    {
        if(_identityPool is null||_worldState is null||_objectServices is null||ManagerMembership is null||
            plan.Train.Vehicles.Any(c=>limits.ContainsKey(c)||failures.ContainsKey(c)||contacts.ContainsKey(c)||
                _vehicleRecords.ContainsKey(c)||_worldSourceOwners.ContainsKey(c)))
            throw new InvalidDataException("The installed native composition cannot admit duplicate or unowned new members.");
        var cars=plan.Train.Vehicles.ToArray();
        var newLimits=cars.ToDictionary(c=>c,_=>new NativeMovementLimits());
        var newFailures=plan.Bindings.ToDictionary(b=>b.Vehicle,b=>NativeTraversalFailureOwner.CreateState(b.Geometry));
        var oldOrder=order();var oldCompose=_composeWorldVehicles;
        var oldDriverManagers=nativeDriverOwnership?.Capture().Managers.Select(m=>m.Identity).ToHashSet();
        var oldGraphManagers=SourceTrackGraph?.Capture().Contacts.Select(c=>c.Manager).ToHashSet();
        var oldSenders=sourcePostedSenders.ToArray();
        var restore=CaptureQuickDriveCompositionMaps();
        var restoreInstanceCargo = _secondPostInputs?.ProductCatalog?.PrepareInstanceCargoRollback98(cars);
        var registration=PrepareQuickDriveWorldRegistration(plan);
        return new(()=>
        {
            foreach(var car in cars)if(car.NativeIdentity==0)car.NativeIdentity=_identityPool.Allocate();
            if(plan.Train.NativeIdentity==0)plan.Train.NativeIdentity=_identityPool.Allocate();
            var contact=new NativeManagerTrackContacts{Identity=plan.Train.NativeIdentity};
            foreach(var car in cars)
            {
                limits.Add(car,newLimits[car]);failures.Add(car,newFailures[car]);
                contacts.Add(car,contact);
                _motionCars.Add(car.SourceGeometry!.Motion,car);
            }
            setOrder(oldOrder.Concat(cars).ToArray());_composeWorldVehicles=order();
            BuildWorldSourceOwners(cars,limits,failures);
            // The native lifecycle's MemberAdded callback rebinds an existing
            // production record. Build it before attaching the new manager.
            BuildVehicleRecords(plan.Train,plan.Train.Physics.EngineControls.Graph.EngineControls,out _,controls);
            // Native membership insertion derives orientation from control-owner
            // endpoints. Publish the already committed physical peer graph BEFORE
            // Attach reads it; later partition publication cannot repair a link byte
            // that insertion derived from an empty peer wrapper (mixed-facing cars).
            PhysicalMembership!.PublishPhysicalPeers();
            ManagerMembership.Attach(plan.Train);
            registration.Commit();
            AddNativeTrainManager(plan.Train);
            SeedCouplerPeers(new[]{plan.Train});
        },()=>
        {
            restoreInstanceCargo?.Invoke();
            // AddNativeTrainManager publishes persistent driver/contact slots
            // outside the composition dictionaries. A rejected append has not
            // run a frame, but those registrations still need their owning
            // idle teardown; restoring only dictionaries leaves a ghost ID in
            // the next ordinary checkpoint. Never touch a pre-existing slot.
            uint identity=plan.Train.NativeIdentity;
            bool driverAdded=nativeDriverOwnership is{} ownership&&
                ownership.Capture().Managers.Any(m=>m.Identity==identity);
            bool graphAdded=SourceTrackGraph is{} graph&&
                graph.Capture().Contacts.Any(c=>c.Manager==identity);
            if(driverAdded&&oldDriverManagers!.Contains(identity)||graphAdded&&oldGraphManagers!.Contains(identity))
                throw new InvalidDataException("Rejected placement reused a pre-existing manager registration.");
            // Preflight both owners before detaching either one. An observed,
            // assigned, pending, contacted or permitted owner is not silently
            // discarded by this unstepped-proposal rollback.
            if(driverAdded)nativeDriverOwnership!.ValidateManagerRetirement(identity);
            if(graphAdded)SourceTrackGraph!.ValidateManagerRetirement(identity);
            if(driverAdded)nativeDriverOwnership!.RetireManager(identity);
            if(graphAdded)SourceTrackGraph!.RetireManager(identity);
            if(_managerChains.TryGetValue(plan.Train,out var chain))chain.Dispose();
            foreach(var sender in sourcePostedSenders.Except(oldSenders).ToArray())sender.Router=null;
            sourcePostedSenders.Clear();sourcePostedSenders.AddRange(oldSenders);
            foreach(var car in cars){limits.Remove(car);failures.Remove(car);contacts.Remove(car);}
            setOrder(oldOrder);_composeWorldVehicles=oldCompose;restore();registration.Rollback();
        });
    }

    private Action CaptureQuickDriveCompositionMaps()
    {
        var restore=new List<Action>();
        void Dict<K,V>(Dictionary<K,V> dictionary)where K:notnull
        {
            var saved=dictionary.ToArray();
            restore.Add(()=>{dictionary.Clear();foreach(var p in saved)dictionary.Add(p.Key,p.Value);});
        }
        Dict(_motionSamples);Dict(_motionFlags);Dict(_derailStates);Dict(_flagPublications);
        Dict(_postTimes);Dict(_productMasses);Dict(_soundGates);Dict(_speedSounds);Dict(_audioAdmissions);
        Dict(_engineControls);Dict(_soundChannels);Dict(_steppedLevels);Dict(_voices);Dict(_gapSigns);
        Dict(_couplerPeers);Dict(_previousAttitudes);Dict(_sways);Dict(_announcements);Dict(_engineSounds);
        Dict(_steam);Dict(_messageEndpoints);Dict(_slackSounds);Dict(_bogeyLists);Dict(_controlOwners);
        Dict(_vehicleRecords);Dict(_worldSourceOwners);Dict(_motionCars);Dict(_carRegistries);
        Dict(_vehicleAnimations);
        Dict(_managerRegistries);Dict(_managerIdentities);Dict(_managerChains);Dict(_messageRouters);
        Dict(_messageRoutersPosted);Dict(_emptySteps);Dict(_scriptOwners);Dict(_speedQueries);
        Dict(_audioResources);Dict(_trackAudioRequests);Dict(_deferredSlots);Dict(_followupVehicles);Dict(_followupMemberships);
        var managers=_trainManagers.ToArray();int rebinds=_membershipRebinds;
        return()=>
        {
            foreach(var action in restore)action();
            _trainManagers.Clear();_trainManagers.AddRange(managers);_membershipRebinds=rebinds;
        };
    }
}
