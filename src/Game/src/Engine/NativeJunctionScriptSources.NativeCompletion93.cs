namespace TrainzLab.Engine;

public sealed partial class NativeJunctionScriptSources
{
    /// <summary>Preserve the original pin set; effective documents and native
    /// bank fingerprints are separate. Definitions still go through normal
    /// NativeTrackGraphContext allocation, never the native OBS record ID.</summary>
    public NativeJunctionScriptSources WithNativeCompletion93(NativeJunctionController controller,NativeEditedSnapshot93 snapshot,NativeJunctionProjection93 projection)
    {
        var definitions=new List<NativeJunctionScriptDefinition>();
        var additions=projection.Current.ToDictionary(p=>p.Knot);
        var route=snapshot.RouteJunctions.Actors.ToDictionary(a=>a.Id);
        foreach(var old in Definitions)
        {
            if(old.Knot==uint.MaxValue)
            {
                var detached=old.Lever??throw new InvalidDataException("Detached original junction has no native actor.");
                var actor=route.GetValueOrDefault(detached.RecordId)??throw new InvalidDataException("Detached original junction actor is absent.");
                definitions.Add(old with{Lever=detached with{RecordOffset=actor.TagOffset}});continue;
            }
            var node=controller.Records.SingleOrDefault(n=>n.Knot==old.Knot);
            if(node is null)
            {
                if(old.Lever is not null)throw new InvalidDataException("Current graph retired a protected original lever knot.");
                continue;
            }
            if(old.Lever is{}lever)
            {
                if(!route.TryGetValue(lever.RecordId,out var actor)||!actor.Original||actor.Handle!=lever.Handle||actor.DistanceBits!=lever.DistanceWord||actor.Forward!=lever.Forward)throw new InvalidDataException("Original junction source no longer has its own native primary actor.");
                if(additions.ContainsKey(old.Knot))throw new InvalidDataException("Added native junction duplicates an original primary MapObject owner.");
                definitions.Add(new(old.Knot,node.JunctionNode,old.CanonicalKey,"junction:"+node.JunctionNode,lever with{RecordOffset=actor.TagOffset}){TopologyOnly922=false});
            }
            else if(!additions.ContainsKey(old.Knot))definitions.Add(new(old.Knot,node.JunctionNode,old.CanonicalKey,"junction:"+node.JunctionNode,null){TopologyOnly922=true});
        }
        foreach(var row in projection.Current)
        {
            var node=controller.Records.SingleOrDefault(n=>n.Knot==row.Knot)??throw new InvalidDataException("Added lever has no actual current native junction controller.");
            if(node.JunctionNode!=row.Vertex)throw new InvalidDataException("Current native/fitted junction vertices disagree.");
            var a=row.Actor;string kuid=$"{unchecked((int)a.Asset.PackedUser)}:{a.Asset.Content}";
            var lever=new NativeJunctionLeverSource(a.Id,a.TagOffset,kuid,a.Handle,a.DistanceBits,a.Forward,new[]{row.ActorKey});
            definitions.Add(new(row.Knot,row.Vertex,row.ActorKey,"junction:"+node.JunctionNode,lever));
        }
        foreach(var node in controller.Records)
            if(!definitions.Any(d=>d.Knot==node.Knot))definitions.Add(new(node.Knot,node.JunctionNode,"junction:"+node.JunctionNode,"junction:"+node.JunctionNode,null){TopologyOnly922=true});
        if(definitions.Where(d=>d.Knot!=uint.MaxValue).GroupBy(d=>d.Knot).Any(g=>g.Count()!=1)||definitions.Select(d=>d.CanonicalKey).Distinct(StringComparer.Ordinal).Count()!=definitions.Count)throw new InvalidDataException("Current native junction graph has duplicate primary definitions.");
        return new(definitions,SourceHashes);
    }
}
