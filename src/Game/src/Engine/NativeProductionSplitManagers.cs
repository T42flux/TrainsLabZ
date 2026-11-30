namespace TrainzLab.Engine;

/// <summary>Split clones as first-class managers: activation (flush), the clone's own
/// production chain, the empty/retire step, the rejoin reversal and the named refusals.
///
/// Native contract (split-clone kinematics study, "Implementation-ready contract"):
/// a split clone is a normal manager after the world+0x814 flush. It performs manager main
/// and post over its own ordered member list; per-car kinematics stay world-owned. This
/// file supplies the motion/manager ownership the card asked for: clone graph over
/// clone.State, clone member accessor, clone main services/post schedule/follow-up, the
/// inline empty/retire path, and the source-member removal/rejoin insertion.</summary>
public sealed partial class TrainSim
{
    /// <summary>The decoded manager lookup used by the 0x51fc78 rebind receiver: an active
    /// split clone owns the car before the Train managers, because a split removes the car
    /// from the source manager's roster at transfer time.</summary>
    private object? ManagerOfCar(TrainVehicle car)
    {
        // A rebind publishes the clone manager immediately; world scheduling
        // activates it only after the deferred flush. Synchronous receivers
        // (notably 0x545054's second break call) must already see that owner.
        foreach(var clone in _activeCloneManagers)
            if(!_retiredCloneManagers.Contains(clone)&&clone.Members.Contains(car))
                return clone;
        foreach(var clone in _deferredSplitClones)
            if(!_retiredCloneManagers.Contains(clone)&&clone.Members.Contains(car))
                return clone;
        foreach(var clone in _cloneSourceOrder.Keys)
            if(!_retiredCloneManagers.Contains(clone)&&clone.Members.Contains(car))
                return clone;
        // Duplicate clone visits have no effects and cannot change first-match
        // precedence. The ordinary owner enumerates its concrete dictionary.
        return ManagerMembership?.FindCurrentManager83(car);
    }

    /// <summary>Resolve CURRENT manager identity, including active native split
    /// clones. Registry obstacle consumers must not retain the compose-time Train.</summary>
    public uint NativeManagerIdentityOf(TrainVehicle car) => ManagerOfCar(car) switch
    {
        NativeManagerClone clone => clone.ManagerIdentity,
        Train train => train.NativeIdentity,
        _ => 0u,
    };

    /// <summary>0x540a18/current-manager cache invalidation also applies to an
    /// active native clone: its source Train no longer contains this car.</summary>
    public void InvalidateNativeContactLength(TrainVehicle car)
    {
        switch(ManagerOfCar(car))
        {
            case Train train:train.Physics.EngineControls.Graph.Length.Value=0;return;
            case NativeManagerClone clone:clone.State.TrainLength=0;return;
            default:throw new InvalidDataException("Physical contact has no current owning manager.");
        }
    }

    /// <summary>Native remove (0x5759f8 equivalent for the clone's own member store): erase,
    /// bump the clone's membership serial, adjust the counted member, set the dirty flag and
    /// recompute the aggregate over the clone's counted members.</summary>
    private bool RemoveCloneMember(NativeManagerClone clone,TrainVehicle car)
    {
        if(!clone.Members.Remove(car))return false;
        clone.State.MembershipSerial=CloneMembershipSerialNext();
        if(ManagerMembership is not null&&
            ManagerMembership.MemberState.TryGetValue(car,out var state)&&
            state.Specification.Byte2cc==0)
            clone.State.DeclaredMemberCount--;
        clone.State.PostPending=1;
        RecomputeCloneAggregate(clone);
        return true;
    }

    /// <summary>The decoded 0x5792d0 aggregate over the clone's own counted members.</summary>
    private void RecomputeCloneAggregate(NativeManagerClone clone)
    {
        if(ManagerMembership is null)
            throw new InvalidOperationException(
                "Bind the native manager membership before recomputing a split clone aggregate.");
        NativeManagerAggregate.Recompute(clone.State,clone.Members,FrameWord,
            car=>ManagerMembership.MemberState.TryGetValue(car,out var state)
                ?state.Specification:null,
            car=>NativeManagerAggregate.MemberMaximumSpeed(
                car.Spec.Engine,clone.Source.MaxSpeedMps));
    }

    /// <summary>Clone insertion uses the same recovered native placement and
    /// new manager-link byte writer as an ordinary retained manager.</summary>
    private static void InsertNativeMember(List<TrainVehicle> members,TrainVehicle member,
        Func<TrainVehicle,TrainVehicle?> frontOf,Func<TrainVehicle,TrainVehicle?> rearOf,
        Func<TrainVehicle,NativeMemberManagerLink?> linkOf)
        =>NativeManagerMembers<TrainVehicle>.InsertNative(members,member,frontOf,rearOf,linkOf);

