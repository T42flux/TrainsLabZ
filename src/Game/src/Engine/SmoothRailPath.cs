using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>
/// report 32 (fix22): ONE smooth centerline per spline chain, shared by the
/// renderer and the sim. The TLTR vertices are a dense tessellation (median
/// 4.9 m) but are sampled as chords everywhere: track pieces are laid as
/// chords and <see cref="TrackNetwork"/> interpolates linearly per edge, so
/// every knot is a C0 corner (p99 3.5 deg, artifacts up to 40 deg) and the
/// train yaw steps at edge crossings. This class builds a Catmull-Rom spline
/// through the chain knots (finite-difference tangents, clamped at chain
/// ends), resampled at 1 m with cumulative arc length. Positions and tangents
/// come from the same table for both paths:
///   * <see cref="SplineBuilder.BuildTrack"/> places every track piece at the
///     smooth position with the smooth tangent (no chord faceting);
///   * <see cref="TrackNetwork.PositionAt"/>/DirectionAt sample the same
///     table (no yaw/pitch steps while moving);
///   * the sim edge arc length is the smooth arc length, so distance-based
///     logic stays consistent.
/// knot-to-knot CR is C1 by construction (both segments share the knot
/// tangent), so heading is continuous across joins; the residual heading
/// change per metre is the true curve, not the tessellation.
/// </summary>
public sealed partial class SmoothRailPath
{
    private readonly Vector3[] _positions;
    private readonly Vector3[] _tangents;
    private readonly double[] _arc;        // cumulative arc per sample
    private readonly int[] _edgeFirst;    // first sample index per edge
    private readonly int[] _edgeLast;     // last sample index per edge (inclusive)
    private readonly float[] _edgeLength; // smooth arc length per edge
    // report 34 (fix23): chain sample bounds per edge, for continuous sampling
    // across edge boundaries in chain-traversal order (bent track pieces).
    private readonly int[] _edgeChainFirst;
    private readonly int[] _edgeChainLast;
    /// <summary>True when the chain walk traversed the edge from B to A; the
    /// public arc s is always measured from the stored A endpoint, so reversed
    /// edges map s -> length - s and negate the tangent.</summary>
    private readonly bool[] _edgeReversed;
    private readonly int[] _edgeA;
    private readonly int[] _edgeB;
    private readonly List<List<int>> _edgeChains = new();

    /// <summary>Max horizontal/vertical deviation used to decide a chord is
    /// degenerate (welded vertices are exact duplicates; tiny float noise is
    /// treated as straight).</summary>
    private const float Epsilon = 1e-5f;

    /// <summary>Target spacing of the resampled polyline (m). 1 m keeps a
    /// 20 m curve radius below the visual smoothness threshold while the
    /// table stays small (~20k samples for the whole route).</summary>
    public const float SampleStep = 1.0f;

    private SmoothRailPath(Vector3[] positions, Vector3[] tangents, double[] arc,
        int[] edgeFirst, int[] edgeLast, float[] edgeLength, bool[] edgeReversed,
        int[] edgeA, int[] edgeB, List<List<int>> edgeChains,
        int[] edgeChainFirst, int[] edgeChainLast)
    {
        _positions = positions;
        _tangents = tangents;
        _arc = arc;
        _edgeFirst = edgeFirst;
        _edgeLast = edgeLast;
        _edgeLength = edgeLength;
        _edgeReversed = edgeReversed;
        _edgeA = edgeA;
        _edgeB = edgeB;
        _edgeChains = edgeChains;
        _edgeChainFirst = edgeChainFirst;
        _edgeChainLast = edgeChainLast;
    }

    /// <summary>Endpoint vertex indices per edge (the graph arrays may be a
    /// union larger than the rail table; the renderer needs them without
    /// touching the rail-only edge table).</summary>
    public int EdgeA(int edge) => _edgeA[edge];
    public int EdgeB(int edge) => _edgeB[edge];

    public IReadOnlyList<List<int>> EdgeChains => _edgeChains;
    public int EdgeCount => _edgeLength.Length;
    public int SampleCount => _positions.Length;

