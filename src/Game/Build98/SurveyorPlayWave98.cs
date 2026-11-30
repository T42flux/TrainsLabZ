#if TRAINZLAB_SURVEYOR_90S1
using System.Text.Json;
using System.Text.Json.Nodes;

namespace TrainzLab.Engine.Surveyor.EditorIntegration;

public sealed partial class SurveyorAuthoring93
{
    internal void SetPlayWave98(string sourceKey, JsonElement edited)
    {
        Permit(SurveyorScope93.Session);
        var graph = RequireRuleAdmission93();
        var node = graph.Nodes.Single(row => row.SourceKey == sourceKey);
        if (SurveyorRuleStructure93.DescribeTemplate98(graph, node).GetProperty("resolvedScriptAsset").GetString() != "-3:10157:0")
            throw new InvalidOperationException("Select the Play Sound rule.");
        var rules = _document.Rules.ToArray();
        var rule = rules[node.RuntimeIndex];
        ValidatePlayWave98(rule.Instance, edited);
        rules[node.RuntimeIndex] = rule with { Instance = edited };
        Commit(_document with { Rules = rules }, "Edit Play Sound");
    }

    private static void ValidatePlayWave98(JsonElement original, JsonElement changed)
    {
        var before = SurveyorSetHtmlPages98.Parse(original);
        var after = SurveyorSetHtmlPages98.Parse(changed);
        var originalFlag = before[PlayWaveRule98.Sleep];
        bool originalHasAsset = before[PlayWaveRule98.Asset] is not null;
        if (after[PlayWaveRule98.Asset] is not null)
        {
            if (after[PlayWaveRule98.Wave] is not JsonValue wave || !wave.TryGetValue<string>(out _) ||
                !JsonNode.DeepEquals(after[PlayWaveRule98.Sleep], originalFlag ?? new JsonArray(1)))
                throw new InvalidDataException("Invalid Play Sound filename or compatibility flag.");
        }
        else if (originalHasAsset || after[PlayWaveRule98.Wave] is not null || after[PlayWaveRule98.Sleep] is not null)
            throw new InvalidDataException("A saved Play Sound selection requires its source asset.");
        ValidateOptionalHtmlAsset98(before, after, PlayWaveRule98.Asset);
        before.Remove(PlayWaveRule98.Wave);
        before.Remove(PlayWaveRule98.Sleep);
        after.Remove(PlayWaveRule98.Wave);
        after.Remove(PlayWaveRule98.Sleep);
        ValidatePropertyShape(JsonSerializer.SerializeToElement(before), JsonSerializer.SerializeToElement(after));
    }
}
#endif
