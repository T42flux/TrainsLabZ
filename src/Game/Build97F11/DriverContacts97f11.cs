using System.Runtime.CompilerServices;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

internal sealed record DriverContacts97f11(NativeAuthoredClassification Classification,
    IReadOnlyList<NativeSpeedboard> Speedboards, NativeSpeedboardPlacementResult SpeedboardPlacements,
    IReadOnlyList<TracksideObject> Junctions)
{
    private static readonly ConditionalWeakTable<SceneAssets, DriverContacts97f11> OnScene = new();

    internal static DriverContacts97f11? TryGet(SceneAssets assets, AuthoredRouteData route)
        => ReferenceEquals(route, assets.AuthoredRoute) && OnScene.TryGetValue(assets, out var prepared)
            ? prepared : null;

    internal static bool Prepare(SceneAssets assets, AuthoredRouteData route)
    {
        if (!PreparedGeometry97f11.IsImmutableDriver(assets) || !ReferenceEquals(route, assets.AuthoredRoute) ||
            assets.MapId != "rosworth-vale-sp2")
            return false;
        using var timing = new LoadTiming("prepared Driver contact data");
        using var names = PreparedGeometry97f11.ShareMapNames(assets);
        var result = new DriverContacts97f11(
            new NativeAuthoredClassification(AuthoredAssetMeshes.Load(Path.Combine(assets.AssetsDir, "maps", assets.MapId))),
            NativeSpeedboards.Load(assets),
            NativeSpeedboardPlacements.Load(assets, route),
            NativeJunctionContactSources83.Load(assets));
        OnScene.Add(assets, result);
        return true;
    }
}
