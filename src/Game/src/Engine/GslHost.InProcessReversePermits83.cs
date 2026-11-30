namespace TrainzLab.Engine;

public sealed partial class GslHost
{
    private uint DirectJunctionTrackPermissions83(NativeTrackGraphContext.Junction junction,int direction)
    {
        var world=NativeServiceWorld!;var graph=world.SourceTrackGraph!;
        var knot=world.AuthoredGeometry!.Route.Source.Knots[junction.Source.Knot];
        uint handle=NativeJunctionPortMapping.Handle(knot.Handles,knot.Groups,direction);
        var item=graph.Lookup(handle).Definition.Items.Single(i=>i.Source.Handle==handle);
        return NativeJunctionPortMapping.TrackPermissions(junction.Source.Knot,item.Source.Start,item.Source.End,item.Direction);
    }

    private bool UpgradeDirectReversePermits83(DirectDriverDomain83 domain)
    {
        var world=NativeServiceWorld!;var graph=world.SourceTrackGraph!;
        if(domain.ReversePermits83 is null)
        {
            // CommandReverseTrain(false) -> TakePermitOnTrack(false). Preserve
            // existing grants and request the actual opposite per-car direction.
            // No clock, switch branch or grant is invented by this continuation.
            var pending=new List<uint>();
            foreach(var car in world.ResolveNativePriorityManager(domain.Manager).Members)
            {
                var source=world.DirectDriverVehiclePlacement83(car.SourceKey);
                var line=graph.Lookup(checked((uint)source.Coordinate.Edge));
                byte direction=line.Definition.Items.Single(i=>i.Source.Handle==(uint)source.Coordinate.Edge).Direction;
                bool forward=!world.DirectDriverDirectionRelative83(car);
                uint mask=forward==(direction==source.Direction)?0x80000001u:0x80000002u;
                var permit=graph.RequestLine(line,domain.Manager,mask);
                if(permit is null)continue;
                var existing=domain.Permits.Select(id=>graph.TryPermit(id,out var p)?p:null)
                    .FirstOrDefault(p=>p is{State:not 2}&&ReferenceEquals(p.ObjectRecord,permit.ObjectRecord)&&p.Permissions==permit.Permissions);
                if(existing is not null){graph.Permits.Release(permit);permit=existing;}
                else domain.Permits.Add(permit.Identity);
                if(permit.State!=1)pending.Add(permit.Identity);
            }
            domain.ReversePermits83=pending.ToArray();
            domain.ReversePermitDeadline83=pending.Count==0?null:LastAuthoritativeSubmittedClock+20;
        }
        if(domain.ReversePermits83.Any(id=>!graph.TryPermit(id,out var permit)||permit.State!=1))
        {
            if(LastAuthoritativeSubmittedClock>=domain.ReversePermitDeadline83)
            {
                domain.Error="Original CommandReverseTrain permit-upgrade pulse expired before all source grants.";
                domain.RetryableScheduleFailure83=true;
            }
            return false;
        }
        domain.ReversePermits83=null;domain.ReversePermitDeadline83=null;
        return true;
    }
}
