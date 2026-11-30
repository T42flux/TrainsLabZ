namespace TrainzLab.Engine;

public sealed partial class TrainSim
{
    private readonly Dictionary<TrainVehicle,(GameplayNativeForce Force,Func<byte> Read)> directStopReaders83=[];
    internal void BindDirectDriverStopReaders83()
    {
        foreach(var pair in _vehicleRecords)
        {
            var force=pair.Key.Dynamics!.NativeForce;
            if(!directStopReaders83.TryGetValue(pair.Key,out var binding)||!ReferenceEquals(binding.Read,pair.Value.GuardFlag)||!ReferenceEquals(binding.Force,force))
            {
                force.BindNativeStopRequest83(pair.Value.GuardFlag);
                directStopReaders83[pair.Key]=(force,pair.Value.GuardFlag);
            }
        }
    }
    internal bool DirectDriverDirectionRelative83(TrainVehicle car)
        =>(PhysicalMembership??throw new InvalidOperationException("No native member direction owner.")).ControlOrientation(car)==0;
    internal void DirectDriverHandBrake83(uint identity,bool requested)
    {
        var manager=ResolveNativePriorityManager(identity);var state=manager.ManagerGraph.State;
        NativeMovementStopReceiver.Apply(state.Demand,state.SignedSpeed,(byte)(requested?1:0),
            manager.Members.Select(car=>_vehicleRecords[car].StopRequestReceiver));
    }
    internal bool TryToggleDriverDccHandbrake98(TrainVehicle member)
    {
        if (!TryCurrentQuickDriveVehicle(member.SourceKey, out var current, out _) || !ReferenceEquals(current, member))
            return false;
        uint identity = NativeManagerIdentityOf(member);
        var manager = ResolveNativePriorityManager(identity);
        var state = manager.ManagerGraph.State;
        if (state.Mode != 1 || !NativeTrainControl.AllowsUserControl((int)state.ControlType,
            DriverOwnerFor(manager.Key).IsLive(), state.ForceEnabled == 1))
            return false;

        // 0x3d0bb4 names the requested action from the old 0x56883c state.
        // The Train packet names the applied result after 0x568b70.
        bool apply = !manager.Members.Any(car => manager.MainServices.GuardFlag(car) != 0);
        DriverMessageEvents.Post(apply ? "$train_fmt_msg_handbrake_on" : "$train_fmt_msg_handbrake_off", identity);
        DirectDriverHandBrake83(identity, apply);
        bool applied = manager.Members.Any(car => manager.MainServices.GuardFlag(car) != 0);
        string minor = applied ? "Handbrake-Apply" : "Handbrake-Release";
        if (SourcePostedRouter is { } source)
            source.Post(identity, 0, "Train", minor);
        else
        {
            var router = manager.Clone is { } clone ? _cloneMessageRoutersPosted[clone] : MessageRouter(manager.Train);
            var sender = new NativePostedMessages.Sender { Identity = identity, Router = router };
            using var packet = NativePostedMessages.Create(sender, "Train", minor, 0, 0);
            NativePostedMessages.Post(sender, packet);
        }
        return true;
    }

    internal bool DirectDriverUncouple83(TrainVehicle car,int end)
    {
        if(end is not(1 or 2)||!TryCurrentQuickDriveVehicle(car.SourceKey,out var current,out var manager)||!ReferenceEquals(current,car))
            throw new InvalidDataException("Uncouple has no current native vehicle/end receiver.");
        var motion=car.SourceGeometry!.Motion;var physical=end==1?motion.Front:motion.Rear;
        if(physical is null||!(end==1?motion.FrontConnected:motion.RearConnected))return false;
        var peer=NativeWorld!.MovementWorldOrder.Single(c=>ReferenceEquals(c.SourceGeometry?.Motion,physical));
        Train helper=manager is Train train?train:((NativeManagerClone)manager).Source;
        if(ApplyCouplerBreak(helper,car,peer,end)!=NativeCouplerBreak.Result.Cleared)
            throw new InvalidOperationException("Native coupling permission refused the source command.");
        FlushDeferredSplits();MembershipGeneration++;
        // Vehicle.Uncouple uses the same original endpoint with its notice flag set.
        DriverMessageEvents.PostLocalDecouple(NativeManagerIdentityOf(peer), NativeManagerIdentityOf(car));
        // fix10: a split pair that is still touching must not auto-couple again until it has been driven 1 m apart
        // (the original contact owner's existing-peer branch); the legacy split already did this, the native paths did not.
        LiveVehicleContacts?.SuppressUntilSeparated(car,peer);return true;
    }

