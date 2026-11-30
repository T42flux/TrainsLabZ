namespace TrainzLab.Engine;

public sealed partial class GslHost
{
    // Managed integration recovery: a confirmed target-carriage signal hint can
    // arrive after StoppedMoving. Do not synthesize that notification or change
    // the signal. Reserve the actual approach and use the source low-speed DCC.
    private bool TryDirectCouplingHandover90(DirectDriverDomain83 domain)
    {
        if(!domain.Planned||!domain.Issued||domain.Reached||domain.Completed||domain.Error is not null||
            domain.Cursor>=domain.Steps.Length||domain.Steps[domain.Cursor].Method!="DriverTakeJunction"||
            domain.CoupleVehicle is not{}targetKey)return false;
        var world=NativeServiceWorld!;var graph=world.SourceTrackGraph!;
        var owner=world.ResolveNativePriorityManager(domain.Manager);var state=owner.ManagerGraph.State;
        bool creeping=state.ControlType==NativeTrainControl.Script&&state.Demand>0;
        bool StopUnsafe()
        {if(creeping){StopDirectDriverForPermit83(domain.Manager);return true;}return false;}
        if(!world.TryCurrentQuickDriveVehicle(targetKey,out var target,out _)||
            world.NativeManagerIdentityOf(target)==domain.Manager)return StopUnsafe();
        uint targetManager=world.NativeManagerIdentityOf(target);
        var tail=domain.Steps.Skip(domain.Cursor).ToArray();
        if(tail.Length==0||tail[^1].Method!="DriverApproachVehicle"||
            tail.Take(tail.Length-1).Any(s=>s.Method!="DriverTakeJunction"))return StopUnsafe();
        var blocker=ReadDirectAutopilotBlockers83(domain.Manager);
        if(!creeping&&(state.Stop==0||blocker.Train!=targetManager))return false;
        if(creeping&&blocker.Train is{}foreign&&foreign!=targetManager)return StopUnsafe();
        // A source null-Train stop may have advanced an earlier cursor without
        // physically passing its point. Retain the last plan setting on THIS
        // forward leg, but apply it only if the actual coupler walk sees it.
        int first=domain.Cursor;
        while(first>0&&domain.Steps[first-1].Method!="DriverTurnAround")first--;
        var planned=new Dictionary<uint,int>();
        foreach(var step in domain.Steps.Skip(first))
        {
            if(step.Method=="DriverTurnAround")break;
            if(step.Method=="DriverTakeJunction"&&step.Direction is{}direction)planned[step.Receiver]=direction;
        }
        for(int restart=0;restart<16;restart++)
        {
            var route=world.ReadDirectCouplingApproach90(domain.Manager,targetKey);
            if(!route.Valid)return StopUnsafe();
            var settings=new List<(NativeTrackGraphContext.Junction Point,int Direction,int Outgoing,int Observed)>();
            bool pending=false;
            foreach(var passage in route.Points)
            {
                if(!graph.TryJunction(passage.Junction,out var point))return StopUnsafe();
                int direction=point.Control.Direction,outgoing=passage.OutgoingDirection;
                if(planned.TryGetValue(point.Identity,out int requested))
                {
                    if(requested is -1 or 3)
                    {
                        // Physical incoming branch establishes the same stem /
                        // exiting distinction as CommandNavigateJunction.
                        if(passage.IncomingDirection==-1)outgoing=direction;
                        else{direction=passage.IncomingDirection;outgoing=-1;}
                    }
                    else if(requested is>=0 and<=2){direction=requested;outgoing=requested;}
                    else return StopUnsafe();
                }
                if(direction is<0 or>2)return StopUnsafe();
                var line=graph.JunctionTrack(point,outgoing);
                if(line is null)return StopUnsafe();
                uint mask=DirectJunctionTrackPermissions83(point,outgoing);
                var track=domain.Permits.Select(id=>graph.TryPermit(id,out var p)?p:null)
                    .FirstOrDefault(p=>p is{State:not 2}&&ReferenceEquals(p.ObjectRecord,line.Record)&&p.Permissions==mask);
                if(track is null)
                {track=graph.RequestJunctionTrack(point,domain.Manager,outgoing);if(track is null)return StopUnsafe();domain.Permits.Add(track.Identity);}
                var permit=domain.Permits.Select(id=>graph.TryPermit(id,out var p)?p:null)
                    .FirstOrDefault(p=>p is{State:not 2}&&ReferenceEquals(p.ObjectRecord,point.Record));
                if(permit is null)
                {permit=graph.RequestJunction(point,domain.Manager,direction);if(permit is null)return StopUnsafe();domain.Permits.Add(permit.Identity);}
                if(track.Owner!=domain.Manager||permit.Owner!=domain.Manager)return StopUnsafe();
                pending|=track.State!=1||permit.State!=1;settings.Add((point,direction,outgoing,passage.OutgoingDirection));
            }
            // All encountered Track AND Point requests must really grant before
            // any branch or motion changes. Do not overwrite foreign grants.
            if(pending){StopDirectDriverForPermit83(domain.Manager);return true;}
            bool changed=false;
            foreach(var setting in settings)
                if(setting.Point.Control.Direction!=setting.Direction)
                {
                    if(!setting.Point.Control.SetDirection(setting.Direction))return StopUnsafe();
                    changed=true;
                }
            if(changed)continue; // refresh selected route; never trust old walk.
            if(settings.Any(s=>s.Outgoing!=s.Observed))
            {
                // A same-frame source query cache may still expose the prior
                // selected passage. Keep braking until a real tick refreshes it.
                StopDirectDriverForPermit83(domain.Manager);return true;
            }
            if(!route.TargetFirst||route.FirstForeign!=targetKey)return StopUnsafe();
            if(!float.IsFinite(state.Scale)||state.Scale<=0)return StopUnsafe();
            float demand=MathF.Sqrt(2.3f/state.Scale);
            if(!float.IsFinite(demand)||demand<=0)return StopUnsafe();
            // Revalidate the physical route every tick, but do not republish
            // identical source controls/signals at60Hz while already creeping.
            if(state.ControlType!=NativeTrainControl.Script||state.Reverser!=2||
                BitConverter.SingleToUInt32Bits(state.Demand)!=BitConverter.SingleToUInt32Bits(demand))
            {
                bool previous=inProcessDriverInternalControl83;inProcessDriverInternalControl83=true;
                try{world.DirectDriverControl83(domain.Manager,NativeTrainControl.Script,demand);}
                finally{inProcessDriverInternalControl83=previous;}
            }
            return true;
        }
        return StopUnsafe();
    }
}

