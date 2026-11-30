#if TRAINZLAB_SURVEYOR_90S1
using System.Text.Json;
using System.Text.Json.Nodes;

namespace TrainzLab.Engine.Surveyor.EditorIntegration;

public sealed partial class SurveyorAuthoring93
{
    internal static string ReadShowVariableLabel98(SurveyorRule93 rule, string? sourceSession) =>
        ShowVariableRule98.Label(rule.Instance,
            rule.SessionDisplayLabel98 ?? ShowVariableRule98.OriginalLabel(sourceSession, rule.SourceRecordId));

    internal void SetShowVariable98(string sourceKey, string name, string label, bool show)
    {
        Permit(SurveyorScope93.Session);
        var graph = RequireRuleAdmission93();
        var node = graph.Nodes.Single(row => row.SourceKey == sourceKey);
        if (SurveyorRuleStructure93.DescribeTemplate98(graph, node).GetProperty("resolvedScriptAsset").GetString()
            != ShowVariableRule98.Kuid + ":0")
            throw new InvalidOperationException("Select the actual Variable Show rule.");
        Text(name, 32768);
        Text(label, 32768);
        var rules = _document.Rules.ToArray();
        var rule = rules[node.RuntimeIndex];
        rules[node.RuntimeIndex] = rule with
        {
            Instance = RewriteShowVariable98(rule.Instance, ShowVariableRule98.Name(name), show),
            SessionDisplayLabel98 = label
        };
        Commit(_document with { Rules = rules }, "Edit Variable Show");
    }

    private static JsonElement RewriteShowVariable98(JsonElement original, string name, bool show)
    {
        var saved = SurveyorSetHtmlPages98.Parse(original);
        // The original writer emits the label through SetSessionString.
        saved.Remove(ShowVariableRule98.LegacyLabelKey);
        saved[ShowVariableRule98.NameKey] = name;
        saved[ShowVariableRule98.ShowKey] = new JsonArray(show ? 1 : 0);
        return JsonSerializer.SerializeToElement(saved);
    }

    private static void ValidateShowVariable98(JsonElement original, SurveyorRule93 rule)
    {
        if (rule.SessionDisplayLabel98 is null)
        {
            // Untouched installed and previously saved records may still own the legacy field.
            ValidatePropertyShape(original, rule.Instance);
            return;
        }
        string name = ShowVariableRule98.Name(rule.Instance);
        Text(name, 32768);
        var expected = RewriteShowVariable98(original, name, ShowVariableRule98.Visible(rule.Instance));
        if (!JsonSerializer.SerializeToUtf8Bytes(expected).AsSpan()
            .SequenceEqual(JsonSerializer.SerializeToUtf8Bytes(rule.Instance)))
            throw new InvalidDataException("Variable Show changed an original field outside its typed editor.");
    }
}
#endif
