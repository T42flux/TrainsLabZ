using System.Text.Json;
using OpenTK.Mathematics;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

/// <summary>
/// report 37 (fix24): rail-corridor clearance. After placement, the world-space
/// XZ footprint (AABB) of every non-rail spline piece is measured against the
/// nearest rail centerline sample. Anything inside the rails ±
/// <see cref="CorridorM"/> metres is a defect unless it is a game-authored
/// crossing/bridge (proven from mapfile.trk link topology: a road chain that
/// transversally crosses a rail edge near the piece, or a road-bridge deck).
/// The full list is written to out/fix24/corridor_violations.json and is the
/// acceptance test for "fences as tracks / track replaced with road".
/// </summary>
public sealed class CorridorScan
{
    /// <summary>Half-width of the protected rail corridor (rails ± 2.5 m).</summary>
    public const float CorridorM = 2.5f;
    /// <summary>Clearance kept when a piece is clipped away from the corridor.</summary>
    public const float ClipMarginM = 0.2f;
    /// <summary>report 41: a non-rail piece whose lowest world vertex is at
    /// least this far above the nearest rail sample is an overpass (road
    /// bridge deck, splines carried on it) and is never clipped or dropped.
    /// mapfile.trk rBkt 337 / Tree_Spline -1:1026 at (1174.4,-684.1,height 8.3):
    /// the native renderer draws the authored deck splines; a 2D XZ gate must
    /// not delete them (report 40 task 2c).</summary>
    public const float OverheadClearanceM = 2f;

    private readonly List<Vector2> _samples = new();
    private readonly List<float> _sampleY = new();
    private readonly Dictionary<(int, int), List<int>> _grid = new();
    private const float Cell = 8f;

    /// <summary>Road∩rail transversal crossing points (level crossings).</summary>
    public List<Vector2> Crossings { get; } = new();

    /// <summary>report 47: rail vertices of degree 1 (stub/turnout ends). A
    /// road piece meeting a rail end is a terminus, not a corridor intrusion
    /// (village access road h224 at (-364.6,-2464.4) and (-429.5,-2467.6),
    /// station roads at (666.6,-1832.5) / (670.8,-1737.4) / (757.1,-1826.3):
    /// each piece sits on a degree-1 rail end, measured in
    /// out/our47/geo_dump.json).</summary>
    public List<Vector2> RailEnds { get; } = new();

    private CorridorScan()
    {
    }

    /// <summary>Build the sample cloud from the rail graph (1 m steps).</summary>
    public static CorridorScan Build(TrackData track, TrackData? roads)
    {
        var scan = new CorridorScan();
        for (int e = 0; e < track.EdgeCount; e++)
        {
            Vector3 a = track.Vertex((int)track.Edges[e * 2]);
            Vector3 b = track.Vertex((int)track.Edges[e * 2 + 1]);
            float len = (b - a).Length;
            int n = Math.Max(1, (int)MathF.Ceiling(len));
            for (int k = 0; k <= n; k++)
            {
                Vector3 p = a + (b - a) * (k / (float)n);
                scan.Add(new Vector2(p.X, p.Z), p.Y);
            }
        }
        // report 47: degree-1 rail vertices are stub ends; the road gate keeps
        // pieces meeting one instead of dropping them as corridor intrusions.
        var degree = new Dictionary<int, int>();
        for (int e = 0; e < track.EdgeCount; e++)
        {
            int ia = (int)track.Edges[e * 2];
            int ib = (int)track.Edges[e * 2 + 1];
            degree.TryGetValue(ia, out int da);
            degree[ia] = da + 1;
            degree.TryGetValue(ib, out int db);
            degree[ib] = db + 1;
        }
        foreach ((int v, int d) in degree)
            if (d == 1)
            {
                Vector3 p = track.Vertex(v);
                scan.RailEnds.Add(new Vector2(p.X, p.Z));
            }
        if (roads is not null)
        {
            // Broad phase retains source edge order and the exact crossing
            // predicate. Avoid comparing every road edge with every rail edge.
            var edgeGrid = new Dictionary<(int, int), List<int>>();
            const float edgeCell = 20f;
            for (int te = 0; te < track.EdgeCount; te++)
            {
                Vector3 a = track.Vertex((int)track.Edges[te * 2]);
                Vector3 b = track.Vertex((int)track.Edges[te * 2 + 1]);
                for (int x = (int)MathF.Floor(MathF.Min(a.X,b.X)/edgeCell); x <= (int)MathF.Floor(MathF.Max(a.X,b.X)/edgeCell); x++)
                    for (int z = (int)MathF.Floor(MathF.Min(a.Z,b.Z)/edgeCell); z <= (int)MathF.Floor(MathF.Max(a.Z,b.Z)/edgeCell); z++)
                    {
                        if (!edgeGrid.TryGetValue((x,z),out var list)) edgeGrid[(x,z)] = list = new();
                        list.Add(te);
                    }
            }
            for (int re = 0; re < roads.EdgeCount; re++)
            {
                Vector3 ra = roads.Vertex((int)roads.Edges[re * 2]);
                Vector3 rb = roads.Vertex((int)roads.Edges[re * 2 + 1]);
                var candidates = new HashSet<int>();
                for (int x = (int)MathF.Floor(MathF.Min(ra.X,rb.X)/edgeCell); x <= (int)MathF.Floor(MathF.Max(ra.X,rb.X)/edgeCell); x++)
                    for (int z = (int)MathF.Floor(MathF.Min(ra.Z,rb.Z)/edgeCell); z <= (int)MathF.Floor(MathF.Max(ra.Z,rb.Z)/edgeCell); z++)
                        if (edgeGrid.TryGetValue((x,z),out var list)) candidates.UnionWith(list);
                foreach (int te in candidates.Order())
                {
                    Vector3 ta = track.Vertex((int)track.Edges[te * 2]);
                    Vector3 tb = track.Vertex((int)track.Edges[te * 2 + 1]);
                    if (SegmentsCross(ra, rb, ta, tb, out float t, out _))
                    {
                        // transversal only: the crossing piece itself may be
                        // class-swapped in the game's own records (report 37),
                        // so touching endpoints do not count as crossings.
                        Vector3 p = ra + (rb - ra) * t;
                        var x = new Vector2(p.X, p.Z);
                        bool dup = false;
                        foreach (Vector2 c in scan.Crossings)
                            if ((c - x).LengthSquared < 4f)
                            {
                                dup = true;
                                break;
                            }
                        if (!dup)
                            scan.Crossings.Add(x);
                    }
                }
            }
        }
        return scan;
    }

