using System.Text.Json;
using System.Text.Json.Nodes;

namespace TrainzLab.Engine;

internal sealed record MessagePopupIcon98(string Name, JsonObject Identity, string Image)
{
    internal string BrowserKey => BrowserKeyFor(Identity["kuid"]!.GetValue<string>(), Identity["version"]!.GetValue<int>());

    internal static string BrowserKeyFor(string kuid, int version) => version == 0 || version == 127 && kuid.StartsWith('-')
        ? $"<kuid:{kuid}>"
        : $"<kuid2:{kuid}:{version}>";

    internal static MessagePopupIcon98[] Load(string assetsRoot)
    {
        string file = Path.Combine(assetsRoot, "ui", "profile-rules", "message-popup-icons.json");
        if (!File.Exists(file)) return [];
        using var catalog = JsonDocument.Parse(File.ReadAllBytes(file));
        return catalog.RootElement.EnumerateArray().Select(row => new MessagePopupIcon98(
            row.GetProperty("name").GetString()!, JsonNode.Parse(row.GetProperty("identity").GetRawText())!.AsObject(),
            "profile-rules/" + row.GetProperty("image").GetString())).ToArray();
    }
}
