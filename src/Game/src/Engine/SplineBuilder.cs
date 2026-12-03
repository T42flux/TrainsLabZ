using System.Text.Json;
using OpenTK.Mathematics;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

/// <summary>One generated instance of a catalog mesh (spline repetition, bridge
/// module, tree placement). World AABB is precomputed for frustum culling.</summary>
public readonly struct SplinePlacement
{
    public required int MeshId { get; init; }
    public required Matrix4 Model { get; init; }
    public required Vector3 WorldMin { get; init; }
    public required Vector3 WorldMax { get; init; }
    /// <summary>fix24: owning spline class ("road"/"fence"/"wire"/"trees"/
    /// "track"/"bridge"/"road-bridge") for the rail-corridor scan.</summary>
    public required string Class { get; init; }
    /// <summary>fix24: style kuid of the run the piece was emitted for.</summary>
    public required string Kuid { get; init; }
}

public sealed class SplineBuildStats
{
    public int TrackPieces { get; set; }
    /// <summary>report 34: track pieces skinned along the smooth path (the
    /// rest are rigid instanced seats; --fix23-off leaves this at 0).</summary>
    public int BentTrackPieces { get; set; }
    public List<uint> NativeChunkyTrackHandles { get; } = new();
#if TRAINZLAB_SURVEYOR_90S1
    public List<TrainzLab.Engine.Surveyor.CoreOperations18.SurveyorTrackRange18> NativeTrackRanges18 {get;}=new();
#endif
    public int NativeChunkyTrackSections { get; set; }
    /// <summary>report 34: road pieces re-grounded onto the terrain.</summary>
    public int RoadConformedPieces { get; set; }
    /// <summary>Road cells bent along their source curve because the decoded
    /// projection owner preserves elevation, rather than draping onto ground.</summary>
    public int RoadAuthoredPieces { get; set; }
    /// <summary>Ground-projected road faces partitioned at terrain triangles.</summary>
    public int RoadTerrainPartitionedFaces { get; set; }
    /// <summary>Uncovered or degenerate road faces retaining the fallback.</summary>
    public int RoadTerrainFallbackFaces { get; set; }
    public float RoadTerrainFallbackMaxAreaM2 { get; set; }
    public Vector3 RoadTerrainFallbackMaxPosition { get; set; }
    public int RoadPieces { get; set; }
    public int FencePieces { get; set; }
    public int WirePieces { get; set; }
    public int TreePieces { get; set; }
    public int OtherPieces { get; set; }
    public int BridgeModules { get; set; }
    public int BridgeSpans { get; set; }
    public int BridgeStoneSpans { get; set; }
    public int BridgeSteelSpans { get; set; }
    public int RoadBridgeModules { get; set; }
    public int PortalTriangles { get; set; }
    public int LegacyFallbackSpans { get; set; }
    /// <summary>fix24: non-rail pieces whose footprint entered the rail corridor
    /// and were kept (game-authored level crossings / bridge decks).</summary>
    public int CorridorLegit { get; set; }
    /// <summary>report 47: pieces kept because they sit at a rail stub end
    /// (degree-1 vertex) or are the -12:401 platform-edge fence run.</summary>
    public int CorridorEndKeep { get; set; }
    /// <summary>report 41: pieces kept because they clear the rail vertically
    /// (deck splines on a bridge over the track; mapfile.trk rBkt 337).</summary>
    public int CorridorOverhead { get; set; }
    /// <summary>fix24: pieces shrunk away from the rail corridor.</summary>
    public int CorridorClipped { get; set; }
    /// <summary>fix24: pieces suppressed to keep the corridor clear.</summary>
    public int CorridorDropped { get; set; }
    /// <summary>report 42: terrain-conformed bent road pieces measured after
    /// bending (the placement-only audit missed them, report 38 Â§21).</summary>
    public int CorridorBentChecked { get; set; }
    /// <summary>report 42: bent road pieces whose final vertices/triangles
    /// remain inside the rail corridor (legit crossing or defect rows).</summary>
    public int CorridorBentInside { get; set; }
    /// <summary>fix24: meshes whose run axis is not +Z (axis fix-up applied).</summary>
    public int AxisFixes { get; set; }
    public List<string> Notes { get; } = new();
    public List<string> SpanLog { get; } = new();
    public int RailCoverageEdges { get; set; }
    public float RailCoverageMaxGap { get; set; }
    public List<string> RailCoverageWarnings { get; } = new();
    /// <summary>fix24: corridor scan rows (written by CorridorScan.Write).</summary>
    public List<CorridorScan.Row> CorridorRows { get; } = new();

    /// <summary>report 29: bridge modules are skinned along the span curve (not
    /// rigid chords), merged per material: one float[] pos3/nrm3/uv2 + indices
    /// array per material, built by <see cref="SplineBuilder.Build"/>.</summary>
    public List<BentSplineMesh> BentMeshes { get; } = new();
    internal List<(int Material, Mesh Source)> NativePackedMeshes97f11 { get; } = new();
    internal HashSet<int> DynamicDeckEdges { get; } = new();
    private Dictionary<int, (List<float> V, List<uint> I)>? _bentBuckets;
    private readonly Dictionary<int, List<float>> _bentTangents98 = new();

    internal void AddBentTangents98(int material, float[] tangents)
    {
        if (!_bentTangents98.TryGetValue(material, out var destination))
            _bentTangents98.Add(material, destination = new());
        destination.AddRange(tangents);
    }
    private long _completedBentScratch922;
    private const int BentChunkBytes922=8*1024*1024;
    internal bool SpatialChunks922 {get;init;}
    private readonly Dictionary<int,(int X,int Z)> _bentCells922=[];

    internal (List<float> V, List<uint> I) BentBucket(int materialId)
        =>BentBucket(materialId,null);
    internal (List<float> V, List<uint> I) BentBucket(int materialId,Vector3? sourceOrigin922)
    {
        _bentBuckets ??= new Dictionary<int, (List<float>, List<uint>)>();
        if(SpatialChunks922&&sourceOrigin922 is{}p)
        {
            var cell=((int)MathF.Floor(p.X/720f),(int)MathF.Floor(p.Z/720f));
            if(_bentCells922.TryGetValue(materialId,out var old)&&old!=cell&&_bentBuckets.ContainsKey(materialId))
            {PublishBentChunk922(materialId);ReclaimBentScratch922();}
            _bentCells922[materialId]=cell;
        }
        // A material can span an entire imported route. Bound only the build
        // container, never the detail: every complete source piece keeps its
        // vertices/triangles/order in successive same-material draw chunks.
        if(BentChunkFull922(materialId))
        {PublishBentChunk922(materialId);ReclaimBentScratch922();}
        if (!_bentBuckets.TryGetValue(materialId, out var bucket))
        {
            bucket = (new List<float>(), new List<uint>());
            _bentBuckets[materialId] = bucket;
        }
        return bucket;
    }

    internal (List<float> V,List<uint> I) CompletedRoadPiece926(int material)=>_bentBuckets![material];

    internal void FinishBentMeshes()
    {
        if (_bentBuckets is null)
            return;
        foreach(int material in _bentBuckets.Keys.Order().ToArray())
        {PublishBentChunk922(material);ReclaimBentScratch922();}
        // LINQ OrderBy is stable: material order and within-material primitive
        // order exactly reproduce the old one-large-buffer publication.
        var ordered=BentMeshes.OrderBy(m=>m.MaterialId).ToArray();BentMeshes.Clear();BentMeshes.AddRange(ordered);
        // The immutable arrays now own the completed geometry. Keeping the
        // growable buckets on Scene.SplineStats retained a second full copy
        // (including List capacity) throughout every GPU upload and world run.
        _bentBuckets = null;
        _bentTangents98.Clear();
    }
    private bool BentChunkFull922(int material)
        =>_bentBuckets!.TryGetValue(material,out var b)&&((long)b.V.Count*sizeof(float)+(long)b.I.Count*sizeof(uint))>=BentChunkBytes922;
    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
    private void PublishBentChunk922(int material)
    {
        if(!_bentBuckets!.TryGetValue(material,out var b))throw new InvalidOperationException("Completed spline bucket has no owner.");
        if(b.I.Count>0)
        {
            var tangents = _bentTangents98.GetValueOrDefault(material);
            if (tangents is not null && tangents.Count != b.V.Count / 8 * 3)
                throw new InvalidDataException("Generated ballast tangent and geometry extents differ.");
            BentMeshes.Add(new(){MaterialId=material,Vertices=b.V.ToArray(),Indices=b.I.ToArray(), Tangents98=tangents?.ToArray()});
            tangents?.Clear();
        }
        // Publish immutable arrays, then reuse the growable per-material workspace.
        // Clearing retains capacity, so this phase creates no abandoned buffer
        // requiring the old forced compacting collection every64MiB. Final
        // FinishBentMeshes releases the workspaces at the usual load boundary.
        b.V.Clear();b.I.Clear();
    }
    private void ReclaimBentScratch922()
    {
        if(_completedBentScratch922<64L*1024*1024)return;
        // Only cold CPU construction, after the old bucket helper has returned.
        // Immutable output arrays remain live; no gameplay-frame collection.
        GpuUploadQueue.CollectCompletedBuildPhase();_completedBentScratch922=0;
    }
}

/// <summary>One material's bridge-module geometry bent along the span curve
/// (report 29): interleaved pos3 nrm3 uv2, mesh local +Z mapped to span arc
/// length, +X right, +Y up - the same layout as the catalog meshes.</summary>
public sealed class BentSplineMesh
{
    public required int MaterialId { get; init; }
    public required float[] Vertices { get; init; }
    public required uint[] Indices { get; init; }
    internal float[]? Tangents98 { get; init; }
}

/// <summary>
/// Report 19/engine round: lays the REAL spline assets from
/// catalog/spline_assets.json along the decoded TLTR splines (track, roads,
/// fences, wires, trees) and builds the TLB2 bridges from their asset
/// modules. Every repetition follows the polyline tangent (yaw + pitch, no
/// roll) at the asset's own segment length. The mesh local +Z is the run
/// direction and +X the right side (verified from the exported consist yaw
/// convention), so meshes are placed start-to-start along each chain with a
/// continuous phase per chain.
/// </summary>
public static partial class SplineBuilder
{
    /// <summary>Track mesh origin lift: the real 4 m section has its rail head
    /// at +0.25 m and bed top at +0.10 m; +0.05 puts the rail head at the old
    /// procedural RailTopY (+0.30) so wheel contact is unchanged (report 16).</summary>
    public const float TrackLift = 0.05f;
    /// <summary>Road mesh origin sink: the real road surface sits at +0.20 m in
    /// mesh space; -0.16 keeps it at the old ribbon height (+0.04).</summary>
    public const float RoadLift = -0.16f;
    /// <summary>Road bridge deck uses the same datum as the road splines.</summary>
    public const float RoadBridgeLift = -0.16f;

    [ThreadStatic] private static Dictionary<List<Vector3>,ArcLookup20261106>? _sampleIndices20261106;
    public static SplineBuildStats Build(SceneAssets assets,
        List<SplinePlacement> placements, SmoothRailPath? railPath = null,
        bool fix23 = true, bool fix24 = true, TrackNetwork? network = null)
    {
        if(assets.NativeCompletion93 is not null)return BuildNativeCompletion93(assets);
        var previous=_sampleIndices20261106;_sampleIndices20261106=new(ReferenceEqualityComparer.Instance);
        using var terrain=assets.Terrain.IndexHeightSamples20261106();
        try{return BuildIndexed20261106(assets,placements,railPath,fix23,fix24,network);}
        finally{_sampleIndices20261106=previous;}
    }
    private static SplineBuildStats BuildIndexed20261106(SceneAssets assets,
        List<SplinePlacement> placements, SmoothRailPath? railPath,
        bool fix23, bool fix24, TrackNetwork? network)
    {
        var stats = new SplineBuildStats{SpatialChunks922=assets.AuthoredTerrain?.Grids.Count>64||Renderer.TrackDetail94<2&&!Scene.EditorLoad94};
        if (network?.Turntables is TurntableNetwork tables)
            foreach (var table in tables.Tables) stats.DynamicDeckEdges.UnionWith(table.DeckEdges);
        var connectors = new List<(byte Class, Vector3 A, Vector3 B)>();
        var connectorEdges = new HashSet<int>();
        var railConnectorEdges = new HashSet<int>();
        int dressedConnectors = 0;
        if (fix24 && network is not null)
            for (int edge = assets.Track.EdgeCount; edge < network.EdgeCount; edge++)
                if (network.IsDrivable(edge))
                {
                    connectorEdges.Add(edge);
                    // report 51: a "drive" verdict is drivable but keeps its
                    // authored source mesh (vanilla draws the link's own style
                    // KUID; report 41). Only "rail" verdicts are dressed.
                    if (network.IsDriveOnly(edge))
                        continue;
                    railConnectorEdges.Add(edge);
                    TrackNetwork.EdgeInfo link = network.Edge(edge);
                    connectors.Add((link.Class, network.Vertex(link.A),
                        network.Vertex(link.B)));
                    dressedConnectors++;
                }
        stats.Notes.Add($"rail visual connectors: {dressedConnectors} " +
                        "non-rail source edges dressed as rail " +
                        $"({connectorEdges.Count - dressedConnectors} drivable " +
                        "source-drawn via drive verdicts)");
        // fix24: verify every catalog spline mesh's run axis (declared segment
        // length matched against the AABB). The shipped catalog is Z-run; the
        // dominant EXTENT axis differs for wide road slabs and tall pylons
        // (width/height - never the run) and those must not be rotated.
        foreach ((string kuid, SplineAssetInfo info) in assets.SplineAssets)
            foreach (SplineAssetMeshInfo mesh in info.Meshes)
            {
                int axis = MeshRunAxis(assets, mesh, out float runLen);
                if (axis != 2)
                {
                    stats.AxisFixes++;
                    char ax = axis == 0 ? 'X' : 'Y';
                    string note = $"mesh {assets.Meshes[mesh.MeshId].Name} run axis " +
                                  $"{ax} (extent {runLen:F2} m vs declared " +
                                  $"{mesh.LengthM:F2} m): axis fix-up applied";
                    if (!stats.Notes.Contains(note))
                        stats.Notes.Add(note);
                }
            }
        // the corridor scan runs in both modes (it is measurement): --fix24-off
        // records the pre-fix placements, the default records what survived the
        // clip/drop gate.
        CorridorScan? corridor;
        using (new LoadTiming("spline corridor index"))
            corridor = CorridorScan.Build(assets.Track, assets.Roads);
        using (new LoadTiming("rail bending"))
        BuildTrack(assets, placements, stats, railPath, fix23,
            connectorEdges, railConnectorEdges);
        using (new LoadTiming("road bending"))
        BuildSplineClass(assets, assets.Roads, assets.RoadStyles, "road",
            RoadLift, placements, stats, fix23, fix24, corridor, connectors,
            network);
        using (new LoadTiming("fence bending"))
        BuildSplineClass(assets, assets.Fences, assets.FenceStyles, "fence",
            0f, placements, stats, fix23, fix24, corridor, connectors, network);
        using (new LoadTiming("wire bending"))
        BuildSplineClass(assets, assets.Wires, assets.WireStyles, "wire",
            0f, placements, stats, fix23, fix24, corridor, connectors, network);
        using (new LoadTiming("tree bending"))
        BuildSplineClass(assets, assets.Trees, assets.TreeStyles, "trees",
            0f, placements, stats, fix23, fix24, corridor, connectors, network);
        using (new LoadTiming("other spline bending"))
        BuildOtherSplines(assets, placements, stats);
        using (new LoadTiming("bridge bending")) BuildBridges2(assets, placements, stats);
        using (new LoadTiming("road bridge bending"))
        BuildRoadBridge(assets, placements, stats);
        using (new LoadTiming("spline portals"))
        BuildPortals(assets, stats);
        using (new LoadTiming("bent mesh merge"))
        stats.FinishBentMeshes();
        if (corridor is not null)
            using (new LoadTiming("corridor measurements")) FinishCorridor(assets, placements, stats, corridor, fix24, network);
        string? geoDump = Environment.GetEnvironmentVariable("TRAINZLAB_GEO_DUMP");
        if (!string.IsNullOrEmpty(geoDump))
            WriteGeometryDump(geoDump, assets, stats, railPath, network);
        return stats;
    }

