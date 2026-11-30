#if TRAINZLAB_SURVEYOR_90S1
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using TrainzLab.Engine.Surveyor.ManagedS1;

namespace TrainzLab.Engine.Surveyor.EditorIntegration;

internal sealed record SurveyorTrainFilter98(bool Enabled, string[] Vehicles, string[] VehicleTypes, string[] Drivers);
internal sealed record SurveyorTriggerCheck98(bool RunOnlyOnce, bool WaitForChildren, bool Directional,
    bool Forward, string[] Triggers, SurveyorTrainFilter98 TrainFilter);

public sealed partial class SurveyorEditorSession
{
    internal IEnumerable<(string Name, string Asset)> TriggerFilterVehicles98()
    {
        foreach (var train in NativeTrains93)
            foreach (var vehicle in train.Vehicles)
                yield return (vehicle.Name, string.Create(CultureInfo.InvariantCulture,
                    $"{vehicle.Resource.User}:{vehicle.Resource.Content}"));
    }

    internal string[] TriggerCheckTargets98()
    {
        var names = new List<string>();
        foreach (var records in new[] { _route, _session })
        {
            var snapshot = records.Snapshot();
            byte[] bytes = snapshot.Encode();
            foreach (var row in snapshot.Records)
            {
                if (SurveyorTrackside97.Wire(row.Asset) != "-1:6132" ||
                    !SurveyorTrackside97.TryLayout(bytes, row, out var layout))
                    continue;
                string nativeName = SurveyorTrackside97.Name(bytes, layout);
                string name = new NativeMapNameRecord(nativeName, row.Id, NativeMapNameFamily.Trackside, 0x4000).Name;
                if (name.Length > 0) names.Add(name);
            }
        }
        return names.ToArray();
    }
}

public sealed partial class SurveyorAuthoring93
{
    private const string TriggerGroup98 = "triggerslist/";
    internal const string TrainFilterGroup98 = "trainfilter/";
    internal const string ConsistFilterGroup98 = "traindef/";
    private const string TriggerNamesKey98 = "triggerslist/triggerslist";
    private const string WaitTrainFlag98 = "genericboolhandler.boolvalue";
    private static readonly string[] FilterLists98 = ["specvehicle", "vehicletype", "driver"];

    internal static SurveyorTriggerCheck98 ReadTriggerCheck98(JsonElement instance)
    {
        var triggers = instance.GetProperty(TriggerGroup98);
        bool Flag(JsonElement owner, string key) => CompiledSessionProperties83.Flag(owner, key);
        return new(Flag(triggers, "runonlyonce"), Flag(triggers, "childrulestop"),
            Flag(triggers, "directionalmode"), Flag(triggers, "trackdirection"),
            ReadRuleNames98(triggers.GetProperty(TriggerNamesKey98)), ReadTrainFilter98(instance));
    }

    internal static SurveyorTrainFilter98 ReadTrainFilter98(JsonElement instance, string prefix = TrainFilterGroup98)
    {
        var train = instance.GetProperty(prefix);
        string[] Names(string list) => ReadRuleNames98(train.GetProperty(prefix + list + "/")
            .GetProperty(prefix + list + "/itemslist"));
        return new(CompiledSessionProperties83.Flag(train, prefix + "filtertrains"),
            Names(FilterLists98[0]), Names(FilterLists98[1]), Names(FilterLists98[2]));
    }

    internal void SetTriggerCheck98(string sourceKey, SurveyorTriggerCheck98 next)
    {
        Permit(SurveyorScope93.Session);
        var graph = RequireRuleAdmission93();
        var node = graph.Nodes.Single(row => row.SourceKey == sourceKey);
        if (SurveyorRuleStructure93.DescribeTemplate98(graph, node).GetProperty("resolvedScriptAsset").GetString()
            != "-18:1206:0")
            throw new InvalidOperationException("Select the actual Trigger Check rule.");

        var rule = _document.Rules[node.RuntimeIndex];
        var original = rule.Instance;
        var update = JsonNode.Parse(original.GetRawText())!.AsObject();
        var triggers = update[TriggerGroup98]!.AsObject();
        WriteRuleFlag98(triggers, "runonlyonce", next.RunOnlyOnce);
        WriteRuleFlag98(triggers, "childrulestop", next.WaitForChildren);
        WriteRuleFlag98(triggers, "directionalmode", next.Directional);
        WriteRuleFlag98(triggers, "trackdirection", next.Forward);
        WriteRuleNames98(triggers, TriggerNamesKey98, next.Triggers);
        WriteTrainFilter98(update, next.TrainFilter);
        var result = JsonSerializer.SerializeToElement(update);
        ValidateTriggerCheckGroup98(TriggerGroup98, original.GetProperty(TriggerGroup98), result.GetProperty(TriggerGroup98));
        ValidateTriggerCheckGroup98(TrainFilterGroup98, original.GetProperty(TrainFilterGroup98), result.GetProperty(TrainFilterGroup98));
        var rules = _document.Rules.ToArray();
        rules[node.RuntimeIndex] = rule with { Instance = result };
        Commit(_document with { Rules = rules }, "Edit Trigger Check");

    }

