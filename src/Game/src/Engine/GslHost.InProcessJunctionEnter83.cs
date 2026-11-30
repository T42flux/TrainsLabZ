namespace TrainzLab.Engine;

public sealed partial class GslHost
{
    // Locals of the actual ThreadAIJunctionEnter -> AIJunctionEnter ->
    // CommandNavigateJunction(point,3,true,false) composition. New point refs
    // never extend CommandCompleteJunctions' initial Leave snapshot.
    private sealed record DirectJunctionEntry83(ulong EntrySequence,uint Junction,float SavedDcc,
        int Direction,bool Exiting,uint Track,uint Point=0,int Phase=0,
        ulong IssuedAfter=0,bool Ready=false,double? TrackDeadline=null,bool TrackWait=false);

    private void BeginDirectJunctionEntry83(DirectDriverDomain83 domain,
        NativeTrackGraphContext.Junction junction,ulong entrySequence)
    {
        var world=NativeServiceWorld!;var graph=world.SourceTrackGraph!;
        if((domain.ClearingJunctions83 is null&&!DirectIndustryTrainScope92(domain))||
            !world.DirectDriverJunctionIsInFront83(domain.Manager,junction.Identity,200f))return;
        if(domain.Permits.Any(id=>graph.TryPermit(id,out var p)&&p.State!=2&&ReferenceEquals(p.ObjectRecord,junction.Record)))
        {RecordDirectCrossedJunctions83(domain);return;} // IsStillInJunction.
        var state=world.ResolveNativePriorityManager(domain.Manager).ManagerGraph.State;
        float dcc=state.Reverser==0?-state.Demand:state.Reverser==2?state.Demand:0;
        StopDirectDriverForPermit83(domain.Manager); // mode4, then DCC0, before requests.
        int relative=world.GetNativeJunctionDirectionToTrain(junction.Identity,domain.Manager);
        if(relative is < -1 or >2){PostDirectJunctionEntryFailure83(domain);return;}
        int direction=relative==-1?junction.Control.Direction:relative;
        bool exiting=relative!=-1;int outgoing=exiting?-1:direction;
        ulong after=NativePostedRouter!.Sequence;
        var requested=graph.RequestJunctionTrack(junction,domain.Manager,outgoing);
        if(requested is null){PostDirectJunctionEntryFailure83(domain);return;}
        var existing=domain.Permits.Select(id=>graph.TryPermit(id,out var p)?p:null)
            .FirstOrDefault(p=>p is{State:not 2}&&ReferenceEquals(p.ObjectRecord,requested.ObjectRecord)&&p.Permissions==requested.Permissions);
        if(existing is not null)graph.Permits.Release(requested);
        var permit=existing??requested;
        var child=new DirectJunctionEntry83(entrySequence,junction.Identity,dcc,direction,exiting,
            permit.Identity,IssuedAfter:after,Ready:existing?.State==1,
            TrackDeadline:existing?.State==1?null:LastAuthoritativeSubmittedClock+10,TrackWait:existing?.State!=1);
        domain.JunctionEntries83.Add(child);
        AdvanceDirectJunctionEntry83(domain,entrySequence);
    }

