using System.Text.Json;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

internal static class HighlandTrackTargets98
{
    internal const string FileName = "highland-trackside-windows.json";
    internal const string SourceSha = "fa8e566cd024d5656ab73ff9eb1e728b3573cec5397931e0927c03adae7b3bb9";
    private const string ObsSha = "0633f923563ced4f9c085ec9f309d1ee0f78730cd908e894b21213eb443c9cb8";

    internal sealed record Target(string Key, string Kind, string Class, string Kuid, string Username,
        NativeTrackCoordinate Coordinate, int Facing, float Inner, float Outer, int FittedEdge, double FittedT,
        IReadOnlyList<double> Position);

    internal static bool IsMap(string directory) => Path.GetFileName(Path.TrimEndingDirectorySeparator(directory)) == HighlandProfile4Placement98.Map;

    private static JsonDocument Read(string directory)
    {
        if (!IsMap(directory)) throw new InvalidDataException("The Highland windows cannot be used for a different map.");
        var document = JsonDocument.Parse(PreparedLocalVehicleStore98.Read(Path.Combine(directory, FileName), 128 * 1024, SourceSha));
        try
        {
            var root = document.RootElement;
            if (root.GetProperty("schema").GetString() != "trainzlab-highland-trackside-windows/1" ||
                root.GetProperty("routeKuid").GetString() != HighlandProfile4Placement98.RouteKuid ||
                root.GetProperty("mapId").GetString() != HighlandProfile4Placement98.Map ||
                root.GetProperty("graphSha256").GetString() != HighlandProfile4Placement98.TrackSha ||
                root.GetProperty("sourceObsSha256").GetString() != ObsSha)
                throw new InvalidDataException("The Highland windows belong to another track or actor bank.");
            return document;
        }
        catch { document.Dispose(); throw; }
    }

    // External OBS12 name authority verifies the raw partitions first. Its
    // ordinary junction consumers also bind the exact companion actor ledgers.
    internal static void AddNameSourceHashes(string directory, Dictionary<string, string> hashes)
    {
        if (!IsMap(directory) || !File.Exists(Path.Combine(directory, FileName))) return;
        using var document = Read(directory);
        var source = document.RootElement;
        foreach (var member in source.GetProperty("obsMembers").EnumerateObject())
            if (!hashes.TryGetValue("native-source/route/" + member.Name, out var actual) || actual != member.Value.GetString())
                throw new InvalidDataException("Highland window partition differs from its authenticated name authority: " + member.Name);
        foreach (string name in new[] { "source_scenery.json", "source_attachments.json" })
        {
            string expected = source.GetProperty("inputs").GetProperty(name).GetString()!;
            if (UserSessionSourceCoordinator93.HashFile(Path.Combine(directory, name), 8 * 1024 * 1024) != expected)
                throw new InvalidDataException("Highland trackside actor authority changed: " + name);
            hashes.Add(name, expected);
        }
        hashes.Add(FileName, SourceSha);
    }

    private static NativeMapNameSource Names(string directory)
    {
        var names = NativeMapNameSource.Load(directory);
        if (!names.SourceHashes.TryGetValue(FileName, out var pin) || pin != SourceSha)
            throw new InvalidDataException("Highland's typed windows have no matching authenticated source name bank.");
        return names;
    }

    internal static IReadOnlyList<Target> Targets(string directory)
    {
        var names = Names(directory);
        using var document = Read(directory);
        var rows = new List<Target>(20);
        var keys = new HashSet<string>(StringComparer.Ordinal);
        foreach (var row in document.RootElement.GetProperty("windows").EnumerateArray())
        {
            string key = row.GetProperty("routeId").GetString()!;
            string kind = row.GetProperty("kind").GetString()!;
            string scriptClass = row.GetProperty("scriptClass").GetString()!;
            string kuid = row.GetProperty("kuid").GetString()!;
            uint id = row.GetProperty("recordId").GetUInt32();
            var expected = kind switch
            {
                "trackmark" => ("-1:6131", "TrackMark", 0x10000UL),
                "trigger" => ("-1:6132", "Trigger", 0x4000UL),
                _ => throw new InvalidDataException("Unknown Highland target source class: " + kind),
            };
            if (key != "native:route:" + id || !keys.Add(key) || (kuid, scriptClass) != (expected.Item1, expected.Item2) ||
                !names.TryActor("route:" + key, out var name) || name.Identity != id || name.Family != NativeMapNameFamily.Trackside ||
                name.NameFlags != expected.Item3 || name.AuthoredName != row.GetProperty("name").GetString())
                throw new InvalidDataException("Highland native target has a different name or class: " + key);
            var coordinate = Coordinate(row);
            var (inner, outer) = Range(row);
            int edge = row.GetProperty("fittedEdge").GetInt32();
            double t = row.GetProperty("fittedT").GetDouble();
            var position = row.GetProperty("worldPosition").EnumerateArray().Select(value => value.GetDouble()).ToArray();
            if (edge < 0 || !double.IsFinite(t) || t is < 0d or > 1d || position.Length != 3 || position.Any(p => !double.IsFinite(p)))
                throw new InvalidDataException("Highland target has no valid simulated edge view: " + key);
            rows.Add(new(key, kind, scriptClass, kuid, row.GetProperty("username").GetString()!, coordinate,
                row.GetProperty("facing").GetInt32(), inner, outer, edge, t, Array.AsReadOnly(position)));
        }
        if (rows.Count != 20 || rows.Count(row => row.Kind == "trigger") != 18)
            throw new InvalidDataException("Highland requires its 2 saved trackmarks and 18 saved triggers.");
        return rows;
    }