    private void Add(Vector2 p, float y)
    {
        int id = _samples.Count;
        _samples.Add(p);
        _sampleY.Add(y);
        var key = ((int)MathF.Floor(p.X / Cell), (int)MathF.Floor(p.Y / Cell));
        if (!_grid.TryGetValue(key, out List<int>? list))
            _grid[key] = list = new List<int>();
        list.Add(id);
    }

    /// <summary>Distance from a world point (XZ) to the nearest rail sample.</summary>
    public float PointDistance(Vector2 p)
    {
        float best = float.MaxValue;
        int cx = (int)MathF.Floor(p.X / Cell);
        int cy = (int)MathF.Floor(p.Y / Cell);
        for (int i = cx - 1; i <= cx + 1; i++)
            for (int j = cy - 1; j <= cy + 1; j++)
                if (_grid.TryGetValue((i, j), out List<int>? list))
                    foreach (int id in list)
                    {
                        float d = (_samples[id] - p).LengthSquared;
                        if (d < best)
                            best = d;
                    }
        return best == float.MaxValue ? float.PositiveInfinity : MathF.Sqrt(best);
    }

    /// <summary>
    /// Distance from an XZ footprint rectangle to the nearest rail sample
    /// (0 when a sample lies inside the rectangle).
    /// </summary>
    public float FootprintDistance(Vector3 worldMin, Vector3 worldMax,
        out Vector2 closest) =>
        FootprintDistance(worldMin, worldMax, out closest, out _);

    /// <summary>report 41: same as above but also returns the world height of
    /// the nearest rail sample, so callers can exempt pieces that clear the
    /// rail vertically (bridge decks) from the XZ corridor gate.</summary>
    public float FootprintDistance(Vector3 worldMin, Vector3 worldMax,
        out Vector2 closest, out float closestY)
    {
        closest = default;
        closestY = 0f;
        float best = float.MaxValue;
        var lo = new Vector2(worldMin.X, worldMin.Z);
        var hi = new Vector2(worldMax.X, worldMax.Z);
        int cx = (int)MathF.Floor((lo.X + hi.X) * 0.5f / Cell);
        int cy = (int)MathF.Floor((lo.Y + hi.Y) * 0.5f / Cell);
        int reach = (int)MathF.Ceiling(
            MathF.Max(hi.X - lo.X, hi.Y - lo.Y) * 0.5f / Cell) + 2;
        for (int i = cx - reach; i <= cx + reach; i++)
            for (int j = cy - reach; j <= cy + reach; j++)
                if (_grid.TryGetValue((i, j), out List<int>? list))
                    foreach (int id in list)
                    {
                        Vector2 s = _samples[id];
                        float dx = MathF.Max(lo.X - s.X, MathF.Max(0f, s.X - hi.X));
                        float dy = MathF.Max(lo.Y - s.Y, MathF.Max(0f, s.Y - hi.Y));
                        float d = dx * dx + dy * dy;
                        if (d < best)
                        {
                            best = d;
                            closest = s;
                            closestY = _sampleY[id];
                        }
                    }
        return best == float.MaxValue ? float.PositiveInfinity : MathF.Sqrt(best);
    }

