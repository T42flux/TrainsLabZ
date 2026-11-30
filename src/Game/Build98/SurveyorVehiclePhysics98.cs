#if TRAINZLAB_SURVEYOR_90S1
using System.Text.Json;
using System.Text.Json.Nodes;

namespace TrainzLab.Engine.Surveyor.EditorIntegration;

internal sealed class SurveyorVehiclePhysics98(JsonElement source)
{
    internal Dictionary<VehiclePhysicsRule98.Field, float> Edits { get; } = [];
    internal bool? HudEdit { get; private set; }
    internal bool ShowHud
    {
        get => HudEdit ?? VehiclePhysicsRule98.ShowHud(source);
        set => HudEdit = value;
    }

    internal float Value(VehiclePhysicsRule98.Field field) => Edits.TryGetValue(field, out float value)
        ? value : VehiclePhysicsRule98.Read(source, field);
}

public sealed partial class SurveyorAuthoring93
{
    internal void SetVehiclePhysics98(string sourceKey, SurveyorVehiclePhysics98 edit, SurveyorTrainFilter98 filter)
    {
        Permit(SurveyorScope93.Session);
        var graph = RequireRuleAdmission93();
        var node = graph.Nodes.Single(row => row.SourceKey == sourceKey);
        if (SurveyorRuleStructure93.DescribeTemplate98(graph, node).GetProperty("resolvedScriptAsset").GetString() != "-16:280742:0")
            throw new InvalidOperationException("Select the actual Vehicle Physics rule.");

        var rules = _document.Rules.ToArray();
        var rule = rules[node.RuntimeIndex];
        var updated = SurveyorSetHtmlPages98.Parse(rule.Instance);
        foreach (var (field, value) in edit.Edits)
        {
            if (updated[field.Key] is null) updated[field.Key] = new JsonObject();
            updated[field.Key]!.AsObject()["number"] = new JsonArray(value);
        }
        if (edit.HudEdit is { } enabled)
            WriteRuleFlag98(updated[VehiclePhysicsRule98.Hud]!.AsObject(), VehiclePhysicsRule98.HudFlag, enabled);
        WriteTrainFilter98(updated, filter, VehiclePhysicsRule98.Filter);

        var result = JsonSerializer.SerializeToElement(updated);
        ValidateVehiclePhysics98(rule.Instance, result);
        rules[node.RuntimeIndex] = rule with { Instance = result };
        Commit(_document with { Rules = rules }, "Edit Vehicle Physics");
    }

    private static void ValidateVehiclePhysics98(JsonElement original, JsonElement edited)
    {
        var before = SurveyorSetHtmlPages98.Parse(original);
        var after = SurveyorSetHtmlPages98.Parse(edited);
        string filter = VehiclePhysicsRule98.Filter;
        ValidateTriggerCheckGroup98(filter, original.GetProperty(filter), edited.GetProperty(filter));
        const string hidden = "trainsusercontroltrains";
        if (!JsonNode.DeepEquals(before[filter]![hidden], after[filter]![hidden]))
            throw new InvalidDataException("The hidden vehicle filter setting changed.");
        after[filter] = before[filter]!.DeepClone();

        string hud = VehiclePhysicsRule98.Hud;
        string flag = VehiclePhysicsRule98.HudFlag;
        JsonElement word = edited.GetProperty(hud).GetProperty(flag);
        bool inheritedUnset = word.ValueKind == JsonValueKind.Null && original.GetProperty(hud).GetProperty(flag).ValueKind == JsonValueKind.Null;
        bool authoredFlag = word.ValueKind == JsonValueKind.Array && word.GetArrayLength() == 1 &&
            word[0].TryGetInt32(out int enabled) && enabled is 0 or 1;
        if (!inheritedUnset && !authoredFlag)
            throw new InvalidDataException("Invalid Vehicle Physics HUD setting.");
        after[hud]![flag] = before[hud]![flag]?.DeepClone();

        foreach (var field in VehiclePhysicsRule98.Fields)
        {
            if (JsonNode.DeepEquals(before[field.Key], after[field.Key])) continue;
            if (!edited.TryGetProperty(field.Key, out var group) || group.ValueKind != JsonValueKind.Object ||
                !group.TryGetProperty("number", out var number) || number.ValueKind != JsonValueKind.Array ||
                number.GetArrayLength() != 1 || !number[0].TryGetSingle(out float value) ||
                !float.IsFinite(value) || value < field.Minimum || value > field.Maximum)
                throw new InvalidDataException("Invalid Vehicle Physics field " + field.Name);

            // Compare opaque group data and preserve the original tag order.
            var remaining = after[field.Key]!.AsObject();
            remaining.Remove("number");
            var originalGroup = before[field.Key]?.DeepClone().AsObject() ?? new JsonObject();
            originalGroup.Remove("number");
            if (!JsonNode.DeepEquals(originalGroup, remaining))
                throw new InvalidDataException("Vehicle Physics group metadata changed.");
            if (before[field.Key] is null) after.Remove(field.Key);
            else after[field.Key] = before[field.Key]!.DeepClone();
        }
        if (!JsonNode.DeepEquals(before, after) || !before.Select(pair => pair.Key).SequenceEqual(after.Select(pair => pair.Key)))
            throw new InvalidDataException("Unrelated Vehicle Physics property data changed.");
    }
}
#endif
