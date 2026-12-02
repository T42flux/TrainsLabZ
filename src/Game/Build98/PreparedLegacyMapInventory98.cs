using System.Security.Cryptography;
using System.Text.Json;
using TrainzLab.Engine;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Assets;

internal static class PreparedLegacyMapInventory98
{
    private static readonly string[] RequiredSource = ["mapfile.gnd", "mapfile.trk", "mapfile.obs"];
    private static readonly string[] RequiredPrepared = ["authored_route.json", "authored_route.trk",
        "authored_terrain.json", "authored_terrain.bin", "classic_ground.json", "terrain.bin",
        "source_ground_paint.bin", "source_ground_water.bin"];

    internal sealed record Map(SurveyorNativeKuid Key, string Name, long Bytes, DateTime PreparedUtc,
        IReadOnlyDictionary<SurveyorNativeKuid, SurveyorNativeKuid> References);

    internal static IReadOnlyList<Map> Read(string userData)
    {
        string inbox = Path.Combine(userData, "editing", "native-map-inbox");
        if (!Directory.Exists(inbox)) return [];
        UserSessionRegistry93.NoLinks(inbox);
        var maps = new List<Map>();
        foreach (string dir in Directory.EnumerateDirectories(inbox).Order(StringComparer.Ordinal))
        {
            if (!IsHash(Path.GetFileName(dir))) continue;
            try { maps.Add(ReadMap(dir)); }
            catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException or JsonException or
                InvalidOperationException or KeyNotFoundException or FormatException or OverflowException)
            {
                Console.Error.WriteLine($"Legacy map preparation {Path.GetFileName(dir)}: {error.Message}");
            }
        }
        // A later source can use the same KUID. Do not choose between divergent captures implicitly.
        return maps.GroupBy(map => map.Key).Where(group => group.Count() == 1).Select(group => group.Single()).ToArray();
    }

    private static Map ReadMap(string directory)
    {
        UserSessionRegistry93.NoLinks(directory);
        string receipt = Path.Combine(directory, "receipt.json");
        using var document = JsonDocument.Parse(PreparedLocalVehicleStore98.Read(receipt, 2 * 1024 * 1024));
        var row = document.RootElement;
        if (row.GetProperty("schema").GetString() != "trainzlab-native-loose-map-preparation/1" ||
            row.GetProperty("status").GetString() != "prepared" ||
            row.GetProperty("digest").GetString() != Path.GetFileName(directory))
            throw new InvalidDataException("The preparation receipt has a different source identity.");
        string identity = row.GetProperty("mapKuid").GetString() ?? "";
        var key = AssetLoader.ImportedContentKey98(identity);
        string name = row.GetProperty("displayName").GetString() ?? "";
        if (key.ToString() != identity || key.IsNullResource97f11 || name.Length is 0 or > 1024)
            throw new InvalidDataException("The preparation receipt lacks its canonical map identity and name.");

        var members = row.GetProperty("members");
        if (!members.TryGetProperty("config.chump", out _) && !members.TryGetProperty("config.txt", out _))
            throw new InvalidDataException("The route preparation is missing its source configuration.");
        long bytes = CheckFiles(members, Path.Combine(directory, "source"), RequiredSource);
        _ = CheckFiles(row.GetProperty("prepared"), Path.Combine(directory, "prepared"), RequiredPrepared);
        var references = new Dictionary<SurveyorNativeKuid, SurveyorNativeKuid>();
        foreach (var dependency in row.GetProperty("resources").EnumerateArray())
        {
            var target = AssetLoader.ImportedContentKey98(dependency.GetProperty("kuid").GetString());
            if (target != key && !target.IsNullResource97f11) references.TryAdd(target, target);
        }
        return new(key, name, bytes, File.GetLastWriteTimeUtc(receipt), references);
    }

    private static long CheckFiles(JsonElement pins, string root, string[] required)
    {
        UserSessionRegistry93.NoLinks(root);
        if (required.Any(name => !pins.TryGetProperty(name, out _)))
            throw new InvalidDataException("The route preparation is missing a required bank.");
        long bytes = 0;
        foreach (var entry in pins.EnumerateObject())
        {
            string name = entry.Name;
            string? hash = entry.Value.GetProperty("sha256").GetString();
            long size = entry.Value.GetProperty("bytes").GetInt64();
            if (name.Length is 0 or > 80 || name is "." or ".." || name.EndsWith('.') ||
                name.Any(c => !char.IsAsciiLetterOrDigit(c) && c is not ('.' or '_' or '-')) ||
                !IsHash(hash) || size is < 0 or > 134217728)
                throw new InvalidDataException("The route preparation has an invalid bank pin.");
            string path = Path.Combine(root, name);
            UserSessionRegistry93.NoLinks(path);
            using var stream = File.OpenRead(path);
            if (stream.Length != size || !Convert.ToHexString(SHA256.HashData(stream)).Equals(hash, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("The prepared bank no longer matches its receipt for " + name);
            bytes = checked(bytes + size);
        }
        return bytes;
    }

    private static bool IsHash(string? value) => value is { Length: 64 } &&
        value.All(character => character is >= '0' and <= '9' or >= 'a' and <= 'f');
}
