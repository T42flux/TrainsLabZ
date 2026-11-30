using OpenTK.Mathematics;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

/// <summary>Procedural fallback decks and portal frames, one mesh per material.</summary>
public sealed class StructureGeometry
{
    public required float[] StoneVertices { get; init; }
    public required uint[] StoneIndices { get; init; }
    public required float[] SteelVertices { get; init; }
    public required uint[] SteelIndices { get; init; }
    public required float[] PortalVertices { get; init; }
    public required uint[] PortalIndices { get; init; }
    /// <summary>Fallback spans actually built (skips no-path + bridges2-covered).</summary>
    public int BridgeSpans { get; init; }
}

/// <summary>
/// Procedural fallback geometry only (report 20): report 19's real spline
/// assets now draw the track, roads, fences, wires and trees, and the
/// bridges2.bin spans use their real asset modules. This file keeps the
/// report-16 deck+parapet boxes for legacy bridges.bin spans that bridges2
/// does not cover (unresolved rBkt records, report 19 §5) and the brick portal
/// frame, which has no per-span data.
/// </summary>
public static class TrackBuilder
{
    // ------------------------------------------------------------- structures
    public static StructureGeometry BuildStructures(TrackData track,
        IReadOnlyList<BridgeSpan> bridges, IReadOnlyList<PortalPlacement> portals,
        ISet<int>? coveredVertices = null)
    {
        var stoneV = new List<float>();
        var stoneI = new List<uint>();
        var steelV = new List<float>();
        var steelI = new List<uint>();
        var portV = new List<float>();
        var portI = new List<uint>();

        // edge adjacency for span path tracing
        var adj = new Dictionary<int, List<int>>();
        void Link(int a, int b)
        {
            if (!adj.TryGetValue(a, out List<int>? la)) adj[a] = la = new List<int>();
            if (!adj.TryGetValue(b, out List<int>? lb)) adj[b] = lb = new List<int>();
            la.Add(b);
            lb.Add(a);
        }
        for (int e = 0; e < track.EdgeCount; e++)
            Link((int)track.Edges[e * 2], (int)track.Edges[e * 2 + 1]);

        int builtSpans = 0;
        foreach (BridgeSpan span in bridges)
        {
            List<int> path = SpanPath(adj, span.StartVertex, span.EndVertex);
            if (path.Count < 2)
                continue;
            // skip spans whose path lies inside a bridges2 span (real assets)
            if (coveredVertices is not null)
            {
                bool covered = false;
                foreach (int pv in path)
                    if (coveredVertices.Contains(pv))
                    {
                        covered = true;
                        break;
                    }
                if (covered)
                    continue;
            }
            builtSpans++;
            List<float> v = span.Kind == 0 ? stoneV : steelV;
            List<uint> i = span.Kind == 0 ? stoneI : steelI;
            BuildBridgeSpan(track, path, v, i, stone: span.Kind == 0);
        }

        foreach (PortalPlacement portal in portals)
            BuildPortal(portal, portV, portI);

        return new StructureGeometry
        {
            StoneVertices = stoneV.ToArray(),
            StoneIndices = stoneI.ToArray(),
            SteelVertices = steelV.ToArray(),
            SteelIndices = steelI.ToArray(),
            PortalVertices = portV.ToArray(),
            PortalIndices = portI.ToArray(),
            BridgeSpans = builtSpans,
        };
    }

    private static List<int> SpanPath(Dictionary<int, List<int>> adj, int s, int t)
    {
        var prev = new Dictionary<int, int> { [s] = -1 };
        var q = new Queue<int>();
        q.Enqueue(s);
        while (q.Count > 0)
        {
            int u = q.Dequeue();
            if (u == t)
                break;
            foreach (int w in adj[u])
            {
                if (!prev.ContainsKey(w))
                {
                    prev[w] = u;
                    q.Enqueue(w);
                }
            }
        }
        if (!prev.ContainsKey(t))
            return new List<int>();
        var path = new List<int> { t };
        while (path[^1] != s)
            path.Add(prev[path[^1]]);
        path.Reverse();
        return path;
    }