    /// <summary>Rebuild the decoded follow-up vehicle/membership maps over the live manager
    /// order including the active clones, so 0x571274 admits the new membership.</summary>
    private void RefreshFollowupMaps()
        =>BuildFollowupMaps(Trains.Where(train=>!train.Consumed).ToArray());

    /// <summary>Per-car production records for a clone manager. They alias the SAME physical
    /// per-car owners the source chain retains (same channels/controls/tick/service objects);
    /// only the tick's shared-controls accessor changes, because the moved car's manager link
    /// now points at the clone and the decoded control tick reads its manager's controls.
    /// </summary>
    private Dictionary<TrainVehicle,NativeManagerProductionServices<TrainVehicle>.Vehicle>
        BuildCloneVehicleRecords(NativeManagerClone clone,NativeManagerControlGraph graph)
    {
        var records=new Dictionary<TrainVehicle,
            NativeManagerProductionServices<TrainVehicle>.Vehicle>();
        foreach(var car in clone.Members)
        {
            if(!_vehicleRecords.TryGetValue(car,out var source))
                throw new NotSupportedException(
                    "No member production owner bound for split clone '"+clone.Name+
                    "' member '"+car.SourceKey+"' (motion/control/force owner missing).");
            var tick=RebindTickServices(source.TickServices,()=>graph.EngineControls);
            source.Controls.SharedControls=graph.EngineControls;
            records[car]=new()
            {
                Source=source.Source,
                Channels=source.Channels,
                Controls=source.Controls,
                TickServices=tick,
                GuardFlag=source.GuardFlag,
                AudioSelectionFlag=source.AudioSelectionFlag,
                StopRequestReceiver=source.StopRequestReceiver,
                EffortAdmission=source.EffortAdmission,
                Force=source.Force,
                SpecificationScale=source.SpecificationScale,
                PriorEffort=source.PriorEffort,
                Throttle=source.Throttle,
                FirstMaskReceiver=source.FirstMaskReceiver,
                SecondMaskReceiver=source.SecondMaskReceiver,
                MemberFlagReceiver=source.MemberFlagReceiver,
                SecondaryBody=source.SecondaryBody,
                SecondaryDivisor=source.SecondaryDivisor,
                SecondaryPublication=source.SecondaryPublication,
            };
        }
        return records;
    }

    /// <summary>The decoded control tick's shared-controls owner with the manager graph
    /// rebinding applied. Every other service is the same real owner the car already had.</summary>
    private static NativeEngineControlTick.Services RebindTickServices(
        NativeEngineControlTick.Services source,Func<NativeEngineControlTick.Controls?> controls)
        =>new()
        {
            Grade=source.Grade,
            PhysicsPresent=source.PhysicsPresent,
            PhysicsGrade=source.PhysicsGrade,
            PhysicsResistance=source.PhysicsResistance,
            PhysicsControl=source.PhysicsControl,
            PhysicsApplyResistance=source.PhysicsApplyResistance,
            SharedControls=controls,
            Specification=source.Specification,
            Power=source.Power,
            Clock=source.Clock,
        };