    internal NativeProductionWorld.Manager DirectDriverManager83(DriverAssignment driver)
    {
        if(driver.VehicleKey is null||!TryCurrentQuickDriveVehicle(driver.VehicleKey,out var car,out _))
            throw new InvalidDataException("The source driver has no current canonical vehicle.");
        uint identity=NativeManagerIdentityOf(car);AdmitDriverNavigation83(driver,identity);
        return ResolveNativePriorityManager(identity);
    }
    internal void DirectDriverControl83(uint manager,int mode,float? dcc=null)
    {
        if(dcc is float input&&!float.IsFinite(input))throw new InvalidDataException("Source DCC input is not finite.");
        var owner=ResolveNativePriorityManager(manager);
        if(!TryApplyQuickDriveNativeControl(manager,new(){AutopilotMode=mode,Dcc=dcc},out string reason))
            throw new InvalidOperationException(reason);
        var state=owner.ManagerGraph.State;
        // Original setters write the manager now, including in a paused
        // zero-elapsed context. The application fields are readback/input
        // mirrors, not a deferred substitute for those native stores.
        // TryApplyQuickDriveNativeControl already applied the original
        // same-mode mode/Hold stores to this exact application/clone owner.
        if(dcc is float value)
        {
            state.Demand=value>=-.001f&&value<=.001f?0:MathF.Abs(value);
            state.Reverser=value<-.001f?0u:value<=.001f?1u:2u;
            state.Hold=0;
        }
        if(owner.Clone is null)
        {
            var current=NativeDesktopControlInputs.Sample(owner.Train);
            var previous=state.DesktopInputs??current;
            // Admit only the source-written axes. A later Hold1/native demand
            // write must not be undone by replaying this same PC mirror during
            // the next BeforeFrame; unrelated pending PC axes remain pending.
            state.DesktopInputs=previous with{ControlType=current.ControlType,
                DemandWord=dcc is null?previous.DemandWord:current.DemandWord,
                Reverser=dcc is null?previous.Reverser:current.Reverser,
                DccWord=dcc is null?previous.DccWord:current.DccWord};
            if(dcc is not null&&state.Demand>0)owner.Train.Physics.StartupParkingBrake=false;
        }
    }
    internal NativeAuthoredPlacement DirectDriverVehiclePlacement83(string key)
    {
        if(!TryCurrentQuickDriveVehicle(key,out var car,out _)||car.SourceGeometry is not{} source)
            throw new InvalidDataException("Vehicle navigation target is not a current native rail vehicle.");
        // vehicle: is the script request discriminator, not a source registry
        // key. The physical iterator/object services both bind SourceKey.
        string actor=car.SourceKey;
        ulong flags=(_objectServices??throw new InvalidOperationException("Vehicle navigation has no native object services.")).Flags(actor);
        return new(actor,source.Coordinate,flags,(byte)(source.Coordinate.Flipped?1:0),null);
    }
    internal bool TryDirectRetainedCouple83(uint identity,string key)
    {
        if(!TryCurrentQuickDriveVehicle(key,out var target,out _))return false;
        var own=ResolveNativePriorityManager(identity).Members.ToArray();
        var other=ResolveNativePriorityManager(NativeManagerIdentityOf(target)).Members.ToArray();
        if(own.Length==0||other.Length==0)return false;
        // Original Train.CommandCoupleVehicle offsets47..154 tries the four
        // endpoint pairs before creating its timed approach coroutine.
        foreach(var pair in new[]{(own[0],other[0]),(own[0],other[^1]),(own[^1],other[0]),(own[^1],other[^1])})
        {
            var motion=pair.Item1.SourceGeometry!.Motion;var peer=pair.Item2.SourceGeometry!.Motion;
            if(ReferenceEquals(motion.Front,peer)&&TryNativeCoupleEnd(pair.Item1,1,out _))return true;
            if(ReferenceEquals(motion.Rear,peer)&&TryNativeCoupleEnd(pair.Item1,2,out _))return true;
        }
        return false;
    }
    internal NativeDriverVehicleTargetDescriptor83 DirectDriverVehicleDescriptor83(string key,bool? requestedEnd=null)
    {
        if(!TryCurrentQuickDriveVehicle(key,out var car,out _)||car.SourceGeometry is not{} source)
            throw new InvalidDataException("Vehicle descriptor has no live native target.");
        var graph=SourceTrackGraph??throw new InvalidOperationException("Vehicle descriptor has no source graph.");
        var line=graph.Lookup(checked((uint)source.Coordinate.Edge));
        byte direction=line.Definition.Items.Single(i=>i.Source.Handle==(uint)source.Coordinate.Edge).Direction;
        // Original59170c encodes script false as enum1 and true as -1.
        //58f588 then passes enum==1 to6117e8. Its constructor bool is
        // therefore the inverse of the script overload's direction bool.
        bool? constructorEnd=requestedEnd is{}scriptEnd?!scriptEnd:null;
        return NativeDriverVehicleTargetDescriptor83.Create(source.Coordinate.Flipped,direction,constructorEnd,
            source.Motion.Front is not null&&source.Motion.FrontConnected,source.Motion.Rear is not null&&source.Motion.RearConnected);
    }
    internal void SetDirectDriverVehicleTarget83(uint identity,string key,bool first)
    {
        if(!TryCurrentQuickDriveVehicle(key,out var car,out _))throw new InvalidDataException("Coupling target vehicle was retired.");
        var owner=ResolveNativePriorityManager(identity);var state=owner.ManagerGraph.State;
        if(first)ClearDirectDriverTarget83(identity);
        // Original pointer target reloads this physical car's +68 pose. The
        // direct service reads that same current native pose, including motion.
        state.TargetPose=TargetPoseOf(car);state.TargetObject=car.NativeIdentity;state.TargetReference=car;
        state.TargetArea=0;state.TargetAreaBounds=null;
        if(first)
        {
            state.TargetMinimumSpeed=MathF.Min(3,car.Spec.MaxCoupleSpeedMps);state.TargetMinimumDistance=0;state.ExtraBrake=0;
            DirectDriverControl83(identity,NativeTrainControl.Autopilot);
        }
    }
    internal void ClearDirectDriverTarget83(uint identity)
    {
        var owner=ResolveNativePriorityManager(identity);ClearTargetReference(owner.ManagerGraph.State);
        if(owner.Clone is null)
        {
            owner.Train.VmAutopilotTarget=null;owner.Train.VmAutopilotTargetRequested=null;
            owner.Train.VmAutopilotTargetObjectId=null;owner.Train.VmAutopilotTargetPointer=null;
            owner.Train.VmAutopilotTargetKind=null;owner.Train.VmAutopilotReached=false;
            _lastScriptTargets[owner.Train]=null;
        }
    }
    /// <summary>Same original +21c/+224 identity/area stores as the decoded
    /// setter, using a real source map/graph owner. The fitted target mirror is
    /// retired rather than asked to invent a position for a native object.</summary>
    internal void SetDirectDriverTarget83(uint identity,string kind,string key,float minimumSpeed=3,float minimumDistance=0)
    {
        var owner=ResolveNativePriorityManager(identity);var state=owner.ManagerGraph.State;
        ClearDirectDriverTarget83(identity);
        if(kind=="Track")
        {
            if(!uint.TryParse(key,out uint lineId)||SourceTrackGraph is not{} graph||!graph.TryLine(lineId,out var line))
                throw new InvalidDataException("Driver track target has no canonical source line.");
            uint[] handles=line.Definition.Items.Select(i=>i.Source.Handle).ToArray();
            state.TargetArea=line.Identity;state.TargetAreaBounds=TrackLineBounds(handles);
        }
        else
        {
            string id=key.StartsWith("route:",StringComparison.Ordinal)?key[6..]:key;
            var map=MapObjectIdentities??throw new InvalidOperationException("Driver target has no native map ledger.");
            var entry=kind=="Junction"&&TryResolveSourceJunctionTarget83(id,out var junction)?junction:map.ResolveScriptTarget(kind,id);
            if(!map.TryFromNativeId(entry.NativeId,out string current)||current!=entry.RouteObjectId)
                throw new InvalidDataException("Driver target source generation is no longer current.");
            state.TargetObject=entry.NativeId;
        }
        state.TargetMinimumSpeed=minimumSpeed;state.TargetMinimumDistance=minimumDistance;state.ExtraBrake=0;
        if(owner.Clone is null)
        {owner.Train.VmAutopilotLabel=key;owner.Train.VmAutopilotTargetKind=kind;owner.Train.VmAutopilotTargetObjectId=key;}
        DirectDriverControl83(identity,NativeTrainControl.Autopilot);
    }
    internal void TurnaroundDirectDriver83(uint identity)
    {
        var owner=ResolveNativePriorityManager(identity);
        if(owner.Clone is{} clone)TurnaroundQuickDriveClone(clone);else owner.Train.Reverse();
        var state=owner.ManagerGraph.State;state.Reverser=state.Reverser switch{0=>2,2=>0,_=>state.Reverser};
        state.TurnaroundDeadline=(float)_frameTime.Seconds+2;
    }
}