public sealed partial class TrainSim
{
    internal sealed record DirectCouplingPassage90(uint Junction,int IncomingDirection,int OutgoingDirection);
    internal sealed record DirectCouplingRoute90(bool Valid,bool TargetFirst,string? FirstForeign,
        string Reason,DirectCouplingPassage90[] Points);

    internal DirectCouplingRoute90 ReadDirectCouplingApproach90(uint manager,string targetKey)
    {
        var points=new List<DirectCouplingPassage90>();
        DirectCouplingRoute90 Fail(string reason)=>new(false,false,null,reason,points.ToArray());
        var owner=ResolveNativePriorityManager(manager);var graph=SourceTrackGraph!;
        if(owner.Members.Count==0||PhysicalMembership is null)return Fail("No current physical source member.");
        var first=owner.Members[0];
        if(first.SourceGeometry is not{}geometry||!_carRegistries.TryGetValue(first,out var registry)||
            !registry.Entries.TryGetValue(first.SourceKey,out var registration)||!registration.HasRegistry||
            registration.Registered is null||registration.Coordinate!=geometry.Coordinate)return Fail("No current coupler registry.");
        var environment=QueryEnvironment(false);var iterator=SessionIteratorForFrame83(environment);
        var state=NativeTrainForwardSearch83.Begin(environment.Route.Route,geometry.Coordinate,
            PhysicalMembership.ControlOrientation(first),geometry.Offsets,25000);
        var own=owner.Members.Select(c=>c.SourceKey).ToHashSet(StringComparer.Ordinal);
        var seen=new HashSet<uint>();
        for(int count=0;count<8192;count++)
        {
            string? key=iterator.Next(state);
            if(!float.IsFinite(state.Distance)||state.Distance<0||state.Distance>25000)return Fail("Nonfinite or exhausted approach walk.");
            if(key is null)return new(true,false,null,"Selected route ends before a foreign car.",points.ToArray());
            if(own.Contains(key))continue;
            var car=NativeWorld!.MovementWorldOrder.SingleOrDefault(c=>c.SourceKey==key);
            if(car is not null)
            {
                if(NativeManagerIdentityOf(car)==manager)continue;
                return new(true,key==targetKey,key,"First foreign physical car.",points.ToArray());
            }
            string canonical=key.StartsWith("route:",StringComparison.Ordinal)?key:"route:"+key;
            if(!graph.TryJunction(canonical,out var point))continue;
            if(!seen.Add(point.Identity))
            {
                // The boundary's second peer can name the same JunctionBase.
                if(points.Count>0&&points[^1].Junction==point.Identity)continue;
                return Fail("Repeated point on a cyclic approach.");
            }
            if(state.NodeId is not int incoming||state.Coordinate.Edge==incoming)return Fail("No reciprocal outgoing point edge.");
            var knot=AuthoredGeometry!.Route.Source.Knots[point.Source.Knot];
            int Port(int handle)
            {
                for(int direction=-1;direction<3;direction++)
                    if(NativeJunctionPortMapping.Handle(knot.Handles,knot.Groups,direction)==checked((uint)handle))return direction;
                return -2;
            }
            int before=Port(incoming),after=Port(state.Coordinate.Edge);
            if(before==-2||after==-2)return Fail("Point peer does not own both traversed ports.");
            points.Add(new(point.Identity,before,after));
        }
        return Fail("Bounded approach object walk exhausted.");
    }
}