    /// <summary>report 42: off-path diagnosis dump. Per rail bin edge: the
    /// stored TLTR endpoints plus the smooth centerline samples the renderer
    /// and sim share; then every bent mesh (positions/normals/uvs per
    /// material) so final triangles can be compared against the sim
    /// centerline at the same world positions. Enabled with
    /// TRAINZLAB_GEO_DUMP=path.</summary>
    private static void WriteGeometryDump(string path, SceneAssets assets,
        SplineBuildStats stats, SmoothRailPath? railPath, TrackNetwork? network)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        using FileStream stream = File.Create(path);
        using var json = new Utf8JsonWriter(stream);
        static void WriteVec(Utf8JsonWriter w, Vector3 v)
        {
            w.WriteStartArray();
            w.WriteNumberValue(v.X);
            w.WriteNumberValue(v.Y);
            w.WriteNumberValue(v.Z);
            w.WriteEndArray();
        }
        json.WriteStartObject();
        json.WriteString("format", "TLGD1");
        json.WriteStartArray("railEdges");
        for (int e = 0; e < assets.Track.EdgeCount; e++)
        {
            Vector3 a = assets.Track.Vertex((int)assets.Track.Edges[e * 2]);
            Vector3 b = assets.Track.Vertex((int)assets.Track.Edges[e * 2 + 1]);
            json.WriteStartObject();
            json.WriteNumber("edge", e);
            json.WritePropertyName("a");
            WriteVec(json, a);
            json.WritePropertyName("b");
            WriteVec(json, b);
            if (railPath is not null)
            {
                float len = railPath.EdgeLength(e);
                json.WriteStartArray("smooth");
                for (int k = 0; k <= 4; k++)
                    WriteVec(json, railPath.PositionAt(e, len * k / 4f));
                json.WriteEndArray();
            }
            json.WriteEndObject();
        }
        json.WriteEndArray();
        // report 42: the rail drawn on reviewed connector links follows the
        // union smooth path, not track.bin; dump those edges too or the
        // off-path audit misattributes their pieces to the nearest rail link.
        json.WriteStartArray("connectorEdges");
        if (network is not null && railPath is not null)
        {
            var handleByEdge = new Dictionary<int, uint>();
            foreach (TrackNetwork.LinkBinding b in network.LinkBindings)
                foreach (int ue in b.UnionEdges)
                    handleByEdge[ue] = b.Handle;
            for (int e = assets.Track.EdgeCount; e < network.EdgeCount; e++)
            {
                if (!network.IsDrivable(e))
                    continue;
                TrackNetwork.EdgeInfo info = network.Edge(e);
                json.WriteStartObject();
                json.WriteNumber("edge", e);
                json.WriteNumber("class", info.Class);
                if (handleByEdge.TryGetValue(e, out uint handle))
                    json.WriteNumber("handle", handle);
                json.WritePropertyName("a");
                WriteVec(json, network.Vertex(info.A));
                json.WritePropertyName("b");
                WriteVec(json, network.Vertex(info.B));
                float len = railPath.EdgeLength(e);
                json.WriteStartArray("smooth");
                for (int k = 0; k <= 4; k++)
                    WriteVec(json, railPath.PositionAt(e, len * k / 4f));
                json.WriteEndArray();
                json.WriteEndObject();
            }
        }
        json.WriteEndArray();
        json.WriteStartArray("bent");
        foreach (BentSplineMesh mesh in stats.BentMeshes)
        {
            json.WriteStartObject();
            json.WriteNumber("material", mesh.MaterialId);
            json.WriteStartArray("vertices");
            foreach (float f in mesh.Vertices)
                json.WriteNumberValue(f);
            json.WriteEndArray();
            json.WriteStartArray("indices");
            foreach (uint i in mesh.Indices)
                json.WriteNumberValue(i);
            json.WriteEndArray();
            json.WriteEndObject();
        }
        json.WriteEndArray();
        json.WriteEndObject();
        json.Flush();
    }

    /// <summary>report 51: true when p (XZ) lies on a "drive" verdict union
    /// edge. Those links are drivable but keep their authored source mesh
    /// (vanilla renders the link's own style KUID; report 41), so the rail
    /// corridor audit must not flag the source piece as a defect.</summary>
    private static bool OnDriveEdge(SceneAssets assets, TrackNetwork? network,
        Vector3 p)
    {
        if (network is null)
            return false;
        for (int e = assets.Track.EdgeCount; e < network.EdgeCount; e++)
        {
            if (!network.IsDriveOnly(e))
                continue;
            TrackNetwork.EdgeInfo info = network.Edge(e);
            Vector3 a = network.Vertex(info.A);
            Vector3 b = network.Vertex(info.B);
            float dx = b.X - a.X, dz = b.Z - a.Z;
            float l2 = dx * dx + dz * dz;
            float t = l2 < 1e-6f ? 0f : Math.Clamp(
                ((p.X - a.X) * dx + (p.Z - a.Z) * dz) / l2, 0f, 1f);
            float qx = a.X + dx * t - p.X, qz = a.Z + dz * t - p.Z;
            if (qx * qx + qz * qz < 9f)
                return true;
        }
        return false;
    }

    /// <summary>
    /// fix24: measure every non-rail piece's footprint against the rail corridor
    /// and write the acceptance list (TRAINZLAB_CORRIDOR_DUMP=path). Pieces the
    /// placement loop kept inside the corridor are re-classified here as
    /// legit-crossing / legit-bridge / defect so the JSON is complete.
    /// </summary>
    private static void FinishCorridor(SceneAssets assets,
        List<SplinePlacement> placements, SplineBuildStats stats,
        CorridorScan corridor, bool fix24, TrackNetwork? network)
    {
        // Measurements remain useful after correcting record identities, but
        // source-bound overlaps are not grounds for class substitution.
        foreach (SplinePlacement p in placements)
        {
            if (p.Class is "track" or "bridge" or "")
                continue;
            float d = corridor.FootprintDistance(p.WorldMin, p.WorldMax,
                out Vector2 closest, out float railY);
            if (d >= CorridorScan.CorridorM)
                continue;
            var pos = new Vector3((p.WorldMin.X + p.WorldMax.X) * 0.5f,
                (p.WorldMin.Y + p.WorldMax.Y) * 0.5f,
                (p.WorldMin.Z + p.WorldMax.Z) * 0.5f);
            var mid = new Vector2(pos.X, pos.Z);
            string verdict;
            string note;
            if (assets.NativeSplineIdentities)
            {
                verdict = "native-source-overlap";
                note = "prefix-bound native spline; overlap measured for review, no corridor override";
            }
            else if (OnDriveEdge(assets, network, pos))
            {
                verdict = "legit-drive";
                note = "source mesh kept on a drive-verdict link (vanilla " +
                       "style KUID decides the render; report 41/51)";
            }
            else if (p.WorldMin.Y > railY + CorridorScan.OverheadClearanceM)
            {
                verdict = "legit-overhead";
                note = "piece clears the rail vertically (deck spline on the " +
                       "road bridge over the track; mapfile.trk rBkt 336)";
            }
            else if (p.Class == "road-bridge")
            {
                verdict = "legit-bridge";
                note = "Road_SteelBridge deck over the rail cutting (mapfile.trk " +
                       "rBkt 336; mobile bridge refs)";
            }
            else if (p.Class == "road" &&
                     corridor.NearCrossing(new Vector2(pos.X, pos.Z), 8f))
            {
                verdict = "legit-level-crossing";
                note = "game-authored crossing span: a road chain transversally " +
                       "crosses a rail edge here (mapfile.trk link topology; " +
                       "mobile editor crossing markers at the yard)";
            }
            else if (p.Kuid == "-12:401" &&
                     corridor.PointDistance(mid) >= CorridorScan.CorridorM)
            {
                verdict = "legit-platform-fence";
                note = "platform-edge fence centre clears the rail corridor " +
                       "(report 48/51)";
            }
            else if (p.Class == "road" && corridor.NearRailEnd(mid, 6f) &&
                     corridor.PointDistance(mid) >= CorridorScan.CorridorM)
            {
                verdict = "legit-terminus";
                note = "road piece at a rail stub end, centre clear of the " +
                       "rails (report 47/51)";
            }
            else
            {
                verdict = "defect";
                note = "non-rail footprint inside the rail corridor";
            }
            stats.CorridorRows.Add(new CorridorScan.Row
            {
                Class = p.Class,
                Kuid = p.Kuid,
                Mesh = assets.Meshes[p.MeshId].Name,
                Pos = new[] { pos.X, pos.Y, pos.Z },
                MinLateral = d,
                Verdict = verdict,
                Action = "kept",
                Note = note,
            });
        }
        string? dump = Environment.GetEnvironmentVariable(
            "TRAINZLAB_CORRIDOR_DUMP");
        if (!string.IsNullOrEmpty(dump))
            CorridorScan.Write(dump, stats.CorridorRows, corridor.Crossings,
                assets.NativeSplineIdentities ? "record-prefix" : fix24 ? "fix24" : "pre-fix24");
    }

    // ------------------------------------------------------------------ chains

    /// <summary>Splits the graph into vertex chains: every edge is walked once;
    /// chains start/end at vertices whose degree is not 2 (plus pure loops).</summary>
    private static List<List<int>> Chains(TrackData g)
    {
        var adj = new List<int>[g.VertexCount];
        for (int v = 0; v < adj.Length; v++)
            adj[v] = new List<int>(2);
        for (int e = 0; e < g.EdgeCount; e++)
        {
            int a = (int)g.Edges[e * 2], b = (int)g.Edges[e * 2 + 1];
            adj[a].Add(e);
            adj[b].Add(e);
        }

        var used = new bool[g.EdgeCount];
        var chains = new List<List<int>>();

        for (int v = 0; v < g.VertexCount; v++)
        {
            if (adj[v].Count == 2)
                continue;
            foreach (int e in adj[v])
            {
                if (used[e])
                    continue;
                used[e] = true;
                chains.Add(Walk(g, adj, used, v, e));
            }
        }
        for (int e = 0; e < g.EdgeCount; e++)
        {
            if (used[e])
                continue;
            used[e] = true;
            int v = (int)g.Edges[e * 2];
            chains.Add(Walk(g, adj, used, v, e));
        }
        return chains;
    }

    private static List<int> Walk(TrackData g, List<int>[] adj, bool[] used,
        int startVertex, int startEdge)
    {
        var verts = new List<int> { startVertex };
        int cur = startVertex;
        int edge = startEdge;
        int next = Other(g, edge, cur);
        verts.Add(next);
        while (adj[next].Count == 2)
        {
            int nextEdge = -1;
            foreach (int cand in adj[next])
            {
                if (cand != edge && !used[cand])
                {
                    nextEdge = cand;
                    break;
                }
            }
            if (nextEdge < 0)
                break;
            used[nextEdge] = true;
            cur = next;
            edge = nextEdge;
            next = Other(g, edge, cur);
            verts.Add(next);
        }
        return verts;
    }

    private static int Other(TrackData g, int edge, int vertex)
    {
        int a = (int)g.Edges[edge * 2], b = (int)g.Edges[edge * 2 + 1];
        return a == vertex ? b : a;
    }

    /// <summary>Style run index per vertex of the paired TLTR.</summary>
    private static int[] RunLookup(int vertexCount, List<SplineStyleRun> runs)
    {
        var lookup = new int[vertexCount];
        for (int r = 0; r < runs.Count; r++)
        {
            SplineStyleRun run = runs[r];
            for (int v = run.VertexStart; v < run.VertexStart + run.VertexCount; v++)
                lookup[v] = r;
        }
        return lookup;
    }

    /// <summary>Yaw/pitch of the local tangent (mesh +Z forward, no roll).</summary>
    private static Matrix4 Orient(Vector3 dir, float extraYaw = 0f)
    {
        float yaw = MathF.Atan2(dir.X, dir.Z) + extraYaw;
        float pitch = -MathF.Asin(Math.Clamp(dir.Y, -1f, 1f));
        // OpenTK transforms row vectors: local pitch, then world yaw.
        return Matrix4.CreateRotationX(pitch) * Matrix4.CreateRotationY(yaw);
    }

    /// <summary>Yaw of the tangent with an explicit pitch (road conform).</summary>
    private static Matrix4 Orient(Vector3 dir, float extraYaw, float pitchRad)
    {
        float yaw = MathF.Atan2(dir.X, dir.Z) + extraYaw;
        return Matrix4.CreateRotationX(pitchRad) * Matrix4.CreateRotationY(yaw);
    }

    /// <summary>
    /// report 34 (fix23) evidence: when TRAINZLAB_ROAD_CONFORM_DUMP is set,
    /// append one line per road seat (x, z, both end gaps, conformed flag,
    /// mesh span) so the paint pieces and their terrain deltas are auditable.
    /// </summary>
    private static void RoadConformDump(SceneAssets assets, string clazz,
        Vector3 pos, float gap0, float gap1, bool conformed, float span)
    {
        string? path = Environment.GetEnvironmentVariable(
            "TRAINZLAB_ROAD_CONFORM_DUMP");
        if (string.IsNullOrEmpty(path))
            return;
        if (_roadDump is null)
        {
            _roadDump = new StreamWriter(path);
            _roadDump.WriteLine("clazz,x,z,gap0_m,gap1_m,conformed,span_m");
        }
        _roadDump.WriteLine($"{clazz},{pos.X:F2},{pos.Z:F2},{gap0:F3},{gap1:F3}," +
                            $"{(conformed ? 1 : 0)},{span:F2}");
    }

    private static StreamWriter? _roadDump;

    private static bool IsShadow(string file)
    {
        string name = BaseName(file);
        return name.Contains("shadow", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Baked shadow/shade decal parts: the .im file may be shared with
    /// the main model (tree shade is material #1 of treespline.im), so the
    /// catalog material name is checked too.</summary>
    private static bool IsShadow(SceneAssets assets, SplineAssetMeshInfo mesh)
    {
        if (IsShadow(mesh.File))
            return true;
        string material = assets.Materials[assets.Meshes[mesh.MeshId].MaterialId].Name;
        return material.Contains("shadow", StringComparison.OrdinalIgnoreCase) ||
               material.Contains("shade", StringComparison.OrdinalIgnoreCase) ||
               material.Contains("black", StringComparison.OrdinalIgnoreCase);
    }

    private static string BaseName(string file)
    {
        int slash = file.LastIndexOfAny(new[] { '/', '\\' });
        string name = slash >= 0 ? file[(slash + 1)..] : file;
        if (name.EndsWith(".im", StringComparison.OrdinalIgnoreCase))
            name = name[..^3];
        return name;
    }

    /// <summary>Groups the asset meshes by base .im file (mesh-table parts of
    /// one model share a base; alternatives differ). Shadow parts are dropped.</summary>
    private static List<List<SplineAssetMeshInfo>> Groups(SceneAssets assets,
        SplineAssetInfo asset)
    {
        var groups = new List<List<SplineAssetMeshInfo>>();
        var byName = new Dictionary<string, List<SplineAssetMeshInfo>>(StringComparer.Ordinal);
        foreach (SplineAssetMeshInfo mesh in asset.Meshes)
        {
            if (IsShadow(assets, mesh))
                continue;
            string name = BaseName(mesh.File);
            if (!byName.TryGetValue(name, out List<SplineAssetMeshInfo>? list))
            {
                list = new List<SplineAssetMeshInfo>();
                byName[name] = list;
                groups.Add(list);
            }
            list.Add(mesh);
        }
        return groups;
    }

    // ------------------------------------------------------------------- track

    /// <summary>
    /// report 32: track pieces are laid on the shared smooth centerline (the
    /// same <see cref="SmoothRailPath"/> the sim samples). Chains come from
    /// the path (union graph; rail edges keep their indices); connector edges
    /// are skipped for drawing but keep the repetition phase running, so the
    /// rail line's 4 m phase is continuous across a rail-line link the game
    /// runs over a road/trees-styled chain. Styles still resolve per rail
    /// vertex run (struct22 per-link runs, report 31). With no path the old
    /// chord placement runs (diagnostics only).
    /// </summary>
    private static void BuildTrack(SceneAssets assets, List<SplinePlacement> placements,
        SplineBuildStats stats, SmoothRailPath? path, bool fix23,
        HashSet<int> connectorEdges, HashSet<int> railConnectorEdges)
    {
        TrackData track = assets.Track;
        var nativeChunkyEdges = BuildNativeChunkyTracks(assets, stats);
        if (assets.ExternalSplineLod98 is { } external)
            foreach (var link in assets.LinkHandles.Where(link => link.Class == "rail" && external.Styles.ContainsKey(link.Kuid)))
                nativeChunkyEdges.UnionWith(TrackNetwork.ResolveHandleSourceEdges(assets, link.Handle, out _));
        if (assets.HighlandProceduralTrack98 is not null)
            nativeChunkyEdges.UnionWith(TrackNetwork.ResolveHandleSourceEdges(assets, HighlandProceduralTrackPlan98.Handle, out _));
        var importedDetailEdges = fix23 ? EmitImportedDriverRailDetails98(assets, stats, nativeChunkyEdges, path) : null;
        int[] runAt = RunLookup(track.VertexCount, assets.TrackStyles);
        var localRuns = importedDetailEdges?.Keys.Select(edge => runAt[(int)track.Edges[edge * 2]]).ToHashSet();
        int[] drawRun = RailDrawRuns(assets, runAt, stats, localRuns);
        stats.Notes.Add($"rail surfaces: {assets.RailGuideSpanStarts.Count} native Rails layout guides use their carried tSkt surfaces");
        int connectorRun = assets.TrackStyles.FindIndex(r => r.Kuid == "9:50003");
        if (connectorRun < 0)
            connectorRun = assets.TrackStyles.FindIndex(r =>
                assets.SplineAssets.TryGetValue(r.Kuid, out SplineAssetInfo? info) &&
                info.Class == "rail");
        List<List<int>> chains = path is not null
            ? path.EdgeChains.Select(c => new List<int>(c)).ToList()
            : ChainsEdges(track);
        foreach (List<int> chain in chains)
        {
            var emitted = new List<(float A,float B)>();
            var required = new List<(int Edge,float A,float B)>();
            float nextAt = 0f;
            float dist = 0f;
            // report 42: chain prefix arcs + drivable spans. The union chain
            // follows the whole knot graph, so a rail piece seated at a
            // junction could skin into a connected road/fence branch (the
            // off-path audit measured up to 3.85 m of wander at h223/h142).
            // A skinned piece may only follow drivable (rail + reviewed
            // connector) segments; otherwise its arc is clamped to the
            // contiguous drivable span around its own edge.
            float[] spanArc = new float[chain.Count + 1];
            for (int k = 0; k < chain.Count; k++)
                spanArc[k + 1] = spanArc[k] + (path is not null
                    ? path.EdgeLength(chain[k])
                    : (track.Vertex((int)track.Edges[chain[k] * 2 + 1]) -
                       track.Vertex((int)track.Edges[chain[k] * 2])).Length);
            bool DrivableAt(int k) => path is not null &&
                !stats.DynamicDeckEdges.Contains(chain[k]) &&
                (chain[k] < track.EdgeCount || connectorEdges.Contains(chain[k]));
            // Topology and moving-deck ownership are immutable during this
            // chain build. Compute neighboring span bounds once, preserving
            // the original arc values and the current-edge boundary rules.
            var spanFirst=new int[chain.Count];var spanLast=new int[chain.Count];
            for(int i=0;i<chain.Count;i++)spanFirst[i]=i>0&&DrivableAt(i-1)?spanFirst[i-1]:i;
            for(int i=chain.Count-1;i>=0;i--)spanLast[i]=i+1<chain.Count&&DrivableAt(i+1)?spanLast[i+1]:i;
            float SpanLo(int ci)
            {
                return spanArc[spanFirst[ci]];
            }
            float SpanHi(int ci)
            {
                return spanArc[spanLast[ci] + 1];
            }
            // chain traversal entry vertex per edge (style runs are per vertex)
            int entryVertex = -1;
            for (int ci = 0; ci < chain.Count; ci++)
            {
                int edge = chain[ci];
                int edgeA = path is not null ? path.EdgeA(edge)
                    : (int)track.Edges[edge * 2];
                int edgeB = path is not null ? path.EdgeB(edge)
                    : (int)track.Edges[edge * 2 + 1];
                if (entryVertex < 0)
                {
                    if (ci + 1 < chain.Count)
                    {
                        int next = chain[ci + 1];
                        int nextA = path is not null ? path.EdgeA(next)
                            : (int)track.Edges[next * 2];
                        int nextB = path is not null ? path.EdgeB(next)
                            : (int)track.Edges[next * 2 + 1];
                        entryVertex = edgeA == nextA || edgeA == nextB
                            ? edgeB : edgeA;
                    }
                    else
                    {
                        entryVertex = edgeA;
                    }
                }
                int exitVertex = entryVertex == edgeA ? edgeB : edgeA;
                float len = path is not null ? path.EdgeLength(edge)
                    : (track.Vertex(edgeB) - track.Vertex(edgeA)).Length;
                if (len < 1e-4f)
                {
                    entryVertex = exitVertex;
                    continue;
                }
                if (nativeChunkyEdges.Contains(edge))
                {
                    // The original renderer owns one complete source stretch;
                    // the legacy repeated .im mesh must not draw over it.
                    entryVertex = exitVertex;
                    dist += len;
                    nextAt = dist;
                    continue;
                }
                bool railEdge = edge < track.EdgeCount && entryVertex >= 0 &&
                                entryVertex < drawRun.Length;
                // The network welds duplicated boundary knots; mesh style is
                // owned by the source edge, not its canonical network vertex.
                int styleVertex = railEdge ? (int)track.Edges[edge * 2] : -1;
                int runIndex = railEdge ? drawRun[styleVertex]
                    : railConnectorEdges.Contains(edge) ? connectorRun : -1;
                // The carried tSkt is both the physical and visible rail surface.
                // Its matched Rails guide is omitted in BuildBridges2.
                if (stats.DynamicDeckEdges.Contains(edge)) runIndex = -1;
                SplineStyleRun run = default!;
                SplineAssetInfo? asset = null;
                if (runIndex >= 0)
                {
                    run = assets.TrackStyles[runIndex];
                    if (importedDetailEdges?.TryGetValue(edge, out asset) != true &&
                        !assets.SplineAssets.TryGetValue(run.Kuid, out asset))
                    {
                        stats.Notes.Add($"track style {run.Kuid} has no asset info");
                        runIndex = -1;
                    }
                }
                if (runIndex < 0)
                {
                    // Start the next independently rendered surface at this
                    // owner's boundary, rather than leaving up to one cell of
                    // empty track while recovering an old repetition phase.
                    if (stats.DynamicDeckEdges.Contains(edge))
                        nextAt = dist + len;
                    entryVertex = exitVertex;
                    dist += len;
                    continue;
                }
                if (path is not null && fix23) required.Add((edge,dist,dist+len));
                bool explicitRoles = importedDetailEdges?.ContainsKey(edge) == true;
                float period = explicitRoles ? ImportedSplinePeriod98(asset!) : Period(asset!);
                List<SplineAssetMeshInfo> meshes = explicitRoles ? ImportedSplineModule(assets, asset!, "body").Meshes : AllMeshes(assets, asset!);
                while (nextAt <= dist + len - 1e-5f)
                {
                    float s = nextAt - dist;
                    // report 32 fix: after a skipped non-rail span the phase
                    // can be in the past (s < 0). Those seats belong to the
                    // skipped span, not this edge; rendering them clamped to
                    // s = 0 stacked a burst of duplicate pieces at the first
                    // rail edge (+949 seats on this route).
                    if (s >= -1e-4f)
                    {
                        if (path is not null && fix23)
                        {
                            // report 34 (fix23): skin each piece along the
                            // shared smooth centerline over its whole span.
                            // A rigid straight box per 4 m seat faceted curves
                            // into discrete straight chords (the operator's
                            // "jagged" rails); ChainSample makes the seam
                            // between consecutive pieces the same path point
                            // with the same tangent, so the rail is one curve.
                            foreach (SplineAssetMeshInfo mesh in meshes)
                            {
                                BendTrackPiece(assets, stats, path, edge, s, mesh,
                                    dist, SpanLo(ci), SpanHi(ci));
                                var sourceMesh=assets.Meshes[mesh.MeshId];
                                emitted.Add((Math.Clamp(dist+s,SpanLo(ci),SpanHi(ci)),
                                    Math.Clamp(dist+s+sourceMesh.AabbMax.Z-sourceMesh.AabbMin.Z,SpanLo(ci),SpanHi(ci))));
                                stats.TrackPieces++;
                            }
                        }
                        else
                        {
                            Vector3 pos;
                            Vector3 dir;
                            if (path is not null)
                            {
                                pos = path.PositionAt(edge, s);
                                dir = path.TangentAt(edge, s);
                            }
                            else
                            {
                                Vector3 a = track.Vertex((int)track.Edges[edge * 2]);
                                Vector3 b = track.Vertex((int)track.Edges[edge * 2 + 1]);
                                Vector3 d = b - a;
                                float t = Math.Clamp(s / len, 0f, 1f);
                                pos = a + d * t;
                                dir = d / len;
                            }
                            Matrix4 rot = Orient(dir);
                            Vector3 origin = pos + new Vector3(0f, TrackLift, 0f);
                            Matrix4 model = rot * Matrix4.CreateTranslation(origin);
                            foreach (SplineAssetMeshInfo mesh in meshes)
                            {
                                Add(assets, placements, mesh.MeshId, model);
                                stats.TrackPieces++;
                            }
                        }
                    }
                    nextAt += period;
                }
                entryVertex = exitVertex;
                dist += len;
            }
            if (path is not null && fix23)
            {
                var merged=new List<(float A,float B)>();
                foreach (var interval in emitted.OrderBy(i=>i.A))
                    if (merged.Count>0 && interval.A<=merged[^1].B+.001f)
                        merged[^1]=(merged[^1].A,MathF.Max(merged[^1].B,interval.B));
                    else merged.Add(interval);
                int cursor=0;
                foreach (var need in required)
                {
                    stats.RailCoverageEdges++;
                    while (cursor<merged.Count && merged[cursor].B<need.A) cursor++;
                    float at=need.A, gap=0;
                    for (int j=cursor;j<merged.Count && merged[j].A<need.B;j++)
                    {
                        gap=MathF.Max(gap,merged[j].A-at); at=MathF.Max(at,merged[j].B);
                    }
                    gap=MathF.Max(gap,need.B-at);
                    stats.RailCoverageMaxGap=MathF.Max(stats.RailCoverageMaxGap,gap);
                    if (gap>.01f) stats.RailCoverageWarnings.Add($"rail edge {need.Edge}: uncovered surface {gap:F3} m");
                }
            }
        }
        stats.Notes.Add($"rail coverage: {stats.RailCoverageEdges} edges, max uncovered {stats.RailCoverageMaxGap:F4} m, {stats.RailCoverageWarnings.Count} warnings");
    }

    private static HashSet<int> BuildNativeChunkyTracks(SceneAssets assets, SplineBuildStats stats)
    {
        var emitted = new HashSet<int>();
        if (!assets.NativeSplineIdentities || assets.AuthoredRoute is not { } source ||
            assets.AuthoredTerrain is not { } terrain || assets.SourceBridgeSpecifications is not { } specs)
            return emitted;
        var links=assets.LinkHandles.Where(l=>l.Class=="rail" &&
            assets.SplineAssets.TryGetValue(l.Kuid,out var asset) &&
            (asset.ChunkyTrack is not null || UsesNorthbayFittedRail98(assets, asset))).ToArray();
        if(links.Length==0)return emitted;
        var resources=new NativeRouteResourceOwner(source);
        if(!NativeRouteResourceAcquisition.Initialize(resources,assets).Complete)
            throw new InvalidDataException("Source ChunkyTrack requires initialized source shapes.");
        var sectors=new NativeRouteSectorOwner(source,terrain);
        NativeRouteSectorAdmission.AdmitAll(sectors,terrain);
        var binding=NativeAuthoredRouteBinding.FromLiveScene(assets,
            UserTrackSourceInput93.ReadRouteBytes(assets),
            resources,sectors,new HashSet<uint>(),(_,_)=>throw new InvalidOperationException("A render build cannot publish a point."));
        var projection=new NativeSourceProjection(source,terrain,NativeCompletionBindings93.BridgeInputs(assets,specs),terrain.Grids.Keys.ToHashSet());
        var edgeIndex88=new SourceLinkEdgeIndex88(assets);
        int fittedOwners = 0, fittedEdges = 0;
        foreach(var link in links)
        {
            int[] edges=TrackNetwork.ResolveHandleSourceEdges(assets,link.Handle,out _,edgeIndex88);
            if(edges.Any(stats.DynamicDeckEdges.Contains))
            {
                // The turntable's moving deck retains its separate surface owner.
                stats.Notes.Add($"source ChunkyTrack {link.Handle}: moving deck owns its surface");
                continue;
            }
            var state=binding.Catalog.Build(link.Handle);
            var asset = assets.SplineAssets[link.Kuid];
            if (UsesNorthbayFittedRail98(assets, asset))
            {
                BuildNorthbayFittedRail98(assets, stats, asset, state, binding.Route, link.Handle);
                foreach (int edge in edges)
                    if (!emitted.Add(edge)) throw new InvalidDataException($"Source stitched rail edge {edge} has multiple owners.");
                fittedOwners++;
                fittedEdges += edges.Length;
                stats.RailCoverageEdges += edges.Length;
                continue;
            }
            var profile=asset.ChunkyTrack!;
            float Project(Vector3 point)
            {
                uint sector=state.Sector;
                return projection.Projection.Project(link.Handle,ref sector,point).Z;
            }
            var geometry=NativeChunkyTrack.Generate(state.Curve!,state.TraversalLength,
                profile.Period,profile.Profile,projection.Owners[link.Handle].PreservesCurve?null:Project, profile.BumpBallast98);
            void Add(NativeChunkyTrack.Surface surface,int material)
            {
                float sourceEast922=(short)state.Sector*720f,sourceNorth922=(short)(state.Sector>>16)*720f;
                var (vertices,indices)=stats.BentBucket(material,new Vector3(geometry.Origin.X+sourceEast922,geometry.Origin.Z,-geometry.Origin.Y-sourceNorth922));uint first=(uint)(vertices.Count/8);
#if TRAINZLAB_SURVEYOR_90S1
                int sourceFirstIndex18=indices.Count;
#endif
                float east=(short)state.Sector*720f,north=(short)(state.Sector>>16)*720f;
                for(int i=0;i<surface.Vertices.Length;i+=8)
                {
                    var v=surface.Vertices;
                    vertices.Add((v[i]+geometry.Origin.X)+east);
                    vertices.Add(v[i+2]+geometry.Origin.Z);
                    vertices.Add(-((v[i+1]+geometry.Origin.Y)+north));
                    vertices.Add(v[i+3]);vertices.Add(v[i+5]);vertices.Add(-v[i+4]);
                    vertices.Add(v[i+6]);vertices.Add(v[i+7]);
                }
                foreach(uint index in surface.Indices)indices.Add(first+index);
                if (surface.WorldTangents98() is { } tangents)
                    stats.AddBentTangents98(material, tangents);
#if TRAINZLAB_SURVEYOR_90S1
                stats.NativeTrackRanges18.Add(new(link.Handle,material,sourceFirstIndex18,surface.Indices.Length));
#endif
            }
            Add(geometry.Ballast,profile.BallastMaterialId);Add(geometry.Rails,profile.RailMaterialId);
            foreach(int edge in edges)if(!emitted.Add(edge))throw new InvalidDataException($"Source ChunkyTrack edge {edge} has multiple owners.");
            stats.NativeChunkyTrackHandles.Add(link.Handle);
            stats.NativeChunkyTrackSections+=geometry.Parameters.Length;
            stats.TrackPieces+=2;stats.BentTrackPieces+=2;stats.RailCoverageEdges+=edges.Length;
        }
        stats.Notes.Add($"source ChunkyTrack: {stats.NativeChunkyTrackHandles.Count} source owners / {stats.NativeChunkyTrackSections} adaptive sections / {emitted.Count - fittedEdges} edges");
        if (fittedOwners > 0)
            stats.Notes.Add($"Northbay fitted rail: {fittedOwners} source owners / {fittedEdges} edges");
        return emitted;
    }

    /// <summary>
    /// report 34 (fix23): skin one track piece mesh along the chain's smooth
    /// centerline. Every vertex keeps its local cross-section (x right, y up)
    /// but its local Z becomes arc length from the seat along the chain
    /// (<see cref="SmoothRailPath.ChainSample"/> continues across edge joins),
    /// with the local frame (yaw + pitch) sampled at that arc. Consecutive
    /// pieces share the seam point and tangent, so the run renders as one
    /// curve; vertex count is unchanged (each mesh vertex is placed once).
    /// </summary>
    // Authored cross-section vertices share longitudinal coordinates. Resolve
    // the smooth path and rotation once per distinct source Z, retaining every
    // original vertex/index and the original float arithmetic/output order.
    private sealed class RailFrames925
    {
        internal readonly int[] At;internal readonly float[] Z;
        internal RailFrames925(float[] data)
        {var ids=new Dictionary<int,int>();var z=new List<float>();At=new int[data.Length/8];
         for(int v=0;v<At.Length;v++){float value=data[v*8+2];int bits=BitConverter.SingleToInt32Bits(value);if(!ids.TryGetValue(bits,out int id)){id=z.Count;ids.Add(bits,id);z.Add(value);}At[v]=id;}Z=z.ToArray();}
    }
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<float[],RailFrames925> RailFrameLayouts925=new();
    private static void BendTrackPiece(SceneAssets assets, SplineBuildStats stats,
        SmoothRailPath path, int edge, float seat, SplineAssetMeshInfo info,
        float chainEntry, float clampLo, float clampHi)
    {
        MeshData src = assets.Meshes[info.MeshId];
        path.ChainSample(edge,Math.Clamp(chainEntry+seat,clampLo,clampHi)-chainEntry,out Vector3 sourceOrigin922,out _);
        (List<float> verts, List<uint> indices) = stats.BentBucket(src.MaterialId,sourceOrigin922);
        uint baseIndex = (uint)(verts.Count / MeshData.VertexStrideFloats);
        float z0 = src.AabbMin.Z;
        var subdivided = RailMeshTessellation.Get(src);
        float[] data = subdivided.Vertices;
        var frames925=RailFrameLayouts925.GetValue(data,static d=>new RailFrames925(d));
        Matrix4[]? rented925=null;Vector3[]? rentedPos925=null;
        Span<Matrix4> rotations925=frames925.Z.Length<=128?stackalloc Matrix4[frames925.Z.Length]:(rented925=System.Buffers.ArrayPool<Matrix4>.Shared.Rent(frames925.Z.Length)).AsSpan(0,frames925.Z.Length);
        Span<Vector3> positions925=frames925.Z.Length<=128?stackalloc Vector3[frames925.Z.Length]:(rentedPos925=System.Buffers.ArrayPool<Vector3>.Shared.Rent(frames925.Z.Length)).AsSpan(0,frames925.Z.Length);
        try{
        for(int f925=0;f925<frames925.Z.Length;f925++)
        {float arc925=Math.Clamp(chainEntry+seat+(frames925.Z[f925]-z0),clampLo,clampHi);path.ChainSample(edge,arc925-chainEntry,out var p925,out var d925);positions925[f925]=p925+new Vector3(0f,TrackLift,0f);rotations925[f925]=Orient(d925);}
        for (int v = 0; v < data.Length / MeshData.VertexStrideFloats; v++)
        {
            float x = data[v * 8];
            float y = data[v * 8 + 1];
            float z = data[v * 8 + 2];
            // report 42: never skin past the drivable span (a junction with a
            // road/fence branch would otherwise drag the rail with it)
            int frame925=frames925.At[v];Matrix4 rot=rotations925[frame925];
            Vector3 world = positions925[frame925] +
                Vector3.TransformPosition(new Vector3(x, y, 0f), rot);
            var normal = new Vector3(
                data[v * 8 + 3], data[v * 8 + 4], data[v * 8 + 5]);
            Vector3 n = Vector3.TransformVector(normal, rot);
            verts.Add(world.X); verts.Add(world.Y); verts.Add(world.Z);
            verts.Add(n.X); verts.Add(n.Y); verts.Add(n.Z);
            verts.Add(data[v * 8 + 6]); verts.Add(data[v * 8 + 7]);
        }
        foreach (uint index in subdivided.Indices)
            indices.Add(baseIndex + index);
        stats.BentTrackPieces++;
        }finally{if(rented925 is not null)System.Buffers.ArrayPool<Matrix4>.Shared.Return(rented925);if(rentedPos925 is not null)System.Buffers.ArrayPool<Vector3>.Shared.Return(rentedPos925);}
    }
    /// <summary>Chord fallback: rail chains as edge index lists (diagnostics
    /// only; the smooth path owns the production layout since report 32).</summary>
    private static List<List<int>> ChainsEdges(TrackData g)
    {
        var result = new List<List<int>>();
        foreach (List<int> vertices in Chains(g))
        {
            var edges = new List<int>(Math.Max(0, vertices.Count - 1));
            for (int k = 0; k + 1 < vertices.Count; k++)
            {
                int a = vertices[k];
                int b = vertices[k + 1];
                for (int e = 0; e < g.EdgeCount; e++)
                    if ((int)g.Edges[e * 2] == a && (int)g.Edges[e * 2 + 1] == b ||
                        (int)g.Edges[e * 2] == b && (int)g.Edges[e * 2 + 1] == a)
                    {
                        edges.Add(e);
                        break;
                    }
            }
            result.Add(edges);
        }
        return result;
    }

    /// <summary>
    /// Native rail style per vertex. Bridge baselines draw their structures
    /// through BuildBridges2; separately authored tSkt links draw the wood
    /// rails at the correct lateral offsets on the deck.
    /// </summary>
    private static int[] RailDrawRuns(SceneAssets assets, int[] runAt,
        SplineBuildStats stats, IReadOnlySet<int>? localRuns = null)
    {
        var draw = new int[runAt.Length];
        for (int v = 0; v < runAt.Length; v++)
        {
            if (localRuns?.Contains(runAt[v]) == true || IsRailRun(assets, runAt[v]))
            {
                draw[v] = runAt[v];
                continue;
            }
            if (!IsBridgeRun(assets, runAt[v]))
            {
                draw[v] = -1;
                string kuid = assets.TrackStyles[runAt[v]].Kuid;
                string clazz = assets.SplineAssets.TryGetValue(kuid, out var asset) ? asset.Class : "unknown";
                string note = $"track.bin style {kuid} is class " +
                              $"'{clazz}', not rail/bridge: " +
                              "no track pieces drawn for its run";
                if (!stats.Notes.Contains(note))
                    stats.Notes.Add(note);
                continue;
            }
            // rBkt is the structure baseline. Its actual rails are separate
            // tSkt wood links (one offset by +2.5 m for single-track bridges,
            // two at +/-2.5 m for double-track bridges). Inventing rails on
            // the structure baseline adds a spurious track and wrong ballast.
            draw[v] = -1;
        }
        return draw;
    }

    private static bool IsRailRun(SceneAssets assets, int run)
    {
        if (run < 0)
            return false;
        SplineStyleRun style = assets.TrackStyles[run];
        return assets.SplineAssets.TryGetValue(style.Kuid, out SplineAssetInfo? info) &&
               info.Class == "rail";
    }

    private static bool IsBridgeRun(SceneAssets assets, int run)
    {
        if (run < 0)
            return false;
        SplineStyleRun style = assets.TrackStyles[run];
        return assets.SplineAssets.TryGetValue(style.Kuid, out SplineAssetInfo? info) &&
               info.Class == "bridge";
    }

    /// <summary>Repeat period: the asset's own segment length, but never less
    /// than its longest mesh (a 16.2 m hedge chunk must not repeat every 4 m).</summary>
    private static float Period(SplineAssetInfo asset)
    {
        float period = asset.SegmentLengthM;
        foreach (SplineAssetMeshInfo mesh in asset.Meshes)
            period = MathF.Max(period, mesh.LengthM);
        return period > 0.1f ? period : 4f;
    }

    // --------------------------------------------------------- roads/fences/etc

    private static bool IsRailConnector(string clazz, Vector3 a, Vector3 b,
        List<(byte Class, Vector3 A, Vector3 B)> connectors)
    {
        byte cls = clazz switch
        {
            "road" => 1,
            "fence" => 2,
            "wire" => 3,
            "trees" => 4,
            _ => 0,
        };
        const float toleranceSq = 0.01f;
        foreach ((byte type, Vector3 ca, Vector3 cb) in connectors)
            if (type == cls &&
                ((a - ca).LengthSquared < toleranceSq &&
                 (b - cb).LengthSquared < toleranceSq ||
                 (a - cb).LengthSquared < toleranceSq &&
                 (b - ca).LengthSquared < toleranceSq))
                return true;
        return false;
    }

    private sealed record SplineModulePlan98(List<List<SplineAssetMeshInfo>> Groups,
        List<List<SplineAssetMeshInfo>> Posts, List<List<SplineAssetMeshInfo>> Starts,
        List<List<SplineAssetMeshInfo>> Ends, List<List<SplineAssetMeshInfo>> TileParts, float Period);

    private static SplineModulePlan98? CreateSplineModulePlan98(SceneAssets assets, SplineAssetInfo asset,
        string clazz, bool fix24, uint chainSeed)
    {
        List<List<SplineAssetMeshInfo>> groups = Groups(assets, asset);
        if (groups.Count == 0) return null;

        // fix24 mesh-variant + span selection (report 37): short posts
        // (< 0.5 m) ride with every seat; long groups are role-split
        // into start-cap / repeating middle / end-cap exactly like the
        // bridge code, and the tile grid uses the middle variant's own
        // repeat length - NOT the longest group's (a 16.24 m hedge
        // chunk no longer owns a 4 m hedge's grid). --fix24-off keeps
        // the v17 selection for matched before shots.
        var posts = new List<List<SplineAssetMeshInfo>>();
        var starts = new List<List<SplineAssetMeshInfo>>();
        var middles = new List<List<SplineAssetMeshInfo>>();
        var ends = new List<List<SplineAssetMeshInfo>>();
        foreach (List<SplineAssetMeshInfo> g in groups)
        {
            if (GroupMaxLength(g) < 0.5f)
                posts.Add(g);
            else
                switch (GroupRole(assets, g))
                {
                    case GroupKind.Start: starts.Add(g); break;
                    case GroupKind.End: ends.Add(g); break;
                    default: middles.Add(g); break;
                }
        }
        List<List<SplineAssetMeshInfo>> tileParts;
        if (!fix24)
        {
            tileParts = new List<List<SplineAssetMeshInfo>>
                { ChooseMeshes(asset, clazz, groups) };
        }
        else if (clazz == "trees" && middles.Count > 0)
            tileParts = new List<List<SplineAssetMeshInfo>>
                { middles[(int)(chainSeed % (uint)middles.Count)] };
        else if (clazz == "fence" && middles.Count > 0)
            tileParts = new List<List<SplineAssetMeshInfo>>
                { ClosestToSegment(assets, middles, asset.SegmentLengthM) };
        else if (middles.Count > 0)
            tileParts = middles;
        else
            tileParts = groups;
        float period;
        if (!fix24)
        {
            period = clazz == "trees"
                ? Period(asset)
                : MathF.Max(Period(asset),
                    GroupMaxLength(ChooseMeshes(asset, clazz, groups)));
        }
        else
        {
            period = 0f;
            foreach (List<SplineAssetMeshInfo> g in tileParts)
                period = MathF.Max(period, GroupMaxLength(g));
            foreach (List<SplineAssetMeshInfo> g in posts)
                period = MathF.Max(period, GroupMaxLength(g));
            period = MathF.Max(period, 0.5f);
        }

        return new(groups, posts, starts, ends, tileParts, period);
    }

    private static bool UsesNorthbayFenceFit98(SceneAssets assets, string kuid) =>
        assets.MapId == NorthbayFreeDrive98.MapId && assets.SourceRailTopology98 && kuid is "-1:1018" or "-1:101183";

    private static void BuildSplineClass(SceneAssets assets, TrackData? spline,
        List<SplineStyleRun> styles, string clazz, float lift,
        List<SplinePlacement> placements, SplineBuildStats stats, bool fix23,
        bool fix24, CorridorScan? corridor,
        List<(byte Class, Vector3 A, Vector3 B)> connectors,
        TrackNetwork? network
#if TRAINZLAB_SURVEYOR_90S1
        ,IReadOnlyDictionary<(int,int),bool>? sourceProjection20=null
#endif
        )
    {

        var previousBatch926=_roadBatch926;
#if TRAINZLAB_SURVEYOR_90S1
        // build94-fix1: Driver route loads use the multi-core road batch too (its ordered merge reproduces the
        // sequential output; USA spent ~1-1.3 s here on one thread). Editor loads/projection rebuilds stay sequential.
        RoadBatch926? batch926=clazz=="road"&&sourceProjection20 is null&&!Scene.EditorLoad94&&RoutePreparation926.Workers>1?new(stats,assets.Terrain):null;
#else
        RoadBatch926? batch926=clazz=="road"&&RoutePreparation926.Workers>1?new(stats,assets.Terrain):null;
#endif
        if(batch926 is not null)_roadBatch926=batch926;
        try
        {
        if (spline is null || spline.VertexCount == 0)
            return;
        int[] runAt = RunLookup(spline.VertexCount, styles);
        var importedDirections = fix24 ? ImportedSplineDirections98(assets, clazz, spline, styles, runAt) : null;
        var localRuns = importedDirections?.Keys.Select(pair => runAt[pair.Item1]).ToHashSet();
        int[] drawRun = ClassDrawRuns(assets, styles, clazz, runAt, stats, localRuns);
        var roadProjection = clazz == "road"
#if TRAINZLAB_SURVEYOR_90S1
            ? sourceProjection20??RoadProjectionPreservation(assets,spline,stats) : null;
#else
            ? RoadProjectionPreservation(assets,spline,stats) : null;
#endif
        var carriedRoadEdges = new HashSet<int>();
        var carriedRoadIndex20261106=clazz=="road"?new SourceLinkEdgeIndex88(assets):null;
        if (clazz == "road")
            foreach (LinkHandle owner in assets.LinkHandles.Where(h => h.Kind == "rBkt" && h.Class == "road"))
            {
                if (!assets.SplineAssets.TryGetValue(owner.Kuid,out var bridge) || bridge.CarriedTrackContent is not int content) continue;
                Vector3 oa=new(owner.A[0],owner.A[1],owner.A[2]), ob=new(owner.B[0],owner.B[1],owner.B[2]);
                foreach (LinkHandle link in assets.LinkHandles.Where(h => h.Kind == "tSkt" && h.Class == "road" &&
                    h.Kuid.Split(':').Last() == content.ToString()))
                {
                    Vector3 la=new(link.A[0],link.A[1],link.A[2]), lb=new(link.B[0],link.B[1],link.B[2]);
                    if (MathF.Min((la-oa).Length+(lb-ob).Length,(la-ob).Length+(lb-oa).Length) > .05f) continue;
                    foreach (int edge in TrackNetwork.ResolveHandleSourceEdges(assets,link.Handle,out _,carriedRoadIndex20261106)) carriedRoadEdges.Add(edge);
                }
            }
        var carriedRoadPairs = carriedRoadEdges.Select(e => ((int)spline.Edges[e*2],(int)spline.Edges[e*2+1])).ToHashSet();
        int emitCount = 0;
        // Native shape/projection ownership is per source stretch. A graph
        // degree-two walk can span several owners; a road cell crossing that
        // boundary otherwise interpolates between a ground-projected vertex
        // and an elevated vertex. Keep the exact authored path as its cell
        // domain, including its own start/end and repetition phase.
        List<List<int>> splineChains = roadProjection is null ? Chains(spline) :
            assets.LinkHandles.Where(l => l.Class == "road")
                .Select(l => assets.SourceLinkPaths[l.Handle].ToList()).ToList();
        foreach (List<int> chain in splineChains)
        {
            if (assets.NativeSplineIdentities && clazz == "wire" &&
                BuildWireChain(assets, spline, styles, runAt, chain, placements, stats))
                continue;
            // TRACKTRUTH: chain arc table for the trees chain-bound fix.
            int cn = chain.Count;
            var chainArc = new float[Math.Max(cn, 1)];
            float chainLen = 0f;
            for (int k = 0; k + 1 < cn; k++)
            {
                chainArc[k] = chainLen;
                chainLen += (spline.Vertex(chain[k + 1]) -
                             spline.Vertex(chain[k])).Length;
            }
            if (cn > 0)
                chainArc[cn - 1] = chainLen;
            // Source-resolved collapsed road owners retain their topology but
            // have no drawable/projection segments. Do not index a nonexistent
            // (v,v) projection entry before the ordinary zero-span draw skip.
            if (roadProjection is not null && chainLen == 0f)
                continue;
            var chainPts = new Vector3[Math.Max(cn, 1)];
            for (int i = 0; i < cn; i++)
                chainPts[i] = spline.Vertex(chain[i]);
            bool[]? preserveRoadHeight = roadProjection is null ? null :
                Enumerable.Range(0, Math.Max(0, cn - 1)).Select(i =>
                    roadProjection[(Math.Min(chain[i], chain[i + 1]),
                        Math.Max(chain[i], chain[i + 1]))]).ToArray();
            // fix24: one deterministic variant per chain (trees used to pick a
            // random group per seat, so a 48 m tree-belt became one long wall
            // crossing its own chain and everything within 24 m of it).
            uint chainSeed = Hash((uint)chain[0] * 2654435761u);
            List<Vector3>? fittedFencePath = null;
            Dictionary<int, SplineModulePlan98?>? modulePlans = null;
#if TRAINZLAB_SURVEYOR_90S1
            if (sourceProjection20 is not null) modulePlans = new();
#endif
            float nextAt = 0f;
            float dist = 0f;
            for (int k = 0; k + 1 < chain.Count; k++)
            {
                Vector3 a = chainPts[k];
                Vector3 b = chainPts[k + 1];
                Vector3 d = b - a;
                float len = d.Length;
                if (len < 1e-4f)
                    continue;
                if (fix24 && IsRailConnector(clazz, a, b, connectors))
                {
                    dist += len;
                    nextAt = MathF.Max(nextAt, dist);
                    continue;
                }
                Vector3 dir = d / len;
                int runIndex = drawRun[chain[k]];
                if (runIndex < 0)
                {
                    // A bridge/foreign owner may draw its own assembly. It
                    // still occupies distance in this chain. Failing to advance
                    // here reseats the next road/fence inside the skipped span.
                    dist += len;
                    nextAt = MathF.Max(nextAt, dist);
                    continue;
                }
                SplineStyleRun run = styles[runIndex];
                ImportedSplineDirection98 directed = default;
                bool authored = importedDirections?.TryGetValue((chain[k], chain[k + 1]), out directed) == true;
                SplineAssetInfo? asset = directed.Asset;
                if (asset is null) assets.SplineAssets.TryGetValue(run.Kuid, out asset);
                if (asset is null)
                {
                    stats.Notes.Add($"{clazz} style {run.Kuid} has no asset info");
                    dist += len;
                    nextAt = MathF.Max(nextAt, dist);
                    continue;
                }
                bool rigidCatenary = UsesClassicRigidCatenary98(asset);
                if (importedDirections is not null && UsesClassicImportedRoles98(asset) &&
                    (rigidCatenary || !carriedRoadPairs.Contains((chain[k], chain[k + 1])) && !carriedRoadPairs.Contains((chain[k + 1], chain[k]))))
                {
                    int end = k + 1;
                    while (end + 1 < cn && drawRun[chain[end]] == runIndex &&
                        !IsRailConnector(clazz, chainPts[end], chainPts[end + 1], connectors) &&
                        (rigidCatenary || !carriedRoadPairs.Contains((chain[end], chain[end + 1])) && !carriedRoadPairs.Contains((chain[end + 1], chain[end]))) &&
                        (authored ? importedDirections.TryGetValue((chain[end], chain[end + 1]), out var following) && following == directed
                                  : !importedDirections.ContainsKey((chain[end], chain[end + 1]))))
                        end++;
                    var section = chainPts[k..(end + 1)].ToList();
                    bool[]? preserve = preserveRoadHeight?[k..end];
                    if (authored && !directed.Forward)
                    {
                        section.Reverse();
                        if (preserve is not null) Array.Reverse(preserve);
                    }
                    bool conform = fix23 && clazz == "road" && !rigidCatenary &&
                        (authored || RunClassEquals(assets, styles, runAt[chain[k]], clazz));
                    EmitImportedClassSpline98(assets, stats, asset, section, preserve, lift, conform, corridor, network);
                    if (conform && assets.Terrain is { Sections.Count: > 0 })
                    {
                        if (preserve is not null && preserve.All(value => value)) stats.RoadAuthoredPieces++;
                        else stats.RoadConformedPieces++;
                    }
                    dist = nextAt = chainArc[end];
                    k = end - 1;
                    continue;
                }
                SplineModulePlan98? plan;
                if (modulePlans is null)
                    plan = CreateSplineModulePlan98(assets, asset, clazz, fix24, chainSeed);
                else if (!modulePlans.TryGetValue(runIndex, out plan))
                {
                    plan = CreateSplineModulePlan98(assets, asset, clazz, fix24, chainSeed);
                    modulePlans.Add(runIndex, plan);
                }
                if (plan is null)
                {
                    dist += len;
                    nextAt = MathF.Max(nextAt, dist);
                    continue;
                }
                var (groups, posts, starts, ends, tileParts, period) = plan;
                bool originalWireFence = fix24 && clazz == "fence" && UsesNorthbayFenceFit98(assets, run.Kuid);
                if (originalWireFence) period = asset.SegmentLengthM;

                while (nextAt <= dist + len - 1e-5f)
                {
                    float t = Math.Clamp((nextAt - dist) / len, 0f, 1f);
                    Vector3 pos = a + d * t;
                    // deterministic pseudo-random variation for tree plantings
                    uint seed = Hash((uint)emitCount * 2654435761u ^ (uint)chain[0]);
                    float extraYaw = clazz == "trees" ? (seed & 0xFFFF) / 65535f * MathF.Tau : 0f;
                    float scale = clazz == "trees"
                        ? 0.85f + ((seed >> 16) & 0xFF) / 255f * 0.30f : 1f;

                    // fix24: start-cap at the chain head, end-cap at its tail,
                    // the repeating middle in between (bridge-module pattern).
                    var emit = new List<SplineAssetMeshInfo>();
                    if (!fix24)
                    {
                        // v17: fences kept posts + the longest chunk, every
                        // other class emitted all groups; trees re-rolled a
                        // random group per seat (the tree-wall defect).
                        List<SplineAssetMeshInfo> chosen =
                            ChooseMeshes(asset, clazz, groups);
                        emit.AddRange(clazz == "trees"
                            ? groups[(int)(seed % (uint)groups.Count)]
                            : chosen);
                    }
                    else
                    {
                        foreach (List<SplineAssetMeshInfo> g in posts)
                            emit.AddRange(g);
                        List<List<SplineAssetMeshInfo>> body = tileParts;
                        if (starts.Count > 0 && nextAt < period * 0.5f &&
                            chainLen >= period * 2f)
                            body = starts;
                        else if (ends.Count > 0 && nextAt + period >= chainLen - 0.05f &&
                                 chainLen >= period * 2f)
                            body = ends;
                        foreach (List<SplineAssetMeshInfo> g in body)
                            emit.AddRange(g);
                    }
                    if (emit.Count == 0)
                    {
                        emitCount++;
                        nextAt += period;
                        continue;
                    }

                    if (originalWireFence)
                    {
                        // The German 3 m panel has an authored 2.9 m cadence.
                        // Project the panel across the bend and keep its overlap.
                        fittedFencePath ??= chainPts.ToList();
                        float remaining = chainLen - nextAt;
                        foreach (var panel in emit.Where(mesh => mesh.LengthM >= .5f))
                        {
                            float scaleAlongFence = remaining <= period
                                ? remaining / assets.Meshes[panel.MeshId].AabbMax.Z : 1f;
                            BendModule(assets, stats, fittedFencePath, chainLen, panel, nextAt, 0f, 0f, lift, scaleAlongFence);
                            stats.FencePieces++;
                        }
                        emit.RemoveAll(mesh => mesh.LengthM >= .5f);
                        Matrix4 postModel = Orient(dir) * Matrix4.CreateTranslation(pos + new Vector3(0f, lift, 0f));
                        if (EmitChecked(assets, placements, stats, clazz, run.Kuid, emit, ref postModel, pos, corridor, fix24, network))
                            stats.FencePieces += emit.Count;
                        emitCount++;
                        nextAt += period;
                        continue;
                    }

                    (float tz0, float tz1) = EmitRunSpan(assets, emit);
                    float span = tz1 - tz0;
                    Vector3 pos0 = pos;
                    Matrix4 rot = Orient(dir, extraYaw);

                    // TRACKTRUTH (veg-on-rail) generalized to every class by
                    // fix24: segment meshes may be modelled around an internal
                    // origin (run start as low as -20 m), so a group seated at
                    // the chain start extends backwards across whatever the
                    // chain starts on. The game stretches spline segments
                    // between its knots, so nothing may fall outside the chain
                    // arc [0, chainLen]. Violating pieces are re-seated at the
                    // clamped arc start with their run span fitted into the
                    // chain; every other piece keeps its exact v15 placement.
                    bool bound = fix24 && cn >= 2 && chainLen > 0.1f &&
                                 tz0 < float.MaxValue &&
                                 (nextAt + tz0 < -0.05f ||
                                  nextAt + tz1 > chainLen + 0.05f);
                    if (bound && !(assets.NativeSplineIdentities && clazz == "road"))
                    {
                        float s0 = Math.Clamp(nextAt + tz0, 0f,
                            MathF.Max(0f, chainLen - 0.05f));
                        float fit = MathF.Min(span, chainLen - s0) /
                            MathF.Max(span, 1e-3f) /
                            MathF.Max(scale, 1e-3f);
                        int ck = ChainSegment20261106(chainArc,cn,s0);
                        Vector3 ca = chainPts[ck];
                        Vector3 cb = chainPts[ck + 1];
                        Vector3 cd = cb - ca;
                        float clen = cd.Length;
                        float ct = clen > 1e-6f
                            ? Math.Clamp((s0 - chainArc[ck]) / clen, 0f, 1f)
                            : 0f;
                        pos0 = ca + cd * ct;
                        Vector3 cdir = clen > 1e-6f ? cd / clen : Vector3.UnitZ;
                        rot = Orient(cdir, extraYaw);
                        Matrix4 boundModel =
                            Matrix4.CreateTranslation(0f, 0f, -tz0) *
                            Matrix4.CreateScale(scale, scale, scale * fit) *
                            rot *
                            Matrix4.CreateTranslation(pos0 +
                                new Vector3(0f, lift, 0f));
                        if (EmitChecked(assets, placements, stats, clazz, run.Kuid,
                                emit, ref boundModel, pos0, corridor, fix24,
                                network))
                            switch (clazz)
                            {
                                case "road": stats.RoadPieces += emit.Count; break;
                                case "fence": stats.FencePieces += emit.Count; break;
                                case "wire": stats.WirePieces += emit.Count; break;
                                case "trees": stats.TreePieces += emit.Count; break;
                            }
                        emitCount++;
                        nextAt += period;
                        continue;
                    }

                    // report 34 (fix23) + report 37 (fix24): road ground-paint
                    // pieces (forecourt, station approach, yard crossing) were
                    // placed as rigid flat boxes on the road spline's own
                    // height; where the terrain dips below the spline they
                    // rendered as floating slabs with tiling gaps (operator
                    // 194244/205557). Ground-level road pieces are now SKINNED
                    // onto the terrain (per-vertex height + slope frame) so
                    // they sit on the ground with no gaps at the seams; the
                    // fix23 two-sample gate decides ground-level vs elevated
                    // (elevated roads / embankments keep the game's alignment).
                    bool ownClassRun = RunClassEquals(assets, styles,
                        runAt[chain[k]], clazz);
                    TerrainData? terrain = assets.Terrain;
                    bool carriedRoad = carriedRoadPairs.Contains((chain[k],chain[k+1])) || carriedRoadPairs.Contains((chain[k+1],chain[k]));
                    bool conform = fix23 && clazz == "road" && ownClassRun && !carriedRoad &&
                        terrain is { Sections.Count: > 0 };
                    bool bent = false;
                    float surfLocal = 0f;
                    foreach (SplineAssetMeshInfo m in emit)
                        surfLocal = MathF.Max(surfLocal,
                            assets.Meshes[m.MeshId].AabbMax.Y);
                    if (fix23 && fix24 && ownClassRun && preserveRoadHeight is not null &&
                        terrain is { Sections.Count: > 0 })
                    {
                        // Native 0x6025f4/0x6016d4 owns elevation admission.
                        // A road with flag 0x10 (including adjacent elevated
                        // links) or a bridge/composite owner keeps its cubic
                        // height. KUID and distance to the ground do not decide.
                        // Bend every cell across its whole source path so raised
                        // roads also meet without rigid-cell corners/gaps.
                        foreach (SplineAssetMeshInfo mesh in emit)
                        {
                            BendRoadPiece(assets, stats, chainPts, chainArc,
                                chainLen, mesh, nextAt + tz0, terrain,
                                surfLocal, scale, 1f, 0f, extraYaw,
                                span, corridor, run.Kuid, network,
                                preserveRoadHeight, lift);
                            stats.RoadPieces++;
                        }
                        if (preserveRoadHeight[k]) stats.RoadAuthoredPieces++;
                        else stats.RoadConformedPieces++;
                        bent = true;
                    }
                    else if (conform)
                    {
                        float meshLen = MathF.Max(span, 0.5f);
                        Vector3 dirXZ = new(dir.X, 0f, dir.Z);
                        dirXZ = dirXZ.LengthSquared > 1e-8f
                            ? Vector3.Normalize(dirXZ) : Vector3.UnitZ;
                        Vector3 end = pos + dirXZ * meshLen;
                        float? h0 = terrain!.SampleHeight(pos.X, pos.Z);
                        float? h1 = terrain.SampleHeight(end.X, end.Z);
                        if (h0 is float t0 && h1 is float t1)
                        {
                            float surf = pos.Y + lift + surfLocal;
                            float gap0 = surf - t0;
                            float gap1 = surf - t1;
                            bool groundLevel =
                                (assets.NativeSplineIdentities && run.Kuid != "-1:20") ||
                                gap0 is >= -1.5f and <= 2.5f &&
                                gap1 is >= -1.5f and <= 2.5f;
                            RoadConformDump(assets, clazz, pos, gap0, gap1,
                                groundLevel, meshLen);
                            if (groundLevel && fix24)
                            {
                                float sx = 1f, tx = 0f;
                                if (corridor is not null &&
                                    !CorridorAdjust(corridor, assets, emit, pos,
                                        dir, scale, ref sx, ref tx, stats,
                                        run.Kuid, clazz, span, network))
                                {
                                    emitCount++;
                                    nextAt += period;
                                    continue;
                                }
                                foreach (SplineAssetMeshInfo mesh in emit)
                                {
                                    BendRoadPiece(assets, stats, chainPts, chainArc,
                                        chainLen, mesh, nextAt + tz0, terrain,
                                        surfLocal, scale, sx, tx, extraYaw,
                                        span, corridor, run.Kuid, network);
                                    switch (clazz)
                                    {
                                        case "road": stats.RoadPieces++; break;
                                        case "fence": stats.FencePieces++; break;
                                        case "wire": stats.WirePieces++; break;
                                        case "trees": stats.TreePieces++; break;
                                    }
                                }
                                stats.RoadConformedPieces++;
                                bent = true;
                            }
                            else if (groundLevel)
                            {
                                pos = new Vector3(pos.X,
                                    t0 + 0.05f - lift - surfLocal, pos.Z);
                                rot = Orient(dir, extraYaw,
                                    -MathF.Atan2(t1 - t0, meshLen));
                                stats.RoadConformedPieces++;
                            }
                        }
                    }
                    if (!bent)
                    {
                        Matrix4 model = Matrix4.CreateScale(scale) *
                                        rot * Matrix4.CreateTranslation(
                                            pos + new Vector3(0f, lift, 0f));
                        if (EmitChecked(assets, placements, stats, clazz, run.Kuid,
                                emit, ref model, pos, corridor, fix24, network))
                            switch (clazz)
                            {
                                case "road": stats.RoadPieces += emit.Count; break;
                                case "fence": stats.FencePieces += emit.Count; break;
                                case "wire": stats.WirePieces += emit.Count; break;
                                case "trees": stats.TreePieces += emit.Count; break;
                            }
                    }
                    emitCount++;
                    nextAt += period;
                }
                dist += len;
            }
            int lastRun = drawRun[chain[^2]];
            if (fittedFencePath is not null && lastRun >= 0 &&
                UsesNorthbayFenceFit98(assets, styles[lastRun].Kuid))
            {
                // The supported source fences declare the same upright mesh as their terminator.
                string kuid = styles[lastRun].Kuid;
                var posts = assets.SplineAssets[kuid].Meshes.Where(mesh => mesh.LengthM < .5f).ToList();
                Sample(fittedFencePath, chainLen, out Vector3 end, out Vector3 tangent);
                Matrix4 model = Orient(tangent) * Matrix4.CreateTranslation(end + new Vector3(0f, lift, 0f));
                if (EmitChecked(assets, placements, stats, clazz, kuid, posts, ref model, end, corridor, fix24, network))
                    stats.FencePieces += posts.Count;
            }
        }
        }
        finally{_roadBatch926=previousBatch926;batch926?.Dispose();}
    }

    /// <summary>Bind the already decoded native projection contract to exact
    /// road source edges. This only reads initial source ownership; no native
    /// resource/terrain loading event or route geometry is manufactured here.</summary>
    private static Dictionary<(int, int), bool>? RoadProjectionPreservation(
        SceneAssets assets, TrackData roads, SplineBuildStats stats)
    {
        if (!assets.NativeSplineIdentities || assets.AuthoredRoute is not { } source ||
            assets.AuthoredTerrain is not { } terrain ||
            assets.SourceBridgeSpecifications is not { } specs) return null;
        var policy = new NativeSourceProjection(source, terrain,
            NativeCompletionBindings93.BridgeInputs(assets,specs), terrain.Grids.Keys.ToHashSet());
        var result = new Dictionary<(int, int), bool>();
        var edgeIndex20261106=new SourceLinkEdgeIndex88(assets);
        foreach (LinkHandle link in assets.LinkHandles.Where(l => l.Class == "road"))
        {
            bool preserve = policy.Owners[link.Handle].PreservesCurve;
            foreach (int edge in TrackNetwork.ResolveHandleSourceEdges(assets, link.Handle, out _,edgeIndex20261106))
            {
                int a = (int)roads.Edges[edge * 2], b = (int)roads.Edges[edge * 2 + 1];
                var pair = (Math.Min(a, b), Math.Max(a, b));
                if (result.TryGetValue(pair, out bool previous) && previous != preserve)
                    throw new InvalidDataException($"Road edge {a}/{b} has contradictory native projection owners.");
                result[pair] = preserve;
            }
        }
        if (result.Count != roads.EdgeCount)
            throw new InvalidDataException($"Road projection binds {result.Count}/{roads.EdgeCount} source edges.");
        stats.Notes.Add($"native road projection: {result.Count} source edges, " +
            $"{result.Values.Count(v => v)} retain authored elevation");
        return result;
    }

    // Stretch the cable between upright supports. A rigid 250 m cable seat
    // cannot follow hills or reach the next support on a curved spline.
    // capStart98/capEnd98 (Claude, 2 Dec 2026): Surveyor emits one link per call. A link end that continues into the
    // same "other" style draws no initiator/terminator there, as Driver's welded chains never do.
    private static void BuildOtherSplines(SceneAssets assets,
        List<SplinePlacement> placements, SplineBuildStats stats, bool capStart98 = true, bool capEnd98 = true)
    {
        if (assets.Other is not { } spline) return;
        int[] runAt = RunLookup(spline.VertexCount, assets.OtherStyles);
        var sourceEnds = OtherSplineSourceEnds98(assets, spline);
        EmitRigidOtherSpans98(assets, spline, stats);
        foreach (List<int> chain in Chains(spline))
        {
            // Split mixed chains at the actual authored style boundary.
            int first = 0;
            while (first + 1 < chain.Count)
            {
                int run = runAt[chain[first]], last = first + 1;
                string kuid = assets.OtherStyles[run].Kuid;
                while (last + 1 < chain.Count && runAt[chain[last]] == run &&
                    sourceEnds.GetValueOrDefault((kuid, chain[last], chain[last - 1]))?.HasNeighbour != false &&
                    sourceEnds.GetValueOrDefault((kuid, chain[last], chain[last + 1]))?.HasNeighbour != false)
                    last++;
                List<int> section = chain.GetRange(first, last-first+1);
                first = last;
                SplineAssetInfo asset = assets.SplineAssets[kuid];
                if (asset.RigidLegacyOther98 || asset.LocalDistanceLod98 is not null) continue;
                if (asset.Roles.Count == 0)
                    throw new InvalidDataException($"Unrendered other spline {kuid}: no authored file roles");
                if (asset.Roles.TryGetValue("divider", out var divider) &&
                    asset.Roles.TryGetValue("body", out var cable) &&
                    divider.All(m => m.LengthM < asset.SegmentLengthM * .5f) &&
                    cable.All(m => m.LengthM >= asset.SegmentLengthM * .5f) &&
                    BuildWireChain(assets, spline, assets.OtherStyles, runAt,
                        section, placements, stats, "other")) continue;
                List<Vector3> path = section.Select(spline.Vertex).ToList();
                var firstSource = sourceEnds.GetValueOrDefault((kuid, section[0], section[1]));
                var lastSource = sourceEnds.GetValueOrDefault((kuid, section[^1], section[^2]));
                bool reversed98 = (firstSource?.AtStart, lastSource?.AtStart) switch
                {
                    (false, true or null) or (null, true) => true,
                    (null, null) => LegacyOtherSplineReversed98(assets.LinkHandles, kuid, path),
                    _ => false,
                };
                if (reversed98)
                {
                    path.Reverse();
                    (firstSource, lastSource) = (lastSource, firstSource);
                }
                bool? firstIsSourceStart = firstSource?.AtStart, lastIsSourceStart = lastSource?.AtStart;
                float length = PolylineLength(path), seat = 0;
                if (length < .01f) continue;
                void Module(List<SplineAssetMeshInfo> meshes, float at, float span, bool outwardEnd = false)
                {
                    (float fitSpan, float fitAnchor) = ModuleFitBasis(assets, meshes);
                    foreach (var mesh in meshes)
                    {
                        BendModule(assets, stats, path, length, mesh, at, fitAnchor, 0,
                            lift: 0, longitudinalScale: span / MathF.Max(fitSpan,.001f),
                            reverseRun: outwardEnd, reverseAnchor: fitAnchor + fitSpan);
                        stats.OtherPieces++;
                    }
                }
                List<SplineAssetMeshInfo> body = asset.Roles.GetValueOrDefault("body") ?? new();
                // A style without a repeating body keeps both authored ends.
                bool openStart98 = body.Count == 0 ||
                    (reversed98 ? capEnd98 : capStart98) && firstSource?.HasNeighbour != true;
                bool openEnd98 = body.Count == 0 ||
                    (reversed98 ? capStart98 : capEnd98) && lastSource?.HasNeighbour != true;
                var initiator = asset.Roles.GetValueOrDefault("initiator");
                var terminator = asset.Roles.GetValueOrDefault("terminator");
                var start = openStart98 ? (firstIsSourceStart == false ? terminator : initiator) : null;
                var end = openEnd98 ? (lastIsSourceStart == true ? initiator : terminator) : null;
                // A terminator authored behind its origin points outward from the positive-run body.
                var endBasis = ModuleFitBasis(assets, terminator ?? []);
                var bodyBasis = ModuleFitBasis(assets, body);
                bool terminatorOutward = endBasis.Anchor + endBasis.Span * .5f < 0 &&
                                         bodyBasis.Anchor + bodyBasis.Span * .5f > 0;
                float period = MathF.Max(asset.SegmentLengthM,.1f);
                float startCap = start is { Count: > 0 } ? MathF.Min(ModuleFitBasis(assets,start).Span,length*.5f) : 0;
                float endCap = end is { Count: > 0 } ? MathF.Min(ModuleFitBasis(assets,end).Span,length*.5f) : 0;
                if (start is { Count: > 0 })
                {
                    Module(start, 0, startCap, firstIsSourceStart == false && !terminatorOutward);
                    seat = startCap;
                }
                float endAt = MathF.Max(seat,length-endCap);
                if (body.Count == 0 && endAt > seat+.01f)
                    throw new InvalidDataException($"Other spline {kuid}: missing repeating body");
                int count = Math.Max(1,(int)MathF.Ceiling((endAt-seat)/period));
                float step = (endAt-seat)/count;
                for (int i=0; i<count && step>.001f; i++) Module(body,seat+i*step,step);
                if (end is { Count: > 0 })
                    Module(end, endAt, length - endAt, lastIsSourceStart == true || terminatorOutward);
                stats.Notes.Add($"other {kuid}: authored roles, full {length:F1} m section");
            }
        }
    }

    private static void EmitRigidOtherSpans98(SceneAssets assets, TrackData bank, SplineBuildStats stats)
    {
        if (!assets.SplineAssets.Values.Any(asset => asset.RigidLegacyOther98)) return;
        foreach (var link in assets.LinkHandles)
        {
            if (link.Class != "other" || !assets.SplineAssets.TryGetValue(link.Kuid, out var asset) ||
                !asset.RigidLegacyOther98)
                continue;
            if (!assets.SourceLinkPaths.TryGetValue(link.Handle, out var path) || path.Length < 2 ||
                path.Any(vertex => (uint)vertex >= (uint)bank.VertexCount))
                throw new InvalidDataException($"Rigid spline handle {link.Handle} has no native path.");
            var points = path.Select(bank.Vertex).ToList();
            var start = new Vector3(link.A[0], link.A[1], link.A[2]);
            var end = new Vector3(link.B[0], link.B[1], link.B[2]);
            if ((points[0] - start).Length >= .01f || (points[^1] - end).Length >= .01f)
            {
                if ((points[^1] - start).Length >= .01f || (points[0] - end).Length >= .01f)
                    throw new InvalidDataException($"Rigid spline handle {link.Handle} has different native endpoints.");
                points.Reverse();
            }
            bool openStart = true, openEnd = true;
            if (asset.Roles.ContainsKey("initiator") || asset.Roles.ContainsKey("terminator"))
            {
                if (assets.AuthoredRoute is not { } route || !route.Links.TryGetValue(link.Handle, out var native) ||
                    native.Kuid != link.Kuid || native.Start != link.KnotA || native.End != link.KnotB)
                    throw new InvalidDataException($"Rigid spline handle {link.Handle} has no native endpoint ownership.");
                openStart = !HasOtherSplineNeighbour98(route, native.Start, link.Handle);
                openEnd = !HasOtherSplineNeighbour98(route, native.End, link.Handle);
            }
            // ANG1 TrackStretch seats cells over each native span, including spans joined at a shared knot.
            EmitImportedClassSpline98(assets, stats, asset, points, null, 0f, false, null, null, openStart, openEnd);
        }
    }

    private readonly record struct OtherSplineSourceEnd98(bool AtStart, bool? HasNeighbour);

    private static Dictionary<(string Style, int End, int Neighbour), OtherSplineSourceEnd98?> OtherSplineSourceEnds98(
        SceneAssets assets, TrackData bank)
    {
        var ends = new Dictionary<(string, int, int), OtherSplineSourceEnd98?>();
        var route = assets.AuthoredRoute;
        foreach (var link in assets.LinkHandles)
        {
            if (link.Class != "other" || !assets.SplineAssets.TryGetValue(link.Kuid, out var asset) ||
                !(asset.Roles.ContainsKey("initiator") || asset.Roles.ContainsKey("terminator")) ||
                !assets.SourceLinkPaths.TryGetValue(link.Handle, out var path) || path.Length < 2 ||
                (uint)path[0] >= (uint)bank.VertexCount || (uint)path[1] >= (uint)bank.VertexCount ||
                (uint)path[^1] >= (uint)bank.VertexCount || (uint)path[^2] >= (uint)bank.VertexCount)
                continue;
            var first = bank.Vertex(path[0]);
            var last = bank.Vertex(path[^1]);
            var a = new Vector3(link.A[0], link.A[1], link.A[2]);
            var b = new Vector3(link.B[0], link.B[1], link.B[2]);
            bool forward = (first - a).Length < .01f && (last - b).Length < .01f;
            bool backward = (first - b).Length < .01f && (last - a).Length < .01f;
            if (forward == backward) continue;
            bool hasExactOwner = route is not null && route.Links.TryGetValue(link.Handle, out var native) &&
                native.Kuid == link.Kuid && native.Start == link.KnotA && native.End == link.KnotB;
            bool? before = hasExactOwner ? HasOtherSplineNeighbour98(route!, (uint)link.KnotA, link.Handle) : null;
            bool? after = hasExactOwner ? HasOtherSplineNeighbour98(route!, (uint)link.KnotB, link.Handle) : null;
            Add((link.Kuid, path[0], path[1]), new(forward, forward ? before : after));
            Add((link.Kuid, path[^1], path[^2]), new(backward, backward ? before : after));
        }
        return ends;


        void Add((string, int, int) key, OtherSplineSourceEnd98 end)
        {
            if (!ends.TryAdd(key, end) && ends[key] != end) ends[key] = null;
        }
    }

    private static bool HasOtherSplineNeighbour98(AuthoredRouteData route, uint knotId, uint handle) =>
        route.Knots.TryGetValue(knotId, out var knot) && knot.Handles.Contains(handle) &&
        NativeJunctionController.SelectExit(knot, knot.SelectedBranch, handle) is uint selected &&
        route.Links.TryGetValue(selected, out var neighbour) &&
        (neighbour.Start == knotId || neighbour.End == knotId);

    private static bool LegacyOtherSplineReversed98(List<LinkHandle> handles, string style, List<Vector3> path)
    {
        bool backward = false;
        foreach (var handle in handles)
        {
            if (handle.Class != "other" || handle.Kuid != style) continue;
            var a = new Vector3(handle.A[0], handle.A[1], handle.A[2]);
            var b = new Vector3(handle.B[0], handle.B[1], handle.B[2]);
            if ((a - path[0]).Length < .01f && (b - path[^1]).Length < .01f) return false;
            backward |= (b - path[0]).Length < .01f && (a - path[^1]).Length < .01f;
        }
        return backward;
    }

    // Fit the repeating surface to its cell. A minority of parts can overhang
    // that surface (for example fence posts); their bounds must not shrink it.
    private static (float Span, float Anchor) ModuleFitBasis(SceneAssets assets,
        List<SplineAssetMeshInfo> group)
    {
        var runs = new List<(float Span, float Lo)>();
        foreach (SplineAssetMeshInfo mesh in group)
        {
            int axis = MeshRunAxis(assets, mesh, out float runLen);
            MeshData data = assets.Meshes[mesh.MeshId];
            float centre = axis switch
            {
                0 => (data.AabbMin.X + data.AabbMax.X) * .5f,
                1 => (data.AabbMin.Y + data.AabbMax.Y) * .5f,
                _ => (data.AabbMin.Z + data.AabbMax.Z) * .5f,
            };
            runs.Add((runLen, centre - runLen * .5f));
        }
        runs.Sort((a, b) => a.Span != b.Span
            ? a.Span.CompareTo(b.Span) : a.Lo.CompareTo(b.Lo));
        return runs.Count == 0 ? (1f, 0f) : runs[runs.Count / 2];
    }

    private static bool BuildWireChain(SceneAssets assets, TrackData spline,
        List<SplineStyleRun> styles, int[] runAt, List<int> chain,
        List<SplinePlacement> placements, SplineBuildStats stats, string clazz = "wire")
    {
        string kuid = styles[runAt[chain[0]]].Kuid;
        if (chain.Any(v => styles[runAt[v]].Kuid != kuid) ||
            !assets.SplineAssets.TryGetValue(kuid, out SplineAssetInfo? asset))
            return false;
        var path = chain.Select(spline.Vertex).ToList();
        float length = PolylineLength(path);
        if (length < 0.01f) return true;
        float repeat = MathF.Max(asset.SegmentLengthM, 1f);
        var supports = asset.Meshes.Where(m => m.LengthM < repeat * 0.5f).ToList();
        var cables = asset.Meshes.Where(m => m.LengthM >= repeat * 0.5f).ToList();
        if (supports.Count == 0 || cables.Count == 0) return false;
        int count = Math.Max(1, (int)MathF.Ceiling(length / repeat));
        float step = length / count;
        var seats = new Vector3[count + 1];
        var rights = new Vector3[count + 1];
        for (int i = 0; i <= count; i++)
        {
            Sample(path, step * i, out Vector3 p, out Vector3 d);
            // These are ground-level pole/pylon assets. Seat the support on
            // the same triangles that the terrain renderer draws.
            p.Y = assets.Terrain.SampleSurfaceHeight(p.X, p.Z) ?? p.Y;
            float yaw = MathF.Atan2(d.X, d.Z);
            Matrix4 rotation = Matrix4.CreateRotationY(yaw);
            seats[i] = p;
            rights[i] = new Vector3(MathF.Cos(yaw), 0f, -MathF.Sin(yaw));
            Matrix4 model = rotation * Matrix4.CreateTranslation(p);
            foreach (SplineAssetMeshInfo support in supports)
            {
                Add(assets, placements, support.MeshId, model, clazz, kuid);
                stats.WirePieces++;
                if (clazz == "other") stats.OtherPieces++;
            }
        }
        for (int i = 0; i < count; i++)
        {
            foreach (SplineAssetMeshInfo cable in cables)
            {
                MeshData src = assets.Meshes[cable.MeshId];
                (List<float> verts, List<uint> indices) = stats.BentBucket(src.MaterialId,seats[i]);
                uint first = (uint)(verts.Count / 8);
                float sourceLength = MathF.Max(src.AabbMax.Z - src.AabbMin.Z, 0.001f);
                for (int v = 0; v < src.VertexCount; v++)
                {
                    int f = v * 8;
                    float t = Math.Clamp((src.Vertices[f+2] - src.AabbMin.Z) / sourceLength, 0f, 1f);
                    Sample(path, step * (i+t), out Vector3 p, out _);
                    Vector3 right = Vector3.Lerp(rights[i], rights[i+1], t).Normalized();
                    p.Y = seats[i].Y + (seats[i+1].Y-seats[i].Y)*t + src.Vertices[f+1];
                    p += right * src.Vertices[f];
                    Vector3 n = right * src.Vertices[f+3] + Vector3.UnitY * src.Vertices[f+4] +
                        new Vector3(-right.Z, 0f, right.X) * src.Vertices[f+5];
                    verts.Add(p.X); verts.Add(p.Y); verts.Add(p.Z);
                    verts.Add(n.X); verts.Add(n.Y); verts.Add(n.Z);
                    verts.Add(src.Vertices[f+6]); verts.Add(src.Vertices[f+7]);
                }
                foreach (uint index in src.Indices) indices.Add(first + index);
                stats.WirePieces++;
                if (clazz == "other") stats.OtherPieces++;
            }
        }
        stats.Notes.Add($"wire {kuid}: {count} stretched spans, {count+1} upright supports, full {length:F1} m chain");
        return true;
    }

    private enum GroupKind
    {
        Start,
        Middle,
        End,
    }

    /// <summary>
    /// fix24: role of a mesh group along a run. Bridge-style names win
    /// (_start/_endf vs _end/_endb); otherwise a sub-0.5 m "cap" mesh sitting
    /// at the group's run extreme marks that extreme as the capped end
    /// (hedge_4ms caps at run start, hedge_4me at run end, hedge_4mr plain).
    /// </summary>
    private static GroupKind GroupRole(SceneAssets assets,
        List<SplineAssetMeshInfo> group)
    {
        string name = BaseName(group[0].File);
        if (name.EndsWith("_start", StringComparison.OrdinalIgnoreCase) ||
            name.EndsWith("_endf", StringComparison.OrdinalIgnoreCase))
            return GroupKind.Start;
        if (name.EndsWith("_end", StringComparison.OrdinalIgnoreCase) ||
            name.EndsWith("_endb", StringComparison.OrdinalIgnoreCase) ||
            name.EndsWith("_end_start", StringComparison.OrdinalIgnoreCase))
            return GroupKind.End;
        (float z0, float z1) = EmitRunSpan(assets, group);
        bool capLow = false, capHigh = false;
        foreach (SplineAssetMeshInfo m in group)
        {
            if (m.LengthM >= 0.5f)
                continue;
            MeshData md = assets.Meshes[m.MeshId];
            float c = (md.AabbMin.Z + md.AabbMax.Z) * 0.5f;
            if (c <= z0 + 0.25f)
                capLow = true;
            if (c >= z1 - 0.25f)
                capHigh = true;
        }
        if (capLow && !capHigh)
            return GroupKind.Start;
        if (capHigh && !capLow)
            return GroupKind.End;
        return GroupKind.Middle;
    }

    /// <summary>Middle variant whose own repeat length is closest to the
    /// asset's declared segment length.</summary>
    private static List<SplineAssetMeshInfo> ClosestToSegment(SceneAssets assets,
        List<List<SplineAssetMeshInfo>> groups, float segment)
    {
        float target = segment > 0.5f ? segment : GroupMaxLength(groups[0]);
        List<SplineAssetMeshInfo> best = groups[0];
        float bestErr = float.MaxValue;
        foreach (List<SplineAssetMeshInfo> g in groups)
        {
            float err = MathF.Abs(GroupMaxLength(g) - target);
            if (err < bestErr)
            {
                best = g;
                bestErr = err;
            }
        }
        return best;
    }

    /// <summary>
    /// fix24: per-mesh run axis. The run axis is the AABB axis whose extent
    /// matches the mesh's declared segment length (a mesh authored along local
    /// X must not be laid across the chain). Falls back to Z (the catalog
    /// convention) and reports every non-Z run axis through
    /// <see cref="SplineBuildStats.Notes"/>. Note the dominant EXTENT axis is
    /// NOT the run axis for road slabs (7.9 m wide vs 5 m long) or pylons
    /// (34 m tall vs 6 m long) - width/height must never be oriented along the
    /// chain.
    /// </summary>
    private static int MeshRunAxis(SceneAssets assets, SplineAssetMeshInfo mesh,
        out float runLen)
    {
        MeshData md = assets.Meshes[mesh.MeshId];
        var ext = md.AabbMax - md.AabbMin;
        runLen = ext.Z;
        if (mesh.LengthM <= 0.05f)
            return 2;
        float best = MathF.Abs(ext.Z - mesh.LengthM);
        int axis = 2;
        if (MathF.Abs(ext.X - mesh.LengthM) < best - 1e-3f)
        {
            best = MathF.Abs(ext.X - mesh.LengthM);
            axis = 0;
            runLen = ext.X;
        }
        if (MathF.Abs(ext.Y - mesh.LengthM) < best - 1e-3f)
        {
            axis = 1;
            runLen = ext.Y;
        }
        return axis;
    }

    /// <summary>Maps a mesh's run axis onto local +Z (identity for Z-run).</summary>
    private static Matrix4 AxisFixup(int axis) => axis switch
    {
        0 => Matrix4.CreateRotationY(-MathF.PI / 2f),
        1 => Matrix4.CreateRotationX(MathF.PI / 2f),
        _ => Matrix4.Identity,
    };

    /// <summary>Run-axis span [z0, z1] of a set of meshes about the seat.</summary>
    private static (float Z0, float Z1) EmitRunSpan(SceneAssets assets,
        List<SplineAssetMeshInfo> emit)
    {
        float lo = float.MaxValue, hi = float.MinValue;
        foreach (SplineAssetMeshInfo m in emit)
        {
            int axis = MeshRunAxis(assets, m, out float runLen);
            MeshData md = assets.Meshes[m.MeshId];
            float c = axis switch
            {
                0 => (md.AabbMin.X + md.AabbMax.X) * 0.5f,
                1 => (md.AabbMin.Y + md.AabbMax.Y) * 0.5f,
                _ => (md.AabbMin.Z + md.AabbMax.Z) * 0.5f,
            };
            lo = MathF.Min(lo, c - runLen * 0.5f);
            hi = MathF.Max(hi, c + runLen * 0.5f);
        }
        return lo <= hi ? (lo, hi) : (0f, 0f);
    }

    /// <summary>
    /// fix24 corridor gate: measure the piece's world footprint against the
    /// rail corridor and either keep it, shrink it clear (sx/tx along the
    /// chain's lateral axis) or suppress it. Returns false when suppressed.
    /// </summary>
    private static bool EmitChecked(SceneAssets assets,
        List<SplinePlacement> placements, SplineBuildStats stats, string clazz,
        string kuid, List<SplineAssetMeshInfo> emit, ref Matrix4 model,
        Vector3 pos, CorridorScan? corridor, bool fix24, TrackNetwork? network)
    {
        if (corridor is null || !fix24 || assets.NativeSplineIdentities)
        {
            foreach (SplineAssetMeshInfo mesh in emit)
                Add(assets, placements, mesh.MeshId, model, clazz, kuid);
            return true;
        }
        // report 51: a drive-verdict link keeps its authored source mesh on
        // the rail alignment; the corridor gate must not clip it away.
        if (OnDriveEdge(assets, network, pos))
        {
            stats.CorridorRows.Add(new CorridorScan.Row
            {
                Class = clazz,
                Kuid = kuid,
                Mesh = assets.Meshes[emit[0].MeshId].Name,
                Pos = new[] { pos.X, pos.Y, pos.Z },
                MinLateral = 0f,
                Verdict = "legit-drive",
                Action = "kept",
                Note = "source mesh kept on a drive-verdict link (vanilla " +
                       "style KUID decides the render; report 41/51)",
            });
            foreach (SplineAssetMeshInfo mesh in emit)
                Add(assets, placements, mesh.MeshId, model, clazz, kuid);
            return true;
        }
        float x0 = float.MaxValue, x1 = float.MinValue;
        foreach (SplineAssetMeshInfo m in emit)
        {
            MeshData md = assets.Meshes[m.MeshId];
            x0 = MathF.Min(x0, md.AabbMin.X);
            x1 = MathF.Max(x1, md.AabbMax.X);
        }
        for (int attempt = 0; attempt < 2; attempt++)
        {
            Vector3 wmin = new(float.MaxValue), wmax = new(float.MinValue);
            foreach (SplineAssetMeshInfo mesh in emit)
            {
                MeshData md = assets.Meshes[mesh.MeshId];
                Matrix4 drawnModel =
                    AxisFixup(MeshRunAxis(assets, mesh, out _)) * model;
                (Vector3 lo2, Vector3 hi2) = TransformAabb(
                    md.AabbMin, md.AabbMax, drawnModel);
                wmin = Vector3.ComponentMin(wmin, lo2);
                wmax = Vector3.ComponentMax(wmax, hi2);
            }
            float d = corridor.FootprintDistance(wmin, wmax, out Vector2 closest,
                out float railY);
            bool overhead = wmin.Y > railY + CorridorScan.OverheadClearanceM;
            if (d >= CorridorScan.CorridorM || overhead)
            {
                if (overhead && d < CorridorScan.CorridorM)
                    stats.CorridorOverhead++;
                foreach (SplineAssetMeshInfo mesh in emit)
                    Add(assets, placements, mesh.MeshId,
                        AxisFixup(MeshRunAxis(assets, mesh, out _)) * model,
                        clazz, kuid);
                return true;
            }
            var mid = new Vector2((wmin.X + wmax.X) * 0.5f, (wmin.Z + wmax.Z) * 0.5f);
            if (clazz == "road" && corridor.NearCrossing(mid, 8f))
            {
                stats.CorridorLegit++;
                foreach (SplineAssetMeshInfo mesh in emit)
                    Add(assets, placements, mesh.MeshId,
                        AxisFixup(MeshRunAxis(assets, mesh, out _)) * model,
                        clazz, kuid);
                return true;
            }
            // Road pieces meeting a rail stub end are termini, but only when
            // the piece itself stays clear of the rails: the old 6 m rule kept
            // asphalt pieces centred on the stub (report 48's defect+kept rows
            // at (670.8,-1737.4), (666.6,-1832.5), (676.6,-1961.9),
            // (-429.5,-2467.6), (-364.6,-2464.4), (64,-290)). A platform
            // fence is kept only when its actual centre is outside the rail
            // corridor (report 48).
            float midDistance = corridor.PointDistance(mid);
            bool railEndRoad = clazz == "road" && corridor.NearRailEnd(mid, 6f) &&
                               midDistance >= CorridorScan.CorridorM;
            bool platformFence = clazz == "fence" && kuid == "-12:401" &&
                                 midDistance >= CorridorScan.CorridorM;
            if (railEndRoad || platformFence)
            {
                stats.CorridorEndKeep++;
                stats.CorridorRows.Add(new CorridorScan.Row
                {
                    Class = clazz,
                    Kuid = kuid,
                    Mesh = assets.Meshes[emit[0].MeshId].Name,
                    Pos = new[] { pos.X, pos.Y, pos.Z },
                    MinLateral = d,
                    Verdict = "legit",
                    Action = "kept",
                    Note = railEndRoad
                        ? "road piece at a rail stub end, centre " +
                          $"{midDistance:F2} m clear of the rails (report 47/51)"
                        : "platform-edge fence centre clears the rail corridor " +
                          "(report 48)",
                });
                foreach (SplineAssetMeshInfo mesh in emit)
                    Add(assets, placements, mesh.MeshId,
                        AxisFixup(MeshRunAxis(assets, mesh, out _)) * model,
                        clazz, kuid);
                return true;
            }
            if (attempt == 1)
                break;
            // shrink clear: keep the part of the lateral run outside the
            // corridor on the far side of the nearest rail sample.
            Vector3 right = Vector3.Normalize(new Vector3(model.M11, model.M12, model.M13));
            float lat = (closest.X - pos.X) * right.X + (closest.Y - pos.Z) * right.Z;
            float edge = CorridorScan.CorridorM + CorridorScan.ClipMarginM;
            float inLo = lat - edge, inHi = lat + edge;
            float leftW = inLo - x0, rightW = x1 - inHi;
            float keepLo, keepHi;
            if (leftW >= rightW && leftW > 0f)
            {
                keepLo = x0;
                keepHi = MathF.Min(x1, inLo);
            }
            else
            {
                keepLo = MathF.Max(x0, inHi);
                keepHi = x1;
            }
            float width = keepHi - keepLo;
            if (width < 2f || width < (x1 - x0) * 0.25f)
                break;
            float sx = width / MathF.Max(1e-3f, x1 - x0);
            float tx = keepLo - sx * x0;
            model = Matrix4.CreateScale(sx, 1f, 1f) *
                    Matrix4.CreateTranslation(tx, 0f, 0f) * model;
            stats.CorridorClipped++;
            stats.CorridorRows.Add(new CorridorScan.Row
            {
                Class = clazz,
                Kuid = kuid,
                Mesh = assets.Meshes[emit[0].MeshId].Name,
                Pos = new[] { pos.X, pos.Y, pos.Z },
                MinLateral = d,
                Verdict = "defect",
                Action = "clipped",
                Note = "footprint shrank clear of the rail corridor " +
                       $"(kept {width:F1} m of {x1 - x0:F1} m lateral)",
            });
        }
        stats.CorridorDropped++;
        stats.CorridorRows.Add(new CorridorScan.Row
        {
            Class = clazz,
            Kuid = kuid,
            Mesh = assets.Meshes[emit[0].MeshId].Name,
            Pos = new[] { pos.X, pos.Y, pos.Z },
            MinLateral = 0f,
            Verdict = "defect",
            Action = "dropped",
            Note = "non-rail piece could not be placed clear of the rail corridor",
        });
        return false;
    }

    /// <summary>Corridor gate for the bent road path (lateral scale/shift of
    /// the vertex x). Tests the piece's full XZ footprint (run span x lateral
    /// extent) against the rail corridor; game-authored level-crossing spans
    /// near a roadâˆ©rail crossing point are kept. Returns false when the piece
    /// must be suppressed.</summary>
    private static bool CorridorAdjust(CorridorScan corridor, SceneAssets assets,
        List<SplineAssetMeshInfo> emit, Vector3 pos, Vector3 dir, float scale,
        ref float sx, ref float tx, SplineBuildStats stats, string kuid,
        string clazz, float runLen, TrackNetwork? network)
    {
        if (assets.NativeSplineIdentities)
            return true;
        // report 51: a drive-verdict link keeps its authored source mesh on
        // the rail alignment (h221/h274 Road_UK); do not clip it.
        if (OnDriveEdge(assets, network, pos))
        {
            stats.CorridorRows.Add(new CorridorScan.Row
            {
                Class = clazz,
                Kuid = kuid,
                Mesh = assets.Meshes[emit[0].MeshId].Name,
                Pos = new[] { pos.X, pos.Y, pos.Z },
                MinLateral = 0f,
                Verdict = "legit-drive",
                Action = "kept",
                Note = "bent source mesh kept on a drive-verdict link (vanilla " +
                       "style KUID decides the render; report 41/51)",
            });
            return true;
        }
        float x0 = float.MaxValue, x1 = float.MinValue;
        foreach (SplineAssetMeshInfo m in emit)
        {
            MeshData md = assets.Meshes[m.MeshId];
            x0 = MathF.Min(x0, md.AabbMin.X);
            x1 = MathF.Max(x1, md.AabbMax.X);
        }
        x0 *= scale;
        x1 *= scale;
        runLen = MathF.Max(runLen, 0.5f);
        Vector3 dirXZ = new(dir.X, 0f, dir.Z);
        dirXZ = dirXZ.LengthSquared > 1e-8f ? Vector3.Normalize(dirXZ) : Vector3.UnitZ;
        var right = Vector3.Normalize(new Vector3(dir.Z, 0f, -dir.X));

        (Vector3 WMin, Vector3 WMax) Footprint(float lo, float hi)
        {
            Vector3 a = pos + right * lo;
            Vector3 b = pos + right * hi;
            Vector3 c = a + dirXZ * runLen;
            Vector3 d2 = b + dirXZ * runLen;
            Vector3 wmin = Vector3.ComponentMin(Vector3.ComponentMin(a, b),
                Vector3.ComponentMin(c, d2));
            Vector3 wmax = Vector3.ComponentMax(Vector3.ComponentMax(a, b),
                Vector3.ComponentMax(c, d2));
            return (wmin, wmax);
        }

        (Vector3 wm, Vector3 wx) = Footprint(x0, x1);
        float dd = corridor.FootprintDistance(wm, wx, out Vector2 closest,
            out float railY);
        if (dd >= CorridorScan.CorridorM)
            return true;
        if (wm.Y > railY + CorridorScan.OverheadClearanceM)
        {
            stats.CorridorOverhead++;
            return true;
        }
        if (corridor.NearCrossing(new Vector2(pos.X, pos.Z), 8f))
        {
            stats.CorridorLegit++;
            stats.CorridorRows.Add(new CorridorScan.Row
            {
                Class = clazz,
                Kuid = kuid,
                Mesh = assets.Meshes[emit[0].MeshId].Name,
                Pos = new[] { pos.X, pos.Y, pos.Z },
                MinLateral = dd,
                Verdict = "legit-level-crossing",
                Action = "kept",
                Note = "game-authored crossing span: a road chain transversally " +
                       "crosses a rail edge here (mapfile.trk link topology; " +
                       "mobile editor crossing markers at the yard)",
            });
            return true;
        }
        // report 47/51: bent road pieces meeting a rail stub end are termini
        // only when the piece centre stays clear of the rail centreline
        // (report 48's defect+kept rows at (-364.4,-2468.4), (672.7,-1962),
        // (663.3,-1838) were kept at 0.0-0.8 m from the rails).
        var bendMid = new Vector2((wm.X + wx.X) * 0.5f, (wm.Z + wx.Z) * 0.5f);
        if (clazz == "road" && corridor.NearRailEnd(bendMid, 6f) &&
            corridor.PointDistance(bendMid) >= CorridorScan.CorridorM)
        {
            stats.CorridorEndKeep++;
            stats.CorridorRows.Add(new CorridorScan.Row
            {
                Class = clazz,
                Kuid = kuid,
                Mesh = assets.Meshes[emit[0].MeshId].Name,
                Pos = new[] { pos.X, pos.Y, pos.Z },
                MinLateral = dd,
                Verdict = "legit",
                Action = "kept",
                Note = "road piece at a rail stub end, centre clear of the " +
                       "rails (report 47/51)",
            });
            return true;
        }
        float lat = (closest.X - pos.X) * right.X + (closest.Y - pos.Z) * right.Z;
        float edge = CorridorScan.CorridorM + CorridorScan.ClipMarginM;
        float inLo = lat - edge, inHi = lat + edge;
        float leftW = inLo - x0, rightW = x1 - inHi;
        float keepLo, keepHi;
        if (leftW >= rightW && leftW > 0f)
        {
            keepLo = x0;
            keepHi = MathF.Min(x1, inLo);
        }
        else
        {
            keepLo = MathF.Max(x0, inHi);
            keepHi = x1;
        }
        float width = keepHi - keepLo;
        (Vector3 km, Vector3 kx) = Footprint(keepLo, keepHi);
        float d2 = corridor.FootprintDistance(km, kx, out _);
        if (width < 2f || width < (x1 - x0) * 0.25f || d2 < CorridorScan.CorridorM)
        {
            stats.CorridorDropped++;
            stats.CorridorRows.Add(new CorridorScan.Row
            {
                Class = clazz,
                Kuid = kuid,
                Mesh = assets.Meshes[emit[0].MeshId].Name,
                Pos = new[] { pos.X, pos.Y, pos.Z },
                MinLateral = dd,
                Verdict = "defect",
                Action = "dropped",
                Note = "road piece could not be placed clear of the rail corridor",
            });
            return false;
        }
        sx = width / MathF.Max(1e-3f, x1 - x0);
        tx = keepLo - sx * x0;
        stats.CorridorClipped++;
        stats.CorridorRows.Add(new CorridorScan.Row
        {
            Class = clazz,
            Kuid = kuid,
            Mesh = assets.Meshes[emit[0].MeshId].Name,
            Pos = new[] { pos.X, pos.Y, pos.Z },
            MinLateral = dd,
            Verdict = "defect",
            Action = "clipped",
            Note = $"road footprint shrank clear of the corridor (kept {width:F1} m)",
        });
        return true;
    }

    /// <summary>
    /// report 37 (fix24): skin one road ground-paint piece onto the terrain.
    /// Every vertex keeps its local cross-section (x right, y up) but its local
    /// Z becomes chain arc length from the seat and its world height follows
    /// the terrain sample at the vertex's own XZ, so consecutive pieces share
    /// seam heights and nothing floats (the two-sample rigid conform left
    /// corner gaps and pitch steps on rough ground).
    /// </summary>
    private static void BendRoadPiece(SceneAssets assets, SplineBuildStats stats,
        Vector3[] chainPts, float[] chainArc, float chainLen,
        SplineAssetMeshInfo info, float seat, TerrainData terrain,
        float surfLocal, float scale, float sx, float tx, float extraYaw,
        float span, CorridorScan? corridor, string kuid, TrackNetwork? network,
        bool[]? preserveHeight = null, float lift = RoadLift, float? sourceOrigin = null, float? sourceSpan = null,
        LegacyBentRoadSpan98? exactRoad = null)
    {
        if(_roadBatch926 is{}batch)
        {
            int index=Array.BinarySearch(chainArc,seat);if(index<0)index=~index-1;
            batch.Add(local=>BendRoadPieceCore926(assets,local,chainPts,chainArc,chainLen,info,seat,terrain,surfLocal,scale,sx,tx,extraYaw,span,corridor,kuid,network,preserveHeight,lift,sourceOrigin,sourceSpan,exactRoad),assets.Meshes[info.MeshId].MaterialId,chainPts[Math.Clamp(index,0,chainPts.Length-1)]);return;
        }
        BendRoadPieceCore926(assets,stats,chainPts,chainArc,chainLen,info,seat,terrain,surfLocal,scale,sx,tx,extraYaw,span,corridor,kuid,network,preserveHeight,lift,sourceOrigin,sourceSpan,exactRoad);
    }

    private struct RoadSubdivisionVertex98((Vector3 P, Vector3 N, Vector2 Uv) source)
    {
        internal readonly (Vector3 P, Vector3 N, Vector2 Uv) Source = source;
        internal TerrainSplineConformer.Vertex Transformed;
        internal bool HasTransform;
    }

    private static void BendRoadPieceCore926(SceneAssets assets, SplineBuildStats stats,
        Vector3[] chainPts, float[] chainArc, float chainLen,
        SplineAssetMeshInfo info, float seat, TerrainData terrain,
        float surfLocal, float scale, float sx, float tx, float extraYaw,
        float span, CorridorScan? corridor, string kuid, TrackNetwork? network,
        bool[]? preserveHeight = null, float lift = RoadLift, float? sourceOrigin = null, float? sourceSpan = null,
        LegacyBentRoadSpan98? exactRoad = null)
    {
        MeshData src = assets.Meshes[info.MeshId];
        int sourceOriginIndex922=Array.BinarySearch(chainArc,seat);if(sourceOriginIndex922<0)sourceOriginIndex922=~sourceOriginIndex922-1;
        (List<float> verts, List<uint> indices) = stats.BentBucket(src.MaterialId,chainPts[Math.Clamp(sourceOriginIndex922,0,chainPts.Length-1)]);
        float z0 = sourceOrigin ?? src.AabbMin.Z;
        float zLen = sourceSpan ?? MathF.Max(1e-3f, src.AabbMax.Z - z0);
        int cn = chainPts.Length;
        float yawBase = extraYaw;
        int firstFloat = verts.Count;
        int firstIndex = indices.Count;
        float groundedOffset = assets.NativeSplineIdentities
            ? assets.SplineAssets[kuid].GroundedOffsetM ??
                throw new InvalidDataException($"Native road {kuid} has no source grounded offset.")
            : 0f;
        (Vector3 P, Vector3 N, Vector2 Uv) Read(uint v)
        {
            int k = (int)v * 8;
            return (new(src.Vertices[k],src.Vertices[k+1],src.Vertices[k+2]),
                    new(src.Vertices[k+3],src.Vertices[k+4],src.Vertices[k+5]),
                    new(src.Vertices[k+6],src.Vertices[k+7]));
        }
        TerrainSplineConformer.Vertex Transform((Vector3 P, Vector3 N, Vector2 Uv) local)
        {
            float x = local.P.X * scale;
            float y = local.P.Y * scale;
            float z = (local.P.Z - z0) * (span / zLen);
            float arc = Math.Clamp(seat + z, 0f, MathF.Max(0f, chainLen));
            // chain frame at arc (XZ), terrain height at the vertex's XZ
            int ck = ChainSegment20261106(chainArc,cn,arc);
            Vector3 ca = chainPts[ck];
            Vector3 cb = chainPts[Math.Min(ck + 1, cn - 1)];
            Vector3 cd = cb - ca;
            float clen = cd.Length;
            float ct = clen > 1e-6f ? Math.Clamp((arc - chainArc[ck]) / clen, 0f, 1f) : 0f;
            Vector3 along = clen > 1e-6f ? cd / clen : Vector3.UnitZ;
            Vector3 center = ca + cd * ct;
            if (exactRoad is { } fit)
            {
                // The original bent vertex receiver samples its native position and derivative at each arc.
                center = fit.ProjectPosition(arc);
                Vector3 tangent = fit.Curve.PlanarTangentAt(arc);
                along = new(tangent.X, 0f, -tangent.Y);
            }
            float yaw = MathF.Atan2(along.X, along.Z) + yawBase;
            var right = new Vector3(MathF.Cos(yaw), 0f, -MathF.Sin(yaw));
            float lx = x * sx + tx;
            Vector3 basePos = center + right * lx;
            Vector3 normal = local.N;
            var frame = Matrix4.CreateRotationY(yaw);
            float wy;
            if (preserveHeight is not null && preserveHeight[ck])
            {
                if (assets.NativeSplineIdentities)
                {
                    // Original 0x117160 keeps the mesh height vertical and
                    // adds config grounded to the preserved raw curve. Its
                    // horizontal cross-section is yawed, without pitch.
                    wy = basePos.Y + y + groundedOffset;
                }
                else
                {
                    frame = Orient(along, yawBase);
                    Vector3 cross = Vector3.TransformPosition(new Vector3(lx, y, 0f), frame);
                    basePos = ca + cd * ct + cross;
                    wy = basePos.Y + lift;
                }
            }
            else
            {
                float? h = terrain.SampleSurfaceHeight(basePos.X, basePos.Z);
                float ground = h ?? (ca.Y + (cb.Y - ca.Y) * ct);
                // A source road's local Y already contains its authored
                // crown/shoulder datum (the UK meshes have a 0.20 m crown
                // and 0.05 m shoulders). Normalizing the AABB maximum to
                // +0.05 m buried those shoulders by 0.10 m. Projection owns
                // the ground origin, not the mesh's highest vertex.
                wy = ground + (assets.NativeSplineIdentities ? groundedOffset : 0.05f - surfLocal) + y;
            }
            Vector3 n = Vector3.TransformVector(normal, frame);
            return new(new(basePos.X, wy, basePos.Z), n, local.Uv, y + groundedOffset);
        }
        uint Emit(TerrainSplineConformer.Vertex vertex)
        {
            uint index = (uint)(verts.Count / 8);
            verts.Add(vertex.Position.X); verts.Add(vertex.Position.Y); verts.Add(vertex.Position.Z);
            verts.Add(vertex.Normal.X); verts.Add(vertex.Normal.Y); verts.Add(vertex.Normal.Z);
            verts.Add(vertex.Uv.X); verts.Add(vertex.Uv.Y);
            return index;
        }
        void EmitTriangle(TerrainSplineConformer.Vertex a, TerrainSplineConformer.Vertex b,
            TerrainSplineConformer.Vertex c)
        { indices.Add(Emit(a)); indices.Add(Emit(b)); indices.Add(Emit(c)); }
        bool terrainPartition = assets.NativeSplineIdentities &&
            (preserveHeight is null || !preserveHeight.Any(preserve => preserve));
        (Vector3 P, Vector3 N, Vector2 Uv) Mid(
            (Vector3 P, Vector3 N, Vector2 Uv) a, (Vector3 P, Vector3 N, Vector2 Uv) b) =>
            ((a.P+b.P)*0.5f,(a.N+b.N)*0.5f,(a.Uv+b.Uv)*0.5f);
        float Edge((Vector3 P, Vector3 N, Vector2 Uv) a, (Vector3 P, Vector3 N, Vector2 Uv) b)
        {
            Vector3 d = a.P-b.P;
            return d.X*d.X*scale*scale + d.Z*d.Z*span*span/(zLen*zLen);
        }
        TerrainSplineConformer.Vertex Transformed(ref RoadSubdivisionVertex98 vertex)
        {
            if (!vertex.HasTransform)
            {
                vertex.Transformed = Transform(vertex.Source);
                vertex.HasTransform = true;
            }
            return vertex.Transformed;
        }
        void Triangle(ref RoadSubdivisionVertex98 a, ref RoadSubdivisionVertex98 b,
            ref RoadSubdivisionVertex98 c, int depth)
        {
            float ab=Edge(a.Source,b.Source),bc=Edge(b.Source,c.Source),ca=Edge(c.Source,a.Source);
            if (assets.NativeSplineIdentities && depth < 10 && MathF.Max(ab,MathF.Max(bc,ca)) > 4f)
            {
                if (ab >= bc && ab >= ca)
                {
                    RoadSubdivisionVertex98 m = new(Mid(a.Source,b.Source));
                    Triangle(ref a,ref m,ref c,depth+1);
                    Triangle(ref m,ref b,ref c,depth+1);
                }
                else if (bc >= ca)
                {
                    RoadSubdivisionVertex98 m = new(Mid(b.Source,c.Source));
                    Triangle(ref a,ref b,ref m,depth+1);
                    Triangle(ref a,ref m,ref c,depth+1);
                }
                else
                {
                    RoadSubdivisionVertex98 m = new(Mid(c.Source,a.Source));
                    Triangle(ref a,ref b,ref m,depth+1);
                    Triangle(ref m,ref b,ref c,depth+1);
                }
                return;
            }
            var wa = Transformed(ref a); var wb = Transformed(ref b); var wc = Transformed(ref c);
            bool partitioned = terrainPartition && TerrainSplineConformer.Emit(terrain, wa, wb, wc, EmitTriangle);
            if (partitioned) stats.RoadTerrainPartitionedFaces++;
            else if (terrainPartition)
            {
                stats.RoadTerrainFallbackFaces++;
                var sideB = wb.Position - wa.Position; var sideC = wc.Position - wa.Position;
                float fallbackArea = MathF.Abs(sideB.X * sideC.Z - sideB.Z * sideC.X) * .5f;
                if (fallbackArea > stats.RoadTerrainFallbackMaxAreaM2)
                {
                    stats.RoadTerrainFallbackMaxAreaM2 = fallbackArea;
                    stats.RoadTerrainFallbackMaxPosition = (wa.Position + wb.Position + wc.Position) / 3;
                }
            }
            if (!partitioned)
                EmitTriangle(wa, wb, wc);
        }
        // Subdivision follows curved horizontal alignment; exact terrain
        // partitioning also splits at cell diagonals, preserving the road's
        // crown profile and preventing whole face interiors entering ground.
        for (int t=0;t<src.Indices.Length;t+=3)
        {
            RoadSubdivisionVertex98 a = new(Read(src.Indices[t]));
            RoadSubdivisionVertex98 b = new(Read(src.Indices[t+1]));
            RoadSubdivisionVertex98 c = new(Read(src.Indices[t+2]));
            Triangle(ref a, ref b, ref c, 0);
        }

        // report 42: final-geometry corridor audit. The placement-only gate
        // (EmitChecked/CorridorAdjust) never saw these terrain-bent pieces
        // (report 38 Â§21); measure the vertices that were actually written.
        if (corridor is not null)
        {
            stats.CorridorBentChecked++;
            float best = float.MaxValue;
            float bestX = 0f, bestZ = 0f;
            for (int i = firstFloat; i + 2 < verts.Count; i += 8)
            {
                float d = corridor.PointDistance(new Vector2(verts[i], verts[i + 2]));
                if (d < best)
                {
                    best = d;
                    bestX = verts[i];
                    bestZ = verts[i + 2];
                }
            }
            // triangle centroids catch a piece whose vertices all sit outside
            // but whose surface spans the corridor
            uint[] written = indices.Skip(firstIndex).ToArray();
            for (int t = 2; t < written.Length; t += 3)
            {
                Vector3 c = Vector3.Zero;
                for (int k = 0; k < 3; k++)
                {
                    int f = (int)written[t - 2 + k] *
                        MeshData.VertexStrideFloats;
                    c += new Vector3(verts[f], 0f, verts[f + 2]);
                }
                float d = corridor.PointDistance(new Vector2(c.X / 3f, c.Z / 3f));
                if (d < best)
                {
                    best = d;
                    bestX = c.X / 3f;
                    bestZ = c.Z / 3f;
                }
            }
            if (best < CorridorScan.CorridorM)
            {
                stats.CorridorBentInside++;
                float px = verts[firstFloat], pz = verts[firstFloat + 2];
                bool crossing = corridor.NearCrossing(new Vector2(px, pz), 8f);
                // report 51: a drive verdict keeps the authored road on the
                // rail alignment; that overlap is intentional.
                bool drive = OnDriveEdge(assets, network,
                    new Vector3(bestX, 0f, bestZ));
                stats.CorridorRows.Add(new CorridorScan.Row
                {
                    Class = "road-bent",
                    Kuid = kuid,
                    Mesh = assets.Meshes[info.MeshId].Name,
                    Pos = new[] { px, verts[firstFloat + 1], pz },
                    MinLateral = best,
                    Verdict = assets.NativeSplineIdentities ? "native-source-overlap" : drive
                        ? "legit-drive"
                        : crossing ? "legit-level-crossing" : "defect",
                    Action = "kept",
                    Note = assets.NativeSplineIdentities
                        ? "prefix-bound road triangles after terrain conform; measured overlap, no corridor override"
                        : drive
                        ? "bent source mesh on a drive-verdict link (vanilla " +
                          "style KUID decides the render; report 41/51)"
                        : postBendNote(crossing),
                });
            }
        }
    }

    private static string postBendNote(bool crossing) => crossing
        ? "bent road triangles measured after terrain conform: inside the " +
          "rail corridor at an authored road/rail crossing (kept)"
        : "bent road triangles measured after terrain conform: inside the " +
          "rail corridor away from a crossing (kept; report 42 audit)";

    /// <summary>
    /// Per-vertex draw run for the non-track classes (report 31, struct22
    /// per-link runs). A run whose asset class matches the bin's class draws
    /// itself, so every road sub-style (-1:19 Road_UK / -1:1017 Road_Narrow /
    /// -1:20 Road_Bridge) and fence sub-style (-1:17/-1:18/-1:1018/-1:1019/
    /// -12:401) renders its own asset. The -1:1058 Road_SteelBridge run
    /// (catalog class bridge) inherits the adjacent road run - the same rule
    /// the rail pass uses for bridge runs (v9-v11) - keeping the road surface
    /// continuous while the engine road-bridge path owns the steel deck at
    /// its bound crossing (report 27). Any other class draws nothing and
    /// leaves one note, matching the report-29 hardening on the rail side:
    /// no fallback to drawing rails/roads on a foreign-class run.
    /// </summary>
    private static int[] ClassDrawRuns(SceneAssets assets, List<SplineStyleRun> styles,
        string clazz, int[] runAt, SplineBuildStats stats, IReadOnlySet<int>? localRuns = null)
    {
        var draw = new int[runAt.Length];
        for (int v = 0; v < runAt.Length; v++)
        {
            if (localRuns?.Contains(runAt[v]) == true || RunClassEquals(assets, styles, runAt[v], clazz))
            {
                draw[v] = runAt[v];
                continue;
            }
            if (clazz == "road" && RunClassEquals(assets, styles, runAt[v], "bridge"))
            {
                draw[v] = assets.NativeSplineIdentities ? -1 : InheritRun(assets, styles, runAt[v], clazz);
                continue;
            }
            draw[v] = -1;
            string kuid = styles[runAt[v]].Kuid;
            string cls = assets.SplineAssets.TryGetValue(kuid,
                out SplineAssetInfo? info) ? info.Class : "unknown";
            string note = $"{clazz}.bin style {kuid} is class '{cls}', not " +
                          $"{clazz}: no pieces drawn for its run";
            if (!stats.Notes.Contains(note))
                stats.Notes.Add(note);
        }
        return draw;
    }

    private static bool RunClassEquals(SceneAssets assets, List<SplineStyleRun> styles,
        int run, string clazz) =>
        assets.SplineAssets.TryGetValue(styles[run].Kuid, out SplineAssetInfo? info) &&
        info.Class == clazz;

    /// <summary>Nearest adjacent run of the wanted class (left first, like the
    /// rail bridge rule), or -1 when the run stands alone.</summary>
    private static int InheritRun(SceneAssets assets, List<SplineStyleRun> styles,
        int run, string clazz)
    {
        int left = run - 1;
        while (left >= 0 && !RunClassEquals(assets, styles, left, clazz))
            left--;
        if (left >= 0)
            return left;
        int right = run + 1;
        while (right < styles.Count && !RunClassEquals(assets, styles, right, clazz))
            right++;
        return right < styles.Count ? right : -1;
    }

    /// <summary>Which meshes to instance at every repetition. Track/roads/wires
    /// emit every part. Fences: short groups (posts, &lt; 0.5 m) are always
    /// emitted; the long groups are alternative chunk models (a 16.2 m hedge vs
    /// the 4 m variants), so only the longest is used.</summary>
    private static List<SplineAssetMeshInfo> ChooseMeshes(SplineAssetInfo asset,
        string clazz, List<List<SplineAssetMeshInfo>> groups)
    {
        if (clazz != "fence")
        {
            var all = new List<SplineAssetMeshInfo>();
            foreach (List<SplineAssetMeshInfo> g in groups)
                all.AddRange(g);
            return all;
        }

        var chosen = new List<SplineAssetMeshInfo>();
        List<SplineAssetMeshInfo>? longest = null;
        foreach (List<SplineAssetMeshInfo> g in groups)
        {
            if (GroupMaxLength(g) < 0.5f)
                chosen.AddRange(g);
            else if (longest is null || GroupMaxLength(g) > GroupMaxLength(longest))
                longest = g;
        }
        if (longest is not null)
            chosen.AddRange(longest);
        return chosen;
    }

    private static float GroupMaxLength(List<SplineAssetMeshInfo> group)
    {
        float max = 0f;
        foreach (SplineAssetMeshInfo mesh in group)
            max = MathF.Max(max, mesh.LengthM);
        return max;
    }

    private static List<SplineAssetMeshInfo> AllMeshes(SceneAssets assets,
        SplineAssetInfo asset)
    {
        var all = new List<SplineAssetMeshInfo>();
        foreach (List<SplineAssetMeshInfo> group in Groups(assets, asset))
            all.AddRange(group);
        return all;
    }

    private static uint Hash(uint x)
    {
        x ^= x >> 16;
        x *= 0x7FEB352Du;
        x ^= x >> 15;
        x *= 0x846CA68Bu;
        x ^= x >> 16;
        return x;
    }

    // ----------------------------------------------------------------- bridges


    /// <summary>
    /// The portal catalog mesh has its entrance at its greatest local Z and
    /// extends toward negative Z. The original game leaves much of this stone
    /// tube exposed above the hillside, so preserve the complete authored mesh.
    /// Align its entrance with the route placement and rail opening.
    /// TLPT v1 stores (user, content); v2 stores (content, user) and source yaw.
    /// </summary>
    private static void BuildPortals(SceneAssets assets, SplineBuildStats stats)
    {
        foreach (PortalPlacement portal in assets.Portals)
        {
            string kuid = portal.SourceDerived
                ? $"{portal.KuidUser}:{portal.KuidContent}"
                : $"{portal.KuidContent}:{portal.KuidUser}";
            if (!assets.SplineAssets.TryGetValue(kuid, out SplineAssetInfo? asset) ||
                asset.Class != "portal")
            {
                stats.Notes.Add($"portal {kuid}: catalog mesh missing");
                continue;
            }
            // TLPT v2 preserves source model yaw directly. TLPT v1 stores
            // yaw in the historical exporter's X-forward convention
            // (build9_final.py: yaw = atan2(dir.z, dir.x)), so the stored
            // direction is (cos yaw, sin yaw) and the Z-forward rotation that
            // maps the tube run (local -Z) onto it is atan2(-d.X, -d.Z).
            // Refine d against the nearest rail link at the mouth (4 m guard):
            // the through-line direction into the tunnel is the incident edge
            // direction closest to the stored heading, so the mouth follows
            // the actual rail where the exporter's older graph left a few
            // degrees of error. Without a rail hit the converted stored yaw
            // stands.
            Vector3 storedDir = portal.TubeDirection;
            Vector3 tubeDir = storedDir;
            float bestDot = -2f;
            TrackData track = assets.Track;
            for (int e = 0; !portal.SourceDerived && e < track.EdgeCount; e++)
            {
                int ea = (int)track.Edges[e * 2];
                int eb = (int)track.Edges[e * 2 + 1];
                for (int side = 0; side < 2; side++)
                {
                    int near = side == 0 ? ea : eb;
                    int far = side == 0 ? eb : ea;
                    Vector3 pn = track.Vertex(near);
                    float dxz = MathF.Sqrt(MathF.Pow(pn.X - portal.Position.X, 2) +
                                           MathF.Pow(pn.Z - portal.Position.Z, 2));
                    if (dxz > 4f)
                        continue;
                    Vector3 d = pn - track.Vertex(far);
                    d.Y = 0f;
                    if (d.LengthSquared < 1e-6f)
                        continue;
                    d = Vector3.Normalize(d);
                    float dot = Vector3.Dot(d, storedDir);
                    if (dot > bestDot)
                    {
                        bestDot = dot;
                        tubeDir = d;
                    }
                }
            }
            float yaw = portal.SourceDerived ? portal.YawRad
                : MathF.Atan2(-tubeDir.X, -tubeDir.Z);
            float c = MathF.Cos(yaw);
            float s = MathF.Sin(yaw);
            float refineDeg = MathF.Acos(Math.Clamp(
                Vector3.Dot(storedDir, tubeDir), -1f, 1f)) * 180f / MathF.PI;
            int triangles = 0;
            int emittedMeshes = 0;
            static (Vector3 P, Vector3 N, Vector2 Uv) Read(MeshData mesh, uint index)
            {
                int k = (int)index * MeshData.VertexStrideFloats;
                return (new Vector3(mesh.Vertices[k], mesh.Vertices[k + 1],
                                    mesh.Vertices[k + 2]),
                        new Vector3(mesh.Vertices[k + 3], mesh.Vertices[k + 4],
                                    mesh.Vertices[k + 5]),
                        new Vector2(mesh.Vertices[k + 6], mesh.Vertices[k + 7]));
            }
            foreach (SplineAssetMeshInfo info in asset.Meshes)
            {
                MeshData src = assets.Meshes[info.MeshId];
                float frontZ = src.AabbMax.Z;
                (List<float> verts, List<uint> indices) = stats.BentBucket(src.MaterialId,portal.Position);
                int before = triangles;
                for (int tri = 0; tri < src.Indices.Length; tri += 3)
                {
                    foreach (uint srcIndex in new[]
                    {
                        src.Indices[tri], src.Indices[tri + 1], src.Indices[tri + 2]
                    })
                    {
                        var v = Read(src, srcIndex);
                        uint index = (uint)(verts.Count / MeshData.VertexStrideFloats);
                        float z = v.P.Z - frontZ;
                        verts.Add(portal.Position.X + v.P.X * c + z * s);
                        verts.Add(portal.Position.Y + v.P.Y);
                        verts.Add(portal.Position.Z - v.P.X * s + z * c);
                        verts.Add(v.N.X * c + v.N.Z * s);
                        verts.Add(v.N.Y);
                        verts.Add(-v.N.X * s + v.N.Z * c);
                        verts.Add(v.Uv.X);
                        verts.Add(v.Uv.Y);
                        indices.Add(index);
                    }
                    triangles++;
                }
                if (triangles > before)
                    emittedMeshes++;
            }
            // The route terrain is not carved into a through tunnel. A dark
            // plane just inside the stone opening hides the grass face there
            // and gives this terminal portal a recessed mouth.
            MaterialData? dark = assets.Materials.FirstOrDefault(m =>
                m.Name == "ground.21013_pitch_black");
            if (dark is not null)
            {
                (List<float> verts, List<uint> indices) = stats.BentBucket(dark.Id,portal.Position);
                Vector3 normal = new(s, 0f, c);
                void FaceVertex(float x, float y, float u, float v)
                {
                    uint index = (uint)(verts.Count / MeshData.VertexStrideFloats);
                    const float recess = -0.35f;
                    verts.Add(portal.Position.X + x * c + recess * s);
                    verts.Add(portal.Position.Y + y);
                    verts.Add(portal.Position.Z - x * s + recess * c);
                    verts.Add(normal.X); verts.Add(normal.Y); verts.Add(normal.Z);
                    verts.Add(u); verts.Add(v);
                    indices.Add(index);
                }
                foreach ((float x, float y, float u, float v) in new[]
                {
                    (-2.8f, 0f, 0f, 0f), (2.8f, 0f, 1f, 0f),
                    (2.8f, 6.2f, 1f, 1f),
                    (-2.8f, 0f, 0f, 0f), (2.8f, 6.2f, 1f, 1f),
                    (-2.8f, 6.2f, 0f, 1f),
                })
                    FaceVertex(x, y, u, v);
                triangles += 2;
            }
            stats.Notes.Add($"portal {kuid}: {emittedMeshes} catalog meshes, " +
                            $"{triangles} catalog triangles, full depth, " +
                            $"seat ({portal.Position.X:F1}, " +
                            $"{portal.Position.Y:F1}, {portal.Position.Z:F1}), " +
                            $"tube dir ({tubeDir.X:F2}, {tubeDir.Z:F2}), " +
                            $"rail refine {refineDeg:F1} deg, " +
                            $"yaw {yaw:F4} rad");
            stats.PortalTriangles += triangles;
        }
    }

    /// <summary>Longest rail-bin walk that may join two same-KUID bridge spans
    /// into one run. The raw rBkt topology audit (report 47,
    /// out/our47/bridge_runs.json) measures the verified inter-span connectors
    /// at 44.6-71.6 m; the bound only rejects network detours, never a
    /// verified topology joint. Runs are keyed to shared knots or plain rail
    /// connectors between span pieces - never to proximity.</summary>
    public const float MaxRunJointWalkM = 120f;

    private sealed class BridgeItem
    {
        public required BridgeSpan2 Span { get; init; }
        public required SplineAssetInfo Asset { get; init; }
        public required List<Vector3> Path { get; init; }
        public required float LengthM { get; init; }
        public required float Clearance { get; init; }
        public required float Elevated { get; init; }
        public required string Source { get; init; }
        /// <summary>The path is the span's own contiguous TLTR index run, so
        /// its endpoint vertices are known exactly and the raw topology walk
        /// can start from them.</summary>
        public required bool IndexRun { get; init; }
        public int EndVertex(int end) => end == 0
            ? Span.StartVertex
            : Span.StartVertex + Span.VertexCount - 1;
    }

    private static void BuildBridges2(SceneAssets assets, List<SplinePlacement> placements,
        SplineBuildStats stats)
    {
        TrackData track = assets.Track;
        List<int>[] adj = Adjacency(track);
        // Every corrected rBkt is an authored structure path. Terrain is
        // measured for diagnostics; it does not trim or suppress the span.
        var items = new List<BridgeItem>();
        foreach (BridgeSpan2 span in assets.Bridges2)
        {
            if (assets.ExternalSplineLod98?.Styles.ContainsKey(span.Kuid) == true) continue;
            // Source type Rails describes a multitrack layout, not a physical
            // bridge. Its explicit carried links own the rail surface and joins.
            if (assets.RailGuideSpanStarts.Contains(span.StartVertex)) continue;
            if (!assets.SplineAssets.TryGetValue(span.Kuid, out SplineAssetInfo? asset))
            {
                stats.Notes.Add($"bridge span kuid {span.Kuid} has no asset info");
                continue;
            }
            List<Vector3> path = ResolveSpanPath(track, adj, span, out string source);
            if (path.Count < 2)
            {
                stats.Notes.Add($"bridge span {span.Kuid} has no track path");
                continue;
            }
            float length = PolylineLength(path);
            (float clearance, float elevated) = SpanClearance(assets, path);
            bool indexRun = path.Count == span.VertexCount &&
                (track.Vertex(span.StartVertex) - path[0]).Length < 0.5f &&
                (track.Vertex(span.StartVertex + span.VertexCount - 1) -
                 path[^1]).Length < 0.5f;
            items.Add(new BridgeItem
            {
                Span = span,
                Asset = asset,
                Path = path,
                LengthM = length,
                Clearance = clearance,
                Elevated = elevated,
                Source = source,
                IndexRun = indexRun,
            });
        }

        // Run joints from raw rail topology: a walk over the rail bin between
        // two same-KUID span endpoint vertices, bounded and forbidden from
        // crossing any bridge span; shared knots join directly. The applied
        // struct22 bins store every bridge record as one index run, so the
        // endpoint vertices are the record's own first/last vertices. A span
        // whose resolved path is not an index run stays a single-span run; it
        // is never joined by position. TRAINZLAB_BRIDGE_NORUNS=1 disables the
        // joins for matched before/after captures (each span then emits as its
        // own single run, reproducing the pre-report-47 renderer).
        bool noRuns = Environment.GetEnvironmentVariable("TRAINZLAB_BRIDGE_NORUNS") == "1";
        var inside = new bool[track.VertexCount];
        foreach (BridgeItem item in items)
            for (int v = 0; v < item.Span.VertexCount; v++)
                inside[item.Span.StartVertex + v] = true;
        var successor = new Dictionary<(int Item, int End),
            (int Item, int End, List<int> Connector)>();
        for (int a = 0; !noRuns && a < items.Count; a++)
        {
            if (items[a].Asset.LocalBridge98 is { UsesLegacyRailEndCells: true }) continue;
            if (!items[a].IndexRun)
                continue;
            for (int end = 0; end < 2; end++)
            {
                (int Item, int End, List<int> Connector) best = (-1, 0, null!);
                float bestLen = float.MaxValue;
                for (int b = 0; b < items.Count; b++)
                {
                    if (b == a || !items[b].IndexRun ||
                        items[b].Span.Kuid != items[a].Span.Kuid)
                        continue;
                    for (int bend = 0; bend < 2; bend++)
                    {
                        List<int>? walk = FindRailWalk(track, adj, inside,
                            items[a].EndVertex(end), items[b].EndVertex(bend),
                            MaxRunJointWalkM);
                        if (walk is null)
                            continue;
                        float walkLen = WalkLength(track, walk);
                        if (walkLen < bestLen)
                        {
                            bestLen = walkLen;
                            best = (b, bend, walk);
                        }
                    }
                }
                if (best.Item >= 0)
                    successor[(a, end)] = best;
            }
        }

        // Chain the joints into runs. Each span end has at most one
        // successor (the shortest walk); the item graph is built undirected so
        // a run is walked from a leaf piece, never from a middle one.
        var nb = new List<(int Item, int AEnd, int BEnd, List<int> Connector)>[
            items.Count];
        for (int i = 0; i < nb.Length; i++)
            nb[i] = new List<(int, int, int, List<int>)>(2);
        foreach (var kv in successor)
            nb[kv.Key.Item].Add((kv.Value.Item, kv.Key.End, kv.Value.End,
                kv.Value.Connector));

        var used = new bool[items.Count];
        for (int seed = 0; seed < items.Count; seed++)
        {
            if (used[seed])
                continue;
            var component = new List<int>();
            var pending = new Stack<int>();
            pending.Push(seed);
            used[seed] = true;
            while (pending.Count > 0)
            {
                int c = pending.Pop();
                component.Add(c);
                foreach (var j in nb[c])
                    if (!used[j.Item])
                    {
                        used[j.Item] = true;
                        pending.Push(j.Item);
                    }
            }
            int start = component[0];
            foreach (int c in component)
                if (nb[c].Count == 1)
                {
                    start = c;
                    break;
                }
            var order = new List<(BridgeItem Item, int EntryEnd)>();
            var connectors = new List<List<int>>();
            int cur = start;
            int prev = -1;
            int entryEnd = -1;
            var runItems = new HashSet<int>();
            while (true)
            {
                int exitEnd;
                if (entryEnd < 0)
                {
                    if (nb[cur].Count == 0)
                    {
                        order.Add((items[cur], 0));
                        break;
                    }
                    exitEnd = nb[cur][0].AEnd;
                    entryEnd = 1 - exitEnd;
                }
                else
                {
                    exitEnd = 1 - entryEnd;
                }
                // Closed source runs have no leaf. The closing connector
                // has already been retained by the previous iteration; emit
                // each original span once instead of growing these lists forever.
                if (!runItems.Add(cur))
                {
                    if (cur != start || entryEnd != order[0].EntryEnd)
                        throw new InvalidDataException("Bridge run revisits a span without closing at its original entry.");
                    stats.Notes.Add($"closed bridge run {items[cur].Span.Kuid}: {order.Count} source spans, closing connector retained");
                    break;
                }
                order.Add((items[cur], entryEnd));
                bool found = false;
                foreach (var j in nb[cur])
                {
                    if (j.AEnd != exitEnd || j.Item == prev)
                        continue;
                    connectors.Add(j.Connector);
                    prev = cur;
                    cur = j.Item;
                    entryEnd = j.BEnd;
                    found = true;
                    break;
                }
                if (!found)
                    break;
            }
            // Structural cells restart at each authored span. Joining their
            // repetition phase moves baked supports off their native seats.
            // Cap-bearing structures still form one continuous capped run.
            bool capped = PickGroup(assets, order[0].Item.Asset, "start").Count > 0 &&
                          PickGroup(assets, order[0].Item.Asset, "end").Count > 0;
            if (!capped && order[0].Item.Asset.SourceType.Equals("Bridges", StringComparison.OrdinalIgnoreCase))
                foreach (var piece in order)
                    EmitBridgeRun(assets, stats, new() { (piece.Item, 0) }, new());
            else
                EmitBridgeRun(assets, stats, order, connectors);
        }
    }

    internal static List<SplineAssetMeshInfo> MainModule(SceneAssets assets, SplineAssetInfo asset)
        => PickGroup(assets, asset, "main");

    /// <summary>Shortest rail-bin walk between two vertices that does not pass
    /// through any bridge span vertex (the span endpoint itself is allowed),
    /// capped at <paramref name="maxLength"/>. Null when no such walk exists.</summary>
    private static List<int>? FindRailWalk(TrackData track, List<int>[] adj,
        bool[] inside, int from, int to, float maxLength)
    {
        if (from == to)
            return new List<int>();
        var dist = new float[track.VertexCount];
        Array.Fill(dist, float.PositiveInfinity);
        var prev = new int[track.VertexCount];
        Array.Fill(prev, -1);
        var queue = new PriorityQueue<int, float>();
        dist[from] = 0f;
        queue.Enqueue(from, 0f);
        while (queue.TryDequeue(out int v, out float d))
        {
            if (d > dist[v])
                continue;
            if (v == to)
                break;
            foreach (int w in adj[v])
            {
                if (w != to && inside[w])
                    continue;
                float nd = d + (track.Vertex(v) - track.Vertex(w)).Length;
                if (nd > maxLength || nd >= dist[w])
                    continue;
                dist[w] = nd;
                prev[w] = v;
                queue.Enqueue(w, nd);
            }
        }
        if (float.IsPositiveInfinity(dist[to]))
            return null;
        var path = new List<int> { to };
        for (int v = to; prev[v] >= 0;)
        {
            v = prev[v];
            path.Add(v);
        }
        path.Reverse();
        return path;
    }

    private static float WalkLength(TrackData track, List<int> walk)
    {
        float total = 0f;
        for (int i = 0; i + 1 < walk.Count; i++)
            total += (track.Vertex(walk[i]) - track.Vertex(walk[i + 1])).Length;
        return total;
    }

    /// <summary>Skin one continuous bridge run: ordered span pieces joined by
    /// raw-topology connectors, start/end modules ONCE per run and main
    /// modules in between. Every module follows the run polyline (span and
    /// connector samples) so curved viaducts stay continuous across the
    /// former record seams. Coverage and the largest uncovered joint gap are
    /// recorded in the span log.</summary>
    private static void EmitBridgeRun(SceneAssets assets, SplineBuildStats stats,
        List<(BridgeItem Item, int EntryEnd)> order, List<List<int>> connectors)
    {
        // Orient every piece so it runs from its entry end; interleave the
        // connecting rail samples (the connector's own first vertex is the
        // exit vertex already appended by the previous piece).
        var path = new List<Vector3>();
        for (int k = 0; k < order.Count; k++)
        {
            BridgeItem item = order[k].Item;
            List<Vector3> piece = order[k].EntryEnd == 0
                ? item.Path
                : Reversed(item.Path);
            if (path.Count == 0)
                path.AddRange(piece);
            else
                path.AddRange(piece.Skip(1));
            if (k < connectors.Count)
                for (int i = 1; i < connectors[k].Count; i++)
                    path.Add(assets.Track.Vertex(connectors[k][i]));
        }
        float length = PolylineLength(path);
        // Each exported span follows its native X->Y direction. If the run
        // walker entered the first span backwards, reverse the complete run
        // to keep asymmetric deck and abutment origins on their authored side.
        if (order[0].EntryEnd == 1)
            {path.Reverse();_sampleIndices20261106?.Remove(path);}
        BridgeItem first = order[0].Item;
        SplineAssetInfo asset = first.Asset;
        List<SplineAssetMeshInfo> main = PickGroup(assets, asset, "main");
        if (main.Count == 0)
        {
            stats.Notes.Add($"bridge run {asset.SegmentLengthM}: no main module");
            return;
        }
        List<SplineAssetMeshInfo> start = PickGroup(assets, asset, "start");
        List<SplineAssetMeshInfo> end = PickGroup(assets, asset, "end");
        (float mainZ0, float mainZ1) = GroupZSpan(assets, main);
        (float startZ0, float startZ1) = GroupZSpan(assets, start);
        (float endZ0, float endZ1) = GroupZSpan(assets, end);
        float mainLen = mainZ1 - mainZ0;
        float startLen = startZ1 - startZ0;
        float endLen = endZ1 - endZ0;
        // Tunnel shell vertices may overhang their logical cell (e.g. a
        // chamfer at 20.792 in a 20 m shell). Fitting by that overhang opens
        // daylight seams in the wall and roof between every repeated shell.
        if (asset.SourceType.Equals("Tunnels", StringComparison.OrdinalIgnoreCase))
            mainLen = startLen = endLen = asset.SegmentLengthM;
        // The steel initiator is endb, terminator endf. Their bottom beams
        // overhang the 20 m logical cells by 5 m; that overhang must not move
        // the next upper truss joint five metres away.
        if (asset.Kuid == "44482:22011")
        {
            (start, end) = (end, start);
            startZ0 = endZ0 = 0f;
            startLen = endLen = mainLen;
        }
        bool authoredEnds = ApplyClassicBridgeCells98(asset, ref mainLen, ref startLen, ref endLen,
            ref mainZ0, ref startZ0, ref endZ0);
        bool originalPonyDeck = assets.MapId == NorthbayFreeDrive98.MapId && assets.SourceRailTopology98 &&
            asset.Kuid == "63290:38004" && asset.SegmentLengthM == 2.286f;
        if (originalPonyDeck)
        {
            // Exact source length and endlength. Timber and dirt extend beyond these cells.
            mainLen = asset.SegmentLengthM;
            startLen = endLen = 2.794f;
            mainZ0 = startZ0 = endZ0 = 0f;
        }
        // End pieces seat the abutments (piers / truss portals) once per run,
        // and only when the run can also hold at least one main module.
        bool useEnds = start.Count > 0 && end.Count > 0 &&
                       length >= startLen + endLen + mainLen;
        float period = authoredEnds || asset.SegmentLengthM > 1f ? asset.SegmentLengthM : 20f;
        // A short authored rail module must repeat within a longer declared
        // cell. Stretching it across the cell separates its baked rails from
        // the carried rail curve on bends.
        float mainPeriod = mainLen > 1f && mainLen < period - .5f
            ? mainLen : period;
        if (MathF.Abs(mainLen - period) > 0.5f)
            stats.Notes.Add($"bridge assembly {asset.Kuid}: source mesh {mainLen:F3} m, cell {period:F3} m; tiled at {mainPeriod:F3} m");
        float cx = 0f; // Preserve the asset origin, including 0..5 m single-track decks.
        int modules = 0;
        var cover = new List<(float Lo, float Hi)>();

        void Emit(List<SplineAssetMeshInfo> group, float z0, float seat, float len,
            float scale = 1f)
        {
            foreach (SplineAssetMeshInfo mesh in group)
            {
                BendModule(assets, stats, path, length, mesh, seat, z0, cx,
                    longitudinalScale: scale, extendEndPlanes: originalPonyDeck || authoredEnds);
                modules++;
                stats.BridgeModules++;
            }
            cover.Add((seat, seat + len));
        }

        bool classicEnds = SeatClassicRailBridgeEndCells98(asset, length, (role, seat, cellLength, scale) =>
            Emit(role == "initiator" ? start : role == "terminator" ? end : main, 0f, seat, cellLength, scale));
        if (!classicEnds && useEnds)
        {
            Emit(start, startZ0, 0f, startLen);
            float interior = MathF.Max(0f, length - startLen - endLen);
            int slots = Math.Max(1, (int)MathF.Round(interior / mainPeriod));
            float step = interior / slots;
            for (int k = 0; k < slots; k++)
            {
                float seat = startLen + k * step;
                Emit(main, mainZ0, seat, step, step / mainLen);
            }
            Emit(end, endZ0, length - endLen, endLen);
        }
        else if (!classicEnds)
        {
            int slots = Math.Max(1, (int)(asset.SourceType.Equals("Bridges", StringComparison.OrdinalIgnoreCase)
                ? MathF.Floor(length / mainPeriod) : MathF.Round(length / mainPeriod)));
            float step = length / slots;
            for (int k = 0; k < slots; k++)
            {
                float seat = k * step;
                Emit(main, mainZ0, seat, step, step / mainLen);
            }
        }

        // Geometric coverage and the largest arc length of the run covered by
        // no module (clipped to [0, length]), so the acceptance numbers are
        // independent of how the modules were seated.
        float coverage = 0f;
        float maxGap = 0f;
        cover.Sort((x, y) => x.Lo.CompareTo(y.Lo));
        float cursor = 0f;
        foreach ((float lo, float hi) in cover)
        {
            float l = Math.Clamp(lo, 0f, length);
            float h = Math.Clamp(hi, 0f, length);
            if (l > cursor)
            {
                maxGap = MathF.Max(maxGap, l - cursor);
                cursor = l;
            }
            if (h > cursor)
            {
                coverage += h - cursor;
                cursor = h;
            }
        }
        if (cursor < length)
            maxGap = MathF.Max(maxGap, length - cursor);

        float bridgeLen = 0f;
        foreach ((BridgeItem item, int _) in order)
        {
            bridgeLen += item.LengthM;
            stats.BridgeSpans++;
            if (item.Span.HighlandSourceType98 is null)
            {
                if (item.Span.Kind == 0) stats.BridgeStoneSpans++;
                else stats.BridgeSteelSpans++;
            }
            string kind = item.Span.HighlandSourceType98 ?? (item.Span.Kind == 0 ? "stone" : "steel");
            stats.SpanLog.Add(
                $"span {item.Span.Kuid} kind {kind}: " +
                $"len {item.LengthM:F1} m (decl {item.Span.LengthM:F1}, " +
                $"start {item.Span.StartVertex}, {item.Source}), " +
                $"drop {item.Clearance:F2} m, " +
                $"elevated {item.Elevated * 100f:F0}%, " +
                $"railZ {item.Span.RailZStart:F2}..{item.Span.RailZEnd:F2}, " +
                $"terrainZ {item.Span.TerrainZStart:F2}..{item.Span.TerrainZEnd:F2}");
        }
        stats.SpanLog.Add(
            $"run {first.Span.Kuid} kind " +
            $"{(first.Span.Kind == 0 ? "stone" : "steel")}: " +
            $"{order.Count} span(s) [{string.Join(", ", order.Select(o => o.Item.Span.StartVertex))}], " +
            $"run {length:F1} m = bridge {bridgeLen:F1} m + connectors " +
            $"{length - bridgeLen:F1} m, {modules} curved modules" +
            $"{(useEnds ? " w/ start+end once" : "")}, coverage " +
            $"{coverage:F1}/{length:F1} m, max joint gap {maxGap:F2} m");
    }

    private static List<Vector3> Reversed(List<Vector3> path)
    {
        var copy = new List<Vector3>(path);
        copy.Reverse();
        return copy;
    }

    /// <summary>Skin one module mesh along the span curve: every vertex keeps
    /// its local cross-section (x right, y up) but its local Z becomes the arc
    /// distance <c>seat + (z - z0)</c> along the same sampled polyline the
    /// rails use, with the local frame (yaw + pitch) at that arc point. The
    /// result is a rigid-free bend: no chord faceting at any curvature.</summary>
    private delegate void ModulePathSample98(float distance, out Vector3 position, out Vector3 direction);

    private static void BendModule(SceneAssets assets, SplineBuildStats stats,
        List<Vector3> path, float pathLength, SplineAssetMeshInfo info,
        float seat, float z0, float cx, float lift = TrackLift,
        float longitudinalScale = 1f, bool reverseRun = false, float reverseAnchor = 0f,
        bool extendEndPlanes = false, ModulePathSample98? sampleCurve = null)
    {
        MeshData src = assets.Meshes[info.MeshId];
        float originArc = Math.Clamp(seat, 0, pathLength);
        Vector3 sourceOrigin922;
        if (sampleCurve is null) Sample(path, originArc, out sourceOrigin922, out _);
        else sampleCurve(originArc, out sourceOrigin922, out _);
        (List<float> verts, List<uint> indices) = stats.BentBucket(src.MaterialId,sourceOrigin922);
        uint baseIndex = (uint)(verts.Count / MeshData.VertexStrideFloats);
        for (int v = 0; v < src.VertexCount; v++)
        {
            float x = src.Vertices[v * 8] - cx;
            float y = src.Vertices[v * 8 + 1];
            float z = src.Vertices[v * 8 + 2];
            if (reverseRun) x = -x;
            float run = reverseRun ? reverseAnchor - z : z - z0;
            float arc = seat + run * longitudinalScale;
            float s = Math.Clamp(arc, 0f, pathLength);
            Vector3 pos, dir;
            if (sampleCurve is null) Sample(path, s, out pos, out dir);
            else sampleCurve(s, out pos, out dir);
            if (extendEndPlanes) pos += dir * (arc - s);
            Matrix4 rot = Orient(dir);
            Vector3 world = pos + new Vector3(0f, lift, 0f) +
                Vector3.TransformPosition(new Vector3(x, y, 0f), rot);
            var normal = new Vector3(
                src.Vertices[v * 8 + 3], src.Vertices[v * 8 + 4],
                src.Vertices[v * 8 + 5]);
            if (reverseRun) normal = new Vector3(-normal.X,normal.Y,-normal.Z);
            Vector3 n = Vector3.TransformVector(normal, rot);
            verts.Add(world.X); verts.Add(world.Y); verts.Add(world.Z);
            verts.Add(n.X); verts.Add(n.Y); verts.Add(n.Z);
            verts.Add(src.Vertices[v * 8 + 6]); verts.Add(src.Vertices[v * 8 + 7]);
        }
        foreach (uint index in src.Indices)
            indices.Add(baseIndex + index);
    }

    /// <summary>Rail-above-terrain profile along a span path: (max clearance in
    /// m, fraction of samples elevated by 2 m+). (MaxValue, 1) when terrain
    /// data is absent (never invent a skip).</summary>
    private static (float Max, float Elevated) SpanClearance(SceneAssets assets,
        List<Vector3> path)
    {
        TerrainData? terrain = assets.Terrain;
        if (terrain is null || terrain.Sections.Count == 0)
            return (float.MaxValue, 1f);
        float length = PolylineLength(path);
        int samples = Math.Clamp((int)MathF.Ceiling(length / 4f), 2, 256);
        float best = float.MinValue;
        int elevated = 0, counted = 0;
        for (int k = 0; k <= samples; k++)
        {
            Sample(path, length * k / samples, out Vector3 pos, out _);
            if (terrain.SampleHeight(pos.X, pos.Z) is float h)
            {
                float drop = pos.Y - h;
                best = MathF.Max(best, drop);
                if (drop >= 2f)
                    elevated++;
                counted++;
            }
        }
        return best == float.MinValue
            ? (float.MaxValue, 1f)
            : (best, counted > 0 ? (float)elevated / counted : 0f);
    }

    /// <summary>Local Z span of a module group's meshes (origin at z=0 for the
    /// current assets, but the start/end steel pieces carry z0 != 0).</summary>
    private static bool SeatClassicRailBridgeEndCells98(SplineAssetInfo asset, float length,
        Action<string, float, float, float> emit)
    {
        if (asset.LocalBridge98 is not { UsesLegacyRailEndCells: true } bridge) return false;

        // TrackBridge reserves each authored end only while a positive body
        // interval remains, then truncates the interior divided by its period.
        // BridgeSpec draws both end roles at their authored scale.
        float head = bridge.EndLength < length ? bridge.EndLength : 0f;
        float tail = bridge.EndLength < length - head ? bridge.EndLength : 0f;
        float interior = length - head - tail;
        int count = Math.Max(1, (int)(interior / asset.SegmentLengthM));
        float step = interior / count;
        if (head > 0f) emit("initiator", 0f, head, 1f);
        for (int cell = 0; cell < count; cell++)
            emit("body", head + cell * step, step, step / asset.SegmentLengthM);
        if (tail > 0f) emit("terminator", length - tail, tail, 1f);
        return true;
    }

    private static bool ApplyClassicBridgeCells98(SplineAssetInfo asset,
        ref float body, ref float start, ref float end, ref float bodyOrigin, ref float startOrigin, ref float endOrigin)
    {
        if (asset.LocalBridge98 is not { EndLength: > 0f } bridge) return false;
        body = asset.SegmentLengthM;
        start = end = bridge.EndLength;
        bodyOrigin = startOrigin = endOrigin = 0f;
        return true;
    }

    private static (float Z0, float Z1) GroupZSpan(SceneAssets assets,
        List<SplineAssetMeshInfo> group)
    {
        float min = float.MaxValue, max = float.MinValue;
        foreach (SplineAssetMeshInfo m in group)
        {
            MeshData data = assets.Meshes[m.MeshId];
            min = MathF.Min(min, data.AabbMin.Z);
            max = MathF.Max(max, data.AabbMax.Z);
        }
        return min <= max ? (min, max) : (0f, 0f);
    }

    private static List<int>[] Adjacency(TrackData g)
    {
        var adj = new List<int>[g.VertexCount];
        for (int v = 0; v < adj.Length; v++)
            adj[v] = new List<int>(2);
        for (int e = 0; e < g.EdgeCount; e++)
        {
            int a = (int)g.Edges[e * 2], b = (int)g.Edges[e * 2 + 1];
            adj[a].Add(b);
            adj[b].Add(a);
        }
        var seams = new Dictionary<(int X, int Y, int Z), int>();
        for (int v = 0; v < g.VertexCount; v++)
        {
            Vector3 p = g.Vertex(v);
            var key = ((int)MathF.Round(p.X * 1000f), (int)MathF.Round(p.Y * 1000f),
                       (int)MathF.Round(p.Z * 1000f));
            if (seams.TryGetValue(key, out int other))
            {
                adj[v].Add(other);
                adj[other].Add(v);
            }
            else
                seams[key] = v;
        }
        return adj;
    }

    /// <summary>
    /// Path of a TLB2 span. All struct21 spans have contiguous index runs; the
    /// struct20 export had 3 of 11 spans trimmed from BFS paths whose vertex
    /// indices jump (report 19 Â§5), so a profile walk follows the track graph
    /// from the start vertex picking the neighbour that matches the declared
    /// railZ profile (dormant fallback, kept for re-exports).
    /// Both candidates are scored on declared length and end level; the better
    /// one wins. No path is invented: a failed walk keeps the index run.
    /// </summary>
    private static List<Vector3> ResolveSpanPath(TrackData track, List<int>[] adj,
        BridgeSpan2 span, out string source)
    {
        var index = new List<Vector3>(span.VertexCount);
        for (int v = 0; v < span.VertexCount; v++)
            index.Add(track.Vertex(span.StartVertex + v));
        if (span.HighlandSourceType98 is not null)
        {
            source = "authored Highland curve";
            return index;
        }
        List<Vector3> profile = ProfileWalk(track, adj, span);

        float indexCost = PathCost(index, span);
        float profileCost = profile.Count >= 2 ? PathCost(profile, span) : float.MaxValue;
        if (profileCost < indexCost)
        {
            source = $"profile walk, level err {MathF.Abs(profile[^1].Y - span.RailZEnd):F2} m";
            return profile;
        }
        source = indexCost < 0.02f ? "index run" :
            $"index run, length err {MathF.Abs(PolylineLength(index) - span.LengthM):F1} m";
        return index;
    }

    private static List<Vector3> ProfileWalk(TrackData track, List<int>[] adj,
        BridgeSpan2 span)
    {
        var path = new List<int>(span.VertexCount) { span.StartVertex };
        int prev = -1;
        for (int k = 1; k < span.VertexCount; k++)
        {
            float expected = span.RailZStart + (span.RailZEnd - span.RailZStart) *
                k / (span.VertexCount - 1);
            int best = -1;
            float bestDelta = float.MaxValue;
            foreach (int w in adj[path[^1]])
            {
                if (w == prev)
                    continue;
                float delta = MathF.Abs(track.Vertex(w).Y - expected);
                if (delta < bestDelta)
                {
                    bestDelta = delta;
                    best = w;
                }
            }
            if (best < 0)
                return new List<Vector3>();
            prev = path[^1];
            path.Add(best);
        }
        var result = new List<Vector3>(path.Count);
        foreach (int v in path)
            result.Add(track.Vertex(v));
        return result;
    }

    private static float PathCost(List<Vector3> path, BridgeSpan2 span)
    {
        float length = PolylineLength(path);
        float lengthErr = MathF.Abs(length - span.LengthM) / MathF.Max(span.LengthM, 1f);
        float levelErr = MathF.Abs(path[^1].Y - span.RailZEnd) /
            MathF.Max(1f, MathF.Abs(span.RailZEnd - span.RailZStart) + 1f);
        return lengthErr + levelErr;
    }

    /// <summary>Road steel bridge (-1:1058) follows its own native rBkt path.
    /// The start and end modules each appear once, in native +Z direction;
    /// repeating main pieces fill the interior at the authored deck height.</summary>
    private static void BuildRoadBridge(SceneAssets assets, List<SplinePlacement> placements,
        SplineBuildStats stats)
    {
        if (assets.Roads is null)
            return;

        TrackData roads = assets.Roads;
        foreach (LinkHandle handle in assets.LinkHandles)
        {
            if (handle.Kind != "rBkt" || handle.Class != "road" ||
                !assets.SplineAssets.TryGetValue(handle.Kuid, out SplineAssetInfo? asset) ||
                asset.Class != "bridge")
                continue;
            int[] edges = TrackNetwork.ResolveHandleSourceEdges(assets, handle.Handle, out _);
            if (edges.Length == 0)
                continue;
            int a = (int)roads.Edges[edges[0] * 2];
            int b = (int)roads.Edges[edges[0] * 2 + 1];
            Vector3 nativeStart = new(handle.A[0], handle.A[1], handle.A[2]);
            int current = (roads.Vertex(a) - nativeStart).LengthSquared <
                          (roads.Vertex(b) - nativeStart).LengthSquared ? a : b;
            var path = new List<Vector3> { roads.Vertex(current) };
            foreach (int e in edges)
            {
                a = (int)roads.Edges[e * 2];
                b = (int)roads.Edges[e * 2 + 1];
                current = a == current ? b : a;
                path.Add(roads.Vertex(current));
            }
            float length = PolylineLength(path);
            List<SplineAssetMeshInfo> main = PickGroup(assets, asset, "main");
            List<SplineAssetMeshInfo> start = PickGroup(assets, asset, "start");
            List<SplineAssetMeshInfo> end = PickGroup(assets, asset, "end");
            (float m0, float m1) = GroupZSpan(assets, main);
            (float s0, float s1) = GroupZSpan(assets, start);
            (float e0, float e1) = GroupZSpan(assets, end);
            float mainLen = m1 - m0, startLen = s1 - s0, endLen = e1 - e0;
            bool originalHoweDeck = assets.MapId == NorthbayFreeDrive98.MapId && assets.SourceRailTopology98 &&
                handle.Kuid == "63290:37002" && asset.SegmentLengthM == 2.286f;
            if (originalHoweDeck)
            {
                mainLen = asset.SegmentLengthM;
                startLen = endLen = 2.794f;
                m0 = s0 = 0f;
                // The end deck mesh has this original longitudinal offset.
                e0 = 0.0018100738525390625f;
            }
            void Emit(List<SplineAssetMeshInfo> group, float seat, float z0, float scale = 1f)
            {
                foreach (SplineAssetMeshInfo mesh in group)
                {
                    BendModule(assets, stats, path, length, mesh, seat, z0, 0f,
                        RoadBridgeLift, scale, extendEndPlanes: originalHoweDeck);
                    stats.RoadBridgeModules++;
                }
            }
            // Start/end are already authored facing along +Z. Seat from their
            // actual bounds; never rotate the end backwards into the deck.
            Emit(start, 0f, s0);
            float interior = MathF.Max(0f, length - startLen - endLen);
            int slots = Math.Max(1, (int)MathF.Round(interior / mainLen));
            float step = interior / slots;
            for (int i = 0; i < slots; i++)
                Emit(main, startLen + i * step, m0, step / mainLen);
            Emit(end, length - endLen, e0);
            stats.SpanLog.Add($"road bridge h{handle.Handle} {handle.Kuid}: full authored " +
                $"{length:F2} m path, {slots} main modules, start/end once (no flip)");
        }
    }

    private static List<SplineAssetMeshInfo> PickGroup(SceneAssets assets,
        SplineAssetInfo asset, string kind)
    {
        var result = new List<SplineAssetMeshInfo>();
        if (asset.LocalBridge98 is not null && !asset.Roles.ContainsKey("divider"))
        {
            string role = kind == "start" ? "initiator" : kind == "end" ? "terminator" : "body";
            if (asset.Roles.TryGetValue(role, out var parts))
                result.AddRange(parts.Where(mesh => !IsShadow(assets, mesh)));
            return result;
        }
        foreach (SplineAssetMeshInfo mesh in asset.Meshes)
        {
            if (IsShadow(assets, mesh))
                continue;
            string name = BaseName(mesh.File);
            bool isStart = name.EndsWith("_start", StringComparison.OrdinalIgnoreCase) ||
                           name.EndsWith("_endf", StringComparison.OrdinalIgnoreCase);
            bool isEnd = name.EndsWith("_end", StringComparison.OrdinalIgnoreCase) ||
                         name.EndsWith("_endb", StringComparison.OrdinalIgnoreCase) ||
                         name.EndsWith("_end_start", StringComparison.OrdinalIgnoreCase);
            if (kind == "start" && isStart)
                result.Add(mesh);
            else if (kind == "end" && isEnd)
                result.Add(mesh);
            else if (kind == "main" && !isStart && !isEnd)
                result.Add(mesh);
        }
        return result;
    }

    private static float DeckCentreX(SceneAssets assets, List<SplineAssetMeshInfo> group)
    {
        float min = float.MaxValue, max = float.MinValue;
        foreach (SplineAssetMeshInfo m in group)
        {
            MeshData data = assets.Meshes[m.MeshId];
            min = MathF.Min(min, data.AabbMin.X);
            max = MathF.Max(max, data.AabbMax.X);
        }
        return min <= max ? (min + max) * 0.5f : 0f;
    }

    private static float PolylineLength(List<Vector3> path)
    {
        float total = 0f;
        for (int i = 0; i + 1 < path.Count; i++)
            total += (path[i + 1] - path[i]).Length;
        return total;
    }

    /// <summary>Samples the polyline at arc distance s (clamped) with its
    /// tangent from the containing segment.</summary>
    private static int ChainSegment20261106(float[] arc,int count,float value)
    {
        int lo=1,hi=count-1;
        while(lo<hi){int mid=lo+(hi-lo)/2;if(arc[mid]<value)lo=mid+1;else hi=mid;}
        return Math.Clamp(lo-1,0,count-2);
    }
    private sealed class ArcLookup20261106
    {
        internal readonly int[] Segments;internal readonly float[] Starts,Ends;
        internal readonly int Count;internal readonly Vector3 First,Last;
        internal ArcLookup20261106(List<Vector3> path)
        {
            Count=path.Count;First=path[0];Last=path[^1];var segments=new List<int>();var starts=new List<float>();var ends=new List<float>();float dist=0;
            for(int i=0;i+1<path.Count;i++){float len=(path[i+1]-path[i]).Length;if(len<1e-5f)continue;segments.Add(i);starts.Add(dist);dist+=len;ends.Add(dist);}
            Segments=segments.ToArray();Starts=starts.ToArray();Ends=ends.ToArray();
        }
    }
    private static void Sample(List<Vector3> path,float s,out Vector3 pos,out Vector3 dir)
    {
        // Short rail pieces are cheaper to scan and must not retain per-piece
        // index arrays for the lifetime of a large route build.
        if(path.Count<=8 || _sampleIndices20261106 is not{} cache){SampleLinear20261106(path,s,out pos,out dir);return;}
        if(!cache.TryGetValue(path,out var arc)||arc.Count!=path.Count||arc.First!=path[0]||arc.Last!=path[^1])cache[path]=arc=new(path);
        int lo=0,hi=arc.Ends.Length;
        while(lo<hi){int mid=lo+(hi-lo)/2;if(arc.Ends[mid]>=s)hi=mid;else lo=mid+1;}
        if(lo==arc.Ends.Length){SampleLinear20261106(path,s,out pos,out dir);return;}
        int i=arc.Segments[lo];float dist=arc.Starts[lo];Vector3 a=path[i],b=path[i+1],d=b-a;float len=d.Length;
                pos = a + d * ((s - dist) / len);
                Vector3 start = i>0 ? path[i+1]-path[i-1] : d;
                Vector3 finish = i+2<path.Count ? path[i+2]-path[i] : d;
                start = start.LengthSquared>1e-12f ? Vector3.Normalize(start) : d/len;
                finish = finish.LengthSquared>1e-12f ? Vector3.Normalize(finish) : d/len;
                Vector3 tangent=Vector3.Lerp(start,finish,(s-dist)/len);
                dir=tangent.LengthSquared>1e-12f ? Vector3.Normalize(tangent) : d/len;
    }

    private static void SampleLinear20261106(List<Vector3> path, float s, out Vector3 pos,
        out Vector3 dir)
    {
        float dist = 0f;
        for (int i = 0; i + 1 < path.Count; i++)
        {
            Vector3 a = path[i];
            Vector3 b = path[i + 1];
            Vector3 d = b - a;
            float len = d.Length;
            if (len < 1e-5f)
                continue;
            if (dist + len >= s)
            {
                pos = a + d * ((s - dist) / len);
                Vector3 start = i>0 ? path[i+1]-path[i-1] : d;
                Vector3 finish = i+2<path.Count ? path[i+2]-path[i] : d;
                start = start.LengthSquared>1e-12f ? Vector3.Normalize(start) : d/len;
                finish = finish.LengthSquared>1e-12f ? Vector3.Normalize(finish) : d/len;
                Vector3 tangent=Vector3.Lerp(start,finish,(s-dist)/len);
                dir=tangent.LengthSquared>1e-12f ? Vector3.Normalize(tangent) : d/len;
                return;
            }
            dist += len;
        }
        Vector3 last = path[^1];
        Vector3 prev = path[^2];
        pos = last;
        dir = Vector3.Normalize(last - prev);
    }

    private static bool SegmentsCross(Vector3 a, Vector3 b, Vector3 c, Vector3 d,
        out float t, out float u)
    {
        t = u = 0f;
        float rx = b.X - a.X, rz = b.Z - a.Z;
        float sx = d.X - c.X, sz = d.Z - c.Z;
        float den = rx * sz - rz * sx;
        if (MathF.Abs(den) < 1e-9f)
            return false;
        t = ((c.X - a.X) * sz - (c.Z - a.Z) * sx) / den;
        u = ((c.X - a.X) * rz - (c.Z - a.Z) * rx) / den;
        return t is >= 0f and <= 1f && u is >= 0f and <= 1f;
    }

    // ---------------------------------------------------------------- emission

    private static void Add(SceneAssets assets, List<SplinePlacement> placements,
        int meshId, Matrix4 model, string clazz = "track", string kuid = "")
    {
        MeshData src = assets.Meshes[meshId];
        // fix24: a mesh whose run is authored along another axis is rotated so
        // its run maps onto the chain tangent (identity for Z-run meshes).
        Matrix4 fixedModel = model;
        (Vector3 lo, Vector3 hi) = TransformAabb(src.AabbMin, src.AabbMax, fixedModel);
        placements.Add(new SplinePlacement
        {
            MeshId = meshId,
            Model = fixedModel,
            WorldMin = lo,
            WorldMax = hi,
            Class = clazz,
            Kuid = kuid,
        });
    }

    private static (Vector3 Min, Vector3 Max) TransformAabb(Vector3 min, Vector3 max,
        Matrix4 m)
    {
        Vector3 lo = new(float.MaxValue);
        Vector3 hi = new(float.MinValue);
        for (int i = 0; i < 8; i++)
        {
            var corner = new Vector3(
                (i & 1) == 0 ? min.X : max.X,
                (i & 2) == 0 ? min.Y : max.Y,
                (i & 4) == 0 ? min.Z : max.Z);
            Vector3 world = Vector3.TransformPosition(corner, m);
            lo = Vector3.ComponentMin(lo, world);
            hi = Vector3.ComponentMax(hi, world);
        }
        return (lo, hi);
    }

    // ------------------------------------- TRACKTRUTH2: the style gallery ----

    /// <summary>One gallery tile: the catalog style it renders, the straight
    /// demo run's world box and the camera that frames it.</summary>
    public sealed class StyleGalleryTile
    {
        public required string Kuid { get; init; }
        public required string Username { get; init; }
        public required string Class { get; init; }
        public required int Index { get; init; }
        public required Vector3 Origin { get; init; }
        public required float RunLength { get; init; }
        public required Vector3 BoxMin { get; init; }
        public required Vector3 BoxMax { get; init; }
        public required string CamSpec { get; init; }
        /// <summary>Distinct catalog mesh names emitted for this tile.</summary>
        public required List<string> Meshes { get; init; }
        public required int Instances { get; init; }
    }

    /// <summary>
    /// TRACKTRUTH2 (--style-gallery): one straight demo run per entry of
    /// catalog/spline_assets.json, laid out on a grid with the exact mesh
    /// selection the route renderer uses (Groups/ChooseMeshes/PickGroup, the
    /// class lift, the asset period), so every style's mesh + texture can be
    /// inspected side by side against the game references.
    /// </summary>
    public static List<StyleGalleryTile> BuildStyleGallery(SceneAssets assets,
        List<SplinePlacement> placements)
    {
        var tiles = new List<StyleGalleryTile>();
        const float colPitch = 300f;
        const float rowPitch = 300f;
        int index = 0;
        foreach ((string kuid, SplineAssetInfo asset) in
                 assets.SplineAssets.OrderBy(kv => kv.Key, StringComparer.Ordinal))
        {
            int col = index % 3;
            int row = index / 3;
            // base offset keeps every tile clear of the route (GL z <= 0); the
            // Portal catalog mesh is 350 m long, so it gets its own far lane
            var origin = asset.Class == "portal"
                ? new Vector3(2000f, 0f, 300f)
                : new Vector3(500f + col * colPitch, 0f, 300f + row * rowPitch);
            var dir = new Vector3(1f, 0f, 0f);
            Matrix4 rot = Orient(dir);
            float period = MathF.Max(Period(asset), 1f);
            float run = asset.Class switch
            {
                "bridge" => MathF.Max(period * 2.5f, 60f),
                "portal" => 16f,
                _ => Math.Clamp(period * 3f, 24f, 120f),
            };
            float lift = asset.Class == "rail" ? TrackLift
                : asset.Class == "road" ? RoadLift : 0f;
            int first = placements.Count;

            void Emit(List<SplineAssetMeshInfo> group, float seat, float z0)
            {
                Matrix4 model = rot * Matrix4.CreateTranslation(
                    origin + dir * (seat - z0) + new Vector3(0f, lift, 0f));
                foreach (SplineAssetMeshInfo mesh in group)
                    Add(assets, placements, mesh.MeshId, model);
            }

            List<List<SplineAssetMeshInfo>> groups = Groups(assets, asset);
            if (asset.Class == "bridge")
            {
                List<SplineAssetMeshInfo> main = PickGroup(assets, asset, "main");
                if (main.Count == 0)
                    main = AllMeshes(assets, asset);
                List<SplineAssetMeshInfo> start = PickGroup(assets, asset, "start");
                List<SplineAssetMeshInfo> end = PickGroup(assets, asset, "end");
                (float m0, float m1) = GroupZSpan(assets, main);
                float mainLen = m1 - m0;
                float startLen = 0f, endLen = 0f, s0 = 0f, e0 = 0f;
                if (start.Count > 0)
                {
                    var sp = GroupZSpan(assets, start);
                    s0 = sp.Z0;
                    startLen = sp.Z1 - sp.Z0;
                }
                if (end.Count > 0)
                {
                    var ep = GroupZSpan(assets, end);
                    e0 = ep.Z0;
                    endLen = ep.Z1 - ep.Z0;
                }
                bool useEnds = start.Count > 0 && end.Count > 0 &&
                               run >= startLen + endLen + mainLen;
                if (useEnds)
                {
                    Emit(start, 0f, s0);
                    for (float s = startLen; s + mainLen <= run - endLen + 0.5f;
                         s += period)
                        Emit(main, s, m0);
                    Emit(end, run - endLen, e0);
                }
                else
                {
                    for (float s = 0; s + mainLen <= run + 0.5f; s += period)
                        Emit(main, s, m0);
                }
            }
            else if (asset.Class == "trees")
            {
                // one seat per mesh-group variant, so every group the route
                // renderer can pick is visible in its own tile
                int g = 0;
                foreach (List<SplineAssetMeshInfo> group in groups)
                {
                    float z0 = GroupZSpan(assets, group).Z0;
                    Emit(group, g * period, z0);
                    g++;
                }
            }
            else if (groups.Count > 0)
            {
                List<SplineAssetMeshInfo> chosen =
                    ChooseMeshes(asset, asset.Class, groups);
                if (chosen.Count > 0)
                {
                    float z0 = GroupZSpan(assets, chosen).Z0;
                    for (float s = 0; s < run - 1e-3f; s += period)
                        Emit(chosen, s, z0);
                }
            }

            Vector3 boxMin = new(float.MaxValue);
            Vector3 boxMax = new(float.MinValue);
            var meshNames = new SortedSet<string>(StringComparer.Ordinal);
            for (int k = first; k < placements.Count; k++)
            {
                boxMin = Vector3.ComponentMin(boxMin, placements[k].WorldMin);
                boxMax = Vector3.ComponentMax(boxMax, placements[k].WorldMax);
                meshNames.Add(assets.Meshes[placements[k].MeshId].Name);
            }
            if (placements.Count == first)
            {
                boxMin = origin;
                boxMax = origin + new Vector3(run, 1f, 1f);
            }
            Vector3 target = new Vector3(
                (boxMin.X + boxMax.X) * 0.5f,
                (boxMin.Y + boxMax.Y) * 0.5f,
                (boxMin.Z + boxMax.Z) * 0.5f);
            float extent = MathF.Max(MathF.Max(boxMax.X - boxMin.X,
                boxMax.Z - boxMin.Z), boxMax.Y - boxMin.Y);
            float dist = MathF.Max(extent * 1.15f, 18f);
            var camDir = Vector3.Normalize(new Vector3(0.45f, 0.42f, 0.78f));
            Vector3 camPos = target + camDir * dist;
            string cam = string.Format(System.Globalization.CultureInfo.InvariantCulture,
                "{0:F1},{1:F1},{2:F1},{3:F1},{4:F1},{5:F1},55",
                camPos.X, camPos.Y, camPos.Z, target.X, target.Y, target.Z);
            tiles.Add(new StyleGalleryTile
            {
                Kuid = kuid,
                Username = asset.Username,
                Class = asset.Class,
                Index = index,
                Origin = origin,
                RunLength = run,
                BoxMin = boxMin,
                BoxMax = boxMax,
                CamSpec = cam,
                Meshes = meshNames.ToList(),
                Instances = placements.Count - first,
            });
            index++;
        }
        string? dump = Environment.GetEnvironmentVariable(
            "TRAINZLAB_GALLERY_DUMP");
        if (!string.IsNullOrEmpty(dump))
        {
            using var w = new StreamWriter(dump);
            w.WriteLine("tile,mesh,x,y,z");
            for (int k = 0; k < placements.Count; k++)
            {
                int tile = 0;
                for (int t = 0; t < tiles.Count; t++)
                {
                    if (k < InstanceEnd(tiles, t))
                    {
                        tile = t;
                        break;
                    }
                }
                w.WriteLine($"{tile},{assets.Meshes[placements[k].MeshId].Name}," +
                            $"{placements[k].Model.M41:F1}," +
                            $"{placements[k].Model.M42:F1}," +
                            $"{placements[k].Model.M43:F1}");
            }
        }
        return tiles;
    }

    private static int InstanceEnd(List<StyleGalleryTile> tiles, int t)
    {
        int end = 0;
        for (int k = 0; k <= t; k++)
            end += tiles[k].Instances;
        return end;
    }
}