    /// <summary>True when a crossing point lies within <paramref cref="radius"/> of p.</summary>
    public bool NearCrossing(Vector2 p, float radius)
    {
        foreach (Vector2 c in Crossings)
            if ((c - p).Length <= radius)
                return true;
        return false;
    }

    /// <summary>report 47: true when a rail stub end (degree-1 vertex) lies
    /// within <paramref cref="radius"/> of p. A road piece at a rail terminus
    /// is a junction, not a corridor intrusion.</summary>
    public bool NearRailEnd(Vector2 p, float radius)
    {
        foreach (Vector2 c in RailEnds)
            if ((c - p).Length <= radius)
                return true;
        return false;
    }

    private static bool SegmentsCross(Vector3 a, Vector3 b, Vector3 c, Vector3 d,
        out float t, out float u)
    {
        t = u = 0f;
        float rx = b.X - a.X, rz = b.Z - a.Z;
        float sx = d.X - c.X, sz = d.Z - c.Z;
        float den = rx * sz - rz * sx;
        if (MathF.Abs(den) < 1e-6f)
            return false;
        t = ((c.X - a.X) * sz - (c.Z - a.Z) * sx) / den;
        u = ((c.X - a.X) * rz - (c.Z - a.Z) * rx) / den;
        return t is > 0.02f and < 0.98f && u is > 0.02f and < 0.98f;
    }

    /// <summary>One scanned violation row for the JSON report.</summary>
    public sealed class Row
    {
        public required string Class { get; init; }
        public required string Kuid { get; init; }
        public required string Mesh { get; init; }
        public required float[] Pos { get; init; }
        public required float MinLateral { get; init; }
        public required string Verdict { get; init; }
        public required string Action { get; init; }
        public required string Note { get; init; }
    }

    /// <summary>
    /// Write the full violation list (kept-legit + clipped + dropped + defects).
    /// </summary>
    public static void Write(string path, IReadOnlyList<Row> rows,
        IReadOnlyList<Vector2> crossings, string phase)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var summary = new Dictionary<string, int>();
        foreach (Row r in rows)
        {
            summary.TryGetValue(r.Action, out int n);
            summary[r.Action] = n + 1;
        }
        using var w = new StreamWriter(path);
        w.WriteLine("{");
        w.WriteLine($" \"phase\": \"{phase}\",");
        w.WriteLine($" \"corridor_m\": {CorridorM.ToString(System.Globalization.CultureInfo.InvariantCulture)},");
        w.WriteLine($" \"crossing_points\": {crossings.Count},");
        w.WriteLine(" \"crossings\": [" +
            string.Join(", ", crossings.Select(c =>
                $"[{c.X.ToString("F2", System.Globalization.CultureInfo.InvariantCulture)}, " +
                $"{c.Y.ToString("F2", System.Globalization.CultureInfo.InvariantCulture)}]")) +
            "],");
        w.WriteLine($" \"total\": {rows.Count},");
        w.WriteLine(" \"summary\": {");
        var parts = summary.OrderBy(kv => kv.Key)
            .Select(kv => $"  \"{kv.Key}\": {kv.Value}");
        w.WriteLine(string.Join(",\n", parts));
        w.WriteLine(" },");
        w.WriteLine(" \"rows\": [");
        for (int i = 0; i < rows.Count; i++)
        {
            Row r = rows[i];
            w.WriteLine("  {");
            w.WriteLine($"   \"class\": \"{r.Class}\", \"kuid\": \"{r.Kuid}\", " +
                        $"\"mesh\": \"{JsonEncodedText.Encode(r.Mesh)}\",");
            w.WriteLine($"   \"pos\": [{r.Pos[0].ToString("F2", System.Globalization.CultureInfo.InvariantCulture)}, " +
                        $"{r.Pos[1].ToString("F2", System.Globalization.CultureInfo.InvariantCulture)}, " +
                        $"{r.Pos[2].ToString("F2", System.Globalization.CultureInfo.InvariantCulture)}],");
            w.WriteLine($"   \"min_lateral_m\": {r.MinLateral.ToString("F3", System.Globalization.CultureInfo.InvariantCulture)},");
            w.WriteLine($"   \"verdict\": \"{r.Verdict}\", \"action\": \"{r.Action}\", " +
                        $"\"note\": \"{r.Note}\"");
            w.Write("  }");
            w.WriteLine(i + 1 < rows.Count ? "," : "");
        }
        w.WriteLine(" ]");
        w.WriteLine("}");
    }
}
