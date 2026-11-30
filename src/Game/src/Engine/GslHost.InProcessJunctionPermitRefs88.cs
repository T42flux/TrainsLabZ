namespace TrainzLab.Engine;

public sealed partial class GslHost
{
    private void ReleaseDirectJunctionExitReference88(DirectDriverDomain83 domain,
        NativeTrackGraphContext.Junction junction)
    {
        var graph=NativeServiceWorld!.SourceTrackGraph!;
        _=ValidateDirectDriverPermits83(domain);
        // Train.PermitReleaser owns static17's POINT order, not the mixed
        // Track/Point storage used by this adapter. A released crossed alias
        // still identifies a point wrapper whose GetObject now returns null.
        var points=new List<uint>();
        foreach(uint id in domain.Permits)
        {
            if(!graph.TryPermit(id,out var permit))throw new InvalidDataException("Recorded permit wrapper is absent.");
            if(permit.State==2)
            {
                if(!domain.CrossedJunctionPermits83.Contains(id))
                    throw new InvalidDataException("Released mixed permit wrapper lost its original Track/Point kind: "+id);
                points.Add(id);
            }
            else if(graph.Junctions.Any(j=>ReferenceEquals(j.Record,permit.ObjectRecord)))points.Add(id);
        }
        bool Matches(uint id)=>graph.TryPermit(id,out var permit)&&ReferenceEquals(permit.ObjectRecord,junction.Record);
        if(!points.Any(Matches))return;
        bool orderedHead=Matches(points[0]);
        // The source head branch removes one reference; its out-of-order
        // range loop rechecks the same index and removes all matching refs.
        uint[] removed=orderedHead?[points[0]]:points.Where(Matches).ToArray();
        foreach(uint id in removed)domain.Permits.Remove(id);
        var dropped=removed.ToList();
        // A non-null empty initial snapshot is still an executing CCJ scope.
        // Returning from CCJ does NOT itself discard static23's strong refs.
        if(orderedHead&&domain.ClearingJunctions83 is null)
        {dropped.AddRange(domain.CrossedJunctionPermits83);domain.CrossedJunctionPermits83.Clear();}
        ReleaseUnreferencedDirectDriverPermits88(domain,dropped);
    }

    private void ReleaseUnreferencedDirectDriverPermits88(DirectDriverDomain83 domain,IEnumerable<uint> dropped)
    {
        var graph=NativeServiceWorld!.SourceTrackGraph!;
        var retained=DirectDriverPermitIds83(domain).ToHashSet();
        foreach(uint id in dropped.Where(id=>id!=0).Distinct())
        {
            if(retained.Contains(id))continue;
            if(!graph.TryPermit(id,out var permit)||permit.Owner!=domain.Manager||permit.State is <0 or >2||
               permit.State!=2&&(permit.ObjectRecord is not{}record||!record.Permits.Contains(permit)||
                   !graph.Lines.Any(l=>ReferenceEquals(l.Record,record))&&!graph.Junctions.Any(j=>ReferenceEquals(j.Record,record))))
                throw new InvalidDataException("Dropped source permit reference has a foreign owner/record: "+id);
            if(permit.State!=2)graph.Permits.Release(permit);
            if(permit.State!=2)throw new InvalidOperationException("The source context refused a final permit-reference release.");
        }
    }
}
