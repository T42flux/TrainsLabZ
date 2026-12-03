using System.Text.Json;
using TrainzLab.Engine;

namespace TrainzLab.Assets;

internal sealed record ExternalRouteSeasonSelector98(byte? Output, bool AboveSnowLine, float? Start, float? End,
    ExternalRouteSeasonSelector98? True, ExternalRouteSeasonSelector98? False)
{
    internal static ExternalRouteSeasonSelector98 Read(JsonElement row)
    {
        if (row.ValueKind != JsonValueKind.Object) throw new InvalidDataException("Missing authored spline season selector.");
        int fields = row.EnumerateObject().Count();
        if (fields == 1 && row.TryGetProperty("output-season", out var output) && output.GetArrayLength() == 1)
            return new(output[0].GetByte(), false, null, null, null, null);
        bool above = row.TryGetProperty("above-snow-line", out var snow);
        bool hasRange = row.TryGetProperty("season-range", out var range);
        if (above == hasRange || fields != 3 || (above && (snow.GetArrayLength() != 1 || snow[0].GetInt32() != 1)) ||
            (hasRange && range.GetArrayLength() != 2))
            throw new InvalidDataException("Unsupported authored spline season condition.");
        float? start = hasRange ? range[0].GetSingle() : null, end = hasRange ? range[1].GetSingle() : null;
        if (start is float a && (!float.IsFinite(a) || a < 0f || a > 1f) ||
            end is float b && (!float.IsFinite(b) || b < 0f || b > 1f))
            throw new InvalidDataException("Invalid authored spline season range.");
        return new(null, above, start, end, Read(row.GetProperty("branch-true")), Read(row.GetProperty("branch-false")));
    }

    internal byte Select(float phase, bool aboveSnowLine)
    {
        var node = this;
        while (node.Output is null)
        {
            float start = node.Start.GetValueOrDefault(), end = node.End.GetValueOrDefault();
            bool inRange = start <= end ? start <= phase && phase <= end : start <= phase || phase <= end;
            bool yes = node.AboveSnowLine ? aboveSnowLine : inRange;
            node = yes ? node.True! : node.False!;
        }
        return node.Output.Value;
    }
}

internal sealed record ExternalRouteSplineClimate98(float? TimeOfYear, float OriginAltitude, float SnowLine,
    IReadOnlyDictionary<string, ExternalRouteSeasonSelector98> Selectors)
{
    internal byte Select(ExternalSplineLodAsset98 asset, float height)
        => Selectors[asset.WireKuid].Select(TimeOfYear ?? throw new InvalidOperationException(
            "Northbay's original route-only season phase is required before spline drawing."), height + OriginAltitude >= SnowLine);
}

internal sealed record ExternalRouteSplineLods98(IReadOnlyDictionary<string, ExternalSplineLodAsset98> Styles,
    ExternalRouteSplineClimate98? Climate)
{
    internal static ExternalRouteSplineLods98? IncludeLocalDistanceLods98(ExternalRouteSplineLods98? route,
        IEnumerable<SplineAssetInfo> installed)
    {
        var local = installed.Select(asset => asset.LocalDistanceLod98).OfType<ExternalSplineLodAsset98>().ToArray();
        if (local.Length == 0) return route;
        var styles = route is null ? new Dictionary<string, ExternalSplineLodAsset98>(StringComparer.Ordinal) :
            new Dictionary<string, ExternalSplineLodAsset98>(route.Styles, StringComparer.Ordinal);
        foreach (var asset in local) styles.Add(asset.WireKuid, asset);
        return new(styles, route?.Climate);
    }
}

public sealed partial class SceneAssets
{
    internal ExternalRouteSplineLods98? ExternalSplineLod98 { get; init; }

    internal bool HasSplineGeometry98(SplineAssetInfo asset) =>
        asset.ChunkyTrack is not null || asset.Meshes.Count != 0 ||
        ExternalSplineLod98?.Styles.ContainsKey(asset.Kuid) == true;

    internal SourceBridgeSpecifications.ExternalBridgeConstruction98? RouteBridgeConstruction98(string key) =>
        SourceBridgeSpecifications?.Specifications.GetValueOrDefault(key)?.Construction98;
}

