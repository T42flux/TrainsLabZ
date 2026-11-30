#if TRAINZLAB_SURVEYOR_90S1
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace TrainzLab.Engine.Surveyor.EditorIntegration;

internal sealed class SurveyorSetHtmlPages98(JsonElement source)
{
    internal const string Selection = "radiobuttongrouphandler.currentselection";
    internal const string Items = "checklistgrouphandler.items";
    internal const string Handlers = "checklistgrouphandler.subhandlers";
    internal const string BoolValue = "genericboolhandler.boolvalue";
    internal const string StringList = "genericstringhandler.stringlist";
    internal const string EnumIndex = "enumeratedpropertyhandler.itemindex";
    internal const string EnumItems = "enumeratedpropertyhandler.itemslist";
    internal const string PageName = "htmlpagelistitem.pagename";
    internal const string HtmlAsset = "htmlpagelistitem.htmlasset";

    internal static readonly string[] Groups =
        ["pageoperation/item/", "setpage/item/", "browserparam/item/", "pageflags/item/", "msgboxhtml/item/", "msgboxtext/item/"];

    private readonly JsonObject _data = Parse(source);
    internal int Selected => _data[Selection]![0]!.GetValue<int>();
    internal JsonObject Group(int index) => (_data[Handlers]?[Groups[index]] ?? _data[Groups[index]])!.AsObject();

    internal void Select(int index)
    {
        _data[Selection] = new JsonArray(index);
        var choices = _data[Items]!.AsObject();
        for (int item = 0; item < Groups.Length; item++)
        {
            string slot = item.ToString(CultureInfo.InvariantCulture);
            string value = choices[slot]!.GetValue<string>();
            choices[slot] = (item == index ? "1" : "0") + value[1..];
        }
    }

    internal JsonElement Save()
    {
        // CheckListGroupHandler reads the explicit children last and writes both copies.
        foreach (string key in Groups)
            if (_data[Handlers]?[key] is { } explicitGroup)
                _data[key] = explicitGroup.DeepClone();
        return JsonSerializer.SerializeToElement(_data);
    }

    internal static JsonObject Parse(JsonElement element) => JsonNode.Parse(element.GetRawText())!.AsObject();
}

public sealed partial class SurveyorAuthoring93
{
    internal void SetHtmlPages98(string sourceKey, SurveyorSetHtmlPages98 edit)
    {
        Permit(SurveyorScope93.Session);
        var graph = RequireRuleAdmission93();
        var node = graph.Nodes.Single(row => row.SourceKey == sourceKey);
        if (SurveyorRuleStructure93.DescribeTemplate98(graph, node).GetProperty("resolvedScriptAsset").GetString() != "-18:1244:0")
            throw new InvalidOperationException("Select the Set HTML Pages rule.");
        var rules = _document.Rules.ToArray();
        var rule = rules[node.RuntimeIndex];
        var result = edit.Save();
        ValidateSetHtmlPages98(rule.Instance, result);
        rules[node.RuntimeIndex] = rule with { Instance = result };
        Commit(_document with { Rules = rules }, "Edit Set HTML Pages");
    }

    private static void ValidateSetHtmlPages98(JsonElement original, JsonElement changed)
    {
        var before = SurveyorSetHtmlPages98.Parse(original);
        var after = SurveyorSetHtmlPages98.Parse(changed);
        foreach (string key in SurveyorSetHtmlPages98.Groups.Skip(4))
        {
            ValidateOptionalHtmlAsset98(before[key]?.AsObject(), after[key]?.AsObject());
            ValidateOptionalHtmlAsset98(before[SurveyorSetHtmlPages98.Handlers]?[key]?.AsObject(),
                after[SurveyorSetHtmlPages98.Handlers]?[key]?.AsObject());
        }
        ValidatePropertyShape(JsonSerializer.SerializeToElement(before), JsonSerializer.SerializeToElement(after));
    }

    private static void ValidateOptionalHtmlAsset98(JsonObject? before, JsonObject? after,
        string key = SurveyorSetHtmlPages98.HtmlAsset)
    {
        if (after?[key] is { } asset && !JsonNode.DeepEquals(before?[key], asset))
        {
            if (asset is not JsonObject item || item.Count != 2 ||
                item["kuid"] is not JsonValue kuidValue || !kuidValue.TryGetValue<string>(out var kuid) ||
                kuid.Split(':') is not [var user, var content] ||
                !int.TryParse(user, NumberStyles.Integer, CultureInfo.InvariantCulture, out _) ||
                !uint.TryParse(content, NumberStyles.None, CultureInfo.InvariantCulture, out _) ||
                item["version"] is not JsonValue version || !version.TryGetValue<int>(out int revision) || revision is < 0 or > 127)
                throw new InvalidDataException("Choose an installed HTML asset identity.");
        }
        before?.Remove(key);
        after?.Remove(key);
    }
}
#endif
