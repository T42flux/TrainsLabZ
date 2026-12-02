using System.Security.Cryptography;
using System.Text.Json;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

internal static class ClassicRouteBufferData98
{
    internal static IReadOnlyDictionary<string, float>? Load(SceneAssets assets, string directory)
    {
        RouteCatalogues98.EnsureRegistered(directory);
        if (RouteCatalogues98.DeclaredSource(assets.MapId, "bufferSpeeds") is not { } source) return null;
        byte[] data = File.ReadAllBytes(Path.Combine(assets.AssetsDir, "backend", source.File));
        if (!string.Equals(Convert.ToHexString(SHA256.HashData(data)), source.Sha256, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("The Classic route buffer catalogue differs from its declaration.");
        using var doc = JsonDocument.Parse(data);
        var root = doc.RootElement;
        if (root.GetProperty("schema").GetString() != "original-route-buffer-speeds/1")
            throw new InvalidDataException("The Classic route buffer catalogue has an unsupported schema.");
        var map = root.GetProperty("maps").GetProperty(assets.MapId);
        var inputs = map.GetProperty("inputs");
        foreach (string file in new[] { "native-source/route/mapfile.obs", "authored_route.trk" })
            if (UserSessionSourceCoordinator93.HashFile(Path.Combine(directory, file), 64 * 1024 * 1024) != inputs.GetProperty(file).GetString())
                throw new InvalidDataException("The Classic buffer speeds belong to a different route source: " + file);
        var speeds = new Dictionary<string, float>(StringComparer.Ordinal);
        foreach (var (kuid, entry) in map.GetProperty("entries").EnumerateObject().Select(row => (row.Name, row.Value)))
        {
            float speed = BitConverter.UInt32BitsToSingle(entry.GetProperty("speedBits").GetUInt32());
            if (!float.IsFinite(speed) || speed < 0 || !speeds.TryAdd(kuid, speed))
                throw new InvalidDataException("Invalid original buffer-speed field for " + kuid);
        }
        return speeds;
    }
}
