using System.Runtime.CompilerServices;
using OpenTK.Mathematics;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

/// <summary>Prepare the loaded scene's rail tessellation from the decoded
/// source port owners before terrain fitting, the drivable graph and rail
/// meshes consume it. Source files, edge/vertex IDs and path indices stay
/// unchanged. This is a cold source geometry producer, not historical native
/// cache-generation restoration or a replacement for live junction ownership.</summary>
public static partial class NativeSourceSplineGeometry
{
    public sealed record Preparation(int Links, int Vertices, int InteriorVertices,
        float MaxDisplacementM, float MaxEndpointRoundingM);
    private sealed record SourceEdge(float[] Coefficients, uint Sector, float A, float B);
    private sealed record PreparedScene(Preparation Report, NativeAuthoredRouteBinding Binding,
        IReadOnlyDictionary<int, SourceEdge> Edges);
    private sealed record BoundNetwork(SceneAssets Assets, PreparedScene Scene, NativeRailPoseMap? Poses);
    private static readonly ConditionalWeakTable<SceneAssets, PreparedScene> Prepared = new();
    private static readonly ConditionalWeakTable<TrackNetwork, BoundNetwork> Networks = new();
    public static Preparation? Prepare(SceneAssets assets)
    {
        lock (Prepared) return PrepareCore(assets);
    }
    internal static NativeAuthoredRouteBinding RequireCurrentSourceBinding93(SceneAssets assets)
    {
        Prepare(assets);
        if(!Prepared.TryGetValue(assets,out var prepared)||!ReferenceEquals(prepared.Binding.Source,assets.AuthoredRoute))throw new InvalidDataException("Current native source binding is absent or belongs to a different scene.");
        return prepared.Binding;
    }
    private static Preparation? PrepareCore(SceneAssets assets)
    {
        if (Prepared.TryGetValue(assets, out var prior)) return prior.Report;
        if (!assets.NativeSplineIdentities || assets.AuthoredRoute is not { } source) return null;
        if (assets.Consists.SelectMany(c => c.Vehicles).Any(v => v.AuthoredSeed is null))
            throw new InvalidDataException("Source rail geometry requires every imported vehicle's authored seed.");
        var terrain = assets.AuthoredTerrain ?? throw new InvalidDataException("Source rail geometry requires authored terrain.");
        var resources = new NativeRouteResourceOwner(source);
        var acquired = NativeRouteResourceAcquisition.Initialize(resources, assets);
        if (!acquired.Complete) throw new InvalidDataException("Source rail geometry is missing an initialized shape.");
        var sectors = new NativeRouteSectorOwner(source, terrain);
        NativeRouteSectorAdmission.AdmitAll(sectors, terrain);
        string path = Path.Combine(assets.AssetsDir, "maps", assets.MapId, "authored_route.trk");
        var binding = NativeAuthoredRouteBinding.FromLiveScene(assets, UserTrackSourceInput93.ReadRouteBytes(assets), resources,
            sectors, new HashSet<uint>(), (_, _) => throw new InvalidOperationException("A cold geometry preparation cannot publish a point."));
        if (TryReadColdRails97f11(assets) is { } ready)
        {
            ready.Positions.CopyTo(assets.Track.Vertices, 0);
            Prepared.Add(assets, new(ready.Report, binding, ready.Edges));
            return ready.Report;
        }
        var proposed = new Dictionary<int, Vector3>();
        var edgePairs = new Dictionary<(int, int), int>();
        for (int e = 0; e < assets.Track.EdgeCount; e++)
        {
            int a = (int)assets.Track.Edges[e * 2], b = (int)assets.Track.Edges[e * 2 + 1];
            edgePairs[(Math.Min(a, b), Math.Max(a, b))] = e;
        }
        var sourceEdges = new Dictionary<int, SourceEdge>();
        var ends = new HashSet<int>(); int links = 0; float max = 0, endpoint = 0;
        var edgeIndex88=new SourceLinkEdgeIndex88(assets);
        foreach (var link in assets.LinkHandles.Where(l => l.Class == "rail"))
        {
            // Validate the immutable path/class/style contract before changing
            // any scene-local coordinates. A neighbouring same-style BFS is
            // not a substitute for this source link's ordered path.
            if (!assets.SourceLinkPaths.TryGetValue(link.Handle, out var ids) || ids.Length < 2)
                throw new InvalidDataException($"Source rail {link.Handle} has no authored sample path.");
            _ = TrackNetwork.ResolveHandleSourceEdges(assets, link.Handle, out _,edgeIndex88);
            var state = binding.Catalog.Build(link.Handle);
            var curve = state.Curve!;
            var coefficients = curve.Coefficients.ToArray();
            if (coefficients.Any(value => !float.IsFinite(value)))
                throw new InvalidDataException($"Source rail {link.Handle} has non-finite cubic controls.");
            Vector3 Point(float t)
            {
                var p = curve.Evaluate(t);
                return new(p.X + (short)state.Sector * 720f, p.Z,
                    -(p.Y + (short)(state.Sector >> 16) * 720f));
            }
            bool reverse = (Point(0) - assets.Track.Vertex(ids[0])).LengthSquared >
                (Point(1) - assets.Track.Vertex(ids[0])).LengthSquared;
            for (int i = 0; i + 1 < ids.Length; i++)
            {
                int a = ids[i], b = ids[i + 1];
                if (a == b || (assets.Track.Vertex(a) - assets.Track.Vertex(b)).LengthSquared < 1e-10f) continue;
                if (!edgePairs.TryGetValue((Math.Min(a, b), Math.Max(a, b)), out int edge))
                    throw new InvalidDataException($"Source rail {link.Handle} lost edge {a}/{b}.");
                float start = i / (float)(ids.Length - 1), end = (i + 1) / (float)(ids.Length - 1);
                if (reverse) { start = 1f - start; end = 1f - end; }
                if ((int)assets.Track.Edges[edge * 2] != a) (start, end) = (end, start);
                if (!sourceEdges.TryAdd(edge, new(coefficients, state.Sector, start, end)))
                    throw new InvalidDataException($"Source rail edge {edge} has more than one cubic owner.");
            }
            for (int i = 0; i < ids.Length; i++)
            {
                int vertex = ids[i]; var old = assets.Track.Vertex(vertex);
                var p = Point(reverse ? 1f - i / (float)(ids.Length - 1) : i / (float)(ids.Length - 1));
                if (!float.IsFinite(p.X) || !float.IsFinite(p.Y) || !float.IsFinite(p.Z))
                    throw new InvalidDataException($"Source rail {link.Handle} has a non-finite sample.");
                if (i == 0 || i == ids.Length - 1)
                {
                    // Source knots own topology. The cubic's binary32 t=1
                    // evaluation can round differently by a world-coordinate
                    // ULP; retain the exact shared authored knot for welding.
                    endpoint = MathF.Max(endpoint, (p - old).Length);
                    if ((p - old).Length > .002f)
                        throw new InvalidDataException($"Source rail {link.Handle} does not terminate at its authored knot.");
                    ends.Add(vertex); p = old;
                }
                if (proposed.TryGetValue(vertex, out var other) && (other - p).Length > .001f)
                    throw new InvalidDataException($"Conflicting source rail owners at vertex {vertex}.");
                proposed[vertex] = p; max = MathF.Max(max, (p - old).Length);
            }
            links++;
        }
        if (proposed.Count != assets.Track.VertexCount)
            throw new InvalidDataException($"Source rail geometry covers {proposed.Count}/{assets.Track.VertexCount} vertices.");
        if (sourceEdges.Count != assets.Track.EdgeCount)
            throw new InvalidDataException($"Source rail geometry covers {sourceEdges.Count}/{assets.Track.EdgeCount} edges.");
        // The map loader allocates this graph per scene. Only publish after
        // every link has been resolved and all shared owners agree.
        foreach (var pair in proposed)
        {
            int i = pair.Key * 3; var p = pair.Value;
            assets.Track.Vertices[i] = p.X; assets.Track.Vertices[i + 1] = p.Y; assets.Track.Vertices[i + 2] = p.Z;
        }
        var result = new Preparation(links, proposed.Count, proposed.Count - ends.Count, max, endpoint);
        Prepared.Add(assets, new(result, binding, sourceEdges));
        Console.WriteLine($"source rail geometry: {links} owners / {proposed.Count} vertices; " +
            $"{result.InteriorVertices} interior samples rebound, max correction {max:F4} m");
        return result;
    }

