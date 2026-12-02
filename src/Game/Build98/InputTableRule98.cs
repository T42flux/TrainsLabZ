using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace TrainzLab.Engine;

internal static class InputTableRule98
{
    internal const string Asset = "131986:1012:0", LegacyAsset = "131986:1012", Class = "WorkTable", Library = "library";

    internal static bool IsRevision(string? asset) =>
        asset is not null && asset.StartsWith(LegacyAsset + ":", StringComparison.Ordinal) &&
        int.TryParse(asset.AsSpan(LegacyAsset.Length + 1), NumberStyles.None, CultureInfo.InvariantCulture, out int version) &&
        version is >= 0 and < 127 && asset == LegacyAsset + ":" + version.ToString(CultureInfo.InvariantCulture);

    internal static JsonElement Fresh() => JsonSerializer.SerializeToElement(new JsonObject
    {
        ["scenariobehavior.stateflags"] = new JsonArray(1), [Library] = new JsonObject()
    });
}
