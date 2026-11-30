using System.Security.Cryptography;
using System.Text.Json;

namespace TrainzLab.Engine;

internal static class NorthbayBufferSignals98
{
    internal const string FileName = "default-signal-admission83-northbay-ts10.json";
    internal const string ManifestSha256 = "996915be0afb864874137a44b82202805c6c3cad33a00f9bcb8802a804059dc5";
    private const string OriginalTrack = "627a1e2a12f018e6dd2662f384cfb4731426e56cdec805ba357f1e9f3e55b7c5";
    private const string OriginalObjects = "4d5aa9dd2606abc394391ba6cb852644ec02beceab4ea76349037fa00b38f7eb";

    internal static (string File, string Sha256) Source(string mapDirectory)
    {
        using var route = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(mapDirectory, "manifest.json")));
        var map = route.RootElement;
        if (map.GetProperty("id").GetString() != NorthbayFreeDrive98.MapId ||
            map.GetProperty("sourceRoute").GetProperty("kuid").GetString() != "44700:829045:1" ||
            !map.GetProperty("routePreparationOnly98").GetBoolean() ||
            Hash(Path.Combine(mapDirectory, "authored_route.trk")) != OriginalTrack ||
            Hash(Path.Combine(mapDirectory, "native-source", "route", "mapfile.obs")) != OriginalObjects)
            throw new InvalidDataException("Northbay's typed buffer stop authority has a different original route.");
        return (FileName, NorthbayJunctionScene98.IsVerified(mapDirectory)
            ? NorthbayJunctionScene98.SignalSha256 : ManifestSha256);
    }

    internal static IReadOnlyDictionary<string, float> LoadBufferSpeeds(string mapDirectory)
    {
        var source = Source(mapDirectory);
        string path = Path.GetFullPath(Path.Combine(mapDirectory, "..", "..", "backend", source.File));
        byte[] bytes = File.ReadAllBytes(path);
        if (Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant() != source.Sha256)
            throw new InvalidDataException("Northbay's typed buffer stop specifications differ.");

        using var manifest = JsonDocument.Parse(bytes);
        var speeds = new Dictionary<string, float>(StringComparer.Ordinal);
        foreach (var entry in manifest.RootElement.GetProperty("assets").EnumerateObject())
        {
            var spec = entry.Value;
            var config = spec.GetProperty("originalConfig");
            var speed = config.GetProperty("buffer-speed");
            uint bits = spec.GetProperty("buffer").GetProperty("speedBits").GetUInt32();
            float limit = BitConverter.UInt32BitsToSingle(bits);
            if (speed.GetArrayLength() != 1 || BitConverter.SingleToUInt32Bits(speed[0].GetSingle()) != bits ||
                !float.IsFinite(limit) || limit <= 0f)
                throw new InvalidDataException("Northbay's original buffer-speed field differs: " + entry.Name);
            speeds.Add(entry.Name, limit);
        }
        return speeds;
    }

    private static string Hash(string file)
    {
        using var stream = File.OpenRead(file);
        return Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant();
    }
}
