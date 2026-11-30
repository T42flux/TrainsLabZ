using System.Text.Json;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

internal static class HighlandCompoundDriver98
{
    internal const string Map = HighlandProfile4Placement98.Map;
    internal const string CommodityFile = "commodity78_route_products-highland-trs22.json";
    internal const string CommoditySha = "827172e6977c7b4c43e3e12f311fffaea1c7a28d509dd6c220e875189925c639";
    internal const string AttachmentFile = "industry-attachments83-highland-trs22.json";
    internal const string AttachmentSha = "54fd3bb93d7c0cb4061a6bebb9dcdf74e9e1509d09501f1a5a56ee3a9c7a6655";
    internal const string SpecialSha = "aaa8bb85604d93c3c2d32b68eb8bb487e814ff5684de182460f32e8e89f78497";
    private const string SourceScenerySha = "2fe65022c5f8a96d67b54715408f6080ccda44d1348fe57765112450adc9d170";
    private const string GraphSha = "da75a5cf02ea2795d8624b99031eb755104ade42e17d076632fd7c4cbe2fde50";

    internal static void ValidateIndustryBank(string mapDirectory, byte[] catalog)
    {
        using var doc = JsonDocument.Parse(PreparedLocalVehicleStore98.Read(Path.Combine(mapDirectory, "manifest.json"), 1024 * 1024));
        var root = doc.RootElement;
        if (root.GetProperty("id").GetString() != Map ||
            root.GetProperty("sourceRoute").GetProperty("kuid").GetString() != "852338:100184:0" ||
            !root.GetProperty("routePreparationOnly98").GetBoolean() ||
            PreparedLocalVehicleStore98.Hash(catalog) != CommoditySha)
            throw new InvalidDataException("Highland industry bank requires the verified private TRS22 map.");
        _ = PreparedLocalVehicleStore98.Read(Path.Combine(mapDirectory, "authored_route.trk"), 2 * 1024 * 1024, GraphSha);
    }

    internal static void ValidateTableBank(SceneAssets assets, byte[] source)
    {
        if (assets.MapId == Map && (assets.AuthoredRoute?.Sha256 != GraphSha || PreparedLocalVehicleStore98.Hash(source) != SpecialSha))
            throw new InvalidDataException("Highland turntable records differ from the original carried track and source actors.");
    }

    internal static HashSet<uint> TurntableOutletKnots(SceneAssets assets, AuthoredRouteData route, JsonElement row)
    {
        var endpoints = new HashSet<uint>();
        foreach (var outlet in row.GetProperty("outlets").EnumerateArray())
        {
            if (assets.MapId == Map)
            {
                uint handle = outlet.GetProperty("handle").GetUInt32();
                if (!route.Links.TryGetValue(handle, out var link))
                    throw new InvalidDataException("Highland turntable outlet has no original link: " + handle);
                endpoints.Add(link.Start);
                endpoints.Add(link.End);
            }
            else
            {
                foreach (var knot in outlet.GetProperty("knots").EnumerateArray())
                    endpoints.Add(knot.GetUInt32());
            }
        }
        return endpoints;
    }

    // The original MapObject3 frame is retained in source_scenery and
    // special_records. It has no compound members or live shape to acquire.
    internal static bool IsDormantTable(SceneAssets assets, JsonElement row, ReadOnlySpan<byte> scenery) =>
        assets.MapId == Map && row.GetProperty("recordId").GetInt32() == 710 &&
        row.GetProperty("recordOffset").GetInt32() == 197036 &&
        row.GetProperty("kuid").GetString() == "-1:100568" && assets.AuthoredRoute?.Sha256 == GraphSha &&
        PreparedLocalVehicleStore98.Hash(scenery) == SourceScenerySha;
}