    /// <summary>Exact cold source cubic positions and analytic 3D derivative
    /// for the renderer/drivable path. Native point/body terrain projection is
    /// still its separate owner. Never re-fit a Catmull tangent across source
    /// stretches with different native controls.</summary>
    public static Func<int, float, (Vector3 Position, Vector3 Tangent)?>? EdgeSampler(SceneAssets assets)
    {
        if (Prepare(assets) is null) return null;
        var scene = Prepared.GetValue(assets, _ => throw new InvalidOperationException("Missing prepared source geometry."));
        return (edge, u) =>
        {
            if (!scene.Edges.TryGetValue(edge, out var source)) return null;
            u = Math.Clamp(u, 0f, 1f);
            float t = source.A + (source.B - source.A) * u;
            var p = NativeRailCurve.EvaluateCoefficients97f11(source.Coefficients, t);
            Vector3 position = new(p.X + (short)source.Sector * 720f, p.Z,
                -(p.Y + (short)(source.Sector >> 16) * 720f));
            if (u == 0f) position = assets.Track.Vertex((int)assets.Track.Edges[edge * 2]);
            else if (u == 1f) position = assets.Track.Vertex((int)assets.Track.Edges[edge * 2 + 1]);
            var c = source.Coefficients;
            float D(int i) => (3f * c[i] * t + 2f * c[i + 1]) * t + c[i + 2];
            Vector3 tangent = new(D(0), D(8), -D(4));
            if (source.B < source.A) tangent = -tangent;
            if (tangent.LengthSquared < 1e-12f)
                tangent = assets.Track.Vertex((int)assets.Track.Edges[edge * 2 + 1]) -
                    assets.Track.Vertex((int)assets.Track.Edges[edge * 2]);
            return (position, tangent.Normalized());
        };
    }

