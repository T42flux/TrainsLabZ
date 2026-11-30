namespace TrainzLab.Engine;

public sealed partial class GslHost
{
    /// <summary>Read the source schedule stack's observable state from the
    /// executing typed command and its actual native permit. The shipped Train
    /// methods push states only during their corresponding blocking operations;
    /// merely having a nonempty/running driver queue never supplies a state.</summary>
    public int ReadInProcessDriverScheduleState83(uint managerIdentity)
    {
        var world=NativeServiceWorld??throw new InvalidOperationException("No actual source schedule world is bound.");
        _=world.ResolveNativePriorityManager(managerIdentity);
        var domains=inProcessDriverDomains83.Values.Where(d=>d.Manager==managerIdentity&&!d.Completed&&d.Error is null).ToArray();
        if(domains.Length>1)throw new InvalidDataException("One native manager cannot publish two current source schedule stack heads.");
        if(domains.Length==0||!domains[0].Planned)return 0;
        var domain=domains[0];if(domain.Cursor>=domain.Steps.Length)return 0;
        var graph=world.SourceTrackGraph??throw new InvalidOperationException("Source schedule state has no actual native graph.");
        var step=domain.Steps[domain.Cursor];
        if(domain.JunctionEntries83.LastOrDefault()is{}entry)return entry.Phase==0?2:1;
        if(domain.TurnaroundStopping)return 5;
        if(step.Method=="DriverApproachVehicle")return domain.Issued?6:0;
        if(step.Method=="DriverTakeJunction")
        {
            if(!graph.TryJunction(step.Receiver,out var junction))throw new InvalidDataException("Schedule stack junction owner was retired.");
            bool trackPending=false;
            foreach(uint id in domain.Permits)
                if(graph.TryPermit(id,out var permit)&&permit.State==0)
                {
                    if(ReferenceEquals(permit.ObjectRecord,junction.Record))return 1;
                    trackPending=true;
                }
            return trackPending?2:0;
        }
        if(step.Method=="DriverVisitTrack")
        {
            if(!graph.TryLine(step.Receiver,out var line))throw new InvalidDataException("Schedule stack track owner was retired.");
            return domain.Permits.Any(id=>graph.TryPermit(id,out var permit)&&permit.State==0&&ReferenceEquals(permit.ObjectRecord,line.Record))?4:0;
        }
        return 0;
    }
    /// <summary>The actual source scope argument, separately from localized UI
    /// text. No asset/display name is guessed from a key or manager ordinal.</summary>
    public (string Kind,string Key,uint Identity)? ReadInProcessDriverScheduleArgument83(uint managerIdentity)
    {
        int state=ReadInProcessDriverScheduleState83(managerIdentity);
        if(state is 0 or 5 or 7)return null;
        var domain=inProcessDriverDomains83.Values.Single(d=>d.Manager==managerIdentity&&!d.Completed&&d.Error is null);
        var step=domain.Steps[domain.Cursor];var world=NativeServiceWorld!;
        if(domain.JunctionEntries83.LastOrDefault()is{}entry)
        {
            if(!world.SourceTrackGraph!.TryJunction(entry.Junction,out var point))throw new InvalidDataException("Child scope argument junction was retired.");
            return ("Junction",point.Source.CanonicalKey,point.Identity);
        }
        if(state is 1 or 2)
        {
            if(!world.SourceTrackGraph!.TryJunction(step.Receiver,out var junction))throw new InvalidDataException("Scope argument junction was retired.");
            return ("Junction",junction.Source.CanonicalKey,junction.Identity);
        }
        if(state==4)return ("Track",step.Receiver.ToString(System.Globalization.CultureInfo.InvariantCulture),step.Receiver);
        if(state==6&&domain.CoupleVehicle is{} key&&world.TryCurrentQuickDriveVehicle(key,out var car,out _))return ("Vehicle",key,car.NativeIdentity);
        throw new InvalidDataException("Typed source scope has no actual current argument owner.");
    }

}
