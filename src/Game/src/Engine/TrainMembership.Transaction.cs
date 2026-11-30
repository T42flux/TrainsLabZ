namespace TrainzLab.Engine;

public sealed partial class TrainSim
{
    // Test-only injection points exercise the real operation at its mutation boundaries.
    internal Action<string>? NativeSplitFault { get; set; }

    private Action CaptureSplitTransaction(Train train)
    {
        var undo=new List<Action>();
        void Dict<K,V>(Dictionary<K,V> dictionary) where K:notnull
        {
            var rows=dictionary.ToArray();
            undo.Add(()=>{dictionary.Clear();foreach(var row in rows)dictionary.Add(row.Key,row.Value);});
        }
        void List<T>(List<T> list)
        {
            var rows=list.ToArray();undo.Add(()=>{list.Clear();list.AddRange(rows);});
        }
        var roster=Trains.ToArray();var members=train.Vehicles.ToArray();
        var driver=train.Driver;var direction=train.Direction;var speed=train.Speed;
        var distance=train.Distance;var throttle=train.Throttle;var brake=train.Brake;
        var consumed=train.Consumed;var nativeManager=train.NativeManager;
        var graph=train.Physics.EngineControls.Graph;
        var managerRow=CaptureManagerRow(train.ConsistIndex,train.NativeIdentity,graph);
        var engine=train.Physics.EngineControls.Capture();
        var physics=train.Physics;
        var handles=(physics.ThrottleNotch,physics.Reverser,physics.TrainBrake,
            physics.IndependentBrake,physics.DynamicBrakeMode,physics.DynamicBrakeLevel,
            physics.Handbrake,physics.Pipe);
        var membershipUndo=ManagerMembership?.CaptureTransaction();
        var contactUndo=SourceTrackGraph?.CaptureContactTransaction();
        var driverOwnershipUndo=nativeDriverOwnership?.CaptureTransaction();
        var ownershipFrame=nativeDriverOwnershipObservedFrame;
        var nameUndos=_messageRouters.Values.Concat(_cloneMessageRouters.Values)
            .Concat(_worldMessageRouterOwner is{}worldNames?new[]{worldNames}:Array.Empty<NativeMessageRouter>())
            .Concat(sourcePostedRouter is{}sourceRouter?new[]{sourceRouter.Names}:Array.Empty<NativeMessageRouter>())
            .Distinct().Select(owner=>owner.CaptureNameTransaction()).ToArray();
        var registrationUndo=_worldRegistrationList.CaptureTransaction();
        var viewUndo=_worldDriverView.CaptureTransaction();
        int generation=MembershipGeneration, rebinds=_membershipRebinds;
        uint cloneIdentity=_cloneIdentityBase;int cloneSerial=_cloneMembershipSerial;
        string? refusal=NativeWorldRefusal;
        foreach(var car in members)
        {
            var holder=car.PublicationHolder;
            var publication=(holder.Parent,holder.XBits,holder.YBits,holder.ZBits);
            var subscriptions=car.Subscriptions.CaptureTransaction();
            var script=(car.DriverScript as NativeDriverScript)?.CaptureTransaction();
            var motion=car.SourceGeometry?.Motion;
            var front=motion?.FrontConnected;var rear=motion?.RearConnected;
            var dynamics=car.Dynamics;
            var dynFront=dynamics?.FrontPipeConnected;var dynRear=dynamics?.RearPipeConnected;
            var capabilities=dynamics?.CouplerCapabilities;
            var air=dynamics?.Air;var airState=air?.Capture();
            var controls=_controlOwners.GetValueOrDefault(car);
            var shared=controls?.SharedControls;
            byte controlFront=controls?.FrontConnected??0,controlRear=controls?.RearConnected??0;
            undo.Add(()=>
            {
                holder.Parent=publication.Parent;holder.XBits=publication.XBits;
                holder.YBits=publication.YBits;holder.ZBits=publication.ZBits;
                subscriptions();script?.Invoke();
                if(motion is not null){motion.FrontConnected=front!.Value;motion.RearConnected=rear!.Value;}
                if(dynamics is not null)
                {
                    dynamics.FrontPipeConnected=dynFront!.Value;dynamics.RearPipeConnected=dynRear!.Value;
                    dynamics.CouplerCapabilities=capabilities!.Value;
                    if(airState is not null)air!.Restore(airState);
                }
                // Restore the existing force/tick ownership, then restore the exact control alias.
                if(_vehicleRecords.ContainsKey(car))RebindMembershipMember(car,train);
                if(controls is not null)
                {controls.SharedControls=shared;controls.FrontConnected=controlFront;controls.RearConnected=controlRear;}
            });
        }
        // No world tick runs inside the transaction. These maps gain/replace entries only;
        // retaining their original values also retains every pre-existing owner identity.
        Dict(_managerIdentities);Dict(_managerRegistries);Dict(_carRegistries);
        Dict(_managerChains);Dict(_messageRouters);Dict(_messageRoutersPosted);
        Dict(_emptySteps);Dict(_scriptOwners);Dict(_speedQueries);
        Dict(_audioResources);Dict(_trackAudioRequests);Dict(_deferredSlots);
        Dict(_cloneWorldManagers);Dict(_cloneChains);Dict(_cloneChainOwners);
        Dict(_cloneSourceOrder);Dict(_cloneEmptySteps);Dict(_cloneScriptOwners);
        Dict(_cloneMessageRouters);Dict(_cloneMessageRoutersPosted);
        Dict(_cloneAudioResources);Dict(_cloneTrackAudioRequests);Dict(_cloneDeferredSlots);
        Dict(_followupVehicles);Dict(_followupMemberships);
        List(_trainManagers);List(_activeCloneManagers);List(_deferredSplitClones);
        List(_publishBatch.DeferredSplits);
        // Restore pending messages, including an endpoint's Decoupled post from an attempt
        // whose manager installation subsequently failed. No messages are dispatched here.
        foreach(var mail in _messageEndpoints.Values.Select(e=>e.Mail)
            .Concat(_messageRoutersPosted.Values).Concat(_cloneMessageRoutersPosted.Values)
            .Concat(_worldMessageRouter is null?Array.Empty<NativePostedMessages>():new[]{_worldMessageRouter}).Distinct())
        {
            var ready=mail.ReadyMessages.ToArray();var delayed=mail.DelayedHeap.ToArray();
            var enabled=mail.Enabled;var clock=mail.ClockWord;
            undo.Add(()=>mail.RestoreQueued(enabled,clock,ready,delayed));
        }
        return ()=>
        {
            Trains.Clear();Trains.AddRange(roster);
            train.Vehicles.Clear();train.Vehicles.AddRange(members);train.Driver=driver;
            train.RestoreSnapshot(direction,speed,distance,throttle,brake,consumed);
            train.RestorePhysicsState(handles.ThrottleNotch,handles.Reverser,handles.TrainBrake,
                handles.IndependentBrake,handles.DynamicBrakeMode,handles.DynamicBrakeLevel,
                handles.Handbrake,handles.Pipe,null);
            train.NativeManager=nativeManager;
            membershipUndo?.Invoke();registrationUndo();viewUndo();
            contactUndo?.Invoke();driverOwnershipUndo?.Invoke();
            nativeDriverOwnershipObservedFrame=ownershipFrame;
            foreach(var undoNames in nameUndos)undoNames();
            foreach(var restore in undo)restore();
            train.Physics.EngineControls.Restore(engine);
            NativeContinuation.ApplyManagerState(graph.State,managerRow);
            _cloneIdentityBase=cloneIdentity;_cloneMembershipSerial=cloneSerial;
            MembershipGeneration=generation;_membershipRebinds=rebinds;
            NativeWorldRefusal=refusal;
        };
    }
}
