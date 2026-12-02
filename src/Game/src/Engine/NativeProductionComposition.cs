using TrainzLab.Assets;
namespace TrainzLab.Engine;

/// <summary>Shared production composition entry point for the native world.
///
/// The handoff asks for one place that validates loaded identities, binds the authored
/// world, retains the physical/control owners, composes every manager and world service
/// and installs the native world exactly once. The research hosts proved the first half
/// of that chain; this promotes it into the game so the launch path can call the same
/// code rather than a host.
///
/// CORRECTION. An earlier version of this file enumerated the native main phase's
/// thirty-three members as unbound, which was wrong: NativeManagerProductionServices
/// already constructs the whole NativeManagerMain.Services block with real
/// implementations, including the 0x568b70 stop-request receiver, the channel
/// publication, the threshold updates, the mask publication, the driver spatial pass and
/// the external displacement. The real gap is one layer below that - the
/// NativeManagerProductionServices.Services members that supply it from live data.
/// Enumerating the main phase as missing would have reported implemented work as
/// outstanding, so this file now names the layer that is actually unbound.
///
/// Services with a producer are bound. Services without one throw a
/// NotSupportedException naming themselves rather than being given an empty callback, so
/// running this measures the gap instead of hiding it.</summary>
public sealed partial class TrainSim
{
    /// <summary>Compose and install the native world.
    ///
    /// `paused` is the actual clock/UI pause state, injected rather than invented: the
    /// window owns pause, TrainSim does not, so the caller supplies it and PrepareFrame
    /// writes it into the world state the schedule admits on. Without this the pause
    /// gate would have to be guessed or defaulted, and a default of "running" would let
    /// the native world advance while the game is paused.</summary>
    public NativeProductionWorld ComposeNativeWorld(Func<bool> paused)
        => ComposeNativeWorld(paused, null);

    /// <summary>Compose and install with the assembled gate-1 object services injected by
    /// the caller (the window assembles them from the live VM aspect feed). Without them the
    /// per-manager chains cannot exist, so the no-argument overload names that gap.</summary>
    public NativeProductionWorld ComposeNativeWorld(Func<bool> paused,
        NativeManagerSourceServices<TrainVehicle>.ObjectServices? objects,
        Func<TrainVehicle,double>? productMass = null, NativeFrameStampCounter? frameStampCounter = null,
        NativeSecondPostInputs? secondPostInputs = null, NativeFrameCount? frameCount = null,
        NativeAudioSeam? audioSeam = null,
        Func<NativeManagerProductionServices<TrainVehicle>.Camera?>? driverCamera = null,
        NativeMapObjectIdentityMap? mapObjects = null)
    {
        ArgumentNullException.ThrowIfNull(paused);
        if(mapObjects is not null&&_mapObjectIdentities is not null&&
            !ReferenceEquals(mapObjects,_mapObjectIdentities))
            throw new InvalidOperationException(
                "A different scene-load map-object identity ledger is already bound to this "+
                "world; a second ledger would fork the script-target identity owner.");
        if(mapObjects is not null)_mapObjectIdentities=mapObjects;
        _productMassProvider=productMass;
        _audioSeam=audioSeam;
        _driverCamera=driverCamera;
        _frameStampCounter=frameStampCounter;
        _frameCount=frameCount;
        _frameStampProvider=frameStampCounter is null?null:()=>frameStampCounter.Current;
        _secondPostInputs=secondPostInputs;
        if(AuthoredGeometry is null)
            throw new InvalidOperationException("Bind authored initial geometry before composing the native world.");
        if(PhysicalMembership is null)
            throw new InvalidOperationException("Authored geometry must publish physical membership first.");
        if(AuthoredControls is null)
            throw new InvalidOperationException("Bind authored control owners before composing the native world.");
        if(ManagerMembership is null)
            throw new InvalidOperationException("Bind native manager membership before composing the native world.");

        var live=Trains.Where(t=>!t.Consumed).ToArray();
        // The world solver owns every car it composed, not only the cars of its current live
        // managers: a manager released after a save leaves its cars in the movement order as
        // deferred owners (world+0xcc0). A restored session therefore composes the same all-car
        // order the uninterrupted session used, including the members of a manager that was
        // released before the save.
        var allCars=Trains.SelectMany(t=>t.Vehicles).ToArray();
        // The decoded +0xabc gate table: the sign of each link's authored bridge height.
        _stretchGates=NativeTrackStretchGateTable.Build(AuthoredGeometry.Route);
        // The decoded 0x51fc78 rebind receiver. A moved member's current manager is either
        // the live Train manager or an ACTIVE split clone manager; both are first-class
        // owners here. Remove/Add run the real membership lifecycle for a Train and the
        // clone's own member store for a clone. Splitting also removes the member from the
        // SOURCE Train.Vehicles at this point (native membership move), so the source main/
        // post member accessors stop seeing it; rejoining adds it back through the Train
        // lifecycle. The publication-parent, DriverView-bind, DriverScript-notify and
        // subscription receivers stay the real owners bound below.
        _rebindReceiver=new NativeManagerRebindReceiver(new NativeManagerRebindReceiver.Services
        {
            Manager=car=>ManagerOfCar(car),
            PermissionOwner=car=>{
                if(ManagerMembership is null)return null;
                foreach(var owner in ManagerMembership.Owners.Values)
                    if(owner.Members.Contains(car))return owner.Permission.Owner;
                return null;
            },
            Remove=(managerObj,car,context)=>{
                if(managerObj is NativeManagerClone clone)
                {
                    RemoveCloneMember(clone,car);
                    return;
                }
                if(managerObj is not Train manager||ManagerMembership is null)return;
                if(ManagerMembership.Owners.TryGetValue(manager,out var owner))
                    NativeManagerLifecycle<TrainVehicle,Train>.Remove(manager,car,context,
                        owner.Lifecycle);
            },
            PublishLink=(car,managerObj)=>{
                if(ManagerMembership is null)return;
                if(!ManagerMembership.MemberState.TryGetValue(car,out var state))return;
                if(managerObj is NativeManagerClone clone)
                    state.ManagerLink.Bind(clone.ManagerIdentity);
                else if(managerObj is Train train)
                    state.ManagerLink.Bind(train.NativeIdentity);
                else state.ManagerLink.Clear();
            },
            Add=(managerObj,car,context)=>{
                if(managerObj is Train destination)
                {
                    // Rejoin: the member returns through the source manager's real add
                    // receiver (native front/rear insertion, counted member, aggregate and
                    // manager-link bind), and its physical controls alias the source graph
                    // again. The application order is restored separately by the rejoin
                    // owner using the recorded pre-split indices.
                    if(ManagerMembership is not null&&
                        ManagerMembership.Owners.TryGetValue(destination,out var destinationOwner))
                        NativeManagerLifecycle<TrainVehicle,Train>.Add(destination,car,context,
                            destinationOwner.Lifecycle);
                    if(_vehicleRecords.TryGetValue(car,out var record))
                        record.Controls.SharedControls=destination.Physics.EngineControls.Controls;
                    return;
                }
                if(managerObj is not NativeManagerClone clone)
                    throw new InvalidDataException(
                        "The decoded rebind destination is not a composed manager owner.");
                if(clone.Members.Contains(car))return;
                if(!_cloneSourceOrder.TryGetValue(clone,out var order)||
                    !order.Any(entry=>ReferenceEquals(entry.Car,car)))
                    throw new InvalidDataException(
                        "Split clone '"+clone.Name+"' moved member '"+car.SourceKey+
                        "' without a recorded pre-split source index.");
                // Original native placement and new control+c direction writer.
                // Clone and ordinary members share one complete insertion law.
                InsertNativeMember(clone.Members,car,
                    member=>_splitServices?.Membership.Front(member),
                    member=>_splitServices?.Membership.Rear(member),
                    member=>ManagerMembership is not null&&
                        ManagerMembership.MemberState.TryGetValue(member,out var linkState)
                            ?linkState.ManagerLink:null);
                clone.State.MembershipSerial=CloneMembershipSerialNext();
                clone.State.PostPending=1;
                clone.State.Timer=2f;
                if(ManagerMembership is not null&&
                    ManagerMembership.MemberState.TryGetValue(car,out var memberState))
                {
                    memberState.ConnectedMode.Publish(clone.Mode);
                    if(memberState.Specification.Byte2cc==0)clone.State.DeclaredMemberCount++;
                }
                RecomputeCloneAggregate(clone);
                // Native membership move at split time: the moved car leaves the source
                // app/native manager roster. Kinematics remain world-owned (the movement
                // order is the compose-time all-car array and never re-derived from here).
                var source=clone.Source;
                // A clone can itself split. Remove already erased that car
                // from the immediate parent clone; its original Train is only
                // durable roster provenance and no longer contains the car.
                source.Vehicles.Remove(car);
            },
            // 0x1b26f4: publication parent on the vehicle +0x370 node to destination+0x14.
            PublishParent=(car,managerObj)=>{
                var destination=managerObj is NativeManagerClone clone?clone.PublicationOwner:null;
                NativeManagerPublication.Publish(car.PublicationHolder,destination,
                    static (parent,outgoing)=>{
                        outgoing.XBits=parent.XBits;
                        outgoing.YBits=parent.YBits;
                        outgoing.ZBits=parent.ZBits;
                    });
            },
            // 0x3d2bdc: DriverView view bind sets +0x2c0 and clears +0x298.
            BindView=(car,managerObj)=>{
                if(managerObj is NativeManagerClone clone)
                    _worldDriverView.BindView(clone.ManagerIdentity);
                else if(managerObj is Train train)
                    _worldDriverView.BindView(train.NativeIdentity);
            },
            // 0x585e44: DriverScript notify when the vehicle has a +0x374 object.
            NotifyDriverScript=(car,managerObj,previous)=>{
                if(car.DriverScript is NativeDriverScript driverScript)
                    driverScript.NotifyRebind(previous,managerObj);
            },
            // 0x90f008: loaded-subscription notify with retained old/new managers.
            NotifySubscriptions=(car,managerObj,previous)=>car.Subscriptions.NotifyRebind(previous,
                managerObj),
            Subscribed=car=>car.Subscriptions.Registered,
            MissingOwner=null,
        });
        // The decoded 0x543518 split owner assembled from real port owners: membership, the
        // manager clone (0x56e0e8), the +0x22c flags, the special-connected query, the anchor
        // record, the WorldList publisher (0x842598) and the world+0x814 deferred enqueue are
        // bound; the manager merge priority (0x51fb1c) is bound through ManagerMergePriority.
        _splitServices=new NativeManagerSplit.Services<TrainVehicle,object>
        {
            Membership=new NativeManagerMembership.Services<TrainVehicle,object>
            {
                Manager=car=>ManagerOfCar(car),
                // P2.2: the decoded 0x51fb1c manager selection (NativeManagerPriority.Get);
                // the pinned/init/mode sub-stores without recovered writers use their captured
                // values and are marked UNVERIFIED in the receipt.
                Priority=manager=>ManagerMergePriority(manager),
                Front=car=>car.SourceGeometry?.Motion?.Front is { } front&&
                    TryCarOfMotion(front,out var found)?found:null,
                Rear=car=>car.SourceGeometry?.Motion?.Rear is { } rear&&
                    TryCarOfMotion(rear,out var found)?found:null,
                FrontConnected=car=>car.Dynamics?.FrontPipeConnected??0,
                RearConnected=car=>car.Dynamics?.RearPipeConnected??0,
                Rebind=(car,manager)=>_rebindReceiver!.Apply(car,manager,null),
            },
            // Decoded 0x56e0e8: a full live-manager clone (measured field copy + seeds).
            Clone=CreateNativeManagerClone,
            ObjectFlags=car=>car.ObjectFlags.Value,
            // Decoded 0x522138: walk the connected chain excluding the previous member (the
            // same front/rear + end-byte rule as Transfer) and answer true when any visited
            // vehicle has +0x4fc != 0 or a +0x374 DriverScript object.
            HasSpecialConnected=(owner,previous)=>SplitSpecialConnected(owner,previous),
            // manager+0x124 word 0 is the target follow-up record's vehicle pointer.
            Anchor=managerObj=>{
                uint id=managerObj switch
                {
                    Train manager=>ManagerFollowup(manager).Target.VehicleId,
                    NativeManagerClone clone=>_cloneChains.TryGetValue(clone,out var chain)
                        ?chain.FollowupOwner.Target.VehicleId:clone.TargetRecord.VehicleId,
                    _=>throw new InvalidDataException("Split anchor has no native manager owner."),
                };
                if(id==0)return null;
                return _composeWorldVehicles.FirstOrDefault(car=>car.NativeIdentity==id);
            },
            // Decoded 0x842598: link the clone into the WorldList at the first free slot on
            // the kind's parity, or return -1 when it is already linked.
            PublishSplit=(_vehicle,manager)=>
            {
                if(manager is not NativeManagerClone clone)
                    throw new InvalidDataException(
                        "The split publisher expects a NativeManagerClone.");
                _worldRegistrationList.Attach(clone.WorldLink,clone.ManagerIdentity,clone.ClassMarker);
            },
            // Real store: the world+0x814 deferred-manager list the flush pass consumes.
            EnqueueDeferred=manager=>
            {
                if(manager is not NativeManagerClone clone||_deferredSplitClones.Contains(clone))
                    return;
                _deferredSplitClones.Add(clone);
                // The publication batch's deferred-split flush (0x75d7f4) owns the
                // world+0x814 list; record the enqueue in its real list as well.
                _publishBatch.DeferredSplits.Add(clone.ManagerIdentity);
                // The split already changed both managers' membership; refresh the follow-up
                // prefixes now so the next frame sees the new membership even if the flush
                // and the tick are split across a caller boundary.
                RefreshFollowupMaps();
            },
        };
        _couplerBreak=new NativeCouplerBreak(new NativeCouplerBreak.Services
        {
            // Decoded gate: admits when the permission object is absent/active-free/unrestricted.
            Admitted=(car,end)=>_worldPermission.Active==0||_worldPermission.Unrestricted!=0,
            SetPipeGate=(car,end,value)=>
            {
                if(car.Dynamics is not { } dynamics)
                    throw new InvalidDataException(
                        "No physics owner for break-endpoint gate car '"+car.SourceKey+"'.");
                if(car.SourceGeometry?.Motion is not {} motion)
                    throw new InvalidDataException("No motion owner for break-endpoint gate.");
                NativePhysicalConnection.SetConnected(motion,end==1,value,(front,raw)=>
                {if(front)dynamics.FrontPipeConnected=raw;else dynamics.RearPipeConnected=raw;});
                PhysicalMembership?.PublishPhysicalPeers();
            },
            ReciprocalEnd=(member,peer,end)=>
            {
                var memberMotion=member.SourceGeometry?.Motion ?? throw new InvalidDataException(
                    "No motion owner for break-endpoint car '"+member.SourceKey+"'.");
                var peerMotion=peer.SourceGeometry?.Motion ?? throw new InvalidDataException(
                    "No motion owner for break-endpoint peer '"+peer.SourceKey+"'.");
                var own=end==1?memberMotion.Front:memberMotion.Rear;
                if(!ReferenceEquals(own,peerMotion))
                    throw new InvalidDataException(
                        "Break-endpoint ends are not reciprocal for car '"+member.SourceKey+"'.");
                return ReferenceEquals(peerMotion.Rear,memberMotion)?2:1;
            },
            // NativeManagerSplit.Services is still unassembled; the mode-2 helper branch is
            // dormant until the +0xb5d setter exists, so this is a named preflight.
            // P2.1: the decoded split owner (0x543518) is assembled; bind it here so the
            // break endpoint 0x5437ec runs its real split instead of the named refusal.
            Split=(owner,peer,hasToken)=>NativeManagerSplit.Split(owner,peer,hasToken,_splitServices!),
            // The member +0x22c object flags word: real per-car store fed by the deferred-owner
            // retire effect (0x51fadc sets bit 30 after 16 frames).
            Flags=car=>car.ObjectFlags.Value,
            PostDecoupled=car=>
            {
                if(!_messageEndpoints.TryGetValue(car,out var endpoint))
                    throw new InvalidDataException(
                        "No composed message endpoint for decoupled car '"+car.SourceKey+"'.");
                endpoint.Send("Vehicle","Decoupled",0,0);
            },
            // 0x563950 is verified empty in the decode.
            ManagerHelper=_=>{ },
            Direction=car=>PhysicalMembership!.ControlOrientation(car),
            // P2.1: every Split/Services owner is assembled (see NativeManagerSplit.Services),
            // so the endpoint is admitted instead of failing before the split.
            MissingOwner=null,
        });
        foreach(var manager in live)
        {
            if(_audioResources.ContainsKey(manager))continue;
            _audioResources[manager]=new NativeManagerAudioResources();
            _trackAudioRequests[manager]=[];
        }
        _couplerBreakage=new NativeCouplerBreakage(new NativeCouplerBreakage.Services
        {
            FrontGuard=car=>car.SourceGeometry?.Motion is { Front: not null }&&
                car.Dynamics is { FrontPipeConnected: not 0 },
            RearGuard=car=>car.SourceGeometry?.Motion is { Rear: not null }&&
                car.Dynamics is { RearPipeConnected: not 0 },
            FrontStress=car=>car.SourceGeometry?.Motion?.FrontReadback??0d,
            RearStress=car=>car.SourceGeometry?.Motion?.RearReadback??0d,
            CompressionLimit=car=>car.Spec.MaxCompressionStressN,
            ExpansionLimit=car=>car.Spec.MaxExpansionStressN,
            ManagerTimer=car=>CouplerBreakageManagerState118(car).Timer,
            // Decoded 0x545b30 effect: "Vehicle"/"Coupler breakage" to the member's own
            // identity, then "Vehicle"/"Coupler breakage notify" to destination 0, both through
            // the per-member endpoint (member+0x218, identity +0x228, router +0x230).
            SendBreakMessages=(car,_end)=>
            {
                if(!_messageEndpoints.TryGetValue(car,out var endpoint))
                    throw new InvalidDataException(
                        "No composed message endpoint for car '"+car.SourceKey+"'.");
                endpoint.Send("Vehicle","Coupler breakage",endpoint.Identity,0);
                endpoint.Send("Vehicle","Coupler breakage notify",0,0);
            },
            ClearDccDemand=car=>CouplerBreakageManagerState118(car).Demand=0f,
            BreakEndpoint=(train,car,end)=>
            {
                var motion=car.SourceGeometry?.Motion ?? throw new InvalidDataException(
                    "No motion owner for break-endpoint car '"+car.SourceKey+"'.");
                var peerMotion=end==1?motion.Front:motion.Rear;
                if(peerMotion is null||!TryCarOfMotion(peerMotion,out var peer))
                    throw new InvalidDataException(
                        "Break endpoint on car '"+car.SourceKey+"' end "+end+" has no composed "+
                        "reciprocal peer.");
                ApplyCouplerBreak(train,car,peer,end);
            },
            ClearCapability=(car,end)=>
            {
                if(car.Dynamics is { } dynamics)
                    dynamics.CouplerCapabilities&=~(1<<(end-1));
            },
            ClearIntegrity=car=>
            {
                car.Dynamics?.Air?.OnCouplerBreakage();
            },
            // Original545b30 formats the consist_id and invokes World42dcb4;
            // actual captured observer3d56a4 updates driver-UI text history.
            // The event wrapper retains a separate legacy component Mail API.
            ConsistEvent=(car,ends)=>(_breakageEvent??
                throw new InvalidOperationException("The world breakage event sink is not installed.")).Post(
                NativeManagerIdentityOf(car),car.Name,ends),
            // P2.2: the mode-2 gate store (vehicle+0xb5d, NativeVehicleModeGate.Receiver
            // via the decoded SetCouplerBreakageEnabled owner) and the break endpoint are bound;
            // the captured state simply never enables the branch (mode 1, +0xb5d 0).
            MissingOwner=null,
        });
        var worldOrder=allCars;
        // The compose-time car roster, retained for a split clone's source iterator: its
        // classifications table must cover every registry vehicle (the iterator can walk a
        // car that now belongs to another manager), exactly as the source manager's
        // compose-time snapshot does.
        _composeWorldVehicles=worldOrder;

        if(_identityPool is null)
            throw new InvalidOperationException(
                "Bind the object identity pool before composing the native world.");
        if(_identityPool.Ceiling==0u)
            throw new InvalidOperationException(
                "The identity pool's seed is zero: the floor producer (the scene's session "
                +"id ceiling artifact) is missing, and allocating from zero would collide "
                +"with unrecorded predecessor ids.");
        foreach(var car in worldOrder)
            if(car.NativeIdentity==0)car.NativeIdentity=_identityPool.Allocate();
        // The manager graph per manager: created with the identity so the manager's
        // blocking rows, membership serial and declared count have an owner from the
        // first world install onward.
        foreach(var train in live)
            train.NativeManager??=new NativeManagerControlGraph();

        // Movement services bound from the live rosters: the admission filter and
        // failure state are the real per-car stores, so the stop/violation/failure
        // receivers write exactly the state the movement pump later reads back.
        var carLimits=new Dictionary<TrainVehicle,NativeMovementLimits>();
        var carFailures=new Dictionary<TrainVehicle,NativeTraversalFailure.State>();
        // Per-train native contacts, keyed per car for the pump's post-commit route.
        var carContacts=new Dictionary<TrainVehicle,NativeManagerTrackContacts>();
        foreach(var roster in Trains.Select(ManagerContactRoster))
        {
            var contacts=roster.Contacts;
            foreach(var pair in roster.Limits)
            {
                carLimits.Add(pair.Key,pair.Value);
                carFailures.Add(pair.Key,roster.Failures[pair.Key]);
                carContacts.Add(pair.Key,contacts);
            }
        }
        NativeMovementLimits LimitOf(TrainVehicle car)
            =>carLimits.TryGetValue(car,out var limit)
                ?limit
                :throw new InvalidDataException("No roster filter for a movement vehicle.");
        // World-level per-car source/query owners, created from the SAME limit and failure
        // stores the movement pump filters on. A car later moved between managers by an
        // application coupling resolves this one object from its new manager.
        BuildWorldSourceOwners(worldOrder,carLimits,carFailures);
        // The contact transitions route into the engine log: the composition's
        // observable sink, the same receiver the host check exercises, and the
        // LeaveTrack erase through the component's real path.
        void RecordContacts(NativeManagerTrackContacts contacts)
        {
            contacts.Update((track,name)=>DebugLog.Add(DebugSeverity.Info,"pump-contact",name),
                (kind,_)=>DebugLog.Add(DebugSeverity.Info,"pump-contact",kind));
        }

        var movement=new NativeProductionMovement.Services
        {
            WorldOrder=()=>worldOrder,
            PrepareGeometry=(car,geometry)=>{
                if(!float.IsFinite(geometry.Speed))throw new InvalidDataException("Nonfinite movement geometry speed");
                if(!float.IsFinite(geometry.Coordinate.Distance))throw new InvalidDataException("Nonfinite movement geometry distance");
                car.SourceGeometry=geometry;
            },
            Limits=LimitOf,
            Stop=(car,rear)=>
            {
                var limit=LimitOf(car);
                if(rear)limit.RearEnabled=true;else limit.FrontEnabled=true;
            },
            Violation=(car,rear)=>
            {
                var limit=LimitOf(car);
                if(rear){limit.RearEnabled=true;limit.RearSpeed=float.MaxValue;}
                else{limit.FrontEnabled=true;limit.FrontSpeed=float.MaxValue;}
            },
            TraversalFailure=ApplyNativeTraversalDerailment,
            PhysicsCommit=(car,momentum,time)=>
            {
                if(_controlOwners.TryGetValue(car,out var controls)&&controls.Steam is {} steam)
                    steam.SetMomentumAndAdvance(momentum,time);
            },
            AfterCommit=car=>
            {
                if(!carContacts.TryGetValue(car,out var contacts))
                    throw new InvalidDataException("No roster contacts for a movement vehicle.");
                RecordContacts(contacts);
            },
        };

        if(objects is null)
            throw new NotSupportedException(
                "No producer bound for the gate-1 object services: the composition needs the "
                +"assembled NativeManagerSourceServices<TrainVehicle>.ObjectServices (identity, "
                +"flags, signal policy feed, notifications, speed and contract owners) to build "
                +"the per-manager chains.");
        _objectServices=objects;

        // Bound for real: the world pause state and the frame preparation that writes it
        // from the caller's actual pause input.
        var worldState=new NativeTrainManagerSchedule<TrainVehicle>.WorldState();
        _worldState=worldState;
        if(_secondPostInputs?.DeferredSlot is { } deferredSlotFactory)
            foreach(var deferredTrain in live)
                _deferredSlots[deferredTrain]=deferredSlotFactory(deferredTrain);
        foreach(var train in live)
            _trainManagers.Add(CreateTrainManagerRecord(train,worldState,buildRecords:true));
        // The native consist/coupling walk (0x5323a0 -> 0x51fc78 SetManager) binds every
        // placed member's manager link before the first post frame; the port's equivalent
        // owner is this install step over the actual live membership.
        foreach(var boundTrain in live)
            foreach(var boundCar in boundTrain.Vehicles)
                if(ManagerMembership.MemberState.TryGetValue(boundCar,out var boundState))
                    boundState.ManagerLink.Bind(boundTrain.NativeIdentity);
        // Fill the decoded follow-up maps now that every manager's control owners exist.
        BuildFollowupMaps(live);
        // The application roster is the authority for which ends are coupled; record it once
        // so a later coupling/uncoupling can publish exactly the changed ends (no initial
        // transition, no load-time slack event).
        SeedCouplerPeers(live);
        // The application coupling/uncoupling reconciliation moves members between managers
        // through the real native lifecycle receivers; each moved car must then alias its new
        // manager's shared controls or the manager main's chain check would refuse the frame.
        ManagerMembership.MemberAdded=RebindMembershipMember;
        // World-level owners for the inline empty-manager path: the world+0xbc0 controller
        // store (captured inactive), the world+0xbb8 DriverView, the receiver chain used by
        // the synchronous Cleanup send and the world posted-message router for the queued
        // Deleted broadcast.
        _worldMessageRouterOwner=new NativeMessageRouter();
        _worldMessageRouter=new NativePostedMessages(_worldMessageRouterOwner.Services);
        _driverMessageEvents=new NativeWorldDriverMessages();
        _breakageEvent=new NativeConsistBreakageEvent(NativeConsistBreakageEvent.WorldEventIdentity,
            _worldMessageRouterOwner,_driverMessageEvents);
        var worldSync=new NativeManagerSynchronousSend(_worldReceivers.Services);
        _worldSynchronousSend=worldSync;
        foreach(var emptyTrain in live)
            EnsureTrainEmptyStep(emptyTrain);
        var world=new NativeProductionWorld.Services
        {
            WorldState=worldState,
            Movement=movement,
            // Dynamic manager order: live Train managers then the active split-clone
            // managers the world+0x814 flush promoted. A retired clone leaves the list and
            // the world's validation stops stepping it.
            // build97-fix6: the same order (live Train managers, then the promoted clone managers) built with plain
            // loops; this runs for every manager lookup, many times per world step on routes with junction occupancy.
            ManagerOrder = SourceManagerOrder98,
            // A manager record is admitted only when it is the active record the composition
            // created for that very clone; a foreign/duplicated clone record is reported.
            AdmitManager=manager=>manager.Clone is null||
                (_cloneWorldManagers.TryGetValue(manager.Clone,out var record)&&
                 ReferenceEquals(record,manager)),
            PrepareFrame=dt=>
            {
                _lastFrameDt=dt;
                // The decoded target setters' port producer: bind the script autopilot target
                // as a new-command edge before this frame's manager rows run.
                SyncScriptTargets();
                worldState.PausedPhase=(byte)(paused()?1:0);
            },
            // Decoded frame order between the world Move phase and the manager rows: the
            // committed per-car momentum/mass pair is the +0x410 store the manager main
            // (manager+0x1e8 shared speed) and the channel publication read. Enabled by the
            // normal session's readback bridge (see PublishCommittedSpeedsEnabled): research
            // hosts predating the readback keep their fixture semantics, because they set
            // manager mode 1 and drive cars above the SecondPost derail-warning gate whose
            // geometry producer is unbound.
            AfterMovement=PublishCommittedSpeedsIfEnabled,
            // Native frame completion: the driver increments its per-frame count 0xf12f74
            // (0x360190) and the host owns the frame stamp 0xf26458. The publication batch
            // beyond these owners is not assembled yet and is named separately below.
            PublishFrame=_=>
            {
                if(_frameCount is null)
                    throw new NotSupportedException(
                        "No producer bound for the native frame count (global 0xf12f74, "+
                        "incremented by 0x360190 once per completed frame).");
                if(_frameStampCounter is null)
                    throw new NotSupportedException(
                        "No producer bound for the host frame stamp counter (native 0xf26458) "+
                        "that SecondPost stamps into specification frame +0x34.");
                _frameCount.Advance();
                _frameStampCounter.Advance();
                // Decoded driver order after the frame count: the publication batch.
                _frameTime.Advance(_lastFrameDt);
                bool measure=NativeWorld?.MeasureFrameTimings83==true;
                long stamp=measure?System.Diagnostics.Stopwatch.GetTimestamp():0;
                AdvanceNativeVehicleAnimations(_frameTime.Seconds,_lastFrameDt);
                double animation=measure?System.Diagnostics.Stopwatch.GetElapsedTime(stamp).TotalMilliseconds:0;
                stamp=measure?System.Diagnostics.Stopwatch.GetTimestamp():0;
                AdvanceNativeCabVisuals(_lastFrameDt);
                double cab=measure?System.Diagnostics.Stopwatch.GetElapsedTime(stamp).TotalMilliseconds:0;
                stamp=measure?System.Diagnostics.Stopwatch.GetTimestamp():0;
                _publishBatch.MeasureFrameTimings83=measure;
                _publishBatch.Run(_lastFrameDt,(float)_frameTime.Seconds);
                LastPublicationTimings83=new(){VehicleAnimation=animation,CabVisuals=cab,
                    PublicationOwners=measure?System.Diagnostics.Stopwatch.GetElapsedTime(stamp).TotalMilliseconds:0,
                    SignalOwners=_publishBatch.LastSignalMs83};
            },
            // World tick's retire-set pass (0x413b1c over the world+0xcc0 std::set): a real
            // owner whose captured set is empty, so normal play ages nothing.
            RetireDeferredOwners=_=>{ _deferredOwnerQueue.Retire(); },
            EmptyManager=(train,dt)=>_emptySteps[train].Run(
                train.Physics.EngineControls.Graph.State),
            // The decoded manager release receiver (0x571b08): when the frame observes a
            // live manager consumed, defer every member (0x5467f0) in native container order
            // and commit the manager's Train/Cleanup message. This is the only producer.
            ManagerRelease=train=>{ _=ReleaseManager(train); },
        };
        var installed=InstallNativeWorld(world);
        BindQuickDriveAdmission((plan,controls)=>PrepareQuickDriveComposition(plan,controls,
            carLimits,carFailures,carContacts,()=>worldOrder,order=>worldOrder=order.ToArray()));
        return installed;
    }

