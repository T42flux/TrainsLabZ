#if TRAINZLAB_SURVEYOR_90S1
using System.Text.Json;

namespace TrainzLab.Engine.Surveyor.EditorIntegration;

public sealed partial class SurveyorAuthoring93
{
    internal void SetNavigationRule98(string sourceKey, string identity, JsonElement edited,
        IReadOnlyDictionary<string, string>? sessionStrings)
    {
        Permit(SurveyorScope93.Session);
        var graph = RequireRuleAdmission93();
        var node = graph.Nodes.Single(row => row.SourceKey == sourceKey);
        if (!NavigationRules98.OwnsAsset(identity) ||
            SurveyorRuleStructure93.DescribeTemplate98(graph, node).GetProperty("resolvedScriptAsset").GetString() != identity)
            throw new InvalidOperationException("Select the actual navigation rule.");
        var rules = _document.Rules.ToArray();
        var rule = rules[node.RuntimeIndex];
        var candidate = rule with
        {
            Instance = edited.Clone(),
            NavigationSessionStrings98 = sessionStrings is { Count: > 0 }
                ? new Dictionary<string, string>(sessionStrings, StringComparer.Ordinal) : null
        };
        ValidateNavigationRule98(identity, candidate);
        if (rule.Instance.GetRawText() == edited.GetRawText() &&
            JsonSerializer.Serialize(rule.NavigationSessionStrings98) == JsonSerializer.Serialize(candidate.NavigationSessionStrings98))
            return;
        rules[node.RuntimeIndex] = candidate;
        Commit(_document with { Rules = rules }, "Edit navigation rule");
    }

    private static void ValidateNavigationRule98(string identity, SurveyorRule93 rule)
    {
        var definition = NavigationRules98.Fresh(identity);
        var values = rule.Instance;
        if (!definition.EnumerateObject().Select(field => field.Name)
                .SequenceEqual(values.EnumerateObject().Select(field => field.Name)))
            throw new InvalidDataException("Navigation rule properties differ from the source writer.");
        if (identity != NavigationRules98.DisplayAsset)
        {
            ValidatePropertyShape(definition, values);
            Text(values.GetProperty("set").GetString()!, 32768);
            if (rule.NavigationSessionStrings98 is not null) throw new InvalidDataException("Unexpected navigation strings.");
            return;
        }
        var display = NavigationRules98.ReadDisplay(values);
        Text(display.Id, 32768);
        Text(display.Train, 32768);
        if (display.NextToken < 0) throw new InvalidDataException("Invalid next navigation text token.");
        foreach (var point in display.Points)
        {
            Text(point.Trackmark, 32768);
            Text(point.TextToken, 32768);
        }
        if (rule.NavigationSessionStrings98 is { } localized)
            foreach (var (token, text) in localized)
            {
                Text(token, 32768);
                Text(text, 32768);
            }
    }
}
#endif
