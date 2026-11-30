namespace TrainzLab.Engine;

public sealed partial class GslHost
{
    private sealed record DirectDriverDomainSaved83(ulong Request,string Driver,uint Manager,string Target,
        bool Through,bool Planned,bool Issued,bool Reached,bool Completed,string? Error,
        CompiledAiStep83[] Steps,int Cursor,ulong IssuedAfter,uint[] Permits,string? CoupleVehicle,uint[] SourceVehicles,bool Coupled,bool? RequestedVehicleEnd=null,
        string? IndustryRoute=null,uint IndustryActor=0,uint IndustryLine=0,bool IndustryEntered=false,bool IndustryInner=false,bool IndustryStarted=false,float? IndustryAdvisory=null,bool TurnaroundStopping=false,
        uint JunctionReceiver=0,int? JunctionDirection=null,bool JunctionExiting=false,
        double? CoupleTimerDeadline83=null,bool CoupleCreeping83=false,
        double? JunctionResumeAt83=null,uint[]? JunctionInner83=null,uint[]? ClearingJunctions83=null,float? ClearanceAdvisory83=null,
        double? StuckTickAt83=null,int StuckTicks83=0,DirectJunctionRecovery83? JunctionRecovery83=null,
        uint[]? ReversePermits83=null,double? ReversePermitDeadline83=null,bool RetryableScheduleFailure83=false,
        DirectJunctionEntry83[]? JunctionEntries83=null,uint[]? CrossedJunctionPermits83=null);
    private Dictionary<string,DirectDriverDomainSaved83> CaptureDirectDriverDomains83()
        =>inProcessDriverDomains83.ToDictionary(p=>p.Key,p=>new DirectDriverDomainSaved83(p.Value.Request,p.Value.Driver,p.Value.Manager,p.Value.Target,
            p.Value.Through,p.Value.Planned,p.Value.Issued,p.Value.Reached,p.Value.Completed,p.Value.Error,
            p.Value.Steps.ToArray(),p.Value.Cursor,p.Value.IssuedAfter,p.Value.Permits.ToArray(),p.Value.CoupleVehicle,p.Value.SourceVehicles.ToArray(),p.Value.Coupled,p.Value.RequestedVehicleEnd,
                p.Value.IndustryRoute,p.Value.IndustryActor,p.Value.IndustryLine,p.Value.IndustryEntered,p.Value.IndustryInner,p.Value.IndustryStarted,p.Value.IndustryAdvisory,p.Value.TurnaroundStopping,
                p.Value.JunctionReceiver,p.Value.JunctionDirection,p.Value.JunctionExiting,
                p.Value.CoupleTimerDeadline83,p.Value.CoupleCreeping83,p.Value.JunctionResumeAt83,p.Value.JunctionInner83.ToArray(),
                p.Value.ClearingJunctions83?.ToArray(),p.Value.ClearanceAdvisory83,p.Value.StuckTickAt83,p.Value.StuckTicks83,
                p.Value.JunctionRecovery83 is{}recovery?recovery with{Directions=recovery.Directions.ToArray(),Tracks=recovery.Tracks.ToArray()}:null,
                p.Value.ReversePermits83?.ToArray(),p.Value.ReversePermitDeadline83,p.Value.RetryableScheduleFailure83,
                p.Value.JunctionEntries83.ToArray(),p.Value.CrossedJunctionPermits83.ToArray()),StringComparer.Ordinal);
    private Dictionary<string,DirectDriverDomain83> PrepareDirectDriverDomains83(Dictionary<string,DirectDriverDomainSaved83> saved,ulong nextRequest)
    {
        if(saved is null||saved.Count>4096||saved.Values.Select(v=>v.Request).Distinct().Count()!=saved.Count)
            throw new InvalidDataException("Invalid direct native driver schedule registry.");
        var result=new Dictionary<string,DirectDriverDomain83>(StringComparer.Ordinal);
        var world=RequestRestoreWorld83();
        var candidate=ActiveInProcessRestoreContext83;
        var native=candidate?.Document.Native;
        var candidateGraph=native?.World.TrackGraph;
        var drivers=(_restoringPlayerDriverOwner78??DriversInProcess83).Drivers;
        foreach(var pair in saved)
        {
            var state=pair.Value;
            if(pair.Key!=state.Driver||state.Request==0||state.Request>nextRequest||state.Manager is 0 or uint.MaxValue||
               state.Target is null||state.Steps is null||state.Permits is null||state.SourceVehicles is null||state.Steps.Length>65536||
               state.Cursor<0||state.Cursor>state.Steps.Length||state.Issued&&(!state.Planned||state.Cursor>=state.Steps.Length)||
               state.Permits.Distinct().Count()!=state.Permits.Length||state.Permits.Any(id=>id is 0 or uint.MaxValue)||
               state.Planned&&state.Steps.Length==0||state.Completed&&state.Cursor!=state.Steps.Length||
               state.TurnaroundStopping&&(state.Cursor>=state.Steps.Length||state.Steps[state.Cursor].Method!="DriverTurnAround")||
               (state.JunctionReceiver==0)!=(state.JunctionDirection is null)||state.JunctionDirection is <0 or >2||state.JunctionExiting&&state.JunctionDirection is null||
               state.SourceVehicles.Any(id=>id is 0 or uint.MaxValue)||state.SourceVehicles.Distinct().Count()!=state.SourceVehicles.Length||
               state.CoupleTimerDeadline83 is{}deadline&&(!double.IsFinite(deadline)||deadline<0&&deadline!=-1)||
               state.CoupleCreeping83&&state.CoupleVehicle is null||
               state.JunctionResumeAt83 is{}resume&&(!double.IsFinite(resume)||resume<0)||
               state.StuckTickAt83 is{}tick&&(!double.IsFinite(tick)||tick<0)||state.StuckTicks83 is<0 or>4||
               state.ReversePermitDeadline83 is{}reverseDeadline&&(!double.IsFinite(reverseDeadline)||reverseDeadline<0)||
               state.ReversePermits83 is{}reversePermits&&(!state.TurnaroundStopping||reversePermits.Any(id=>!state.Permits.Contains(id))||
                   (reversePermits.Length>0)!=(state.ReversePermitDeadline83 is not null))||
               state.ReversePermits83 is null&&state.ReversePermitDeadline83 is not null||
               state.RetryableScheduleFailure83&&state.Error is null||
               (state.ClearingJunctions83 is null)!=(state.ClearanceAdvisory83 is null)||
               state.ClearanceAdvisory83 is{}advisory&&!float.IsFinite(advisory)||
               (state.JunctionInner83??[]).Concat(state.ClearingJunctions83??[]).Any(id=>id is 0 or uint.MaxValue)||
               state.Steps.Any(s=>s.Method is not("DriverTakeJunction" or "DriverVisitTrack" or "DriverTurnAround" or "DriverVisitTrackMark" or "DriverApproachVehicle" or "DriverVisitIndustry")))
                throw new InvalidDataException("Saved direct driver schedule has invalid source request/cursor/callback identities.");
            var driver=drivers.SingleOrDefault(d=>d.IdentityKey==pair.Key&&d.SourceVmOwned)
                ??throw new InvalidDataException("Saved native schedule has no source driver actor.");
            if(driver.VehicleKey is null||RequestRestoreCar83(driver.VehicleKey).Manager!=state.Manager)
                throw new InvalidDataException("Saved native driver schedule belongs to a different canonical manager.");
            // SourceVehicles is the initial event-acceptance set, so a real
            // later coupling may enlarge its manager. Preserve that subset and
            // its order, while refusing unrelated same-world car identities.
            if(state.SourceVehicles.Length==0||!state.SourceVehicles.Contains(RequestRestoreCar83(driver.VehicleKey).Car.NativeIdentity))
                throw new InvalidDataException("Saved source schedule event set excludes its actual driver car.");
            foreach(uint member in state.SourceVehicles)
            {
                string? key=candidate is null
                    ?world.NativeWorld?.MovementWorldOrder.SingleOrDefault(c=>c.NativeIdentity==member)?.SourceKey
                    :native?.Vehicles.SingleOrDefault(c=>c.NativeIdentity==member&&c.MotionBlockerWord==0)?.Id;
                if(key is null||RequestRestoreCar83(key).Manager!=state.Manager)
                    throw new InvalidDataException("Saved source schedule event member belongs to a different canonical manager.");
            }
            if(state.CoupleVehicle is{} vehicle)
            {
                if(state.Target!="vehicle:"+vehicle)throw new InvalidDataException("Saved coupling target identity differs from its source vehicle.");
                _=RequestRestoreCar83(vehicle);
            }
            else if(state.IndustryRoute is{} industryKey)
            {
                if(industryKey!=state.Target||state.IndustryActor is 0 or uint.MaxValue||state.IndustryLine is 0 or uint.MaxValue||
                   state.IndustryAdvisory is float limit&&!float.IsFinite(limit)||state.IndustryInner&&!state.IndustryEntered||
                   !state.IndustryStarted&&(state.IndustryEntered||state.IndustryInner||state.IndustryAdvisory is not null))
                    throw new InvalidDataException("Saved Industry navigation has an invalid source trigger/advisory phase.");
                var industrySource=candidate is null?world.IndustrySource83:
                    NativeIndustrySource83.Load(Path.Combine(candidate.Assets.AssetsDir,"maps",candidate.Assets.MapId));
                var portalSource=candidate is null?world.PortalSource83:
                    NativeIndustrySource83.LoadPortals(Path.Combine(candidate.Assets.AssetsDir,"maps",candidate.Assets.MapId));
                var source=(industrySource?.Industries??[]).Concat(portalSource?.Industries??[]).SingleOrDefault(i=>industryKey=="route:"+i.RecordOffset)
                    ??throw new InvalidDataException("Saved Industry target is not an original placed source.");
                string sourceKey=source.RecordOffset.ToString(System.Globalization.CultureInfo.InvariantCulture);
                if(candidate is not null)
                {
                    if(native is null||candidateGraph is null||!native.World.ObjectIdentities.TryGetValue(sourceKey,out uint actor)||actor!=state.IndustryActor||
                       candidateGraph.Lines.SingleOrDefault(l=>l.Identity==state.IndustryLine) is not{}line||
                       !line.Handles.Order().SequenceEqual(source.Handles.Order()))
                        throw new InvalidDataException("Saved Industry navigation lost its detached candidate map/owned-line identity.");
                }
                else if(world.MapObjectIdentities is not{} map||!map.TryEntry(sourceKey,out var entry)||entry.NativeId!=state.IndustryActor||
                        world.SourceTrackGraph is not{} ownedGraph||!ownedGraph.TryLine(state.IndustryLine,out var ownedLine)||
                        !ownedLine.Definition.Items.Select(i=>i.Source.Handle).Order().SequenceEqual(source.Handles.Order()))
                        throw new InvalidDataException("Saved Industry navigation lost its current map/owned-line identity.");
            }
            else if(candidate is not null)
            {
                if(!DetachedTrackmarkSource23.IsDeclared(state.Target,InProcessRegistry83?.Objects,
                    candidate.Assets.AuthoredSession,candidate.Assets.AuthoredObjects)||
                   native?.World.ObjectIdentities.ContainsKey(state.Target.StartsWith("route:",StringComparison.Ordinal)?state.Target[6..]:state.Target)!=true)
                    throw new InvalidDataException("Saved native target has no original detached candidate trackmark identity.");
            }
            else _=world.SourceTrackside(state.Target);
            foreach(uint point in(state.JunctionInner83??[]).Concat(state.ClearingJunctions83??[]))
                if(candidate is not null?candidateGraph?.Junctions?.Any(j=>j.Identity==point)!=true:world.SourceTrackGraph?.TryJunction(point,out _)!=true)
                    throw new InvalidDataException("Saved junction clearance references a foreign source point.");
            if(state.JunctionRecovery83 is{}recovery)
            {
                if(recovery.Directions is null||recovery.Tracks is null||recovery.Directions.Length!=recovery.Tracks.Length||
                   recovery.Directions.Length is not(1 or 3)||recovery.Directions.Any(d=>d is< -1 or>2)||
                   recovery.Directions.Distinct().Count()!=recovery.Directions.Length||recovery.PointDirection is< -1 or>2||
                   recovery.Selected< -1||recovery.Selected>=recovery.Tracks.Length||
                   (recovery.Selected<0)!=(recovery.Point==0)||state.StuckTickAt83 is null||
                   (candidate is not null?candidateGraph?.Junctions?.Any(j=>j.Identity==recovery.Junction)!=true:world.SourceTrackGraph?.TryJunction(recovery.Junction,out _)!=true)||
                   (recovery.Selected<0?recovery.Tracks: new[]{recovery.Tracks[recovery.Selected],recovery.Point})
                       .Where(id=>id!=0).Any(id=>!state.Permits.Contains(id)))
                    throw new InvalidDataException("Saved junction recovery lost its actual point/permit phase.");
            }
            ValidateSavedJunctionEntries83(state,world,candidateGraph);
            if((state.JunctionInner83??[]).Distinct().Count()!=(state.JunctionInner83??[]).Length||
               (state.ClearingJunctions83??[]).Distinct().Count()!=(state.ClearingJunctions83??[]).Length)
                throw new InvalidDataException("Saved junction clearance duplicates a source point.");
            foreach(var step in state.Steps)
            {
                bool ownsPoint=candidate is not null?candidateGraph?.Junctions?.Any(j=>j.Identity==step.Receiver)==true:
                    world.SourceTrackGraph?.TryJunction(step.Receiver,out _)==true;
                bool ownsLine=candidate is not null?candidateGraph?.Lines.Any(l=>l.Identity==step.Receiver)==true:
                    world.SourceTrackGraph?.TryLine(step.Receiver,out _)==true;
                if(step.Method=="DriverTakeJunction"&&(!ownsPoint||step.Direction is null or < -1 or >3)||
                   step.Method=="DriverVisitTrack"&&!ownsLine)
                    throw new InvalidDataException("Saved native schedule callback has a foreign graph receiver.");
            }
            if(state.JunctionReceiver!=0&&(candidate is not null?candidateGraph?.Junctions?.Any(j=>j.Identity==state.JunctionReceiver)!=true:
               world.SourceTrackGraph?.TryJunction(state.JunctionReceiver,out _)!=true))
                throw new InvalidDataException("Saved resolved junction phase has no actual candidate point owner.");
            if(candidate is not null)
            {
                var permits=(candidateGraph?.Lines.SelectMany(l=>l.Permits)??[])
                    .Concat(candidateGraph?.Junctions?.SelectMany(j=>j.Permits)??[])
                    .Concat(candidateGraph?.ReleasedPermits??[]).ToArray();
                if(state.Permits.Concat((state.JunctionEntries83??[]).SelectMany(c=>new[]{c.Track,c.Point})).Concat(state.CrossedJunctionPermits83??[])
                    .Where(id=>id!=0).Any(id=>!permits.Any(p=>p.Identity==id&&p.Owner==state.Manager))||
                   state.SourceVehicles.Any(id=>native?.Vehicles.Any(c=>c.NativeIdentity==id)!=true))
                    throw new InvalidDataException("Saved native schedule has a foreign candidate permit/member identity.");
            }
            result.Add(pair.Key,new(){Request=state.Request,Driver=state.Driver,Manager=state.Manager,Target=state.Target,
                Through=state.Through,Planned=state.Planned,Issued=state.Issued,Reached=state.Reached,Completed=state.Completed,Error=state.Error,
                Steps=state.Steps.ToArray(),Cursor=state.Cursor,IssuedAfter=state.IssuedAfter,Permits=state.Permits.ToList(),
                CoupleVehicle=state.CoupleVehicle,SourceVehicles=state.SourceVehicles.ToArray(),Coupled=state.Coupled,RequestedVehicleEnd=state.RequestedVehicleEnd,
                IndustryRoute=state.IndustryRoute,IndustryActor=state.IndustryActor,IndustryLine=state.IndustryLine,IndustryEntered=state.IndustryEntered,
                IndustryInner=state.IndustryInner,IndustryStarted=state.IndustryStarted,IndustryAdvisory=state.IndustryAdvisory,TurnaroundStopping=state.TurnaroundStopping,
                JunctionReceiver=state.JunctionReceiver,JunctionDirection=state.JunctionDirection,JunctionExiting=state.JunctionExiting,
                CoupleTimerDeadline83=state.CoupleTimerDeadline83,CoupleCreeping83=state.CoupleCreeping83,
                JunctionResumeAt83=state.JunctionResumeAt83,JunctionInner83=(state.JunctionInner83??[]).ToHashSet(),
                ClearingJunctions83=state.ClearingJunctions83?.ToList(),ClearanceAdvisory83=state.ClearanceAdvisory83,
                StuckTickAt83=state.StuckTickAt83,StuckTicks83=state.StuckTicks83,
                JunctionRecovery83=state.JunctionRecovery83 is{}phase?phase with{Directions=phase.Directions.ToArray(),Tracks=phase.Tracks.ToArray()}:null,
                ReversePermits83=state.ReversePermits83?.ToArray(),ReversePermitDeadline83=state.ReversePermitDeadline83,
                RetryableScheduleFailure83=state.RetryableScheduleFailure83,
                JunctionEntries83=(state.JunctionEntries83??[]).ToList(),CrossedJunctionPermits83=(state.CrossedJunctionPermits83??[]).ToList()});
        }
        return result;
    }
}