    /// <summary>Build the clone's own manager chain: NativeManagerControlGraph over
    /// clone.State, clone member accessor, clone source/query services (same per-car source
    /// owners as the source chain), its own message router, audio resources and follow-up.</summary>
    private ManagerChainOwners BuildCloneManagerOwners(NativeManagerClone clone,bool retiredRestore=false)
    {
        if(clone is null)throw new ArgumentNullException(nameof(clone));
        if(_objectServices is null)
            throw new NotSupportedException(
                "No producer bound for the gate-1 object services for split clone '"+clone.Name+"'.");
        if(AuthoredGeometry is null)
            throw new NotSupportedException(
                "No authored geometry owner bound for split clone '"+clone.Name+"'.");
        if(_worldState is null)
            throw new InvalidOperationException("The world state is not installed.");
        // A restored active-empty clone still runs its own EmptyStep/router.
        // Its consumed source supplies historical metadata only. The recorded
        // empty roster was validated before manager construction.
        bool emptyHistoricalSource=clone.Source.Consumed&&clone.Members.Count==0&&
            clone.State.DeclaredMemberCount==0&&_cloneSourceOrder.TryGetValue(clone,out var emptyOrder)&&emptyOrder.Count==0;
        if(!_managerChains.ContainsKey(clone.Source)&&!emptyHistoricalSource&&!(retiredRestore&&clone.Source.Consumed&&
            clone.Members.All(car=>car.SourceGeometry?.Motion.MotionBlockerWord is >=1)))
            throw new NotSupportedException(
                "No composed source manager chain bound for split clone '"+clone.Name+
                "' (source manager '"+clone.Source.Name+"').");
        var members=clone.Members;
        var graph=new NativeManagerControlGraph(clone.State);
        var route=AuthoredGeometry.Route;
        var registry=_managerRegistries.TryGetValue(clone.Source,out var published)
            ?published:ManagerRegistryPublication(clone.Source,route);
        var source=new NativeManagerSourceServices<TrainVehicle>(clone.ManagerIdentity,
            AuthoredGeometry.Geometry,
            // The clone's source iterator walks the SAME authored registry the source manager
            // published, including the authored track objects the registry now carries. Its
            // classification table must cover every object that registry can return, or the
            // first nearby-limit scan that reaches a placed object fails with a missing key.
            NativeSourceRegistryFactory.RetainIterator(route,
                ()=>_managerRegistries.TryGetValue(clone.Source,out var liveRegistry)?liveRegistry:registry,
                ()=>_composeWorldVehicles,()=>_authoredTrackObjects),
            ()=>members,
            // The WORLD-level per-car owner: the clone's members are a subset of the source
            // roster at split time, but a coupled/uncoupled car may have entered the source
            // manager after composition, so the shared owner map is the only stable answer.
            car=>ManagerSourceOwner(car),
            _objectServices,
            graph.Length); // fix6: shared clone +0x1e4 cache, not a private one
        var records=BuildCloneVehicleRecords(clone,graph);
        if(!_cloneMessageRouters.TryGetValue(clone,out var routerOwner))
        {
            routerOwner=sourcePostedRouter?.Names??new NativeMessageRouter();
            _cloneMessageRouters[clone]=routerOwner;
        }
        var router=sourcePostedRouter?.Posted??new NativePostedMessages(routerOwner.Services);
        _cloneMessageRoutersPosted[clone]=router;
        var sender=new NativePostedMessages.Sender
            { Identity=clone.ManagerIdentity,Router=router };
        if(!_cloneAudioResources.TryGetValue(clone,out var audio))
            _cloneAudioResources[clone]=audio=new NativeManagerAudioResources();
        if(!_cloneTrackAudioRequests.TryGetValue(clone,out var trackAudio))
            _cloneTrackAudioRequests[clone]=trackAudio=[];
        NativeManagerDeferredSlot? deferredSlot=null;
        if(_secondPostInputs?.DeferredSlot is { } factory)
            _cloneDeferredSlots[clone]=deferredSlot=factory(clone.Source);
        var owners=BuildManagerChain(new ManagerChainSpec
        {
            Name=clone.Name,
            Owner=clone.Source,
            Clone=clone,
            Members=()=>members,
            BatchAudioSelection=true,
            Graph=graph,
            Identity=clone.ManagerIdentity,
            Source=source,
            RouterOwner=routerOwner,
            Router=router,
            Sender=sender,
            Audio=audio,
            TrackAudioRequests=trackAudio,
            VehicleOwner=car=>records.TryGetValue(car,out var record)?record:
                throw new InvalidDataException(
                    "Foreign vehicle in split clone '"+clone.Name+"'."),
            DeferredSlot=deferredSlot,
        },_worldState);
        // The original clone copied both position records before membership
        // activation. Its actual follow-up owner must retain those same words.
        owners.Chain.FollowupOwner.Current.Restore(clone.CurrentRecord.Words);
        owners.Chain.FollowupOwner.Target.Restore(clone.TargetRecord.Words);
        _cloneChains[clone]=owners.Chain;
        _cloneChainOwners[clone]=owners;
        return owners;
    }

    /// <summary>Create the clone's first-class manager record. The world steps this record's
    /// main services and post schedule; it is not a copy of the source manager row.</summary>
    private NativeProductionWorld.Manager CreateCloneManagerRecord(NativeManagerClone clone)
    {
        var owners=BuildCloneManagerOwners(clone);
        var empty=CreateCloneEmptyStep(clone);
        _cloneEmptySteps[clone]=empty;
        var manager=new NativeProductionWorld.Manager
        {
            // A clone has no Train container; its source Train is retained for provenance
            // and the legacy Manager shape, while Clone overrides identity/members/graph.
            Train=clone.Source,
            Clone=clone,
            MembersOverride=()=>clone.Members,
            GraphOverride=owners.Graph,
            MainServices=owners.Chain.MainServices,
            Followup=owners.Followup,
            FirstPost=owners.FirstPost,
            SecondPost=owners.SecondPost,
            DeferredReady=owners.DeferredReady,
            Deferred=owners.Deferred,
            EmptyStep=dt=>empty.Run(clone.State),
        };
        _cloneWorldManagers[clone]=manager;
        return manager;
    }

