using OpenTK.Mathematics;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

public sealed partial class TrackNetwork
{
    private static int[]? SourceRailCanonicalVertices98(TrackData track, SceneAssets? assets)
    {
        if (assets?.SourceRailTopology98 != true) return null;
        if (assets.MapId is not (NorthbayFreeDrive98.MapId or HighlandCompoundDriver98.Map) ||
            !ReferenceEquals(track, assets.Track) || assets.AuthoredRoute is not { } route || !assets.NativeSplineIdentities ||
            (assets.MapId == HighlandCompoundDriver98.Map && route.Sha256 != HighlandProfile4Placement98.TrackSha))
            throw new InvalidDataException("Explicit rail topology requires its original source map context.");

        int[] canonical = Enumerable.Range(0, track.VertexCount).ToArray();
        var assigned = new int[track.VertexCount];
        Array.Fill(assigned, -1);
        var knots = new Dictionary<uint, int>();
        foreach (var link in assets.LinkHandles.Where(link => link.Class == "rail"))
        {
            if (!route.Links.TryGetValue(link.Handle, out var native) ||
                link.KnotA != native.Start || link.KnotB != native.End ||
                !assets.SourceLinkPaths.TryGetValue(link.Handle, out var path) || path.Length < 2)
                throw new InvalidDataException($"Missing original rail ownership for {link.Handle}.");
            Vector3 a = new(link.A[0], link.A[1], link.A[2]);
            Vector3 b = new(link.B[0], link.B[1], link.B[2]);
            Vector3 p = track.Vertex(path[0]), q = track.Vertex(path[^1]);
            bool forward = (p - a).Length < .01f && (q - b).Length < .01f;
            bool reverse = (p - b).Length < .01f && (q - a).Length < .01f;
            if (forward == reverse)
                throw new InvalidDataException($"Rail knot direction is ambiguous for {link.Handle}.");
            Assign(path[0], forward ? native.Start : native.End);
            Assign(path[^1], forward ? native.End : native.Start);
            for (int i = 1; i + 1 < path.Length; i++)
            {
                if (assigned[path[i]] != -1)
                    throw new InvalidDataException($"Rail interior vertex has multiple owners at {link.Handle}.");
                assigned[path[i]] = -2;
            }
        }
        if (assigned.Contains(-1)) throw new InvalidDataException("Explicit rail ownership leaves unassigned vertices.");
        for (int vertex = 0; vertex < assigned.Length; vertex++)
            if (assigned[vertex] >= 0) canonical[vertex] = knots[(uint)assigned[vertex]];
        return canonical;

        void Assign(int vertex, uint knot)
        {
            int id = checked((int)knot);
            if (assigned[vertex] != -1 && assigned[vertex] != id)
                throw new InvalidDataException($"Rail vertex {vertex} has conflicting native knot identities.");
            assigned[vertex] = id;
            if (!knots.TryGetValue(knot, out int root)) knots.Add(knot, root = vertex);
            if (track.Vertex(root) != track.Vertex(vertex))
                throw new InvalidDataException($"Native knot {knot} has mismatched projected positions.");
            // The fitted export records the lowest vertex for a repeated source endpoint.
            // Select that same identity regardless of the order of the original span records.
            if (vertex < root) knots[knot] = vertex;
        }
    }
}
