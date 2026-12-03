using OpenTK.Mathematics;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

public static partial class SplineBuilder
{
    private static bool UsesClassicImportedRoles98(SplineAssetInfo asset) =>
        asset.UsesImportedSplineRoles98 && (asset.RigidLegacyRoad98 || asset.Roles.Count > 1) &&
        asset.Class is "road" or "fence" or "rail";

    private static bool UsesClassicRigidCatenary98(SplineAssetInfo asset) =>
        asset.RigidLegacyRoad98 && asset.SourceType.Trim().Equals("Catenary", StringComparison.OrdinalIgnoreCase);

    private sealed record ImportedSplineModule98(List<SplineAssetMeshInfo> Meshes, float Origin, float Width);

    private static ImportedSplineModule98 ImportedSplineModule(SceneAssets assets, SplineAssetInfo asset, string role)
    {
        var parts = asset.Roles.TryGetValue(role, out var authored) ?
            authored.Where(part => !IsShadow(assets, part)).ToList() : [];
        var (start, end) = GroupZSpan(assets, parts);
        return new(parts, start, end - start);
    }

    private static float ImportedSplinePeriod98(SplineAssetInfo asset) =>
        MathF.Max(asset.SegmentLengthM, .1f);

    internal readonly record struct LegacyBentRoadSpan98(NativeRailCurve Curve, float Length,
        Func<float, Vector3> ProjectPosition);

    private static void EmitLegacyBentRoadBody98(SceneAssets assets, SplineBuildStats stats,
        SplineAssetInfo asset, List<Vector3> path, TerrainData terrain, bool preserveHeight, LegacyBentRoadSpan98 fit)
    {
        Vector3[] points = path.ToArray();
        var distances = new float[points.Length];
        for (int i = 1; i < distances.Length; i++)
            distances[i] = distances[i - 1] + (points[i] - points[i - 1]).Length;
        var preserve = new bool[points.Length - 1];
        if (preserveHeight) Array.Fill(preserve, true);
        var body = ImportedSplineModule(assets, asset, "body");
        // TrackStretch 0x606a2c divides the native span into equally sized body cells.
        int count = Math.Max(1, checked((int)(fit.Length / asset.SegmentLengthM)));
        float step = fit.Length / count;
        for (int cell = 0; cell < count; cell++)
            foreach (var mesh in body.Meshes)
            {
                BendRoadPiece(assets, stats, points, distances, fit.Length, mesh, cell * step,
                    terrain, 0f, 1f, 1f, 0f, 0f, step, null, asset.Kuid, null, preserve,
                    sourceOrigin: 0f, sourceSpan: asset.SegmentLengthM, exactRoad: fit);
                stats.RoadPieces++;
            }
    }

    private static void EmitImportedClassSpline98(SceneAssets assets, SplineBuildStats stats, SplineAssetInfo asset,
        List<Vector3> points, bool[]? preserveHeight, float lift, bool conform, CorridorScan? corridor,
        TrackNetwork? network, bool openStart = true, bool openEnd = true)
    {
        Vector3[] chain = points.ToArray();
        var arc = new float[chain.Length];
        for (int i = 1; i < chain.Length; i++) arc[i] = arc[i - 1] + (chain[i] - chain[i - 1]).Length;
        float length = arc[^1];
        if (length < 1e-4f) return;

        var body = ImportedSplineModule(assets, asset, "body");
        if (asset.RigidLegacyRoad98 || asset.RigidLegacyOther98)
        {
            EmitRigidLegacySpline98(assets, stats, asset, body.Meshes, chain, arc, preserveHeight, conform,
                openStart, openEnd);
            return;
        }
        var start = ImportedSplineModule(assets, asset, "initiator");
        var divider = ImportedSplineModule(assets, asset, "divider");
        var end = ImportedSplineModule(assets, asset, "terminator");
        if (body.Meshes.Count == 0) return;
        float head = MathF.Min(start.Width, length * .5f);
        float tail = MathF.Min(end.Width, length * .5f);
        float interior = MathF.Max(0f, length - head - tail);
        int cells = Math.Max(1, checked((int)MathF.Ceiling(interior / ImportedSplinePeriod98(asset))));
        float step = interior / cells;
        float surface = MathF.Max(0, body.Meshes.Max(part => assets.Meshes[part.MeshId].AabbMax.Y));
        TerrainData? terrain = conform ? assets.Terrain : null;
        bool road = asset.Class == "road";

        Emit(start, 0f, head);
        for (int i = 0; i < cells && step > 0f; i++)
        {
            float seat = head + i * step;
            if (i > 0) Emit(divider with { Origin = 0 }, seat, MathF.Max(.001f, divider.Width));
            Emit(body, seat, step);
        }
        Emit(end, length - tail, tail);

        void Emit(ImportedSplineModule98 module, float seat, float target)
        {
            float source = MathF.Max(.001f, module.Width);
            foreach (var piece in module.Meshes)
            {
                if (road && terrain is { Sections.Count: > 0 })
                {
                    // One origin and span for every part of a role keeps the authored
                    // stagger between surfaces, panels and posts in the same module.
                    BendRoadPiece(assets, stats, chain, arc, length, piece, seat, terrain, surface, 1f,
                        1f, 0f, 0f, target, corridor, asset.Kuid, network, preserveHeight, lift, module.Origin, source);
                }
                else
                    BendModule(assets, stats, points, length, piece, seat, module.Origin, 0f, lift, target / source);
                if (road) stats.RoadPieces++;
                else stats.FencePieces++;
            }
        }
    }