    /// <summary>The clone's inline empty-manager path: its own Cleanup send through its own
    /// router/identity, the world DriverView's queued Deleted broadcast, the script-owner
    /// busy query and the world destroy that retires the manager from the active order.</summary>
    private NativeEmptyManagerStep CreateCloneEmptyStep(NativeManagerClone clone)
    {
        if(_worldMessageRouter is null||_worldSynchronousSend is null)
            throw new NotSupportedException(
                "No world empty-manager owner bound for split clone '"+clone.Name+
                "' (world+0xbb8 DriverView / world+0x808 message router).");
        if(!_cloneMessageRoutersPosted.TryGetValue(clone,out var cleanupRouter))
            throw new NotSupportedException(
                "No composed message router bound for split clone '"+clone.Name+"'.");
        var cleanupSender=new NativePostedMessages.Sender
            { Identity=clone.ManagerIdentity,Router=cleanupRouter };
        var deletedSender=new NativePostedMessages.Sender
            { Identity=clone.ManagerIdentity,Router=_worldMessageRouter };
        BindSourcePostedSender(cleanupSender);BindSourcePostedSender(deletedSender);
        var registry=new NativeScriptOwnerRegistry();
        _cloneScriptOwners[clone]=registry;
        var sync=_worldSynchronousSend;
        var worldRouter=_worldMessageRouter;
        var driverView=_worldDriverView;
        return new NativeEmptyManagerStep
        {
            WorldController=()=>_worldPermission,
            DriverViewPresent=()=>driverView.Present,
            OwnersBound=()=>true,
            SendCleanup=()=>
            {
                using var token=NativePostedMessages.Create(cleanupSender,"Train","Cleanup",
                    clone.ManagerIdentity,0);
                if(token is null)throw new InvalidOperationException(
                    "The split-clone Cleanup message could not be created.");
                sync.Send(token);
                InvokeInProcessTrainCleanup83(clone.ManagerIdentity);
                _cloneCleanupMessages++;
                var counts=_cloneRetirementMessages.GetValueOrDefault(clone);
                _cloneRetirementMessages[clone]=(counts.Cleanup+1,counts.Deleted);
            },
            SendDeleted=()=>
            {
                driverView.PostDeleted(deletedSender.Router??worldRouter,deletedSender,clone.ManagerIdentity);
                _cloneDeletedMessages++;
                var counts=_cloneRetirementMessages.GetValueOrDefault(clone);
                _cloneRetirementMessages[clone]=(counts.Cleanup,counts.Deleted+1);
            },
            IsTrainBusy=()=>registry.IsTrainBusy(),
            Destroy=()=>RetireCloneManager(clone),
        };
    }

    /// <summary>Consume the clone manager after the inline empty path reaches its destroy
    /// branch: erase it from the dynamic manager order, retire its owners and refresh the
    /// follow-up maps. The WorldList slot/link release is a named limit (the registration
    /// list has no release producer recovered).</summary>
    private void RetireCloneManager(NativeManagerClone clone)
    {
        if(clone.Members.Count!=0)
            throw new InvalidDataException(
                "Split clone '"+clone.Name+"' reached retirement with "+clone.Members.Count+
                " member(s) still assigned.");
        // Preflight every retained service before removing any owner. These
        // registries belong to the manager throughout its delayed empty phase.
        ValidateNativeDriverManagerRetirement(clone);
        if(!_cloneChains.TryGetValue(clone,out var chain))
            throw new InvalidDataException("Retired clone has no actual source contact owner.");
        SourceTrackGraph?.ValidateManagerContactRetirement(clone.ManagerIdentity,chain.Source.Contacts);
        _cloneMessageRoutersPosted.TryGetValue(clone,out var messages);
        if(_cloneAudioResources.TryGetValue(clone,out var audio)&&
            (audio.FrontHandle is not null||audio.RearHandle is not null)&&audio.Release is null)
            throw new NotSupportedException("Live clone audio handles have no bound release producer.");
        // The source empty branch skips all main/post contact work. Bridge the
        // managed lifetime with the existing567fcc publisher while its graph,
        // sender and global packet owners are still registered. This invocation
        // order is not claimed as an original native destructor call site.
        chain.Source.RetireContacts();
        // Use the existing owning teardown services. A source-context router is
        // shared by the entire world, while a legacy clone router is private.
        if(audio is not null&&(audio.FrontHandle is not null||audio.RearHandle is not null))audio.Cancel();
        if(messages is not null&&!ReferenceEquals(messages,sourcePostedRouter?.Posted))
        {
            messages.RetireQueued();
            if(_cloneMessageRouters.TryGetValue(clone,out var names))names.Dispose();
        }
        RetireNativeDriverManager(clone);
        SourceTrackGraph?.RetireManager(clone.ManagerIdentity);
        chain.Dispose();
        NativeWorld?.RetireCloneManager(clone);
        // Posted packets are copies in the global GSContext queue. Keep them,
        // including Deleted broadcasts whose source is the destroyed manager;
        // detach only this manager's producer objects and borrowed router maps.
        foreach(var sender in sourcePostedSenders.Where(s=>s.Identity==clone.ManagerIdentity).ToArray())
        {sender.Router=null;sourcePostedSenders.Remove(sender);}
        _retiredCloneManagers.Add(clone);
        _activeCloneManagers.Remove(clone);
        _cloneWorldManagers.Remove(clone);
        _cloneChains.Remove(clone);
        _cloneChainOwners.Remove(clone);
        _cloneEmptySteps.Remove(clone);
        _cloneScriptOwners.Remove(clone);
        _cloneMessageRouters.Remove(clone);
        _cloneMessageRoutersPosted.Remove(clone);
        _cloneAudioResources.Remove(clone);
        _cloneTrackAudioRequests.Remove(clone);
        _cloneDeferredSlots.Remove(clone);
        _cloneSourceOrder.Remove(clone);
        RefreshFollowupMaps();
    }