    /// <summary>The per-manager native contacts plus the runtime identities the
    /// contacts key on. Requires allocated identities at build time: a manager or a
    /// consist car without one would silently key zero into the contact table, and a
    /// zero manager identity in the original participates in machinery, so the build
    /// refuses instead.</summary>
    public sealed record NativeManagerVehicleRoster(
        IReadOnlyDictionary<TrainVehicle,NativeMovementLimits> Limits,
        IReadOnlyDictionary<TrainVehicle,NativeTraversalFailure.State> Failures)
    {
        public NativeManagerVehicleRoster(IReadOnlyList<TrainVehicle> cars)
            :this(cars.ToDictionary(v=>v,_=>new NativeMovementLimits()),
                  cars.ToDictionary(v=>v,v=>NativeTraversalFailureOwner.CreateState(v.SourceGeometry??
                      throw new InvalidDataException("Failure admission requires the real source geometry owner."))))
        { }
    }

    /// <summary>The manager roster extended with its runtime identity and the real
    /// track-contacts owner keyed by it. Manager and car identities come from the
    /// world's identity pool (allocate-once), so rebuilding the roster returns the
    /// same identities rather than fresh ones.</summary>
    public sealed record NativeManagerContactRoster(
        uint ManagerIdentity,
        NativeManagerTrackContacts Contacts,
        IReadOnlyDictionary<TrainVehicle,NativeMovementLimits> Limits,
        IReadOnlyDictionary<TrainVehicle,NativeTraversalFailure.State> Failures);

    /// <summary>The per-manager vehicle roster: real limits and failure states for
    /// every consist car, built from the train itself and validated against the
    /// installed world's member order.</summary>
    public NativeManagerVehicleRoster ManagerVehicleRoster(Train train)
    {
        ArgumentNullException.ThrowIfNull(train);
        if(PhysicalMembership is null)
            throw new InvalidOperationException("Authored geometry must publish physical membership first.");
        var roster=new NativeManagerVehicleRoster(train.Vehicles);
        // Validation the original's own stores imply: every consist car owns both
        // owners before any scan runs against it.
        foreach(var car in train.Vehicles)
        {
            if(!roster.Limits.TryGetValue(car,out var limits))
                throw new InvalidOperationException("Roster lost a consist car's admission filter.");
            if(!roster.Failures.TryGetValue(car,out var failure))
                throw new InvalidOperationException("Roster lost a consist car's failure state.");
            if(limits is null||failure is null)
                throw new InvalidOperationException("Consist car native owners must be constructed, not defaulted.");
        }
        return roster;
    }

    /// <summary>Build the contacts roster: requires the identity pool bound and each
    /// consist car already allocated. The manager's own identity is allocated once
    /// and cached on the consist, so repeated rosters key the same manager id into
    /// the contact table - the original's machinery keys a stable manager id.</summary>
    public NativeManagerContactRoster ManagerContactRoster(Train train)
    {
        ArgumentNullException.ThrowIfNull(train);
        if(_identityPool is null)
            throw new InvalidOperationException(
                "Bind the identity pool before building the contacts roster.");
        foreach(var car in train.Vehicles)
            if(car.NativeIdentity==0)
                throw new InvalidOperationException(
                    "Allocate vehicle identities before building the contacts roster: "
                    +"a zero-keyed car would register contacts the machinery cannot trace.");
        if(train.NativeIdentity==0)
            train.NativeIdentity=_identityPool.Allocate();
        var roster=ManagerVehicleRoster(train);
        return new(train.NativeIdentity,new NativeManagerTrackContacts
            {Identity=train.NativeIdentity},
            roster.Limits,roster.Failures);
    }

    private NativeObjectIdentityAllocator? _identityPool;
    private readonly NativeWorldDriverMode _worldDriverMode=new();
    private readonly Dictionary<TrainVehicle,NativeMemberMotionSample> _motionSamples=[];

    private readonly Dictionary<TrainVehicle,NativeVehicleMotionFlags> _motionFlags=[];
    private readonly Dictionary<TrainVehicle,NativeVehicleDerailState> _derailStates=[];
    private readonly Dictionary<TrainVehicle,NativeVehicleFlagPublication> _flagPublications=[];

    private readonly Dictionary<TrainVehicle,NativeMemberPostTime> _postTimes=[];
    private readonly Dictionary<TrainVehicle,NativeMemberProductMass> _productMasses=[];
    private readonly Dictionary<TrainVehicle,NativeVehicleSoundGate> _soundGates=[];
    private readonly Dictionary<TrainVehicle,NativeMemberSpeedSound> _speedSounds=[];
    private readonly Dictionary<TrainVehicle,NativeActorAudioAdmission> _audioAdmissions=[];
    private readonly Dictionary<TrainVehicle,NativeEngineControlsState> _engineControls=[];
    private readonly Dictionary<TrainVehicle,NativeMemberSoundChannels> _soundChannels=[];
    // member+0x43c, one per member: the engine-sound stepped peak-hold SecondPost's
    // force-enabled step 9 advances (setter 0x51dc90 / reader 0x51de18). Created at
    // composition with the captured period and the frame time, exactly the native
    // constructor's scene-load state (0x51db80).
    private readonly Dictionary<TrainVehicle,NativeMemberSteppedLevel> _steppedLevels=[];
    private long _steppedLevelUpdates;
    private long _steppedLevelForcePathUpdates;
    private readonly Dictionary<TrainVehicle,NativeMemberVoices> _voices=[];
    private readonly Dictionary<TrainVehicle,NativeGapSigns> _gapSigns=[];
    // The application membership's coupler adjacency at the last reconciliation
    // (front/rear peer), the authority the coupling/uncoupling command publishes into the
    // native per-member peer pointers. Seeded at composition from the authored roster.
    private readonly Dictionary<TrainVehicle,(TrainVehicle? Front,TrainVehicle? Rear)>
        _couplerPeers=[];
    private int _couplerGapSignChanges;
    private int _couplerCommandGapSignChanges;
    private int _couplerSlackRequests;
    private int _couplerSlackGateRefusals;
    private readonly Dictionary<TrainVehicle,NativePreviousAttitude> _previousAttitudes=[];
    private readonly Dictionary<TrainVehicle,NativeMemberSway> _sways=[];
    private readonly Dictionary<TrainVehicle,NativeAnnouncementSound> _announcements=[];
    private readonly Dictionary<TrainVehicle,NativeEngineSound> _engineSounds=[];
    private readonly Dictionary<TrainVehicle,NativeMemberSteamSound> _steam=[];
    private readonly Dictionary<TrainVehicle,NativeVehicleMessageEndpoint> _messageEndpoints=[];
    private readonly Dictionary<TrainVehicle,NativeDeferredOwnerRecord> _deferredVehicles=[];
    // The decoded manager release receiver (0x571b08) defers only the members of the manager
    // it is releasing; this transient set is the release context the per-vehicle deferral
    // (0x5467f0) checks, so an arbitrary AddDeferredVehicle call is refused.
    private readonly HashSet<TrainVehicle> _releasingMembers=[];
    private int _managerReleases;
    private int _managerReleaseCleanupMessages;
    private uint[] _lastReleasedMemberIdentities=[];
    // The durable manager-release context (native 0x571b08). A deferred-owner set can only be
    // produced by a release, so the continuation captures these events alongside the set and
    // the restore validates the elements against them instead of silently re-running a release.
    private readonly List<NativeManagerReleaseEvent> _managerReleaseEvents=[];
    private int _deferredDispatchCount;
    private int _deferredRetireDispatches;
    private NativeCouplerBreak? _couplerBreak;
    private NativeConsistBreakageEvent? _breakageEvent;
    private NativeWorldDriverMessages? _driverMessageEvents;
    public NativeWorldDriverMessages DriverMessageEvents=>_driverMessageEvents??
        throw new InvalidOperationException("Compose the source world before using driver messages.");
    private readonly Dictionary<Train,uint> _managerIdentities=[];
    private Func<NativeManagerProductionServices<TrainVehicle>.Camera?>? _driverCamera;
    private NativeManagerSplit.Services<TrainVehicle,object>? _splitServices;
    private readonly List<NativeManagerClone> _deferredSplitClones=[];
    private IReadOnlyList<TurntableRecord> _trackLineOwnerRecords=[];
    private readonly List<NativeManagerClone> _activeCloneManagers=[];
    // Split clones as first-class managers: the manager record the world steps, the
    // per-car production records (a clone view over the same physical owners), the
    // source order snapshot used to restore the exact rejoin order, and the clone's
    // own follow-up/empty/retire/audio/script owners.
    private readonly Dictionary<NativeManagerClone,NativeProductionWorld.Manager> _cloneWorldManagers=[];
    private readonly Dictionary<NativeManagerClone,NativeManagerProductionServices<TrainVehicle>> _cloneChains=[];
    private readonly Dictionary<NativeManagerClone,ManagerChainOwners> _cloneChainOwners=[];
    private readonly Dictionary<NativeManagerClone,List<(TrainVehicle Car,int Index)>> _cloneSourceOrder=[];
    private readonly Dictionary<NativeManagerClone,NativeEmptyManagerStep> _cloneEmptySteps=[];
    private readonly Dictionary<NativeManagerClone,NativeScriptOwnerRegistry> _cloneScriptOwners=[];
    private readonly Dictionary<NativeManagerClone,NativeMessageRouter> _cloneMessageRouters=[];
    private readonly Dictionary<NativeManagerClone,NativePostedMessages> _cloneMessageRoutersPosted=[];
    private readonly Dictionary<NativeManagerClone,NativeManagerAudioResources> _cloneAudioResources=[];
    private readonly Dictionary<NativeManagerClone,List<NativeTrackAudioRequest>> _cloneTrackAudioRequests=[];
    private readonly Dictionary<NativeManagerClone,NativeManagerDeferredSlot> _cloneDeferredSlots=[];
    private readonly HashSet<NativeManagerClone> _retiredCloneManagers=[];
    private readonly Dictionary<NativeManagerClone,(int Cleanup,int Deleted)> _cloneRetirementMessages=[];
    private NativeManagerSynchronousSend? _worldSynchronousSend;
    private int _cloneCleanupMessages;
    private int _cloneDeletedMessages;
    // The composed Train manager records, in world order. A legacy uncouple's detached Train
    // is appended at run time through AddNativeTrainManager; a consumed manager is filtered
    // out by the world's dynamic order (it is not removed, because its owners are retained).
    private readonly List<NativeProductionWorld.Manager> _trainManagers=[];
    private IReadOnlyList<NativeProductionWorld.Manager> _sourceManagerOrder98 = [];

    private IReadOnlyList<NativeProductionWorld.Manager> SourceManagerOrder98()
    {
        var existing = _sourceManagerOrder98;
        int index = 0;
        foreach (var manager in _trainManagers)
        {
            if (manager.Train is not { Consumed: false }) continue;
            if (index == existing.Count || !ReferenceEquals(existing[index++], manager))
                return RefreshSourceManagerOrder98();
        }
        foreach (var clone in _activeCloneManagers)
        {
            if (!_cloneWorldManagers.TryGetValue(clone, out var manager)) continue;
            if (index == existing.Count || !ReferenceEquals(existing[index++], manager))
                return RefreshSourceManagerOrder98();
        }
        return index == existing.Count ? existing : RefreshSourceManagerOrder98();
    }

    private IReadOnlyList<NativeProductionWorld.Manager> RefreshSourceManagerOrder98()
    {
        var order = new List<NativeProductionWorld.Manager>(_trainManagers.Count + _activeCloneManagers.Count);
        foreach (var manager in _trainManagers)
            if (manager.Train is { Consumed: false }) order.Add(manager);
        foreach (var clone in _activeCloneManagers)
            if (_cloneWorldManagers.TryGetValue(clone, out var manager)) order.Add(manager);
        return _sourceManagerOrder98 = order.AsReadOnly();
    }
    // The per-car production record built once at composition; a clone manager reuses it
    // and only swaps the shared-controls owner of its tick wrapper.
    private readonly Dictionary<TrainVehicle,NativeManagerProductionServices<TrainVehicle>.Vehicle> _vehicleRecords=[];
    // World-level per-car source/query owners shared by every manager. A car moved between
    // managers by an application coupling/uncoupling keeps ONE owner object: the manager
    // chain validates that its main and query services name the same owner, and the movement
    // pump's limit/failure stores must stay the same objects the car was composed with.
    private readonly Dictionary<TrainVehicle,NativeManagerSourceServices<TrainVehicle>.Vehicle> _worldSourceOwners=[];
    // The authored registry that currently covers each car (its owning manager's registry).
    // The source owner's HasRegistry reads this live map, so a coupled car is registered in
    // its new manager's registry instead of the consumed manager's.
    private readonly Dictionary<TrainVehicle,NativeTrackObjectRegistry> _carRegistries=[];
    // The authored registry each Train manager published at composition; a clone manager's
    // source iterator must walk the same authored route registry.
    private readonly Dictionary<Train,NativeTrackObjectRegistry> _managerRegistries=[];
    private IReadOnlyList<TrainVehicle> _composeWorldVehicles=[];
    private readonly NativeWorldRegistrationList _worldRegistrationList=new();
    private int _cloneMembershipSerial;
    private uint _cloneIdentityBase;
    private NativeManagerRebindReceiver? _rebindReceiver;
    private readonly Dictionary<Train,(int Edge,float S,string? Kind,string? ObjectId,
        uint? Pointer)?> _lastScriptTargets=[];
    private int _scriptTargetSyncs;
    private readonly Dictionary<TrainVehicle,NativeCouplerSlackSound> _slackSounds=[];
    private NativeSecondPostInputs? _secondPostInputs;
    private NativeAudioSeam? _audioSeam;
    private NativeTrackStretchGateTable? _stretchGates;
    private NativeCouplerBreakage? _couplerBreakage;
    private NativeFrameTime _frameTime=new();
    private float _lastFrameDt=1f/60f;
    internal NativeFrameTimings83 LastPublicationTimings83 {get;private set;}
    private NativeWorldPublicationBatch _publishBatch=new();
    private readonly Dictionary<Train,NativeManagerAudioResources> _audioResources=[];
    private readonly Dictionary<Train,List<NativeTrackAudioRequest>> _trackAudioRequests=[];
    private readonly Dictionary<TrainVehicle,NativeMemberBogeyList> _bogeyLists=[];
    private readonly Dictionary<Train,NativeManagerDeferredSlot> _deferredSlots=[];
    private readonly Dictionary<TrainVehicle,NativeVehicleControlOwner> _controlOwners=[];
    private readonly Dictionary<Train,NativeMessageRouter> _messageRouters=[];
    private readonly Dictionary<Train,NativePostedMessages> _messageRoutersPosted=[];
    private readonly Dictionary<Train,NativeEmptyManagerStep> _emptySteps=[];
    private readonly Dictionary<Train,NativeScriptOwnerRegistry> _scriptOwners=[];
    private readonly Dictionary<Train,Func<float,NativeManagerSourceServices<TrainVehicle>.Cursor>> _speedQueries=[];
    private readonly NativeWorldPermission _worldPermission=new();
    private readonly NativeWorldDriverView _worldDriverView=new(){Present=true};
    private readonly NativeMessageReceiverRegistry _worldReceivers=new();
    private readonly NativeThresholdReferenceRegistry _thresholdReferences=new();
    private NativeMessageRouter? _worldMessageRouterOwner;
    private NativePostedMessages? _worldMessageRouter;
    private readonly Dictionary<uint,NativeConsistFollowup.Vehicle> _followupVehicles=[];
    private readonly Dictionary<uint,IReadOnlyList<uint>> _followupMemberships=[];
    private NativeTrainManagerSchedule<TrainVehicle>.WorldState? _worldState;
    // SecondPost's decoded inputs whose producers are not assembled yet: the queued-time
    // list (member+0x390) and the global frame stamp (native 0xf26458). They stay null
    // unless the caller supplies a real owner; SecondPost names them instead of defaulting.
    private Func<TrainVehicle,double>? _productMassProvider;
    private Func<uint>? _frameStampProvider;
    private NativeFrameStampCounter? _frameStampCounter;
    private NativeFrameCount? _frameCount;
    private readonly NativeDeferredOwnerQueue _deferredOwnerQueue=new();

    // manager+0x94: the script-owner wrapper the driver policy and the post phase's
    // deferred readiness query both read. One instance per manager.
    private readonly NativeScriptOwnerReference _driverOwner=new();
    private NativeManagerSourceServices<TrainVehicle>.ObjectServices? _objectServices;
    private NativeMapObjectIdentityMap? _mapObjectIdentities;
    // The authored route objects this session places into every manager's registry: signals,
    // tracksides and speedboards, each with its own authored coordinate and recovered word.
    // Bound by the normal session before composition so the manager main scanner walks the
    // route, not only the vehicles.
    private IReadOnlyList<NativeAuthoredPlacement> _authoredTrackObjects=[];
    private readonly Dictionary<NativeMotionVehicle,TrainVehicle> _motionCars=[];
    private int _registryCoordinatePublications;
    private readonly Dictionary<Train,NativeManagerProductionServices<TrainVehicle>> _managerChains=[];

    /// <summary>Bind the authored route objects the manager registries/iterators must walk.
    /// Called once by the normal session before composition; a second bind is refused so two
    /// object tables cannot fork the scanner's classification domain.</summary>
    public void BindAuthoredTrackObjects(IReadOnlyList<NativeAuthoredPlacement> trackObjects)
    {
        ArgumentNullException.ThrowIfNull(trackObjects);
        if(_authoredTrackObjects.Count!=0)
            throw new InvalidOperationException(
                "Authored track objects are already bound to this composition.");
        _authoredTrackObjects=trackObjects.ToArray();
    }

    /// <summary>The registry coordinate publications performed by moving cars (the decoded
    /// 0x4b9788 registration): the scanner's entry for a car follows its real movement.</summary>
    public int RegistryCoordinatePublications=>_registryCoordinatePublications;

    /// <summary>The composed per-manager chains, for acceptance evidence (each chain exposes
    /// its source services' scan/notification counters).</summary>
    public IReadOnlyCollection<NativeManagerProductionServices<TrainVehicle>> ManagerChains
        =>_managerChains.Values;

    /// <summary>One manager's composed chain (acceptance/diagnostics).</summary>
    public NativeManagerProductionServices<TrainVehicle> ManagerChain(Train train)
        =>_managerChains.TryGetValue(train,out var chain)?chain:
            throw new InvalidDataException("No composed manager chain for '"+train.Name+"'.");

    /// <summary>The scene-load map-object identity ledger the composition routes its
    /// script Trackside/Buildable/JunctionBase targets through (null before composition).
    /// It is the same owner the assembled ObjectServices identity/position closures read,
    /// so a target id and its +0x68 pose cannot come from two maps.</summary>
    public NativeMapObjectIdentityMap? MapObjectIdentities => _mapObjectIdentities;

    /// <summary>The live object-identity pool, bound before composition and
    /// allocated from at world install. The window binds it from the save's
    /// persisted ceiling on continuation, or from the scene's session id ceiling
    /// artifact on a first run.</summary>
    public NativeObjectIdentityAllocator? IdentityPool => _identityPool;

    /// <summary>The native frame count owner the session installed (null before composition).</summary>
    public NativeFrameCount? FrameCountOwner => _frameCount;

    /// <summary>The host frame stamp owner the session installed (null before composition).</summary>
    public NativeFrameStampCounter? FrameStampOwner => _frameStampCounter;

    public void BindIdentityPool(NativeObjectIdentityAllocator pool)
    {
        ArgumentNullException.ThrowIfNull(pool);
        if(_identityPool is not null)
            throw new InvalidOperationException("The identity pool is already bound.");
        if(Trains.SelectMany(t=>t.Vehicles).Any(v=>v.NativeIdentity!=0))
            throw new InvalidOperationException(
                "Vehicles already carry native identities; rebinding the pool would fork them.");
        _identityPool=pool;
    }

