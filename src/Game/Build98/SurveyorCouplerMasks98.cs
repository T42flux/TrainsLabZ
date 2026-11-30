using System.Text.Json;
using System.Text.Json.Nodes;

namespace TrainzLab.Engine.Surveyor.EditorIntegration;

internal sealed record SurveyorCouplerMask98(string Name, int Locks)
{
    internal bool Locked(int end) => (Locks & (1 << end)) != 0;
}

internal static class SurveyorCouplerMasks98
{
    internal const string Items = "genericlisthandler.listitems";
    internal const string Titles = "genericlisthandler.tabletitles";
    private const string VehicleName = "vehiclelistitem.vehiclename";
    private const string BoolValue = "genericboolhandler.boolvalue";
    private static readonly string[] Ends = ["couplingfront", "couplingback", "decouplingfront", "decouplingback"];
    private static readonly string[] Configs = ["coupling-front", "coupling-back", "decoupling-front", "decoupling-back"];

    internal static JsonElement Fresh() => JsonSerializer.SerializeToElement(new JsonObject
    {
        ["configassetgrouphandler.configprefix"] = "coupler-mask",
        ["configassetgrouphandler.assetkuid"] = Asset(),
        [Titles] = new JsonObject(),
        [Items] = new JsonObject(),
        ["scenariobehavior.stateflags"] = new JsonArray(1)
    });

    private static JsonObject Asset() => new() { ["kuid"] = "-18:1255", ["version"] = 127 };
    private static string Prefix(string name) => name.Replace(' ', '-').ToLowerInvariant() + "/";

    internal static SurveyorCouplerMask98[] Read(JsonElement instance)
        => instance.GetProperty(Items).EnumerateObject().Select(row =>
        {
            int locks = 0;
            for (int end = 0; end < Ends.Length; end++)
                if (row.Value.GetProperty("vehiclelistitem." + Ends[end]).GetProperty(BoolValue)[0].GetInt32() != 0)
                    locks |= 1 << end;
            return new SurveyorCouplerMask98(row.Value.GetProperty(VehicleName).GetString()!, locks);
        }).ToArray();

    internal static JsonElement Rewrite(JsonElement original, IReadOnlyList<SurveyorCouplerMask98> items)
    {
        var source = JsonNode.Parse(original.GetRawText())!.AsObject();
        var sourceItems = source[Items]!.AsObject();
        var saved = new JsonObject();
        var list = new JsonObject();
        foreach (var item in items)
        {
            if (string.IsNullOrEmpty(item.Name) || item.Name.Contains('\0') || item.Locks is < 0 or > 15)
                throw new InvalidDataException("Invalid Set Coupler Masks vehicle row.");
            string prefix = Prefix(item.Name);
            saved.Add(prefix, EditRow(prefix, source[prefix], item));
            list.Add(prefix, EditRow(prefix, sourceItems[prefix], item));
        }
        foreach (var field in source)
        {
            if (sourceItems.ContainsKey(field.Key)) continue;
            saved.Add(field.Key, field.Key == Items ? list : field.Value?.DeepClone());
        }
        return JsonSerializer.SerializeToElement(saved);
    }

    private static JsonObject EditRow(string prefix, JsonNode? prior, SurveyorCouplerMask98 item)
    {
        var row = prior?.DeepClone().AsObject() ?? new JsonObject();
        if (prior is not null && row[VehicleName]!.GetValue<string>() != item.Name)
            throw new InvalidDataException("Two vehicle names resolve to the same original property prefix.");

        for (int end = 0; end < Ends.Length; end++)
        {
            string key = prefix + Ends[end] + "/";
            if (prior is null) row.Add(key, Handler(Configs[end]));
            row[key]![BoolValue] = new JsonArray(item.Locked(end) ? 1 : 0);
        }
        if (prior is null)
        {
            row.Add("configassetgrouphandler.configprefix", "vehicle-item");
            row.Add("configassetgrouphandler.assetkuid", Asset());
            row.Add(VehicleName, item.Name);
        }
        for (int end = 0; end < Ends.Length; end++)
        {
            string key = "vehiclelistitem." + Ends[end];
            if (prior is null) row.Add(key, Handler(Configs[end]));
            row[key]![BoolValue] = new JsonArray(item.Locked(end) ? 1 : 0);
        }
        return row;
    }

    private static JsonObject Handler(string prefix) => new()
    {
        ["configassethandler.configprefix"] = prefix,
        ["configassethandler.assetkuid"] = Asset(),
        [BoolValue] = new JsonArray(0)
    };

    internal static void Validate(JsonElement original, JsonElement edited)
    {
        byte[] candidate = JsonSerializer.SerializeToUtf8Bytes(edited);
        if (candidate.AsSpan().SequenceEqual(JsonSerializer.SerializeToUtf8Bytes(original))) return;
        if (!candidate.AsSpan().SequenceEqual(JsonSerializer.SerializeToUtf8Bytes(Rewrite(original, Read(edited)))))
            throw new InvalidDataException("Set Coupler Masks changed an original field outside its vehicle list.");
    }
}

public sealed partial class SurveyorAuthoring93
{
    internal void SetCouplerMaskItems98(string sourceKey, IReadOnlyList<SurveyorCouplerMask98> items)
    {
        Permit(SurveyorScope93.Session);
        var graph = RequireRuleAdmission93();
        var node = graph.Nodes.Single(row => row.SourceKey == sourceKey);
        if (SurveyorRuleStructure93.DescribeTemplate98(graph, node).GetProperty("resolvedScriptAsset").GetString() !=
            SurveyorGlobalRuleTemplates98.CouplerMasks)
            throw new InvalidOperationException("Select the Set Coupler Masks rule.");
        var rules = _document.Rules.ToArray();
        var rule = rules[node.RuntimeIndex];
        rules[node.RuntimeIndex] = rule with { Instance = SurveyorCouplerMasks98.Rewrite(rule.Instance, items) };
        Commit(_document with { Rules = rules }, "Edit Set Coupler Masks");
    }
}
