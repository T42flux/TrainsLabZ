using System.Text.Json;
using System.Text.Json.Nodes;

namespace TrainzLab.Engine;

internal static class InputTableRule98
{
    internal const string Asset = "131986:1012:0", LegacyAsset = "131986:1012", Class = "WorkTable", Library = "library";

    internal static JsonElement Fresh() => JsonSerializer.SerializeToElement(new JsonObject
    {
        ["scenariobehavior.stateflags"] = new JsonArray(1), [Library] = new JsonObject()
    });
}
