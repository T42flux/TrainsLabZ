using System.Globalization;
using System.Text.Json;

namespace TrainzLab.Engine;

public sealed partial class GslHost
{
    private sealed class DirectDriverDomain83
    {
        public required ulong Request;
        public required string Driver;
        public required uint Manager;
        public required string Target;
        public bool Through,Planned,Issued,Reached,Completed,TurnaroundStopping;
        public string? Error;
        public CompiledAiStep83[] Steps=[];
        public int Cursor;
        public ulong IssuedAfter;
        public List<uint> Permits=[];
        public string? CoupleVehicle;
        public uint[] SourceVehicles=[];
        public bool Coupled;
        public double? CoupleTimerDeadline83;
        public bool CoupleCreeping83;
        public bool? RequestedVehicleEnd;
        public string? IndustryRoute;
        public uint IndustryActor,IndustryLine;
        public bool IndustryEntered,IndustryInner,IndustryStarted;
        public float? IndustryAdvisory;
        public uint JunctionReceiver;
        public int? JunctionDirection;
        public bool JunctionExiting;
        public double? JunctionResumeAt83;
        public HashSet<uint> JunctionInner83=[];
        public List<uint>? ClearingJunctions83;
        public float? ClearanceAdvisory83;
        public double? StuckTickAt83;
        public int StuckTicks83;
        public DirectJunctionRecovery83? JunctionRecovery83;
        public uint[]? ReversePermits83;
        public double? ReversePermitDeadline83;
        public bool RetryableScheduleFailure83;
        public List<DirectJunctionEntry83> JunctionEntries83=[];
        public List<uint> CrossedJunctionPermits83=[];
    }
    private Dictionary<string,DirectDriverDomain83> inProcessDriverDomains83=new(StringComparer.Ordinal);
    private ulong inProcessDriverRequest83;
    private bool inProcessDriverInternalControl83;

    private static string PropertyStringInProcess83(JsonElement properties,string name)
        =>properties.ValueKind==JsonValueKind.Object?properties.EnumerateObject()
            .Where(p=>p.Name.Equals(name,StringComparison.OrdinalIgnoreCase)).Select(p=>DriverAssignment.Scalar(p.Value)).FirstOrDefault()??"":"";

    private static bool IsTrackmarkNavigation98(string kuid)
        => kuid is "-3:10149" or "-3:11149" or "-3:10209" or "-3:11209";

