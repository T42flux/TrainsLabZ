using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using OpenTK.Mathematics;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

public readonly record struct UserRegistrationEdge53(int A,int B,double Length,bool Drivable);

/// <summary>Immutable effective graph snapshot, not a native/TLTR serializer.
/// Lengths come from the ACTUAL world network's smooth/native edge metric.</summary>
public sealed class UserRegistrationGraphData53
{
    public IReadOnlyList<Vector3> Vertices {get;}
    public IReadOnlyList<UserRegistrationEdge53> Edges {get;}
    public IReadOnlyList<int> Junctions {get;}
    public string Sha256 {get;}
    private UserRegistrationGraphData53(Vector3[] vertices,UserRegistrationEdge53[] edges,int[] junctions)
    {
        Vertices=Array.AsReadOnly(vertices);Edges=Array.AsReadOnly(edges);Junctions=Array.AsReadOnly(junctions);
        using var bytes=new MemoryStream();using(var w=new BinaryWriter(bytes,Encoding.UTF8,true))
        {w.Write("user-effective-registration-graph/53");w.Write(vertices.Length);foreach(var p in vertices){w.Write(p.X);w.Write(p.Y);w.Write(p.Z);}w.Write(edges.Length);foreach(var e in edges){w.Write(e.A);w.Write(e.B);w.Write(e.Length);w.Write(e.Drivable);}w.Write(junctions.Length);foreach(int j in junctions)w.Write(j);}
        Sha256=Convert.ToHexString(SHA256.HashData(bytes.ToArray())).ToLowerInvariant();
    }
    public static UserRegistrationGraphData53 CaptureActual(TrackData primary,TrackNetwork network)
    {
        if(primary.VertexCount>network.VertexCount||primary.EdgeCount>network.EdgeCount)throw new InvalidDataException("Current registration graph is not the actual world network domain.");
        for(int i=0;i<primary.EdgeCount;i++)
        {var e=network.Edge(i);if(e.A!=network.CanonicalTrackVertex(checked((int)primary.Edges[i*2]))||e.B!=network.CanonicalTrackVertex(checked((int)primary.Edges[i*2+1])))throw new InvalidDataException("Current primary registration edge identity differs from the world network.");}
        var vertices=Enumerable.Range(0,network.VertexCount).Select(network.Vertex).ToArray();
        if(vertices.Any(p=>!float.IsFinite(p.X)||!float.IsFinite(p.Y)||!float.IsFinite(p.Z)))throw new InvalidDataException("Nonfinite current registration vertex.");
        var edges=Enumerable.Range(0,network.EdgeCount).Select(i=>{var e=network.Edge(i);if(e.A<0||e.B<0||e.A>=vertices.Length||e.B>=vertices.Length||!float.IsFinite(e.Length)||e.Length<0)throw new InvalidDataException("Invalid actual registration edge/length.");return new UserRegistrationEdge53(e.A,e.B,e.Length,network.IsDrivable(i));}).ToArray();
        return new(vertices,edges,primary.Junctions.Select(j=>network.CanonicalTrackVertex(checked((int)j))).Distinct().ToArray());
    }
}