public static partial class AssetLoader
{
    private static ExternalRouteSplineLods98? LoadExternalRouteSplineLod98(string mapDirectory, JsonElement map,
        Dictionary<string, SplineAssetInfo> existing)
    {
        if (!map.TryGetProperty("externalSplineLod98", out var declaration)) return null;
        var sourceRoute = map.GetProperty("sourceRoute");
        string? route = sourceRoute.ValueKind == JsonValueKind.Object ? sourceRoute.GetProperty("kuid").GetString() : sourceRoute.GetString();
        if (route != "44700:829045:1") throw new InvalidDataException("External spline LOD is scoped to Northbay County TS10.");
        string track = UserSessionSourceCoordinator93.HashFile(Path.Combine(mapDirectory, "authored_route.trk"), 64 * 1024 * 1024);
        string path = Path.Combine(mapDirectory, "external-spline-lod");
        UserSessionRegistry93.NoLinks(Path.Combine(path, "receipt.json"));
        string digest = declaration.GetProperty("receiptSha256").GetString() ?? throw new InvalidDataException("Missing external LOD digest.");
        var authored = LoadExternalSplineLod98(path, route, track, digest);
        if (!authored.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(new[] {"77573:38367:1", "63290:38022:0", "63290:38023:0"}))
            throw new InvalidDataException("External spline LOD requires the exact three Northbay source styles.");
        var ambient = declaration.GetProperty("climate");
        float altitude = ambient.GetProperty("originAltitude").GetSingle();
        bool preparation = map.TryGetProperty("routePreparationOnly98", out var privateMap) && privateMap.ValueKind == JsonValueKind.True;
        float? time;
        float snowLine;
        if (preparation && !ambient.TryGetProperty("timeOfYear", out _))
        {
            const string config = "305de46e36df795a84a8fb26c6750b610bca0a1e618a731cf8438a5428387972";
            string original = Path.Combine(mapDirectory, "native-source", "route", "config.chump");
            if (altitude != 0f || UserSessionSourceCoordinator93.HashFile(original, 1024 * 1024) != config ||
                ambient.EnumerateObject().Count() != 1)
                throw new InvalidDataException("The private Northbay seasonal inputs differ from the original map config.");
            time = null;
            snowLine = NativeWorldSettings.DefaultSnowLine97f11;
        }
        else
        {
            time = ambient.GetProperty("timeOfYear").GetSingle();
            snowLine = ambient.GetProperty("snowLine").GetSingle();
        }
        if (time is float phase && (!float.IsFinite(phase) || phase < 0f || phase > 1f) ||
            !float.IsFinite(altitude) || !float.IsFinite(snowLine))
            throw new InvalidDataException("Invalid source route seasonal environment.");

        var styles = new Dictionary<string, ExternalSplineLodAsset98>(StringComparer.Ordinal);
        var seasons = new Dictionary<string, ExternalRouteSeasonSelector98>(StringComparer.Ordinal);
        foreach (var asset in authored.Values)
        {
            string[] parts = asset.WireKuid.Split(':');
            int author = int.Parse(parts[0], System.Globalization.CultureInfo.InvariantCulture);
            int revision = int.Parse(parts[2], System.Globalization.CultureInfo.InvariantCulture);
            string wire = $"{(author & 0x1ffffff) | (revision << 25)}:{parts[1]}";
            bool bridge = asset.AttachedSplines.ValueKind == JsonValueKind.Object;
            if (bridge != (asset.WireKuid == "63290:38022:0")) throw new InvalidDataException("Authored trestle attachment owner differs.");
            if (asset.SourceTrack.EnumerateObject().Any(prop => prop.Name is not
                ("mesh-length" or "track-lod-tree" or "adjust-height-to-ground-offset" or "adjust-height-to-ground-threshold")))
                throw new InvalidDataException("External spline has an unsupported source vertex projection.");
            if (bridge)
            {
                var lane = asset.AttachedSplines.GetProperty("0");
                var child = lane.GetProperty("spline-kuid");
                if (asset.AttachedSplines.EnumerateObject().Count() != 1 || child.GetProperty("kuid").GetString() != "63290:38023" ||
                    child.GetProperty("version").GetInt32() != 0 || lane.GetProperty("visual-only")[0].GetInt32() != 0 ||
                    lane.GetProperty("use-same-direction")[0].GetInt32() != 1 || lane.GetProperty("lateral-offset")[0].GetSingle() != 0f)
                    throw new InvalidDataException("Native trestle's authored carried-track contract differs.");
            }
            if (!existing.TryAdd(wire, new SplineAssetInfo { Kuid = wire, Username = asset.Name,
                Class = bridge ? "bridge" : "rail", Spline = !bridge, SegmentLengthM = asset.ModuleLength,
                Meshes = new(), CarriedClass97f11 = bridge ? "rail" : null, IsTrack97f11 = true }))
                throw new InvalidDataException("External LOD would replace an existing spline wire.");
            styles.Add(wire, asset);
            seasons.Add(asset.WireKuid, ExternalRouteSeasonSelector98.Read(asset.SeasonSelector));
        }
        return new(styles, new(time, altitude, snowLine, seasons));
    }
}