    internal void SetWaitTrainStopStart98(string sourceKey, bool once, bool waitForStop, SurveyorTrainFilter98 filter)
    {
        Permit(SurveyorScope93.Session);
        var graph = RequireRuleAdmission93();
        var node = graph.Nodes.Single(row => row.SourceKey == sourceKey);
        if (SurveyorRuleStructure93.DescribeTemplate98(graph, node).GetProperty("resolvedScriptAsset").GetString() != "-18:1226:0")
            throw new InvalidOperationException("Select the actual Wait Train Stop/Start rule.");
        var rules = _document.Rules.ToArray();
        var rule = rules[node.RuntimeIndex];
        var update = JsonNode.Parse(rule.Instance.GetRawText())!.AsObject();
        WriteRuleFlag98(update["runonce/"]!.AsObject(), WaitTrainFlag98, once);
        WriteRuleFlag98(update["startstop/"]!.AsObject(), WaitTrainFlag98, waitForStop);
        WriteTrainFilter98(update, filter);
        var result = JsonSerializer.SerializeToElement(update);
        ValidateTriggerCheckGroup98(TrainFilterGroup98, rule.Instance.GetProperty(TrainFilterGroup98), result.GetProperty(TrainFilterGroup98));
        rules[node.RuntimeIndex] = rule with { Instance = result };
        Commit(_document with { Rules = rules }, "Edit Wait Train Stop/Start");
    }

    internal void SetConsistCheck98(string sourceKey, bool strict, SurveyorTrainFilter98 filter)
    {
        Permit(SurveyorScope93.Session);
        var graph = RequireRuleAdmission93();
        var node = graph.Nodes.Single(row => row.SourceKey == sourceKey);
        if (SurveyorRuleStructure93.DescribeTemplate98(graph, node).GetProperty("resolvedScriptAsset").GetString() != "-18:1207:0")
            throw new InvalidOperationException("Select the actual Consist Check rule.");
        var rules = _document.Rules.ToArray();
        var rule = rules[node.RuntimeIndex];
        var update = SurveyorSetHtmlPages98.Parse(rule.Instance);
        WriteRuleFlag98(update["strictcheck/"]!.AsObject(), WaitTrainFlag98, strict);
        WriteTrainFilter98(update, filter, ConsistFilterGroup98);
        var result = JsonSerializer.SerializeToElement(update);
        ValidateTriggerCheckGroup98(ConsistFilterGroup98, rule.Instance.GetProperty(ConsistFilterGroup98), result.GetProperty(ConsistFilterGroup98));
        rules[node.RuntimeIndex] = rule with { Instance = result };
        Commit(_document with { Rules = rules }, "Edit Consist Check");
    }

    internal void SetWaitDriverOnOff98(string sourceKey, bool once, bool boarded, SurveyorTrainFilter98 filter)
    {
        Permit(SurveyorScope93.Session);
        var graph = RequireRuleAdmission93();
        var node = graph.Nodes.Single(row => row.SourceKey == sourceKey);
        if (SurveyorRuleStructure93.DescribeTemplate98(graph, node).GetProperty("resolvedScriptAsset").GetString()
            != WaitDriverRules98.DriverAsset)
            throw new InvalidOperationException("Select Wait for Driver On/Off Train.");
        var rules = _document.Rules.ToArray();
        var rule = rules[node.RuntimeIndex];
        var data = SurveyorSetHtmlPages98.Parse(rule.Instance);
        WriteRuleFlag98(data[WaitDriverRules98.Once]!.AsObject(), WaitTrainFlag98, once);
        WriteRuleFlag98(data[WaitDriverRules98.DriverGroup]!.AsObject(), WaitTrainFlag98, boarded);
        WriteTrainFilter98(data, filter);
        var edited = JsonSerializer.SerializeToElement(data);
        ValidateWaitDriverRule98(rule.Instance, edited);
        rules[node.RuntimeIndex] = rule with { Instance = edited };
        Commit(_document with { Rules = rules }, "Edit Driver On/Off wait");
    }

