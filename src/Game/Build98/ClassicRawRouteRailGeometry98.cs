using System.Text;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Assets;

internal static partial class ClassicRawRouteNative98
{
    internal readonly record struct RailPoint(double X, double Y, double Z)
    {
        internal double Length => Math.Sqrt(X * X + Y * Y + Z * Z);
        internal RailPoint Unit => this / Math.Max(Length, 1e-9);
        public static RailPoint operator +(RailPoint a, RailPoint b) => new(a.X + b.X, a.Y + b.Y, a.Z + b.Z);
        public static RailPoint operator -(RailPoint a, RailPoint b) => new(a.X - b.X, a.Y - b.Y, a.Z - b.Z);
        public static RailPoint operator -(RailPoint a) => new(-a.X, -a.Y, -a.Z);
        public static RailPoint operator *(RailPoint a, double b) => new(a.X * b, a.Y * b, a.Z * b);
        public static RailPoint operator /(RailPoint a, double b) => new(a.X / b, a.Y / b, a.Z / b);
    }

    internal sealed record RailCurve(RailPoint Start, RailPoint End, RailPoint StartDerivative, RailPoint EndDerivative)
    {
        internal RailCurve Reverse() => new(End, Start, -EndDerivative, -StartDerivative);
        internal RailPoint At(double t)
        {
            double t2 = t * t, t3 = t2 * t;
            return Start * (2 * t3 - 3 * t2 + 1) + StartDerivative * (t3 - 2 * t2 + t) +
                End * (-2 * t3 + 3 * t2) + EndDerivative * (t3 - t2);
        }
    }

    internal sealed record RailProjection(
        IReadOnlyDictionary<string, byte[]> Render,
        IReadOnlyDictionary<uint, RailCurve> Controls,
        IReadOnlyDictionary<uint, int[]> Paths,
        RailPoint[] Points);

    private readonly record struct RailCarrier(uint Handle, uint A, uint B);
    private readonly record struct RailVertex(RailPoint Point, SurveyorNativeKuid Style);