    public float EdgeLength(int edge) => _edgeLength[edge];

    /// <summary>Sample position at arc s along an edge (s clamped to the edge);
    /// s is measured from the stored A endpoint.</summary>
    public Vector3 PositionAt(int edge, float s)
    {
        float length = _edgeLength[edge];
        if (_edgeReversed[edge])
            s = length - Math.Clamp(s, 0f, length);
        return ChainPosition(edge, Math.Clamp(s, 0f, length));
    }

    /// <summary>Position at chain-order arc (edgeFirst..edgeLast direction).</summary>
    private Vector3 ChainPosition(int edge, float chainS)
    {
        float length = _edgeLength[edge];
        if (length <= Epsilon)
            return _positions[_edgeFirst[edge]];
        double arc = _arc[_edgeFirst[edge]] + Math.Clamp(chainS, 0f, length);
        int hi = _edgeLast[edge];
        int lo = FindSegment(_edgeFirst[edge], hi, arc);
        int a = lo;
        int b = Math.Min(lo + 1, hi);
        double span = _arc[b] - _arc[a];
        float t = span > 1e-9f ? (float)((arc - _arc[a]) / span) : 0f;
        return Vector3.Lerp(_positions[a], _positions[b], t);
    }

    /// <summary>Unit tangent at arc s along an edge (smooth CR tangent), in the
    /// A-to-B direction.</summary>
    public Vector3 TangentAt(int edge, float s)
    {
        float length = _edgeLength[edge];
        if (length <= Epsilon)
        {
            int i = _edgeFirst[edge];
            Vector3 t0 = Normalize(_tangents[i]);
            return _edgeReversed[edge] ? -t0 : t0;
        }
        if (_edgeReversed[edge])
            s = length - Math.Clamp(s, 0f, length);
        double arc = _arc[_edgeFirst[edge]] + Math.Clamp(s, 0f, length);
        int hi = _edgeLast[edge];
        int lo = FindSegment(_edgeFirst[edge], hi, arc);
        int a = lo;
        int b = Math.Min(lo + 1, hi);
        double span = _arc[b] - _arc[a];
        float t = span > 1e-9f ? (float)((arc - _arc[a]) / span) : 0f;
        Vector3 tangent = Normalize(Vector3.Lerp(_tangents[a], _tangents[b], t));
        return _edgeReversed[edge] ? -tangent : tangent;
    }

    /// <summary>
    /// report 34 (fix23): position + tangent at arc <paramref name="s"/>
    /// measured along the chain traversal from <paramref name="edge"/>'s entry
    /// sample. Unlike <see cref="PositionAt"/> (s from the stored A endpoint,
    /// which flips direction on reversed edges and made the renderer's 4 m
    /// seat phase jump at every Bâ†’A edge), this is the natural coordinate of
    /// the renderer's chain walk: positions/samples are continuous across edge
    /// joins within a chain (s may run past the edge end into the next edge),
    /// clamped to the chain's sample span. This is what lets a track piece be
    /// skinned across its whole span with no phase gap and no joint kink.
    /// </summary>
    public void ChainSample(int edge, float s, out Vector3 position,
        out Vector3 direction)
    {
        double arc = _arc[_edgeFirst[edge]] + s;
        int first = _edgeChainFirst[edge];
        int last = _edgeChainLast[edge];
        arc = Math.Clamp(arc, _arc[first], _arc[last]);
        int lo = FindSegment(first, last, arc);
        int a = lo;
        int b = Math.Min(lo + 1, last);
        double span = _arc[b] - _arc[a];
        float t = span > 1e-9f ? (float)((arc - _arc[a]) / span) : 0f;
        position = Vector3.Lerp(_positions[a], _positions[b], t);
        direction = Normalize(Vector3.Lerp(_tangents[a], _tangents[b], t));
    }

