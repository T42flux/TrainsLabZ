using TrainzLab.Assets;

namespace TrainzLab.Engine;

public sealed partial class NativeJunctionScriptSources
{
    public static NativeJunctionScriptSources FromEditedDomains93(NativeRemainingScenePlan93 plan,NativeJunctionController controller,NativeMapNameSource names)
    {
        var vertices=new Dictionary<uint,int>();foreach(int vertex in controller.MappedVertices)
        {
            if(!controller.TryGetPointControl(vertex,out var point,out string reason)||!vertices.TryAdd(point.Knot,vertex))throw new InvalidDataException("Current native point source is unavailable/duplicated: "+reason);
        }
        var primary=new Dictionary<uint,NativeJunctionLeverSource>();var detached=new List<NativeJunctionScriptDefinition>();
        foreach(var actor in NativeJunctionBank93.OwnershipOrder98(plan.Source.Obs))
        {
            string fallback="route:native:"+(actor.Key.Member.StartsWith("session/",StringComparison.Ordinal)?"session:":"route:")+actor.Key.Id;
            var aliases=plan.Scenery.ActorAliases.Where(p=>p.Value==actor.Key).Select(p=>p.Key).Append(fallback).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();
            foreach(string alias in aliases)if(!names.TryActor(alias,out var name)||name.Identity!=actor.Key.Id||name.Family!=NativeMapNameFamily.Junction)throw new InvalidDataException("Current native junction lacks its actual bank-qualified name alias.");
            var coordinate=plan.Scenery.Actors[actor.Key].ResolvedCoordinate??actor.Coordinate??throw new InvalidDataException("Native bOnj lost its actual Trackside coordinate.");
            var lever=new NativeJunctionLeverSource(actor.Key.Id,actor.IdOffset+4,NativeDomainBytes93.Kuid(actor.Resource),unchecked((uint)coordinate.Edge),BitConverter.SingleToUInt32Bits(coordinate.Distance),coordinate.Flipped,aliases);
            if((plan.Scenery.StockJunctionMoves98?.Contains(actor.Key)==true && !actor.HasPrimaryWindow) ||
                coordinate.Edge<0||!controller.TryResolveLeverKnot((uint)coordinate.Edge,coordinate.Distance,coordinate.Flipped,out uint knot)||!vertices.ContainsKey(knot)||!primary.TryAdd(knot,lever))detached.Add(new(uint.MaxValue,-1,aliases[0],"",lever));
        }
        var definitions=new List<NativeJunctionScriptDefinition>();
        foreach(var node in controller.Records)
        {
            if(!vertices.TryGetValue(node.Knot,out int vertex)||vertex!=node.JunctionNode)throw new InvalidDataException("Current native junction knot and allocated fitted owner differ.");
            var lever=primary.GetValueOrDefault(node.Knot);string nodeKey="junction:"+vertex;definitions.Add(new(node.Knot,vertex,lever?.ActorKeys[0]??nodeKey,nodeKey,lever){TopologyOnly922=lever is null});
        }
        if(primary.Keys.Except(definitions.Select(d=>d.Knot)).Any())throw new InvalidDataException("Current native junction source omitted an actual primary.");
        definitions.AddRange(detached);return new(definitions,names.SourceHashes);
    }
}
