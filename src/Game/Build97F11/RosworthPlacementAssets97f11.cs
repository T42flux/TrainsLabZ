using System.Runtime.CompilerServices;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

// Preparation is tied to this particular loaded SceneAssets instance. The
// world still admits each car and driver at the original setup checkpoint.
internal sealed record RosworthPlacementAssets97f11(IReadOnlyList<QuickDriveSavedConsist> Consists,
    IReadOnlyDictionary<string, QuickDriveVehicleTemplate> Models,
    NativeUserConsistDefinition89.ExactModelCatalog97f11 Identity)
{
    private static readonly ConditionalWeakTable<SceneAssets, RosworthPlacementAssets97f11> OnScene = new();

    internal static RosworthPlacementAssets97f11? TryGet(SceneAssets assets)
        => OnScene.TryGetValue(assets, out var result) ? result : null;

    internal static RosworthPlacementAssets97f11? Prepare(SceneAssets assets)
    {
        if (assets.MapId != NativeRouteContent111.Rosworth || assets.RouteQuickDrive115 is null ||
            !PreparedGeometry97f11.IsImmutableDriver(assets)) return null;

        // Failure remains owned by the standard placement path. Preloading
        // cannot reject a route which the existing load would be able to open.
        try
        {
            using var timing = new LoadTiming("Rosworth placement assets");
            string directory = Path.Combine(assets.AssetsDir, "catalog");
            string modelPath = Path.Combine(directory, "quickdrive_vehicle_templates.json");
            byte[] models = File.ReadAllBytes(modelPath);
            using var parsed = System.Text.Json.JsonDocument.Parse(models);
            var prepared = new RosworthPlacementAssets97f11(
                QuickDriveConsistCatalog.Load(Path.Combine(directory, "quickdrive_consists.json")),
                QuickDriveVehicleTemplates.LoadPrepared98(assets, parsed.RootElement),
                new NativeUserConsistDefinition89.ExactModelCatalog97f11(models, parsed.RootElement));
            OnScene.Add(assets, prepared);
            return prepared;
        }
        catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException or
            System.Text.Json.JsonException)
        {
            Console.WriteLine("loading: Rosworth placement preparation deferred: " + error.Message);
            return null;
        }
    }
}