    /// <summary>Project the proved ordinary source-port rail graph to the runtime spline stream.</summary>
    internal static RailProjection ProjectOrdinaryRail(Graph graph,
        IReadOnlyDictionary<SurveyorNativeKuid, SplineRole98> roles, CancellationToken cancellation)
    {
        if (graph.Track.RawLinks.Any(row => row.Tag != StretchTag ||
            !roles.TryGetValue(row.Asset, out var style) || style.Class != "rail"))
            throw new NotSupportedException("This Classic render projector requires ordinary rail stretches with exact rail styles.");
        var links = graph.Track.RawLinks.ToDictionary(row => row.Id, row => graph.Track.ReadLink(row.Id));
        var knots = graph.Track.RawKnots.ToDictionary(row => row.Id, row => graph.Track.ReadKnot(row.Id));
        var points = knots.ToDictionary(row => row.Key, row => RenderRailPoint(row.Value.Position));
        var carriers = new Dictionary<uint, List<uint>>();
        foreach (var knot in knots.Values)
        {
            cancellation.ThrowIfCancellationRequested();
            foreach (uint handle in knot.Ports.Where(handle => handle != Absent))
            {
                if (!carriers.TryGetValue(handle, out var endpoints)) carriers.Add(handle, endpoints = []);
                endpoints.Add(knot.Id);
            }
        }
        var curveByHandle = links.Values.ToDictionary(link => link.Id, link =>
        {
            RailPoint a = points[link.Start], b = points[link.End];
            double length = (b - a).Length;
            return new RailCurve(a, b, RailDerivative(link, link.Start, knots, points, links) * length,
                -RailDerivative(link, link.End, knots, points, links) * length);
        });
        var ordered = new List<RailCarrier>();
        var pairs = new HashSet<(uint, uint)>();
        foreach (var (handle, ends) in carriers)
        {
            if (ends.Count != 2 || ends[0] == ends[1] ||
                !pairs.Add((Math.Min(ends[0], ends[1]), Math.Max(ends[0], ends[1]))))
                throw new NotSupportedException("Repeated or degenerate ordinary Classic rail carrier " + handle);
            ordered.Add(new(handle, ends[0], ends[1]));
        }
        var adjacent = new Dictionary<uint, List<RailCarrier>>();
        foreach (var edge in ordered)
        {
            if (!adjacent.TryGetValue(edge.A, out var a)) adjacent.Add(edge.A, a = []);
            if (!adjacent.TryGetValue(edge.B, out var b)) adjacent.Add(edge.B, b = []);
            a.Add(edge);
            b.Add(edge);
        }
        var used = new HashSet<uint>();
        var vertices = new List<RailVertex>();
        var welded = new Dictionary<(double, double, double), int>();
        var edges = new HashSet<(int, int)>();
        var paths = new Dictionary<uint, int[]>();
        foreach (var (knot, incident) in adjacent.OrderBy(row => row.Key))
            if (incident.Count > 2)
                foreach (var edge in incident)
                    if (!used.Contains(edge.Handle)) Chain(knot, edge, true);
        foreach (var edge in ordered)
            if (!used.Contains(edge.Handle)) Chain(edge.A, edge, false);

        var junctions = new SortedSet<int>();
        foreach (var (knot, incident) in adjacent)
        {
            if (incident.Count < 3) continue;
            RailPoint point = points[knot];
            int best = -1;
            double distance = 40.0 * 40.0;
            for (int index = 0; index < vertices.Count; index++)
            {
                RailPoint delta = vertices[index].Point - point;
                double candidate = delta.X * delta.X + delta.Z * delta.Z;
                if (candidate < distance || candidate == distance && best < 0)
                {
                    distance = candidate;
                    best = index;
                }
            }
            if (best >= 0) junctions.Add(best);
        }
        var files = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        WriteRailBin(files, "track", vertices, edges.OrderBy(edge => edge).ToArray(), junctions.ToArray());
        foreach (string empty in new[] { "roads", "fences", "wires", "trees", "other" })
            WriteRailBin(files, empty, [], [], []);
        files.Add("bridges2.bin", RailOutput(writer => { writer.Write("TLB2"u8); writer.Write(1); writer.Write(0); }));
        return new(files, curveByHandle, paths, vertices.Select(vertex => vertex.Point).ToArray());

        void Chain(uint start, RailCarrier first, bool stopAtBranch)
        {
            RailCarrier edge = first;
            uint from = start;
            int previous = -1;
            while (used.Add(edge.Handle))
            {
                cancellation.ThrowIfCancellationRequested();
                uint to = edge.A == from ? edge.B : edge.A;
                var style = links[edge.Handle].Asset;
                RailCurve curve = curveByHandle[edge.Handle];
                if (links[edge.Handle].Start != from) curve = curve.Reverse();
                int count = Math.Max(2, checked((int)Math.Ceiling((curve.End - curve.Start).Length)));
                if ((long)vertices.Count + count > 2_000_000)
                    throw new NotSupportedException("Classic rail render stream exceeds the preparation vertex budget.");
                var path = new int[count + 1];
                path[0] = previous >= 0 && vertices[previous].Style == style
                    ? previous : Store(points[from], style, previous >= 0);
                for (int index = 1; index <= count; index++)
                {
                    int a = path[index - 1], b = Store(curve.At((double)index / count), style, false);
                    path[index] = b;
                    if (a != b && (vertices[a].Point - vertices[b].Point).Length >= 1e-4)
                        edges.Add((Math.Min(a, b), Math.Max(a, b)));
                }
                paths.Add(edge.Handle, path);
                previous = path[^1];
                if (stopAtBranch && adjacent[to].Count > 2) break;
                var next = adjacent[to].FindIndex(candidate => !used.Contains(candidate.Handle));
                if (next < 0) break;
                from = to;
                edge = adjacent[to][next];
            }
        }

        int Store(RailPoint point, SurveyorNativeKuid style, bool forceDuplicate)
        {
            if (forceDuplicate)
            {
                vertices.Add(new(point, style));
                return vertices.Count - 1;
            }
            var bucket = (Math.Round(point.X / 1e-5), Math.Round(point.Y / 1e-5), Math.Round(point.Z / 1e-5));
            if (welded.TryGetValue(bucket, out int existing))
            {
                if (vertices[existing].Style == style) return existing;
            }
            else welded.Add(bucket, vertices.Count);
            vertices.Add(new(point, style));
            return vertices.Count - 1;
        }
    }

