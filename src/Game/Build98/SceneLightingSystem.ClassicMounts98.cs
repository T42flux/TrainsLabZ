using System.Text.Json;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

public sealed partial class SceneLightingSystem
{
    private static readonly Dictionary<string, string> LegacyConfigHashes98 = new(StringComparer.Ordinal)
    {
        ["-12:300"] = "c914f03236f88559f3affa49ef7a4e1fd18e3501933b434b815ac845382255c4",
        ["-12:301"] = "76c6a313cc2b2b14c3d79766a147defc0b555bf079e245e5eac61ec2c929fcae",
        ["-1:100913"] = "b909a5fbcb54fdc9816d288c638c136bba22b9cea578c3bf9bceec715a786f8d",
        ["-1:110011"] = "304b17d34adb3fe78e5572d7341d2e4706ac6f4139aeba03ed9298de614a4a57",
        ["44482:23004"] = "11d491c621b4436e3153aea005ee2abd1532f23ce378a54f947f8a76d9106016",
        ["44482:23005"] = "9d0334555d1842c5bda97df86f08a68d0bc7c7059ac13ea825ef164b03cd8746",
        ["44482:23006"] = "77fc47bd4531766d1d12ddc75ad49e4f87ff2589df6250824ddd6b31c54e01f8",
    };

    private void LoadClassicMounts98(JsonElement signalAssets, string? supplement)
    {
        string map = scene.Assets.MapId;
        var entry = RouteCatalogues98.Find(map)?.Catalogues.GetValueOrDefault("signalAdmission");
        if (entry is null) return;
        string path = Path.Combine(scene.Assets.AssetsDir, "maps", map, entry.File);
        using var document = JsonDocument.Parse(PreparedLocalVehicleStore98.Read(path, 32 * 1024 * 1024, entry.Sha256));
        if (!document.RootElement.TryGetProperty("lightingJoins", out var joins)) return;
        var hashes = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var row in signalAssets.EnumerateObject())
            if (row.Value.TryGetProperty("configSha256", out var pin) && pin.GetString() is string digest)
                hashes[row.Name] = digest;
        if (supplement != null && File.Exists(supplement))
        {
            using var bank = JsonDocument.Parse(File.ReadAllBytes(supplement));
            foreach (var row in bank.RootElement.GetProperty("assets").EnumerateObject())
                if (signals.ContainsKey(row.Name))
                    hashes[row.Name] = row.Value.GetProperty("config").GetProperty("sha256").GetString()!;
        }
        foreach (var property in joins.EnumerateObject())
        {
            string kuid = property.Value.GetProperty("kuid").GetString()!;
            string digest = property.Value.GetProperty("configSha256").GetString()!;
            bool legacy = LegacyConfigHashes98.TryGetValue(kuid, out var expected);
            if (!legacy) hashes.TryGetValue(kuid, out expected);
            if (expected != digest || expected is null) continue;

            int index = property.Value.GetProperty("primary").GetInt32();
            if ((uint)index >= (uint)scene.Assets.Placements.Count)
                throw new InvalidDataException($"Imported signal {property.Name} has no scene placement {index}.");
            var mount = new Instance(kuid, index);
            if (instances.TryGetValue(property.Name, out var previous) && previous != mount)
                throw new InvalidDataException($"Conflicting signal lighting owners for {property.Name}.");
            instances[property.Name] = mount;
        }
    }
}