    /// <summary>Build and publish the train's registry from current source geometry,
    /// with registration receivers backed by the decoded region subscriber walk once
    /// bound by the window. Every consist car's entry lands published into the node
    /// owning its coordinate, verified after the fact: publication is real only when
    /// the entries carry their node back.</summary>
    public NativeTrackObjectRegistry ManagerRegistryPublication(Train train,
        NativeAuthoredRouteBinding route,IReadOnlyList<TrainVehicle>? members=null)
    {
        ArgumentNullException.ThrowIfNull(train);
        ArgumentNullException.ThrowIfNull(route);
        if(_identityPool is null)
            throw new InvalidOperationException(
                "Bind the identity pool before publishing the registry.");
        IReadOnlyList<TrainVehicle> cars=members??train.Vehicles;
        var listener=new NativeRegionListenerOwner();
        foreach(var car in cars)
            listener.Subscribe(car.NativeIdentity!=0
                ?car.NativeIdentity
                :throw new InvalidOperationException(
                    "Allocate vehicle identities before registry publication."));
        var registration=new NativeSourceRegistryFactory.RegistrationServices
        {
            // The decoded remove/insert receiver walks the subscriber ring and marks
            // each member with the change flag; Context reflects the region's per-node
            // context word. These bind the decoded behavior, not fixtures.
            HasContext=_=>listener.HasContext(0),
            Phase=(_,_)=>listener.NotifyWithoutReceipt(1),
            Context=(_,_)=>listener.NotifyWithoutReceipt(1),
            Notify=_=>listener.NotifyWithoutReceipt(1),
        };
        return NativeSourceRegistryFactory.Build(route,
            cars.ToList(),registration,_authoredTrackObjects,ValidateQuickDriveVehicleOrigin,
            NativeDetachedRestoreAdmitted);
    }

    /// <summary>Build one manager's source/query services from the authored world and the
    /// assembled object services.
    ///
    /// This is the last input the per-manager chain needs besides its thirty Services
    /// members: the authored route registry (published through the decoded region
    /// subscriber walk), the iterator built over that registry, the manager's live
    /// carriage list and each car's authored geometry. Everything comes from owners this
    /// composition already bound; nothing is fabricated. The physical failure/limit stores
    /// are the manager's real roster (allocated once with the manager identity).</summary>
    public NativeManagerSourceServices<TrainVehicle> ManagerSourceServices(Train train,
        NativeManagerSourceServices<TrainVehicle>.ObjectServices objects)
    {
        ArgumentNullException.ThrowIfNull(train);
        ArgumentNullException.ThrowIfNull(objects);
        if(AuthoredGeometry is null)
            throw new InvalidOperationException(
                "Authored geometry must be bound before the manager source services.");
        if(_identityPool is null)
            throw new InvalidOperationException(
                "Bind the identity pool before the manager source services.");
        var roster=ManagerContactRoster(train);
        var route=AuthoredGeometry.Route;
        var registry=ManagerRegistryPublication(train,route);
        // The authored registry a clone manager's source iterator must walk: the same
        // route registry the source manager published, not a rebuilt fitted-domain table.
        _managerRegistries[train]=registry;
        var sourceGeometry=AuthoredGeometry.Geometry;
        // fix6: the query scan shares the manager's own +0x1e4 length cache (Graph.Length), which
        // membership add/remove resets, as the original does. A private cache kept the length first
        // measured, so after coupling a trigger under the added cars more than ~20 m behind the old
        // tip counted as left (Local Passenger Service S1 P1 never saw the stopped train).
        var length=train.Physics.EngineControls.Graph.Length;
        // One record per car, shared world-wide: a car moved between managers by coupling
        // keeps the SAME source owner object, which is what the manager chain's
        // main/query-alias check and the movement pump's limit/failure stores require.
        var sourceOwners=new Dictionary<TrainVehicle,NativeManagerSourceServices<TrainVehicle>.Vehicle>();
        foreach(var car in train.Vehicles)
        {
            var owner=ManagerSourceOwner(car,roster,registry);
            sourceOwners[car]=owner;
            _carRegistries[car]=registry;
        }
        // The member list is LIVE: an application coupling/uncoupling reconciles the
        // manager's roster in place, and the query scan must see the current members. The
        // iterator's classification table stays the COMPOSE-TIME world roster: the authored
        // registry retains entries for cars that moved to another manager (the native
        // registry is not re-issued on a membership move), and the iterator must classify
        // every object its own registry can return.
        BindRegistryCoordinatePublication();
        return new(roster.ManagerIdentity,sourceGeometry,
            NativeSourceRegistryFactory.RetainIterator(route,
                ()=>_managerRegistries.TryGetValue(train,out var current)?current:registry,
                ()=>_composeWorldVehicles,()=>_authoredTrackObjects,ManagerSourceBoundaryMetadata83),
            ()=>train.Vehicles,car=>sourceOwners.TryGetValue(car,out var sourceOwner)?sourceOwner:
                ManagerSourceOwner(car,roster,registry),
            objects,length);
    }

    /// <summary>The decoded 0x4b9788 coordinate registration for a moving car: publish its
    /// CURRENT authored coordinate into the registry entry the scanner reads. Without it the
    /// registry would keep every car at its load position, so the obstacle scan could never
    /// see the occupied block ahead of a moving train. Bound once; the registry each car was
    /// seeded in is the one updated (a manager move does not re-issue the registry).</summary>
    private void BindRegistryCoordinatePublication()
    {
        if(AuthoredGeometry is null)return;
        var geometry=AuthoredGeometry.Geometry;
        if(geometry.RegisterCoordinate is not null)return;
        foreach(var train in Trains)
            foreach(var car in train.Vehicles)
                if(car.SourceGeometry is { } source)
                    _motionCars[source.Motion]=car;
        geometry.RegisterCoordinate=vehicle=>
        {
            if(!_motionCars.TryGetValue(vehicle.Motion,out var car))return;
            if(!_carRegistries.TryGetValue(car,out var registry))return;
            if(!registry.Entries.TryGetValue(car.SourceKey,out var entry))return;
            int? previousNode=entry.Registered;
            entry.Coordinate=vehicle.Coordinate;
            registry.Publish(car.SourceKey,true,_=>{},(_,_)=>{},_=>{});
            PublishSignalQueryCoordinate83(car,entry);
            PublishRegistryCoordinateNotifications83(car,previousNode,entry.Registered,motion50:true,coordinate50:entry.Coordinate);
            _registryCoordinatePublications++;
        };
    }

    /// <summary>The world-level source/query owner for one car. The first caller creates it;
    /// every manager the car ever belongs to resolves the same object. The composition
    /// pre-creates these from the movement pump's real limit/failure stores, so a moved car
    /// keeps writing the limits the pump filters on.</summary>
    private NativeManagerSourceServices<TrainVehicle>.Vehicle ManagerSourceOwner(TrainVehicle car,
        NativeManagerContactRoster roster,NativeTrackObjectRegistry registry)
    {
        if(_worldSourceOwners.TryGetValue(car,out var existing))return existing;
        var geometry=car.SourceGeometry ?? throw new InvalidDataException(
            "Car '"+car.SourceKey+"' has no authored source geometry.");
        var state=car.Dynamics ?? throw new InvalidDataException(
            "Car '"+car.SourceKey+"' has no physics owner for the manager source services.");
        var owner=new NativeManagerSourceServices<TrainVehicle>.Vehicle
        {
            Member=car,
            Identity=car.NativeIdentity!=0?car.NativeIdentity:
                throw new InvalidDataException(
                    "Car '"+car.SourceKey+"' has no allocated native identity."),
            Geometry=geometry,
            Failure=roster.Failures[car],
            Limits=roster.Limits[car],
            Reversed=()=>PhysicalMembership!.ControlOrientation(car),
            Mass=()=>state.Spec.MassKg,
            Physics=()=>state.NativeForce.Pipeline.Motion,
            Grade=()=>state.GradientPermille/1000f,
            HasRegistry=()=>_carRegistries.TryGetValue(car,out var current)&&
                current.Entries.TryGetValue(car.SourceKey,out var entry)&&entry.HasRegistry,
        };
        _worldSourceOwners[car]=owner;
        if(registry.Entries.ContainsKey(car.SourceKey))_carRegistries[car]=registry;
        return owner;
    }

    /// <summary>The shared per-car source owner (composition/member-move accessor).</summary>
    private NativeManagerSourceServices<TrainVehicle>.Vehicle ManagerSourceOwner(TrainVehicle car)
        =>_worldSourceOwners.TryGetValue(car,out var owner)
            ?owner
            :throw new InvalidDataException(
                "Car '"+car.SourceKey+"' has no world-level source owner.");

    /// <summary>Pre-create the world-level source owners from the movement pump's real
    /// per-car limit/failure stores (composition order: identities, rosters, owners).</summary>
    private void BuildWorldSourceOwners(IReadOnlyList<TrainVehicle> cars,
        IReadOnlyDictionary<TrainVehicle,NativeMovementLimits> limits,
        IReadOnlyDictionary<TrainVehicle,NativeTraversalFailure.State> failures)
    {
        foreach(var car in cars)
        {
            if(_worldSourceOwners.ContainsKey(car))continue;
            var geometry=car.SourceGeometry ?? throw new InvalidDataException(
                "Car '"+car.SourceKey+"' has no authored source geometry.");
            var state=car.Dynamics ?? throw new InvalidDataException(
                "Car '"+car.SourceKey+"' has no physics owner for the manager source services.");
            _worldSourceOwners[car]=new()
            {
                Member=car,
                Identity=car.NativeIdentity!=0?car.NativeIdentity:
                    throw new InvalidDataException(
                        "Car '"+car.SourceKey+"' has no allocated native identity."),
                Geometry=geometry,
                Failure=failures[car],
                Limits=limits[car],
                Reversed=()=>PhysicalMembership!.ControlOrientation(car),
                Mass=()=>state.Spec.MassKg,
                Physics=()=>state.NativeForce.Pipeline.Motion,
                Grade=()=>state.GradientPermille/1000f,
                HasRegistry=()=>_carRegistries.TryGetValue(car,out var current)&&
                    current.Entries.TryGetValue(car.SourceKey,out var entry)&&entry.HasRegistry,
            };
        }
    }

    /// <summary>Rebuild a manager's authored registry after an application membership change:
    /// the registry must cover the manager's live roster plus any of its active split-clone
    /// members (their registry is the source manager's).</summary>
    private void RebuildManagerRegistry(Train manager)
    {
        if(AuthoredGeometry is not { } geometry)return;
        var members=manager.Vehicles.ToList();
        foreach(var clone in _activeCloneManagers)
            if(!_retiredCloneManagers.Contains(clone)&&ReferenceEquals(clone.Source,manager))
                foreach(var car in clone.Members)
                    if(!members.Contains(car))members.Add(car);
        var registry=ManagerRegistryPublication(manager,geometry.Route,members);
        _managerRegistries[manager]=registry;
        foreach(var car in members)_carRegistries[car]=registry;
    }

    /// <summary>Application membership move (coupling/uncoupling reconciliation): re-point the
    /// car's per-car production owner at its NEW manager's shared controls. The native control
    /// tick reads its owning manager's EngineControls object, so a car moved into another
    /// manager without this re-point would fail the chain's alias rule (and the native frame
    /// would be refused). The car's momentum, force, air, identity and geometry owners are the
    /// same objects - only the manager-level alias changes.</summary>
    private void RebindMembershipMember(TrainVehicle car,Train destination)
    {
        ArgumentNullException.ThrowIfNull(car);
        ArgumentNullException.ThrowIfNull(destination);
        if(!_vehicleRecords.TryGetValue(car,out var record))
            throw new NotSupportedException(
                "No composed production owner for membership-moved car '"+car.SourceKey+"'.");
        var graph=destination.Physics.EngineControls.Graph;
        record.Controls.SharedControls=graph.EngineControls;
        if(car.Dynamics is { } state)
        {
            if(car.Spec.Engine is { } engine && state.CurveQuery is { } curve)
                state.NativeForce.EnsureControlServices(state,engine,destination.Physics,
                    destination.UsesNativeBoundedDcc,curve,
                    () => PhysicalMembership is { } physical &&
                        physical.ControlOrientation(car) != 0);
            // The chain's second alias check reads the tick services' SharedControls accessor,
            // which the force owner's live control-state field now answers with the new graph.
        }
        _membershipRebinds++;
        Console.WriteLine("native-membership: rebind car '" + car.SourceKey + "' -> manager '" +
            destination.Name + "' (control alias " +
            (ReferenceEquals(record.Controls.SharedControls,graph.EngineControls) ? "ok" : "FOREIGN") +
            ", tick alias " +
            (ReferenceEquals(record.TickServices.SharedControls(),graph.EngineControls)
                ? "ok" : "FOREIGN") + ")");
    }

    /// <summary>The membership moves the native composition has re-pointed (coupling /
    /// uncoupling reconciliation evidence).</summary>
    public int NativeMembershipRebinds => _membershipRebinds;
    private int _membershipRebinds;

    /// <summary>Publish the application-level state a native membership change affects:
    /// the manager's registry (so the coupled cars are registered in their new manager),
    /// the decoded follow-up maps (0x571274 member prefixes) and the application physics
    /// aggregate (mass/traction/braking of the merged roster). Called after a coupling or
    /// uncoupling has reconciled the manager membership; the native per-car owners themselves
    /// are re-pointed by the membership binding's <c>MemberAdded</c> receiver.</summary>
    public void AfterNativeMembershipChange(Train manager, bool publishCouplers = true)
    {
        ArgumentNullException.ThrowIfNull(manager);
        if(NativeWorld is null)return;
        manager.RecomputePhysics();
        // Step-16 publication order: publish the membership transition BEFORE the
        // registry/follow-up refresh. A later refusal in those owners must not swallow
        // the decoded 0x53e10c sign event (the native-audio couple step observed
        // commandSigns=0 while the uncouple step published +2).
        if(publishCouplers)PublishCouplerMembership(manager);
        if(publishCouplers && Environment.GetEnvironmentVariable("TRAINZLAB_COUPLER_AUDIO_DIAG")=="1")
            Console.WriteLine("coupler-audio-diag: manager='"+manager.Name+"' calls="+CouplerPublishCalls+
                " gained="+CouplerPublishGained+" lost="+CouplerPublishLost+
                " noRecord="+CouplerPublishNoRecord+" noInputs="+CouplerPublishSkippedNoInputs+
                " consumed="+CouplerPublishSkippedConsumed+" vehicles="+manager.Vehicles.Count+
                " cmdSigns="+_couplerCommandGapSignChanges);
        RebuildManagerRegistry(manager);
        RefreshFollowupMaps();
    }

    /// <summary>Registered Train::Turnaround0x570a08 calls0x57033c(manager,1,0).
    /// The original reverses its deque and XORs each control+c; manager reverser
    /// is preserved by argument1. This live owner mirrors the application roster
    /// to that native deque without moving a physical body or rewriting momentum.
    /// The original also negates shared speed and external displacement rate.
    /// The current/target reference quaternions belong to the existing followup
    /// records, independent of physical vehicle body attitudes.</summary>
    internal void TurnaroundNativeManager(Train train)
    {
        if(NativeWorld is null||PhysicalMembership is null||ManagerMembership is null||
            !ManagerMembership.Owners.TryGetValue(train,out var owner))
            throw new InvalidOperationException("Turnaround requires the live native manager owner.");
        var reverse=owner.Members.Ordered.Reverse().ToArray();
        if(reverse.Length!=train.Vehicles.Count||!reverse.ToHashSet().SetEquals(train.Vehicles))
            throw new InvalidDataException("Turnaround's application/native member sets differ.");
        PhysicalMembership.Turnaround(reverse);
        owner.Members.RestoreOrder(reverse);
        train.Vehicles.Clear();train.Vehicles.AddRange(reverse);
        var state=train.Physics.EngineControls.Graph.State;
        state.SignedSpeed=-state.SignedSpeed;
        state.ExternalRate=-state.ExternalRate;
        ManagerFollowup(train).TurnaroundReferences();
        if(ManagerDeferredSlot(train)?.Owner is {References:>0}&&state.ControlType is not (2 or 4))
            state.TurnaroundDeadline=(float)_frameTime.Seconds+2f;
        RebuildManagerRegistry(train);
        RefreshFollowupMaps();
        PhysicalMembership.Validate();
    }

    /// <summary>One manager chain's owning delegates. The world steps
    /// <see cref="Chain"/>'s main services and the post schedule calls these exact
    /// first/second/follow-up owners, so the clone manager cannot drift from the Train path.</summary>
    private sealed class ManagerChainOwners
    {
        public required NativeManagerProductionServices<TrainVehicle> Chain { get; init; }
        public required NativeManagerControlGraph Graph { get; init; }
        public required Action<TrainVehicle,float> FirstPost { get; init; }
        public required Action<TrainVehicle,float> SecondPost { get; init; }
        public required Func<bool> DeferredReady { get; init; }
        public required Action Deferred { get; init; }
        public required Action<float> Followup { get; init; }
    }

    /// <summary>The owners a manager chain is built from. A Train manager and a split
    /// clone manager differ only in member accessor, graph and identity; every shared
    /// owner below is the same real object (per-car controls/ticks alias the physical car).</summary>
    private sealed class ManagerChainSpec
    {
        public required string Name { get; init; }
        /// <summary>The source Train manager (a clone's owner Train supplies audio/clock/
        /// breakage owners that have no per-clone producer yet).</summary>
        public required Train Owner { get; init; }
        public NativeManagerClone? Clone { get; init; }
        public required Func<IReadOnlyList<TrainVehicle>> Members { get; init; }
        // Explicit production capability: this accessor is a plain owned-list
        // read and selection publication invokes only sealed byte/item stores.
        public bool BatchAudioSelection {get;init;}

        public required NativeManagerControlGraph Graph { get; init; }
        public required uint Identity { get; init; }
        public required NativeManagerSourceServices<TrainVehicle> Source { get; init; }
        public required NativeMessageRouter RouterOwner { get; init; }
        public required NativePostedMessages Router { get; init; }
        public required NativePostedMessages.Sender Sender { get; init; }
        public required NativeManagerAudioResources Audio { get; init; }
        public required List<NativeTrackAudioRequest> TrackAudioRequests { get; init; }
        public required Func<TrainVehicle,NativeManagerProductionServices<TrainVehicle>.Vehicle> VehicleOwner { get; init; }
        public NativeManagerDeferredSlot? DeferredSlot { get; init; }
    }

    /// <summary>Build one Train manager's production chain from the composition's owners.
    ///
    /// The chain class is fully implemented; this method supplies its two halves: the
    /// per-car records (assembled from the car's real control/force owners and the decoded
    /// per-car stores) and the thirty manager-level Services. Members whose owners do not
    /// exist yet are named throwing boundaries, never empty callbacks, so the first frame
    /// that needs one stops and says which.</summary>
    private ManagerChainOwners ManagerMainServices(Train train,
        NativeTrainManagerSchedule<TrainVehicle>.WorldState worldState,bool buildRecords=true)
    {
        var roster=ManagerContactRoster(train);
        if(_objectServices is null)
            throw new NotSupportedException(
                "No producer bound for the gate-1 object services for manager '"+train.Name+"'.");
        var source=ManagerSourceServices(train,_objectServices);
        // The application already owns the real manager graph: GameplayEngineControls.Graph
        // is the graph its physics path steps, and Controls is Graph.EngineControls. Using a
        // fresh graph here would give the chain a different shared-controls object and break
        // the decoded alias rule.
        var graph=train.Physics.EngineControls.Graph;
        train.NativeManager=graph;
        BindNativeCabManagerInputs(train);
        // Original569c30 loads65.0f, calls89ae20(kmh/3.6f), and stores
        // manager+180. The vehicle maximum (+e0/Scale) is a different owner.
        // Preserve a saved, restriction-produced or host-commanded positive
        // limit; only a fresh/unset manager gets its original constructor value.
        if(!(graph.State.Limit>0f))graph.State.Limit=65f/3.6f;
        // The decoded message frame: a per-router name table and one storage allocation
        // lease per message, behind the real sender/sender router pair.
        if(!_messageRouters.TryGetValue(train,out var messageRouterOwner))
        {
            messageRouterOwner=sourcePostedRouter?.Names??new NativeMessageRouter();
            _messageRouters[train]=messageRouterOwner;
        }
        var router=sourcePostedRouter?.Posted??new NativePostedMessages(messageRouterOwner.Services);
        _messageRoutersPosted[train]=router;
        var sender=new NativePostedMessages.Sender
        { Identity=roster.ManagerIdentity, Router=router };
        _managerIdentities[train]=roster.ManagerIdentity;
        // The per-car production records are WORLD-level and built once: a manager created
        // after composition (a legacy uncouple's detached Train) reuses the records its cars
        // already own; only the shared-controls alias is re-pointed by the membership move.
        if(buildRecords)_=BuildVehicleRecords(train,graph.EngineControls,out _);
        if(!_audioResources.TryGetValue(train,out var audio))
            _audioResources[train]=audio=new NativeManagerAudioResources();
        if(!_trackAudioRequests.TryGetValue(train,out var trackAudio))
            _trackAudioRequests[train]=trackAudio=[];
        var owners=BuildManagerChain(new ManagerChainSpec
        {
            Name=train.Name,
            Owner=train,
            Members=()=>train.Vehicles,
            BatchAudioSelection=true,
            Graph=graph,
            Identity=roster.ManagerIdentity,
            Source=source,
            RouterOwner=messageRouterOwner,
            Router=router,
            Sender=sender,
            Audio=audio,
            TrackAudioRequests=trackAudio,
            // The WORLD-level per-car production records: after an application coupling the
            // survivor manager's roster contains cars composed by the other manager, and the
            // world movement/record owners are the same objects, so any manager can step any
            // car it now owns.
            VehicleOwner=car=>_vehicleRecords.TryGetValue(car,out var owner)?owner:
                throw new InvalidDataException("Foreign vehicle in the manager chain."),
            DeferredSlot=_deferredSlots.TryGetValue(train,out var slot)?slot:null,
        },worldState);
        _managerChains[train]=owners.Chain;
        return owners;
    }

    /// <summary>The first-class world manager record for one application Train: the chain
    /// main/post/follow-up owners plus the decoded manager identity.</summary>
    private NativeProductionWorld.Manager CreateTrainManagerRecord(Train train,
        NativeTrainManagerSchedule<TrainVehicle>.WorldState worldState,bool buildRecords)
    {
        var owners=ManagerMainServices(train,worldState,buildRecords);
        return new NativeProductionWorld.Manager
        {
            Train=train,
            MainServices=owners.Chain.MainServices,
            // Native initialize callback 0x571274: the manager's owned recurring
            // consist-position follow-up, run when manager+0x1c is set.
            Followup=owners.Followup,
            // Post phase decoded from native 0x57ee00: first/second callbacks are member
            // vtable slots +0x120/+0x124; readiness is the script-owner gate 0x1a8ed0 on
            // manager+0x94; the deferred action is 0x570c6c.
            FirstPost=owners.FirstPost,
            SecondPost=owners.SecondPost,
            DeferredReady=owners.DeferredReady,
            Deferred=owners.Deferred,
        };
    }

    /// <summary>The decoded inline empty-manager step bound to one composed Train: its own
    /// Cleanup send through its own router/identity, the world DriverView's queued Deleted
    /// broadcast, the script-owner busy query and the world destroy.</summary>
    private void EnsureTrainEmptyStep(Train emptyTrain)
    {
        if(_emptySteps.ContainsKey(emptyTrain))return;
        if(_worldMessageRouter is null||_worldSynchronousSend is null)
            throw new InvalidOperationException(
                "The world empty-manager owners must be bound before a manager step.");
        var cleanupRouter=_messageRoutersPosted[emptyTrain];
        var cleanupSender=new NativePostedMessages.Sender
            { Identity=emptyTrain.NativeIdentity, Router=cleanupRouter };
        var deletedSender=new NativePostedMessages.Sender
            { Identity=emptyTrain.NativeIdentity, Router=_worldMessageRouter };
        BindSourcePostedSender(cleanupSender);BindSourcePostedSender(deletedSender);
        var worldSync=_worldSynchronousSend;
        var worldRouter=_worldMessageRouter;
        _scriptOwners[emptyTrain]=new NativeScriptOwnerRegistry();
        _emptySteps[emptyTrain]=new NativeEmptyManagerStep
        {
            WorldController=()=>_worldPermission,
            DriverViewPresent=()=>_worldDriverView.Present,
            OwnersBound=()=>true,
            // Cleanup is the decoded deterministic-dispatch message: destination is the
            // manager's own endpoint identity.
            SendCleanup=()=>
            {
                using var token=NativePostedMessages.Create(cleanupSender,"Train","Cleanup",
                    emptyTrain.NativeIdentity,0);
                if(token is null)throw new InvalidOperationException(
                    "The empty-manager Cleanup message could not be created.");
                worldSync.Send(token);
                InvokeInProcessTrainCleanup83(emptyTrain.NativeIdentity);
            },
            SendDeleted=()=>_worldDriverView.PostDeleted(deletedSender.Router??worldRouter,deletedSender,
                emptyTrain.NativeIdentity),
            // Decoded 0x565b8c: the manager's registered script owner decides; an empty
            // registry (the captured state) answers not busy.
            IsTrainBusy=()=>_scriptOwners.TryGetValue(emptyTrain,out var registry)&&
                registry.IsTrainBusy(),
            Destroy=()=>{ emptyTrain.Consumed=true; },
        };
    }

    /// <summary>Install a live application Train created after composition as a first-class
    /// native manager. The legacy uncouple creates a detached consist; if the composed manager
    /// graph does not own it, the world's own manager-order validation refuses the next frame
    /// ("missing live manager") and the native world suspends. This adds the manager through
    /// the same owners composition uses, so the uncouple/couple path keeps the native world
    /// installed: the detached cars keep their identities/geometry/momentum owners, the new
    /// manager gets its own chain/registry/empty step, and the app roster (Train.Vehicles)
    /// remains the authority for both consists.</summary>
    public NativeProductionWorld.Manager AddNativeTrainManager(Train train)
    {
        ArgumentNullException.ThrowIfNull(train);
        if(NativeWorld is null)
            throw new InvalidOperationException(
                "Compose the native world before adding a manager to it.");
        if(_worldState is null)
            throw new InvalidOperationException("The world state is not installed.");
        if(_trainManagers.Any(manager=>ReferenceEquals(manager.Train,train)))
            throw new InvalidOperationException(
                "Train '"+train.Name+"' already owns a composed manager record.");
        if(train.Consumed)
            throw new InvalidDataException(
                "A consumed train cannot become a live native manager.");
        if(_secondPostInputs?.DeferredSlot is { } deferredSlotFactory)
            _deferredSlots[train]=deferredSlotFactory(train);
        var manager=CreateTrainManagerRecord(train,_worldState,buildRecords:false);
        _trainManagers.Add(manager);
        EnsureTrainEmptyStep(train);
        foreach(var car in train.Vehicles)
            if(ManagerMembership is { } membership&&
                membership.MemberState.TryGetValue(car,out var memberState))
                memberState.ManagerLink.Bind(train.NativeIdentity);
        BuildFollowupMaps(Trains.Where(candidate=>!candidate.Consumed).ToArray());
        return manager;
    }

