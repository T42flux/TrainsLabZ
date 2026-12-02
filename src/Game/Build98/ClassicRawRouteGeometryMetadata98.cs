using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Assets;

internal static partial class ClassicRawRouteNative98
{
    internal sealed record GeometryMetadata98(byte[] Handles, byte[] Curves, byte[] NativeTrack, byte[] NativeTerrain);

    /// <summary>Map-owned handle indexes keep source distances separate from rendered spline distances.</summary>
    internal static GeometryMetadata98 ProjectOrdinaryRailMetadata(NativePair pair, Terrain98 terrain,
        RailProjection rail, CancellationToken cancellation)
    {
        var graph = pair.MapGraph;
        var boards = terrain.Boards.ToDictionary(board => (board.H, board.V));
        var links = graph.Track.RawLinks.ToDictionary(record => record.Id, record => graph.Track.ReadLink(record.Id));
        var handles = new List<object>(links.Count);
        var adjustments = new List<object>();
        var orderedControls = new Dictionary<string, object>(StringComparer.Ordinal);
        var straightened = new List<uint>();
        foreach (var row in graph.Track.RawLinks.OrderBy(row => row.Id))
        {
            cancellation.ThrowIfCancellationRequested();
            var link = links[row.Id];
            var curve = rail.Controls[row.Id];
            int[] path = rail.Paths[row.Id];
            double length = 0;
            for (int index = 1; index < path.Length; index++)
                length += (rail.Points[path[index]] - rail.Points[path[index - 1]]).Length;
            handles.Add(new
            {
                handle = row.Id, kind = "tSkt", class_ = "rail",
                kuid = FormattableString.Invariant($"{unchecked((int)link.Asset.PackedUser)}:{link.Asset.Content}"),
                zflags = link.Flags, knotA = link.Start, knotB = link.End,
                a = Values(curve.Start), b = Values(curve.End),
                lengthM = length, chordLengthM = (curve.End - curve.Start).Length, record_off = row.Offset + 4
            });
        }
        foreach (var row in graph.Track.RawLinks)
        {
            var curve = rail.Controls[row.Id];
            const string comparison = "round61 fixtures bound tSkt unit controls to 0.030 degrees; no per-handle probe in exporter";
            orderedControls.Add(FormattableString.Invariant($"{row.Id}"), new
            {
                controlRule = "port", nativeControlMaxAngleDeg = (double?)null, nativeComparison = comparison,
                points = new[] { Values(curve.Start), Values(curve.End), Values(curve.StartDerivative), Values(curve.EndDerivative) }
            });
            if ((links[row.Id].Flags & 0x20) != 0) straightened.Add(row.Id);
        }
        foreach (var (id, path) in rail.Paths)
        {
            cancellation.ThrowIfCancellationRequested();
            // Fit diagnostics use the original curve and its chain direction,
            // independent of any numerical weld with another rendered link.
            var curve = rail.Controls[id];
            if ((curve.Start - rail.Points[path[0]]).Length > 0.01) curve = curve.Reverse();
            if (Height(curve.Start) is not { } start || Height(curve.End) is not { } end ||
                curve.Start.Y - start < -0.05 || curve.End.Y - end < -0.05)
                continue;
            double startGap = Math.Clamp(curve.Start.Y - start, 0, .25);
            double endGap = Math.Clamp(curve.End.Y - end, 0, .25);
            double lift = 0;
            for (int index = 1; index < path.Length - 1; index++)
            {
                double t = (double)index / (path.Length - 1);
                var point = curve.At(t);
                if (Height(point) is { } height)
                    lift = Math.Max(lift, height + startGap * (1 - t) + endGap * t - point.Y);
            }
            if (lift > .001) adjustments.Add(new { handle = id, maxLiftM = lift });
        }
        string trackDigest = NativeBytes.Hash(graph.Data);
        byte[] handlesJson = Compact(new
        {
            format = "TLK1", source = "mapfile.trk", source_sha256_16 = trackDigest[..16].ToUpperInvariant(),
            generated = "report52-prefix-identities", count = handles.Count, unbound = Array.Empty<object>(), links = handles
        });
        byte[] curvesJson = Compact(new
        {
            model = "ordinary source-port Hermite; physical bridge full-span C1 fits; source layout guide bounded transitions; terrain fitted to authored rail",
            terrainFit = "shallow-rail-bed/1", fullOwnerRefits = Array.Empty<object>(), endpointTransitions = Array.Empty<object>(),
            controls = orderedControls, straightenedHandles = straightened, bridgeMatches = Array.Empty<object>(),
            groundAdjustments = adjustments, paths = rail.Paths
        });
        byte[] nativeTrackJson = Compact(new
        {
            version = 1, file = "authored_route.trk", sha256 = trackDigest,
            sourceSha256 = NativeBytes.Hash(pair.Route.Files["mapfile.trk"]), links = graph.Track.RawLinks.Count,
            knots = graph.Track.RawKnots.Count,
            conversion = new { legacyStretches = graph.LegacyStretches, legacyBridges = graph.LegacyBridges, bridgeChildren = graph.BridgeChildren }
        });
        byte[] nativeTerrainJson = Compact(new
        {
            version = 1, file = "authored_terrain.bin", sha256 = NativeBytes.Hash(pair.HeightStream),
            sourceSha256 = NativeBytes.Hash(pair.Route.Files["mapfile.gnd"]), routeSha256 = trackDigest,
            sourceVersion = pair.Route.Files["mapfile.gnd"][3], boards = terrain.Boards.Length
        });
        return new(handlesJson, curvesJson, nativeTrackJson, nativeTerrainJson);

        double? Height(RailPoint point)
        {
            if (!boards.TryGetValue(((int)Math.Floor(point.X / 720), (int)Math.Floor(-point.Z / 720)), out var board))
                return null;
            int x = Math.Min(71, (int)((point.X - board.WorldX) / 10));
            int y = Math.Min(71, (int)((-point.Z - board.WorldY) / 10));
            int cell = board.IndexStart * 3 + (y * 72 + x) * 6;
            int indexBase = terrain.Boards.Length * BoardVertices * 9 * sizeof(float);
            for (int offset = 0; offset <= 3; offset += 3)
            {
                var a = Vertex(offset); var b = Vertex(offset + 1); var c = Vertex(offset + 2);
                var ab = b - a; var ac = c - a; var ap = point - a;
                double determinant = ab.X * ac.Z - ab.Z * ac.X;
                double u = (ap.X * ac.Z - ap.Z * ac.X) / determinant;
                double v = (ab.X * ap.Z - ab.Z * ap.X) / determinant;
                if (u >= -1e-5 && v >= -1e-5 && u + v <= 1.00001)
                    return a.Y * (1 - u - v) + b.Y * u + c.Y * v;
            }
            return null;

            RailPoint Vertex(int index)
            {
                int vertex = (int)NativeBytes.U32(terrain.Render, indexBase + (cell + index) * sizeof(uint));
                int address = vertex * 9 * sizeof(float);
                return new(NativeBytes.F32(terrain.Render, address), NativeBytes.F32(terrain.Render, address + sizeof(float)),
                    NativeBytes.F32(terrain.Render, address + 2 * sizeof(float)));
            }
        }

        static double[] Values(RailPoint point) => [point.X, point.Y, point.Z];
    }
}