    private static RailPoint RenderRailPoint(SurveyorNativeCoordinate position)
    {
        if (!float.IsFinite(position.X) || !float.IsFinite(position.Y) || !float.IsFinite(position.Z))
            throw new InvalidDataException("Classic track knot contains a non-finite coordinate.");
        return new(position.SectorX * 720d + position.X, position.Z, -(position.SectorY * 720d + position.Y));
    }

    private static RailPoint RailDerivative(SurveyorNativeLink link, uint at,
        IReadOnlyDictionary<uint, SurveyorNativeKnot> knots, IReadOnlyDictionary<uint, RailPoint> points,
        IReadOnlyDictionary<uint, SurveyorNativeLink> links)
    {
        const uint straight = 0x20;
        var knot = knots[at];
        bool side = knot.Groups[Array.IndexOf(knot.Ports, link.Id)] != 0;
        RailPoint own = points[link.Start == at ? link.End : link.Start] - points[at];
        RailPoint opposite = default, priority = default;
        int count = 0, prioritized = 0;
        for (int port = 0; port < knot.Ports.Length; port++)
        {
            if ((knot.Groups[port] != 0) == side || !links.TryGetValue(knot.Ports[port], out var other)) continue;
            if ((link.Flags & straight) != 0 && (other.Flags & straight) == 0) continue;
            if ((link.Flags & straight) == 0 && (other.Flags & straight) != 0)
            {
                priority += RailDerivative(other, at, knots, points, links);
                prioritized++;
            }
            opposite += points[other.Start == at ? other.End : other.Start];
            count++;
        }
        if (prioritized != 0) return -priority / prioritized;
        if (count == 0) return own.Unit;
        return (own.Unit + (points[at] - opposite / count).Unit).Unit;
    }

    private static void WriteRailBin(Dictionary<string, byte[]> files, string name,
        IReadOnlyList<RailVertex> vertices, IReadOnlyList<(int A, int B)> edges, IReadOnlyList<int> junctions)
    {
        files.Add(name + ".bin", RailOutput(writer =>
        {
            writer.Write("TLTR"u8);
            writer.Write(4);
            writer.Write(vertices.Count);
            foreach (var vertex in vertices)
            {
                writer.Write((float)vertex.Point.X);
                writer.Write((float)vertex.Point.Y);
                writer.Write((float)vertex.Point.Z);
            }
            writer.Write(edges.Count);
            foreach (var (a, b) in edges) { writer.Write(a); writer.Write(b); }
            writer.Write(junctions.Count);
            foreach (int junction in junctions) writer.Write(junction);
        }));
        var runs = new List<(int Start, int Count, SurveyorNativeKuid Style)>();
        for (int start = 0, end = 1; end <= vertices.Count; end++)
        {
            if (end < vertices.Count && vertices[start].Style == vertices[end].Style) continue;
            runs.Add((start, end - start, vertices[start].Style));
            start = end;
        }
        files.Add(name + "_styles.bin", RailOutput(writer =>
        {
            writer.Write("HLST"u8);
            writer.Write(runs.Count);
            foreach (var (start, count, style) in runs)
            {
                writer.Write(start);
                writer.Write(count);
                writer.Write(style.Content);
                writer.Write(style.PackedUser);
            }
        }));
    }

    private static byte[] RailOutput(Action<BinaryWriter> write)
    {
        using var result = new MemoryStream();
        using var writer = new BinaryWriter(result, Encoding.UTF8, true);
        write(writer);
        return result.ToArray();
    }
}