    /// <summary>Build a manager chain from a spec. This is the single main/post owner for
    /// both a Train manager and a split clone: the clone passes its own
    /// NativeManagerControlGraph over clone.State, its own member accessor, identity,
    /// post schedule (over the same state) and follow-up. Nothing is fabricated when an
    /// owner is missing: each required service either binds a real owner or throws by name.</summary>
    private ManagerChainOwners BuildManagerChain(ManagerChainSpec spec,
        NativeTrainManagerSchedule<TrainVehicle>.WorldState worldState)
    {
        ArgumentNullException.ThrowIfNull(spec);
        BindSourcePostedSender(spec.Sender);
        if(_objectServices is null)
            throw new NotSupportedException(
                "No producer bound for the gate-1 object services for manager '"+spec.Name+"'.");
        if(spec.Identity==0)
            throw new InvalidDataException(
                "Manager '"+spec.Name+"' has no allocated identity for its chain.");
        if(spec.Identity!=spec.Sender.Identity)
            throw new InvalidDataException(
                "Manager '"+spec.Name+"' chain identity disagrees with its message sender.");
        var graph=spec.Graph;
        var members=spec.Members;
        object driverManager=spec.Clone??(object)spec.Owner;
        RegisterNativeDriverManager(driverManager);
        if(nativeDriverOwnership is not null)
        {
            var deferred=SourceDriverDeferred(driverManager,spec.DeferredSlot??new());
            if(spec.Clone is {} driverClone)_cloneDeferredSlots[driverClone]=deferred;
            else _deferredSlots[spec.Owner]=deferred;
        }
        Action<IReadOnlyList<NativeManagerDriverSpatial.Member>,uint>? audioSelection=null;
        if(spec.BatchAudioSelection)
            audioSelection=new ManagerAudioSelectionPublisher88(this,members,spec.Name).Publish;
        var services=new NativeManagerProductionServices<TrainVehicle>.Services
        {
            World=worldState,
            Members=members,
            VehicleOwner=spec.VehicleOwner,
            // 0x534d98 reads the signed, deadbanded body speed from 0x547a14.
            RetainedVehicleSpeed=static car=>car.BodyDynamics.Speed,
            DeclaredMemberCount=()=>(uint)members().Count,
            // Manager+0x1d0 root admission: the live manager owns a member set. The decoded
            // request owner refuses a manager with no root or no declared member, so this is
            // the real condition the same call needs; it is not a defaulted success value.
            HasRoot=()=>members().Count>0,
            Clock=()=>spec.Owner.Physics.EngineControls.Clock,
            DriverMode=()=>_worldDriverMode.Read(),
            DriverOwner=()=>DriverOwnerFor(driverManager),
            //57fe50..57ff14 builds the exact original text-table request,
            //Soup consist_id=manager+10, flag1, then notifies DriverMode+40.
            //The existing native world driver-message owner retains those
            //formatting inputs and delivers them to the UI thread.
            GuardRequest=()=>DriverMessageEvents.Post("$train_fmt_msg_handbrake_off",spec.Identity,1),
            // Decoded 0x568764: notify every member's +0x408 connected-mode holder,
            // then store the manager's own +0xd8 mode. The holder's equality guard is the
            // decoded 0x89ab7c behaviour the membership owner already models.
            ModeReceiver=mode=>
            {
                if(ManagerMembership is null)
                    throw new InvalidOperationException(
                        "Bind native manager membership before the mode receiver.");
                foreach(var car in members())
                {
                    if(!ManagerMembership.MemberState.TryGetValue(car,out var memberState))
                        throw new InvalidDataException(
                            "Manager membership has no native state for car '"+car.SourceKey+"'.");
                    memberState.ConnectedMode.Publish(mode);
                }
                graph.State.Mode=mode;
            },
            // Native 0x566c1c: the speed-limit transition message posts major "Train" with
            // the under/over minor text, destination 0, delay 0 through the manager's
            // endpoint sender and the real per-router storage.
            SpeedMessage=(major,minor)=>
            {
                using var token=NativePostedMessages.Create(spec.Sender,major,minor,0,0);
                if(token is null)return;
                NativePostedMessages.Post(spec.Sender,token);
            },
            // Native 0x56c738: major = the parameter name object; minor = over/under-limit;
            // destination = the receiver target's +0x20 word; posted through the receiver
            // target's own router (+0x10). The captured threshold vector is empty.
            ThresholdMessage=(entry,text)=>
            {
                if(entry.Parameter is not NativeThresholdParameter parameter)
                    throw new NotSupportedException(
                        "No producer bound for a threshold parameter name object on entry '"+
                        text+"'; the decoded message major is the parameter's +0x18 name.");
                if(entry.Receiver.Target is not NativeThresholdReceiverTarget target)
                    throw new NotSupportedException(
                        "No producer bound for a threshold receiver target (router +0x10, "+
                        "destination +0x20) on entry '"+text+"'.");
                using var token=NativePostedMessages.Create(target.Sender,parameter.Name,text,
                    target.Destination,0);
                if(token is not null)NativePostedMessages.Post(target.Sender,token);
            },
            // 0x8fa980: delete the reference owner when its count reaches zero.
            DeleteThresholdReference=_thresholdReferences.Delete,
            // Parameter retain/release are the decoded +0x10/+4 refcounts.
            ReleaseParameter=parameter=>
            {
                if(parameter is NativeThresholdParameter owned)owned.Release();
            },
            RetainParameter=parameter=>
            {
                if(parameter is NativeThresholdParameter owned)owned.Retain();
            },
            // Native demand scan 0x57f19c..: open the source-domain iterator from the head
            // member's coordinate and the authored bogie spans (first member for both tips,
            // tip origin 0). The scan consumes the cursor through Source.NextSpeed.
            SpeedQuery=BuildSpeedQuery(spec.Name,spec.Owner,spec.Source,members,
                spec.Clone is null),
            // Decoded 0x4cd920: -1 when the manager has no member list, 0 when the target is
            // absent, else the ordered minimum object distance over the real members.
            TargetSpatialDistance=()=>TargetDistance(graph.State,members),
            // Decoded: clear the +0x21c/+0x224 record and release the +0x220 strong reference.
            ClearTargetReference=()=>ClearTargetReference(graph.State),
            LibrarySqrt=MathF.Sqrt,
            Power=NativeControlPower.Pow,
            // The world camera owner (world+0x20): supplied by the window that owns the live
            // camera; a null provider keeps the decoded null-camera no-op path.
            DriverCamera=_driverCamera is null?()=>null:_driverCamera,
            SoundGate=car=>_soundGates[car].Value,
            // Decoded 0x521074: write the selection OUTPUT to member+0x8d0 and walk the
            // member+0x434 sound-item list owner.
            PublishAudioSelection=(identity,selected,_distance)=>
                PublishAudioSelection(members(),identity,selected,spec.Name),
            PublishAudioSelectionBatch=audioSelection,
            ParallelSpatial930=true,
            // Decoded 0x57e894(manager, member, dt): |member+0xb0c| * dt into manager+0x27c,
            // bands 5/7.5/15 (top wraps), requires member+0xabc and +0xb5f == 0.
            RequestTrackAudio=(identity,dt)=>RequestTrackAudio(spec.TrackAudioRequests,
                graph.State,members(),identity,dt,spec.Name),
            CancelAudioResources=()=>spec.Audio.Cancel(),
            PublishExternalOwner=value=>throw new NotSupportedException(
                "No producer bound for Manager.PublishExternalOwner."),
            // The decoded 0x13f878 vehicle records and 0x13f628 membership prefixes built
            // from the real owners (filled once the whole world's control owners exist).
            FollowupOwner=new NativeConsistFollowup(spec.Identity,
                _followupVehicles,_followupMemberships),
            FirstPost=(member,dt)=>ApplyFirstPost(spec.Owner,graph,member,dt),
            SecondPost=(member,dt)=>ApplySecondPost(spec.Owner,graph.State,members,member,dt),
            // The same real owner the world's manager row already reads: the driver
            // policy's expired admission at manager+0x94.
            DeferredReady=()=>SourceDriverDeferredReady(driverManager),
            Deferred=()=>ApplySourceDriverDeferred(driverManager,spec.DeferredSlot,spec.Name),
        };
        var chain=new NativeManagerProductionServices<TrainVehicle>(graph,spec.Source,spec.Sender,
            services);
        return new()
        {
            Chain=chain,
            Graph=graph,
            FirstPost=(member,dt)=>ApplyFirstPost(spec.Owner,graph,member,dt),
            SecondPost=(member,dt)=>ApplySecondPost(spec.Owner,graph.State,members,member,dt),
            DeferredReady=()=>SourceDriverDeferredReady(driverManager),
            Deferred=()=>ApplySourceDriverDeferred(driverManager,spec.DeferredSlot,spec.Name),
            Followup=step=>chain.FollowupOwner.Update(step,NativeControlPower.Pow),
        };
    }

    /// <summary>The member's control-tick smoothed handle (controls+0x22c). Verification
    /// surface: a manager's control demand reaches only the members of ITS manager graph.</summary>
    public float MemberTickHandle(TrainVehicle car)
    {
        ArgumentNullException.ThrowIfNull(car);
        return _controlOwners.TryGetValue(car,out var owner)
            ?owner.Tick.Handle
            :throw new InvalidDataException(
                "No composed control owner for car '"+car.SourceKey+"'.");
    }

    /// <summary>Publish every composed motion sample from its live physics owner: the
    /// car's force-pipeline momentum and its specification mass. This is the producer the
    /// decoded post callback reads; calling it after a physics step keeps the samples in
    /// step with the momentum the solver integrated.</summary>
    public void PublishMotionSamples()
    {
        foreach(var pair in _motionSamples)
        {
            var car=pair.Key;
            var state=car.Dynamics ?? throw new InvalidDataException(
                "Car '"+car.SourceKey+"' has no physics owner for its motion window.");
            pair.Value.Publish(state.NativeForce.Pipeline.Motion.Momentum,state.NativeMassKg);
            _motionFlags[car].PublishSpeed(pair.Value.SpeedMetresPerSecond());
        }
    }

    /// <summary>Whether the world publishes the committed per-car momentum/mass pair into
    /// the native speed stores between the Move phase and the manager rows.
    ///
    /// The normal session's readback bridge enables it: it is the production owner of that
    /// decoded store (+0x410 and the per-car source speed read by manager+0x1e8 and the
    /// channel publication). It stays off by default so component hosts that predate the
    /// readback keep their fixture semantics: the lifecycle host sets manager mode 1 and
    /// drives cars above the SecondPost derail-warning gate, whose pose/geometry producer
    /// (0x520350/0x53b4e4/0x53c6c8) is a named unbound boundary. Enabling this publication
    /// there would newly expose that boundary instead of measuring the fixture it was written
    /// for.</summary>
    public bool PublishCommittedSpeedsEnabled { get; set; }

    /// <summary>Run <see cref="PublishCommittedSpeeds"/> only when the production readback
    /// owner enabled it.</summary>
    private void PublishCommittedSpeedsIfEnabled()
    {
        if(PublishCommittedSpeedsEnabled)PublishCommittedSpeeds();
    }

    /// <summary>Publish the committed per-car state into the native stores the manager main
    /// phase and the channel publication read. The world movement commit owns the momentum;
    /// the specification/product mass lives on the member's +0x410 sample. The derived speed
    /// is the decoded momentum/mass quotient, stored in the sample and in the per-car source
    /// speed store (the value manager+0x1e8, the movement limits and the channel publication
    /// already consume). Called between the Move phase and the manager rows.
    ///
    /// This does not seed motion from the application's shared speed: the direction and
    /// magnitude are the committed native momentum, and no demand is written here.</summary>
    public void PublishCommittedSpeeds()
    {
        foreach(var pair in _motionSamples)
        {
            var car=pair.Key;
            var state=car.Dynamics ?? throw new InvalidDataException(
                "Car '"+car.SourceKey+"' has no physics owner for its committed speed.");
            var geometry=car.SourceGeometry ?? throw new InvalidDataException(
                "Car '"+car.SourceKey+"' has no source geometry owner for its committed speed.");
            pair.Value.Publish(state.NativeForce.Pipeline.Motion.Momentum,pair.Value.MassKg);
            if(!(pair.Value.MassKg>0))continue;
            double speed=pair.Value.SpeedMetresPerSecond();
            geometry.Speed=(float)speed;
            if(_motionFlags.TryGetValue(car,out var flags))flags.PublishSpeed(speed);
        }
    }

    /// <summary>Rebase one car's physics mass with the decoded SecondPost writer
    /// (native 0x89a588): momentum scales by newMass/oldMass, preserving velocity.</summary>
    public bool SetMemberMass(TrainVehicle car,double totalMassKg)
    {
        ArgumentNullException.ThrowIfNull(car);
        return MotionSample(car).RebaseMass(totalMassKg);
    }

    /// <summary>The per-car gated flag publication (vehicle +0x8f4) created by the last
    /// composition. Its cache list is owned by the consuming sound-side service and attached
    /// later; the owner never invents a count.</summary>
    public NativeVehicleFlagPublication FlagPublication(TrainVehicle car)
    {
        ArgumentNullException.ThrowIfNull(car);
        return _flagPublications.TryGetValue(car,out var publication)
            ? publication
            : throw new InvalidDataException(
                "No composed flag publication for car '"+car.SourceKey+"'.");
    }

    internal NativeSmokeInputs? ReadNativeSmokeInputs98(TrainVehicle car)
    {
        if (!_vehicleRecords.TryGetValue(car, out var record)) return null;
        var model = record.Controls.AnimationModel;
        var (cycle, cycleSpeed) = model is { Ready: true }
            ? model.SmokeCycle98 : (float.NaN, float.NaN);
        return new NativeSmokeInputs(record.Channels.Speed.Value, record.Channels.Effort.Value,
            _flagPublications[car].InTunnel, cycle, cycleSpeed);
    }

    // Original545b30 reloads controls+8 for every timer/demand/event access.
    // A split can rebind the member during the helper; source Train is provenance only.
    private NativeManagerState CouplerBreakageManagerState118(TrainVehicle car) => ManagerOfCar(car) switch
    {
        NativeManagerClone clone=>clone.State,
        Train train=>train.Physics.EngineControls.Graph.State,
        _=>throw new InvalidDataException("Coupler breakage car has no current native manager: "+car.SourceKey),
    };

    /// <summary>The composed FirstPost (native 0x547a14), built from the port's real owners:
    /// the app's decoded body-dynamics update (thin/two-bogie headings and sway), the decoded
    /// coupling-gate sync (0x546a18), the decoded derail clearing, the gated +0x8f4
    /// publication (consumer caches) and the decoded mode-2 conditional.</summary>
    private void ApplyFirstPost(Train train,NativeManagerControlGraph graph,
        TrainVehicle member,float dt)
    {
        ArgumentNullException.ThrowIfNull(train);
        ArgumentNullException.ThrowIfNull(graph);
        ArgumentNullException.ThrowIfNull(member);
        // Original547a14 returns when the current coordinate has no registry
        // owner. Successful53a714 clears that owner atomically. Only these
        // two speed stores change; bogies, couplers and the tail are not run.
        if(!ManagerSourceOwner(member).HasRegistry())
        {
            member.BodyDynamics.Speed=0f;member.BodyDynamics.WheelSpeed=0f;
            return;
        }
        // The two pause inputs the callback checks are manager+0x1f4 (frozen) and the
        // world paused phase; NativeTrainManagerSchedule.PostUpdate already gates both, so
        // the delegate does not re-check them (and there is no world+0x154 gate - that was
        // a decode error corrected by the executed evidence).
        var state=member.Dynamics ?? throw new InvalidDataException(
            "Car '"+member.SourceKey+"' has no physics owner for FirstPost.");
        var motion=member.SourceGeometry?.Motion ?? throw new InvalidDataException(
            "Car '"+member.SourceKey+"' has no motion owner for FirstPost.");
        var sample=_motionSamples[member];
        if(!(sample.MassKg>0))
            throw new NotSupportedException(
                "No producer bound for the car's mass (specification frame +0xc24 +0x2d0 " +
                "tare mass and the member+0x390 product queue) feeding FirstPost's speed.");
        float decodedSpeed=(float)sample.SpeedMetresPerSecond();
        // Decoded core on the native-source domain: the two authored bogie local headings
        // (item+0x38 producer) feed the 0x520ff8 query, and the callback derives the speed
        // from its own +0x410 momentum/mass pair. The fitted-pose path is not used here.
        var headings=SourceBogieHeadings(member);
        member.BodyDynamics.Update(decodedSpeed,headings.First,headings.Last,
            member.BodyInputs.CabinSwayAmount,dt,headings.Count);
        // Decoded order: derail/flags branch, then the always-called sub-update 0x546a18,
        // then the mode-2 conditional, then the +0xc10/+0xc11 speed tail.
        if(_derailStates.TryGetValue(member,out var derail)&&derail.Read())
        {
            // Captured cars are never derailed; when one is, clear its coupled ends.
            ClearDerailedCouplers(_=>false);
        }
        else
        {
            // Gated +0x8f4 publication from the real TrackStretch gate: the caches belong to
            // the sound consumer, so an unattached list is the normal composition state and
            // the native +0xb1c store sits outside the cache loop (publish regardless).
            PublishGatedStretchFlag(member,_flagPublications[member]);
        }
        // Decoded sub-update 0x546a18: reciprocal end-gate sync.
        NativeCouplingGates.Sync(motion,state,_resolveCoupledPeer98 ??= PeerState);
        // Decoded mode-2 helper branch: called only when manager mode == 2 and the member's
        // +0xb5d gate is set (untaken in captured play: mode 1, +0xb5d 0 on 81/81).
        if(CouplerBreakageManagerState118(member).Mode==2&&member.ModeGate.Read())
            _couplerBreakage?.Run(train,member);
        // Decoded tail: above 1 m/s clear +0xc10/+0xc11.
        _motionFlags[member].PublishSpeed(decodedSpeed);
    }

    /// <summary>The compiled SecondPost callback (native 0x54225c). The decoded first slice
    /// (token, time, stamp, +0x408 writer, +0xb5f sound helper) runs first; the branches after
    /// it still need their owners, and are named exactly.
    ///
    /// Entry guards per the decode: the member must have a manager link (member+0x40c[+8]);
    /// a zero word cannot distinguish "no manager" from "not written" in the port, so it is a
    /// named owner gap, and 0xa0 is the removal sentinel that returns.</summary>
    private readonly struct SecondPostProviders
    {
        public required NativeTrainManagerSchedule<TrainVehicle>.WorldState World { get; init; }
        public required Func<byte> EngineStarted { get; init; }
        public required Func<byte> SoundActive { get; init; }
        public required Func<byte> BellOn { get; init; }
        public required Func<byte> PhysicsChannel { get; init; }
        public required Func<int> WorldInteractionMode { get; init; }
        public required Func<byte> WorldQueueBusy { get; init; }
    }

    /// <summary>Count of SecondPost callback invocations (verification surface).</summary>
    public long SecondPostInvoked { get; private set; }

