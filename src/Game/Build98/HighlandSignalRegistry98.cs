using System.Text.Json;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

internal static class HighlandSignalRegistry98
{
    internal const string File = "default-signal-admission83-highland-trs22.json";
    internal const string Sha = "dd956d9ebf3ac30dcbc7d750c460861470d8595f9b60054c2c342863877df910";
    private const string TrackExport = "862201e763c2481f6deb7d821d69b0ba76c89323accee6e36bc9b1e4a6882017";

    internal static (string File, string Sha256) Source(string directory)
    {
        if (!HighlandTrackTargets98.IsMap(directory)) throw new InvalidDataException("Highland signal route directory differs.");
        using var manifest = JsonDocument.Parse(PreparedLocalVehicleStore98.Read(Path.Combine(directory, "manifest.json"), 128 * 1024));
        var route = manifest.RootElement;
        if (route.GetProperty("id").GetString() != HighlandCompoundDriver98.Map ||
            route.GetProperty("sourceRoute").GetProperty("kuid").GetString() != HighlandSplineRenderSpans98.RouteKuid ||
            !route.GetProperty("routePreparationOnly98").GetBoolean())
            throw new InvalidDataException("Default Highland signals require the exact private route.");
        _ = PreparedLocalVehicleStore98.Read(Path.Combine(directory, "authored_route.trk"), 2 * 1024 * 1024,
            HighlandProfile4Placement98.TrackSha);
        return (File, Sha);
    }

    internal static (int Edge, double T) FittedCoordinate(JsonElement admission, string alias, string trackSha)
    {
        if (trackSha != TrackExport) throw new InvalidDataException("Highland default signal rail export differs.");
        var coordinate = admission.GetProperty("instances").GetProperty(HighlandCompoundDriver98.Map).GetProperty(alias)
            .GetProperty("fittedCoordinate98");
        return (coordinate.GetProperty("edge").GetInt32(), coordinate.GetProperty("t").GetDouble());
    }

    // The legacy alias count is checked through the mesh placements. Highland
    // retains one exact saved OBS identity per physical MOSignal owner.
    internal static int AliasCount(string map, JsonElement source) => map == HighlandCompoundDriver98.Map
        ? 1 : source.GetProperty("placementIndices").GetArrayLength();
}
