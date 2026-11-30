namespace TrainzLab.Engine;

public sealed partial class TrainSim
{
    internal bool TryCurrentQuickDriveVehicle(string sourceKey,out TrainVehicle car,out object manager)
    {
        car = (NativeWorld is null ? null : LiveVehicleContacts is { } contacts
            ? contacts.VehicleWithSourceKey(sourceKey)
            : NativeWorld.MovementWorldOrder.SingleOrDefault(c => c.SourceKey == sourceKey))!;
        manager=car is null?null!:ManagerOfCar(car)!;
        return car is not null&&car.SourceGeometry?.Motion.MotionBlockerWord==0&&(manager switch
        {
            Train train=>Trains.Contains(train)&&!train.Consumed,
            NativeManagerClone clone=>IsSplitCloneActive(clone),
            _=>false,
        });
    }

    internal NativeQuickDriveRouteTarget ResolveRestoredCameraTarget98(TrainVehicle vehicle)
    {
        if (NativeWorld is not { } native || !native.MovementWorldOrder.Contains(vehicle))
            throw new InvalidDataException("Saved camera target has no restored physical vehicle.");
        var manager = CurrentManagerOwner93(vehicle);
        uint identity = manager switch
        {
            Train train when !train.Consumed && Trains.Contains(train) => train.NativeIdentity,
            NativeManagerClone clone when IsSplitCloneActive(clone) && clone.Members.Contains(vehicle) => clone.ManagerIdentity,
            _ => 0,
        };
        if (identity == 0) throw new InvalidDataException("Saved camera vehicle has no live native manager.");
        return new(this,manager!,identity);
    }

    public IReadOnlyList<NativeQuickDriveRouteTarget> QuickDriveRouteTargets()
    {
        var result=new List<NativeQuickDriveRouteTarget>();
        foreach(var train in Trains.Where(t=>!t.Consumed))
            Add(train,train.NativeIdentity);
        foreach(var clone in ActiveCloneManagers.Where(IsSplitCloneActive))
            Add(clone,clone.ManagerIdentity);
        return result.AsReadOnly();
        void Add(object manager,uint identity)
        {
            var target=new NativeQuickDriveRouteTarget(this,manager,identity);
            if(TryQuickDriveRouteMembers(target,out var members)&&CanPlayerControlMembers93(members))result.Add(target);
        }
    }

    public bool TryQuickDriveRouteMembers(NativeQuickDriveRouteTarget target,out IReadOnlyList<TrainVehicle> members)
    {
        members=Array.Empty<TrainVehicle>();
        if(!ReferenceEquals(target.World,this)||target.ManagerIdentity==0||NativeWorld is null)return false;
        switch(target.Manager)
        {
            case Train train when Trains.Contains(train)&&!train.Consumed&&train.NativeIdentity==target.ManagerIdentity:
                if(ManagerMembership is null||!ManagerMembership.Owners.TryGetValue(train,out var owner))return false;
                members=owner.Members.Ordered;break;
            case NativeManagerClone clone when IsSplitCloneActive(clone)&&clone.ManagerIdentity==target.ManagerIdentity:
                members=clone.Members;break;
            default:return false;
        }
        if(members.Count==0)return false;
        for(int i=0;i<members.Count;i++)
            if(!ReferenceEquals(ManagerOfCar(members[i]),target.Manager)||
                members[i].SourceGeometry?.Motion.MotionBlockerWord!=0)return false;
        return true;
    }

    public string QuickDriveRouteName(NativeQuickDriveRouteTarget target)
        =>target.Manager switch{Train t=>t.Name,NativeManagerClone c=>c.Name,_=>""};
    public float QuickDriveRouteSpeed(NativeQuickDriveRouteTarget target)
        =>target.Manager switch{Train t=>t.Speed,NativeManagerClone c=>MathF.Abs(c.State.SignedSpeed),_=>0};
    public DriverAssignment? QuickDriveRouteDriver(NativeQuickDriveRouteTarget target)
    {
        if(!TryQuickDriveRouteMembers(target,out var members))return null;
        // Preserve driver order and live membership; no per-draw key set or
        // capturing predicate is needed to resolve a small current roster.
        foreach(var driver in NativeDrivers.Drivers)
            if(driver.SourceVmOwned&&driver.VehicleKey is{} key)
                for(int i=0;i<members.Count;i++)
                    if(string.Equals(members[i].SourceKey,key,StringComparison.Ordinal))return driver;
        return (target.Manager as Train)?.Driver;
    }

    public float QuickDriveRouteDcc(NativeQuickDriveRouteTarget target)
        =>target.Manager is NativeManagerClone clone?clone.State.Reverser==0? -clone.State.Demand:
            clone.State.Reverser==2?clone.State.Demand:0:(target.Manager as Train)?.VmDccThrottle??0;