    /// <summary>Preflight for one enqueued split clone. Every owner the manager step needs is
    /// checked BY NAME before the clone is activated or a member is moved; an empty clone is
    /// valid (the inline empty/retire path owns it).</summary>
    public void ValidateDeferredSplitClone(NativeManagerClone clone)
    {
        ArgumentNullException.ThrowIfNull(clone);
        if(clone.Activated)
        {
            if(!_activeCloneManagers.Contains(clone))
                throw new InvalidOperationException(
                    "Split clone '"+clone.Name+"' is marked activated but is not in the active manager order.");
            return;
        }
        if(!Trains.Contains(clone.Source)||clone.Source.Consumed)
            throw new NotSupportedException(
                "No live source manager owner bound for split clone '"+clone.Name+
                "' (source Train '"+clone.Source.Name+"' is not a composed live manager).");
        if(_objectServices is null)
            throw new NotSupportedException(
                "No producer bound for the gate-1 object services for split clone '"+clone.Name+"'.");
        if(AuthoredGeometry is null||ManagerMembership is null)
            throw new NotSupportedException(
                "No authored geometry / manager membership owner bound for split clone '"+
                clone.Name+"'.");
        if(!_managerChains.ContainsKey(clone.Source))
            throw new NotSupportedException(
                "No composed source manager chain bound for split clone '"+clone.Name+"'.");
        if(clone.WorldLink.WorldList is null||clone.WorldListSlot<0)
            throw new NotSupportedException(
                "No WorldList registration bound for split clone '"+clone.Name+
                "' (native 0x842598 split publisher).");
        if(clone.ManagerIdentity==0)
            throw new InvalidDataException(
                "Split clone '"+clone.Name+"' has no allocated manager identity.");
        if(_activeCloneManagers.Any(active=>!ReferenceEquals(active,clone)&&
            active.ManagerIdentity==clone.ManagerIdentity))
            throw new InvalidDataException(
                "Split clone identity "+clone.ManagerIdentity+" is already active on manager '"+
                _activeCloneManagers.First(active=>active.ManagerIdentity==clone.ManagerIdentity).Name+"'.");
        var seen=new HashSet<TrainVehicle>();
        foreach(var car in clone.Members)
        {
            if(!seen.Add(car))
                throw new InvalidDataException(
                    "Split clone '"+clone.Name+"' contains member '"+car.SourceKey+"' more than once.");
            if(!_vehicleRecords.ContainsKey(car)||
                !ManagerMembership.MemberState.TryGetValue(car,out var state))
                throw new NotSupportedException(
                    "No member production owner bound for split clone '"+clone.Name+
                    "' member '"+car.SourceKey+"'.");
            if(state.ManagerLink.Word8!=clone.ManagerIdentity)
                throw new NotSupportedException(
                    "No manager link bound to split clone '"+clone.Name+"' for member '"+
                    car.SourceKey+"' (native 0x51fc78 rebind).");
            if(clone.Source.Vehicles.Contains(car))
                throw new InvalidDataException(
                    "Split clone '"+clone.Name+"' still shares member '"+car.SourceKey+
                    "' with source manager '"+clone.Source.Name+"'.");
        }
    }

