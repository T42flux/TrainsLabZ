using System.Text.Json;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

/// <summary>build97-fix10: the 97-fix9 original LOD found no cars (LodVehicles97f9 = 0) because QuickDrive / runtime
/// consists carry no TraincarKuid. A car is now also recognised by its first source part mesh: the catalogue's
/// vehicle_visibility.json lists every LM vehicle's geometry parts with their mesh ids (NSWGR NOD -1:100828: ordinal 0 =
/// mesh 914), which are unique per asset.</summary>
public sealed partial class Scene
{
    private Dictionary<int, string>? _lodKuidByMesh97f10;

    private string? LodKuidByMesh97f10(ConsistVehicleData vehicle)
    {
        if (vehicle.Parts.Count == 0) return null;
        _lodKuidByMesh97f10 ??= ReadLodMeshKeys97f10();
        return _lodKuidByMesh97f10.TryGetValue(vehicle.Parts[0].MeshId, out var kuid) ? kuid : null;
    }

    private Dictionary<int, string> ReadLodMeshKeys97f10()
    {
        var map = new Dictionary<int, string>();
        try
        {
            var lodKeys = (_lodDefinitions ??= LoadLodDefinitions()).Keys.ToHashSet(StringComparer.Ordinal);
            string file = Path.Combine(Assets.AssetsDir, "catalog", "vehicle_visibility.json");
            if (!File.Exists(file)) file = Path.Combine(Assets.AssetsDir, "local", "catalog", "vehicle_visibility.json");
            if (!File.Exists(file)) return map;
            using var doc = JsonDocument.Parse(File.ReadAllBytes(file));
            foreach (var vehicle in doc.RootElement.GetProperty("vehicles").EnumerateArray())
            {
                string? kuid = vehicle.GetProperty("kuid").GetString();
                if (kuid is null || !lodKeys.Contains(kuid) || !vehicle.TryGetProperty("geometryParts", out var parts)) continue;
                foreach (var part in parts.EnumerateArray())
                    if (part.GetProperty("ordinal").GetInt32() == 0) { map.TryAdd(part.GetProperty("meshId").GetInt32(), kuid); break; }
            }
        }
        catch (Exception e) when (e is IOException or JsonException or InvalidOperationException or KeyNotFoundException or FormatException)
        {
            DebugLog.Add(DebugSeverity.Warning, "vehicle-lod", "LOD mesh keys unavailable: " + e.Message);
        }
        DebugLog.Add(DebugSeverity.Info, "vehicle-lod", "LOD vehicles by first mesh: " + string.Join(", ", map.Select(p => p.Key + "=" + p.Value)));
        return map;
    }
}
public sealed partial class Scene
{
    /// <summary>build97-fix10 diagnostics: the largest LOD value of the last frame and its inputs.</summary>
    public float LodDebugValue97f10, LodDebugDepth97f10, LodDebugScale97f10, LodDebugRadius97f10;
}