    private static void EmitRigidLegacySpline98(SceneAssets assets, SplineBuildStats stats, SplineAssetInfo asset,
        List<SplineAssetMeshInfo> body, Vector3[] samples, float[] arc, bool[]? preserveHeight, bool conform,
        bool openStart, bool openEnd)
    {
        if (body.Count == 0) return;
        float length = arc[^1];
        // ANG1 TrackStretch 0x606a2c seats at span/count. TrackSpec 0x5b50f8 and 0x5b4f18
        // orient from adjacent positions and scale the authored local longitudinal axis about its origin.
        int count = Math.Max(1, checked((int)(length / asset.SegmentLengthM)));
        float step = length / count;
        float scale = step / asset.SegmentLengthM;
        TerrainData? terrain = conform ? assets.Terrain : null;
        Vector3 position = SampleSeat(0f);
        for (int cell = 0; cell < count; cell++)
        {
            Vector3 next = SampleSeat(cell + 1 == count ? length : (cell + 1) * step);
            Vector3 direction = next - position;
            if (direction.LengthSquared > 1e-8f)
            {
                Vector3 forward = direction.Normalized();
                Matrix4 frame = Orient(forward);
                // 0x5b4f18 holds the upright-height point over the original knot while pitching the body.
                Vector3 seat = position + asset.Upright * (Vector3.UnitY - Vector3.TransformVector(Vector3.UnitY, frame));
                Emit(body, seat, frame, scale);
                if (cell == 0 && openStart && asset.Roles.ContainsKey("initiator"))
                    Emit(ImportedSplineModule(assets, asset, "initiator").Meshes, position, frame, 1f);
                if (cell == count - 1 && openEnd && asset.Roles.ContainsKey("terminator"))
                {
                    // 0x5b4a28 keeps the endpoint and suppresses pitch for a positive upright height.
                    Matrix4 terminalFrame = asset.Upright > 0 ? Orient(-forward, 0f, 0f) : Orient(-forward);
                    Emit(ImportedSplineModule(assets, asset, "terminator").Meshes, next, terminalFrame, 1f);
                }
            }
            position = next;
        }

        void Emit(List<SplineAssetMeshInfo> parts, Vector3 seat, Matrix4 frame, float longitudinalScale)
        {
            foreach (var piece in parts)
            {
                MeshData source = assets.Meshes[piece.MeshId];
                var (vertices, indices) = stats.BentBucket(source.MaterialId, seat);
                uint first = (uint)(vertices.Count / MeshData.VertexStrideFloats);
                var words = source.Vertices;
                for (int at = 0; at < words.Length; at += MeshData.VertexStrideFloats)
                {
                    Vector3 local = new(words[at], words[at + 1], words[at + 2] * longitudinalScale);
                    Vector3 world = seat + Vector3.TransformVector(local, frame);
                    Vector3 normal = new(words[at + 3], words[at + 4], words[at + 5] / longitudinalScale);
                    normal = Vector3.TransformVector(normal, frame);
                    if (normal.LengthSquared > 0f) normal.Normalize();
                    vertices.Add(world.X); vertices.Add(world.Y); vertices.Add(world.Z);
                    vertices.Add(normal.X); vertices.Add(normal.Y); vertices.Add(normal.Z);
                    vertices.Add(words[at + 6]); vertices.Add(words[at + 7]);
                }
                foreach (uint index in source.Indices) indices.Add(first + index);
                if (UsesClassicRigidCatenary98(asset)) stats.WirePieces++;
                else if (asset.RigidLegacyOther98) stats.OtherPieces++;
                else stats.RoadPieces++;
            }
        }

        Vector3 SampleSeat(float distance)
        {
            int segment = ChainSegment20261106(arc, samples.Length, distance);
            float span = arc[segment + 1] - arc[segment];
            Vector3 seat = span > 0f ? Vector3.Lerp(samples[segment], samples[segment + 1],
                Math.Clamp((distance - arc[segment]) / span, 0f, 1f)) : samples[segment];
            if (preserveHeight?[segment] != true && terrain is { Sections.Count: > 0 } &&
                terrain.SampleSurfaceHeight(seat.X, seat.Z) is float ground)
                seat.Y = ground;
            return seat;
        }
    }

