using System.Text.Json;
using System.Text.Json.Nodes;

namespace TrainzLab.Engine.Surveyor.EditorIntegration;

internal sealed class SurveyorMessagePopup98
{
    internal const string PageAsset = "html-page-asset";
    internal const string PageName = "html-page-name";
    internal const string TextAsset = "html-text-asset";
    internal const string TextName = "html-text-name";
    internal const string IconAsset = "session-icon-asset";
    internal static readonly string[] AssetKeys = [PageAsset, TextAsset, IconAsset];
    internal JsonObject Data { get; }
    internal int Mode
    {
        get => Data["mode"]![0]!.GetValue<int>();
        set => Data["mode"] = new JsonArray(value);
    }

    internal SurveyorMessagePopup98(JsonElement source)
    {
        Data = JsonNode.Parse(source.GetRawText())!.AsObject();
        if (Data["mode"] is JsonArray mode && mode[0]?.GetValue<int>() != -1) return;

        // LoadOldFormatProperties reads the explicit checklist copy and converts it to the fields GetProperties writes.
        var choices = Data["popupchoices/"];
        var handlers = choices?["checklistgrouphandler.subhandlers"];
        var page = handlers?["popupchoices/msgboxasset/item/"];
        var token = handlers?["popupchoices/msgboxtext/item/"];
        if (page?["htmlpagelistitem.htmlasset"] is { } pageAsset) Data[PageAsset] = pageAsset.DeepClone();
        if (token?["htmlpagelistitem.htmlasset"] is { } tokenAsset) Data[TextAsset] = tokenAsset.DeepClone();
        Data[PageName] = page?["htmlpagelistitem.pagename"]?.DeepClone() ?? "";
        Data[TextName] = token?["htmlpagelistitem.pagename"]?.DeepClone() ?? "";
        Mode = handlers is null ? -1 : choices!["radiobuttongrouphandler.currentselection"]?[0]?.GetValue<int>() == 1 ? 2 : 1;
        Data.Remove("popupchoices/");
    }

    internal JsonElement Save() => JsonSerializer.SerializeToElement(Data);

    internal static string NormalizePageName(string value)
    {
        int extension = value.IndexOf(".html", StringComparison.Ordinal);
        return extension >= 0 && extension == value.Length - 5 ? value[..extension] : value;
    }
}

#if TRAINZLAB_SURVEYOR_90S1
public sealed partial class SurveyorAuthoring93
{
    internal void SetMessagePopup98(string sourceKey, SurveyorMessagePopup98 edit, string? customText)
    {
        Permit(SurveyorScope93.Session);
        var graph = RequireRuleAdmission93();
        var node = graph.Nodes.Single(row => row.SourceKey == sourceKey);
        if (SurveyorRuleStructure93.DescribeTemplate98(graph, node).GetProperty("resolvedScriptAsset").GetString() != "-18:1263:0")
            throw new InvalidOperationException("Select the Message Popup rule.");
        var rules = _document.Rules.ToArray();
        var rule = rules[node.RuntimeIndex];
        var result = edit.Save();
        ValidateMessagePopup98(rule.Instance, result);
        rules[node.RuntimeIndex] = rule with { Instance = result };
        Commit(_document with { Rules = rules, MessagePopupText98 = customText }, "Edit Message Popup");
    }

    private static void ValidateMessagePopup98(JsonElement original, JsonElement changed)
    {
        if (original.GetRawText() == changed.GetRawText()) return;
        var before = new SurveyorMessagePopup98(original).Data;
        var after = SurveyorSetHtmlPages98.Parse(changed);
        foreach (string key in SurveyorMessagePopup98.AssetKeys)
            ValidateOptionalHtmlAsset98(before, after, key);
        ValidatePropertyShape(JsonSerializer.SerializeToElement(before), JsonSerializer.SerializeToElement(after));
        if (after["mode"] is not JsonArray mode || mode.Count != 1 || mode[0]!.GetValue<int>() is < -1 or > 2)
            throw new InvalidDataException("Invalid Message Popup mode.");
    }
}
#endif