/// <summary>Explicit current-source authority passed BEFORE the host constructs
/// crossing owners. Raw package provenance and effective graph proof stay separate.</summary>
public sealed class UserTrackRegistrationInput53
{
    private readonly UserTrackSourceInput93? source;
    private readonly NativeTopologySceneConsumer93? topology;
    public NativeRuntimeConversion93? NativeCompletion93=>topology?.Conversion;
    private readonly TrackNetwork network;
    private readonly string mapDirectory;
    private readonly Dictionary<uint,IReadOnlyList<int>> nativeEdges;
    private readonly SceneAssets assets;
    internal SceneAssets Assets93=>assets;
    private NativeMapNameSource? originalNames93;
    private Dictionary<uint,JsonElement>? originalAttachments93;
    private Dictionary<int,HashSet<uint>>? legacyHandleEdges93;
    private TrackNetwork? legacySourceNetwork93;
    private NativeRailPoseMap? legacySourcePoses93;
    private Dictionary<(int Edge, long Fraction), NativeTrackCoordinate>? legacyPackedPoses97f11;
    private bool readLegacyPackedPoses97f11;
    public UserRegistrationGraphData53 Graph {get;}
    public string CurrentNativeTrkSha256=>topology?.Conversion.Composition.GraphSha256??source!.Proof.CurrentSha256;
    public string OriginalTrackBinSha256 {get;}
    public string EffectiveGraphProof53=>CurrentNativeTrkSha256+":"+Graph.Sha256;
    internal UserTrackRegistrationInput53(UserTrackSourceInput93 current,SceneAssets assets,TrainSim world)
        :this(assets,world)
    {current.RequireRegistrationWorld53(world);source=current;}
    internal UserTrackRegistrationInput53(NativeTopologySceneConsumer93 current,SceneAssets assets,TrainSim world)
        :this(assets,world)
    {current.RequireNetwork(world.Network);topology=current;}
    private UserTrackRegistrationInput53(SceneAssets assets,TrainSim world)
    {
        this.assets=assets;network=world.Network;mapDirectory=Path.GetFullPath(Path.Combine(assets.AssetsDir,"maps",assets.MapId));
        Graph=UserRegistrationGraphData53.CaptureActual(assets.Track,network);byte[] original=File.ReadAllBytes(Path.Combine(mapDirectory,"track.bin"));OriginalTrackBinSha256=Convert.ToHexString(SHA256.HashData(original)).ToLowerInvariant();
        using var bindings=System.Text.Json.JsonDocument.Parse(File.ReadAllBytes(Path.Combine(mapDirectory,"trackside_scripts.json")));
        if(bindings.RootElement.GetProperty("track_sha256").GetString()!=OriginalTrackBinSha256)throw new InvalidDataException("Original trackside registration provenance differs from original TLTR bytes.");
        nativeEdges=new();var index=new SourceLinkEdgeIndex88(assets);
        foreach(var h in assets.LinkHandles.Where(h=>h.Class=="rail"))
        {
            var edges=TrackNetwork.ResolveHandleSourceEdges(assets,h.Handle,out _,index);
            if(edges.Length==0||edges.Any(e=>e<0||e>=Graph.Edges.Count||!Graph.Edges[e].Drivable))throw new InvalidDataException("Current native crossing handle has no actual drivable registration edges.");
            nativeEdges.Add(h.Handle,Array.AsReadOnly(edges));
        }
    }
    public UserRegistrationGraphData53 RequireAtRegistry53(string actualMapDirectory,byte[] originalTrackBytes)
    {
        RequireForCrossings53(actualMapDirectory);
        if(Convert.ToHexString(SHA256.HashData(originalTrackBytes)).ToLowerInvariant()!=OriginalTrackBinSha256)throw new InvalidDataException("Raw original TLTR provenance changed; current graph cannot relabel it.");return Graph;
    }
    public void RequireForCrossings53(string actualMapDirectory)
    {if(!string.Equals(Path.GetFullPath(actualMapDirectory),mapDirectory,StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Current crossing graph belongs to another route context.");if(topology is not null)topology.RequireNetwork(network);else(source??throw new InvalidOperationException("Current registration has no typed source consumer.")).RequireRegistrationNetwork53(network);}
    public IReadOnlyList<int> CrossingEdges53(uint actualNativeHandle)
        =>nativeEdges.TryGetValue(actualNativeHandle,out var edges)?edges:throw new InvalidDataException("Crossing attachment has no exact current native-handle registration path.");
    internal (int Edge,double T,int? Facing,int? Node) RegistryCoordinate93(JsonElement row,InProcessRouteRegistry83.SourceGraph graph)
    {
        RequireForCrossings53(mapDirectory);var c=NativeCompletion93??throw new InvalidOperationException("Reindexed registration requires its concrete current native generation.");
        var host=row.GetProperty("host");string key="route:"+row.GetProperty("id").GetString();string kind=row.GetProperty("kind").GetString()!;
        if(assets.NativeRemainingPlan93 is{}plan93&&plan93.Scenery.ActorAliases.TryGetValue(key,out var nativeKey93)&&plan93.Scenery.Actors.TryGetValue(nativeKey93,out var nativeOwner93)&&nativeOwner93.ResolvedCoordinate is{}currentCoordinate93&&currentCoordinate93.Edge>=0)
        {
            if(!NativeSourceSplineGeometry.TryRegistrationPose93(assets,network,currentCoordinate93,out var currentPose93))throw new InvalidDataException("Current native metadata alias has no actual source pose: "+key);
            float currentLength93=network.Edge(currentPose93.Edge).Length;if(currentLength93<=0)throw new InvalidDataException("Current native alias has no positive edge metric.");
            int? currentNode93=null;
            if(kind=="junction_lever"&&NativeJunctionDisplay.TryResolveKnot(c.Geometry.Source!,checked((uint)currentCoordinate93.Edge),currentCoordinate93.Distance,currentCoordinate93.Flipped,c.Geometry.NativeCurves[checked((uint)currentCoordinate93.Edge)].TraversalLength,out uint nativeKnot93)&&c.Rail.KnotVertices.TryGetValue(nativeKnot93,out int nativeVertex93))currentNode93=network.CanonicalTrackVertex(nativeVertex93);
            return(currentPose93.Edge,Math.Clamp((double)currentPose93.S/currentLength93,0,1),currentPose93.Dir,currentNode93);
        }
        originalNames93??=NativeMapNameSource.Load(mapDirectory);
        uint handle=0;float distance=0;bool forward=true,found=false;int? node=null;
        if(kind=="junction_lever")
        {
            var added=c.Junctions.Current.SingleOrDefault(a=>a.ActorKey==key);
            var actor=added?.Actor;
            if(actor is null&&originalNames93.TryActor(key,out var record)&&record.Family==NativeMapNameFamily.Junction)
                actor=c.Snapshot.RouteJunctions.Actors.SingleOrDefault(a=>a.Original&&a.Id==record.Identity);
            if(actor is not null)
            {
                handle=actor.Handle;distance=BitConverter.UInt32BitsToSingle(actor.DistanceBits);forward=actor.Forward;found=true;
                if(NativeJunctionDisplay.TryResolveKnot(c.Geometry.Source!,handle,distance,forward,c.Geometry.NativeCurves[handle].TraversalLength,out uint knot)&&c.Rail.KnotVertices.TryGetValue(knot,out int vertex))node=network.CanonicalTrackVertex(vertex);
            }
        }
        else if(originalNames93.TryActor(key,out var original)&&original.Family==NativeMapNameFamily.Trackside)
        {
            if(originalAttachments93 is null)
            {
                using var scenery=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(mapDirectory,"source_scenery.json")));using var attachments=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(mapDirectory,"source_attachments.json")));
                var ids=scenery.RootElement.GetProperty("records").EnumerateArray().ToDictionary(r=>r.GetProperty("recordOffset").GetInt32(),r=>r.GetProperty("recordId").GetUInt32());
                originalAttachments93=attachments.RootElement.GetProperty("instances").EnumerateArray().Where(r=>r.TryGetProperty("resolvedHandle",out _)).ToDictionary(r=>ids[r.GetProperty("recordOffset").GetInt32()],r=>r.Clone());
            }
            if(originalAttachments93.TryGetValue(original.Identity,out var attachment))
            {handle=attachment.GetProperty("resolvedHandle").GetUInt32();distance=attachment.GetProperty("resolvedDistance").GetSingle();forward=attachment.GetProperty("resolvedForward").GetBoolean();found=true;}
        }
        if(found)
        {
            if(!NativeSourceSplineGeometry.TryRegistrationPose93(assets,network,new(checked((int)handle),distance,forward),out var pose))throw new InvalidDataException("Registration native coordinate has no actual current source pose: "+key);
            float length=network.Edge(pose.Edge).Length;if(length<=0)throw new InvalidDataException("Registration native pose has no current edge metric.");
            return(pose.Edge,Math.Clamp((double)pose.S/length,0,1),pose.Dir,node);
        }
        // A legacy descriptor without a native coordinate retains its ORIGINAL
        // source-edge identity, then projects only onto those same native owners.
        // Never reinterpret the old edge number in the newly generated graph or
        // snap globally onto a newly placed neighbouring track.
        if(!host.TryGetProperty("edge",out var oldEdge))throw new InvalidDataException("Current registration lacks both native and original-edge authority: "+key);
        if(legacyHandleEdges93 is null)
        {
            legacyHandleEdges93=new();var track=c.Original.Track;var pairs=new Dictionary<(int,int),int>();for(int e=0;e<track.EdgeCount;e++){int a=(int)track.Edges[e*2],b=(int)track.Edges[e*2+1];pairs.Add((Math.Min(a,b),Math.Max(a,b)),e);}
            foreach(var link in c.Original.LinkHandles.Where(h=>h.Class=="rail"))
            {
                if(!c.Original.SourceLinkPaths.TryGetValue(link.Handle,out var path))continue;
                for(int i=1;i<path.Length;i++)if(pairs.TryGetValue((Math.Min(path[i-1],path[i]),Math.Max(path[i-1],path[i])),out int e))
                {if(!legacyHandleEdges93.TryGetValue(e,out var owners))legacyHandleEdges93.Add(e,owners=new());owners.Add(link.Handle);}
            }
        }
        int edge=oldEdge.GetInt32();double t=host.TryGetProperty("t",out var at)?at.GetDouble():.5;
        if(edge<0||edge>=c.Original.Track.EdgeCount||!double.IsFinite(t)||t<0||t>1||!legacyHandleEdges93.TryGetValue(edge,out var handles))throw new InvalidDataException("Original registration edge has no exact retained native owner: "+key);
        if(assets.NativeRemainingPlan93 is not null)
        {
            if (!readLegacyPackedPoses97f11)
            {
                legacyPackedPoses97f11 = OriginalRegistrationPoses97f11.Load(c.Original);
                readLegacyPackedPoses97f11 = true;
            }
            if (legacyPackedPoses97f11?.TryGetValue((edge, BitConverter.DoubleToInt64Bits(t)), out var baked) == true &&
                handles.Contains(checked((uint)baked.Edge)) &&
                NativeSourceSplineGeometry.TryRegistrationPose93(assets, network, baked, out var savedPose))
            {
                float length = network.Edge(savedPose.Edge).Length;
                return (savedPose.Edge, Math.Clamp((double)savedPose.S / length, 0, 1), null, node);
            }
            if(legacySourceNetwork93 is null)
            {
                // This is the installed original view, separate from the
                // typed edited graph. Its prepared data must still pass the
                // normal source, graph and per-payload validation.
                using var preparedOriginal = c.Original.MapId == NativeRouteContent111.Rosworth
                    ? RoutePreparation926.Scope(null) : null;
                if (preparedOriginal is not null)
                {
                    PreparedGeometry97f11.MarkImmutableDriver(c.Original);
                    GpuUploadQueue.CollectCompletedBuildPhase();
                }
                legacySourceNetwork93 = TrackNetwork.CreateSimNetwork(c.Original);
                legacySourcePoses93 = new(c.Original, legacySourceNetwork93,
                    NativeSourceSplineGeometry.RequireCurrentSourceBinding93(c.Original).Route);
            }
            if(!legacySourceNetwork93.TrySourceUnionEdge(0,edge,out int originalEdge93))throw new InvalidDataException("Original legacy registration lost its exact typed source edge: "+key);
            var oldPose93=new TrackPose{Edge=originalEdge93,S=(float)(t*legacySourceNetwork93.Edge(originalEdge93).Length),Dir=1};
            if(!legacySourcePoses93!.TryFromPose(oldPose93,out var native93)||!handles.Contains(checked((uint)native93.Edge))||!NativeSourceSplineGeometry.TryRegistrationPose93(assets,network,native93,out var actual93))throw new InvalidDataException("Legacy registration cannot transport its original native owner/arc into the current generation: "+key);
            float length93=network.Edge(actual93.Edge).Length;
            return(actual93.Edge,Math.Clamp((double)actual93.S/length93,0,1),null,node);
        }
        var a0=c.Original.Track.Vertex((int)c.Original.Track.Edges[edge*2]);var b0=c.Original.Track.Vertex((int)c.Original.Track.Edges[edge*2+1]);
        var sourceEdges=handles.SelectMany(CrossingEdges53).Distinct().ToArray();var coordinate=graph.Snap53(new[]{a0.X+(b0.X-a0.X)*t,a0.Y+(b0.Y-a0.Y)*t,a0.Z+(b0.Z-a0.Z)*t},sourceEdges);
        return(coordinate.Edge,coordinate.T,null,node);
    }
}
