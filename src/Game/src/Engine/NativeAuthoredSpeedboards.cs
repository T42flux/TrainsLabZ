using System.Text.Json;

namespace TrainzLab.Engine;

/// <summary>One authored speedboard record, surfaced from the map's own sources.
///
/// The map's `2Ost` records were resolved into source_attachments.json but dropped from
/// the trackside export because they carry no authored track handle. build_speedboards.py
/// surfaces them as speedboards.json; this loads that file so the game has the real
/// authored placement and the restriction speed to bind.
///
/// A record is either a speed sign (the authored asset name states the limit, 7..90 km/h)
/// or a track mark (no stated limit - kept as authored placement, with no speed invented).</summary>
public sealed record NativeSpeedboard(
    string Id,
    string Kind,
    string AssetKuid,
    string AssetUsername,
    int RecordOffset,
    int Host,
    float? SpeedLimitKmh,
    float? SpeedMps,
    IReadOnlyList<float> Position,
    float Rotation)
{
    /// <summary>True when the authored check states a limit; false for track marks.</summary>
    public bool HasSpeed => SpeedMps is not null;
}

/// <summary>Loads the authored speedboard source (map/speedboards.json).</summary>
public static class NativeSpeedboards
{
    public const string FileName = "speedboards.json";
    public const string Schema = "authored-speedboards/1";

    /// <summary>Load every authored speedboard record for one map directory. A missing
    /// file or a foreign schema throws by name instead of returning an empty set.</summary>
    public static IReadOnlyList<NativeSpeedboard> Load(string mapDirectory)
        =>LoadEffective93(mapDirectory,null);
    public static IReadOnlyList<NativeSpeedboard> Load(TrainzLab.Assets.SceneAssets assets)
        =>LoadEffective93(NativeEffectiveMetadata93.DirectoryFor(assets),assets);
    private static IReadOnlyList<NativeSpeedboard> LoadEffective93(string mapDirectory,TrainzLab.Assets.SceneAssets? assets)
    {
        ArgumentException.ThrowIfNullOrEmpty(mapDirectory);
        string path = System.IO.Path.Combine(mapDirectory, FileName);
        if (assets?.NativeRemainingPlan93 is null && !File.Exists(path))
            throw new FileNotFoundException(
                "Map '" + mapDirectory + "' ships no " + FileName + " (the authored " +
                "speedboard source). Generating a default would invent restrictions.", path);
        using var doc = JsonDocument.Parse(NativeEffectiveMetadata93.Read(assets,mapDirectory,FileName));
        JsonElement root = doc.RootElement;
        string schema = root.TryGetProperty("schema", out var schemaElement)
            ? schemaElement.GetString() ?? "" : "";
        if (schema != Schema)
            throw new InvalidDataException(
                "Unsupported speedboard source schema '" + schema + "', expected '" +
                Schema + "' in " + path + ".");
        var boards = new List<NativeSpeedboard>();
        foreach (JsonElement row in root.GetProperty("objects").EnumerateArray())
        {
            var position = new List<float>();
            if (row.TryGetProperty("position", out var pos) && pos.ValueKind == JsonValueKind.Array)
                foreach (JsonElement value in pos.EnumerateArray())
                    position.Add(value.GetSingle());
            var asset = row.GetProperty("asset");
            boards.Add(new NativeSpeedboard(
                Id: row.GetProperty("id").GetString() ?? throw new InvalidDataException(
                    "speedboard record without an id in " + path),
                Kind: row.GetProperty("kind").GetString() ?? "",
                AssetKuid: asset.GetProperty("kuid").GetString() ?? "",
                AssetUsername: asset.TryGetProperty("username", out var name)
                    ? name.GetString() ?? "" : "",
                RecordOffset: row.GetProperty("recordOffset").GetInt32(),
                Host: row.GetProperty("host").GetInt32(),
                SpeedLimitKmh: row.TryGetProperty("speedLimitKmh", out var limit) &&
                               limit.ValueKind == JsonValueKind.Number
                    ? limit.GetSingle() : null,
                SpeedMps: row.TryGetProperty("speedMps", out var mps) &&
                          mps.ValueKind == JsonValueKind.Number
                    ? mps.GetSingle() : null,
                Position: position,
                Rotation: row.TryGetProperty("rotation", out var rotation) &&
                          rotation.ValueKind == JsonValueKind.Number
                    ? rotation.GetSingle() : 0f));
        }
        return boards;
    }

    /// <summary>The restriction-speed table the assembly binds: object id -> stored speed
    /// in metres per second. Track marks have no stated limit and stay out; asking for one
    /// throws, so no default speed can leak into a scan.</summary>
    public static IReadOnlyDictionary<string, float> SpeedTable(
        IEnumerable<NativeSpeedboard> boards)
    {
        ArgumentNullException.ThrowIfNull(boards);
        var table = new Dictionary<string, float>(StringComparer.Ordinal);
        foreach (NativeSpeedboard board in boards)
        {
            if (board.SpeedMps is not { } speed)
                continue;
            if (speed <= 0f)
                throw new InvalidDataException(
                    "Speedboard '" + board.Id + "' states a non-positive speed.");
            table[board.Id] = speed;
        }
        return table;
    }
}