    private void ApplySecondPost(Train ownerTrain,NativeManagerState managerState,
        Func<IReadOnlyList<TrainVehicle>> members,TrainVehicle member,float dt)
    {
        SecondPostInvoked++;
        if(ManagerMembership is null)
            throw new InvalidOperationException(
                "Bind native manager membership before running SecondPost.");
        if(!ManagerMembership.MemberState.TryGetValue(member,out var state))
            throw new InvalidDataException(
                "No native membership state for car '"+member.SourceKey+"'.");
        // The native guard returns for both an unlinked (0) and a biased-null (0xa0) word;
        // the link is now bound by the install walk, so the zero case is a genuine
        // "not attached" return rather than a named producer gap.
        uint link=state.ManagerLink.Word8;
        if(link==0||link==0xa0)return;
        if(member.Dynamics is null)return;
        if(_secondPostInputs is null)
            throw new NotSupportedException(
                "No producer bound for the SecondPost tail inputs (EngineControls state, "+
                "engine-started/sound-active bytes, bell flag, physics channel, world gates).");
        var inputs=_secondPostInputs;
        var world=_worldState ?? throw new InvalidOperationException("The world state is not installed.");
        if(_productMassProvider is null)
            throw new NotSupportedException(
                "No producer bound for the member product queue (member+0x390, GSOProductQueue) "+
                "whose cargo mass SecondPost adds to the specification tare mass.");
        if(_frameStampProvider is null)
            throw new NotSupportedException(
                "No producer bound for the global frame stamp (native 0xf26458) stored at "+
                "specification frame +0x34 by SecondPost.");
        _productMasses[member].Receiver(_productMassProvider(member));
        var sample=_motionSamples[member];
        float speed=sample.MassKg>0?(float)sample.SpeedMetresPerSecond():0f;
        double physicsMassOffset=_controlOwners[member] is {SharedControls.Mode:2,Steam:{} steamMass}
            ?steamMass.PhysicalMassOffset():0d;
        NativeSecondPostWriter.Apply(state.Specification,_productMasses[member],physicsMassOffset,
            _postTimes[member],_soundGates[member],_speedSounds[member],_frameStampProvider,
            speed,_audioAdmissions[member].Read()==0,_derailStates[member].Read(),out _);

        var graphState=managerState;
        if(!_engineControls.TryGetValue(member,out var engineControls))
            throw new NotSupportedException(
                "No producer bound for the EngineControls state (member+0x40c: +0x1f8 word, "+
                "+0x200 fuel double) used by SecondPost's manager-mode block.");
        var channels=_soundChannels[member];
        var voices=_voices[member];
        bool derailed=_derailStates[member].Read();

        // Step 9: manager-mode block (gate: controls fuel double > 0, no derail).
        if(engineControls.Fuel>0&&!derailed)
        {
            byte soundActive=(Require(inputs.SoundActive,"member+0x420 sound-active byte",member));
            if(soundActive!=0)
                channels.SetFloat(0,-10f);
            // Prepared notch-driven stock uses the eight idle bands and transition clips.
            else if (inputs.HasPreparedEngineTransitions98?.Invoke(member) != true &&
                Require(inputs.EngineStarted,"member+0xb60 engine-started byte",member) == 0)
            {
                // Decoded 0x524640(member, dt, |speed|): authored isramping gate (member+0xb60 == 0
                // is the creator branch), EngineSoundSpec +0x174 max speed, member+0xbb4 and
                // +0xba8 in the rate formula.
                if(member.Spec.Engine is not { } engine)
                    throw new NotSupportedException(
                        "No producer bound for the EngineSoundSpec frame (authored max speed at "+
                        "EngineSpec+0x174) used by the engine-sound creator 0x524640 for car '"+
                        member.SourceKey+"'.");
                // Sound initializer 0x53cb54 copies authored speedup/isfading
                // only for the non-ramping branch. Older explicit component
                // fixtures retain their declared captured-zero inputs.
                _engineSounds[member].Update(MathF.Abs(speed),engine.MaxSpeedMps,
                    inputs.EngineSpeedup?.Invoke(member)??0f,inputs.EngineFading?.Invoke(member)??0,
                    _audioSeam,member);
            }
            else
            {
                float throttle=graphState.Demand;
                float level=throttle<=0.125f?0.125f:throttle*0.875f;
                // Step 9's force-enabled branch (manager+0x1c8 != 0, 0x542b7c..0x542bd8):
                // the level is the member's stepped peak-hold, not the demand itself. The
                // demand path and the member state are the same ones the direct branch uses;
                // the only extra input is the native frame clock (0xf26450, single precision
                // seconds), which the composition binds as a required producer.
                if(graphState.ForceEnabled!=0)
                {
                    if(!_steppedLevels.TryGetValue(member,out var stepped))
                        throw new InvalidDataException(
                            "No composed stepped-level state (member+0x43c) for car '"+
                            member.SourceKey+"'.");
                    float now=inputs.Clock?.Invoke() ?? throw new NotSupportedException(
                        "No producer bound for the SecondPost stepped-level frame clock "+
                        "(native 0xf26450, seconds) used when manager+0x1c8 is set.");
                    stepped.SetTarget(level,now);
                    channels.SetFloat(0,stepped.Read());
                    _steppedLevelForcePathUpdates++;
                }
                else
                {
                    channels.SetFloat(0,level);
                }
                _steppedLevelUpdates++;
                channels.SetBits(1,engineControls.Word1f8);
            }
        }
        // Step 10: member+0x420 == 0 releases only the +0xc14 slot (captured null).
        byte active=(Require(inputs.SoundActive,"member+0x420 sound-active byte",member));
        if(active==0)
        {
            // Decoded: member+0x420 == 0 releases only the +0xc14 steam-loop slot
            // (vtable+0x3c(1000)).
            _steam[member].ReleaseLoop(_audioSeam,member);
            if(voices.ReleaseSlot is not null)
                throw new NotSupportedException(
                    "No producer bound for the legacy member+0xc14 voice object slot; the "+
                    "composed NativeMemberSteamSound owner must be the single steam voice "+
                    "producer.");
        }
        else
        {
            // Active-sound branch (member+0x420 != 0, untaken on the capture). Decoded order:
            // release the +0xb8c engine voice, the 0x53dbe4 announcement machine, then the
            // 0x525f90 +0x434 bogey-list walk into the 0x524a30 steam exhaust/chuff updater.
            if(voices.EngineSound is not null)
                throw new NotSupportedException(
                    "No producer bound for the legacy member+0xb8c voice object slot; the "+
                    "composed NativeEngineSound owner must be the single voice producer.");
            _engineSounds[member].Release(_audioSeam,member);
            _announcements[member].Update(MathF.Abs(speed),dt,_audioSeam,member);
            // Decoded 0x525f90 trigger + the 0x524a30 branch map: the first steam-chuff bogie
            // drives the updater once. The source SteamEngineSpec parser supplies
            // its beat tuple; phase scheduling is a labelled desktop adapter.
            if(member.Spec.Engine?.Kind=="steam-engine"&&!_vehicleAnimations.ContainsKey(member))
                NativeSteamRuntimeCatalog.PublishAnimationPhaseAdapter(member,_bogeyLists[member]);
            NativeMemberSteamSound.Engine? steamEngine=member.Spec.Engine is {Kind:"steam-engine"} steamSpec
                ?NativeSteamRuntimeCatalog.EngineTuple(steamSpec):null;
            // Original controls+250 is the regulator component; its+20 is
            // Regulator[4]. A real hot/coast demand must reach the mode2 gain
            // branch instead of the former unconditional absent-owner input.
            var steamDemandOwner=SteamControl(member);
            bool steamTriggered = _steam[member].TriggerNumbered98(active, engineControls.Fuel, speed,
                steamEngine, _bogeyLists[member].Items, _audioSeam, member, steamDemandOwner) ||
                _steam[member].Trigger(active, engineControls.Fuel, speed, dt,
                    (int)graphState.Mode, steamDemandOwner is not null, steamDemandOwner?.Thermal.Regulator[4] ?? 0d,
                    steamEngine, _bogeyLists[member].Items, _audioSeam, member);
            if(!steamTriggered&&_bogeyLists[member].Items.Any(item=>item.SteamChuff!=0))
                throw new NotSupportedException(
                    "The steam exhaust/chuff trigger ran but no updater call was produced for "+
                    "car '"+member.SourceKey+"'.");
        }
        // Step 11: enter/leave gating (q == member || q == 0 wraps only the enter path).
        if(!derailed)
        {
            // +0xb24 is a live per-frame input (the script/property writer updates it); read
            // the producer each callback rather than snapshotting it at composition.
            if(inputs.HornValue is { } liveHorn)voices.HornValue=liveHorn(member);
            float hornValue=voices.HornValue??throw new NotSupportedException(
                "No producer bound for member+0xb24 (horn property) read by SecondPost's "+
                "enter/leave gating.");
            var pulseEmitter = graphState.Pulse != 0 ? SelectManagerHornEmitter98(ownerTrain,members()) : null;
            bool requested = hornValue == 1f || ReferenceEquals(pulseEmitter,member);
            if (requested && voices.HornSounding == 0)
            {
                if (_audioSeam is null)
                    throw new NotSupportedException("No producer bound for the physical horn audio seam.");
                // 0x53f088 resolves the receiver's own +0xc24 specification.
                // A vehicle without HornSoundSpec has no voice slot to start.
                if (_audioSeam.ResolveHorn(ownerTrain,member) is { } hornId)
                {
                    _audioSeam.StartHorn(hornId,member);
                    voices.Receiver?.SetEnabled(1);
                    voices.HornSounding=1;
                }
            }
            else if (!requested && voices.HornSounding != 0)
                StopMemberHorn(ownerTrain,member,clearPulse:pulseEmitter is null);
        }
        // Step 12: bell channel (manager+0x198, captured 0).
        float bell=(inputs.MemberBellOn83?.Invoke(member)??inputs.BellOn?.Invoke(ownerTrain)
                ?? throw new NotSupportedException(
                    "No producer bound for manager+0x198 (bell on/off) read by SecondPost."))!=0&&!derailed?1f:0f;
        channels.SetFloat(2,bell);
        // Step 13: physics channel (physics+0x18, captured 0).
        channels.SetFloat(3,(Require(inputs.PhysicsChannel,"physics owner byte +0x18",member))!=0?1f:0f);
        // Step 14: world gates (paused phase, frozen manager already gated by PostUpdate,
        // queued-event byte world+0x718).
        if(world.PausedPhase!=0)return;
        if((inputs.WorldQueueBusy?.Invoke()
                ?? throw new NotSupportedException(
                    "No producer bound for world+0x718 (queued-event non-empty byte) read by SecondPost."))!=0)return;
        // Step 15: derailed cars take the free-body update instead of the tail.
        if(derailed){AdvanceNativeOffTrack(member,dt);return;}
        // Step 16: front/rear gap sign state machines.
        var signs=_gapSigns[member];
        var motion=member.SourceGeometry?.Motion;
        if(motion is not null)
        {
            int front=GapSign(motion.FrontGapMeters,motion.Front is not null,signs.Front,motion.SlackMeters);
            if(front!=signs.Front)
            {
                signs.Front=front;
                _couplerGapSignChanges++;
                if (motion.Front is not null) ApplyCouplerSlack(member,inputs);
            }
            int rear=GapSign(motion.RearGapMeters,motion.Rear is not null,signs.Rear,motion.SlackMeters);
            if(rear!=signs.Rear)
            {
                signs.Rear=rear;
                _couplerGapSignChanges++;
                if (motion.Rear is not null) ApplyCouplerSlack(member,inputs);
            }
        }
        // Step 17: sway oscillator (member+0xac4; decoded 0x17cb20 arithmetic).
        var sway=_sways[member];
        float target=MathF.Min(MathF.Abs(speed),3f)*0.3f;
        sway.SetRate(target);
        sway.Integrate(dt,inputs.RandomUnit??throw new NotSupportedException(
            "No producer bound for the sway oscillator's random source (engine RNG, native "+
            "0x17cb20)."));
        // Step 18: retained previous-frame attitude words from the body pose owner.
        var attitude=_previousAttitudes[member];
        var geometry=AuthoredGeometry??throw new InvalidOperationException(
            "Authored geometry must be bound before SecondPost's attitude copy.");
        if(member.SourceGeometry is { } sourceVehicle)
            attitude.CopyFrom(geometry.Geometry.EnsureBody(sourceVehicle).Orientation);
        // Step19 reads the retained FirstPost magnitude+b10, not an unfiltered
        // instantaneous speed. Source54225c computes and retains4e8 even when
        // managerForceEnabled later bypasses the admission threshold.
        int warningLevel=(inputs.WorldInteractionMode?.Invoke()
                ?? throw new NotSupportedException(
                    "No producer bound for world+0x49c (derail-warning severity mode) read by SecondPost."));
        float magnitude=member.BodyDynamics.WheelSpeed;
        if(warningLevel==0||!(magnitude>.1f))return;
        var source=member.SourceGeometry??throw new InvalidDataException("Missing source derail-warning car.");
        var centre=geometry.Geometry.Point(source,NativeVehiclePoint.Centre).Coordinates;
        var frontPoint=geometry.Geometry.Point(source,NativeVehiclePoint.FrontCoupler).Coordinates;
        var rearPoint=geometry.Geometry.Point(source,NativeVehiclePoint.RearCoupler).Coordinates;
        source.DerailAngleRadians=NativeVehicleDerailWarning.Angle(centre,frontPoint,rearPoint);
        if(!NativeVehicleDerailWarning.ShouldAdmit(warningLevel,magnitude,source.DerailAngleRadians,graphState.ForceEnabled))return;
        uint consistIdentity=NativeManagerIdentityOf(member);
        if(TryNativeDerailAdmission(member,0))
            DriverMessageEvents.Post("$train_fmt_msg_consist_derailed2",consistIdentity);
    }

    /// <summary>The decoded coupler-slack event (native 0x53e10c) fired by a gap-state
    /// change: global audio gate zero, per-member +0xb5c enabled, 0.2 s cooldown against
    /// the global audio clock, random variant in [0,3), then the listener play.</summary>
    private void ApplyCouplerSlack(TrainVehicle member, NativeSecondPostInputs inputs)
    {
        if(inputs.AudioGate is null||inputs.AudioClock is null||
            inputs.SlackVariant is null||inputs.PlaySlack is null)
            throw new NotSupportedException(
                "No producer bound for the coupler-slack sound event (native 0x53e10c): "+
                "global audio gate 0xF118BC, global audio clock 0xF26450, variant RNG or the "+
                "listener play owner is missing.");
        var owner=_slackSounds[member];
        int played=owner.PlayedCount;
        _couplerSlackRequests++;
        owner.Trigger(inputs.AudioClock(),inputs.AudioGate(),
            inputs.SlackVariant,variant=>inputs.PlaySlack(member,variant));
        if(owner.PlayedCount==played)_couplerSlackGateRefusals++;
    }

    /// <summary>Step-16 gap-sign changes observed from measured gaps (native 0x53e10c
    /// consumers). Acceptance evidence: this counts the decoded frame event only.</summary>
    public int CouplerGapSignChanges=>_couplerGapSignChanges;
    /// <summary>Gap-sign transitions published by a couple/uncouple command and handed to
    /// the same decoded step-16 handler (the port cannot wait for a measured gap change:
    /// the admitted contact is not repositioned by the physical receiver).</summary>
    public int CouplerCommandGapSignChanges=>_couplerCommandGapSignChanges;
    /// <summary>Calls into the decoded 0x53e10c handler (frame events + command events).</summary>
    public int CouplerSlackRequests=>_couplerSlackRequests;
    /// <summary>Handler calls refused by the decoded gates (global byte, member enable,
    /// 0.2 s cooldown).</summary>
    public int CouplerSlackGateRefusals=>_couplerSlackGateRefusals;

    /// <summary>Seed the application coupler adjacency the command publication compares
    /// against. It records the authored roster; it publishes no sign transition and fires no
    /// event, so the decoded initial gap classification keeps its captured behaviour.</summary>
    private void SeedCouplerPeers(IReadOnlyList<Train> live)
    {
        foreach(var train in live)
            for(int i=0;i<train.Vehicles.Count;i++)
            {
                var car=train.Vehicles[i];
                bool reversed=PhysicalMembership!.ControlOrientation(car)!=0;
                var front=PeerAt(train,reversed?i+1:i-1);
                var rear=PeerAt(train,reversed?i-1:i+1);
                _couplerPeers[car]=(front,rear);
            }
    }

    private static TrainVehicle? PeerAt(Train train,int index)
        => index>=0&&index<train.Vehicles.Count?train.Vehicles[index]:null;

    /// <summary>Publish the application roster's coupler adjacency into the native
    /// per-member peer pointers after a coupling/uncoupling, and hand every end whose
    /// coupling actually changed to the decoded step-16 handler.
    ///
    /// The decoded step 16 reads <c>member+0x488/+0x4b8</c> as the "coupled" state (<c>== 0</c>
    /// â†’ sign 0) and classifies the gap double; only a sign change calls 0x53e10c. The
    /// physical connection receiver retains pointers/gaps across a disconnect (decoded
    /// 0x5442d8), and an admitted coupling does not reposition the cars, so neither command
    /// would ever move the sign on its own: the coupling command now publishes the membership
    /// fact (the end is joined/released) as the sign transition, and the uncoupling command
    /// clears the released pointer. The event itself, its gate, its 0.2 s cooldown and its
    /// engine-RNG variant stay owned by the decoded 0x53e10c handler â€” this method never plays
    /// a clip directly. Reverse-coupling a rake (same-end join) swaps ends without changing
    /// the physical contacts, so only genuinely gained/lost peers produce an event.</summary>
    public int CouplerPublishCalls {get;private set;}
    public int CouplerPublishGained {get;private set;}
    public int CouplerPublishLost {get;private set;}
    public int CouplerPublishNoRecord {get;private set;}
    public int CouplerPublishSkippedNoInputs {get;private set;}
    public int CouplerPublishSkippedConsumed {get;private set;}
    public void PublishCouplerMembership(Train manager)
    {
        ArgumentNullException.ThrowIfNull(manager);
        if(manager.Consumed){CouplerPublishSkippedConsumed++;return;}
        if(_secondPostInputs is not {} inputs){CouplerPublishSkippedNoInputs++;return;}
        CouplerPublishCalls++;
        for(int i=0;i<manager.Vehicles.Count;i++)
        {
            var car=manager.Vehicles[i];
            bool reversed=PhysicalMembership!.ControlOrientation(car)!=0;
            var front=PeerAt(manager,reversed?i+1:i-1);
            var rear=PeerAt(manager,reversed?i-1:i+1);
            PublishCouplerEnd(car,front,rear,inputs);
        }
    }

    private void PublishCouplerEnd(TrainVehicle car,TrainVehicle? front,TrainVehicle? rear,
        NativeSecondPostInputs inputs)
    {
        if(car.SourceGeometry is not {} source)return;
        var motion=source.Motion;
        bool recorded=_couplerPeers.TryGetValue(car,out var previous);
        var oldFront=recorded?previous.Front:null;
        var oldRear=recorded?previous.Rear:null;
        if(!recorded){_couplerPeers[car]=(front,rear);CouplerPublishNoRecord++;return;}
        // A reversed rake keeps the same physical neighbours with the two ends swapped:
        // swap the gap doubles and sign stores so they stay attached to the physical end,
        // then just re-point. No coupling event is a reversal.
        bool reversed=!ReferenceEquals(front,oldFront)&&
            ReferenceEquals(front,oldRear)&&ReferenceEquals(rear,oldFront);
        if(reversed&&_gapSigns.TryGetValue(car,out var swapped))
        {
            (motion.FrontGapMeters,motion.RearGapMeters)=
                (motion.RearGapMeters,motion.FrontGapMeters);
            (swapped.Front,swapped.Rear)=(swapped.Rear,swapped.Front);
        }
        var oldPeers=new HashSet<TrainVehicle>(ReferenceEqualityComparer.Instance);
        if(oldFront is not null)oldPeers.Add(oldFront);
        if(oldRear is not null)oldPeers.Add(oldRear);
        var newPeers=new HashSet<TrainVehicle>(ReferenceEqualityComparer.Instance);
        if(front is not null)newPeers.Add(front);
        if(rear is not null)newPeers.Add(rear);
        var gained=newPeers.Where(peer=>!oldPeers.Contains(peer)).ToArray();
        var lost=oldPeers.Where(peer=>!newPeers.Contains(peer)).ToArray();
        motion.Front=front?.SourceGeometry?.Motion;
        motion.Rear=rear?.SourceGeometry?.Motion;
        _couplerPeers[car]=(front,rear);
        foreach(var peer in gained)
        {
            // The coupler closed on this end (a coupling impact: compressed, sign -1).
            int end=ReferenceEquals(front,peer)?0:1;
            SetGapSign(car,end,-1);
            _couplerCommandGapSignChanges++;
            CouplerPublishGained++;
            ApplyCouplerSlack(car,inputs);
            // M7: one physical impact => one typed CouplingSlack (ImpactKey dedupe across
            // the command producer and the split/rejoin producer; bridge is inert when OFF).
            CompiledTriggerBridge83.NotifyCouplingImpact(car, peer);
        }
        foreach(var peer in lost)
        {
            // The coupler released: the decoded "not coupled" state is sign 0.
            int end=ReferenceEquals(oldFront,peer)?0:1;
            SetGapSign(car,end,0);
            _couplerCommandGapSignChanges++;
            CouplerPublishLost++;
            ApplyCouplerSlack(car,inputs);
            CompiledTriggerBridge83.NotifyCouplingImpact(car, peer, 1, "native-contact");
        }
    }

    private void SetGapSign(TrainVehicle car,int end,int value)
    {
        if(!_gapSigns.TryGetValue(car,out var signs))return;
        if(end==0)signs.Front=value;else signs.Rear=value;
    }


    /// <summary>The per-car coupler-slack event owner (member+0xb2c/+0xb5c).</summary>
    public NativeCouplerSlackSound CouplerSlack(TrainVehicle car)
    {
        ArgumentNullException.ThrowIfNull(car);
        return _slackSounds.TryGetValue(car,out var slack)
            ? slack
            : throw new InvalidDataException(
                "No composed coupler-slack owner for car '"+car.SourceKey+"'.");
    }

    /// <summary>The decoded horn stop (0x5297e8): release the +0xb9c voice with its 700 ms
    /// fade, clear +0xb98 and clear the horn/loco pulse at manager+0x193 (the link's +0xf3).</summary>
    private void StopMemberHorn(Train train,TrainVehicle member,bool clearPulse)
    {
        if(_audioSeam is null)
            throw new NotSupportedException(
                "No producer bound for the horn audio seam: the decoded horn stop (0x5297e8) "+
                "needs the AudioEngine voice host.");
        _audioSeam.StopHorn(member);
        if (clearPulse)
        {
            if(ManagerOfCar(member) is NativeManagerClone clone)clone.State.Pulse=0;
            else _audioSeam.ClearHornPulse(train);
        }
        // Decoded 0x288718(receiver,0) when member+0xbc8 is present.
        _voices[member].Receiver?.SetEnabled(0);
        _voices[member].HornSounding=0;
    }

    private bool TryCarOfMotion(NativeMotionVehicle motion,out TrainVehicle car)
    {
        foreach(var pair in _motionSamples)
            if(pair.Key.SourceGeometry is { } geometry&&ReferenceEquals(geometry.Motion,motion))
            {
                car=pair.Key;return true;
            }
        car=null!;return false;
    }

    /// <summary>The world consist-breakage event sink (0x42dcb4) for verification.</summary>
    public NativeConsistBreakageEvent BreakageEventSink => _breakageEvent ??
        throw new InvalidOperationException("Compose the native world before using the event sink.");

    /// <summary>Post the decoded consist breakage event for a manager (tail verification).</summary>
    public void PostConsistBreakage(Train train,int ends)
    {
        ArgumentNullException.ThrowIfNull(train);
        BreakageEventSink.Post(_managerIdentities.TryGetValue(train,out var id)?id:0,train.Name,ends);
    }

    /// <summary>The per-car message endpoint (member+0x218/+0x228/+0x230) for verification.</summary>
    public NativeVehicleMessageEndpoint VehicleMessageEndpoint(TrainVehicle car)
    {
        ArgumentNullException.ThrowIfNull(car);
        return _messageEndpoints.TryGetValue(car,out var endpoint)
            ? endpoint
            : throw new InvalidDataException(
                "No composed message endpoint for car '"+car.SourceKey+"'.");
    }

    /// <summary>The per-car steam exhaust/chuff owner (0x524a30) for verification.</summary>
    public NativeMemberSteamSound SteamSound(TrainVehicle car)
    {
        ArgumentNullException.ThrowIfNull(car);
        return _steam.TryGetValue(car,out var steam)
            ? steam
            : throw new InvalidDataException(
                "No composed steam sound for car '"+car.SourceKey+"'.");
    }

    /// <summary>The per-car engine sound creator/updater (0x524640) for verification.</summary>
    public NativeEngineSound EngineSound(TrainVehicle car)
    {
        ArgumentNullException.ThrowIfNull(car);
        return _engineSounds.TryGetValue(car,out var sound)
            ? sound
            : throw new InvalidDataException(
                "No composed engine sound for car '"+car.SourceKey+"'.");
    }

    /// <summary>The per-car announcement state machine (0x53dbe4) for verification.</summary>
    public NativeAnnouncementSound Announcement(TrainVehicle car)
    {
        ArgumentNullException.ThrowIfNull(car);
        return _announcements.TryGetValue(car,out var announcement)
            ? announcement
            : throw new InvalidDataException(
                "No composed announcement owner for car '"+car.SourceKey+"'.");
    }

    /// <summary>The per-car voice state (member+0xb8c/+0xb94/+0xb9c/+0xb98/+0xb24).</summary>
    public NativeMemberVoices MemberVoices(TrainVehicle car)
    {
        ArgumentNullException.ThrowIfNull(car);
        return _voices.TryGetValue(car,out var voices)
            ? voices
            : throw new InvalidDataException(
                "No composed voices for car '"+car.SourceKey+"'.");
    }

    /// <summary>The decoded gated +0x8f4 publication (FirstPost 0x547d38..0x547e08).
    /// Gate wrapper 0x51d9a0 -> TrackStretch slot +0xa0: gate 0 publishes 0.0f to every cache
    /// (no +0xb1c store); gate != 0 publishes 1.0f and stores the current frame time
    /// into vehicle+0xb1c. -1.0 maps to the zero branch because the wrapper tests
    /// float &gt; 0. The publication happens even with no attached caches.</summary>
    public void PublishGatedStretchFlag(TrainVehicle member, NativeVehicleFlagPublication flags)
        => PublishGatedStretchFlag(StretchHandle(member), flags, BitConverter.SingleToInt32Bits((float)FrameTime.Seconds));

    /// <summary>The same decoded publication for a route handle (fixture surface).</summary>
    public void PublishGatedStretchFlag(uint handle, NativeVehicleFlagPublication flags)
        => PublishGatedStretchFlag(handle, flags, NativeTrackStretchGateTable.CapturedModeConstant);

    private void PublishGatedStretchFlag(uint handle, NativeVehicleFlagPublication flags, int frameTimeBits)
    {
        ArgumentNullException.ThrowIfNull(flags);
        if(_stretchGates is null)
            throw new InvalidOperationException(
                "Bind the authored route before publishing the gated stretch flag.");
        var gate=_stretchGates.GateOf(handle);
        flags.Publish(gateZero:!gate.Positive,
            modeConstant:gate.Positive?frameTimeBits:0);
    }

    /// <summary>The car's current trk record id: source-coordinate Edge == link handle, which
    /// is exactly the native vehicle+0x3f0 cell index / 0x615170 lookup key.</summary>
    private static uint StretchHandle(TrainVehicle member)
    {
        int edge=member.SourceGeometry?.Coordinate.Edge ?? -1;
        if(edge<0)
            throw new InvalidDataException(
                "Car '"+member.SourceKey+"' has no authored source coordinate for the stretch gate.");
        return (uint)edge;
    }

    /// <summary>The decoded TrackStretch gate word for a route handle (verification surface).</summary>
    public NativeTrackStretchGate StretchGate(uint handle) => _stretchGates
        ?.GateOf(handle) ?? throw new InvalidOperationException("The stretch gate table is not bound.");

    /// <summary>The decoded TrackStretch gate table (verification surface).</summary>
    public NativeTrackStretchGateTable StretchGates => _stretchGates
        ?? throw new InvalidOperationException("The stretch gate table is not bound.");

    /// <summary>Native 0x57f19c: the speed-demand cursor opens from the first member's
    /// authored coordinate with its own bogie spans, tip direction, origin 0. The members
    /// accessor is the manager's own (a split clone reads clone.Members).</summary>
    private Func<float,NativeManagerSourceServices<TrainVehicle>.Cursor> BuildSpeedQuery(
        string name,Train ownerTrain,NativeManagerSourceServices<TrainVehicle> source,
        Func<IReadOnlyList<TrainVehicle>> members,bool retain)
    {
        Func<float,NativeManagerSourceServices<TrainVehicle>.Cursor> query=signedSpeed=>
        {
            _=signedSpeed; // the native open does not use the signed speed
            var ordered=members();
            if(ordered.Count==0)
                throw new InvalidDataException(
                    "Manager '"+name+"' has no first member for the speed query.");
            var first=source.Owner(ordered[0]);
            var offsets=first.Geometry.Offsets;
            var request=NativeMovementQuerySetup.Prepare(source.Route,
                first.Geometry.Coordinate,first.Reversed()!=0,
                offsets.FrontCoupler,offsets.RearCoupler,tip:true,source.TrainLength());
            return source.Open(request,first.HasRegistry());
        };
        if(retain)_speedQueries[ownerTrain]=query;
        return query;
    }

    /// <summary>The manager's decoded speed-demand cursor (0x57f19c) for verification.</summary>
    public NativeManagerSourceServices<TrainVehicle>.Cursor SpeedQuery(Train manager,float signedSpeed)
    {
        ArgumentNullException.ThrowIfNull(manager);
        return _speedQueries.TryGetValue(manager,out var query)
            ? query(signedSpeed)
            : throw new InvalidDataException(
                "No composed speed query for manager '"+manager.Name+"'.");
    }

    private static int GapSign(double gap,bool hasPeer,int current,float slack)
    {
        // ANG1 0x542548-0x5425ec clears a missing peer and compares the
        // converted binary32 gap with binary32 thresholds on each real end.
        if (!hasPeer) return 0;
        float distance = (float)gap;
        if (distance < NativeGapSigns.Threshold) return -1;
        if (distance > slack - NativeGapSigns.Threshold) return 1;
        return current;
    }

    private TrainVehicle? SelectManagerHornEmitter98(Train owner,IReadOnlyList<TrainVehicle> members)
    {
        var lead = LeadCountedMember(members);
        if (_audioSeam is not { } audio) return lead ?? members.FirstOrDefault();
        if (lead is not null && !DerailState(lead).Read() && audio.ResolveHorn(owner,lead) is not null)
            return lead;
        // The port's manager command still reaches the current locomotive when the
        // native lead is hornless. Clip and position follow that one physical car.
        foreach (var car in members)
            if (!DerailState(car).Read() && audio.ResolveHorn(owner,car) is not null) return car;
        return null;
    }

    private TrainVehicle? LeadCountedMember(IReadOnlyList<TrainVehicle> members)
    {
        if(ManagerMembership is null)return null;
        foreach(var candidate in members)
            if(ManagerMembership.MemberState.TryGetValue(candidate,out var state)&&state.Specification.Byte2cc==0)
                return candidate;
        return null;
    }

    private static byte Require(Func<TrainVehicle,byte>? provider,string name,TrainVehicle member)
        => provider?.Invoke(member)??throw new NotSupportedException(
            "No producer bound for "+name+" read by SecondPost.");