    /// <summary>Retain an exact source-path map for fresh layout bootstrap.
    /// The normal session still owns its own live junction controller and
    /// current/restored source state. This read-only producer publishes only
    /// the source's initial fitted mirror before any trains are bound.</summary>
    public static void BindNetwork(SceneAssets assets, TrackNetwork network)
        => BindNetwork(assets, network, null);

    internal static void BindNetwork(SceneAssets assets, TrackNetwork network, NativeTopologyGraph93? editorRail)
    {
        if (Networks.TryGetValue(network, out var old))
        {
            if (!ReferenceEquals(old.Assets, assets)) throw new InvalidDataException("Cross-scene source geometry network.");
            return;
        }
        if (Prepare(assets) is null) return;
        var scene = Prepared.GetValue(assets, _ => throw new InvalidOperationException("Source geometry was not prepared."));
        IReadOnlyList<NativeJunctionRecord> fitted;
#if TRAINZLAB_SURVEYOR_90S1
        if (editorRail is not null && assets.SourceRailTopology98)
            fitted = CurrentPreviewJunctions98(assets, network, editorRail);
        else
#endif
        {
            fitted = NativeCompletionBindings93.JunctionSources(assets,scene.Binding.Source).Records;
#if TRAINZLAB_SURVEYOR_90S1
            if (editorRail is not null && assets.HighlandSurveyorTrainPoses98)
                fitted = FitHighlandPreviewJunctions98(assets, network, editorRail, fitted);
#endif
        }
        var mirror = new NativeJunctionController(scene.Binding, fitted, () => network, assets);
        mirror.SynchroniseCurrentState();
        // Route Quick Drive can start without an imported consist. There is no
        // authored initial layout to bootstrap in that case; the live world
        // still constructs its separate pose owner for the train it spawns.
        bool needsRegistrationPoses = assets.NativeCompletion93 is not null || assets.UserTrackInput93 is not null;
        var poses = assets.Consists.Count > 0 || needsRegistrationPoses
            ? new NativeRailPoseMap(assets, network, scene.Binding.Route) : null;
        Networks.Add(network, new(assets, scene, poses));
    }

#if TRAINZLAB_SURVEYOR_90S1
    private static IReadOnlyList<NativeJunctionRecord> CurrentPreviewJunctions98(SceneAssets assets,
        TrackNetwork network, NativeTopologyGraph93 rail)
    {
        var source = rail.Source.Source;
        if (source is null && rail.KnotVertices.Count == 0) return Array.Empty<NativeJunctionRecord>();
        if (source is null || !ReferenceEquals(source, assets.AuthoredRoute) || !ReferenceEquals(rail.Track, assets.Track))
            throw new InvalidDataException("The Surveyor junctions need their current native rail graph.");
        var records = new List<NativeJunctionRecord>();
        foreach (var (knot, owner) in rail.KnotVertices)
        {
            var ports = source.Knots[knot].Handles.Where(handle => handle != uint.MaxValue).ToArray();
            if (ports.Length < 3) continue;
            int vertex = network.CanonicalTrackVertex(owner);
            var edges = new int[ports.Length];
            for (int i = 0; i < ports.Length; i++)
                if (!network.TryAuthoredIncidentEdge(assets, ports[i], vertex, out edges[i]))
                    throw new InvalidDataException($"Current Surveyor junction {knot} lost its authored port {ports[i]}.");
            records.Add(new($"junction:knot:{knot}", vertex, knot, edges, network.Vertex(vertex)));
        }
        return records.AsReadOnly();
    }
#endif

