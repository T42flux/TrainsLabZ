#if TRAINZLAB_SURVEYOR_90S1
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace TrainzLab.Engine.Surveyor.EditorIntegration;

public sealed partial class SurveyorAuthoring93
{
    internal void SetDriverCommandRule98(string sourceKey, string asset, JsonObject data, SurveyorTrainFilter98? filter)
    {
        Permit(SurveyorScope93.Session);
        var graph = RequireRuleAdmission93();
        var node = graph.Nodes.Single(row => row.SourceKey == sourceKey);
        if (SurveyorRuleStructure93.DescribeTemplate98(graph, node).GetProperty("resolvedScriptAsset").GetString() != asset)
            throw new InvalidOperationException("Select the corresponding Driver Command rule.");
        var rules = _document.Rules.ToArray();
        var old = rules[node.RuntimeIndex];
        var edited = (JsonObject)data.DeepClone();
        if (filter is not null) WriteTrainFilter98(edited, filter);
        var result = JsonSerializer.SerializeToElement(edited);
        ValidateDriverCommandRule98(asset, old.Instance, result);
        if (JsonNode.DeepEquals(edited, SurveyorSetHtmlPages98.Parse(old.Instance))) return;
        rules[node.RuntimeIndex] = old with { Instance = result };
        Commit(_document with { Rules = rules }, "Edit driver command rule");
    }

    private static void ValidateDriverCommandRule98(string asset, JsonElement original, JsonElement edited)
    {
        var before = SurveyorSetHtmlPages98.Parse(original);
        var after = SurveyorSetHtmlPages98.Parse(edited);
        if (asset == DriverCommandRules98.FilterAsset)
        {
            ValidateTriggerCheckGroup98(TrainFilterGroup98, original.GetProperty(TrainFilterGroup98), edited.GetProperty(TrainFilterGroup98));
            before.Remove(TrainFilterGroup98);
            after.Remove(TrainFilterGroup98);
            var selected = after[DriverCommandRules98.Checklist]![DriverCommandRules98.CheckedAssets]!.AsObject();
            var assets = selected.Select(item =>
            {
                RequireIndex(item.Key);
                return ReadKuid(item.Value!);
            }).ToArray();
            ValidateDriverCommandKeys98(assets);
            before[DriverCommandRules98.Checklist]![DriverCommandRules98.CheckedAssets] = new JsonObject();
            after[DriverCommandRules98.Checklist]![DriverCommandRules98.CheckedAssets] = new JsonObject();
        }
        else
        {
            if (after[DriverCommandRules98.Driver]![DriverCommandRules98.SelectedAsset] is { } rawDriver)
                ValidateDriverCommandKeys98([ReadKuid(rawDriver)]);
            before[DriverCommandRules98.Driver]!.AsObject().Remove(DriverCommandRules98.SelectedAsset);
            after[DriverCommandRules98.Driver]!.AsObject().Remove(DriverCommandRules98.SelectedAsset);
            var list = after[DriverCommandRules98.DriverCommands]!.AsObject();
            int nextId = list[DriverCommandRules98.Counter]![0]!.GetValue<int>();
            var rows = list[DriverCommandRules98.Items]!.AsObject();
            if (rows.Count > 4096 || nextId < 0) throw new InvalidDataException("Invalid source command check list.");
            foreach (var item in rows)
            {
                if (RequireIndex(item.Key) >= nextId) throw new InvalidDataException("The command list prefix was reused.");
                var kuid = ReadKuid(item.Value![DriverCommandRules98.SelectedAsset]!);
                ValidateDriverCommandKeys98([kuid]); // The ordered list permits repeated assets.
                if (!JsonNode.DeepEquals(item.Value, DriverCommandRules98.WriteCommand(kuid.Key, kuid.Version)))
                    throw new InvalidDataException("A check row differs from the source asset handler.");
            }
            before[DriverCommandRules98.DriverCommands]![DriverCommandRules98.Items] = new JsonObject();
            list[DriverCommandRules98.Items] = new JsonObject();
        }
        ValidatePropertyShape(JsonSerializer.SerializeToElement(before), JsonSerializer.SerializeToElement(after));

        static int RequireIndex(string text) =>
            int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out int number) ? number :
            throw new InvalidDataException("A command property has no numeric source prefix.");
        static DriverCommandKey98 ReadKuid(JsonNode value)
        {
            if (value.AsObject().Count != 2) throw new InvalidDataException("Invalid command asset KUID.");
            return new(value["kuid"]!.GetValue<string>(), value["version"]!.GetValue<int>());
        }
    }
}
#endif