    /// <summary>Stone/steel deck + parapets along a tessellated span path.</summary>
    private static void BuildBridgeSpan(TrackData track, List<int> path,
        List<float> verts, List<uint> indices, bool stone)
    {
        const float deckHalf = 2.35f;
        const float deckDrop = 0.65f;
        float deckTop = stone ? 0.02f : 0.05f;
        float parapetHalf = 0.30f;
        float parapetTop = stone ? 0.95f : 0.75f;
        float atTop = deckTop + parapetTop;

        for (int k = 0; k < path.Count - 1; k++)
        {
            Vector3 a = track.Vertex(path[k]);
            Vector3 b = track.Vertex(path[k + 1]);
            Vector3 delta = b - a;
            float len = delta.Length;
            if (len < 1e-3f)
                continue;
            Vector3 dir = delta / len;
            Vector3 side = Vector3.Cross(dir, Vector3.UnitY);
            if (side.LengthSquared < 1e-8f)
                continue;
            side = Vector3.Normalize(side);
            float v = len / 4f;

            // deck top (covers the gap under the track)
            AddQuad(verts, indices,
                a - side * deckHalf + new Vector3(0, deckTop, 0),
                a + side * deckHalf + new Vector3(0, deckTop, 0),
                b + side * deckHalf + new Vector3(0, deckTop, 0),
                b - side * deckHalf + new Vector3(0, deckTop, 0),
                Vector3.UnitY, (0f, 0f), (1f, 0f), (1f, v), (0f, v));

            // deck outer faces
            AddQuad(verts, indices,
                a - side * deckHalf + new Vector3(0, deckTop, 0),
                b - side * deckHalf + new Vector3(0, deckTop, 0),
                b - side * deckHalf + new Vector3(0, deckDrop, 0),
                a - side * deckHalf + new Vector3(0, deckDrop, 0),
                -side, (0f, 0f), (v, 0f), (v, 1f), (0f, 1f));
            AddQuad(verts, indices,
                a + side * deckHalf + new Vector3(0, deckTop, 0),
                a + side * deckHalf + new Vector3(0, deckDrop, 0),
                b + side * deckHalf + new Vector3(0, deckDrop, 0),
                b + side * deckHalf + new Vector3(0, deckTop, 0),
                side, (0f, 0f), (0f, v), (1f, v), (1f, 0f));

            // parapets: inner + outer + top on both sides
            foreach (float sgn in stackalloc[] { -1f, 1f })
            {
                Vector3 o = side * (deckHalf * sgn);
                Vector3 inn = side * ((deckHalf - parapetHalf) * sgn);
                Vector3 ta = a + o + new Vector3(0, atTop, 0);
                Vector3 tb = b + o + new Vector3(0, atTop, 0);
                Vector3 ia = a + inn + new Vector3(0, atTop, 0);
                Vector3 ib = b + inn + new Vector3(0, atTop, 0);
                Vector3 ia0 = a + inn + new Vector3(0, deckTop, 0);
                Vector3 ib0 = b + inn + new Vector3(0, deckTop, 0);
                Vector3 oa0 = a + o + new Vector3(0, deckTop, 0);
                Vector3 ob0 = b + o + new Vector3(0, deckTop, 0);
                AddQuad(verts, indices, ia, ta, tb, ib, Vector3.UnitY,
                    (0f, 0f), (1f, 0f), (1f, v), (0f, v));              // top
                AddQuad(verts, indices, ia0, ib0, ib, ia, -side * sgn,
                    (0f, 0f), (v, 0f), (v, 1f), (0f, 1f));              // inner
                AddQuad(verts, indices, oa0, ta, tb, ob0, side * sgn,
                    (0f, 0f), (0f, v), (1f, v), (1f, 0f));              // outer
            }
        }
    }

