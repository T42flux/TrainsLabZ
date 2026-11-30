using System.Globalization;

namespace TrainzLab.Engine;

public sealed partial class GslHost
{
    private static bool DirectIndustryTrainScope92(DirectDriverDomain83 domain)
        =>domain.IndustryStarted&&!domain.IndustryInner&&!domain.Completed&&domain.Error is null;

    // Source NavigateTrack5/20 and CommandStopAtScenery own this real Track
    // throughout the final approach. No trigger or completion is synthesized.
    private void ContinueDirectIndustryArea92(DirectDriverDomain83 domain)
    {
        if(!DirectIndustryTrainScope92(domain))return;
        var world=NativeServiceWorld!;var graph=world.SourceTrackGraph!;
        var source=IndustryNavigationSources99(world).SingleOrDefault(i=>domain.IndustryRoute=="route:"+i.RecordOffset)
            ??throw new InvalidDataException("Industry continuation has no original placed actor.");
        if(!graph.TryLine(domain.IndustryLine,out var line)||
            !line.Definition.Items.Select(i=>i.Source.Handle).Order().SequenceEqual(source.Handles.Order()))
            throw new InvalidDataException("Industry continuation has a foreign target Track.");
        var owned=ValidateDirectDriverPermits83(domain);
        var permit=owned.FirstOrDefault(p=>p.State!=2&&ReferenceEquals(p.ObjectRecord,line.Record));
        if(permit is null)
        {
            permit=graph.RequestForTrain(line,domain.Manager)
                ??throw new InvalidOperationException("Original Industry Track refused its real train permit.");
            domain.Permits.Add(permit.Identity);
        }
        if(permit.State!=1){StopDirectDriverForPermit83(domain.Manager);return;}
        var state=world.ResolveNativePriorityManager(domain.Manager).ManagerGraph.State;
        if(state.TargetArea!=line.Identity)
        {
            if(state.TargetArea!=0||state.TargetObject!=0)
                throw new InvalidDataException("Industry continuation cannot replace a foreign active target.");
            // Native area arrival may precede the actual scenery trigger.
            // Do not repeatedly replace an active controlled handover target.
            if(state.ControlType!=NativeTrainControl.Script||state.Demand<=0)
                world.SetDirectDriverTarget83(domain.Manager,"Track",line.Identity.ToString(CultureInfo.InvariantCulture),5,20);
        }
        ContinueDirectIndustryUnsignalled92(domain,line);
    }

