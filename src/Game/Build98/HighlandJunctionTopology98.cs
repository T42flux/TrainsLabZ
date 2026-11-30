using System.Text.Json;
using OpenTK.Mathematics;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

internal static class HighlandJunctionTopology98
{
    internal const string FileName = "highland-junction-topology.json";
    private const string Sha = "7d03b6c2ef5f382ca838cbcb9b5edd4a94ccc46af6b8bc74ca79f230391673c3";

    internal static NativeJunctionSourceResult Load(string directory, AuthoredRouteData route)
    {
        if (!HighlandTrackTargets98.IsMap(directory) || route.Sha256 != HighlandProfile4Placement98.TrackSha || route.HighlandCurves98 is null)
            throw new InvalidDataException("Highland junction topology requires the original native track.");
        using var document = JsonDocument.Parse(PreparedLocalVehicleStore98.Read(Path.Combine(directory, FileName), 64 * 1024, Sha));
        var root = document.RootElement;
        if (root.GetProperty("schema").GetString() != "trainzlab-highland-junction-topology/1" ||
            root.GetProperty("trackSha256").GetString() != route.Sha256 ||
            root.GetProperty("windowsSha256").GetString() != HighlandTrackTargets98.SourceSha)
            throw new InvalidDataException("Highland junction topology belongs to another source graph.");
        _ = PreparedLocalVehicleStore98.Read(Path.Combine(directory, "track.bin"), 4 * 1024 * 1024,
            root.GetProperty("trackBinSha256").GetString()!);
        var names = NativeMapNameSource.Load(directory);
        var rows = new List<NativeJunctionRecord>();
        var seen = new HashSet<int>();
        foreach (var row in root.GetProperty("rows").EnumerateArray())
        {
            uint knot = row.GetProperty("knot").GetUInt32();
            int node = row.GetProperty("node").GetInt32();
            var point = row.GetProperty("point");
            var ports = row.GetProperty("ports").EnumerateArray().Select(value => value.GetUInt32());
            var edges = row.GetProperty("edges").EnumerateArray().Select(value => value.GetInt32()).ToArray();
            if (!seen.Add(node) || !route.Knots.TryGetValue(knot, out var source) ||
                !ports.SequenceEqual(source.Handles.Where(handle => handle != uint.MaxValue)) || edges.Length != 3)
                throw new InvalidDataException("Highland junction changed a native ordered port: " + knot);
            string id = "junction:" + node;
            if (row.GetProperty("actorId").ValueKind == JsonValueKind.Number)
            {
                uint actor = row.GetProperty("actorId").GetUInt32();
                id = "native:route:" + actor;
                if (!names.TryActor("route:" + id, out var name) || name.Identity != actor || name.Family != NativeMapNameFamily.Junction)
                    throw new InvalidDataException("Highland junction has no original lever alias: " + actor);
            }
            else if (knot != 1766)
                throw new InvalidDataException("Highland junction has no original lever source: " + knot);
            rows.Add(new(id, node, knot, edges, new Vector3(point[0].GetSingle(), point[1].GetSingle(), point[2].GetSingle())));
        }
        if (rows.Count != 71) throw new InvalidDataException("Incomplete Highland fitted junction topology.");
        return new(rows, 0, []);
    }
}