    /// <summary>Native 0x13f878/0x13f628: the follow-up vehicle records and per-manager
    /// membership prefixes. Vehicle = (identity, manager, hasControls, reversed, front and
    /// rear peer identities, front/rear extents from the authored geometry offsets);
    /// memberships = manager identity -> ordered member identities. The peer traversal and
    /// scalar position then run over these real records.
    ///
    /// The maps are rebuilt after a split/rejoin so both managers see the current
    /// membership: the source prefix loses the moved members and the clone prefix gains them
    /// in native front-to-rear order.</summary>
    private void BuildFollowupMaps(IReadOnlyList<Train> live)
    {
        _followupVehicles.Clear();_followupMemberships.Clear();
        var identityOf=new Dictionary<NativeVehicleControlOwner,uint>();
        foreach(var pair in _controlOwners)
            if(pair.Key.NativeIdentity!=0)identityOf[pair.Value]=pair.Key.NativeIdentity;
        uint Peer(NativeVehicleControlOwner? peer)
            =>peer is null?0:identityOf.TryGetValue(peer,out var id)?id:0;
        void AddGroup(uint managerIdentity,IReadOnlyList<TrainVehicle> members)
        {
            var identities=new List<uint>();
            foreach(var car in members)
            {
                if(car.NativeIdentity==0)
                    throw new InvalidDataException(
                        "Car '"+car.SourceKey+"' has no identity for the follow-up records.");
                var control=_controlOwners.TryGetValue(car,out var owner)?owner:null;
                _followupVehicles[car.NativeIdentity]=new NativeConsistFollowup.Vehicle(
                    car.NativeIdentity,managerIdentity,car.Dynamics is not null,
                    PhysicalMembership!.ControlOrientation(car),
                    Peer(control?.Front),Peer(control?.Rear),
                    car.SourceGeometry?.Offsets.FrontCoupler??0f,
                    car.SourceGeometry?.Offsets.RearCoupler??0f);
                identities.Add(car.NativeIdentity);
            }
            _followupMemberships[managerIdentity]=identities;
        }
        foreach(var train in live)
            AddGroup(train.NativeIdentity,train.Vehicles);
        foreach(var clone in _activeCloneManagers)
            if(!_retiredCloneManagers.Contains(clone)&&_cloneWorldManagers.ContainsKey(clone))
                AddGroup(clone.ManagerIdentity,clone.Members);
    }

    /// <summary>The decoded inline empty-manager step bound to a manager.</summary>
    public NativeEmptyManagerStep EmptyStep(Train manager)
    {
        ArgumentNullException.ThrowIfNull(manager);
        if(!_emptySteps.TryGetValue(manager,out var step))
            throw new InvalidOperationException(
                "The manager has no empty-manager step; bind the native world first.");
        return step;
    }

    /// <summary>The manager's registered script owners behind IsTrainBusy() (0x565b8c).</summary>
    public NativeScriptOwnerRegistry ScriptOwners(Train manager)
    {
        ArgumentNullException.ThrowIfNull(manager);
        if(!_scriptOwners.TryGetValue(manager,out var registry))
            throw new InvalidOperationException(
                "The manager has no script-owner registry; bind the native world first.");
        return registry;
    }

    /// <summary>The world-level DriverView (world+0xbb8) owner used by the empty-manager path.</summary>
    public NativeWorldDriverView WorldDriverView => _worldDriverView;

    /// <summary>The world posted-message router used by the DriverView's Deleted broadcast.</summary>
    public NativePostedMessages WorldMessageRouter => _worldMessageRouter
        ?? throw new InvalidOperationException("The world message router is not installed.");

    /// <summary>The manager's real posted-message router (0x8f0150/0x8f32a0/0x8f952c).</summary>
    public NativePostedMessages MessageRouter(Train manager)
    {
        ArgumentNullException.ThrowIfNull(manager);
        return _messageRoutersPosted.TryGetValue(manager,out var router)
            ? router
            : throw new InvalidDataException(
                "No composed message router for '"+manager.Name+"'.");
    }

    /// <summary>The manager's real message interning/allocation owner.</summary>
    public NativeMessageRouter MessageRouterOwner(Train manager)
    {
        ArgumentNullException.ThrowIfNull(manager);
        return _messageRouters.TryGetValue(manager,out var owner)
            ? owner
            : throw new InvalidDataException(
                "No composed message router owner for '"+manager.Name+"'.");
    }

    /// <summary>The threshold reference deletion owner (native 0x8fa980).</summary>
    public NativeThresholdReferenceRegistry ThresholdReferenceRegistry => _thresholdReferences;

    /// <summary>The manager's threshold vector (manager+0x160..+0x164).</summary>
    public NativeManagerThresholds ManagerThresholds(Train manager)
    {
        ArgumentNullException.ThrowIfNull(manager);
        return manager.Physics.EngineControls.Graph.Thresholds;
    }

    /// <summary>The manager's real follow-up owner (0x571274) for verification.</summary>
    public NativeConsistFollowup ManagerFollowup(Train manager)
    {
        ArgumentNullException.ThrowIfNull(manager);
        return _managerChains.TryGetValue(manager,out var chain)
            ? chain.FollowupOwner
            : throw new InvalidDataException(
                "No composed manager chain for '"+manager.Name+"'.");
    }

    /// <summary>The split clone manager's real follow-up owner (0x571274).</summary>
    public NativeConsistFollowup ManagerFollowup(NativeManagerClone clone)
    {
        ArgumentNullException.ThrowIfNull(clone);
        return _cloneChains.TryGetValue(clone,out var chain)
            ? chain.FollowupOwner
            : throw new InvalidDataException(
                "No composed manager chain for split clone '"+clone.Name+"'.");
    }

    /// <summary>The decoded deferred action (native 0x570c6c) plus the observed-value
    /// commit (0x14a254). The action re-checks the manager+0x98 owner (absent returns),
    /// selects one of the three decoded values and commits it into manager+0x9c, firing the
    /// owner's observers on change. The captured idle frame commits the static value that
    /// already equals the slot, so the callback is a semantic no-op with a real owner.</summary>
    private void ApplyDeferred(NativeManagerDeferredSlot? slot,string manager)
    {
        if(slot is null)
            throw new NotSupportedException(
                "No producer bound for the deferred slot of manager '"+manager+"' (manager+0x94/"+
                "+0x98/+0x9c, native 0x570c6c observed-value commit 0x14a254).");
        slot.Run();
    }

    // build97-fix7 (many cars): the coupling gate sync asked this for both coupled ends of every car every step and it
    // scanned every car each time (cars x cars). The same first match now comes from an index of motion owner -> car
    // (first car in the map's order, as FirstOrDefault); a stale or missing entry falls back to the original scan.
    private Func<NativeMotionVehicle,VehiclePhysicsState?>? _resolveCoupledPeer98;
    private Dictionary<NativeMotionVehicle,TrainVehicle>? _peerByMotion97f7;
    private int _peerByMotionCount97f7=-1;
    private VehiclePhysicsState? PeerState(NativeMotionVehicle motion)
    {
        if(motion==null)return null;
        if(_peerByMotion97f7 is null||_peerByMotionCount97f7!=_motionSamples.Count)RebuildPeerIndex97f7();
        if(_peerByMotion97f7!.TryGetValue(motion,out var indexed97f7)&&_motionSamples.ContainsKey(indexed97f7)&&
           ReferenceEquals(indexed97f7.SourceGeometry?.Motion,motion))
            return indexed97f7.Dynamics;
        // Keep the first matching owner in dictionary order. An explicit
        // loop also keeps the fallback's capture allocation off the hit path.
        foreach (var car in _motionSamples.Keys)
        {
            if (!ReferenceEquals(car.SourceGeometry?.Motion, motion)) continue;
            RebuildPeerIndex97f7();
            return car.Dynamics;
        }
        return null;
    }
    private void RebuildPeerIndex97f7()
    {
        var map97f7=_peerByMotion97f7??=new Dictionary<NativeMotionVehicle,TrainVehicle>(ReferenceEqualityComparer.Instance);
        map97f7.Clear();
        foreach(var car in _motionSamples.Keys)
            if(car.SourceGeometry?.Motion is {} owner97f7)map97f7.TryAdd(owner97f7,car);
        _peerByMotionCount97f7=_motionSamples.Count;
    }

    /// <summary>The per-car derail store (vehicle +0x9b0) created by the last composition.
    /// All captured cars read 0.</summary>
    public NativeVehicleDerailState DerailState(TrainVehicle car)
    {
        ArgumentNullException.ThrowIfNull(car);
        return _derailStates.TryGetValue(car,out var derail)
            ? derail
            : throw new InvalidDataException(
                "No composed derail state for car '"+car.SourceKey+"'.");
    }

    /// <summary>The decoded derailed-coupler clearing from the first post callback: for each
    /// derailed car, clear its front then rear coupled ends (member side first, then the
    /// peer side) and set the cleared ends' connected gates to 1. The caller supplies the
    /// permission admission predicate the original takes from world+0xbc0.</summary>
    public int ClearDerailedCouplers(Func<TrainVehicle,bool> admitted)
    {
        ArgumentNullException.ThrowIfNull(admitted);
        Dictionary<NativeMotionVehicle,TrainVehicle>? byMotion = null;
        int cleared=0;
        foreach(var pair in _derailStates)
        {
            var car=pair.Key;
            if(!pair.Value.Read())continue;
            if (byMotion is null)
            {
                byMotion = new(_motionSamples.Count);
                foreach (var member in _motionSamples.Keys)
                    if (member.SourceGeometry is { } geometry)
                        byMotion[geometry.Motion] = member;
            }
            var motion=car.SourceGeometry?.Motion ??
                throw new InvalidDataException("Derailed car '"+car.SourceKey+"' has no motion owner.");
            var physics=car.Dynamics ??
                throw new InvalidDataException("Derailed car '"+car.SourceKey+"' has no physics owner.");
            // The decoded pair clear is atomic and front-then-rear: its permission owner,
            // split service and message sender are not assembled yet, so those are named
            // fail-before-mutate boundaries (the permission predicate runs first).
            for(int end=1;end<=2;end++)
            {
                var peerMotion=end==1?motion.Front:motion.Rear;
                if(peerMotion is null||!byMotion.TryGetValue(peerMotion,out var peer))continue;
                if(peer.Dynamics is not {} peerPhysics)
                    throw new InvalidDataException(
                        "Coupled peer of derailed car '"+car.SourceKey+"' has no physics owner.");
                cleared+=NativePairClear.Apply(motion,peerMotion,
                    ()=>physics.FrontPipeConnected,()=>physics.RearPipeConnected,
                    value=>physics.FrontPipeConnected=value,value=>physics.RearPipeConnected=value,
                    ()=>peerPhysics.FrontPipeConnected,()=>peerPhysics.RearPipeConnected,
                    value=>peerPhysics.FrontPipeConnected=value,value=>peerPhysics.RearPipeConnected=value,
                    ()=>peerMotion.Front is null?(byte)0:peerPhysics.FrontPipeConnected,
                    ()=>peerMotion.Rear is null?(byte)0:peerPhysics.RearPipeConnected,
                    _=>admitted(car),
                    split:()=>NativeManagerSplit.Split(peer,car,false,_splitServices!),
                    decoupleMessage:()=>
                    {
                        if(!_messageEndpoints.TryGetValue(car,out var endpoint))
                            throw new InvalidDataException(
                                "No composed message endpoint for decoupled car '"+car.SourceKey+"'.");
                        endpoint.Send("Vehicle","Decoupled",0,0);
                    },
                    managerHelper: static ()=>{});
            }
        }
        return cleared;
    }

    /// <summary>The per-car sound channels (five DiscreetRampingSound parameter words)
    /// created by the last composition; SecondPost stores steps 9/12/13 into channels 0..3.</summary>
    public NativeMemberSoundChannels SoundChannels(TrainVehicle car)
    {
        ArgumentNullException.ThrowIfNull(car);
        return _soundChannels.TryGetValue(car,out var channels)
            ? channels
            : throw new InvalidDataException(
                "No composed sound channels for car '"+car.SourceKey+"'.");
    }

    /// <summary>The per-member stepped level (member+0x43c) created by the last composition.
    /// SecondPost's force-enabled step 9 is its only writer/reader; this accessor is the
    /// verification surface for the shifted bins and the emitted channel 0 word.</summary>
    public NativeMemberSteppedLevel SteppedLevel(TrainVehicle car)
    {
        ArgumentNullException.ThrowIfNull(car);
        return _steppedLevels.TryGetValue(car,out var stepped)
            ? stepped
            : throw new InvalidDataException(
                "No composed stepped level (member+0x43c) for car '"+car.SourceKey+"'.");
    }

    /// <summary>Step-9 channel writes executed since composition (both level branches).</summary>
    public long SteppedLevelUpdates => _steppedLevelUpdates;
    /// <summary>Step-9 writes that took the force-enabled stepped branch.</summary>
    public long SteppedLevelForcePathUpdates => _steppedLevelForcePathUpdates;

    /// <summary>The EngineControls state (member+0x40c) the composition read for one car. Its
    /// +0x1f8 word is the channel-1 store Step 9 writes beside the stepped level.</summary>
    public NativeEngineControlsState EngineControls(TrainVehicle car)
    {
        ArgumentNullException.ThrowIfNull(car);
        return _engineControls.TryGetValue(car,out var controls)
            ? controls
            : throw new InvalidDataException(
                "No composed EngineControls state for car '"+car.SourceKey+"'.");
    }

    /// <summary>The per-car front/rear gap sign states (+0x498/+0x4c8).</summary>
    public NativeGapSigns GapSigns(TrainVehicle car)
    {
        ArgumentNullException.ThrowIfNull(car);
        return _gapSigns.TryGetValue(car,out var signs)
            ? signs
            : throw new InvalidDataException(
                "No composed gap signs for car '"+car.SourceKey+"'.");
    }

    private Func<TrainVehicle,IReadOnlyList<(float Offset,bool Reversed)>?>? _nativeBogieDefinitions;
    internal void BindNativeBogieDefinitions(Func<TrainVehicle,IReadOnlyList<(float Offset,bool Reversed)>?> provider)
        =>_nativeBogieDefinitions=provider;
    private static (float Offset,bool Reversed)[] SourceBogieHeadingDefinitionsUncached(TrainVehicle car)
        =>NativeBogieGroundTransition.LogicalBogies(car.SourceParts).Select(i=>car.SourceParts[i])
            .Select(part=>(part.Offset.Z,part.YawDeg!=0)).ToArray();

    /// <summary>The source-domain per-bogie headings FirstPost's body core consumes.</summary>
    public (float First,float Last,int Count) SourceBogieHeadings(TrainVehicle car)
    {
        ArgumentNullException.ThrowIfNull(car);
        if(TryNativeRetainedBogieHeadings(car,out var retained))return retained;
        var source=car.SourceGeometry ?? throw new InvalidDataException(
            "Car '"+car.SourceKey+"' has no source geometry.");
        var geometry=AuthoredGeometry?.Geometry ?? throw new InvalidOperationException(
            "Authored geometry must be bound before sampling bogie headings.");
        var bogies=_nativeBogieDefinitions?.Invoke(car)??SourceBogieHeadingDefinitionsUncached(car);
        return geometry.BogieHeadings(source,bogies);
    }

    /// <summary>The native per-frame count (global 0xf12f74) when bound.</summary>
    public NativeFrameCount? FrameCount => _frameCount;

    /// <summary>The authored handles a Track target's app edge maps to. The VM's Track target
    /// stores a FITTED application edge (ApplyVmControl reads network.Edge(edge).Length). The
    /// fitted id is not an authored link handle: the fitted domain reaches 35,290 while the
    /// authored handles are a sparse 0..1,224, so resolving a fitted id directly as an authored
    /// link would silently select an unrelated link. The only correct join is the network's
    /// fitted->authored link binding (link_handles.json + linkVerdicts); a network without it
    /// refuses by name.</summary>
    private List<uint> ResolveAreaHandles(Train train,int appEdge)
    {
        if(AuthoredGeometry is null)
            throw new InvalidOperationException(
                "Bind the authored route before resolving a Track target area.");
        var handles=new List<uint>();
        foreach(var binding in train.Network.LinkBindings)
            if(binding.SourceEdges.Contains(appEdge)||binding.UnionEdges.Contains(appEdge))
                handles.Add(binding.Handle);
        if(handles.Count==0)
            throw new NotSupportedException(
                "The Track autopilot target of train '"+train.Name+"' names fitted app edge "+
                appEdge+", and the network has no fitted-to-authored link binding for it "+
                "(linkVerdicts="+train.Network.LinkBindings.Count+" bindings). Refusing to "+
                "resolve a fitted edge id as an authored link handle; the native +0x224 area "+
                "store needs the authored TrackGraphLine join.");
        return handles;
    }

    /// <summary>The decoded Track setter's port surface: store the TrackGraphLine area (+0x224)
    /// resolved from AUTHORED handles through the real 0x610090 bounds owner, with the native
    /// target defaults (+0x228 3.0, +0x22c 0, +0x238 0). This is the same store the VM Track
    /// branch writes once its fitted edge has been joined to authored handles.</summary>
    public void SetTargetArea(Train train,IReadOnlyList<uint> handles)
    {
        ArgumentNullException.ThrowIfNull(train);
        ArgumentNullException.ThrowIfNull(handles);
        if(handles.Count==0)
            throw new ArgumentException("A Track target needs at least one authored handle.",
                nameof(handles));
        NativeCellBounds bounds=TrackLineBounds(handles);
        var state=train.Physics.EngineControls.Graph.State;
        state.TargetPose=null;
        state.TargetObject=0;
        state.TargetReference=null;
        state.TargetArea=(uint)handles[0]+1;
        state.TargetAreaBounds=bounds;
        state.TargetMinimumSpeed=3f;
        state.TargetMinimumDistance=0f;
        state.ExtraBrake=0;
    }

    /// <summary>The decoded WorldCel::NewTrackGraphLine (native 0x617670) walked from a start
    /// stretch, reproduced against the authored knot graph: both endpoint directions, stop at
    /// a knot whose non-missing port count is not exactly 2, at a revisited start, at the
    /// authored owner proxy break (a loaded asset owner change is required by the native rule;
    /// until the per-stretch +0xc0/+0xc4 owner record is bound the authored (Kuid, Kind,
    /// composite/bridge) identity is the proxy) and at the 1024-stretch overflow.</summary>
    public IReadOnlyList<uint> TrackLineHandles(uint startHandle)
    {
        if(AuthoredGeometry is null)
            throw new InvalidOperationException(
                "Bind the authored route before walking a TrackGraphLine.");
        var source=AuthoredGeometry.Route.Source;
        var links=source.Links;
        if(!links.TryGetValue(startHandle,out var startLink))
            throw new InvalidDataException(
                "TrackGraphLine start handle "+startHandle+" is not an authored link.");
        var line=new List<uint>{startHandle};
        var seen=new HashSet<uint>{startHandle};
        // 0x617670 collects the +0x90 (authored End) side before +0x8c (Start).
        // Consumers of the ordered list retain this order, including float length accumulation.
        Walk(startHandle,startLink.End);
        Walk(startHandle,startLink.Start);
        return line;

        void Walk(uint current,uint knot)
        {
            for(int guard=0;guard<1024;guard++)
            {
                if(!source.Knots.TryGetValue(knot,out var owner))
                    throw new InvalidDataException(
                        "TrackGraphLine walk reached unknown authored knot "+knot+".");
                int ports=owner.Handles.Count(handle=>handle!=uint.MaxValue);
                if(ports!=2)return; // terminus (1) or switch junction (3/4)
                uint? next=AuthoredGeometry.Route.Catalog.Neighbour(knot,current);
                if(next is not { } handle)return;
                if(handle==startHandle||seen.Contains(handle))return;
                if(OwnerBreak(handle))return;
                line.Add(handle);seen.Add(handle);
                if(line.Count>=1024)return; // native overflow guard
                var nextLink=links[handle];
                knot=nextLink.Start==knot?nextLink.End:nextLink.Start;
                current=handle;
            }
        }

        // Decoded 0x617670 owner break: the loaded TrackStretch +0xc0 owner is the owning
        // MOTurntable game object (only turntable outlets ever receive owner words - the
        // setter 0x60158c exists only in MOTurntable route-load code) and +0xc4 is a retained
        // reference to the per-outlet named track-spec record (tracko1..tracko9/tracki1).
        // Validity is c4 != 0 && [c4+8] != 0; when either side is valid both words must equal
        // the start stretch's. The port uses the authored bOtt outlet list as OwnerId and the
        // outlet handle as the conservative SpecId: the native spec names live in the loaded
        // track-object asset, which no authored export carries (the follow-up producer), and
        // no captured adjacency shares a spec, so every owner-valid captured stretch becomes
        // its own line exactly.
        bool OwnerBreak(uint nextHandle)
        {
            var start=OwnerRecordOf(startHandle);
            var next=OwnerRecordOf(nextHandle);
            if(start is null&&next is null)return false;
            if(start is null||next is null)return true;
            return start.Value.OwnerId!=next.Value.OwnerId||
                start.Value.SpecId!=next.Value.SpecId;
        }

        (int OwnerId,uint SpecId)? OwnerRecordOf(uint handle)
        {
            if(Network.Turntables is TurntableNetwork attached)
                return OwnerIn(attached.Tables.Select(table=>table.Record));
            return OwnerIn(_trackLineOwnerRecords);

            (int OwnerId,uint SpecId)? OwnerIn(IEnumerable<TurntableRecord> records)
            {
                foreach(var record in records)
                {
                    for(int index=0;index<record.AuthoredOutletOrder.Count;index++)
                    {
                        if(record.AuthoredOutletOrder[index]!=handle)continue;
                        // The native +0xc4 spec records are named tracko1..tracko<N-1> and
                        // tracki1 for the last outlet, assigned in the loaded spec-run order,
                        // which is the authored outlet array order (verified against both
                        // captured turntables: -1:100385's ten outlets and -1:100506's three).
                        // The identity is therefore the outlet index (the record is the owner
                        // id), not the handle.
                        return (record.RecordOffset,(uint)index);
                    }
                }
                return null;
            }
        }
    }

    /// <summary>The decoded 0x610090 union of a TrackGraphLine's stretch cell bounds.</summary>
    public NativeCellBounds TrackLineBounds(IReadOnlyList<uint> startHandles)
    {
        ArgumentNullException.ThrowIfNull(startHandles);
        var handles=new List<uint>();
        var seen=new HashSet<uint>();
        foreach(var start in startHandles)
            foreach(var handle in TrackLineHandles(start))
                if(seen.Add(handle))handles.Add(handle);
        return NativeManagerTargetReference.Union(handles,
            handle=>AuthoredGeometry!.Route.Catalog.Build(handle).Bounds);
    }

    /// <summary>The member's absolute world pose (sector 0) for pose-domain targets.</summary>
    public NativeSpatialPosition TargetPoseOf(TrainVehicle car)
    {
        ArgumentNullException.ThrowIfNull(car);
        var point=PositionOf(car);
        return new(0,0,point.X+point.SectorX*720f,point.Y+point.SectorY*720f,point.Z);
    }

    /// <summary>Decoded 0x4cd920 spatial-target distance.</summary>
    public float TargetDistance(Train train)
    {
        ArgumentNullException.ThrowIfNull(train);
        return TargetDistance(train.Physics.EngineControls.Graph.State,()=>train.Vehicles);
    }

    /// <summary>Decoded 0x4cd920 over one manager's own state and member list. A split
    /// clone manager has no Train, so its graph state and clone members are passed in.</summary>
    private float TargetDistance(NativeManagerState state,
        Func<IReadOnlyList<TrainVehicle>> members)
    {
        ArgumentNullException.ThrowIfNull(state);
        var ordered=members();
        if(ordered.Count==0)return -1f;
        if(state.TargetPose is null&&state.TargetObject==0&&state.TargetArea==0)return 0f;
        NativeSpatialPosition target=default;
        if(state.TargetPose is { } pose)target=pose;
        else if(state.TargetObject!=0)
        {
            if(_objectServices?.ObjectPositionByIdentity is not { } objectPosition)
                throw new NotSupportedException(
                    "No producer bound for the ObjectServices identity-target world position "+
                    "used by the native target object +0x68 branch (identity "+
                    state.TargetObject+").");
            target=objectPosition(state.TargetObject);
        }
        NativeCellBounds? area=null;
        if(state.TargetArea!=0)
        {
            if(state.TargetAreaBounds is not { } bounds)
                throw new NotSupportedException(
                    "No producer bound for the native target area-bounds branch (0x610090) used "+
                    "by the identity target area "+state.TargetArea+".");
            area=bounds;
            target=default;
        }
        // A pose target replaces the object pose only when one is actually stored. The
        // identity branch above already resolved the object's +0x68 pose; overwriting it with
        // default(0,0,0,0,0) here measured every identity target against the world origin.
        else if(state.TargetPose is { } pose2)target=pose2;
        float minimum=-1f;
        foreach(var car in ordered)
        {
            var position=car.SourceGeometry?.Motion is null
                ?default
                :PositionOf(car);
            float distance=area is { } areaBounds
                ?NativeManagerTargetReference.AreaDistance(areaBounds,position,MathF.Sqrt)
                :NativeManagerTargetDistance.ObjectDistance(target,position,MathF.Sqrt);
            if(minimum>distance||minimum<0)minimum=distance;
        }
        return minimum;    }

    private NativeSpatialPosition PositionOf(TrainVehicle car)
    {
        var point=AuthoredGeometry!.Geometry.Point(car.SourceGeometry!,
            NativeVehiclePoint.Centre).Coordinates;
        return new((short)point.Sector,(short)(point.Sector>>16),
            point.Position.X,point.Position.Y,point.Position.Z);
    }

    /// <summary>Decoded target-reference clear: release the +0x220 strong reference and the
    /// +0x21c/+0x224 record plus the port's absolute pose. The empty-argument setter branch
    /// zeroes the record but still stores the native defaults (+0x228 3.0, +0x22c 0,
    /// +0x238 0), so the clear does the same.</summary>
    public void ClearTargetReference(Train train)
    {
        ArgumentNullException.ThrowIfNull(train);
        ClearTargetReference(train.Physics.EngineControls.Graph.State);
    }