    private void AdvanceDirectJunctionEntry83(DirectDriverDomain83 domain,ulong entrySequence)
    {
        var world=NativeServiceWorld!;var graph=world.SourceTrackGraph!;
        int index=domain.JunctionEntries83.FindIndex(c=>c.EntrySequence==entrySequence);
        if(index<0)return;
        var child=domain.JunctionEntries83[index];
        if(!graph.TryJunction(child.Junction,out var junction))
            throw new InvalidDataException("Junction-entry child lost its canonical point.");
        if(!child.Ready)return;
        uint waiting=child.Phase==0?child.Track:child.Point;
        if(!graph.TryPermit(waiting,out var grant)||grant.State!=1)
        {domain.JunctionEntries83[index]=child with{Ready=false};return;}
        if(child.Phase==0)
        {
            if(child.TrackWait)ClearDirectJunctionEntryTrackTimers83(domain);
            ulong after=NativePostedRouter!.Sequence;
            var requested=graph.RequestJunction(junction,domain.Manager,child.Direction);
            if(requested is null){FailDirectJunctionEntry83(domain,child);return;}
            // Original MatchExistingJunctionPermit compares the object alone.
            var existing=domain.Permits.Select(id=>graph.TryPermit(id,out var p)?p:null)
                .FirstOrDefault(p=>p is{State:not 2}&&ReferenceEquals(p.ObjectRecord,junction.Record));
            if(existing is not null)graph.Permits.Release(requested);
            child=child with{Point=(existing??requested).Identity,Phase=1,IssuedAfter=after,
                Ready=existing?.State==1,TrackDeadline=null};
            domain.JunctionEntries83[index]=child;
            if(!child.Ready)return;
        }
        if(!graph.TryPermit(child.Point,out var point)||point.State!=1)return;
        if(!junction.Control.SetDirection(child.Direction))
        {FailDirectJunctionEntry83(domain,child);return;}
        if(!domain.Permits.Contains(child.Track))domain.Permits.Add(child.Track);
        // RecordJunctionPermit ignores a second recorded wrapper for the same
        // point, including when another spawned child completed first.
        var recorded=domain.Permits.Select(id=>graph.TryPermit(id,out var p)?p:null)
            .FirstOrDefault(p=>p is{State:not 2}&&ReferenceEquals(p.ObjectRecord,junction.Record));
        if(recorded is null)domain.Permits.Add(child.Point);
        domain.JunctionEntries83.RemoveAt(index);
        if(recorded is not null&&recorded.Identity!=child.Point)
            ReleaseUnreferencedDirectDriverPermits88(domain,new[]{child.Point});
        // CommandNavigateJunction restores only a larger saved demand, then
        // AIJunctionEnter restores the exact signed value unconditionally.
        // DCC restoration precedes mode2, matching source0103..0122.
        bool previous=inProcessDriverInternalControl83;inProcessDriverInternalControl83=true;
        try
        {
            var state=world.ResolveNativePriorityManager(domain.Manager).ManagerGraph.State;
            float current=state.Reverser==0?-state.Demand:state.Reverser==2?state.Demand:0;
            if(child.SavedDcc>current)world.DirectDriverDccOnly83(domain.Manager,child.SavedDcc);
            world.DirectDriverDccOnly83(domain.Manager,child.SavedDcc);
            world.DirectDriverControl83(domain.Manager,NativeTrainControl.Autopilot);
        }
        finally{inProcessDriverInternalControl83=previous;}
        RecordDirectCrossedJunctions83(domain);
    }

    private void RecordDirectCrossedJunctions83(DirectDriverDomain83 domain)
    {
        var graph=NativeServiceWorld!.SourceTrackGraph!;
        foreach(uint id in domain.Permits)
            if(graph.TryPermit(id,out var p)&&p.State==1&&
                graph.Junctions.SingleOrDefault(j=>ReferenceEquals(j.Record,p.ObjectRecord))is{}point)
                if(!domain.CrossedJunctionPermits83.Contains(id))domain.CrossedJunctionPermits83.Add(id);
    }

    private void TickDirectJunctionEntries83(DirectDriverDomain83 domain)
    {
        // Closing the parent AITrainScope calls EndAITrainStuck only; it does
        // not cancel a spawned child. Domain abort/retirement owns its refs.
        if(domain.JunctionEntries83.Any(c=>c.Phase==0&&c.TrackDeadline is{}deadline&&LastAuthoritativeSubmittedClock>=deadline))
            // The source timer namespace is shared by every Train coroutine:
            // one Timeout message wakes all current GetJunctionTrackPermit waits.
            foreach(var child in domain.JunctionEntries83.Where(c=>c.Phase==0).ToArray())
                FailDirectJunctionEntry83(domain,child);
    }

    private static void ClearDirectJunctionEntryTrackTimers83(DirectDriverDomain83 domain)
    {
        // GetJunctionTrackPermit1404..1413 clears this Train's whole named
        // timeout namespace on exit; another child's pending grant survives,
        // but its cancelled timeout must not later manufacture a failure.
        for(int i=0;i<domain.JunctionEntries83.Count;i++)
            if(domain.JunctionEntries83[i].Phase==0)
                domain.JunctionEntries83[i]=domain.JunctionEntries83[i] with{TrackDeadline=null};
    }

