#if TRAINZLAB_SURVEYOR_90S1
using System.Text.Json;
using System.Text.Json.Nodes;

namespace TrainzLab.Engine.Surveyor.EditorIntegration;

internal sealed class SurveyorCameraEdit98(JsonElement original)
{
    internal const string Items = "checklistgrouphandler.items";
    internal const string Subhandlers = "checklistgrouphandler.subhandlers";
    internal const string ModeIndex = "enumeratedpropertyhandler.itemindex";
    internal const string ModeItems = "enumeratedpropertyhandler.itemslist";
    internal const string FlagItems = "checklistpropertyhandler.items";
    internal const string TargetIndex = "radiobuttongrouphandler.currentselection";
    internal const string TargetName = "enumeratedgameobjecthandler.gameobjectname";
    internal const string TargetGroup = "cameratarget/item/";
    internal const string ModeGroup = "cameramode/item/";
    internal const string FlagsGroup = "cameraflags/item/";
    internal const string VehicleGroup = TargetGroup + "vehicle/item/";
    internal const string JunctionGroup = TargetGroup + "junction/item/";

    internal JsonObject Data { get; } = SurveyorSetHtmlPages98.Parse(original);
    internal JsonObject Target => Handler(Data, TargetGroup);
    internal JsonObject Mode => Handler(Data, ModeGroup);
    internal JsonObject Flags => Handler(Data, FlagsGroup);

    internal JsonObject TargetItem(int index) => Handler(Target, index == 0 ? VehicleGroup : JunctionGroup);

    internal void SelectTarget(int index)
    {
        var target = Target;
        target[TargetIndex] = new JsonArray(index);
        SetFlag(target[Items]!.AsObject(), "0", index == 0);
        SetFlag(target[Items]!.AsObject(), "1", index == 1);
    }

    internal static bool Enabled(JsonObject items, string row) => items[row]!.GetValue<string>()[0] == '1';
    internal static void SetFlag(JsonObject items, string row, bool enabled)
        => items[row] = (enabled ? "1" : "0") + items[row]!.GetValue<string>()[1..];

    private static JsonObject Handler(JsonObject data, string name)
        => (data[Subhandlers]?[name] ?? data[name])!.AsObject();

    private static void Mirror(JsonObject data, string name)
    {
        if (data[Subhandlers]?[name] is { } explicitCopy) data[name] = explicitCopy.DeepClone();
    }

    internal JsonElement Save()
    {
        Mirror(Target, VehicleGroup);
        Mirror(Target, JunctionGroup);
        Mirror(Data, TargetGroup);
        Mirror(Data, ModeGroup);
        Mirror(Data, FlagsGroup);
        return JsonSerializer.SerializeToElement(Data);
    }
}

public sealed partial class SurveyorAuthoring93
{
    internal void SetTypedRuleInstance98(string sourceKey, string identity, JsonElement edited)
    {
        Permit(SurveyorScope93.Session);
        var graph = RequireRuleAdmission93();
        var node = graph.Nodes.Single(row => row.SourceKey == sourceKey);
        if (SurveyorRuleStructure93.DescribeTemplate98(graph, node).GetProperty("resolvedScriptAsset").GetString() != identity)
            throw new InvalidOperationException("The selected rule no longer matches its original editor.");
        var rules = _document.Rules.ToArray();
        var rule = rules[node.RuntimeIndex];
        ValidateTypedRuleInstance98(identity, rule.Instance, edited);
        rules[node.RuntimeIndex] = rule with { Instance = edited };
        Commit(_document with { Rules = rules }, "Edit " + rule.Script);
    }

    private static void ValidateTypedRuleInstance98(string identity, JsonElement original, JsonElement edited)
    {
        if (original.GetRawText() == edited.GetRawText()) return;
        if (identity is LegacyHtmlRule98.Asset or LegacyHtmlRule98.VideoAsset)
        {
            ValidateLegacyHtmlProperties98(original,edited,identity==LegacyHtmlRule98.VideoAsset);
            return;
        }
        if (identity == MapViewTransitionRule98.Asset)
        {
            MapViewTransitionRule98.Validate(original,edited);
            return;
        }
        if (identity == PowerStationRule98.Asset)
        {
            ValidatePowerStationRule98(original,edited);
            return;
        }
        if (InputTableRule98.IsRevision(identity))
        {
            ValidateInputTable98(original,edited);
            return;
        }
        if (identity == TimetableRule98.Asset)
        {
            ValidateTimetable98(original,edited);
            return;
        }
        if (identity == LoadSessionRule98.Asset)
        {
            ValidateLoadSession98(original,edited);
            return;
        }
        if (identity == TriggerRule98.Asset)
        {
            ValidateLegacyTrigger98(original,edited);
            return;
        }
        if (identity == StationVisitRule98.Asset)
        {
            ValidateStationVisit98(original,edited);
            return;
        }
        if (identity == MultiResourceRule98.Asset)
        {
            ValidateMultiResource98(original,edited);
            return;
        }
        string? floatField = identity switch
        {
            "190611:200000:0" => "time",
            "60850:89004:1" => SourceSpeedingCheck98.ToleranceTag,
            _ => null
        };
        if (floatField is not null)
        {
            // The JSON exporter spells integral float words as integers. The
            // original rule's schema, not that spelling, owns the field type.
            var baseline = SurveyorSetHtmlPages98.Parse(original);
            if (!edited.TryGetProperty(floatField, out var number) || number.ValueKind != JsonValueKind.Array ||
                number.GetArrayLength() != 1 || !number[0].TryGetSingle(out float word) || !float.IsFinite(word))
                throw new InvalidDataException("The original float field requires one finite value.");
            baseline[floatField] = JsonNode.Parse(number.GetRawText());
            if (identity == "60850:89004:1" && !baseline.ContainsKey(SourceSpeedingCheck98.UnitsTag))
                baseline[SourceSpeedingCheck98.UnitsTag] = new JsonArray(2);
            original = JsonSerializer.SerializeToElement(baseline);
        }
        if (identity == "122381:10009:1")
        {
            var baseline = SurveyorSetHtmlPages98.Parse(original);
            if (!baseline.ContainsKey("train")) baseline["train"] = "";
            if (!baseline.ContainsKey("cmd")) baseline["cmd"] = new JsonArray(1);
            if (!baseline.ContainsKey("automode")) baseline["automode"] = new JsonArray(1);
            if (edited.TryGetProperty("stoptrain", out var stop))
            {
                if (stop.ValueKind != JsonValueKind.Array || stop.GetArrayLength() != 1 ||
                    !stop[0].TryGetInt32(out int enabled) || enabled != 1)
                    throw new InvalidDataException("The original stop flag is absent or one.");
                baseline["stoptrain"] = new JsonArray(1);
            }
            else baseline.Remove("stoptrain");
            original = JsonSerializer.SerializeToElement(baseline);
        }
        if(identity==DriverHudRules98.IconAsset) ValidateDriverHudIcons98(original,edited);
        else ValidatePropertyShape(original, edited);
    }
}
#endif