    private static void ClearTargetReference(NativeManagerState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        state.TargetReference=null;
        state.TargetObject=0;
        state.TargetArea=0;
        state.TargetPose=null;
        state.TargetAreaBounds=null;
        state.TargetMinimumSpeed=3f;
        state.TargetMinimumDistance=0f;
        state.ExtraBrake=0;
    }

    /// <summary>The port producer for the decoded native target setters: bind the script
    /// autopilot target (Train.VmAutopilotTarget) as a new-command edge with the native
    /// defaults (+0x228 minimum speed 3.0, +0x22c minimum distance 0, +0x238 0) and a
    /// sector-0 absolute world pose (exact: 0x864878 uses only sector differences).
    ///
    /// The Trackside/Buildable/JunctionBase overloads are identity targets. Their route id
    /// is resolved through the one scene-load ledger (<see cref="MapObjectIdentities"/>),
    /// either from the route-object id the feed carries or from the native MapObject
    /// pointer the script argument resolved to; the ledger's native +0x10 id is then stored
    /// and its +0x68 pose is the target position. An identity target with no object
    /// identity, an unknown/unloaded id, a class the native cast would reject, or the
    /// Buildable/attachment branches are refused by name - never a fitted nearest pose.</summary>
    internal bool DirectScriptTargetsOwned83 {get;set;}

    public void SyncScriptTargets()
    {
        // Direct registered setters already own the native target record.
        // VmAutopilotTarget belongs only to the legacy interpreter transport.
        // Its first null observation after a restore must not erase an active
        // C# driver's target, approach tolerances or braking state.
        if(DirectScriptTargetsOwned83)return;
        // The fitted edge domain and the authored handle domain are different id spaces; the
        // refusal below states both bounds from the live owners so the mismatch is explicit.
        int fittedEdgeMaximum = 0;
        int authoredHandleMaximum = 0;
        foreach (Train owner in Trains)
            fittedEdgeMaximum = Math.Max(fittedEdgeMaximum, owner.Network.EdgeCount - 1);
        if (AuthoredGeometry is { } authored)
            foreach (uint handle in authored.Route.Source.Links.Keys)
                if ((int)handle > authoredHandleMaximum) authoredHandleMaximum = (int)handle;
        foreach(var train in Trains.Where(t=>!t.Consumed))
        {
            var target=train.VmAutopilotTarget is { } poseTarget
                ?((int Edge,float S,string? Kind,string? ObjectId,uint? Pointer)?)(
                    poseTarget.Edge,poseTarget.S,train.VmAutopilotTargetKind,
                    train.VmAutopilotTargetObjectId,train.VmAutopilotTargetPointer)
                :null;
            bool changed=!_lastScriptTargets.TryGetValue(train,out var previous)||
                previous!=target;
            if(!changed)
            {
                // Separate registered setters change +0x228/+0x22c without
                // resubmitting the target identity or resetting +0x238.
                if(target is not null)
                {
                    var current=train.Physics.EngineControls.Graph.State;
                    if(train.VmAutopilotTargetMinimumSpeed is float minimumSpeed)current.TargetMinimumSpeed=minimumSpeed;
                    if(train.VmAutopilotTargetMinimumDistance is float minimumDistance)current.TargetMinimumDistance=minimumDistance;
                }
                continue;
            }
            _lastScriptTargets[train]=target;
            _scriptTargetSyncs++;
            var state=train.Physics.EngineControls.Graph.State;
            if(target is not { } pose)
            {
                if(state.TargetPose is not null||state.TargetObject!=0||state.TargetArea!=0)
                    ClearTargetReference(train);
                continue;
            }
            var family=NativeMapObjectIdentityMap.FamilyOf(pose.Kind);
            bool identityKind=family is NativeMapObjectIdentityMap.ScriptTargetFamily.Trackside
                or NativeMapObjectIdentityMap.ScriptTargetFamily.Junction
                or NativeMapObjectIdentityMap.ScriptTargetFamily.Buildable;
            if(identityKind)
            {
                if(_mapObjectIdentities is null)
                    throw new NotSupportedException(
                        "No producer bound for the scene-load map-object identity ledger used "+
                        "by the '"+pose.Kind+"' target of train '"+train.Name+"': the "+
                        "composition was not given the ledger the ObjectServices identity is "+
                        "bound from.");
                NativeMapObjectIdentityMap.Entry entry;
                if(train.VmAutopilotTargetObjectId is { } objectId)
                {
                    // The window/feed names the route object the script target refers to:
                    // class + route id -> the ledger's native id, with the native cast family
                    // checked before anything is stored.
                    entry=family==NativeMapObjectIdentityMap.ScriptTargetFamily.Junction&&
                        TryResolveSourceJunctionTarget83(objectId,out var junctionTarget)?junctionTarget:
                        _mapObjectIdentities.ResolveScriptTarget(pose.Kind,objectId);
                }
                else if(train.VmAutopilotTargetPointer is { } pointer)
                {
                    // The native path: the script argument cast to the target class is the
                    // MapObject pointer; the ledger's pointer index gives the route id.
                    if(!_mapObjectIdentities.TryFromPointer(pointer,out string pointerRouteId))
                        throw new InvalidOperationException(
                            "Script target pointer 0x"+pointer.ToString("X8")+" of the '"+
                            pose.Kind+"' target for train '"+train.Name+"' is not a live "+
                            "scene-load map object: it was never placed or was unloaded. "+
                            "Refusing to substitute a fitted pose or a neighbouring object.");
                    entry=_mapObjectIdentities.ResolveScriptTarget(pose.Kind,pointerRouteId);
                }
                else
                {
                    throw new NotSupportedException(
                        "The native '"+pose.Kind+"' setter stores the target object pointer, but "+
                        "train '"+train.Name+"' carries neither a route-object id nor a native "+
                        "MapObject pointer for this target. Refusing to substitute a fitted "+
                        "nearest position for an unresolved object identity.");
                }
                SetTargetIdentity(train,entry);
            }
            else if(string.Equals(pose.Kind,"Track",StringComparison.Ordinal))
            {
                // The Track overload stores a TrackGraphLine in +0x224; the distance uses the
                // 0x610090 area bounds. Resolve the handles and bounds BEFORE mutating the
                // stores: a target that cannot be resolved must leave no half-stored area
                // behind (a refused Track target with a live +0x224 would brake the train
                // against an area the caller never resolved).
                SetTargetArea(train,ResolveAreaHandles(train,pose.Edge));
            }
            else if(!string.IsNullOrEmpty(pose.Kind))
            {
                throw new NotSupportedException(
                    "Script target class '"+pose.Kind+"' of train '"+train.Name+"' has no "+
                    "decoded native autopilot setter branch (the registrars are Trackside, "+
                    "Buildable, Track and JunctionBase); refusing it by name.");
            }
            else
            {
                // The VM target is a FITTED (edge,S): TrainSim.ApplyVmControl stores
                // (tgt.Edge, clamp(tgt.T,0,1) * network.Edge(tgt.Edge).Length) from the
                // fitted TrackNetwork, whose edge ids reach 35,290 while the authored link
                // handles reach 1,224. Treating that edge as an authored handle resolves an
                // unrelated link (or fails), so a pose-only target is refused by name: the
                // decoded native setters store an identity (+0x21c) or a TrackGraphLine area
                // (+0x224), never an absolute pose. There is no producer for a unique
                // fitted->authored inverse (see the stepped-secondpost study, section 8).
                throw new NotSupportedException(
                    "The autopilot target of train '"+train.Name+"' carries no native class: "+
                    "its pose is a FITTED (edge "+pose.Edge+", S "+pose.S+") from the port's "+
                    "TrackNetwork (fitted edge ids 0.."+fittedEdgeMaximum+" vs authored link "+
                    "handles 0.."+authoredHandleMaximum+"), and the port has no unique "+
                    "fitted-to-authored mapping for a pose-only target. Refusing by name; route "+
                    "the target through the native identity (+0x21c, "+
                    "Trackside/JunctionBase/Buildable) or the Track area (+0x224) setter instead.");
            }
            state.TargetMinimumSpeed=train.VmAutopilotTargetMinimumSpeed??3f;
            state.TargetMinimumDistance=train.VmAutopilotTargetMinimumDistance??0f;
            state.ExtraBrake=0;
        }
    }

    private int CloneMembershipSerialNext()=>++_cloneMembershipSerial;

    /// <summary>Decoded 0x56e0e8 manager clone: measured copy order and seeds. The port copy
    /// carries the graph state scalars, the Current/Target follow-up position records and the
    /// marker/record fields; the DriverView creation notify is counted.</summary>
    public NativeManagerClone CreateManagerClone(Train source)
        =>CreateNativeManagerClone(source);

    private NativeManagerClone CreateNativeManagerClone(object parent)
    {
        ArgumentNullException.ThrowIfNull(parent);
        var source=parent switch
        {
            Train train=>train,
            NativeManagerClone ancestorClone=>ancestorClone.Source,
            _=>throw new InvalidDataException("The split parent has no composed native manager owner."),
        };
        var from=parent is NativeManagerClone parentClone?parentClone.State:
            source.Physics?.EngineControls?.Graph?.State??
            throw new InvalidDataException("The manager clone needs a composed manager graph.");
        var originalOrder=parent is NativeManagerClone previous
            ?_cloneSourceOrder.TryGetValue(previous,out var recorded)?recorded.ToList():
                throw new InvalidDataException("The parent clone lost its durable pre-split roster order.")
            :source.Vehicles.Select((car,index)=>(car,index)).ToList();
        var state=NativeManagerCloneState.Copy(from);
        state.SignedSpeed=from.SignedSpeed;
        state.ClassMarker=from.ClassMarker;
        state.MembershipSerial=CloneMembershipSerialNext();
        _cloneIdentityBase++;
        var clone=new NativeManagerClone
        {
            Source=source,
            ManagerIdentity=0x4000u+_cloneIdentityBase,
            State=state,
            Name=(parent is NativeManagerClone named?named.Name:source.Name)+"#split",
            ClassMarker=from.ClassMarker,
            Word18c=from.Parameter,
            Flags190=(from.MemberFlag,from.DitchFlag,from.Highbeam),
            Word1e8=BitConverter.SingleToUInt32Bits(from.SignedSpeed),
            Record14=parent is NativeManagerClone record?record.Record14.ToArray():new uint[3],
            MembershipSerial=state.MembershipSerial,
            Word2c0=0,
        };
        // The clone metadata and its live control graph alias these native
        // constructor stores. Keeping them only on the metadata left the
        // actual cloned controller in mode0/type0 despite the native seeds.
        state.Mode=clone.Mode;
        state.ControlType=clone.ControlType;
        state.PostPending=clone.PostPending;
        // The decoded clone copies the parent's 13-word Current/Target position records.
        if(parent is NativeManagerClone previousClone&&!_cloneChains.ContainsKey(previousClone))
        {
            // A second synchronous split can precede the world deferred flush.
            // The parent's constructor records are still its actual owners.
            clone.CurrentRecord.CopyFrom(previousClone.CurrentRecord);
            clone.TargetRecord.CopyFrom(previousClone.TargetRecord);
        }
        else
        {
            var followup=parent is NativeManagerClone liveClone?ManagerFollowup(liveClone):ManagerFollowup(source);
            clone.CurrentRecord.CopyFrom(followup.Current);
            clone.TargetRecord.CopyFrom(followup.Target);
        }
        // Snapshot the pre-split source application order now (the clone is created before
        // the transfer runs). Rejoin restores this exact order: the recorded index survives
        // the sequential removals the transfer performs.
        _cloneSourceOrder[clone]=originalOrder;
        // DriverView-created notify (listener/600/500 to the driver-view vtable slot).
        clone.NotifyDriverViewCreated();
        return clone;
    }

    /// <summary>Decoded 0x522138 special-connected walk for the split owner.</summary>
    private bool SplitSpecialConnected(TrainVehicle owner,TrainVehicle? previous)
    {
        var membership=_splitServices!.Membership;
        TrainVehicle? current=owner;
        for(int guard=0;current is not null&&guard<4096;guard++)
        {
            if(current.SpecialCoupling!=0||current.DriverScript is not null)return true;
            var front=membership.Front(current);
            var rear=membership.Rear(current);
            TrainVehicle? next;
            if(ReferenceEquals(front,rear))next=null;
            else if(previous is not null&&ReferenceEquals(previous,front))next=rear;
            else next=front;
            if(next is null)return false;
            bool frontSide=ReferenceEquals(next,front);
            if((frontSide?membership.FrontConnected(current):membership.RearConnected(current))==0)
                return false;
            previous=current;current=next;
        }
        return false;
    }

    /// <summary>Bind the map's bOtt turntable records: the decoded TrackStretch +0xc0/+0xc4
    /// owner words are written only by MOTurntable route-load code, so the outlet lists are the
    /// real owner-record source for the TrackGraphLine walk. The window binds the scene network;
    /// a host binds the same map records directly.</summary>
    public void BindTrackLineOwnerRecords(IEnumerable<TurntableRecord> records)
    {
        ArgumentNullException.ThrowIfNull(records);
        _trackLineOwnerRecords=records.ToList();
    }

    /// <summary>The decoded per-outlet TrackStretch owner spec for a handle: the owning
    /// turntable record and the outlet spec name (tracko1..tracko9/tracki1 in authored outlet
    /// order). Null when the handle is not a turntable outlet.</summary>
    public (int OwnerId,int SpecIndex,string SpecName)? TrackLineOwnerSpec(uint handle)
    {
        if(IndustryTrackLineOwnerSpec83(handle) is{}industry)return industry;
        var found=OwnerRecordGlobal(handle);
        if(found is not { } record)return null;
        int count=0;
        foreach(var table in OwnerRecords())
            if(table.AuthoredOutletOrder.Contains(handle))
                count=table.AuthoredOutletOrder.Count;
        string name=count>0&&record.SpecId==(uint)(count-1)
            ?"tracki1":"tracko"+(record.SpecId+1);
        return (record.OwnerId,(int)record.SpecId,name);
    }

    private IEnumerable<TurntableRecord> OwnerRecords()
        =>Network.Turntables is TurntableNetwork attached
            ?attached.Tables.Select(table=>table.Record):_trackLineOwnerRecords;

    private (int OwnerId,uint SpecId)? OwnerRecordGlobal(uint handle)
    {
        foreach(var record in OwnerRecords())
        {
            for(int index=0;index<record.AuthoredOutletOrder.Count;index++)
                if(record.AuthoredOutletOrder[index]==handle)
                    return (record.RecordOffset,(uint)index);
        }
        return null;
    }

    /// <summary>The decoded WorldList registration owner used by the split publisher.</summary>
    public NativeWorldRegistrationList WorldRegistrationList => _worldRegistrationList;

    /// <summary>The assembled decode split owner services (0x543518).</summary>
    public NativeManagerSplit.Services<TrainVehicle,object> SplitServices => _splitServices ??
        throw new InvalidOperationException("Compose the native world before using the split owner.");

