#if TRAINZLAB_SURVEYOR_90S1
using System.Text.Json;
using System.Text.Json.Nodes;

namespace TrainzLab.Engine.Surveyor.EditorIntegration;

public sealed partial class SurveyorAuthoring93
{
    private static void ValidateObjectiveProperties98(JsonElement original,JsonElement changed)
    {
        var before = SurveyorSetHtmlPages98.Parse(original);
        var after = SurveyorSetHtmlPages98.Parse(changed);
        if (before.ContainsKey(ObjectiveRules98.NewId))
            ValidateOptionalHtmlAsset98(before,after,ObjectiveRules98.IconField);
        ValidatePropertyShape(JsonSerializer.SerializeToElement(before),JsonSerializer.SerializeToElement(after));
        if (!JsonNode.DeepEquals(before["scenariobehavior.stateflags"],after["scenariobehavior.stateflags"]))
            throw new InvalidDataException("Objective state changed during editing.");
    }

    internal void SetObjective98(string sourceKey,JsonObject edited)
    {
        Permit(SurveyorScope93.Session);
        var graph = RequireRuleAdmission93();
        var node = graph.Nodes.Single(row => row.SourceKey == sourceKey);
        if (SurveyorRuleStructure93.DescribeTemplate98(graph,node).GetProperty("resolvedScriptAsset").GetString()
            is not (ObjectiveRules98.NewAsset or ObjectiveRules98.RemoveAsset))
            throw new InvalidOperationException("Select an editable objective rule.");
        var rules = _document.Rules.ToArray();
        var rule = rules[node.RuntimeIndex];
        var instance = JsonSerializer.SerializeToElement(edited);
        ValidateObjectiveProperties98(rule.Instance,instance);
        rules[node.RuntimeIndex] = rule with { Instance = instance };
        Commit(_document with { Rules = rules },"Edit objective");
    }
}
#endif
