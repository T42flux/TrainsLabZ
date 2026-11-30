using System.Text.Json;
using TrainzLab.Engine;

namespace TrainzLab.Assets;

public sealed partial class SceneAssets
{
    internal HighlandProceduralTrackPlan98? HighlandProceduralTrack98 { get; init; }
}

public static partial class AssetLoader
{
    private static HighlandProceduralTrackPlan98? LoadHighlandProceduralTrack98(string mapDirectory, JsonElement map,
        Dictionary<string, SplineAssetInfo> splines)
    {
        if (!map.TryGetProperty("externalHighlandProceduralTrack98", out var declaration)) return null;
        if (map.GetProperty("sourceRoute").GetProperty("kuid").GetString() != HighlandSplineRenderSpans98.RouteKuid ||
            map.GetProperty("splineIdentityModel").GetString() != "record-prefix")
            throw new InvalidDataException("The original Highland procedural track belongs to another route.");
        var plan = HighlandProceduralTrackPlan98.Load(mapDirectory, declaration);
        if (!splines.TryAdd(HighlandProceduralTrackPlan98.Wire, new SplineAssetInfo
            {
                Kuid = HighlandProceduralTrackPlan98.Wire, Username = plan.SourceName, Class = "rail", Spline = true,
                SegmentLengthM = plan.BodyPeriod, IsTrack97f11 = true, Meshes = []
            })) throw new InvalidDataException("A different shape owns the original Highland procedural track style.");
        return plan;
    }
}