    /// <summary>Rejoin reversal (native merge 0x522474): transfer the losing clone's members
    /// back into the source manager through the same rebind receiver (manager link, lifecycle
    /// add, publication/view/script/subscription notifications), restore the recorded
    /// pre-split application order, rebuild the source physics cache and follow-up maps, and
    /// leave the emptied clone to the inline empty-manager path (Cleanup + Deleted, then
    /// destroy/consume at age &gt; 0x10).</summary>
    public bool RejoinSplitManager(NativeManagerClone clone)
    {
        ArgumentNullException.ThrowIfNull(clone);
        if(_splitServices is null)
            throw new InvalidOperationException("Compose the native world before rejoining a split clone.");
        if(!IsSplitCloneActive(clone))
            throw new InvalidOperationException(
                "Split clone '"+clone.Name+"' is not an active manager.");
        var source=clone.Source;
        if(!Trains.Contains(source)||source.Consumed)
            throw new InvalidDataException(
                "Split clone '"+clone.Name+"' has no live source manager to rejoin.");
        if(ManagerMembership is null)
            throw new NotSupportedException(
                "No manager membership owner bound for split clone '"+clone.Name+"' rejoin.");
        if(clone.Members.Count==0)return true;
        if(!_cloneSourceOrder.TryGetValue(clone,out var recordedOrder))
            throw new NotSupportedException(
                "No recorded pre-split source order bound for split clone '"+clone.Name+
                "' (rejoin cannot restore the native order).");
        var moved=clone.Members.ToArray();
        var membership=_splitServices.Membership;
        for(int guard=0;guard<4096&&clone.Members.Count>0;guard++)
        {
            TrainVehicle? start=null,previous=null;
            foreach(var car in clone.Members)
            {
                foreach(var peer in new[]{membership.Front(car),membership.Rear(car)})
                {
                    if(peer is null||!source.Vehicles.Contains(peer))continue;
                    start=car;previous=peer;break;
                }
                if(start is not null)break;
            }
            if(start is null)
                throw new NotSupportedException(
                    "Split clone '"+clone.Name+"' has "+clone.Members.Count+
                    " member(s) with no physical link to the source manager '"+
                    source.Name+"'; the native merge walk cannot rebind them.");
            NativeManagerMembership.Transfer(start,source,
                NativeManagerMembership.Entry.ExcludingPeer,previous,membership);
        }
        if(clone.Members.Count!=0)
            throw new NotSupportedException(
                "Rejoin of split clone '"+clone.Name+"' left "+clone.Members.Count+
                " member(s) unconnected to source manager '"+source.Name+"'.");
        // Restore the exact pre-split application order from the recorded indices. The
        // transfer walk order is not the application order, so insertion is by the snapshot.
        var movedSet=moved.ToHashSet();
        foreach(var (car,index) in recordedOrder
            .Where(entry=>movedSet.Contains(entry.Car))
            .OrderBy(entry=>entry.Index))
        {
            if(source.Vehicles.Contains(car))continue;
            source.Vehicles.Insert(Math.Clamp(index,0,source.Vehicles.Count),car);
        }
        // The source manager's physics cache (mass/traction/brakes/Physics.Vehicles) is
        // rebuilt from the restored roster; NeedsRecompute would do the same on the app path.
        TrainPhysics.Recompute(source);
        // No members remain in the clone. Its historical pre-split roster is
        // no longer a reconstruction requirement; retaining it duplicates cars
        // if the application immediately creates a selectable detached manager
        // and saves before the empty clone's delayed retirement.
        _cloneSourceOrder[clone]=[];
        RefreshFollowupMaps();
        return clone.Members.Count==0;
    }

