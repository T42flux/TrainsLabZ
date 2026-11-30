using System.Text.Json;
using TrainzLab.Engine;

namespace TrainzLab.Assets;

public static partial class AssetLoader
{
    private static (string[] Rail, string[] Other)? ReadHighlandSplineAdmission98(string mapDir, string catalog, JsonElement map)
    {
        const string graph = "da75a5cf02ea2795d8624b99031eb755104ade42e17d076632fd7c4cbe2fde50";
        if (!map.TryGetProperty("sourceRoute", out var source) || source.ValueKind != JsonValueKind.Object ||
            !source.TryGetProperty("kuid", out var kuid) || kuid.GetString() != HighlandSplineRenderSpans98.RouteKuid)
            return null;
        if (UserSessionSourceCoordinator93.HashFile(Path.Combine(mapDir, "authored_route.trk"), 64 * 1024 * 1024) != graph ||
            OriginalSplineSupplementDirectory98(catalog) is not { } supplement)
            throw new InvalidDataException("Highland style admission requires its authored graph and installed spline supplement.");
        string file = Path.Combine(supplement, "spline_assets.json");
        using var doc = JsonDocument.Parse(PreparedLocalVehicleStore98.Read(file, 2 * 1024 * 1024));
        string[] rail = ["-1:1014", "-1:101159", "-1:101213", "-1:101218"], other = ["-12:313"];
        Validate(rail, "bridge");
        Validate(other, "other");
        return (rail, other);

        void Validate(string[] keys, string expected)
        {
            foreach (string key in keys)
                if (!doc.RootElement.TryGetProperty(key, out var style) || style.GetProperty("class").GetString() != expected ||
                    style.GetProperty("meshes").GetArrayLength() == 0)
                    throw new InvalidDataException("Highland lacks its authored spline supplement binding " + key);
        }
    }
}