    private static IReadOnlyList<NativeJunctionRecord> FitHighlandPreviewJunctions98(SceneAssets assets,
        TrackNetwork network, NativeTopologyGraph93 rail, IReadOnlyList<NativeJunctionRecord> originals)
    {
        var source = assets.AuthoredRoute;
        if (source is null || source.Sha256 != HighlandProfile4Placement98.TrackSha ||
            !ReferenceEquals(rail.Source.Source, source) || !ReferenceEquals(rail.Track, assets.Track))
            throw new InvalidDataException("The Highland preview junction graph differs from its authored rail source.");
        var fitted = new List<NativeJunctionRecord>(originals.Count);
        foreach (var original in originals)
        {
            if (!rail.KnotVertices.TryGetValue(original.Knot, out int owner) ||
                !source.Knots.TryGetValue(original.Knot, out var knot))
                throw new InvalidDataException("The Highland preview lost the authored junction knot: " + original.Id);
            int vertex = network.CanonicalTrackVertex(owner);
            var ports = knot.Handles.Where(handle => handle != uint.MaxValue).ToArray();
            if (ports.Length != original.IncidentEdges.Length)
                throw new InvalidDataException("The Highland preview junction port count differs: " + original.Id);
            var edges = new int[ports.Length];
            for (int i = 0; i < ports.Length; i++)
                if (!network.TryAuthoredIncidentEdge(assets, ports[i], vertex, out edges[i]))
                    throw new InvalidDataException("The Highland preview lost an authored incident span: " + original.Id);
            fitted.Add(original with { JunctionNode = vertex, IncidentEdges = edges });
        }
        return fitted.AsReadOnly();
    }

    /// <summary>Bootstrap an imported initial layout by durable authored
    /// handle/arc, after a source-geometry correction. Never project an old
    /// exported world position onto a neighbouring rail. The immutable source
    /// rows remain provenance; loading a save subsequently applies its current
    /// saved state through the existing continuation path.</summary>
    public static List<ConsistVehicleData>? InitialLayout(TrackNetwork network, IReadOnlyList<ConsistVehicleData> source)
    {
        if (!Networks.TryGetValue(network, out var bound) || bound.Poses is not { } poses) return null;
        // Explicit generated/spawn/test layouts have their own positions and
        // must not be mistaken for the scene's imported initial session.
        if (!bound.Assets.Consists.Any(c => ReferenceEquals(c.Vehicles, source))) return null;
        var result = new List<ConsistVehicleData>(source.Count);
        foreach (var vehicle in source)
        {
            var seed = vehicle.AuthoredSeed ?? throw new InvalidDataException("Source geometry bootstrap needs an authored vehicle seed.");
            bound.Scene.Binding.Source.ValidateSeed(seed);
            var coordinate = new NativeTrackCoordinate((int)seed.Handle, BitConverter.UInt32BitsToSingle(seed.DistanceBits), seed.Forward);
            bool useSavedHighlandPose = bound.Assets.HighlandSavedRoster98;
#if TRAINZLAB_SURVEYOR_90S1
            useSavedHighlandPose |= bound.Assets.HighlandSurveyorTrainPoses98;
#endif
            if (useSavedHighlandPose)
            {
                if (bound.Scene.Binding.Source.Sha256 != HighlandProfile4Placement98.TrackSha ||
                    seed.SessionSha256 != HighlandProfile4Placement98.EntrySha || seed.ProfileSha256 != HighlandProfile4Placement98.ProfileSha ||
                    seed.ResolvedHandle != seed.Handle || seed.ResolvedForward != seed.Forward)
                    throw new InvalidDataException("Edited Highland vehicle pose lost its exact source-owned directed span.");
                coordinate = new((int)seed.ResolvedHandle, BitConverter.UInt32BitsToSingle(seed.ResolvedDistanceBits), seed.ResolvedForward);
            }
            if (!poses.TryResolve(coordinate, out var pose))
                throw new InvalidDataException($"{vehicle.Name}: authored initial rail handle/path does not bind.");
            result.Add(new ConsistVehicleData
            {
                Name = vehicle.Name, TraincarKuid = vehicle.TraincarKuid, Parts = vehicle.Parts, WorldYawDeg = vehicle.WorldYawDeg,
                PreparedPhysics98 = vehicle.PreparedPhysics98,
                AuthoredSeed = seed, SourceEdge = pose.Edge, Position = network.PositionAt(pose),
            });
        }
        return result;
    }
}