    private readonly record struct ImportedSplineDirection98(uint Owner, bool Forward, SplineAssetInfo? Asset);

    private static Dictionary<(int, int), ImportedSplineDirection98>? ImportedSplineDirections98(
        SceneAssets assets, string clazz, TrackData source, List<SplineStyleRun> styles, int[] runAt)
    {
        if (!assets.SplineAssets.Values.Any(asset => asset.Class == clazz && UsesClassicImportedRoles98(asset))) return null;
        var result = new Dictionary<(int, int), ImportedSplineDirection98>();
        foreach (var link in assets.LinkHandles)
        {
            if (link.Class != clazz || !assets.SplineAssets.TryGetValue(link.Kuid, out var asset) ||
                !UsesClassicImportedRoles98(asset) || !assets.SourceLinkPaths.TryGetValue(link.Handle, out var path) ||
                path.Length < 2) continue;
            if (path.Any(vertex => (uint)vertex >= (uint)source.VertexCount))
                throw new InvalidDataException($"handle {link.Handle}: invalid authored source path");
            string sourceStyle = TrackNetwork.ImportedSplineBaseStyle98(link.Kuid);
            Vector3 authoredStart = new(link.A[0], link.A[1], link.A[2]);
            bool forward = (source.Vertex(path[0]) - authoredStart).Length < .01f;
            for (int i = 0; i + 1 < path.Length; i++)
            {
                int first = path[i], second = path[i + 1];
                if (!MatchesSourceStyle(first) || !MatchesSourceStyle(second)) continue;
                result.TryAdd((first, second), new(link.Handle, forward, asset));
                result.TryAdd((second, first), new(link.Handle, !forward, asset));
            }

            bool MatchesSourceStyle(int vertex)
            {
                string style = styles[runAt[vertex]].Kuid;
                return style == link.Kuid || style == sourceStyle;
            }
        }
        return result;
    }

    private static Dictionary<int, SplineAssetInfo>? EmitImportedDriverRailDetails98(SceneAssets assets, SplineBuildStats stats,
        IReadOnlySet<int> alreadyEmitted, SmoothRailPath? railPath)
    {
        if (!assets.SplineAssets.Values.Any(asset => asset.Class == "rail" && UsesClassicImportedRoles98(asset))) return null;
        var edgesWithDetails = new Dictionary<int, SplineAssetInfo>();
        var index = new SourceLinkEdgeIndex88(assets);
        foreach (var link in assets.LinkHandles)
        {
            if (link.Class != "rail" || link.Kind == "rBkt" ||
                !assets.SplineAssets.TryGetValue(link.Kuid, out var asset) || !UsesClassicImportedRoles98(asset) ||
                !assets.SourceLinkPaths.TryGetValue(link.Handle, out var path) || path.Length < 2) continue;
            int[] edges = TrackNetwork.ResolveHandleSourceEdges(assets, link.Handle, out _, index);
            if (edges.Length == 0 || edges.Any(edge => alreadyEmitted.Contains(edge) || stats.DynamicDeckEdges.Contains(edge))) continue;
            var points = path.Select(assets.Track.Vertex).ToList();
            Vector3 authoredStart = new(link.A[0], link.A[1], link.A[2]);
            bool reverseSource = (points[0] - authoredStart).Length >= .01f;
            if (reverseSource) points.Reverse();
            ClassicImportedRailPath98? curve = railPath is null ? null :
                new(railPath, assets.Track, path, edges, reverseSource);
            EmitImportedRailDetails98(assets, stats, asset, points, curve);
            foreach (int edge in edges)
                if (!edgesWithDetails.TryAdd(edge, asset))
                    throw new InvalidDataException($"Rail edge {edge} has multiple imported spline owners.");
        }
        return edgesWithDetails;
    }

    private static void EmitImportedRailDetails98(SceneAssets assets, SplineBuildStats stats, SplineAssetInfo asset,
        List<Vector3> points, ClassicImportedRailPath98? curve = null)
    {
        float length = curve?.Length ?? PolylineLength(points);
        if (length < 1e-4f) return;
        var start = ImportedSplineModule(assets, asset, "initiator");
        var divider = ImportedSplineModule(assets, asset, "divider");
        var end = ImportedSplineModule(assets, asset, "terminator");
        Emit(start, 0f, start.Origin);
        if (divider.Meshes.Count != 0)
        {
            float period = ImportedSplinePeriod98(asset);
            for (int cell = 1; cell < MathF.Ceiling(length / period); cell++) Emit(divider, cell * period, 0f);
        }
        Emit(end, length, end.Origin + end.Width);

        void Emit(ImportedSplineModule98 module, float seat, float origin)
        {
            foreach (var piece in module.Meshes)
            {
                BendModule(assets, stats, points, length, piece, seat, origin, 0f,
                    sampleCurve: curve is null ? null : curve.Sample);
                stats.TrackPieces++;
            }
        }
    }
}
