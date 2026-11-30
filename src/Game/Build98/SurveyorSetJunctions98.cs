#if TRAINZLAB_SURVEYOR_90S1
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using TrainzLab.Engine.Surveyor.ManagedS1;

namespace TrainzLab.Engine.Surveyor.EditorIntegration;

internal sealed record SurveyorJunctionSetting98(string Name, int Direction, bool Locked);

public sealed partial class SurveyorEditorSession
{
    internal string[] SetJunctionChoices98()
    {
        const uint junctionTag = 0x6a6e4f62;
        return ReadNamedTrackside98(junctionTag)
            .Select(actor => new NativeMapNameRecord(actor.Name, actor.Key.Id, NativeMapNameFamily.Junction, 0).Name)
            .ToArray();
    }

    internal string[] SetSignalChoices98() => ReadNamedTrackside98(SurveyorTrackside97.Signal)
            .Select(actor => new NativeMapNameRecord(actor.Name, actor.Key.Id, NativeMapNameFamily.Trackside, 0).Name)
            .Where(name => name.Length > 0).ToArray();

    private IEnumerable<NativeObsActor93> ReadNamedTrackside98(uint tag) =>
        NativeObsPopulation93.ReadBank93("route/mapfile.obs", _route.Snapshot().Encode())
            .Concat(NativeObsPopulation93.ReadBank93("session/profile.obs", _session.Snapshot().Encode()))
            .Where(actor => actor.Tag == tag);
}

public sealed partial class SurveyorAuthoring93
{
    private const string JunctionItems98 = "genericlisthandler.listitems";
    private const string JunctionPrefix98 = "junctionslist/";
    private const string JunctionName98 = "junctionlistitem.junctionname";
    private const string JunctionSetting98 = "junctionlistitem.junctionsetting";
    private const string JunctionLock98 = "junctionlistitem.junctionlock";
    private const string JunctionEnumIndex98 = "enumeratedpropertyhandler.itemindex";
    private const string JunctionBool98 = "genericboolhandler.boolvalue";

    internal static SurveyorJunctionSetting98[] ReadSetJunctions98(JsonElement instance)
        => instance.GetProperty(JunctionItems98).EnumerateObject().Select(item => new SurveyorJunctionSetting98(
            item.Value.GetProperty(JunctionName98).GetString()!, item.Value.GetProperty(JunctionSetting98).GetProperty(JunctionEnumIndex98)[0].GetInt32(),
            item.Value.GetProperty(JunctionLock98).GetProperty(JunctionBool98)[0].GetInt32() != 0)).ToArray();

    internal void SetJunctionRuleItems98(string sourceKey, IReadOnlyList<SurveyorJunctionSetting98> items)
    {
        Permit(SurveyorScope93.Session);
        var graph = RequireRuleAdmission93();
        var node = graph.Nodes.Single(row => row.SourceKey == sourceKey);
        if (SurveyorRuleStructure93.DescribeTemplate98(graph, node).GetProperty("resolvedScriptAsset").GetString() != "-18:1237:0")
            throw new InvalidOperationException("Select the actual Set Junctions rule.");
        var rules = _document.Rules.ToArray();
        var rule = rules[node.RuntimeIndex];
        rules[node.RuntimeIndex] = rule with { Instance = RewriteSetJunctions98(rule.Instance, items) };
        Commit(_document with { Rules = rules }, "Edit Set Junctions");
    }

    private static void ValidateSetJunctions98(JsonElement original, JsonElement edited)
    {
        byte[] candidate = JsonSerializer.SerializeToUtf8Bytes(edited);
        if (candidate.AsSpan().SequenceEqual(JsonSerializer.SerializeToUtf8Bytes(original))) return;
        var expected = RewriteSetJunctions98(original, ReadSetJunctions98(edited));
        if (!candidate.AsSpan().SequenceEqual(JsonSerializer.SerializeToUtf8Bytes(expected)))
            throw new InvalidDataException("Set Junctions changed an original field outside its list editor.");
    }

    private static JsonElement RewriteSetJunctions98(JsonElement original, IReadOnlyList<SurveyorJunctionSetting98> items)
    {
        var source = JsonNode.Parse(original.GetRawText())!.AsObject();
        var sourceItems = source[JunctionItems98]!.AsObject();
        var updated = new JsonObject();
        var updatedItems = new JsonObject();
        foreach (var item in items)
        {
            if (string.IsNullOrEmpty(item.Name) || item.Name.Contains('\0') || item.Direction is < -1 or > 3)
                throw new InvalidDataException("Invalid Set Junctions item.");
            string key = item.Name.Replace(' ', '-').ToLowerInvariant() + "/";
            string prefix = JunctionPrefix98 + key;
            updated.Add(prefix, Edit(prefix, source[prefix], item));
            updatedItems.Add(key, Edit(prefix, sourceItems[key], item));
        }
        foreach (var field in source)
        {
            if (field.Key.StartsWith(JunctionPrefix98, StringComparison.Ordinal)) continue;
            updated.Add(field.Key, field.Key == JunctionItems98 ? updatedItems : field.Value?.DeepClone());
        }
        return JsonSerializer.SerializeToElement(updated);

        static JsonObject Edit(string prefix, JsonNode? previous, SurveyorJunctionSetting98 item)
        {
            string stateKey = prefix + "juncstate/";
            string lockKey = prefix + "junclock/";
            if (previous is not null)
            {
                var row = previous.DeepClone().AsObject();
                if (row[JunctionName98]!.GetValue<string>() != item.Name)
                    throw new InvalidDataException("Two junction names resolve to the same original property prefix.");
                row[stateKey]![JunctionEnumIndex98] = new JsonArray(item.Direction);
                row[JunctionSetting98]![JunctionEnumIndex98] = new JsonArray(item.Direction);
                row[lockKey]![JunctionBool98] = new JsonArray(item.Locked ? 1 : 0);
                row[JunctionLock98]![JunctionBool98] = new JsonArray(item.Locked ? 1 : 0);
                return row;
            }

            // JunctionListItem::AddItem creates both inherited groups and explicit property soups.
            var direction = Handler("junction-setting");
            direction[JunctionEnumIndex98] = new JsonArray(item.Direction);
            var choices = new JsonObject();
            string[] suffixes = ["left", "center", "right", "none"];
            for (int index = 0; index < suffixes.Length; index++)
                choices.Add(index.ToString(CultureInfo.InvariantCulture), "junction-setting-" + suffixes[index]);
            direction["enumeratedpropertyhandler.itemslist"] = choices;
            var locked = Handler("junction-lock");
            locked[JunctionBool98] = new JsonArray(item.Locked ? 1 : 0);
            return new JsonObject { [stateKey] = direction.DeepClone(), [lockKey] = locked.DeepClone(),
                ["configassetgrouphandler.configprefix"] = "junction-item", ["configassetgrouphandler.assetkuid"] = Identity(),
                [JunctionName98] = item.Name, [JunctionSetting98] = direction, [JunctionLock98] = locked };
        }

        static JsonObject Identity() => new() { ["kuid"] = "-18:1237", ["version"] = 127 };
        static JsonObject Handler(string prefix) => new() { ["configassethandler.configprefix"] = prefix,
            ["configassethandler.assetkuid"] = Identity() };
    }
}
#endif
