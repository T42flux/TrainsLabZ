using TrainzLab.Assets;

namespace TrainzLab.Engine;

/// <summary>The same original source definitions used by population5, read from
/// immutable selected assets during detached restore. A not-yet-composed TrainSim
/// cannot supply its eventual registry-version/geometry owners.</summary>
internal static class DetachedTriggerSourceKeys25
{
    internal static string[] Resolve(SceneAssets assets,string name,IEnumerable<string> exportedKeys)
    {
        var keys=exportedKeys.ToList();
        keys.AddRange(assets.AuthoredObjects.Where(o=>o.Kind=="trigger"&&o.Kuid=="-1:6132"&&o.Name==name)
            .Select(o=>o.RouteObjectId));
        var route=assets.AuthoredRoute??throw new InvalidDataException("Detached Trigger source has no original authored route.");
        string directory=Path.Combine(assets.AssetsDir,"maps",assets.MapId);
        keys.AddRange(NativeMissingMapTriggers118.Load(directory,route,assets.NativeRemainingPlan93?.Scenery)
            .Where(row=>row.Name==name).Select(row=>row.Object.Id));
        return keys.Distinct(StringComparer.Ordinal).ToArray();
    }
}