    private static void ValidateWaitDriverRule98(JsonElement original, JsonElement edited)
    {
        ValidateTriggerCheckGroup98(TrainFilterGroup98, original.GetProperty(TrainFilterGroup98), edited.GetProperty(TrainFilterGroup98));
        var before = SurveyorSetHtmlPages98.Parse(original);
        var after = SurveyorSetHtmlPages98.Parse(edited);
        before.Remove(TrainFilterGroup98);
        after.Remove(TrainFilterGroup98);
        ValidatePropertyShape(JsonSerializer.SerializeToElement(before), JsonSerializer.SerializeToElement(after));
    }

    private static void WriteTrainFilter98(JsonObject owner, SurveyorTrainFilter98 filter, string prefix = TrainFilterGroup98)
    {
        var train = owner[prefix]!.AsObject();
        WriteRuleFlag98(train, prefix + "filtertrains", filter.Enabled);
        WriteRuleNames98(train[prefix + "specvehicle/"]!.AsObject(), prefix + "specvehicle/itemslist", filter.Vehicles);
        WriteRuleNames98(train[prefix + "vehicletype/"]!.AsObject(), prefix + "vehicletype/itemslist", filter.VehicleTypes);
        WriteRuleNames98(train[prefix + "driver/"]!.AsObject(), prefix + "driver/itemslist", filter.Drivers);
    }

    private static void WriteRuleFlag98(JsonObject owner, string key, bool active)
    {
        JsonNode node = owner[key] ?? throw new InvalidDataException("Missing original rule flag: " + key);
        if (CompiledSessionProperties83.Flag(JsonSerializer.SerializeToElement(owner), key) == active) return;
        if (node is JsonArray) owner[key] = new JsonArray(active ? 1 : 0);
        else if (node.GetValueKind() is JsonValueKind.True or JsonValueKind.False) owner[key] = JsonValue.Create(active);
        else owner[key] = JsonValue.Create(active ? 1 : 0);
    }

    private static void WriteRuleNames98(JsonObject owner, string key, IReadOnlyList<string> names)
    {
        var source = owner[key]!.AsObject();
        if (ReadRuleNames98(JsonSerializer.SerializeToElement(source)).SequenceEqual(names, StringComparer.Ordinal)) return;
        var list = new JsonObject();
        for (int i = 0; i < names.Count; i++)
            list.Add(i.ToString(CultureInfo.InvariantCulture), names[i]);
        foreach (var field in source.Where(field => field.Key.StartsWith("__", StringComparison.Ordinal)))
            list.Add(field.Key, field.Value?.DeepClone());
        owner[key] = list;
    }

    private static string[] ReadRuleNames98(JsonElement list)
    {
        if (list.ValueKind != JsonValueKind.Object)
            throw new InvalidDataException("An original rule needs a named list soup.");
        var fields = list.EnumerateObject().Where(field => !field.Name.StartsWith("__", StringComparison.Ordinal)).ToArray();
        var entries = new string[fields.Length];
        for (int index = 0; index < entries.Length; index++)
        {
            string key = index.ToString(CultureInfo.InvariantCulture);
            if (!list.TryGetProperty(key, out var field) || field.ValueKind != JsonValueKind.String ||
                field.GetString() is not { } value || value.Contains('\0'))
                throw new InvalidDataException("An original rule list must contain consecutively numbered name tags.");
            entries[index] = value;
        }
        return entries;
    }

    private static void ValidateTriggerCheckGroup98(string group, JsonElement original, JsonElement changed)
    {
        var before = original.EnumerateObject().ToArray();
        var after = changed.EnumerateObject().ToArray();
        if (!before.Select(item => item.Name).SequenceEqual(after.Select(item => item.Name)))
            throw new InvalidDataException("The original Trigger Check group layout changed.");
        for (int i = 0; i < before.Length; i++)
        {
            string key = before[i].Name;
            if (key == TriggerNamesKey98 || key == group + "itemslist")
            {
                _ = ReadRuleNames98(after[i].Value);
                var oldMetadata = before[i].Value.EnumerateObject().Where(item => item.Name.StartsWith("__", StringComparison.Ordinal));
                var newMetadata = after[i].Value.EnumerateObject().Where(item => item.Name.StartsWith("__", StringComparison.Ordinal));
                if (!oldMetadata.Select(item => (item.Name, item.Value.GetRawText()))
                    .SequenceEqual(newMetadata.Select(item => (item.Name, item.Value.GetRawText()))))
                    throw new InvalidDataException("The original Trigger Check list metadata changed.");
            }
            else if (group is TrainFilterGroup98 or ConsistFilterGroup98 or VehiclePhysicsRule98.Filter &&
                FilterLists98.Any(list => key == group + list + "/"))
                ValidateTriggerCheckGroup98(key, before[i].Value, after[i].Value);
            else
                ValidatePropertyShape(before[i].Value, after[i].Value);
        }
    }
}
#endif
