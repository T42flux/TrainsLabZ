#if TRAINZLAB_SURVEYOR_90S1
using System.Text.Json;

namespace TrainzLab.Engine.Surveyor.EditorIntegration;

public sealed partial class SurveyorAuthoring93
{
    internal void SetTimedHtml98(string sourceKey, JsonElement edited)
    {
        Permit(SurveyorScope93.Session);
        var graph = RequireRuleAdmission93();
        var node = graph.Nodes.Single(row => row.SourceKey == sourceKey);
        if (SurveyorRuleStructure93.DescribeTemplate98(graph, node).GetProperty("resolvedScriptAsset").GetString() != "61392:2005:13")
            throw new InvalidOperationException("Select the Timed limited display HTML rule.");
        var rules = _document.Rules.ToArray();
        var rule = rules[node.RuntimeIndex];
        ValidateTimedHtml98(rule.Instance, edited);
        rules[node.RuntimeIndex] = rule with { Instance = edited };
        Commit(_document with { Rules = rules }, "Edit Timed limited display HTML");
    }

    private static void ValidateTimedHtml98(JsonElement original, JsonElement changed)
    {
        var source = SurveyorSetHtmlPages98.Parse(original);
        var edited = SurveyorSetHtmlPages98.Parse(changed);
        ValidateOptionalHtmlAsset98(source, edited, "html-kuid");
        ValidatePropertyShape(JsonSerializer.SerializeToElement(source), JsonSerializer.SerializeToElement(edited));
    }
}
#endif