    /// <summary>Simple brick portal frame: two piers + lintel, local Y-up.</summary>
    private static void BuildPortal(PortalPlacement portal, List<float> verts,
        List<uint> indices)
    {
        const float pierHalfW = 0.6f;
        const float pierHalfD = 0.6f;
        const float pierH = 5.2f;
        const float clearHalf = 3.0f;
        const float lintelH = 1.0f;
        float cos = MathF.Cos(portal.YawRad);
        float sin = MathF.Sin(portal.YawRad);

        Vector3 World(float lx, float ly, float lz) =>
            portal.Position + new Vector3(
                lx * cos + lz * sin, ly, -lx * sin + lz * cos);

        void Box(Vector3 c, Vector3 e)
        {
            // c = centre in local, e = half extents in local
            Vector3 P(float sx, float sy, float sz) =>
                World(c.X + sx * e.X, c.Y + sy * e.Y, c.Z + sz * e.Z);
            Vector3 p000 = P(-1, -1, -1), p100 = P(1, -1, -1);
            Vector3 p110 = P(1, 1, -1), p010 = P(-1, 1, -1);
            Vector3 p001 = P(-1, -1, 1), p101 = P(1, -1, 1);
            Vector3 p111 = P(1, 1, 1), p011 = P(-1, 1, 1);
            AddQuadAuto(verts, indices, p010, p110, p111, p011, (0, 0), (1, 0), (1, 1), (0, 1)); // top
            AddQuadAuto(verts, indices, p000, p001, p101, p100, (0, 0), (0, 1), (1, 1), (1, 0)); // bottom
            AddQuadAuto(verts, indices, p000, p100, p110, p010, (0, 0), (1, 0), (1, 1), (0, 1)); // front
            AddQuadAuto(verts, indices, p001, p011, p111, p101, (0, 0), (0, 1), (1, 1), (1, 0)); // back
            AddQuadAuto(verts, indices, p000, p001, p011, p010, (0, 0), (1, 0), (1, 1), (0, 1)); // left
            AddQuadAuto(verts, indices, p100, p110, p111, p101, (0, 0), (0, 1), (1, 1), (1, 0)); // right
        }

        Box(new Vector3(-clearHalf - pierHalfW, pierH / 2f, 0f),
            new Vector3(pierHalfW, pierH / 2f, pierHalfD));
        Box(new Vector3(clearHalf + pierHalfW, pierH / 2f, 0f),
            new Vector3(pierHalfW, pierH / 2f, pierHalfD));
        Box(new Vector3(0f, pierH + lintelH / 2f, 0f),
            new Vector3(clearHalf + 2f * pierHalfW, lintelH / 2f, pierHalfD));
    }

    private static void AddQuadAuto(List<float> verts, List<uint> indices,
        Vector3 v0, Vector3 v1, Vector3 v2, Vector3 v3,
        (float U, float V) uv0, (float U, float V) uv1,
        (float U, float V) uv2, (float U, float V) uv3)
    {
        Vector3 normal = Vector3.Cross(v1 - v0, v2 - v0);
        if (normal.LengthSquared > 1e-12f)
            normal = Vector3.Normalize(normal);
        else
            normal = Vector3.UnitY;
        AddQuad(verts, indices, v0, v1, v2, v3, normal, uv0, uv1, uv2, uv3);
    }

    private static void AddQuad(List<float> verts, List<uint> indices,
        Vector3 v0, Vector3 v1, Vector3 v2, Vector3 v3, Vector3 normal,
        (float U, float V) uv0, (float U, float V) uv1,
        (float U, float V) uv2, (float U, float V) uv3)
    {
        uint baseIndex = (uint)(verts.Count / 8);
        AddVertex(verts, v0, normal, uv0);
        AddVertex(verts, v1, normal, uv1);
        AddVertex(verts, v2, normal, uv2);
        AddVertex(verts, v3, normal, uv3);
        indices.Add(baseIndex);
        indices.Add(baseIndex + 1);
        indices.Add(baseIndex + 2);
        indices.Add(baseIndex);
        indices.Add(baseIndex + 2);
        indices.Add(baseIndex + 3);
    }

    private static void AddVertex(List<float> verts, Vector3 p, Vector3 n,
        (float U, float V) uv)
    {
        verts.Add(p.X); verts.Add(p.Y); verts.Add(p.Z);
        verts.Add(n.X); verts.Add(n.Y); verts.Add(n.Z);
        verts.Add(uv.U); verts.Add(uv.V);
    }
}