    // Managed integration handover for the exact unsignalled terminal. The
    // real Signal remains red. Every tick rechecks the selected topology,
    // foreign physical cars, other facing red signals, and real grants.
    private void ContinueDirectIndustryUnsignalled92(DirectDriverDomain83 domain,NativeTrackGraphContext.Line goal)
    {
        var world=NativeServiceWorld!;var graph=world.SourceTrackGraph!;
        var state=world.ResolveNativePriorityManager(domain.Manager).ManagerGraph.State;
        bool creeping=state.ControlType==NativeTrainControl.Script&&state.Demand>0;
        void StopUnsafe(){if(creeping)StopDirectDriverForPermit83(domain.Manager);}
        var block=world.ReadAutopilotStopObject83(domain.Manager);
        var blockers=ReadDirectAutopilotBlockers83(domain.Manager);
        if(blockers.Train is{}foreign&&foreign!=domain.Manager)
        {StopUnsafe();return;}
        GslSignalState? Output(string key)
        {
            var info=Signals.SingleOrDefault(s=>s.RecordIds.Contains(key));
            return info is null?null:States.SingleOrDefault(s=>s.Index==info.Index);
        }
        var signal=block.Key is{}blockKey?Output(blockKey):null;
        bool initial=block.Kind=="signal"&&block.Policy==0&&signal is{Decided:true,State:0,Reason:"$signal_unsignalled_lbl"}&&blockers.Train is null&&blockers.Junction is not null;
        bool ownHint=creeping&&signal is{Decided:true,State:0,Reason:"$signal_nextblockbusy_lbl"}&&blockers.Train==domain.Manager;
        if(!creeping&&!initial)return;
        if(!creeping&&state.Stop==0)return;
        var route=world.ReadDirectIndustryApproach92(domain.Manager,goal);
        if(!route.Valid){StopUnsafe();return;}
        bool blockerAhead=block.Key is not null&&route.FacingSignals.Contains(block.Key);
        if(creeping&&blockerAhead&&!initial&&!ownHint){StopUnsafe();return;}
        foreach(string key in route.FacingSignals)
        {
            var other=Output(key);
            if(other is not{Decided:true}||other.State==0&&key!=block.Key){StopUnsafe();return;}
        }
        if(initial&&(!creeping||blockerAhead))
        {
            uint blockedPoint=blockers.Junction!.Value;
            if(!graph.TryJunction(blockedPoint,out var hint)||
                !domain.Permits.Any(id=>graph.TryPermit(id,out var p)&&p.State==1&&p.Owner==domain.Manager&&ReferenceEquals(p.ObjectRecord,hint.Record)))
            {StopUnsafe();return;}
            bool pointOnRoute=route.Points.Any(p=>p.Junction==blockedPoint);
            bool alreadyOnGoal=creeping&&route.GoalDistance==0&&Enumerable.Range(-1,4)
                .Any(direction=>ReferenceEquals(graph.JunctionTrack(hint,direction)?.Record,goal.Record));
            if(!pointOnRoute&&!alreadyOnGoal){StopUnsafe();return;}
        }
        foreach(var passage in route.Points)
        {
            if(!graph.TryJunction(passage.Junction,out var point)){StopUnsafe();return;}
            var line=graph.JunctionTrack(point,passage.OutgoingDirection);
            if(line is null){StopUnsafe();return;}
            uint mask=DirectJunctionTrackPermissions83(point,passage.OutgoingDirection);
            var track=domain.Permits.Select(id=>graph.TryPermit(id,out var p)?p:null)
                .FirstOrDefault(p=>p is{State:not 2}&&p.Owner==domain.Manager&&ReferenceEquals(p.ObjectRecord,line.Record)&&p.Permissions==mask);
            if(track is null)
            {
                track=graph.RequestJunctionTrack(point,domain.Manager,passage.OutgoingDirection);
                if(track is null){StopUnsafe();return;}
                domain.Permits.Add(track.Identity);
            }
            int direction=passage.IncomingDirection==-1?passage.OutgoingDirection:passage.IncomingDirection;
            var permit=domain.Permits.Select(id=>graph.TryPermit(id,out var p)?p:null)
                .FirstOrDefault(p=>p is{State:not 2}&&p.Owner==domain.Manager&&ReferenceEquals(p.ObjectRecord,point.Record));
            if(permit is null)
            {
                permit=graph.RequestJunction(point,domain.Manager,direction);
                if(permit is null){StopUnsafe();return;}
                domain.Permits.Add(permit.Identity);
            }
            if(track.State!=1||permit.State!=1||point.Control.Direction!=direction)
            {StopDirectDriverForPermit83(domain.Manager);return;}
        }
        if(!float.IsFinite(state.Scale)||state.Scale<=0||!float.IsFinite(state.Limit)||state.Limit<=0)
        {StopUnsafe();return;}
        // After genuine outer entry, use the original BaseIndustry default
        // loading-controller speed (constructor field28 =3.0f). This managed
        // early handover avoids driving the heavy consist into its own slack
        // rebound before the real InnerEnter/loading controller takes over.
        float approachLimit=domain.IndustryEntered?MathF.Min(state.Limit,3f):state.Limit;
        float speed=NativeIndustryApproachSafety95.Bound(approachLimit,state.Policy,state.SignedSpeed,
            world.ResolveNativePriorityManager(domain.Manager).ManagerGraph.Speed.Profile,
            world.ResolveNativePriorityManager(domain.Manager).ManagerGraph.Brakes,
            route.Restrictions.Select(r=>(r.Distance,r.Speed)));
        float demand=MathF.Sqrt(speed/state.Scale);
        if(!float.IsFinite(demand)||demand<=0){StopUnsafe();return;}
        if(state.ControlType!=NativeTrainControl.Script||state.Reverser!=2||
            BitConverter.SingleToUInt32Bits(state.Demand)!=BitConverter.SingleToUInt32Bits(demand))
        {
            bool previous=inProcessDriverInternalControl83;inProcessDriverInternalControl83=true;
            try{world.DirectDriverControl83(domain.Manager,NativeTrainControl.Script,demand);}
            finally{inProcessDriverInternalControl83=previous;}
        }
    }
}

