namespace TrainzLab.Engine;

public sealed partial class GslHost
{
    private bool CompleteDirectJunctions83(DirectDriverDomain83 domain)
    {
        var world=NativeServiceWorld!;var graph=world.SourceTrackGraph!;
        var state=world.ResolveNativePriorityManager(domain.Manager).ManagerGraph.State;
        if(domain.ClearingJunctions83 is null)
        {
            // Original CommandCompleteJunctions snapshots recorded point
            // permits, drives at advisory10, and waits for real Leave or
            // InnerLeave packets. It must precede CommandReverseTrain's stop.
            var points=domain.Permits.Select(id=>graph.TryPermit(id,out var p)?p:null)
                .Where(p=>p is{State:not 2}).Select(p=>graph.Junctions.SingleOrDefault(j=>ReferenceEquals(j.Record,p!.ObjectRecord))?.Identity)
                .Where(id=>id is not null).Select(id=>id!.Value).Distinct().ToList();
            if(points.Count==0)return true;
            domain.ClearingJunctions83=points;domain.ClearanceAdvisory83=state.Advisory;
            RecordDirectCrossedJunctions83(domain);
            world.ClearDirectDriverTarget83(domain.Manager);state.Advisory=10;
            world.DirectDriverControl83(domain.Manager,NativeTrainControl.Autopilot);
        }
        if(domain.ClearingJunctions83.Count!=0)return false;
        StopDirectDriverForPermit83(domain.Manager);
        state.Advisory=domain.ClearanceAdvisory83!.Value;
        domain.ClearingJunctions83=null;domain.ClearanceAdvisory83=null;
        domain.JunctionInner83.Clear();return true;
    }

    private void ObserveDirectJunctionDrive83(NativeScriptRouter.Delivery delivery)
    {
        var message=delivery.Message;
        if(NativeServiceWorld is not{}world||world.SourceTrackGraph is not{}graph)return;
        foreach(var domain in inProcessDriverDomains83.Values)
        {
            if(domain.Completed||domain.Error is not null)continue;
            ObserveDirectJunctionEntries83(domain,delivery);
            if(message.Major=="Train"&&message.Minor=="ThreadAITrainStoppedMovingFailed"&&
                message.Source==domain.Manager&&message.Destination==domain.Manager&&domain.ClearingJunctions83 is not null)
            {
                StopDirectDriverForPermit83(domain.Manager);
                world.ResolveNativePriorityManager(domain.Manager).ManagerGraph.State.Advisory=domain.ClearanceAdvisory83!.Value;
                domain.ClearingJunctions83=null;domain.ClearanceAdvisory83=null;domain.JunctionInner83.Clear();
                domain.Error="Original CCJ junction-entry child returned false.";
                domain.RetryableScheduleFailure83=true;continue;
            }
            if(message.Major=="Permit"&&message.Minor=="Granted"&&message.Destination==domain.Manager&&
                domain.JunctionRecovery83 is{}recovery&&delivery.Sequence>recovery.IssuedAfter)
                domain.JunctionRecovery83=recovery with{Ready=true};
            if(message.Major=="Train"&&message.Minor=="StartedMoving"&&message.Source==domain.Manager)
            {domain.StuckTickAt83=null;domain.StuckTicks83=0;}
            if(message.Major=="Junction"&&message.Destination==domain.Manager&&graph.TryJunction(message.Source,out var junction))
            {
                if(message.Minor=="Enter")BeginDirectJunctionEntry83(domain,junction,delivery.Sequence);
                var held=domain.Permits.Where(id=>graph.TryPermit(id,out var p)&&ReferenceEquals(p.ObjectRecord,junction.Record)).ToArray();
                if(message.Minor is "Leave" or "InnerLeave")
                {
                    // Drop the source17 reference; a source23 crossed/local
                    // alias keeps the actual native request restricted.
                    ReleaseDirectJunctionExitReference88(domain,junction);
                    domain.JunctionInner83.Remove(junction.Identity);
                    domain.ClearingJunctions83?.Remove(junction.Identity);
                }
                else if(message.Minor=="InnerEnter")
                {
                    if(held.Length>0)domain.JunctionInner83.Add(junction.Identity);
                    // Train.Init registers this global handler independently
                    // of the CCJ outer-Enter child. It requests/records an ANY
                    // point permit even while that child awaits its Track.
                    else if(graph.RequestJunction(junction,domain.Manager)is{}p)domain.Permits.Add(p.Identity);
                }
                if(domain.Issued&&domain.Cursor<domain.Steps.Length&&domain.Steps[domain.Cursor].Method=="DriverTakeJunction"&&
                    domain.JunctionReceiver==message.Source&&message.Minor=="Enter"&&delivery.Sequence>domain.IssuedAfter)
                    domain.Reached=true;
            }
            if(!domain.Issued||domain.Cursor>=domain.Steps.Length||domain.Steps[domain.Cursor].Method!="DriverTakeJunction"||
                delivery.Sequence<=domain.IssuedAfter||message.Major!="Train"||message.Source!=domain.Manager)continue;
            if(message.Minor=="SlowingForTarget")domain.Reached=true;
            else if(message.Minor=="StoppedMoving")
            {
                var block=ReadDirectAutopilotBlockers83(domain.Manager);
                if(block.Junction==domain.JunctionReceiver)
                {
                    if(block.Train is{}blocking&&domain.CoupleVehicle is{}target&&world.TryCurrentQuickDriveVehicle(target,out var car,out _)&&world.NativeManagerIdentityOf(car)==blocking)
                    {
                        var state=world.ResolveNativePriorityManager(domain.Manager).ManagerGraph.State;
                        float demand=MathF.Sqrt(BitConverter.Int32BitsToSingle(1075000115)/state.Scale);
                        bool previous=inProcessDriverInternalControl83;inProcessDriverInternalControl83=true;
                        try{world.DirectDriverControl83(domain.Manager,NativeTrainControl.Script,demand);}
                        finally{inProcessDriverInternalControl83=previous;}
                    }
                    domain.Reached=true;
                }
                else if(block.Train is null)domain.JunctionResumeAt83=LastAuthoritativeSubmittedClock+.1;
                else
                {
                    domain.Error="Original DriveToJunction returned false for a blocking train before the requested junction.";
                    domain.RetryableScheduleFailure83=true;
                }
            }
        }
    }

