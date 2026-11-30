using TrainzLab.Assets;

namespace TrainzLab.Engine;

/// <summary>Old primary-route saves keep the object topology they actually
/// captured. Loading one does not silently activate a newly imported scenario.</summary>
public static class LegacyAuthoredProfilePolicy
{
    public static bool UseAuthoredProfileObjects(SceneAssets assets,SnapshotNativeContinuation? restored)
    {
        ArgumentNullException.ThrowIfNull(assets);
        if(restored is null)return true;
        var expected=assets.AuthoredObjects.Select(item=>item.RouteObjectId).ToHashSet(StringComparer.Ordinal);
        var actual=restored.World.ObjectIdentities.Keys.Where(key=>key.StartsWith("profile:",StringComparison.Ordinal)).ToHashSet(StringComparer.Ordinal);
        if(expected.SetEquals(actual))return true;
        if(actual.Count==0&&expected.Count>0&&assets.AuthoredSession?.UsesRouteExport==true)return false;
        throw new InvalidDataException("Saved authored profile objects differ from the selected source profile; partial or foreign topology cannot be migrated.");
    }
}