public sealed partial class TrainSim
{
    internal sealed record DirectIndustryPassage92(uint Junction,int IncomingDirection,int OutgoingDirection);
    internal sealed record DirectIndustryRestriction94(string Key,float Distance,float Speed);
    internal sealed record DirectIndustryRoute92(bool Valid,string Reason,float GoalDistance,
        DirectIndustryPassage92[] Points,string[] FacingSignals,DirectIndustryRestriction94[] Restrictions);

    internal DirectIndustryRoute92 ReadDirectIndustryApproach92(uint manager,NativeTrackGraphContext.Line goal)
    {
        var points=new List<DirectIndustryPassage92>();var signals=new HashSet<string>(StringComparer.Ordinal);
        var restrictions=new List<DirectIndustryRestriction94>();
        DirectIndustryRoute92 Fail(string reason)=>new(false,reason,0,points.ToArray(),signals.ToArray(),restrictions.ToArray());
        var owner=ResolveNativePriorityManager(manager);var graph=SourceTrackGraph!;
        if(owner.Members.Count==0||PhysicalMembership is null)return Fail("No current physical source member.");
        var first=owner.Members[0];
        if(first.SourceGeometry is not{}geometry||!_carRegistries.TryGetValue(first,out var registry)||
            !registry.Entries.TryGetValue(first.SourceKey,out var registered)||!registered.HasRegistry||
            registered.Registered is null||registered.Coordinate!=geometry.Coordinate)
            return Fail("No current first-member registry.");
        if(!graph.TryLine(goal.Identity,out var current)||!ReferenceEquals(current,goal))return Fail("Foreign Industry Track.");
        var handles=goal.Definition.Items.Select(i=>i.Source.Handle).ToHashSet();
        var environment=QueryEnvironment(false);var iterator=SessionIteratorForFrame83(environment);
        var walk=NativeTrainForwardSearch83.Begin(environment.Route.Route,geometry.Coordinate,
            PhysicalMembership.ControlOrientation(first),geometry.Offsets,3000);
        var position=walk.Coordinate;float distance=0;bool found=handles.Contains(checked((uint)position.Edge));
        while(!found&&distance<3000)
        {
            var next=NativeTrackTraversal.Advance(environment.Route.Route,position,2);
            if(!next.Completed)break;
            distance+=2;position=next.Coordinate;found=handles.Contains(checked((uint)position.Edge));
        }
        if(!found)return Fail("Selected forward route does not reach the original Industry Track.");
        walk.Maximum=distance+10;
        var own=owner.Members.Select(c=>c.SourceKey).ToHashSet(StringComparer.Ordinal);var seen=new HashSet<uint>();
        for(int budget=0;budget<8192;budget++)
        {
            string? key=iterator.Next(walk);
            if(!float.IsFinite(walk.Distance)||walk.Distance<0)return Fail("Invalid native query distance.");
            if(key is null&&walk.Distance+4<distance)return Fail("Native query ended before the Industry entry.");
            if(key is null||walk.Distance>distance+10)
                return new(true,"Actual selected route reaches the Industry before a foreign blocker.",distance,points.ToArray(),signals.ToArray(),restrictions.ToArray());
            if(own.Contains(key))continue;
            if(NativeWorld!.MovementWorldOrder.Any(c=>c.SourceKey==key&&NativeManagerIdentityOf(c)!=manager))
                return Fail("Foreign physical car before the Industry entry.");
            ulong flags=_objectServices!.Flags(key);bool facing=_objectServices.Facing(walk,key);
            if((flags&0x1000)!=0&&facing)signals.Add(key);
            if((flags&0x2000)!=0&&facing)
                restrictions.Add(new(key,walk.Distance,_objectServices.Speed(key)));
            string canonical=key.StartsWith("route:",StringComparison.Ordinal)?key:"route:"+key;
            if(!graph.TryJunction(canonical,out var point))continue;
            if(!seen.Add(point.Identity))
            {
                if(points.Count>0&&points[^1].Junction==point.Identity)continue;
                return Fail("Cyclic native point walk.");
            }
            if(walk.NodeId is not int incoming||walk.Coordinate.Edge==incoming)return Fail("No reciprocal outgoing point edge.");
            var knot=AuthoredGeometry!.Route.Source.Knots[point.Source.Knot];
            int Port(int edge)
            {
                for(int direction=-1;direction<3;direction++)
                    if(NativeJunctionPortMapping.Handle(knot.Handles,knot.Groups,direction)==checked((uint)edge))return direction;
                return -2;
            }
            int before=Port(incoming),after=Port(walk.Coordinate.Edge);
            if(before==-2||after==-2)return Fail("Point does not own both traversed ports.");
            points.Add(new(point.Identity,before,after));
        }
        return Fail("Bounded native object walk exhausted.");
    }
}

