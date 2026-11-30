#if TRAINZLAB_SURVEYOR_90S1
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace TrainzLab.Engine.Surveyor.EditorIntegration;

internal sealed record SurveyorJunctionCondition98(string Name, int Direction);

public sealed partial class SurveyorAuthoring93
{
    private const string MultiJunctionList98 = "junclist/";
    private const string MultiJunctionMode98 = "multijunc/";

    internal static bool MultiJunctionAll98(JsonElement instance)
        => SourceAuthoredNativePredicates83.JunctionAllMode(instance);

    internal static SurveyorJunctionCondition98[] ReadMultiJunctions98(JsonElement instance)
        => instance.GetProperty(MultiJunctionList98).GetProperty(JunctionItems98).EnumerateObject()
            .Select(item => new SurveyorJunctionCondition98(item.Value.GetProperty(JunctionName98).GetString()!,
                item.Value.GetProperty(JunctionSetting98).GetProperty(JunctionEnumIndex98)[0].GetInt32()))
            .ToArray();

    internal void SetMultiJunctionRule98(string sourceKey, bool all, IReadOnlyList<SurveyorJunctionCondition98> items)
    {
        var (rule, index) = HudOptionRule98(sourceKey, "-18:1216:0");
        CommitHudOption98(rule, index, RewriteMultiJunction98(rule.Instance, all, items), "Edit Junction Alignment Check");
    }

    private static void ValidateMultiJunction98(JsonElement original, JsonElement edited)
    {
        var before = SurveyorSetHtmlPages98.Parse(original);
        var after = SurveyorSetHtmlPages98.Parse(edited);
        if (JsonNode.DeepEquals(before, after)) return;
        var expected = RewriteMultiJunction98(original, MultiJunctionAll98(edited), ReadMultiJunctions98(edited));
        if (!JsonNode.DeepEquals(SurveyorSetHtmlPages98.Parse(expected), after))
            throw new InvalidDataException("Junction Alignment Check changed a field outside its original property handlers.");
    }

    private static JsonElement RewriteMultiJunction98(JsonElement original, bool all, IReadOnlyList<SurveyorJunctionCondition98> items)
    {
        var saved = SurveyorSetHtmlPages98.Parse(original);
        var oldList = saved[MultiJunctionList98]!.AsObject();
        var oldItems = oldList[JunctionItems98]!.AsObject();
        var listing = new JsonObject();
        var entries = new JsonObject();
        foreach (var item in items)
        {
            if (string.IsNullOrEmpty(item.Name) || item.Name.Contains('\0') || item.Direction is < -1 or > 3)
                throw new InvalidDataException("Invalid junction alignment condition.");
            string key = item.Name.Replace(' ', '-').ToLowerInvariant() + "/";
            string prefix = MultiJunctionList98 + key;
            var row = WriteRow(prefix, oldItems[key], item);
            listing.Add(prefix, WriteRow(prefix, oldList[prefix] ?? oldItems[key], item));
            entries.Add(key, row);
        }
        foreach (var field in oldList)
            if (!field.Key.StartsWith(MultiJunctionList98, StringComparison.Ordinal))
                listing.Add(field.Key, field.Key == JunctionItems98 ? entries : field.Value?.DeepClone());
        saved[MultiJunctionList98] = listing;
        // The original empty Boolean tag is distinct from an authored zero.
        if (all != MultiJunctionAll98(original))
            saved[MultiJunctionMode98]![JunctionBool98] = new JsonArray(all ? 1 : 0);
        return JsonSerializer.SerializeToElement(saved);
    }

    private static JsonObject WriteRow(string prefix, JsonNode? existing, SurveyorJunctionCondition98 item)
    {
        string state = prefix + "juncstate/";
        if (existing is not null)
        {
            var row = existing.DeepClone().AsObject();
            if (row[JunctionName98]?.GetValue<string>() != item.Name)
                throw new InvalidDataException("Junction names share an original property prefix.");
            row[state]![JunctionEnumIndex98] = new JsonArray(item.Direction);
            row[JunctionSetting98]![JunctionEnumIndex98] = new JsonArray(item.Direction);
            return row;
        }
        string[] suffixes = ["left", "center", "right", "any"];
        var choices = new JsonObject();
        for (int i = 0; i < suffixes.Length; i++)
            choices.Add(i.ToString(CultureInfo.InvariantCulture), "multi-junc-setting-" + suffixes[i]);
        var setting = new JsonObject
        {
            ["configassethandler.configprefix"] = "multi-junc-setting",
            ["configassethandler.assetkuid"] = new JsonObject { ["kuid"] = "-18:1216", ["version"] = 127 },
            [JunctionEnumIndex98] = new JsonArray(item.Direction),
            ["enumeratedpropertyhandler.itemslist"] = choices
        };
        return new JsonObject
        {
            [state] = setting.DeepClone(),
            ["configassetgrouphandler.configprefix"] = "junction-item",
            ["configassetgrouphandler.assetkuid"] = new JsonObject { ["kuid"] = "-18:1216", ["version"] = 127 },
            [JunctionName98] = item.Name,
            [JunctionSetting98] = setting
        };
    }
}
#endif
