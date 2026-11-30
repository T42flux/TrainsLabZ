using System.Text.Json;
using System.Text.Json.Nodes;
using OpenTK.Mathematics;
using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.EditorIntegration;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine;

public sealed record NativeProjectedJunction93(NativeJunctionActor93 Actor,uint Knot,int Vertex,string ActorKey,int PlacementIndex);

/// <summary>Current offset/record/placement joins, independent original provenance
/// and effective JSON. This never assigns ScriptObject/permission identities.</summary>
public sealed class NativeJunctionProjection93
{
    public IReadOnlyList<SceneryPlacementData> Placements {get;}
    public IReadOnlyList<NativeProjectedJunction93> Current {get;}
    public IReadOnlyDictionary<int,NativeJunctionVisualDefinition89> Visuals {get;}
    public byte[] SceneryJson {get;}
    public byte[] AttachmentsJson {get;}
    public byte[] TracksideJson {get;}
    public IReadOnlyDictionary<string,string> EffectiveHashes {get;}
    public NativeJunctionProjection93(NativeEditedSnapshot93 snapshot,NativeTopologyGraph93 graph,SceneAssets original,NativeRuntimeJunctionResource93? resource,byte[] originalScenery,byte[] originalAttachments,byte[] originalTrackside)
    {
        var scenery=JsonNode.Parse(originalScenery)!.AsObject();var attachments=JsonNode.Parse(originalAttachments)!.AsObject();var scripts=JsonNode.Parse(originalTrackside)!.AsObject();
        var oldRecords=scenery["records"]!.AsArray();var currentRecords=new SurveyorNativeRecords(snapshot.Member("route/mapfile.obs"),0,9).Records.ToDictionary(r=>r.Id);
        var oldRows=oldRecords.ToDictionary(r=>r!["recordOffset"]!.GetValue<int>(),r=>r!.AsObject());var rows=new JsonArray();var instances=new JsonArray();var scriptRows=scripts["objects"]!.AsArray();var placements=original.Placements.ToList();var projected=new List<NativeProjectedJunction93>();var visuals=new Dictionary<int,NativeJunctionVisualDefinition89>();
        foreach(var old in oldRecords)
        {
            var row=old!.DeepClone().AsObject();uint id=row["recordId"]!.GetValue<uint>();if(!currentRecords.TryGetValue(id,out var record))continue;
            row["recordOffset"]=record.Offset+4;rows.Add(row);
        }
        foreach(var old in attachments["instances"]!.AsArray())
        {
            int offset=old!["recordOffset"]!.GetValue<int>();if(!oldRows.TryGetValue(offset,out var source))throw new InvalidDataException("Original attachment has no actual native source record join.");uint id=source["recordId"]!.GetValue<uint>();
            if(!currentRecords.TryGetValue(id,out var record))continue;var row=old.DeepClone().AsObject();row["recordOffset"]=record.Offset+4;instances.Add(row);
        }
        foreach(var actor in snapshot.RouteJunctions.Actors.Concat(snapshot.SessionJunctions.Actors).Where(a=>!a.Original && a.HasPrimaryWindow))
        {
            if(resource is null||actor.Asset!=resource.Key||!graph.Source.Source!.Links.ContainsKey(actor.Handle))throw new InvalidDataException("Added runtime MOJunction is outside actual current graph/resource.");
            var lengths=graph.Source.NativeCurves[actor.Handle].TraversalLength;
            // A positive factory coordinate traverses the exact span length
            // from its facing end. Facing selects the physical endpoint.
            if (actor.DistanceBits != 0 && actor.DistanceBits != BitConverter.SingleToUInt32Bits(lengths))
                throw new InvalidDataException("Added runtime junction distance differs from the authored endpoint length.");
            // Actual NativeJunctionDisplay saved-coordinate endpoint law: the
            // attached endpoint is decoded from native arc/direction, never XYZ.
            if(!NativeJunctionDisplay.TryResolveKnot(graph.Source.Source,actor.Handle,BitConverter.UInt32BitsToSingle(actor.DistanceBits),actor.Forward,lengths,out uint knot))throw new InvalidDataException("Added runtime junction coordinate has no exact native endpoint.");
            if (actor.DistanceBits != 0 && graph.Source.Source.Knots[knot].Handles.Count(handle => handle != uint.MaxValue) < 3)
                throw new InvalidDataException("Added runtime junction endpoint has no turnout.");
            if(!graph.KnotVertices.TryGetValue(knot,out int vertex))throw new InvalidDataException("Added native junction has no current fitted vertex owner.");
            string bank=actor.Session?"session":"route";string key="route:native-junction:"+bank+":"+actor.Id;int placement=placements.Count;var p=actor.Position;var pos=new Vector3((float)(p.SectorX*720d+p.X),p.Z,-(float)(p.SectorY*720d+p.Y));float yaw=BitConverter.UInt32BitsToSingle(actor.YawBits);
            placements.Add(new(){MeshId=resource.ModeMeshIds[0],Position=pos,YawDeg=MathHelper.RadiansToDegrees(yaw),Scale=1,Name="native-junction:"+bank+":"+actor.Id,SourceAttached=true});
            string wire=$"{unchecked((int)actor.Asset.PackedUser)}:{actor.Asset.Content}";
            rows.Add(new JsonObject{["bank"]=bank,["recordOffset"]=actor.TagOffset,["recordId"]=actor.Id,["tag"]="bOnj",["kuid"]=wire,["placementIndices"]=new JsonArray(JsonValue.Create(placement))});
            instances.Add(new JsonObject{["bank"]=bank,["recordOffset"]=actor.TagOffset,["tag"]="bOnj",["kuid"]=wire,["position"]=new JsonArray(JsonValue.Create((double)p.SectorX*720+p.X),JsonValue.Create((double)p.Z),JsonValue.Create(-((double)p.SectorY*720+p.Y))),["resolvedPosition"]=new JsonArray(JsonValue.Create(pos.X),JsonValue.Create(pos.Y),JsonValue.Create(pos.Z)),["resolvedHandle"]=actor.Handle,["resolvedDistance"]=BitConverter.UInt32BitsToSingle(actor.DistanceBits),["resolvedForward"]=actor.Forward,["placementIndices"]=new JsonArray(JsonValue.Create(placement))});
            projected.Add(new(actor,knot,vertex,key,placement));visuals.Add(placement,new(actor.Id,placement,actor.Handle,BitConverter.UInt32BitsToSingle(actor.DistanceBits),actor.Forward,resource.ModeMeshIds.ToArray()));
        }
        // Physical topology rows are separate from primary lever rows: a branch
        // knot without a bOnj remains topology-only, never an invented lever.
        var nodeTemplate=scriptRows.FirstOrDefault(r=>r!["kind"]!.GetValue<string>()=="junction")?.DeepClone().AsObject();
        var leverTemplate=scriptRows.FirstOrDefault(r=>r!["kind"]!.GetValue<string>()=="junction_lever"&&r["asset"]?["kuid"]?.GetValue<string>()=="-1:100553")?.DeepClone().AsObject();
        if(projected.Count>0&&(nodeTemplate is null||leverTemplate is null))throw new InvalidDataException("Current original default-junction script metadata lacks its actual typed node/lever templates.");
        foreach(var old in scriptRows.Where(r=>r!["kind"]!.GetValue<string>()=="junction").ToArray())scriptRows.Remove(old);
        foreach(var node in graph.KnotVertices.Where(n=>graph.Source.Source!.Knots[n.Key].Handles.Count(h=>h!=uint.MaxValue)>=3))
        {
            var p=graph.Track.Vertex(node.Value);var incident=Enumerable.Range(0,graph.Track.EdgeCount).Where(e=>graph.NativeVertexOwners[(int)graph.Track.Edges[e*2]]==node.Key||graph.NativeVertexOwners[(int)graph.Track.Edges[e*2+1]]==node.Key).ToArray();
            var row=nodeTemplate?.DeepClone().AsObject()??throw new InvalidDataException("Actual JunctionBase script template is absent.");
            row["id"]="junction:knot:"+node.Key;row["world_pos"]=new JsonArray(JsonValue.Create(p.X),JsonValue.Create(p.Y),JsonValue.Create(p.Z));row["host"]=new JsonObject{["knot"]=node.Key,["junction_node"]=node.Value,["incident_edges"]=new JsonArray(incident.Select(i=>(JsonNode?)JsonValue.Create(i)).ToArray())};scriptRows.Add(row);
        }
        foreach(var junction in projected)
        {var a=junction.Actor;var p=a.Position;var row=leverTemplate!.DeepClone().AsObject();row["id"]=junction.ActorKey[6..];row["world_pos"]=new JsonArray(JsonValue.Create((float)(p.SectorX*720d+p.X)),JsonValue.Create(p.Z),JsonValue.Create(-(float)(p.SectorY*720d+p.Y)));row["host"]=new JsonObject{["knot"]=junction.Knot,["junction_node"]=junction.Vertex,["source_handle"]=a.Handle,["source_distance"]=BitConverter.UInt32BitsToSingle(a.DistanceBits),["facing"]=a.Forward?1:-1};scriptRows.Add(row);}
        scenery["records"]=rows;attachments["instances"]=instances;
        SceneryJson=JsonSerializer.SerializeToUtf8Bytes(scenery);AttachmentsJson=JsonSerializer.SerializeToUtf8Bytes(attachments);TracksideJson=JsonSerializer.SerializeToUtf8Bytes(scripts);
        EffectiveHashes=new Dictionary<string,string>{{"source_scenery.json",NativeEditedSnapshot93.Hash(SceneryJson)},{"source_attachments.json",NativeEditedSnapshot93.Hash(AttachmentsJson)},{"trackside_scripts.json",NativeEditedSnapshot93.Hash(TracksideJson)}};
        Current=projected.AsReadOnly();Placements=placements.AsReadOnly();Visuals=visuals;
    }
}
