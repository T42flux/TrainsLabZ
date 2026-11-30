#if TRAINZLAB_SURVEYOR_90S1
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using static TrainzLab.Engine.Surveyor.EditorIntegration.SurveyorSetHtmlPages98;

namespace TrainzLab.Engine.Surveyor.EditorIntegration;

internal sealed class SurveyorDisplayHtmlPages98(JsonElement source)
{
    internal const string List = "pagelist/";
    internal const string Rows = "genericlisthandler.listitems";
    internal const string Counter = "htmlpagelisthandler.prefixcounter";
    internal const string Button = "hiddenbutton/";
    internal const string Parameters = "paramcheck/";
    internal const string ItemPrefix = "configassethandler.configprefix";
    internal const string ItemAsset = "configassethandler.assetkuid";

    private readonly JsonObject _data = Parse(source);
    internal JsonObject Pages => _data[List]![Rows]!.AsObject();
    internal JsonObject Options => _data[Parameters]![Items]!.AsObject();
    internal JsonObject HiddenButton => _data[Button]!.AsObject();

    internal void Add(JsonObject identity, string pageName = "index")
    {
        var list = _data[List]!;
        int counter = list[Counter]![0]!.GetValue<int>();
        int next = checked(counter + 1);
        Pages.Add(counter.ToString(CultureInfo.InvariantCulture), NewPage(identity, pageName));
        list[Counter] = new JsonArray(next);
    }

    internal static JsonObject NewPage(JsonObject identity, string pageName) => new()
    {
        [ItemPrefix] = "page-item",
        [ItemAsset] = new JsonObject { ["kuid"] = "-18:1234", ["version"] = 127 },
        [PageName] = pageName,
        [HtmlAsset] = identity.DeepClone()
    };

    internal JsonElement Save()
    {
        var list = _data[List]!.AsObject();
        foreach (string key in list.Select(pair => pair.Key).Where(key => key.StartsWith(List, StringComparison.Ordinal)).ToArray())
            list.Remove(key);
        foreach (var page in Pages)
            list[List + page.Key] = page.Value!.DeepClone();
        return JsonSerializer.SerializeToElement(_data);
    }
}

public sealed partial class SurveyorAuthoring93
{
    internal void SetDisplayHtmlPages98(string sourceKey, SurveyorDisplayHtmlPages98 edit)
    {
        Permit(SurveyorScope93.Session);
        var graph = RequireRuleAdmission93();
        var node = graph.Nodes.Single(row => row.SourceKey == sourceKey);
        if (SurveyorRuleStructure93.DescribeTemplate98(graph, node).GetProperty("resolvedScriptAsset").GetString() != "-18:1234:0")
            throw new InvalidOperationException("Select the Display HTML Pages rule.");
        var rules = _document.Rules.ToArray();
        var rule = rules[node.RuntimeIndex];
        var result = edit.Save();
        ValidateDisplayHtmlPages98(rule.Instance, result);
        rules[node.RuntimeIndex] = rule with { Instance = result };
        Commit(_document with { Rules = rules }, "Edit Display HTML Pages");
    }

    private static void ValidateDisplayHtmlPages98(JsonElement original, JsonElement changed)
    {
        if (original.GetRawText() == changed.GetRawText()) return;
        var before = Parse(original);
        var after = Parse(changed);
        ValidateOptionalHtmlAsset98(before[SurveyorDisplayHtmlPages98.Button]?.AsObject(), after[SurveyorDisplayHtmlPages98.Button]?.AsObject());
        CompareRows(before[SurveyorDisplayHtmlPages98.List]!.AsObject(), after[SurveyorDisplayHtmlPages98.List]!.AsObject());
        ValidatePropertyShape(JsonSerializer.SerializeToElement(before), JsonSerializer.SerializeToElement(after));

        static void CompareRows(JsonObject beforeList, JsonObject afterList)
        {
            var originals = beforeList[SurveyorDisplayHtmlPages98.Rows]!.AsObject();
            var pages = afterList[SurveyorDisplayHtmlPages98.Rows]!.AsObject();
            int originalCounter = beforeList[SurveyorDisplayHtmlPages98.Counter]![0]!.GetValue<int>();
            int counter = afterList[SurveyorDisplayHtmlPages98.Counter]![0]!.GetValue<int>();
            if (counter < originalCounter)
                throw new InvalidDataException("The HTML page counter cannot be reused.");

            foreach (var page in pages)
            {
                if (!int.TryParse(page.Key, NumberStyles.None, CultureInfo.InvariantCulture, out int id) || id >= counter ||
                    page.Value is not JsonObject item || item[PageName] is not JsonValue pageValue ||
                    !pageValue.TryGetValue<string>(out string? pageName) || pageName is null || pageName.Contains('\0') ||
                    !JsonNode.DeepEquals(item, afterList[SurveyorDisplayHtmlPages98.List + page.Key]))
                    throw new InvalidDataException("The original HTML page row and its mirror disagree.");
                var proposed = item.DeepClone().AsObject();
                if (originals[page.Key] is JsonObject existing)
                {
                    var baseline = existing.DeepClone().AsObject();
                    ValidateOptionalHtmlAsset98(baseline, proposed);
                    ValidatePropertyShape(JsonSerializer.SerializeToElement(baseline), JsonSerializer.SerializeToElement(proposed));
                }
                else
                {
                    if (id < originalCounter || item[HtmlAsset] is not JsonObject identity ||
                        !JsonNode.DeepEquals(item, SurveyorDisplayHtmlPages98.NewPage(identity, pageName)))
                        throw new InvalidDataException("The new HTML page does not use its original list item shape.");
                    ValidateOptionalHtmlAsset98(null, proposed);
                }
            }

            Clear(beforeList);
            Clear(afterList);
        }

        static void Clear(JsonObject list)
        {
            list.Remove(SurveyorDisplayHtmlPages98.Rows);
            list.Remove(SurveyorDisplayHtmlPages98.Counter);
            foreach (string key in list.Select(pair => pair.Key)
                .Where(key => key.StartsWith(SurveyorDisplayHtmlPages98.List, StringComparison.Ordinal)).ToArray())
                list.Remove(key);
        }
    }
}
#endif
