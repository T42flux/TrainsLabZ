#if TRAINZLAB_SURVEYOR_90S1
using System.Globalization;
using System.Text.Json;
using TrainzLab.Engine;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Assets;

public sealed partial class SceneAssets
{
    internal IReadOnlyDictionary<uint, PreparedRouteScenerySmoke98> RouteScenerySmoke98 { get; init; } =
        new Dictionary<uint, PreparedRouteScenerySmoke98>();
}

internal sealed record PreparedRouteScenerySmoke98(
    uint Tag, int PlacementIndex, PlacedSceneryPfxCatalog27.Resource Resource)
{
    internal const string RouteMember = "route/mapfile.obs";

    internal bool Matches(uint tag, SurveyorNativeKuid asset) => Tag == tag && Resource.Key == asset;

    internal static PlacedSceneryPfxCatalog27.Resource ReadModel(string wire, JsonElement model)
    {
        var words = wire.Split(':');
        if (words.Length != 3 ||
            !int.TryParse(words[0], NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int user) ||
            !uint.TryParse(words[1], NumberStyles.None, CultureInfo.InvariantCulture, out uint content) ||
            !uint.TryParse(words[2], NumberStyles.None, CultureInfo.InvariantCulture, out uint version) ||
            user is < -0x01000000 or > 0x00ffffff || version > 127)
            throw new InvalidDataException("Invalid original wire KUID for prepared route smoke.");
        var asset = new SurveyorNativeKuid(content, (unchecked((uint)user) & 0x01ffffffu) | (version << 25));
        if (asset.IsNullResource97f11 || asset.ToString() != wire)
            throw new InvalidDataException("Noncanonical original wire KUID for prepared route smoke.");
        return ClassicSourceGroundTextures98.RawScenerySmoke98.ReadInstalled(model, asset)
            ?? throw new InvalidDataException("Missing prepared route smoke descriptor.");
    }
}
#endif