    /// <summary>Nearest point on an edge's smooth curve: (distance, arc s).</summary>
    internal (Vector3 Min,Vector3 Max) ProjectionBounds930(int edge)
    {
        Vector3 lo=new(float.MaxValue),hi=new(float.MinValue);
        for(int i=_edgeFirst[edge];i<=_edgeLast[edge];i++)
        {lo=Vector3.ComponentMin(lo,_positions[i]);hi=Vector3.ComponentMax(hi,_positions[i]);}
        return(lo,hi);
    }
    public (float Distance, float S) Project(int edge, Vector3 point)
    {
        int first = _edgeFirst[edge], last = _edgeLast[edge];
        float bestDistance = float.MaxValue;
        float bestS = 0f;
        for (int i = first; i < last; i++)
        {
            Vector3 a = _positions[i];
            Vector3 b = _positions[i + 1];
            Vector3 ab = b - a;
            float lengthSq = ab.LengthSquared;
            float t = lengthSq > 1e-12f
                ? Math.Clamp(Vector3.Dot(point - a, ab) / lengthSq, 0f, 1f)
                : 0f;
            float distance = (point - (a + ab * t)).Length;
            if (distance < bestDistance)
            {
                bestDistance = distance;
                bestS = (float)(_arc[i] - _arc[first]) + t * (float)Math.Sqrt(lengthSq);
            }
        }
        // refinement passes around the best sample for sub-sample precision
        for (int pass = 0; pass < 3; pass++)
        {
            float s = Math.Clamp(bestS, 0f, _edgeLength[edge]);
            float half = _edgeLength[edge] / (float)(1 << (pass + 2));
            float s0 = Math.Clamp(s - half, 0f, _edgeLength[edge]);
            float s1 = Math.Clamp(s + half, 0f, _edgeLength[edge]);
            Vector3 p0 = ChainPosition(edge, s0);
            Vector3 p1 = ChainPosition(edge, s1);
            Vector3 ab = p1 - p0;
            float lengthSq = ab.LengthSquared;
            float t = lengthSq > 1e-12f
                ? Math.Clamp(Vector3.Dot(point - p0, ab) / lengthSq, 0f, 1f)
                : 0f;
            bestS = s0 + t * (s1 - s0);
            bestDistance = (point - Vector3.Lerp(p0, p1, t)).Length;
        }
        bestS = Math.Clamp(bestS, 0f, _edgeLength[edge]);
        if (_edgeReversed[edge])
            bestS = _edgeLength[edge] - bestS;
        return (bestDistance, bestS);
    }

    private static Vector3 Normalize(Vector3 v) =>
        v.LengthSquared > 1e-12f ? Vector3.Normalize(v) : Vector3.UnitZ;

    private int FindSegment(int first, int last, double distance)
    {
        while (first + 1 < last)
        {
            int mid = first + (last-first)/2;
            if (_arc[mid] < distance) first = mid;
            else last = mid;
        }
        return first;
    }

    /// <summary>Centripetal knot parameter step: |delta|^0.5.</summary>
    private static float KnotParam(Vector3 a, Vector3 b)
    {
        float length = (b - a).Length;
        return length > 1e-6f ? MathF.Sqrt(length) : 1e-3f;
    }

    /// <summary>Barry-Goldman pyramidal tangent at the middle knot of
    /// (prev, knot, next) with knot parameters (tp, tk, tn).</summary>
    private static Vector3 BarryGoldman(Vector3 prev, Vector3 knot, Vector3 next,
        float tp, float tk, float tn)
    {
        float d1 = tk - tp;
        float d2 = tn - tk;
        float d3 = tn - tp;
        if (d1 < 1e-6f || d2 < 1e-6f || d3 < 1e-6f)
            return (next - prev) * 0.5f / MathF.Max(d3 * 0.5f, Epsilon);
        // Derivative with respect to the knot parameter. BOTH tangents of
        // a Hermite segment must be scaled by THAT segment's parameter span.
        // The old end tangent was scaled by the NEXT edge's span instead.
        return (knot - prev) / d1 - (next - prev) / d3 + (next - knot) / d2;
    }

    /// <summary>
    /// Build the smooth path for a TLTR graph. Chains are the same
    /// degree-based chains the renderer uses (every edge exactly once), so
    /// edge indices into the returned tables match the graph's edge indices.
    /// </summary>
    public static SmoothRailPath Build(Vector3[] vertices, uint[] edges,
        Func<int, float, (Vector3 Position, Vector3 Tangent)?>? sourceSample = null)
        => Build(vertices, edges, sourceSample, null);