    private (uint? Junction,uint? Train) ReadDirectAutopilotBlockers83(uint manager)
    {
        var world=NativeServiceWorld!;var block=world.ReadAutopilotStopObject83(manager);
        if(block.Kind=="none")return(null,null);
        if(block.Kind=="junction")return(block.Junction,null);
        uint? TrainOf(string? key)
        {
            if(key is null)return null;
            if(key.StartsWith("vehicle:",StringComparison.Ordinal))key=key[8..];
            if(!world.TryCurrentQuickDriveVehicle(key,out var car,out _))throw new InvalidDataException("Autopilot hint has no current physical car: "+key);
            return world.NativeManagerIdentityOf(car);
        }
        uint JunctionOf(string key)
        {
            string canonical=key.StartsWith("route:",StringComparison.Ordinal)?key:"route:"+key;
            if(!world.SourceTrackGraph!.TryJunction(canonical,out var junction))throw new InvalidDataException("Autopilot hint has no current JunctionBase: "+key);
            return junction.Identity;
        }
        if(block.Kind!="signal")return(null,(block.Flags&0x40000)!=0?TrainOf(block.Key):null);
        if(block.Policy!=0)return(null,null);
        // Original56592c/565a50 first read367bec's retained MapObject hint.
        // Junction fallback367884 reads the separately retained +464 owner.
        // Those exact source effects already live on the committed signal slot.
        var links=(compiledSignalRuntime83??throw new InvalidOperationException("Autopilot Signal hint owner is absent.")).AutopilotLinks83(block.Key!);
        uint? train=links.Kind=="vehicle"?TrainOf(links.Hint):null;
        uint? point=links.Kind=="junction"&&links.Hint is{}hint?JunctionOf(hint):links.Junction is{}key?JunctionOf(key):null;
        return(point,train);
    }
}