    public bool TryControlQuickDriveRoute(NativeQuickDriveRouteTarget target,float dcc,bool turnaround,out string reason)
    {
        reason="";
        if(!TryQuickDriveRouteMembers(target,out var members)||target.Manager is not NativeManagerClone clone)
        {reason="The selected native manager is no longer current.";return false;}
        if(!CanPlayerControlMembers93(members))
        {reason="The selected consist is derailed; select another train.";return false;}
        if(!float.IsFinite(dcc)){reason="Invalid native DCC input.";return false;}
        if(members.Any(car=>{var p=VehiclePermission(car);return p.Active&&!p.Authorised;}))
        {reason="Native manager control permission was refused.";return false;}
        bool stop=dcc==0&&!turnaround;
        if(!stop&&clone.State.ControlType is 2 or 4)
        {reason="This consist is under source script/autopilot control; Stop releases it to manual.";return false;}
        if(turnaround)TurnaroundQuickDriveClone(clone);
        ApplyQuickDriveCloneDcc(clone,Math.Clamp(dcc,-1,1));
        clone.State.ControlType=NativeTrainControl.Manual;clone.State.TargetObject=clone.State.TargetArea=0;
        clone.State.TargetReference=null;clone.State.TargetPose=null;clone.State.TargetAreaBounds=null;
        return true;
    }

    internal void ApplySplitDriverBaseAction14(TrainVehicle car, NativeManagerClone clone, string operation)
    {
        var target = new NativeQuickDriveRouteTarget(this, clone, clone.ManagerIdentity);
        if (operation is "stop" or "reverse")
        {
            if (!TryControlQuickDriveRoute(target, 0, operation == "reverse", out string refusal))
                throw new InvalidOperationException(refusal);
            return;
        }
        if (operation != "drive")
            throw new InvalidDataException("Unknown direct driver base operation.");
        if (!TryQuickDriveRouteMembers(target, out var members) || !members.Contains(car) ||
            !CanPlayerControlMembers93(members))
            throw new InvalidOperationException("The selected native consist cannot drive.");
        if (members.Any(member => { var permission = VehiclePermission(member); return permission.Active && !permission.Authorised; }))
            throw new InvalidOperationException("Native manager control permission was refused.");
        if (SetNativeEngineSetting(car, "train-auto-brake", 0) != NativeEngineQueryStatus.Success)
            throw new InvalidOperationException("The native train brake owner is unavailable.");
        DirectDriverHandBrake83(clone.ManagerIdentity, false);
        ClearDirectDriverTarget83(clone.ManagerIdentity);
        DirectDriverControl83(clone.ManagerIdentity, NativeTrainControl.Autopilot, 0);
    }

    private static void ApplyQuickDriveCloneDcc(NativeManagerClone clone,float value)
    {
        // Registered SetDCCThrottle563a7c inclusive binary32 neutral band.
        clone.State.Demand=value>= -.001f&&value<=.001f?0:MathF.Abs(value);
        clone.State.Reverser=value< -.001f?0u:value<=.001f?1u:2u;
        clone.State.Hold=0;
    }

    private void TurnaroundQuickDriveClone(NativeManagerClone clone)
    {
        if(PhysicalMembership is null||!IsSplitCloneActive(clone)||!_cloneChains.ContainsKey(clone))
            throw new InvalidDataException("Native clone Turnaround requires its actual composed owners.");
        var reverse=clone.Members.AsEnumerable().Reverse().ToArray();
        PhysicalMembership.Turnaround(reverse);clone.Members.Clear();clone.Members.AddRange(reverse);
        clone.State.SignedSpeed=-clone.State.SignedSpeed;clone.State.ExternalRate=-clone.State.ExternalRate;
        ManagerFollowup(clone).TurnaroundReferences();
        // BuildManagerChain already retains the actual source slot here,
        // matching ManagerDeferredSlot(train) in the application manager path.
        if(_cloneDeferredSlots.GetValueOrDefault(clone)?.Owner is{References:>0}&&clone.State.ControlType is not(2 or 4))
            clone.State.TurnaroundDeadline=(float)_frameTime.Seconds+2f;
        RefreshFollowupMaps();PhysicalMembership.Validate();
    }

    public bool TryApplyQuickDriveNativeControl(uint identity,GslTrainControl control,out string reason)
    {
        reason="";
        if(Trains.SingleOrDefault(t=>t.NativeIdentity==identity&&!t.Consumed) is{} train)
        {
            train.ApplyVmControl(control,Network);
            if(control.AutopilotMode is int applicationMode)
                NativeTrainControl.ApplyMode(train.Physics.EngineControls.Graph.State,applicationMode);
            return true;
        }
        var clone=ActiveCloneManagers.Where(IsSplitCloneActive).SingleOrDefault(c=>c.ManagerIdentity==identity);
        if(clone is null){reason="The control's original native manager is no longer active.";return false;}
        if(control.Target is not null)
        {reason="Native clone planner target application requires its separate authored navigation owner.";return false;}
        if(control.AutopilotMode is int mode)NativeTrainControl.ApplyMode(clone.State,mode);
        if(control.Dcc is float value&&float.IsFinite(value))ApplyQuickDriveCloneDcc(clone,value);
        if(control.Headlight is bool head)SetCabLight(clone,clone.State,false,head);
        if(control.Highbeam is bool high)SetCabLight(clone,clone.State,true,high);
        if(control.DitchFlashing is bool ditch)
        {clone.State.DitchFlag=(byte)(ditch?1:0);foreach(var car in clone.Members)car.DitchFlashing=ditch;}
        // Target/planner application remains the separate authored AI owner.
        // It cannot be reconstructed from a fitted UI pose here.
        return true;
    }