    private void ObserveDirectJunctionEntries83(DirectDriverDomain83 domain,NativeScriptRouter.Delivery delivery)
    {
        var m=delivery.Message;if(m.Destination!=domain.Manager)return;
        foreach(var child in domain.JunctionEntries83.ToArray())
        {
            if(delivery.Sequence<=child.IssuedAfter)continue;
            if(m.Major=="Schedule"&&m.Minor=="Abort")
            {FailDirectJunctionEntry83(domain,child);continue;}
            if(m.Major=="Permit"&&m.Minor=="Granted")
            {
                int index=domain.JunctionEntries83.FindIndex(c=>c.EntrySequence==child.EntrySequence);
                if(index>=0){domain.JunctionEntries83[index]=domain.JunctionEntries83[index] with{Ready=true};AdvanceDirectJunctionEntry83(domain,child.EntrySequence);}
            }
            else if(m.Major=="Train"&&m.Minor=="ReachedTarget"&&m.Source==domain.Manager||
                    child.Phase==0&&m.Major=="Junction"&&m.Minor=="InnerEnter"&&m.Source==child.Junction)
                StopDirectDriverForPermit83(domain.Manager);
        }
    }

    private void FailDirectJunctionEntry83(DirectDriverDomain83 domain,DirectJunctionEntry83 child)
    {
        if(child.Phase==0&&child.TrackWait)ClearDirectJunctionEntryTrackTimers83(domain);
        if(domain.JunctionEntries83.RemoveAll(c=>c.EntrySequence==child.EntrySequence)!=1)
            throw new InvalidDataException("Junction-entry child has duplicate/missing continuation identity.");
        ReleaseUnreferencedDirectDriverPermits88(domain,new[]{child.Track,child.Point});
        PostDirectJunctionEntryFailure83(domain);
    }

    private void PostDirectJunctionEntryFailure83(DirectDriverDomain83 domain)
    {
        if(!(NativePostedRouter??throw new InvalidOperationException("Junction-entry failure lost its actual router."))
            .Post(domain.Manager,domain.Manager,"Train","ThreadAITrainStoppedMovingFailed",0))
            throw new InvalidOperationException("The source junction-entry failure packet was refused.");
    }