    internal static SmoothRailPath Build(Vector3[] vertices, uint[] edges,
        Func<int, float, (Vector3 Position, Vector3 Tangent)?>? sourceSample, IReadOnlyList<int>[]? incidence)
    {
        int edgeCount = edges.Length / 2;
        var adjacency = incidence;
        if (adjacency is null)
        {
            var lists = new List<int>[vertices.Length];
            for (int v = 0; v < lists.Length; v++)
                lists[v] = new List<int>(2);
            for (int e = 0; e < edgeCount; e++)
            {
                lists[edges[e * 2]].Add(e);
                lists[edges[e * 2 + 1]].Add(e);
            }
            adjacency = lists;
        }

        var edgeChains = new List<List<int>>();
        var chainVertexStarts = new List<int>();
        var used = new bool[edgeCount];
        for (int v = 0; v < vertices.Length; v++)
        {
            if (adjacency[v].Count == 2)
                continue;
            foreach (int e in adjacency[v])
            {
                if (used[e])
                    continue;
                used[e] = true;
                edgeChains.Add(Walk(edges, adjacency, used, v, e));
                chainVertexStarts.Add(v);
            }
        }
        for (int e = 0; e < edgeCount; e++)
        {
            if (used[e])
                continue;
            used[e] = true;
            edgeChains.Add(Walk(edges, adjacency, used, (int)edges[e * 2], e));
            chainVertexStarts.Add((int)edges[e * 2]);
        }

        var edgeFirst = new int[edgeCount];
        var edgeLast = new int[edgeCount];
        var edgeLength = new float[edgeCount];
        var edgeReversed = new bool[edgeCount];
        var edgeA = new int[edgeCount];
        var edgeB = new int[edgeCount];
        for (int e = 0; e < edgeCount; e++)
        {
            edgeA[e] = (int)edges[e * 2];
            edgeB[e] = (int)edges[e * 2 + 1];
        }
        var positions = new List<Vector3>(edgeCount * 6);
        var tangents = new List<Vector3>(edgeCount * 6);
        var arc = new List<double>(edgeCount * 6);

        for (int ci = 0; ci < edgeChains.Count; ci++)
        {
            List<int> chain = edgeChains[ci];
            // chain knot list: the walk's start vertex plus one vertex per edge
            var knots = new List<Vector3>(chain.Count + 1);
            var entryVertices = new int[chain.Count];
            int walkVertex = chainVertexStarts[ci];
            knots.Add(vertices[walkVertex]);
            for (int k = 0; k < chain.Count; k++)
            {
                int a = (int)edges[chain[k] * 2];
                int b = (int)edges[chain[k] * 2 + 1];
                int next = a == walkVertex ? b : a;
                entryVertices[k] = walkVertex;
                knots.Add(vertices[next]);
                walkVertex = next;
            }

            double chainArc = arc.Count > 0 ? arc[^1] : 0f;
            bool chainOpen = positions.Count > 0;
            // report 32 fix: sample reuse is only valid WITHIN a chain (its
            // segments share each knot sample and its tangent). Across chains
            // the shared vertex is a junction where the incoming and outgoing
            // tangents differ; reusing the previous chain's end sample gave the
            // new chain's first sample the wrong tangent (e.g. e1080 at v1076
            // inherited the northward tangent of e1079's chain and the train
            // yaw flipped 171 deg crossing the junction).
            int chainStart = positions.Count;
            for (int k = 0; k < chain.Count; k++)
            {
                Vector3 p1 = knots[k];
                Vector3 p2 = knots[k + 1];
                bool closed=knots.Count>3 && (knots[0]-knots[^1]).LengthSquared<1e-10f;
                Vector3 p0 = k > 0 ? knots[k - 1] : closed ? knots[^2] : p1 - (p2 - p1);
                Vector3 p3 = k + 2 < knots.Count ? knots[k + 2] : closed ? knots[1] : p2 + (p2 - p1);
                // Barry-Goldman non-uniform (centripetal, alpha=0.5) tangents.
                // A plain (P2-P0)/2 tangent on a short segment followed by a
                // long one overshoots and the CR loops at chain starts; the
                // non-uniform form scales the tangent by the knot spacing.
                float t0 = 0f;
                float t1 = t0 + KnotParam(p0, p1);
                float t2 = t1 + KnotParam(p1, p2);
                float t3 = t2 + KnotParam(p2, p3);
                Vector3 m1 = (t2-t1) * BarryGoldman(p0, p1, p2, t0, t1, t2);
                Vector3 m2 = (t2-t1) * BarryGoldman(p1, p2, p3, t1, t2, t3);
                float chord = (p2 - p1).Length;
                bool sourceForward = entryVertices[k] == (int)edges[chain[k] * 2];
                bool sourceCurve = sourceSample?.Invoke(chain[k], sourceForward ? 0f : 1f) is not null;
                int steps = Math.Max(2,
                    Math.Min(64, (int)MathF.Ceiling(chord / (sourceCurve ? .25f : SampleStep))));
                int first = positions.Count;
                for (int i = 0; i <= steps; i++)
                {
                    float u = i / (float)steps;
                    float u2 = u * u, u3 = u2 * u;
                    float h00 = 2f * u3 - 3f * u2 + 1f;
                    float h10 = u3 - 2f * u2 + u;
                    float h01 = -2f * u3 + 3f * u2;
                    float h11 = u3 - u2;
                    // the segment start sample is the previous segment's end
                    if (!sourceCurve && i == 0 && first > chainStart &&
                        (positions[^1] - p1).LengthSquared < 1e-8f)
                    {
                        first--;
                    }
                    else
                    {
                        Vector3 position = h00 * p1 + h10 * m1 + h01 * p2 + h11 * m2;
                        Vector3 tangent = (6f * u2 - 6f * u) * p1 +
                                          (3f * u2 - 4f * u + 1f) * m1 +
                                          (-6f * u2 + 6f * u) * p2 +
                                          (3f * u2 - 2f * u) * m2;
                        if (sourceCurve)
                        {
                            var authored = sourceSample!(chain[k], sourceForward ? u : 1f - u)
                                ?? throw new InvalidDataException("A source cubic lost its edge sampler.");
                            position = authored.Position;
                            tangent = sourceForward ? authored.Tangent : -authored.Tangent;
                        }
                        double prevArc = arc.Count > 0 ? arc[^1] : chainArc;
                        float step = arc.Count > 0
                            ? (position - positions[^1]).Length : 0f;
                        positions.Add(position);
                        tangents.Add(Normalize(tangent));
                        arc.Add(prevArc + step);
                    }
                }
                int last = positions.Count - 1;
                edgeFirst[chain[k]] = first;
                edgeLast[chain[k]] = last;
                edgeLength[chain[k]] = (float)(arc[last] - arc[first]);
                edgeReversed[chain[k]] =
                    entryVertices[k] != (int)edges[chain[k] * 2];
                // chain continues from the shared knot; the next segment's
                // first sample reuses positions[last] (guarded above)
            }
            _ = chainOpen;
        }

        // report 34 (fix23): chain sample span per edge (for ChainSample).
        // Samples are contiguous within a chain, so the chain's first sample
        // is its first edge's edgeFirst and its last is its last edge's
        // edgeLast; every edge of the chain shares that span, letting a piece
        // skin across edge joins.
        var edgeChainFirst = new int[edgeCount];
        var edgeChainLast = new int[edgeCount];
        for (int e = 0; e < edgeCount; e++)
        {
            edgeChainFirst[e] = edgeFirst[e];
            edgeChainLast[e] = edgeLast[e];
        }
        foreach (List<int> chain in edgeChains)
        {
            if (chain.Count == 0)
                continue;
            int cf = edgeFirst[chain[0]];
            int cl = edgeLast[chain[^1]];
            foreach (int e in chain)
            {
                edgeChainFirst[e] = cf;
                edgeChainLast[e] = cl;
            }
        }

        // isolated edges (both vertices of degree 2 in a pure loop) were
        // covered by the chain walk; anything without samples stays degenerate
        for (int e = 0; e < edgeCount; e++)
        {
            if (edgeLast[e] == 0 && edgeFirst[e] == 0)
            {
                Vector3 a = vertices[edges[e * 2]];
                Vector3 b = vertices[edges[e * 2 + 1]];
                float length = (b - a).Length;
                double baseArc = arc.Count > 0 ? arc[^1] : 0f;
                edgeFirst[e] = positions.Count;
                positions.Add(a);
                tangents.Add(Normalize(b - a));
                arc.Add(baseArc);
                edgeLast[e] = positions.Count;
                positions.Add(b);
                tangents.Add(Normalize(b - a));
                arc.Add(baseArc + length);
                edgeLength[e] = length;
                edgeChainFirst[e] = edgeFirst[e];
                edgeChainLast[e] = edgeLast[e];
            }
        }

        string? dumpEnv = Environment.GetEnvironmentVariable(
            "TRAINZLAB_SMOOTH_DUMP");
        if (!string.IsNullOrEmpty(dumpEnv))
            foreach (string token in dumpEnv.Split(','))
                if (int.TryParse(token, out int de) && de >= 0 && de < edgeCount)
                {
                    int ci = -1, ck = -1;
                    for (int c = 0; c < edgeChains.Count && ci < 0; c++)
                        for (int k = 0; k < edgeChains[c].Count; k++)
                            if (edgeChains[c][k] == de)
                            {
                                ci = c;
                                ck = k;
                                break;
                            }
                    Console.WriteLine(
                        $"smooth-dump e{de}: chain {ci} k {ck} " +
                        $"rev {edgeReversed[de]} first {edgeFirst[de]} " +
                        $"last {edgeLast[de]} len {edgeLength[de]:F2} " +
                        $"chainEdges {edgeChains[ci].Count}");
                    for (int i = edgeFirst[de];
                         i <= Math.Min(edgeFirst[de] + 3, edgeLast[de]); i++)
                        Console.WriteLine(
                            $"  f+{i - edgeFirst[de]}: " +
                            $"pos ({positions[i].X:F2},{positions[i].Y:F2},{positions[i].Z:F2}) " +
                            $"tan ({tangents[i].X:F2},{tangents[i].Y:F2},{tangents[i].Z:F2}) " +
                            $"arc {arc[i]:F3}");
                    for (int i = Math.Max(edgeLast[de] - 3, edgeFirst[de]);
                         i <= edgeLast[de]; i++)
                        Console.WriteLine(
                            $"  l-{edgeLast[de] - i}: " +
                            $"pos ({positions[i].X:F2},{positions[i].Y:F2},{positions[i].Z:F2}) " +
                            $"tan ({tangents[i].X:F2},{tangents[i].Y:F2},{tangents[i].Z:F2}) " +
                            $"arc {arc[i]:F3}");
                }

        return new SmoothRailPath(positions.ToArray(), tangents.ToArray(),
            arc.ToArray(), edgeFirst, edgeLast, edgeLength, edgeReversed,
            edgeA, edgeB, edgeChains, edgeChainFirst, edgeChainLast);
    }

    private static List<int> Walk(uint[] edges, IReadOnlyList<int>[] adjacency, bool[] used,
        int startVertex, int startEdge)
    {
        var chain = new List<int> { startEdge };
        int vertex = startVertex;
        int edge = startEdge;
        for (int guard = 0; guard < 1_000_000; guard++)
        {
            int a = (int)edges[edge * 2];
            int b = (int)edges[edge * 2 + 1];
            int next = a == vertex ? b : a;
            if (adjacency[next].Count != 2)
                break;
            int nextEdge = -1;
            foreach (int candidate in adjacency[next])
                if (candidate != edge && !used[candidate])
                {
                    nextEdge = candidate;
                    break;
                }
            if (nextEdge < 0)
                break;
            used[nextEdge] = true;
            chain.Add(nextEdge);
            vertex = next;
            edge = nextEdge;
        }
        return chain;
    }
}