    /// <summary>quickdrive.gs361/AppendVehicle: capture CURRENT ordered members
    /// with action1 (first product queue full), not a copy of live physics.</summary>
    public NativeQuickDriveRouteDescriptor CaptureQuickDriveRouteConsist(NativeQuickDriveRouteTarget target,
        global::TrainzLab.Assets.SceneAssets? assets=null)
    {
        if(!TryQuickDriveRouteMembers(target,out var members)||!CanPlayerControlMembers93(members)||PhysicalMembership is null)
            throw new InvalidDataException("The selected route consist is no longer current.");
        var vehicles=new List<QuickDriveRouteVehicle>();var templates=new List<QuickDriveVehicleTemplate>();
        NativeProductCatalog? productsCatalog=null;
        foreach(var car in members)
        {
            if(car.Dynamics is{} dynamics&&dynamics.Products is null&&assets is not null)
                (productsCatalog??=new NativeProductCatalog(assets.AssetsDir)).Bind(dynamics,car.Spec);
            if(car.Spec.Source=="fallback"||car.SourceParts.Count==0||car.Dynamics?.Products is not{} products)
                throw new InvalidDataException("Route capture requires the original model and product queue owners.");
            var loads=products.Queues.Select((queue,i)=>new QuickDriveRouteLoad(queue.Name,queue.ProductKuid,
                i==0? -1:checked((int)queue.Quantity))).ToArray();
            vehicles.Add(new(car.SourceKey,car.Spec.Traincar,PhysicalMembership.ControlOrientation(car)==0,Array.AsReadOnly(loads)));
            templates.Add(new(car.Spec.Traincar,car.Name,car.Spec,car.SourceParts,NativeProductionVehicleInputs.Spans(car)));
        }
        string name=$"Route consist {target.ManagerIdentity} - {members[0].Name}";
        var origin=new NativeQuickDriveRouteOrigin(target.ManagerIdentity,name,vehicles.AsReadOnly(),"");
        origin=origin with{DescriptorSha256=origin.ComputeSha256()};origin.Validate(QuickDriveNextSourceConsistIndex);
        return new(target,origin,templates.AsReadOnly());
    }

    /// <summary>ConfirmDeleteTrain calls World.DeleteTrain on exactly the
    /// retained current manager. Existing source DriverCharacters survive.</summary>
    public bool TryDeleteQuickDriveRouteConsist(NativeQuickDriveRouteTarget target,out string reason)
    {
        if(!TryQuickDriveRouteMembers(target,out _))
        {reason="The selected route consist is no longer current.";return false;}
        return TryReleaseQuickDriveManagers(new[]{target.Manager},out reason);
    }

    public bool TrySplitQuickDriveRouteConsist(NativeQuickDriveRouteTarget target,int cut,out string reason)
    {
        reason="";
        if(!TryQuickDriveRouteMembers(target,out var members)||cut<=0||cut>=members.Count||
            QuickDriveRouteSpeed(target)>.01f||_couplerBreak is null||_splitServices is null||_deferredSplitClones.Count!=0)
        {reason="Stop the current native consist and choose an interior coupling.";return false;}
        var a=members[cut-1];var b=members[cut];
        var am=a.SourceGeometry!.Motion;var bm=b.SourceGeometry!.Motion;
        bool reciprocal=ReferenceEquals(bm.Front,am)||ReferenceEquals(bm.Rear,am);
        int end=reciprocal&&ReferenceEquals(am.Rear,bm)?2:reciprocal&&ReferenceEquals(am.Front,bm)?1:0;
        if(end==0){reason="The selected coupling has no reciprocal original endpoints.";return false;}
        // This parameter reaches only the verified empty563950 helper. All
        // mutable endpoint/split owners resolve a/b's ACTUAL current manager.
        var helperArgument=target.Manager is Train train?train:((NativeManagerClone)target.Manager).Source;
        if(ApplyCouplerBreak(helperArgument,a,b,end)!=NativeCouplerBreak.Result.Cleared)
        {reason="The source coupling permission owner refused the split.";return false;}
        FlushDeferredSplits();MembershipGeneration++;
        // fix10: a split pair that is still touching must not auto-couple again until it has been driven 1 m apart
        // (the original contact owner's existing-peer branch); the legacy split already did this, the native paths did not.
        LiveVehicleContacts?.SuppressUntilSeparated(a,b);
        reason="The original native coupling was split.";return true;
    }
}