    private static void ValidateSavedJunctionEntries83(DirectDriverDomainSaved83 saved,TrainSim world,
        NativeTrackGraphContext.State? candidate)
    {
        var children=saved.JunctionEntries83??[];var crossed=saved.CrossedJunctionPermits83??[];
        if(children.Length>4096||children.Select(c=>c.EntrySequence).Distinct().Count()!=children.Length||
            crossed.Distinct().Count()!=crossed.Length||crossed.Any(id=>id is 0 or uint.MaxValue)||
            children.Any(c=>c.EntrySequence==0||c.Junction is 0 or uint.MaxValue||!float.IsFinite(c.SavedDcc)||
                c.Direction is <0 or >2||c.Track is 0 or uint.MaxValue||c.Phase is <0 or >1||
                c.Phase==0&&(c.Point!=0||!c.TrackWait)||
                c.TrackDeadline is{}deadline&&(!double.IsFinite(deadline)||deadline<0)||
                c.Phase==1&&(c.Point is 0 or uint.MaxValue||c.TrackDeadline is not null)))
            throw new InvalidDataException("Saved junction-entry child has invalid source locals/phase.");
        // The outer save restore has only a detached application world here.
        // Its native graph is the validated candidate ledger, installed later.
        // Empty historical/active locals need no graph at all.
        var graph=world.SourceTrackGraph!;
        if(candidate is null&&(children.Length>0||crossed.Length>0)&&graph is null)
            throw new InvalidDataException("Saved junction-entry child has no source graph.");
        foreach(var child in children)
        {
            NativeJunctionScriptDefinition source;
            if(candidate is not null)
                source=candidate.Junctions?.SingleOrDefault(j=>j.Identity==child.Junction)?.Source
                    ??throw new InvalidDataException("Saved junction-entry child lost its candidate point.");
            else source=graph.TryJunction(child.Junction,out var point)?point.Source:
                throw new InvalidDataException("Saved junction-entry child lost its current point.");
            // Native geometry is installed after detached host preparation.
            // The candidate network already owns the fingerprinted source route.
            var route=candidate is not null?world.Network.AuthoredRoute:world.AuthoredGeometry?.Route.Source;
            if(route is null||!route.Knots.TryGetValue(source.Knot,out var knot))
                throw new InvalidDataException("Saved junction-entry child has no bound source knot.");
            uint handle=NativeJunctionPortMapping.Handle(knot.Handles,knot.Groups,child.Exiting?-1:child.Direction);
            if(handle==uint.MaxValue)throw new InvalidDataException("Saved child has no source outgoing port.");
            if(candidate is not null)
            {
                var line=candidate.Lines.SingleOrDefault(l=>l.Handles.Contains(handle));
                if(line is null||!line.Permits.Any(p=>p.Identity==child.Track&&p.Owner==saved.Manager)&&
                    !(saved.Permits.Contains(child.Track)&&candidate.ReleasedPermits.Any(p=>p.Identity==child.Track&&p.Owner==saved.Manager)))
                    throw new InvalidDataException("Saved child Track is foreign to its actual outgoing source line.");
                if(child.Phase==1&&candidate.Junctions?.Single(j=>j.Identity==child.Junction).Permits
                    .Any(p=>p.Identity==child.Point&&p.Owner==saved.Manager)!=true&&
                    !(saved.Permits.Contains(child.Point)&&candidate.ReleasedPermits.Any(p=>p.Identity==child.Point&&p.Owner==saved.Manager)))
                    throw new InvalidDataException("Saved child Point is foreign to its source JunctionBase.");
            }
            else
            {
                if(!graph.TryPermit(child.Track,out var track)||track.Owner!=saved.Manager||
                    !(track.State==2&&saved.Permits.Contains(child.Track))&&
                    !ReferenceEquals(track.ObjectRecord,graph.Lookup(handle).Record))
                    throw new InvalidDataException("Saved child Track is not its actual current source permit.");
                if(child.Phase==1&&(!graph.TryPermit(child.Point,out var permit)||permit.Owner!=saved.Manager||
                    !(permit.State==2&&saved.Permits.Contains(child.Point))&&
                    !ReferenceEquals(permit.ObjectRecord,graph.Junctions.Single(j=>j.Identity==child.Junction).Record)))
                    throw new InvalidDataException("Saved child Point is not its actual current source permit.");
            }
        }
        if(candidate is null)
        {
            foreach(uint id in crossed)
                if(!graph.TryPermit(id,out var permit)||permit.Owner!=saved.Manager||permit.State==0||permit.State!=2&&
                    !graph.Junctions.Any(j=>ReferenceEquals(j.Record,permit.ObjectRecord)))
                    throw new InvalidDataException("Saved crossed-point list has a foreign permit owner.");
        }
        else
        {
            foreach(uint id in crossed)
                if(!(candidate.Junctions?.Any(j=>j.Permits.Any(p=>p.Identity==id&&p.Owner==saved.Manager&&p.State==1))??false)&&
                    !candidate.ReleasedPermits.Any(p=>p.Identity==id&&p.Owner==saved.Manager&&p.State==2))
                    throw new InvalidDataException("Saved crossed-point list has a foreign candidate permit owner.");
        }
    }
}

public sealed partial class TrainSim
{
    // SetDCCThrottle alone: do not insert SetAutopilotMode before this source
    // call. Keep the same synchronous stores/PC-mirror admission as the
    // existing DirectDriverControl83, without changing mode or native target.
    internal void DirectDriverDccOnly83(uint manager,float dcc)
    {
        if(!float.IsFinite(dcc))throw new InvalidDataException("Source DCC input is not finite.");
        var owner=ResolveNativePriorityManager(manager);
        if(!TryApplyQuickDriveNativeControl(manager,new(){Dcc=dcc},out string reason))
            throw new InvalidOperationException(reason);
        var state=owner.ManagerGraph.State;
        state.Demand=dcc>=-.001f&&dcc<=.001f?0:MathF.Abs(dcc);
        state.Reverser=dcc<-.001f?0u:dcc<=.001f?1u:2u;state.Hold=0;
        if(owner.Clone is null)
        {
            var current=NativeDesktopControlInputs.Sample(owner.Train);
            var previous=state.DesktopInputs??current;
            state.DesktopInputs=previous with{DemandWord=current.DemandWord,Reverser=current.Reverser,DccWord=current.DccWord};
            if(state.Demand>0)owner.Train.Physics.StartupParkingBrake=false;
        }
    }
}