    /// <summary>Physical command owner. Presentation-only decouple markers may
    /// be supplied by the window; navigation never enters a UI/VM service.</summary>
    internal InProcessDriverEffect83 ApplyInProcessDriverDomain83(DriverAssignment driver,DriverCommandState command,string phase)
    {
        var world=NativeServiceWorld??throw new InvalidOperationException("No native driver command world is bound.");
        if(command.Kuid is "57344:80001" or "66277:80005")return ApplyOriginalExtraCommand83(driver,command,phase);
        if(command.Kuid=="-3:10186")return ApplyInProcessDriveSchedule83(driver,command,phase);
        if(command.Kuid is "-3:10076" or "-3:10077")return ApplyInProcessIndustryCommand83(driver,command,phase);
        if(command.Kuid=="-3:10083"&&phase!="end")return ApplyInProcessRunaround83(driver,phase);
        if((command.Kuid is "-3:10058" or "-3:11058")&&phase!="end")return ApplyInProcessIndustryNavigation83(driver,command,phase);
        if(phase=="end")
        {
            if(command.Kuid=="-3:10082") _namedDecouples98.Remove(driver.IdentityKey);
            if(command.Kuid=="-3:10083")ApplyInProcessRunaround83(driver,"end");
            if(inProcessDriverDomains83.Remove(driver.IdentityKey,out var old))
            {
                ReleaseDirectDriverPermits83(old);
                if(old.IndustryAdvisory is float advisory&&world.NativeWorld!.Managers.Any(m=>(m.Clone?.ManagerIdentity??m.Train.NativeIdentity)==old.Manager))
                    world.ResolveNativePriorityManager(old.Manager).ManagerGraph.State.Advisory=advisory;
                if(old.ClearanceAdvisory83 is float clearance&&world.NativeWorld!.Managers.Any(m=>(m.Clone?.ManagerIdentity??m.Train.NativeIdentity)==old.Manager))
                    world.ResolveNativePriorityManager(old.Manager).ManagerGraph.State.Advisory=clearance;
                uint? current=DirectDriverDomainEndManager115(driver,old);
                if(current is uint target){world.ClearDirectDriverTarget83(target);world.DirectDriverControl83(target,NativeTrainControl.Script,0);}
            }
            return new(InProcessDriverEffectState83.Completed);
        }
        if(command.Kuid=="-3:10082")
            return ApplyNamedDecouple98(world, driver, command, phase == "begin");
        if(IsTrackmarkNavigation98(command.Kuid) || command.Kuid == "-3:10081")
        {
            if(phase=="begin")
            {
                // Couple and To/Via Trackmark first require DriverCharacter.GetTrain().
                if (driver.VehicleKey is not { } vehicle || !world.TryCurrentQuickDriveVehicle(vehicle, out _, out _))
                    return new(InProcessDriverEffectState83.NotStarted);
                bool coupling=command.Kuid=="-3:10081";
                string name=PropertyStringInProcess83(command.Properties,coupling?"vehicleName":"trackmarkName");
                string? target = null;
                if (!coupling)
                {
                    target = FindOriginalNamedTrackMark98(name);
                    if (target is null) return new(InProcessDriverEffectState83.NotStarted);
                }
                var cars = coupling ? world.NativeWorld!.MovementWorldOrder
                    .Where(car => car.Name == name &&
                        world.TryCurrentQuickDriveVehicle(car.SourceKey, out _, out _)).ToArray() : [];
                if (coupling && cars.Length == 0) return new(InProcessDriverEffectState83.NotStarted);
                if(coupling&&cars.Length!=1)throw new InvalidDataException("Navigation command requires its exact unique original named target: "+name);
                var manager=world.DirectDriverManager83(driver);uint identity=manager.Clone?.ManagerIdentity??manager.Train.NativeIdentity;
                if(inProcessDriverDomains83.ContainsKey(driver.IdentityKey))throw new InvalidOperationException("The driver already owns a direct native schedule.");
                // Couple's BeginExecute returns false before ScheduleCouple when GetMyTrain matches.
                if (coupling && manager.Members.Contains(cars[0])) return new(InProcessDriverEffectState83.NotStarted);
                var ai=EnsureCompiledAi()??throw new InvalidOperationException("The compiled native planner is not active.");
                ulong request=checked(++inProcessDriverRequest83);string key=coupling?"vehicle:"+cars[0].SourceKey:target!;
                var domain=new DirectDriverDomain83{Request=request,Driver=driver.IdentityKey,Manager=identity,Target=key,
                    Through=command.Kuid is "-3:10209" or "-3:11209",CoupleVehicle=coupling?cars[0].SourceKey:null,
                    SourceVehicles=manager.Members.Select(c=>c.NativeIdentity).ToArray()};
                inProcessDriverDomains83.Add(driver.IdentityKey,domain);
                if(!ai.Submit(new(request,request,driver.IdentityKey,driver.NativeScriptIdentity??throw new InvalidOperationException("Source driver has no script identity."),
                    identity,key,coupling?"Vehicle":"TrackMark",key,coupling||command.Kuid is "-3:11149" or "-3:11209",CompiledAiMode83.Autopilot,LastAuthoritativeSubmittedClock)))
                {inProcessDriverDomains83.Remove(driver.IdentityKey);throw new InvalidOperationException("The canonical native AI request was refused.");}
            }
            if(!inProcessDriverDomains83.TryGetValue(driver.IdentityKey,out var current))throw new InvalidOperationException("The actual native driver schedule is absent.");
            TickDirectDriverDomain83(current);
            if(current.Error is{} error)return new(InProcessDriverEffectState83.Failed,error);
            return new(current.Completed?InProcessDriverEffectState83.Completed:InProcessDriverEffectState83.Running);
        }
        if(command.Kuid=="-3:10078")
        {
            // Original NotifyCustomCommand.Execute returns true after its
            // actual Interface.Print; it does not invent a modal alert/wait.
            if(phase=="begin")WindowInProcess83("driver-notify83",ArgumentsInProcess83(new{
                driver=driver.IdentityKey,text=driver.Name+CommandStringInProcess83(command.Kuid,"handle_command_interface_msg")}));
            return new(InProcessDriverEffectState83.Completed);
        }
        throw new InvalidOperationException("No physical direct command consumer is connected for "+command.Kuid+".");
    }

