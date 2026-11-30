using OpenTK.Mathematics;

namespace TrainzLab.Assets;

internal static class HighlandSplineRenderSpans98
{
    internal const string RouteKuid = "852338:100184:0";
    private const string Graph = "da75a5cf02ea2795d8624b99031eb755104ade42e17d076632fd7c4cbe2fde50";

    internal static (List<BridgeSpan2> Spans, HashSet<int> RailGuideStarts) Build(AuthoredRouteData source,
        TrackData track, TerrainData terrain, IReadOnlyDictionary<uint, int[]> paths, IReadOnlyList<LinkHandle> handles,
        IReadOnlyDictionary<string, SplineAssetInfo> splines, IReadOnlyList<MeshData> meshes)
    {
        if (source.HighlandCurves98 is not { } curves || source.Sha256 != Graph || source.Links.Count != 1067)
            throw new InvalidDataException("Highland bridge rendering requires the original partition graph.");
        var byHandle = handles.ToDictionary(row => row.Handle);
        var edges = new HashSet<(int, int)>();
        for (int edge = 0; edge < track.EdgeCount; edge++)
        {
            int a = checked((int)track.Edges[2 * edge]), b = checked((int)track.Edges[2 * edge + 1]);
            edges.Add((Math.Min(a, b), Math.Max(a, b)));
        }
        var spans = new List<BridgeSpan2>();
        var railGuideStarts = new HashSet<int>();
        var children = new HashSet<uint>();
        foreach (var link in source.Links.Values.Where(link => link.Kind == "rBkt").OrderBy(link => link.Id))
        {
            if (!byHandle.TryGetValue(link.Id, out var handle) || handle.Kind != "rBkt" || handle.Class != "rail" ||
                handle.Kuid != link.Kuid || handle.KnotA != link.Start || handle.KnotB != link.End ||
                !paths.TryGetValue(link.Id, out int[]? path) || path.Length != 129 || path[0] < 0 || path[^1] >= track.VertexCount ||
                !splines.TryGetValue(link.Kuid, out var asset) || asset.Class != "bridge" || asset.Meshes.Count == 0 ||
                asset.Meshes.Any(part => (uint)part.MeshId >= (uint)meshes.Count))
                throw new InvalidDataException($"Highland bridge {link.Id} has no original drawn body or projection path.");
            for (int i = 1; i < path.Length; i++)
                if (path[i] != path[i - 1] + 1 || !edges.Contains((path[i - 1], path[i])))
                    throw new InvalidDataException($"Highland bridge {link.Id} lost its ordered authored curve.");
            Vector3 first = track.Vertex(path[0]), last = track.Vertex(path[^1]);
            float length = curves[link.Id].Curve.Length;
            if (first != Endpoint(handle.A) || last != Endpoint(handle.B) || handle.LengthM != length || !(length > 0))
                throw new InvalidDataException($"Highland bridge {link.Id} no longer matches its authored endpoints or length.");
            foreach (var child in link.Children)
            {
                if (!children.Add(child.Link) || !byHandle.TryGetValue(child.Link, out var lane) || lane.Kind != "tSkt" ||
                    lane.Class != "rail" || !paths.TryGetValue(child.Link, out var lanePath) || lanePath.Length != 129 ||
                    link.Id != source.CompositeParents[child.Link])
                    throw new InvalidDataException($"Highland bridge {link.Id} has a missing or mismatched carried rail.");
                for (int i = 1; i < lanePath.Length; i++)
                    if (!edges.Contains((Math.Min(lanePath[i - 1], lanePath[i]), Math.Max(lanePath[i - 1], lanePath[i]))))
                        throw new InvalidDataException($"Highland bridge {link.Id} lost a carried rail edge.");
            }
            // Same authored Rails-only rule as LoadRailGuideSpans. Physical retaining walls
            // retain their real mesh parts even when their menu category is Rails.
            if (asset.SourceType.Equals("Rails", StringComparison.OrdinalIgnoreCase) && asset.Meshes.All(part =>
                meshes[part.MeshId].AabbMin.Y >= -.01f && meshes[part.MeshId].AabbMax.Y <= .5f))
                railGuideStarts.Add(path[0]);
            string structure = asset.SourceType;
            if (structure is not ("Rails" or "Bridges" or "Tunnels"))
                throw new InvalidDataException($"Highland bridge {link.Id} is missing its original structure type.");
            spans.Add(new BridgeSpan2
            {
                StartVertex = path[0], VertexCount = path.Length, KuidContent = int.Parse(link.Kuid.Split(':')[1],
                    System.Globalization.CultureInfo.InvariantCulture), KuidUser = int.Parse(link.Kuid.Split(':')[0],
                    System.Globalization.CultureInfo.InvariantCulture), RailZStart = first.Y, RailZEnd = last.Y,
                TerrainZStart = terrain.SampleSurfaceHeight(first.X, first.Z) ?? throw new InvalidDataException("Bridge start leaves the authored terrain."),
                TerrainZEnd = terrain.SampleSurfaceHeight(last.X, last.Z) ?? throw new InvalidDataException("Bridge end leaves the authored terrain."),
                LengthM = length, HighlandSourceType98 = structure
            });
        }
        if (spans.Count != 78 || children.Count != 137 || railGuideStarts.Count != 54)
            throw new InvalidDataException("Highland bridge bodies or carried rails differ from the original source layout.");
        return (spans, railGuideStarts);

        static Vector3 Endpoint(float[] point) => new(point[0], point[1], point[2]);
    }
}
