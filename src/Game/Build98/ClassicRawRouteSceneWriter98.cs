using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using TrainzLab.Engine;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Assets;

/// <summary>Seals a fully projected Classic route through the normal prepared-scene receiver.</summary>
internal static class ClassicRawRouteSceneWriter98
{
    internal sealed record Scene(byte[] Receipt, IReadOnlyDictionary<string, byte[]> Members)
    {
        internal void Queue(string state, CancellationToken cancellation)
        {
            using var receipt = new MemoryStream(Receipt, writable: false);
            if (!PreparedRuntimeScenes98.TryQueueFolder(state, receipt, name =>
                Members.TryGetValue(name, out var bytes) ? new MemoryStream(bytes, writable: false) : null, cancellation))
                throw new InvalidDataException("The locally prepared Classic scene did not use the current scene schema.");
        }
    }

    private const int ReceiptLimit = 8 * 1024 * 1024;
    private const int MemberLimit = 256 * 1024 * 1024;
    private const long SceneLimit = 2L * 1024 * 1024 * 1024;

    internal static Scene Seal(string map, SurveyorNativeKuid key, string stockRegistrySha,
        IReadOnlyDictionary<string, byte[]> routeMembers, IReadOnlyCollection<string> editors, CancellationToken cancellation)
    {
        if (string.IsNullOrEmpty(map) || map.Length >= 80 || !AlphaNumeric(map[0]) ||
            !map.All(value => AlphaNumeric(value) || value == '-') || !IsHash(stockRegistrySha))
            throw new InvalidDataException("Invalid locally prepared Classic route identity or stock registry seal.");
        if (routeMembers.Count is < 1 or > 25_000)
            throw new InvalidDataException("Too many or missing locally prepared Classic route members.");
        string prefix = "maps/" + map + "/";
        var members = new SortedDictionary<string, byte[]>(StringComparer.Ordinal);
        var portable = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var hashes = new SortedDictionary<string, string>(StringComparer.Ordinal);
        var companions = new List<string>();
        long total = 0;
        foreach (var (name, bytes) in routeMembers)
        {
            cancellation.ThrowIfCancellationRequested();
            string path = prefix + name;
            if (name.Length == 0 || name.Length > 450 || name.Contains('\\') || name.Contains(':') ||
                name.Any(char.IsControl) || name.Split('/').Any(part => part is "" or "." or ".." ||
                    part.EndsWith('.') || part.EndsWith(' ')) ||
                !portable.Add(path) || bytes.Length > MemberLimit || (total += bytes.Length) > SceneLimit)
                throw new InvalidDataException("Invalid or repeated locally prepared route member: " + name);
            string hash = Digest(bytes);
            if (name.StartsWith("companion-packages/", StringComparison.Ordinal))
            {
                if (name != "companion-packages/" + hash + ".tlkuid")
                    throw new InvalidDataException("Locally prepared route companion checksum differs: " + name);
                companions.Add(path);
            }
            members.Add(path, bytes);
            hashes.Add(path, hash);
        }
        foreach (string name in routeMembers.Keys)
            for (int slash = name.IndexOf('/'); slash >= 0; slash = name.IndexOf('/', slash + 1))
                if (portable.Contains(prefix + name[..slash]))
                    throw new InvalidDataException("Locally prepared route has a file/directory collision: " + name);
        using var manifest = JsonDocument.Parse(Required("manifest.json"));
        using var catalogues = JsonDocument.Parse(Required("route-catalogues.json"));
        if (manifest.RootElement.GetProperty("id").GetString() != map ||
            manifest.RootElement.GetProperty("sourceRoute").GetProperty("kuid").GetString() != key.ToString() ||
            catalogues.RootElement.GetProperty("map").GetString() != map ||
            catalogues.RootElement.GetProperty("pending").EnumerateObject().Any())
            throw new InvalidDataException("The locally prepared scene has unresolved or foreign route catalogues.");
        string[] descriptors = editors.OrderBy(name => name, StringComparer.Ordinal).ToArray();
        if (descriptors.Length == 0 || descriptors.Distinct(StringComparer.Ordinal).Count() != descriptors.Length)
            throw new InvalidDataException("The locally prepared authored route needs distinct editor descriptors.");
        foreach (string descriptor in descriptors)
        {
            using var config = JsonDocument.Parse(Required(descriptor));
            if (config.RootElement.GetProperty("schema").GetString() != "trainslabz-surveyor-content/1" ||
                config.RootElement.GetProperty("mapId").GetString() != map ||
                !config.RootElement.GetProperty("files").EnumerateArray().Any(source =>
                    source.GetProperty("path").GetString() == "manifest.json" &&
                    source.GetProperty("sha256").GetString() == stockRegistrySha))
                throw new InvalidDataException("The locally prepared editor pins a different route or registry: " + descriptor);
        }
        var receipt = new Dictionary<string, object>(StringComparer.Ordinal)
        {
            ["schema"] = "trainzlab-prepared-runtime-scene/1",
            ["map"] = map,
            ["routeKuid"] = key.ToString(),
            ["files"] = hashes,
        };
        if (companions.Count != 0) receipt["companionPackages"] = companions.OrderBy(path => path, StringComparer.Ordinal).ToArray();
        receipt["editors"] = descriptors.Select(name => prefix + name).ToArray();
        receipt["sourceRegistrySha256"] = stockRegistrySha;
        // The original Windows scene packer emits CRLF. Carry that identity
        // across Windows and Android writers as well as their receivers.
        string serialized = JsonSerializer.Serialize(receipt, new JsonSerializerOptions { WriteIndented = true });
        byte[] json = Encoding.UTF8.GetBytes(serialized.ReplaceLineEndings("\r\n") + "\r\n");
        if (json.Length > ReceiptLimit || total + json.Length > SceneLimit)
            throw new InvalidDataException("Locally prepared scene exceeds the scene and receipt size limits.");
        return new(json, members);

        byte[] Required(string name) => members.TryGetValue(prefix + name, out var bytes) ? bytes :
            throw new InvalidDataException("Missing locally prepared route member: " + name);
    }

    private static bool AlphaNumeric(char value) => value is >= 'a' and <= 'z' or >= '0' and <= '9';
    private static bool IsHash(string value) => value.Length == 64 &&
        value.All(digit => digit is >= 'a' and <= 'f' or >= '0' and <= '9');
    private static string Digest(byte[] data) => Convert.ToHexString(SHA256.HashData(data)).ToLowerInvariant();
}