    internal static IReadOnlyList<(string Id, float Outer, float Inner, bool IsTrackmark)> RangeRows(SceneAssets assets, string directory)
    {
        if (assets.AuthoredRoute is not { Sha256: HighlandProfile4Placement98.TrackSha } track)
            throw new InvalidDataException("Highland windows require the loaded original native rail.");
        var targets = Targets(directory);
        var live = TracksideObjectSource.Load(assets, track).Objects.Where(row => row.Kind is "trackmark" or "trigger")
            .ToDictionary(row => row.Id, StringComparer.Ordinal);
        foreach (var target in targets)
        {
            if (!live.Remove(target.Key, out var actor) || actor.Kind != target.Kind || actor.Class != target.Class ||
                actor.AssetKuid != target.Kuid || actor.Coordinate != target.Coordinate || actor.Facing != target.Facing)
                throw new InvalidDataException("Highland target has no exact loaded native trackside actor: " + target.Key);
        }
        if (live.Count != 0) throw new InvalidDataException("A Highland native trackside actor has no original window.");
        return targets.Select(row => (row.Key, row.Outer, row.Inner, row.Kind == "trackmark")).ToArray();
    }

    internal static void CheckScenarioInputs(string directory, string trackSha, Dictionary<string, string> hashes)
    {
        using var document = Read(directory);
        var source = document.RootElement.GetProperty("inputs");
        if (trackSha != source.GetProperty("track.bin").GetString() ||
            UserSessionSourceCoordinator93.HashFile(Path.Combine(directory, "curve_geometry.json"), 8 * 1024 * 1024) !=
            source.GetProperty("curve_geometry.json").GetString())
            throw new InvalidDataException("Highland scenario targets require the exact projected views of their own native spans.");
        hashes.Add(FileName, SourceSha);
        hashes.TryAdd("curve_geometry.json", source.GetProperty("curve_geometry.json").GetString()!);
    }

    internal static IReadOnlyList<NativeJunctionContactSources83.PrimaryWindow> JunctionWindows(string directory, NativeTrackGraphContext graph)
    {
        _ = Names(directory);
        using var document = Read(directory);
        var active = graph.Junctions.Where(junction => junction.Source.Knot != uint.MaxValue && !junction.Source.TopologyOnly922)
            .ToDictionary(junction => junction.Source.Lever?.RecordOffset ?? throw new InvalidDataException("Highland junction has no saved lever."));
        var result = new List<NativeJunctionContactSources83.PrimaryWindow>(70);
        foreach (var row in document.RootElement.GetProperty("junctions").EnumerateArray())
        {
            int offset = row.GetProperty("recordOffset").GetInt32();
            var coordinate = Coordinate(row);
            string key = "route:" + row.GetProperty("routeId").GetString();
            if (!active.Remove(offset, out var junction) || junction.Source.Lever is not { } lever ||
                lever.RecordId != row.GetProperty("recordId").GetUInt32() || lever.Kuid != row.GetProperty("kuid").GetString() ||
                lever.Handle != (uint)coordinate.Edge || lever.DistanceWord != BitConverter.SingleToUInt32Bits(coordinate.Distance) ||
                lever.Forward != coordinate.Flipped || junction.Source.Knot != row.GetProperty("knot").GetUInt32() || junction.Source.CanonicalKey != key)
                throw new InvalidDataException("Highland junction window does not have its exact loaded lever and point: " + key);
            var (inner, outer) = Range(row);
            result.Add(new(key[6..], junction.Identity, outer, inner));
        }
        if (result.Count != 70 || active.Count != 0)
            throw new InvalidDataException("Highland primary window coverage differs from its original 70 fitted levers.");
        return result;
    }

    internal static JsonDocument ReadEditorJunctionSource98(string directory)
    {
        _ = Names(directory);
        return Read(directory);
    }

    private static NativeTrackCoordinate Coordinate(JsonElement row) => new(row.GetProperty("sourceHandle").GetInt32(),
        BitConverter.UInt32BitsToSingle(row.GetProperty("sourceDistanceBits").GetUInt32()), row.GetProperty("forward").GetBoolean());

    private static (float Inner, float Outer) Range(JsonElement row)
    {
        var words = row.GetProperty("rangeWords");
        float inner = BitConverter.UInt32BitsToSingle(words[0].GetUInt32()), outer = BitConverter.UInt32BitsToSingle(words[1].GetUInt32());
        if (words.GetArrayLength() != 2 || !float.IsFinite(inner) || !float.IsFinite(outer) || inner < 0f || inner > outer || outer <= 0f)
            throw new InvalidDataException("Invalid original Highland primary window words.");
        return (inner, outer);
    }
}