    /// <summary>Aggregate-only helper over the active clone managers: the decoded aggregate
    /// recompute (0x5792d0) over the clone's counted members with the loaded MaxSpeedMps and
    /// the posted flag clear. This is deliberately NOT the clone's motion owner: the real
    /// per-frame main/post step is the NativeProductionWorld manager row over the clone's
    /// own graph/member list. Member kinematics remain owned by the world movement path.</summary>
    public int StepActiveCloneManagers(float dt)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(dt);
        if(ManagerMembership is null)
            throw new InvalidOperationException(
                "Bind the native manager membership before stepping clone managers.");
        foreach(var clone in _activeCloneManagers)
        {
            if(_retiredCloneManagers.Contains(clone))continue;
            RecomputeCloneAggregate(clone);
            clone.State.PostPending=0;
        }
        return _activeCloneManagers.Count(clone=>!_retiredCloneManagers.Contains(clone));
    }

    /// <summary>Insert a vehicle into the world+0xcc0 deferred-owner set by running the
    /// decoded per-vehicle deferral (native 0x5467f0) for a member of a manager that is
    /// being released (native 0x571b08). It is not a general-purpose queue: a call outside
    /// the manager release receiver is refused by name.
    ///
    /// Decoded order: DriverView::Forget(owner) (0x3cd75c) and WorldList::Unregister(owner)
    /// (0x8438dc, keyed by owner+0x10) remove the owner from the published view; then
    /// +0x22c |= 1, +0xb30 = 1, the member endpoint +0x218 is dispatched and the owner is
    /// inserted into the set. The +0xb30 gate means a second deferral of the same owner is
    /// a no-op (0x5467f0 only runs while the word is below 1). The set is transient: no save
    /// owner writes its header.</summary>
    public NativeDeferredOwnerRecord? AddDeferredVehicle(TrainVehicle car)
    {
        ArgumentNullException.ThrowIfNull(car);
        if(!_releasingMembers.Contains(car)&&!_deletingSourceVehicles83.Contains(car))
            throw new InvalidOperationException(
                "The per-vehicle deferral (native 0x5467f0) is only reached from the manager "+
                "release receiver (native 0x571b08); refusing to queue vehicle '"+car.SourceKey+
                "' arbitrarily.");
        if(_deferredVehicles.TryGetValue(car,out var existing))return existing;
        ValidateDeferredMember(car);
        var motion=car.SourceGeometry!.Motion!;
        // 0x5467f0's own guard: flag != 0 and vehicle+0xb30 < 1 before the deferral runs.
        if(motion.MotionBlockerWord>=1)return null;
        bool deleteVehicle=_deletingSourceVehicles83.Contains(car);
        if(deleteVehicle)
        {
            // World.DeleteVehicle414784 calls5467f0(car,1,1), unlike
            // DeleteTrain's(car,1,0). These writes precede BOTH pair clears.
            car.ObjectFlags.Receiver(car.ObjectFlags.SetBits(NativeDeferredOwnerRecord.DeferredFlag));
            _messageEndpoints[car].Dispatch();_deferredDispatchCount++;
            motion.MotionBlockerWord=1;
            ClearDeletedVehiclePeers83(car);
        }
        // 0x3cd75c DriverView::Forget(owner).
        _worldDriverView.Forget(car.NativeIdentity);
        // 0x8438dc WorldList::Unregister(owner): slot keyed by owner+0x10, owner link
        // cleared and the owner's vtable+0x34 detach invoked.
        _worldRegistrationList.UnregisterOwner(car.WorldListLink,car.NativeIdentity);
        // 0x5467f0: +0x22c |= 1, +0xb30 = 1, dispatch the member endpoint vehicle+0x218.
        if(!deleteVehicle)
        {
            car.ObjectFlags.Receiver(car.ObjectFlags.SetBits(NativeDeferredOwnerRecord.DeferredFlag));
            motion.MotionBlockerWord=1;_messageEndpoints[car].Dispatch();_deferredDispatchCount++;
        }
        var record=new NativeDeferredOwnerRecord{Identity=car.NativeIdentity,Owner=car};
        // 0x3a0038(owner+0x218) at the retire threshold and the member notification at
        // deferral go through the same per-member endpoint; the port counts dispatches.
        record.Dispatch=_=>{
            _deferredDispatchCount++;
            _deferredRetireDispatches++;
            if(_messageEndpoints.TryGetValue(car,out var endpoint))endpoint.Dispatch();
        };
        // 0x410bbc is reached only from the Vehicle destructor; the port's destructor owner
        // is this erase, and the world+0xcc0 drain invokes it per element (0x42aa24).
        record.Destroy=_=>EraseDeferredVehicle(car);
        _deferredOwnerQueue.Insert(record);
        _deferredVehicles[car]=record;
        if(deleteVehicle)_deletedSourceVehicles83.Add(car.SourceKey);
        return record;
    }

    /// <summary>Refuse before any store when a member lacks an owner the deferred contract
    /// needs (identity, motion word, message endpoint, world DriverView).</summary>
    private void ValidateDeferredMember(TrainVehicle car)
    {
        if(car.NativeIdentity==0)
            throw new NotSupportedException(
                "No allocated native identity (vehicle+0x10) for deferred-owner car '"+
                car.SourceKey+"'; the world-list unregister is keyed by that identity.");
        if(car.SourceGeometry?.Motion is null)
            throw new NotSupportedException(
                "No motion owner (vehicle+0x8c/+0xb30) for deferred-owner car '"+car.SourceKey+"'.");
        if(!_messageEndpoints.ContainsKey(car))
            throw new NotSupportedException(
                "No composed member message endpoint (vehicle+0x218) for deferred-owner car '"+
                car.SourceKey+"'.");
        if(!_worldDriverView.Present)
            throw new NotSupportedException(
                "No world DriverView (world+0xbb8) bound for the decoded deferred-owner "+
                "forget 0x3cd75c.");
    }

    /// <summary>The decoded manager release receiver (native 0x571b08): for every member of
    /// the manager's native member container (manager+0x1d0) run the per-vehicle deferral
    /// 0x5467f0(member, 1, 0) in container order, then commit the "Train"/"Cleanup" message
    /// against the manager's own message channel (manager+0x40). Called only when a manager is
    /// released: the world's frame detects a manager consumed between frames, or an owner
    /// releases one explicitly. It never queues arbitrary vehicles and never runs per frame.
    /// </summary>
    public int ReleaseManager(Train manager)
    {
        ArgumentNullException.ThrowIfNull(manager);
        if(!Trains.Contains(manager))
            throw new InvalidDataException(
                "The released manager '"+manager.Name+"' is not a composed world manager.");
        if(ManagerMembership is null)
            throw new NotSupportedException(
                "Bind the native manager membership before releasing manager '"+manager.Name+"'.");
        if(!ManagerMembership.Owners.TryGetValue(manager,out var owner))
            throw new NotSupportedException(
                "No native manager membership owner (manager+0x1d0) bound for released "+
                "manager '"+manager.Name+"'.");
        if(!_emptySteps.TryGetValue(manager,out var cleanup))
            throw new NotSupportedException(
                "No manager release/Cleanup owner (native 0x571b08, manager+0x40) bound for '"+
                manager.Name+"'.");
        var members=owner.Members.Ordered.ToArray();
        foreach(var car in members)ValidateDeferredMember(car);
        foreach(var car in members)_releasingMembers.Add(car);
        try
        {
            foreach(var car in members)AddDeferredVehicle(car);
        }
        finally
        {
            foreach(var car in members)_releasingMembers.Remove(car);
        }
        // The decoded release commits "Train"/"Cleanup" against the manager's message
        // channel (the same deterministic Cleanup send the empty-manager path owns).
        cleanup.SendCleanup();
        _managerReleaseCleanupMessages++;
        _managerReleases++;
        _lastReleasedMemberIdentities=members.Select(car=>car.NativeIdentity).ToArray();
        _managerReleaseEvents.Add(new NativeManagerReleaseEvent
        {
            Manager=manager,
            ManagerIdentity=manager.NativeIdentity,
            Members=members.Select(car=>car.SourceKey).ToArray(),
            CleanupMessages=1,
        });
        return members.Length;
    }

    /// <summary>0x410bbc: erase the deferred element through its destructor. The native call
    /// is reached only from the Vehicle destructor, so a car that is not a set element is a
    /// port invariant violation, and a car whose motion owner is absent is refused by name
    /// rather than erasing an element the deferral never owned.</summary>
    public void EraseDeferredVehicle(TrainVehicle car)
    {
        ArgumentNullException.ThrowIfNull(car);
        if(!_deferredVehicles.TryGetValue(car,out var record))
            throw new InvalidOperationException(
                "Car '"+car.SourceKey+"' is not a world+0xcc0 element; the decoded erase "+
                "0x410bbc is only reached from the element's destructor.");
        if(car.SourceGeometry?.Motion is null)
            throw new NotSupportedException(
                "No motion owner (vehicle+0x8c) for deferred-owner car '"+car.SourceKey+
                "'; the destructor erase 0x410bbc cannot run.");
        if(!_deferredOwnerQueue.Erase(record))
            throw new InvalidOperationException(
                "The world+0xcc0 set lost the record for car '"+car.SourceKey+
                "' before its destructor erase.");
        _deferredVehicles.Remove(car);
        _nativeBogieRetirement?.Invoke(car);
        // The native destructor destroys the flags word with the object; the port's car
        // object survives, so it releases exactly the two bits the deferred contract added.
        car.ObjectFlags.Receiver(car.ObjectFlags.ClearBits(
            NativeDeferredOwnerRecord.DeferredFlag|NativeDeferredOwnerRecord.RetiredFlag));
    }

    /// <summary>Set the decoded identity-target record (object +0x21c, object +0x68 position
    /// through the scene-load ledger) with the native defaults. The native +0x21c word is the
    /// target object pointer; the port stores the object's numeric +0x10 identity (the
    /// documented component-identity substitution), and the distance branch resolves that
    /// identity back through the SAME ledger entry for its +0x68 pose, so the identity and
    /// position cannot come from two different maps.
    ///
    /// A route id that is not live, was unloaded, or whose binding was replaced after the
    /// caller resolved it is refused by name: the native setter would store the pointer of
    /// an object that no longer exists, and retargeting the replacement would silently
    /// point the train at a different object.</summary>
    public void SetTargetIdentity(Train train,string routeObjectId)
    {
        ArgumentNullException.ThrowIfNull(train);
        ArgumentException.ThrowIfNullOrEmpty(routeObjectId);
        var map=_mapObjectIdentities ??
            throw new NotSupportedException(
                "No producer bound for the scene-load map-object identity ledger used by "+
                "identity targets: the composition was not given the ledger the ObjectServices "+
                "identity is bound from.");
        SetTargetIdentity(train,map.Resolve(routeObjectId));
    }

    /// <summary>Set the identity-target record from an entry the caller already resolved
    /// through the composition's ledger (the script-target path). The entry is revalidated:
    /// a binding that was unloaded or replaced since resolution is refused by name.</summary>
    public void SetTargetIdentity(Train train,
        NativeMapObjectIdentityMap.Entry entry)
    {
        ArgumentNullException.ThrowIfNull(train);
        ArgumentException.ThrowIfNullOrEmpty(entry.RouteObjectId);
        var map=_mapObjectIdentities ??
            throw new NotSupportedException(
                "No producer bound for the scene-load map-object identity ledger used by "+
                "identity targets: the composition was not given the ledger the ObjectServices "+
                "identity is bound from.");
        if(!map.TryFromNativeId(entry.NativeId,out string liveRouteId)||
            !string.Equals(liveRouteId,entry.RouteObjectId,StringComparison.Ordinal)||
            !map.TryPose(entry.RouteObjectId,out NativeSpatialPosition livePose)||
            livePose!=entry.Pose)
            throw new InvalidOperationException(
                "Script target object '"+entry.RouteObjectId+"' (native id "+entry.NativeId+
                ") is no longer the live scene-load binding: the object was unloaded or "+
                "replaced by a newer generation. Refusing to retarget a different object.");
        var state=train.Physics.EngineControls.Graph.State;
        state.TargetPose=null;
        state.TargetObject=entry.NativeId;
        state.TargetArea=0;
        state.TargetAreaBounds=null;
        state.TargetReference=null;
        state.TargetMinimumSpeed=3f;
        state.TargetMinimumDistance=0f;
        state.ExtraBrake=0;
    }

    /// <summary>Drain the world+0xcc0 deferred-owner set through each element's destructor
    /// (decoded world-owner destroy 0x42aa24); returns how many elements were in the set.</summary>
    public int DrainDeferredOwners() => _deferredOwnerQueue.Drain();

    /// <summary>Manager release receivers (native 0x571b08) that ran.</summary>
    public int ManagerReleases => _managerReleases;
    /// <summary>"Train"/"Cleanup" messages the manager release receiver committed.</summary>
    public int ManagerReleaseCleanupMessages => _managerReleaseCleanupMessages;
    /// <summary>The identities the last manager release deferred, in manager container order.</summary>
    public IReadOnlyList<uint> LastReleasedMemberIdentities => _lastReleasedMemberIdentities;

    /// <summary>Whether the car is in the world+0xcc0 deferred-owner set.</summary>
    public bool IsDeferredVehicle(TrainVehicle car)
    {
        ArgumentNullException.ThrowIfNull(car);
        return _deferredVehicles.ContainsKey(car);
    }

    /// <summary>The world+0x814 deferred-manager list populated by the split enqueue.</summary>
    public IReadOnlyList<NativeManagerClone> DeferredSplitClones => _deferredSplitClones;

    /// <summary>The managers the deferred-split flush has moved into the world's active order.</summary>
    public IReadOnlyList<NativeManagerClone> ActiveCloneManagers => _activeCloneManagers;

    /// <summary>Decoded world+0x814 deferred-split flush (0x75d7f4): promote every enqueued
    /// clone into a first-class manager in the world's dynamic manager order. Each clone gets
    /// its own NativeManagerControlGraph over clone.State, member accessor, main services,
    /// post schedule, follow-up and empty/retire step. Preflight runs over ALL pending clones
    /// before any manager is created or member is moved, so a genuinely missing owner throws
    /// a named NotSupportedException without a half-activated manager.</summary>
    public int FlushDeferredSplits()
    {
        if(_deferredSplitClones.Count==0)
        {
            _publishBatch.DeferredSplits.Clear();
            return 0;
        }
        var pending=_deferredSplitClones.Distinct().ToArray();
        foreach(var clone in pending)ValidateDeferredSplitClone(clone);
        var built=new List<(NativeManagerClone Clone,NativeProductionWorld.Manager Manager)>();
        foreach(var clone in pending)
        {
            if(clone.Activated)continue;
            built.Add((clone,CreateCloneManagerRecord(clone)));
        }
        foreach(var (clone,_) in built)
        {
            clone.Activate();
            _activeCloneManagers.Add(clone);
        }
        _publishBatch.DeferredSplits.Clear();
        _deferredSplitClones.Clear();
        RefreshFollowupMaps();
        return built.Count;
    }

    /// <summary>Messages the inline empty-manager path posted for retired split clones.</summary>
    public int SplitCloneCleanupMessages => _cloneCleanupMessages;
    public int SplitCloneDeletedMessages => _cloneDeletedMessages;
    /// <summary>The Cleanup/Deleted messages posted for one split clone's retirement.</summary>
    public (int Cleanup,int Deleted) SplitCloneRetirementMessages(NativeManagerClone clone)
    {
        ArgumentNullException.ThrowIfNull(clone);
        return _cloneRetirementMessages.TryGetValue(clone,out var counts)?counts:(0,0);
    }
    /// <summary>Whether the clone is currently a manager in the world's active order.</summary>
    public bool IsSplitCloneActive(NativeManagerClone clone)
        => clone is not null&&_activeCloneManagers.Contains(clone)&&
            !_retiredCloneManagers.Contains(clone);

    /// <summary>The decoded frame-driver publication batch (0x43c014).</summary>
    public NativeWorldPublicationBatch PublicationBatch => _publishBatch;

    /// <summary>The captured frame time owner used by the scene deadlines (0xf26450).</summary>
    public NativeFrameTime FrameTime => _frameTime;

    /// <summary>Decoded 0x521074: the nearest-member audio selection output writer.</summary>
    public void PublishAudioSelection(Train train,uint identity,uint selected)
    {
        ArgumentNullException.ThrowIfNull(train);
        PublishAudioSelection(train.Vehicles,identity,selected,train.Name);
    }

    private void PublishAudioSelection(IReadOnlyList<TrainVehicle> members,uint identity,
        uint selected,string manager)
    {
        var car=members.FirstOrDefault(v=>v.NativeIdentity==identity)
            ?? throw new InvalidDataException(
                "Audio selection for unknown member '"+identity+"' on manager '"+manager+"'.");
        ApplyAudioSelection88(car,selected);
    }

    private void ApplyAudioSelection88(TrainVehicle car,uint selected)
    {
        _audioAdmissions[car].Receiver(unchecked((byte)selected));
        if(_bogeyLists.TryGetValue(car,out var items))items.ApplySelection(unchecked((byte)selected));
    }

    /// <summary>Decoded 0x57e894: accumulate |speed|*dt and build the banded request.</summary>
    public NativeTrackAudioRequest RequestTrackAudio(Train train,uint identity,float dt)
    {
        ArgumentNullException.ThrowIfNull(train);
        return RequestTrackAudio(_trackAudioRequests[train],
            train.Physics.EngineControls.Graph.State,train.Vehicles,identity,dt,train.Name);
    }

    private NativeTrackAudioRequest RequestTrackAudio(List<NativeTrackAudioRequest> requests,
        NativeManagerState state,IReadOnlyList<TrainVehicle> members,uint identity,float dt,
        string manager)
    {
        var car=members.FirstOrDefault(v=>v.NativeIdentity==identity)
            ?? throw new InvalidDataException(
                "Track audio for unknown member '"+identity+"' on manager '"+manager+"'.");
        int edge=car.SourceGeometry?.Coordinate.Edge??-1;
        if(edge<0||_stretchGates is null||!_stretchGates.HasHandle((uint)edge))
            throw new NotSupportedException(
                "No producer bound for the member+0xabc TrackStretch owner used by "+
                "RequestTrackAudio (0x57e894); the authored route has no record for edge "+
                edge+".");
        if(_soundGates[car].SuppressesHelper)return default;
        float speed=_motionSamples.TryGetValue(car,out var sample)&&sample.MassKg>0
            ?(float)sample.SpeedMetresPerSecond():0f;
        var request=NativeTrackAudioRequest.Build(identity,state.TrackAudioAccumulator,
            speed,dt,out var accumulator);
        state.TrackAudioAccumulator=accumulator;
        requests.Add(request);
        return request;
    }

    /// <summary>Run the manager's decoded driver-spatial row (audio selection) for verification
    /// without advancing the whole frame pipeline.</summary>
    public void RunDriverSpatial(Train manager,float dt)
    {
        ArgumentNullException.ThrowIfNull(manager);
        if(!_managerChains.TryGetValue(manager,out var chain))
            throw new InvalidDataException("No composed chain for manager '"+manager.Name+"'.");
        chain.MainServices.DriverSpatial(dt);
    }

    /// <summary>The manager's audio resource handles (+0x24c/+0x268) and cancel owner.</summary>
    public NativeManagerAudioResources AudioResources(Train manager)
    {
        ArgumentNullException.ThrowIfNull(manager);
        return _audioResources.TryGetValue(manager,out var resources)
            ? resources
            : throw new InvalidDataException(
                "No composed audio resources for manager '"+manager.Name+"'.");
    }

    /// <summary>The manager's decoded track-audio requests (0x57e894).</summary>
    public IReadOnlyList<NativeTrackAudioRequest> TrackAudioRequests(Train manager)
    {
        ArgumentNullException.ThrowIfNull(manager);
        return _trackAudioRequests.TryGetValue(manager,out var requests)
            ? requests
            : throw new InvalidDataException(
                "No composed track-audio requests for manager '"+manager.Name+"'.");
    }

    /// <summary>The member's +0x8d0 audio-admission output store (0x521074 writer).</summary>
    public NativeActorAudioAdmission AudioAdmission(TrainVehicle car)
    {
        ArgumentNullException.ThrowIfNull(car);
        return _audioAdmissions.TryGetValue(car,out var admission)
            ? admission
            : throw new InvalidDataException(
                "No composed audio admission for car '"+car.SourceKey+"'.");
    }

    /// <summary>The member's +0xb5f sound gate (the selection INPUT gate).</summary>
    public NativeVehicleSoundGate SoundGate(TrainVehicle car)
    {
        ArgumentNullException.ThrowIfNull(car);
        return _soundGates.TryGetValue(car,out var gate)
            ? gate
            : throw new InvalidDataException(
                "No composed sound gate for car '"+car.SourceKey+"'.");
    }

    /// <summary>The member+0x434 Bogey list, populated from the authored SourceParts bogies.</summary>
    public NativeMemberBogeyList BogeyList(TrainVehicle car)
    {
        ArgumentNullException.ThrowIfNull(car);
        return _bogeyLists.TryGetValue(car,out var bogies)
            ? bogies
            : throw new InvalidDataException(
                "No composed bogey list for car '"+car.SourceKey+"'.");
    }

    /// <summary>The world+0xcc0 deferred-owner set (empty in the captured world).</summary>
    public NativeDeferredOwnerQueue DeferredOwnerQueue => _deferredOwnerQueue;

    /// <summary>The per-manager deferred observed slot (manager+0x94/+0x98/+0x9c).</summary>
    public NativeManagerDeferredSlot? ManagerDeferredSlot(Train manager)
    {
        ArgumentNullException.ThrowIfNull(manager);
        return _deferredSlots.TryGetValue(manager,out var slot)?slot:null;
    }

    /// <summary>The per-car sway oscillator (member+0xac4).</summary>
    public NativeMemberSway Sway(TrainVehicle car)
    {
        ArgumentNullException.ThrowIfNull(car);
        return _sways.TryGetValue(car,out var sway)
            ? sway
            : throw new InvalidDataException(
                "No composed sway oscillator for car '"+car.SourceKey+"'.");
    }

    /// <summary>The per-car previous-frame attitude copy (+0xaac..+0xab8).</summary>
    public NativePreviousAttitude PreviousAttitude(TrainVehicle car)
    {
        ArgumentNullException.ThrowIfNull(car);
        return _previousAttitudes.TryGetValue(car,out var attitude)
            ? attitude
            : throw new InvalidDataException(
                "No composed previous attitude for car '"+car.SourceKey+"'.");
    }

    /// <summary>The per-car speed flags (vehicle +0xc10/+0xc11) created by the last
    /// composition. The post callback clears them above the decoded 1 m/s threshold.</summary>
    public NativeVehicleMotionFlags MotionFlags(TrainVehicle car)
    {
        ArgumentNullException.ThrowIfNull(car);
        return _motionFlags.TryGetValue(car,out var flags)
            ? flags
            : throw new InvalidDataException(
                "No composed motion flags for car '"+car.SourceKey+"'.");
    }

    /// <summary>The per-car motion sample (vehicle +0x410) created by the last
    /// composition. Its values come from the car's physics owner.</summary>
    public NativeMemberMotionSample MotionSample(TrainVehicle car)
    {
        ArgumentNullException.ThrowIfNull(car);
        return _motionSamples.TryGetValue(car,out var sample)
            ? sample
            : throw new InvalidDataException(
                "No composed motion sample for car '"+car.SourceKey+"'.");
    }

    /// <summary>One record per consist car, assembled from the car's real owners; the
    /// physics-owner functions without a producer are named boundaries.</summary>
    private Dictionary<TrainVehicle,NativeManagerProductionServices<TrainVehicle>.Vehicle>
        BuildVehicleRecords(Train train,
            NativeEngineControlTick.Controls sharedControls,
            out IReadOnlyDictionary<TrainVehicle,NativeVehicleControlOwner> controls,
            IReadOnlyDictionary<TrainVehicle,NativeVehicleControlOwner>? retainedControls=null,
            IReadOnlyList<TrainVehicle>? members=null)
    {
        var records=new Dictionary<TrainVehicle,NativeManagerProductionServices<TrainVehicle>.Vehicle>();
        var controlOwners=new Dictionary<TrainVehicle,NativeVehicleControlOwner>();
        foreach(var car in members??train.Vehicles)
        {
            var state=car.Dynamics ?? throw new InvalidDataException(
                "Car '"+car.SourceKey+"' has no physics owner for the manager chain.");
            var air=state.Air ?? throw new InvalidDataException(
                "Car '"+car.SourceKey+"' has no air owner for the manager chain.");
            var control=retainedControls is not null?retainedControls[car]:
                NativeVehicleControlOwnerFactory.Create(car.SourceKey,air,state.NativeForce);
            // The chain checks that the per-car controls and tick services alias the
            // current manager graph's EngineControls; native cars share that object.
            control.SharedControls=sharedControls;
            _controlOwners[car]=control;
            BindNativeSourceCurve(car);
            var channels=NativeVehicleControlOwnerFactory.CreateChannels();
            // Powered cars get the application's own tick services (same construction its
            // solver uses). Cars without a loaded engine or a curve query keep a named
            // boundary for the tick members but still alias the shared controls, so the
            // chain's identity rule is satisfied and the first unbound member says which.
            var tick=car.Spec.Engine is { } tickEngine && state.CurveQuery is { } tickCurve
                ? state.NativeForce.EnsureControlServices(state,tickEngine,train.Physics,
                    train.UsesNativeBoundedDcc,tickCurve,
                    // Per-car physical control orientation: the manager reverser request is
                    // applied along each car's own authored axis. A consist authored with
                    // mixed directions (e.g. an HST power car at each end, or a rake reversed
                    // by coupling) would otherwise have its units pushing against each other.
                    () => PhysicalMembership is { } physical &&
                        physical.ControlOrientation(car) != 0,
                    ()=>control.SharedControls,()=>CurrentMemberBoundedDcc83(car))
                : GapTickServices(car.SourceKey,sharedControls);
            var stop=NativeVehicleControlOwnerFactory.CreateStopRequest();
            var audio=NativeVehicleControlOwnerFactory.CreateAudioAdmission();
            var masks=NativeVehicleControlOwnerFactory.CreateSpecificationMaskOwners();RegisterPantographMasks98(car,masks);
            var memberFlag=NativeVehicleControlOwnerFactory.CreateMemberFlag();
            var secondary=new NativeActorSecondaryRefresh();
            // vehicle +0x410 motion sample, seeded from the car's specification frame
            // (+0xc24 +0x2d0) exactly as the captured original stores it.
            var motionSample=new NativeMemberMotionSample();
            var massMotion=car.SourceGeometry?.Motion??throw new InvalidDataException("No physical mass owner for "+car.SourceKey);
            motionSample.BindPhysics(massMotion,state.NativeForce.Pipeline.Motion);
            state.NativeMassProvider=()=>massMotion.MassKg;
            // The physics owner's mass starts at the specification frame's FLOAT tare mass
            // (member+0xc24 +0x2d0); cargo mass enters through the product queue and the
            // momentum comes from the car's force pipeline. SecondPost's decoded writer
            // (0x89a588) rebases momentum when that total mass changes.
            if(ManagerMembership is not null &&
               ManagerMembership.MemberState.TryGetValue(car,out var memberNativeState))
                if(!(motionSample.MassKg>0))motionSample.SeedMass(memberNativeState.Specification.Value2d0);
            _motionSamples[car]=motionSample;
            // The callback's tail clears vehicle +0xc10/+0xc11 above 1 m/s; the captured
            // cars have both bytes 0.
            _motionFlags[car]=new NativeVehicleMotionFlags();
            _derailStates[car]=new NativeVehicleDerailState(()=>ManagerSourceOwner(car).Failure.Derailed,
                value=>ManagerSourceOwner(car).Failure.Derailed=value);
            // vehicle+0xb5d: captured 0 on every car and captured managers are in mode 1,
            // so the mode-2 helper branch is not taken in normal captured play.
            // member+0x408 post-time holder: the connected-mode holder the membership
            // lifecycle publishes through, the car's physics window and the frame time.
            if(ManagerMembership is null ||
               !ManagerMembership.MemberState.TryGetValue(car,out var postState))
                throw new InvalidOperationException(
                    "No native membership state for car '"+car.SourceKey+"' while building the post owners.");
            _postTimes[car]=new NativeMemberPostTime
            {
                Mode=postState.ConnectedMode,
                Physics=motionSample,
            };
            _postTimes[car].SeedMass(motionSample.MassKg);
            control.SecondaryPhysicalMass=()=>motionSample.MassKg;
            _productMasses[car]=new NativeMemberProductMass();
            if(_productMassProvider is not null)
                _productMasses[car].Receiver(_productMassProvider(car));
            _soundGates[car]=new NativeVehicleSoundGate();
            _speedSounds[car]=new NativeMemberSpeedSound();
            _audioAdmissions[car]=audio;
            if(_secondPostInputs?.EngineControls is { } engineControls)
                _engineControls[car]=engineControls(car);
            _soundChannels[car]=new NativeMemberSoundChannels();
            // The native constructor 0x51db80 runs at scene load: Period 5.0 and
            // LastTime = the frame clock at that moment. The composition is that moment in
            // the port, so the first force-enabled frame steps from here instead of treating
            // the member as never constructed.
            _steppedLevels[car]=new NativeMemberSteppedLevel();
            _steppedLevels[car].Init(NativeMemberSteppedLevel.DefaultPeriod,
                (float)FrameTime.Seconds);
            _voices[car]=new NativeMemberVoices
            {
                HornValue=_secondPostInputs?.HornValue?.Invoke(car),
            };
            _gapSigns[car]=new NativeGapSigns();
            _previousAttitudes[car]=new NativePreviousAttitude();
            _sways[car]=new NativeMemberSway();
            var bogeyList=new NativeMemberBogeyList();
            foreach(var part in car.SourceParts.Where(p=>p.IsBogey))
                bogeyList.Items.Add(new NativeMemberBogeyList.Item{Name=part.Name});
            _secondPostInputs?.SteamCatalog?.Bind(car,bogeyList);
            tick=BindNativeSteamOwner(car,control,tick);
            _bogeyLists[car]=bogeyList;
            _announcements[car]=new NativeAnnouncementSound();
            _engineSounds[car]=new NativeEngineSound();
            _steam[car]=new NativeMemberSteamSound();
            _messageEndpoints[car]=CreateSourceVehicleEndpoint(car.NativeIdentity);
            _slackSounds[car]=new NativeCouplerSlackSound();
            if(_secondPostInputs?.SlackEnabled is { } slackEnabled)
                _slackSounds[car].EnabledReceiver(slackEnabled(car));
            _flagPublications[car]=new NativeVehicleFlagPublication
            {
                // vehicle+0x8f0 is 1 on every captured car; the caches themselves are
                // attached by the consuming sound-side owner.
                AccumulatorFlag=1,
            };
            string topic(string what)=>what+" (car '"+car.SourceKey+"')";
            records[car]=NativeVehicleChainAssembler.Build(car,ManagerSourceOwner(car),channels,control,tick,                stop,audio,masks,memberFlag,secondary,
                ()=>car.Spec.Engine is { } engine
                    ? (double)GameplayControlSpecification.Read(engine,0x168)
                    : 0d,
                () => state.NativeForce.Effort.SmoothedForce,
                // The publisher's specification scale is the EngineSpec constant at +0x178
                // (native 0x5dab64 writes 120000.0f unconditionally); only powered cars enter
                // the effort branch that reads it.
                ()=>car.Spec.Engine is { } scaleEngine
                    ? (float)GameplayControlSpecification.Read(scaleEngine,0x178)
                    : throw new NotSupportedException(
                        "No specification owner for the channel scale on car '"+car.SourceKey+"'."),
                // vehicle+0x910 retains the previous load. The scalar preserves the feedback
                // without allocating a cache node just to read the published value.
                ()=>channels.Effort.Caches.Count>0?channels.Effort.Caches[0].Value:channels.Effort.Value,
                // car controls +0x22c is the per-car engine tick's smoothed handle, decoded as
                // blend = 1 - powf(1-rate, dt/0.03) toward manager+0xc4.
                ()=>control.Tick.Handle,
                ()=>NativeSecondaryBody(car),
                ()=>_postTimes[car].MassKg);
            controlOwners[car]=control;
            // Retained once; a split clone manager builds its per-car view from this record
            // instead of re-running the assembler (which would fork per-car owners).
            _vehicleRecords[car]=records[car];
            EnsureNativeVehicleAnimation(car);
        }
        controls=controlOwners;
        return records;
    }

    /// <summary>The per-car engine control tick services: a named boundary until the
    /// car's force spec, curve, boundedness and orientation owners are supplied.</summary>
    private bool CurrentMemberBoundedDcc83(TrainVehicle car)
    {
        // The engine force callbacks must reload the SAME manager link as the
        // control tick after a physical split/merge, including its reverser.
        var state=ManagerOfCar(car) switch
        {
            NativeManagerClone clone=>clone.State,
            Train train=>train.Physics.EngineControls.Graph.State,
            _=>throw new InvalidDataException("DCC member has no live native manager.")
        };
        return NativeTrainControl.IsBounded((int)state.ControlType,true,state.ForceEnabled!=0);
    }
    private static NativeEngineControlTick.Services GapTickServices(string car,
        NativeEngineControlTick.Controls sharedControls)
    {
        NotSupportedException Gap(string member)=>new(
            "No producer bound for the per-car engine tick "+member+" (car '"+car+"').");
        return new()
        {
            Grade=()=>throw Gap("Grade"),
            PhysicsPresent=()=>throw Gap("PhysicsPresent"),
            PhysicsGrade=(_,_)=>throw Gap("PhysicsGrade"),
            PhysicsResistance=()=>throw Gap("PhysicsResistance"),
            PhysicsControl=_=>throw Gap("PhysicsControl"),
            PhysicsApplyResistance=_=>throw Gap("PhysicsApplyResistance"),
            SharedControls=()=>sharedControls,
            Specification=_=>throw Gap("Specification"),
            Power=(_,_)=>throw Gap("Power"),
            Clock=()=>throw Gap("Clock"),
        };
    }

    /// <summary>A read-only table with no producer: every access is a named boundary so a
    /// consumer cannot mistake an empty table for real data.</summary>
    private sealed class GapReadOnlyDictionary<TKey,TValue>(string what)
        : IReadOnlyDictionary<TKey,TValue> where TKey : notnull
    {
        public TValue this[TKey key]=>throw new NotSupportedException(
            "No producer bound for "+what+".");
        public IEnumerable<TKey> Keys=>throw new NotSupportedException(
            "No producer bound for "+what+".");
        public IEnumerable<TValue> Values=>throw new NotSupportedException(
            "No producer bound for "+what+".");
        public int Count=>throw new NotSupportedException(
            "No producer bound for "+what+".");
        public bool ContainsKey(TKey key)=>throw new NotSupportedException(
            "No producer bound for "+what+".");
        public bool TryGetValue(TKey key,out TValue value)=>throw new NotSupportedException(
            "No producer bound for "+what+".");
        public IEnumerator<KeyValuePair<TKey,TValue>> GetEnumerator()=>throw new NotSupportedException(
            "No producer bound for "+what+".");
        System.Collections.IEnumerator System.Collections.IEnumerable.GetEnumerator()=>GetEnumerator();
    }

    // A value that is required at composition time and has no producer.
    private static T GapValue<T>(string what)
        =>throw new NotSupportedException("No producer bound for "+what+".");
    private static Action GapVoid(string what)
        =>()=>throw new NotSupportedException("No producer bound for "+what+".");
    private static Action<T> GapVoid<T>(string what)
        =>_=>throw new NotSupportedException("No producer bound for "+what+".");
    private static Action<A,B> GapVoid<A,B>(string what)
        =>(_,_)=>throw new NotSupportedException("No producer bound for "+what+".");
    private static Func<T> GapFunc<T>(string what)
        =>()=>throw new NotSupportedException("No producer bound for "+what+".");
    private static Func<A,T> GapFunc<A,T>(string what)
        =>_=>throw new NotSupportedException("No producer bound for "+what+".");
    private static Func<A,B,T> GapFunc<A,B,T>(string what)
        =>(_,_)=>throw new NotSupportedException("No producer bound for "+what+".");
}

/// <summary>One completed manager-release receiver (native 0x571b08): the released manager,
/// its ordered native member identities and the Cleanup send it committed. It is the durable
/// producer context of the world+0xcc0 deferred-owner set; a continuation restores the set
/// against this context and never repeats the release.</summary>
public sealed class NativeManagerReleaseEvent
{
    public required Train Manager { get; init; }
    public required uint ManagerIdentity { get; init; }
    public required IReadOnlyList<string> Members { get; init; }
    public int CleanupMessages { get; init; }
}
