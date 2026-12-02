using System.Text.Json;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

public sealed partial class SceneLightingSystem
{
    private static readonly Dictionary<string, string> LegacyConfigHashes98 = new(StringComparer.Ordinal)
    {
        // Original mode-0 emitter config identities.
    };

    private void LoadClassicMounts98(JsonElement signalAssets)
    {
        string map = scene.Assets.MapId;
        var entry = RouteCatalogues98.Find(map)?.Catalogues.GetValueOrDefault("signalAdmission");
        if (entry is null) return;
        string path = Path.Combine(scene.Assets.AssetsDir, "maps", map, entry.File);
        using var document = JsonDocument.Parse(PreparedLocalVehicleStore98.Read(path, 32 * 1024 * 1024, entry.Sha256));
        if (!document.RootElement.TryGetProperty("lightingJoins", out var joins)) return;
        foreach (var property in joins.EnumerateObject())
        {
            string kuid = property.Value.GetProperty("kuid").GetString()!;
            string digest = property.Value.GetProperty("configSha256").GetString()!;
            bool legacy = LegacyConfigHashes98.TryGetValue(kuid, out var expected);
            if (!legacy && signalAssets.TryGetProperty(kuid, out var definition))
                expected = definition.GetProperty("configSha256").GetString();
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
