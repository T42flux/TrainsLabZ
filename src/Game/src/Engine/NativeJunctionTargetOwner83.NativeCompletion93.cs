namespace TrainzLab.Engine;

public sealed partial class NativeJunctionTargetOwner83
{
    private void BuildNativePrimarySources93(NativeEditedSnapshot93 snapshot,NativeJunctionProjection93 projection)
    {
        var added=projection.Current.ToDictionary(p=>p.ActorKey,StringComparer.Ordinal);
        foreach(var junction in graph.Junctions)
        {
            var definition=junction.Source;if(definition.TopologyOnly922)continue;
            var lever=definition.Lever??throw new InvalidDataException("Actual native primary junction lacks its exact lever source.");
            NativeJunctionActor93 actor;
            if(added.TryGetValue(definition.CanonicalKey,out var projected))actor=projected.Actor;
            else actor=snapshot.RouteJunctions.Actors.SingleOrDefault(a=>a.Original&&a.Id==lever.RecordId)??throw new InvalidDataException("Original primary junction is not in the protected current native bank.");
            string kuid=$"{unchecked((int)actor.Asset.PackedUser)}:{actor.Asset.Content}";
            if(actor.TagOffset!=lever.RecordOffset||actor.Id!=lever.RecordId||kuid!=lever.Kuid||actor.Handle!=lever.Handle||actor.DistanceBits!=lever.DistanceWord||actor.Forward!=lever.Forward||!lever.ActorKeys.Contains(definition.CanonicalKey))throw new InvalidDataException("Effective native junction primary record/coordinate differs from allocated graph source.");
            var p=actor.Position;var pose=new NativeSpatialPosition(p.SectorX,p.SectorY,p.X,p.Y,p.Z);
            string id=definition.CanonicalKey[6..];
            if(!sources.TryAdd(id,new(junction,id,pose)))throw new InvalidDataException("Effective native junction primary key is duplicated.");
        }
        foreach(var source in sources.Values)if(identities.TryFor(source.Id,out _))Bind(source);
    }
}
