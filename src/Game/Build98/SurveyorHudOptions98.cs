#if TRAINZLAB_SURVEYOR_90S1
using System.Text.Json;
using System.Text.Json.Nodes;

namespace TrainzLab.Engine.Surveyor.EditorIntegration;

public sealed partial class SurveyorAuthoring93
{
    internal void SetHudPanelRule98(string sourceKey, int selected, bool show)
    {
        if (selected != -1 && SourceHudOptions98.Panel(selected) is null)
            throw new InvalidDataException("Invalid original HUD panel selection.");
        var (rule, index) = HudOptionRule98(sourceKey, "-18:1217:0");
        var saved = SurveyorSetHtmlPages98.Parse(rule.Instance);
        saved[SourceHudOptions98.PanelIndexKey] = new JsonArray(selected);
        saved[SourceHudOptions98.ShowPanelKey] = new JsonArray(show ? 1 : 0);
        CommitHudOption98(rule, index, JsonSerializer.SerializeToElement(saved), "Edit Show/Hide HUD Panel");
    }

    internal void SetMinimapOptionsRule98(string sourceKey, IReadOnlyList<bool> settings)
    {
        var (rule, index) = HudOptionRule98(sourceKey, "-18:1215:0");
        if (settings.Count != SourceHudOptions98.MapItems.Count)
            throw new InvalidDataException("Minimap options need the original checklist.");
        CommitHudOption98(rule, index, RewriteMinimapOptions98(rule.Instance, settings), "Edit Minimap Options");
    }

    private (SurveyorRule93 Rule, int Index) HudOptionRule98(string sourceKey, string identity)
    {
        Permit(SurveyorScope93.Session);
        var graph = RequireRuleAdmission93();
        var node = graph.Nodes.Single(row => row.SourceKey == sourceKey);
        if (SurveyorRuleStructure93.DescribeTemplate98(graph, node).GetProperty("resolvedScriptAsset").GetString() != identity)
            throw new InvalidOperationException("Select the matching original HUD rule.");
        return (_document.Rules[node.RuntimeIndex], node.RuntimeIndex);
    }

    private void CommitHudOption98(SurveyorRule93 rule, int index, JsonElement updated, string description)
    {
        var rules = _document.Rules.ToArray();
        rules[index] = rule with { Instance = updated };
        Commit(_document with { Rules = rules }, description);
    }

    private static JsonElement RewriteMinimapOptions98(JsonElement original, IReadOnlyList<bool> settings)
    {
        var saved = SurveyorSetHtmlPages98.Parse(original);
        var items = new JsonObject();
        for (int i = 0; i < settings.Count; i++)
            items[SourceHudOptions98.IndexKey(i)] = (settings[i] ? "1/" : "0/") + SourceHudOptions98.MapItems[i].Id;
        var before = saved[SourceHudOptions98.MapItemsKey]?.AsObject();
        if (before is not null)
            foreach (var field in before.Where(field => field.Key.StartsWith("__", StringComparison.Ordinal)))
                items[field.Key] = field.Value?.DeepClone();
        saved[SourceHudOptions98.MapItemsKey] = items;
        return JsonSerializer.SerializeToElement(saved);
    }

    private static void ValidateHudOptions98(string kuid, JsonElement original, JsonElement updated)
    {
        var before = SurveyorSetHtmlPages98.Parse(original);
        var after = SurveyorSetHtmlPages98.Parse(updated);
        // Existing saves can contain an unselected panel or a shortened map checklist.
        // Leave an untouched record intact. New writes follow the original writer.
        if (JsonNode.DeepEquals(before, after)) return;
        if (kuid == "-18:1217")
        {
            int selected = SourceHudOptions98.PanelIndex(updated);
            int show = updated.GetProperty(SourceHudOptions98.ShowPanelKey)[0].GetInt32();
            if ((selected != -1 && SourceHudOptions98.Panel(selected) is null) || show is < 0 or > 1)
                throw new InvalidDataException("Invalid authored HUD panel settings.");
            before[SourceHudOptions98.PanelIndexKey] = new JsonArray(selected);
            before[SourceHudOptions98.ShowPanelKey] = new JsonArray(show);
        }
        else
        {
            before = SurveyorSetHtmlPages98.Parse(RewriteMinimapOptions98(original, SourceHudOptions98.MapSettings(updated)));
        }
        if (!JsonNode.DeepEquals(before, after))
            throw new InvalidDataException("HUD options changed a field outside the original editor.");
    }
}
#endif
