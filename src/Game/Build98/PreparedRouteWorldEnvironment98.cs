using System.Text.Json;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

internal sealed record PreparedRouteWorldEnvironment98(double Latitude, float[][] Keys)
{
    internal const string Kind = "worldEnvironment";
    internal const string Schema = "trainzlab-route-world-environment/1";

    internal static PreparedRouteWorldEnvironment98? Read(SceneAssets assets)
    {
        var declaration = RouteCatalogues98.Find(assets.MapId);
        if (declaration is null || !declaration.Catalogues.TryGetValue(Kind, out var entry)) return null;
        if (declaration.AssetsDir != Path.GetFullPath(assets.AssetsDir))
            throw new InvalidDataException("The world environment declaration belongs to another asset view.");

        string path = Path.Combine(assets.AssetsDir, "maps", assets.MapId, entry.File);
        using var input = JsonDocument.Parse(PreparedLocalVehicleStore98.Read(path, 64 * 1024, entry.Sha256));
        var root = input.RootElement;
        double latitude = root.GetProperty("latitude").GetDouble();
        if (root.GetProperty("schema").GetString() != Schema || root.GetProperty("map").GetString() != assets.MapId ||
            !double.IsFinite(latitude) || latitude is < -90 or > 90)
            throw new InvalidDataException("The prepared world environment has a different map or invalid latitude.");
        var keys = root.GetProperty("lightingKeyWords").EnumerateArray().Take(SurveyorLighting97f11.MaxKeys + 1)
            .Select(key => key.EnumerateArray().Take(SurveyorLighting97f11.Trs22RowSize + 1)
                .Select(word => BitConverter.UInt32BitsToSingle(word.GetUInt32())).ToArray()).ToArray();
        if (!SurveyorLighting97f11.Valid(keys))
            throw new InvalidDataException("The prepared world environment has invalid authored lighting keys.");
        return new(latitude, keys);
    }
}