    /// <summary>Restore every saved active split clone as a first-class manager over the
    /// pre-split application roster the candidate reconstructed.
    ///
    /// The application roster was rebuilt (the source Train carries the clone's moved members
    /// again) so the composition created the per-car production owners and the all-car solver
    /// order an uninterrupted split has. This method then performs the post-composition half of
    /// the split lifecycle WITHOUT re-running the transfer's synchronous receiver side effects:
    /// the clone keeps its saved identity/state/counters, its saved member list is moved out of
    /// the source Train into the clone's own collection, the member manager links are re-bound
    /// to the clone identity, the saved WorldList registration is re-attached at its saved slot,
    /// and the clone manager record/chain/empty step are built and activated in the live clone
    /// set and follow-up maps. Nothing is dispatched again: a deferral/release already happened
    /// before the save.</summary>
    internal int RestoreSplitManagers(SnapshotNativeContinuation snapshot)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        if(snapshot.Clones.Count==0)return 0;
        if(_splitServices is null||_objectServices is null||AuthoredGeometry is null||
            ManagerMembership is null||_worldState is null)
            throw new InvalidOperationException(
                "Compose the native world before restoring its saved split managers.");
        var cars=Trains.SelectMany(t=>t.Vehicles).ToDictionary(v=>v.SourceKey,StringComparer.Ordinal);
        var vehicleRows=snapshot.Vehicles.ToDictionary(v=>v.Id,StringComparer.Ordinal);
        // Every row records the full source roster at split time. Multiple
        // clones share those car objects, even after an earlier restore row
        // has moved some of them out of source.Vehicles. Freeze the validated
        // pre-split lookup before the first membership mutation.
        var preSplitRosters=Trains.ToDictionary(t=>t.ConsistIndex,
            t=>(IReadOnlyDictionary<string,TrainVehicle>)t.Vehicles.ToDictionary(v=>v.SourceKey,StringComparer.Ordinal));
        // Preflight every row before the first mutation: a missing source manager, member car,
        // identity collision or unusable WorldList slot refuses the whole restore.
        var seenIdentities=new HashSet<uint>();
        foreach(var row in snapshot.Clones)
        {
            var source=Trains.FirstOrDefault(t=>t.ConsistIndex==row.SourceConsistIndex)
                ??throw new InvalidDataException(
                    "Saved split clone '"+row.Name+"' has no source manager to restore over.");
            // An active empty clone keeps its own pending Cleanup/Deleted lifetime.
            // Its consumed source is historical metadata; no source cars are
            // reconstructed. Populated or stale-roster rows still refuse.
            if(source.Consumed&&!row.Retired&&(row.Members.Count!=0||
                row.PreSplitOrder.Count!=0||row.State is null||row.State.DeclaredMemberCount!=0))
                throw new NotSupportedException(
                    "Saved split clone '"+row.Name+"' names a released source manager.");
            if(!seenIdentities.Add(row.ManagerIdentity)||
                _activeCloneManagers.Any(active=>active.ManagerIdentity==row.ManagerIdentity))
                throw new InvalidDataException(
                    "Saved split-clone identity "+row.ManagerIdentity+" is already bound.");
            if(row.WorldListSlot<0)
                throw new InvalidDataException(
                    "Saved split clone '"+row.Name+"' has no WorldList registration slot.");
            foreach(var key in row.Members)
            {
                if(!cars.TryGetValue(key,out var car)||!vehicleRows.ContainsKey(key))
                    throw new InvalidDataException(
                        "Saved split clone '"+row.Name+"' names unknown member '"+key+"'.");
                if(!source.Vehicles.Contains(car))
                    throw new InvalidDataException(
                        "Saved split clone '"+row.Name+"' member '"+key+
                        "' is not in the reconstructed pre-split roster of '"+source.Name+"'.");
            }
            foreach(var entry in row.PreSplitOrder)
                if(!preSplitRosters[row.SourceConsistIndex].ContainsKey(entry.Car))
                    throw new InvalidDataException(
                        "Saved split clone '"+row.Name+"' pre-split order names '"+entry.Car+
                        "', which is not in its reconstructed source roster.");
        }
        int restored=0;
        foreach(var row in snapshot.Clones)
        {
            var source=Trains.First(t=>t.ConsistIndex==row.SourceConsistIndex);
            var members=row.Members.Select(key=>cars[key]).ToArray();
            RestoreSplitManager(source,row,members,vehicleRows,preSplitRosters[row.SourceConsistIndex],snapshot.UnifiedControlOrientation);
            restored++;
        }
        return restored;
    }

    /// <summary>Rebuild one saved clone manager and activate it. See
    /// <see cref="RestoreSplitManagers"/> for the lifecycle contract.</summary>
    private NativeManagerClone RestoreSplitManager(Train source,SnapshotNativeClone row,
        IReadOnlyList<TrainVehicle> members,
        IReadOnlyDictionary<string,SnapshotNativeVehicle> vehicleRows,
        IReadOnlyDictionary<string,TrainVehicle> preSplitByKey,bool unifiedOrientation)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(row);
        if(row.State is null)
            throw new InvalidDataException(
                "Saved split clone '"+row.Name+"' has no manager state row.");
        var state=new NativeManagerState();
        NativeContinuation.ApplyManagerState(state,row.State);
        // Older clone saves carried these native bytes only in clone metadata.
        if(row.State.DitchFlag is null)state.DitchFlag=row.Flags190B;
        if(row.State.Highbeam is null)state.Highbeam=row.Flags190C;
        var clone=new NativeManagerClone
        {
            Source=source,
            ManagerIdentity=row.ManagerIdentity,
            State=state,
            Name=row.Name,
            ClassMarker=row.ClassMarker,
            Word18c=row.Word18c,
            Flags190=(row.Flags190A,row.Flags190B,row.Flags190C),
            Word1e8=row.Word1e8,
            Record14=row.Record14.ToArray(),
            MembershipSerial=row.MembershipSerial,
            Mode=row.Mode,
            ControlType=row.ControlType,
            Word2c0=row.Word2c0,
            PostPending=row.PostPending,
        };
        if(row.State.FollowupCurrent is not null)
        {
            clone.CurrentRecord.Restore(row.State.FollowupCurrent);
            clone.TargetRecord.Restore(row.State.FollowupTarget!);
        }
        // The rejoin later restores the recorded pre-split application order. Indices are the
        // source Train positions at split time, so resolve the cars through the immutable
        // reconstructed pre-split lookup. An earlier clone row may already have moved its
        // members out of source.Vehicles. The recorded order covers the WHOLE source roster,
        // not only this clone's members, which is exactly what a later rejoin needs.
        var order=new List<(TrainVehicle Car,int Index)>();
        foreach(var entry in row.PreSplitOrder)
        {
            if(!preSplitByKey.TryGetValue(entry.Car,out var car))
                throw new InvalidDataException(
                    "Saved split clone '"+row.Name+"' pre-split order names '"+entry.Car+
                    "', which is not in the reconstructed pre-split roster of '"+source.Name+"'.");
            order.Add((car,entry.Index));
        }
        _cloneSourceOrder[clone]=order;
        // Move the saved members out of the source application roster and into the clone, in
        // the saved native order. The source manager's native collection already excludes them
        // (restored as a subset of the pre-split roster), so this is the same partition the
        // uninterrupted split had after its transfer.
        foreach(var car in members)
        {
            if(!source.Vehicles.Remove(car))
                throw new InvalidDataException(
                    "Saved split clone '"+row.Name+"' cannot move member '"+car.SourceKey+
                    "' that is not in the reconstructed source roster.");
            clone.Members.Add(car);
            if(!vehicleRows.TryGetValue(car.SourceKey,out var vehicleRow))
                throw new InvalidDataException(
                    "Saved split clone '"+row.Name+"' has no member row for car '"+car.SourceKey+"'.");
            var memberState=ManagerMembership!.MemberState.TryGetValue(car,out var found) ? found :
                throw new InvalidDataException(
                    "No native member state for split-clone member '"+car.SourceKey+"'.");
            memberState.ConnectedMode.Publish(vehicleRow.ConnectedMode);
            memberState.ManagerLink.Bind(clone.ManagerIdentity);
            memberState.ManagerLink.ByteC=unifiedOrientation?vehicleRow.ManagerLinkByte:vehicleRow.PhysicalOrientation;
            memberState.Specification.Word34=vehicleRow.SpecificationWord34;
            memberState.Specification.Byte2a4=vehicleRow.SpecificationByte2a4;
            memberState.Specification.Byte2cc=vehicleRow.SpecificationByte2cc;
            memberState.Specification.Value2d0=vehicleRow.SpecificationValue2d0;
            // 0x1b26f4 publication parent: the member's +0x370 node now hangs from the clone's
            // destination+0x14 node. This is the same write the transfer receiver performed
            // before the save; restoring it does not re-run the receiver's other effects.
            NativeManagerPublication.Publish(car.PublicationHolder,clone.PublicationOwner,
                static (parent,outgoing)=>
                {
                    outgoing.XBits=parent.XBits;
                    outgoing.YBits=parent.YBits;
                    outgoing.ZBits=parent.ZBits;
                });
        }
        // 0x842598 WorldList registration: re-attach the saved slot rather than allocating a
        // new one (the slot index tree was restored from the saved used-slot set).
        _worldRegistrationList.AttachRestored(clone.WorldLink,clone.ManagerIdentity,
            clone.ClassMarker,row.WorldListSlot);
        // Build the clone's own manager chain/record/empty step. The chain's graph owns the
        // saved threshold values and speed-notification flags; BuildCloneVehicleRecords aliases
        // the per-car production owners the composition created over the pre-split roster.
        // Retained released clones own their graph/router state but cannot
        // enter the native world's active manager schedule or revive a source.
        if(row.Retired)_=BuildCloneManagerOwners(clone,retiredRestore:true);
        else _=CreateCloneManagerRecord(clone);
        if(_cloneChainOwners.TryGetValue(clone,out var owners))
        {
            Array.Copy(row.State.ThresholdValues,owners.Graph.Thresholds.Values,4);
            // The clone graph's SpeedEvents IS clone.State.SpeedEvents (the control graph
            // aliases the state's notification owner), so one write restores both surfaces.
            owners.Graph.SpeedEvents.Flags=row.State.SpeedNotificationFlags;
            if(row.State.FollowupRate is float rate)owners.Chain.FollowupOwner.Rate=rate;
        }
        // Restore the decoded step counter (diagnostic owner; bounded by validation).
        for(int step=0;step<row.Steps;step++)clone.Step();
        if(row.Retired)RestoreQuickDriveRetiredClone(clone);
        else
        {
            clone.Activate();
            _activeCloneManagers.Add(clone);
        }
        RefreshFollowupMaps();
        Console.WriteLine("native-continuation: restored split clone '"+clone.Name+"' ("+
            clone.ManagerIdentity.ToString("X")+", "+clone.Members.Count+" members, WorldList slot "+
            row.WorldListSlot+", membership serial "+clone.State.MembershipSerial+")");
        return clone;
    }
}