    private void CommitInProcessAi83(CompiledAiRequest83 request,CompiledAiPlanResult83 plan)
    {
        if(!inProcessDriverDomains83.TryGetValue(request.DriverKey,out var domain)||domain.Request!=request.Id||domain.Manager!=request.ManagerIdentity)
            throw new InvalidDataException("The native plan has no exact current driver/request/manager owner.");
        if(domain.Planned)throw new InvalidOperationException("The native driver plan was already committed.");
        if(!plan.Found){domain.Error="Original source planner found no route.";return;}
        foreach(var step in plan.Steps)
            if(step.Method is not("DriverTakeJunction" or "DriverVisitTrack" or "DriverTurnAround"))
                throw new InvalidDataException("Unknown original navigation schedule callback: "+step.Method);
        // PlanDriverNavigation83 already performs the source immediate turnaround
        // after logging its pre-commit identity. Do not apply plan.Reverse twice.
        domain.Steps=plan.Steps.Append(new(domain.IndustryRoute is not null?"DriverVisitIndustry":domain.CoupleVehicle is null?"DriverVisitTrackMark":"DriverApproachVehicle")).ToArray();domain.Planned=true;
        TickDirectDriverDomain83(domain);
    }
    private void TickDirectDriverDomain83(DirectDriverDomain83 domain)
    {
        if(domain.Completed||domain.Error is not null)return;
        var world=NativeServiceWorld!;var graph=world.SourceTrackGraph??throw new InvalidOperationException("No source track graph for the driver schedule.");
        if(domain.CoupleVehicle is{} targetVehicle&&DirectDriverCouplingJoined83(domain))
        {
            // Membership is already authoritative, but source completion still
            // waits for the actual native Coupled packet, never a guessed flag.
            if(!domain.Coupled)return;
            domain.Cursor=domain.Steps.Length;CompleteDirectDriverDomain83(domain);
            WindowInProcess83("driver-consist-changed83",ArgumentsInProcess83(new{driver=domain.Driver,operation="coupled",vehicle=targetVehicle}));return;
        }
        var manager=world.ResolveNativePriorityManager(domain.Manager);
        TickDirectJunctionEntries83(domain);
        if(TryDirectCouplingHandover90(domain))return;
        if(!TickDirectJunctionRecovery83(domain))return;
        int clearedForCursor=-1;
        if(domain.ClearingJunctions83 is not null)
        {
            if(!CompleteDirectJunctions83(domain))return;
            clearedForCursor=domain.Cursor;
        }
        if(domain.IndustryStarted)
        {
            ContinueDirectIndustryArea92(domain);
            if(domain.IndustryEntered){manager.ManagerGraph.State.Advisory=5;RecordDirectIndustryVisit83(domain.Manager,domain.IndustryRoute!);}
            if(domain.IndustryInner)
            {
                manager.ManagerGraph.State.ControlType=NativeTrainControl.Script;
                manager.ManagerGraph.State.Hold=1;
                manager.ManagerGraph.State.Advisory=domain.IndustryAdvisory??manager.ManagerGraph.State.Advisory;
                domain.Cursor=domain.Steps.Length;CompleteDirectDriverDomain83(domain);
            }
            return;
        }
        if(!domain.Planned)
        {
            var state=compiledAi83?.Capture().Instances.SingleOrDefault(i=>i.Request.Id==domain.Request);
            if(state?.State is CompiledAiState83.Faulted or CompiledAiState83.Released)
                domain.Error=state.FailureDetail??"The source AI request did not produce a live plan.";
            return;
        }
        if(domain.Issued)
        {
            if(domain.Steps[domain.Cursor].Method=="DriverApproachVehicle")
            {
                world.SetDirectDriverVehicleTarget83(domain.Manager,domain.CoupleVehicle!,false);
                if(domain.CoupleTimerDeadline83 is >=0&&LastAuthoritativeSubmittedClock>=domain.CoupleTimerDeadline83.Value)
                {
                    domain.CoupleTimerDeadline83=-1;
                    TryDirectCoupleCreep83(domain);
                }
                return;
            }
            if(domain.JunctionResumeAt83 is{}resume&&LastAuthoritativeSubmittedClock>=resume)domain.Reached=true;
            if(!domain.Reached)return;
            if(domain.Steps[domain.Cursor].Method=="DriverTakeJunction")world.ClearDirectDriverTarget83(domain.Manager);
            else if(domain.Steps[domain.Cursor].Method=="DriverVisitTrackMark")
            {
                // Successful original coroutine tail: clear target, mode4,
                // StopTrainGently (Hold1). No velocity/pose or signal change.
                world.ClearDirectDriverTarget83(domain.Manager);
                bool preceding=inProcessDriverInternalControl83;inProcessDriverInternalControl83=true;
                try{world.DirectDriverControl83(domain.Manager,NativeTrainControl.Script);}
                finally{inProcessDriverInternalControl83=preceding;}
                manager.ManagerGraph.State.Hold=1;
                domain.StuckTickAt83=null;domain.StuckTicks83=0;
            }
            domain.Issued=false;domain.Reached=false;domain.Cursor++;
            domain.JunctionResumeAt83=null;
            domain.JunctionReceiver=0;domain.JunctionDirection=null;domain.JunctionExiting=false;
            if(domain.Cursor>=domain.Steps.Length){CompleteDirectDriverDomain83(domain);return;}
        }
        // Pure callbacks (turnaround) may precede a real target command; a bounded
        // source list prevents an unbounded no-wait loop on malformed content.
        for(int budget=0;budget<domain.Steps.Length+1;budget++)
        {
            if(domain.Cursor>=domain.Steps.Length){CompleteDirectDriverDomain83(domain);return;}
            var step=domain.Steps[domain.Cursor];
            if(step.Method=="DriverTurnAround")
            {
                if(!domain.TurnaroundStopping)
                {
                    //Original CommandReverseTrain first completes/stops its
                    //preceding command, waiting on the actual IsStopped byte.
                    // The preceding pending call just completed for this
                    // command. Source CommandReverseTrain invokes CCJ once;
                    // later crossed points do not extend its initial barrier.
                    if(clearedForCursor!=domain.Cursor&&!CompleteDirectJunctions83(domain))return;
                    StopDirectDriverForPermit83(domain.Manager);
                    manager.ManagerGraph.State.Hold=1;domain.TurnaroundStopping=true;
                }
                if(manager.ManagerGraph.State.Stop==0)return;
                if(step.Direction!=1&&!UpgradeDirectReversePermits83(domain))return;
                world.TurnaroundDirectDriver83(domain.Manager);domain.TurnaroundStopping=false;domain.Cursor++;continue;
            }
            if(step.Method=="DriverTakeJunction")
            {
                if(!graph.TryJunction(step.Receiver,out var junction)||step.Direction is not int direction)
                    throw new InvalidDataException("Native driver junction callback lost its source object/direction.");
                if(clearedForCursor!=domain.Cursor&&domain.JunctionInner83.Contains(step.Receiver)&&!CompleteDirectJunctions83(domain))return;
                if(domain.JunctionReceiver!=step.Receiver||domain.JunctionDirection is null)
                {
                    // Train.CommandNavigateJunction resolves source stem/any
                    // sentinels before calling the directional native wrapper.
                    // Exiting a branch retains that actual branch for the point
                    // permit, but acquires the stem's outgoing Track permit.
                    bool exiting=false;
                    if(direction is -1 or 3)
                    {
                        int actual=world.GetNativeJunctionDirectionToTrain(junction.Identity,domain.Manager);
                        if(actual==-1)direction=junction.Control.Direction;
                        else if(actual==3)throw new InvalidOperationException("Original Junction.GetDirectionToTrain could not locate this native train.");
                        else{direction=actual;exiting=true;}
                    }
                    if(direction is <0 or >2)throw new InvalidDataException("Original junction direction did not resolve to a physical branch.");
                    domain.JunctionReceiver=step.Receiver;domain.JunctionDirection=direction;domain.JunctionExiting=exiting;
                }
                direction=domain.JunctionDirection.Value;
                var onwardLine=graph.JunctionTrack(junction,domain.JunctionExiting?-1:direction)
                    ??throw new InvalidOperationException("Original junction has no requested outgoing Track.");
                var onward=domain.Permits.Select(id=>graph.TryPermit(id,out var p)?p:null)
                    .FirstOrDefault(p=>p is{State:not 2}&&ReferenceEquals(p.ObjectRecord,onwardLine.Record)&&
                        p.Permissions==DirectJunctionTrackPermissions83(junction,domain.JunctionExiting?-1:direction));
                if(onward is null)
                {
                    onward=graph.RequestJunctionTrack(junction,domain.Manager,domain.JunctionExiting?-1:direction)
                        ??throw new InvalidOperationException("Source outgoing track permit request was not admitted.");
                    domain.Permits.Add(onward.Identity);
                }
                // Source GetJunctionTrackPermit completes BEFORE its point
                // permit request; requesting both eagerly changes key/order.
                if(onward.State!=1){StopDirectDriverForPermit83(domain.Manager);return;}
                var point=domain.Permits.Select(id=>graph.TryPermit(id,out var p)?p:null)
                    // Original MatchExistingJunctionPermit compares its object only;
                    // GetJunctionPermit reuses a granted ANY/different-mask
                    // wrapper before waiting for a new directional request.
                    .FirstOrDefault(p=>p is{State:not 2}&&ReferenceEquals(p.ObjectRecord,junction.Record));
                if(point is null)
                {
                    point=graph.RequestJunction(junction,domain.Manager,direction)
                        ??throw new InvalidOperationException("Source junction permit request was not admitted.");
                    domain.Permits.Add(point.Identity);
                }
                if(point.State!=1)
                {StopDirectDriverForPermit83(domain.Manager);return;}
                if(!junction.Control.SetDirection(direction))throw new InvalidOperationException("The actual source point did not accept the planned branch.");
                // Original CommandNavigateJunction calls DriveToJunction after
                // acquiring both permits. Its second SetAutopilotTarget resets
                // BeginDriveToJunction's0/20 to the native defaults3/0 (56e9b4).
                // Keeping20 here clears the target41m away, outside Enter.
                world.SetDirectDriverTarget83(domain.Manager,"Junction",junction.Source.CanonicalKey,3,0);
                (NativeTriggerEvents??throw new InvalidOperationException("Junction drive has no current source event windows."))
                    .ReenterJunction83(junction.Identity,domain.Manager);
            }
            else if(step.Method=="DriverVisitTrack")
            {
                if(!graph.TryLine(step.Receiver,out var line))throw new InvalidDataException("Native driver track callback lost its canonical source line.");
                if(!domain.Permits.Any(id=>graph.TryPermit(id,out var p)&&ReferenceEquals(p.ObjectRecord,line.Record)))
                {
                    var permit=graph.RequestForTrain(line,domain.Manager)??throw new InvalidOperationException("Source track permit request was not admitted.");
                    domain.Permits.Add(permit.Identity);
                }
                if(domain.Permits.Any(id=>!graph.TryPermit(id,out var permit)||permit.State!=1))
                {StopDirectDriverForPermit83(domain.Manager);return;}
                world.SetDirectDriverTarget83(domain.Manager,"Track",step.Receiver.ToString(CultureInfo.InvariantCulture));
            }
            else if(step.Method=="DriverVisitTrackMark")
            {
                // Original CommandDriveToTrackMark: mode2, exact ReEnter, then
                // optional spatial target. Completion belongs to TrackMark.Enter.
                domain.Issued=true;domain.IssuedAfter=NativePostedRouter!.Sequence;
                world.DirectDriverControl83(domain.Manager,NativeTrainControl.Autopilot);
                (NativeTriggerEvents??throw new InvalidOperationException("TrackMark command has no native event windows."))
                    .ReenterTrackmark83(domain.Target,domain.Manager);
                if(!domain.Through)world.SetDirectDriverTarget83(domain.Manager,"TrackMark",domain.Target,3);
                if(manager.ManagerGraph.State.Stop!=0&&domain.StuckTickAt83 is null)
                {domain.StuckTickAt83=LastAuthoritativeSubmittedClock+1;domain.StuckTicks83=0;}
                return;
            }
            else if(step.Method=="DriverApproachVehicle")
            {
                domain.IssuedAfter=NativePostedRouter!.Sequence;domain.Issued=true;
                if(world.TryDirectRetainedCouple83(domain.Manager,domain.CoupleVehicle!))return;
                world.SetDirectDriverVehicleTarget83(domain.Manager,domain.CoupleVehicle!,true);
                domain.CoupleTimerDeadline83=LastAuthoritativeSubmittedClock+2;
            }
            else if(step.Method=="DriverVisitIndustry")
            {
                domain.IndustryAdvisory=manager.ManagerGraph.State.Advisory;domain.IndustryStarted=true;
                world.ClearDirectDriverTarget83(domain.Manager);world.DirectDriverControl83(domain.Manager,NativeTrainControl.Autopilot);
                domain.IssuedAfter=NativePostedRouter!.Sequence;
                ReplayDirectIndustryTriggerEvents83(domain.Manager,domain.IndustryRoute!);
                return;
            }
            else throw new InvalidDataException("Unknown typed driver schedule step: "+step.Method);
            domain.Issued=true;domain.IssuedAfter=NativePostedRouter?.Sequence??throw new InvalidOperationException("Native target delivery has no current router.");
            return;
        }
        throw new InvalidDataException("Native driver schedule exhausted its bounded callback list.");
    }
    private bool DirectDriverCouplingJoined83(DirectDriverDomain83 domain)
    {
        if(domain.CoupleVehicle is not{} key)return false;
        var world=NativeServiceWorld!;var driver=DriversInProcess83.Drivers.SingleOrDefault(d=>d.IdentityKey==domain.Driver);
        return driver?.VehicleKey is{} location&&world.TryCurrentQuickDriveVehicle(location,out var driven,out _)&&
            world.TryCurrentQuickDriveVehicle(key,out var target,out _)&&world.NativeManagerIdentityOf(driven)==world.NativeManagerIdentityOf(target);
    }
    private void ObserveDirectDriverDomainPosted83(NativeScriptRouter.Delivery delivery)
    {
        var message=delivery.Message;
        ObserveNamedDecoupleStop98(delivery);
        ObserveDirectRunaroundReissue83(delivery);
        ObserveDirectScheduleReissues83(delivery);
        ObserveOriginalTriggerWaits83(delivery);
        ObserveHaltTrain98(delivery);
        ObserveInProcessWaitTimers96(delivery);
        ObserveDirectJunctionDrive83(delivery);
        if(message.Major=="Train"&&message.Minor=="StoppedMoving")
            foreach(var domain in inProcessDriverDomains83.Values)
                if(domain.Manager==message.Source&&domain.Issued&&delivery.Sequence>domain.IssuedAfter&&
                    domain.Cursor<domain.Steps.Length&&domain.Steps[domain.Cursor].Method=="DriverApproachVehicle")
                    TryDirectCoupleCreep83(domain);
        if(message.Major=="SceneryTrigger")
            foreach(var domain in inProcessDriverDomains83.Values.Where(d=>d.IndustryStarted&&d.IndustryActor==message.Source&&d.SourceVehicles.Contains(message.Destination)))
                if(delivery.Sequence>domain.IssuedAfter)
                {
                    if(message.Minor=="Enter")domain.IndustryEntered=true;
                    if(message.Minor=="InnerEnter"){domain.IndustryEntered=true;domain.IndustryInner=true;}
                }
        if(message.Major=="Vehicle"&&message.Minor=="Coupled")
        {
            foreach(var domain in inProcessDriverDomains83.Values.Where(d=>d.CoupleVehicle is not null))
                if(delivery.Sequence>domain.IssuedAfter&&(domain.SourceVehicles.Contains(message.Source)||domain.SourceVehicles.Contains(message.Destination)))domain.Coupled=true;
        }
        ObserveDirectTrackmarkPosted83(delivery);
        if(message.Major!="Train"||message.Minor!="ReachedTarget")return;
        foreach(var domain in inProcessDriverDomains83.Values)
            if(domain.Manager==message.Source&&domain.Issued&&delivery.Sequence>domain.IssuedAfter&&
                domain.Cursor<domain.Steps.Length&&domain.Steps[domain.Cursor].Method is not("DriverTakeJunction" or "DriverVisitTrackMark"))domain.Reached=true;
    }
    private void TryDirectCoupleCreep83(DirectDriverDomain83 domain)
    {
        if(domain.CoupleCreeping83||domain.CoupleVehicle is not{}key)return;
        if(DirectDriverCouplingJoined83(domain))return;
        var world=NativeServiceWorld!;
        if(!world.TryCurrentQuickDriveVehicle(key,out var target,out _))return;
        var state=world.ResolveNativePriorityManager(domain.Manager).ManagerGraph.State;
        // Original56592c also returns a blocking Train through a stopped
        // signal's retained vehicle hint; the limiting object may be a Signal.
        var block=ReadDirectAutopilotBlockers83(domain.Manager);
        bool matching=block.Train==world.NativeManagerIdentityOf(target);
        if(SourceCoupleCreep83.Demand(true,state.Stop!=0,matching,state.Scale)is not{}demand)return;
        bool previous=inProcessDriverInternalControl83;inProcessDriverInternalControl83=true;
        try{world.DirectDriverControl83(domain.Manager,NativeTrainControl.Script,demand);}
        finally{inProcessDriverInternalControl83=previous;}
        domain.CoupleCreeping83=true;
    }
    private void ObserveDirectTrackmarkPosted83(NativeScriptRouter.Delivery delivery)
    {
        var message=delivery.Message;
        foreach(var domain in inProcessDriverDomains83.Values)
        {
            if(domain.Completed||domain.Reached||domain.Error is not null||!domain.Issued||delivery.Sequence<=domain.IssuedAfter||
                domain.Cursor>=domain.Steps.Length||domain.Steps[domain.Cursor].Method!="DriverVisitTrackMark")continue;
            if(message.Major=="TrackMark"&&message.Minor=="Enter"&&message.Destination==domain.Manager)
            {
                string key=domain.Target.StartsWith("route:",StringComparison.Ordinal)?domain.Target[6..]:domain.Target;
                if(NativeServiceWorld!.MapObjectIdentities!.Live.TryGetValue(key,out var marker)&&marker.NativeId==message.Source)
                    domain.Reached=true;
            }
            else if(message.Major=="Train"&&message.Minor=="StoppedMoving"&&message.Source==domain.Manager&&domain.StuckTickAt83 is null)
            {domain.StuckTickAt83=LastAuthoritativeSubmittedClock+1;domain.StuckTicks83=0;}
            else if(message.Major=="Schedule"&&message.Minor=="Abort"&&message.Destination==domain.Manager)
                domain.Error="Original CommandDriveToTrackMark aborted.";
        }
    }
    private bool DirectDriverScheduleReached83(ulong request)
        =>inProcessDriverDomains83.Values.SingleOrDefault(d=>d.Request==request)?.Completed==true;
    private void CompleteDirectDriverDomain83(DirectDriverDomain83 domain)
    {
        // The last cursor transition is guarded by a genuine native packet.
        // Publish completion before EndExecute changes manual/control ownership.
        (compiledAi83??throw new InvalidOperationException("Native driver completion lost its AI owner."))
            .ObserveDirectTargetCompletion83(domain.Request);domain.Completed=true;
    }
    private void StopDirectDriverForPermit83(uint manager)
    {
        bool preceding=inProcessDriverInternalControl83;inProcessDriverInternalControl83=true;
        try{NativeServiceWorld!.DirectDriverControl83(manager,NativeTrainControl.Script,0);}
        finally{inProcessDriverInternalControl83=preceding;}
    }
    private static uint[] DirectDriverPermitIds83(DirectDriverDomain83 domain)
        =>domain.Permits.Concat(domain.ReversePermits83??[])
            .Concat(domain.JunctionRecovery83?.Tracks??[]).Append(domain.JunctionRecovery83?.Point??0)
            .Concat(domain.JunctionEntries83.SelectMany(c=>new[]{c.Track,c.Point})).Concat(domain.CrossedJunctionPermits83)
            .Where(id=>id!=0).Distinct().ToArray();
    private NativeTrackPermitOwner.Permit[] ValidateDirectDriverPermits83(DirectDriverDomain83 domain)
    {
        var graph=NativeServiceWorld!.SourceTrackGraph!;var result=new List<NativeTrackPermitOwner.Permit>();
        foreach(uint id in DirectDriverPermitIds83(domain))
        {
            if(!graph.TryPermit(id,out var permit)||permit.Owner!=domain.Manager||permit.State is <0 or >2||
               permit.State!=2&&(permit.ObjectRecord is not{}record||!record.Permits.Contains(permit)||
                   !graph.Lines.Any(l=>ReferenceEquals(l.Record,record))&&!graph.Junctions.Any(j=>ReferenceEquals(j.Record,record))))
                throw new InvalidDataException("The old direct schedule does not own its canonical permit reference: "+id);
            result.Add(permit);
        }
        return result.ToArray();
    }
    private void ReleaseDirectDriverPermits83(DirectDriverDomain83 domain)
    {
        var graph=NativeServiceWorld!.SourceTrackGraph!;var owned=ValidateDirectDriverPermits83(domain);
        foreach(var permit in owned)
        {
            if(permit.State!=2)graph.Permits.Release(permit);
            if(permit.State!=2)throw new InvalidOperationException("The source context refused the old schedule's permit release.");
        }
        domain.Permits.Clear();domain.ReversePermits83=null;domain.ReversePermitDeadline83=null;domain.JunctionRecovery83=null;
        domain.JunctionEntries83.Clear();domain.CrossedJunctionPermits83.Clear();
    }
}