// Pure scalar part of the managed handover. Obstacles/red/route ownership are
// guarded separately above; calling the full native Scan here would overwrite
// its retained LimitingObject. These arithmetic owners are the actual manager's
// source profile, including its clearance and mass-dependent deceleration.
public static class NativeIndustryApproachSpeed94
{
    public static float Bound(float currentLimit,uint policy,float signedSpeed,
        NativeManagerDemandProfile profile,IEnumerable<(float Distance,float Speed)> restrictions)
    {
        float maximum=MathF.Min(5f,currentLimit);
        if(maximum<1)maximum=0;
        float speed=policy==2?maximum:profile.AdjustSpeed(maximum);
        if(policy==0)policy=1;
        foreach(var restriction in restrictions)
        {
            if(!float.IsFinite(restriction.Distance)||restriction.Distance<0||
                !float.IsFinite(restriction.Speed)||restriction.Speed<0)
                throw new InvalidDataException("Industry approach has an invalid original restriction.");
            if(restriction.Distance>=1000)break;
            float target=policy==2?restriction.Speed:profile.AdjustSpeed(restriction.Speed);
            float candidate=profile.ApproachSpeed(restriction.Distance-profile.GetClearance(),target);
            if(speed>candidate)speed=candidate;
            if(target==0)
            {
                if(speed>signedSpeed&&signedSpeed+1>speed)speed=signedSpeed;
                break;
            }
        }
        // The Industry handover's explicit cap remains five/current-zone even
        // if a different source profile's adjustment would raise that input.
        return MathF.Min(maximum,speed<0?0:speed);
    }
}

// Managed conservative AI safety, distinct from the unchanged native Scan
// arithmetic above. Original563828 supplies a complete stopping-distance
// envelope before a lower board; the original DCC setter receives a positive
// lower-speed target early. No physical/spec/limit/brake store is replaced.
public static class NativeIndustryApproachSafety95
{
    public static float Bound(float currentLimit,uint policy,float signedSpeed,
        NativeManagerDemandProfile profile,NativeManagerBrakeDynamics brakes,
        IEnumerable<(float Distance,float Speed)> restrictions)
    {
        float speed=NativeIndustryApproachSpeed94.Bound(currentLimit,policy,signedSpeed,profile,restrictions);
        float maximum=MathF.Min(5f,currentLimit);
        float stopping=brakes.StoppingDistance(MathF.Abs(signedSpeed))+profile.GetClearance();
        foreach(var restriction in restrictions)
        {
            if(restriction.Distance>=1000)break;
            if(restriction.Speed<maximum&&restriction.Distance<=stopping)
                speed=MathF.Min(speed,restriction.Speed);
        }
        return speed;
    }
}
