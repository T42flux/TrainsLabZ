#if TRAINZLAB_SURVEYOR_90S1
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using TrainzLab.Engine.Surveyor.ManagedS1;

namespace TrainzLab.Engine.Surveyor.EditorIntegration;

internal sealed record SurveyorDriverIndustry98(string Name, (string Label, string Track)[] Destinations);

public sealed partial class SurveyorEditorSession
{
    internal IEnumerable<string> TrainControlLocomotives98()
    {
        foreach (var (name, asset) in TriggerFilterVehicles98())
            if (name.Length != 0 && _trainModels93 is not null && _trainModels93.TryGetValue(asset, out var model) && model.Spec.Powered)
                yield return name;
    }

    internal (string[] Vehicles, string[] LeadVehicles) DriverSetupVehicles98()
    {
        var all = new List<string>();
        var leads = new List<string>();
        foreach (var train in NativeTrains93)
        {
            bool leadFound = false;
            foreach (var car in train.Vehicles)
            {
                string identity = string.Create(CultureInfo.InvariantCulture, $"{car.Resource.User}:{car.Resource.Content}");
                if (_trainModels93 is null || !_trainModels93.TryGetValue(identity, out var model) ||
                    model.Spec.OriginalDccDisabledByte != 0)
                    continue;
                if (!leadFound)
                {
                    leads.Add(car.Name);
                    leadFound = true;
                }
                if (car.Name.Length > 0) all.Add(car.Name);
            }
        }
        return (all.ToArray(), leads.ToArray());
    }

    internal string[] DriverSetupTrackMarks98()
    {
        var targets = new List<string>();
        foreach (var source in new[] { _route, _session })
        {
            var snapshot = source.Snapshot();
            byte[] bytes = snapshot.Encode();
            foreach (var row in snapshot.Records)
            {
                // World.GetTrackMarkList supplies TrackMark instances. Triggers
                // and direction markers have separate native classes.
                if (SurveyorTrackside97.Wire(row.Asset) != "-1:6131" ||
                    !SurveyorTrackside97.TryLayout(bytes, row, out var layout))
                    continue;
                string name = SurveyorTrackside97.Name(bytes, layout);
                targets.Add(new NativeMapNameRecord(name, row.Id, NativeMapNameFamily.Trackside, 0x10000).Name);
            }
        }
        return targets.Distinct(StringComparer.Ordinal).ToArray();
    }

    internal string[] DriverSetupCouplingTargets98()
    {
        var targets = new List<string>();
        foreach (var train in NativeTrains93)
        {
            if (train.Vehicles.Count == 0) continue;
            if (train.Vehicles[0].Name.Length != 0) targets.Add(train.Vehicles[0].Name);
            if (train.Vehicles.Count > 1 && train.Vehicles[^1].Name.Length != 0) targets.Add(train.Vehicles[^1].Name);
        }
        return targets.ToArray();
    }

    internal SurveyorDriverIndustry98[] DriverSetupIndustries98(string assets, string map)
    {
        var actors = ReadNamedTrackside98(0x6d494e44)
            .Where(actor => actor.Name.Length != 0 && actor.Name[0] != '.').ToArray();
        if (actors.Length == 0) return [];

        using var catalogue = JsonDocument.Parse(File.ReadAllBytes(
            Path.Combine(assets, "catalog", NativeRouteContent111.CommodityFile(map))));
        var configs = catalogue.RootElement.GetProperty("assets").EnumerateObject().ToDictionary(
            entry => entry.Value.GetProperty("kuid").GetString()!, entry => entry.Value.GetProperty("config"), StringComparer.Ordinal);
        var industries = new List<SurveyorDriverIndustry98>();
        foreach (var actor in actors)
        {
            if (!configs.TryGetValue(SurveyorTrackside97.Wire(actor.Resource), out var config)) continue;
            string factory = CompiledSessionProperties83.Text(config, "class");
            if (factory.Length == 0) continue;
            config.TryGetProperty("attached-track", out var tracks);
            industries.Add(new(actor.Name, GslHost.IndustryDriverDestinations99(factory,
                track => tracks.ValueKind == JsonValueKind.Object && tracks.EnumerateObject().Any(row =>
                    string.Equals(row.Name, track, StringComparison.OrdinalIgnoreCase)), config)));
        }
        return industries.ToArray();
    }
}

public sealed partial class SurveyorAuthoring93
{
    private const string DriverSetupModified98 = "driversetuprule.modified";

    internal void SetDriverSetupRows98(string sourceKey, IReadOnlyList<JsonObject> rows)
    {
        Permit(SurveyorScope93.Session);
        var graph = RequireRuleAdmission93();
        var node = graph.Nodes.Single(row => row.SourceKey == sourceKey);
        if (SurveyorRuleStructure93.DescribeTemplate98(graph,node).GetProperty("resolvedScriptAsset").GetString()
            != "-16:2025:0")
            throw new InvalidOperationException("The selected rule is not Driver Setup.");

        var rule = _document.Rules[node.RuntimeIndex];
        var updated = JsonNode.Parse(rule.Instance.GetRawText())!.AsObject();
        var drivers = new JsonObject();
        for (int i = 0; i < rows.Count; i++)
            drivers.Add(i.ToString(CultureInfo.InvariantCulture), rows[i].DeepClone());
        if (updated["drivers"] is JsonObject previous)
            foreach (var entry in previous.Where(entry => entry.Key.StartsWith("__", StringComparison.Ordinal)))
                drivers.Add(entry.Key, entry.Value?.DeepClone());

        var soup = JsonSerializer.SerializeToElement(drivers);
        ValidateDriverSetupRows98(soup);
        updated["drivers"] = drivers;
        updated[DriverSetupModified98] = new JsonArray(1);

        var rules = _document.Rules.ToArray();
        rules[node.RuntimeIndex] = rule with { Instance = JsonSerializer.SerializeToElement(updated) };
        Commit(_document with { Rules = rules }, "Edit Driver Setup");
    }

    private static void ValidateDriverSetupRows98(JsonElement value)
    {
        if (value.ValueKind != JsonValueKind.Object)
            throw new InvalidDataException("Driver Setup requires an original driver-row soup.");
        int index = 0;
        foreach (var field in value.EnumerateObject())
        {
            if (field.Name.StartsWith("__", StringComparison.Ordinal)) continue;
            var row = field.Value;
            if (index >= 4096 || field.Name != (index++).ToString(CultureInfo.InvariantCulture) ||
                row.ValueKind != JsonValueKind.Object ||
                !row.TryGetProperty("vehicle", out var vehicle) || vehicle.ValueKind != JsonValueKind.String ||
                !row.TryGetProperty("name", out var name) || name.ValueKind != JsonValueKind.String ||
                !row.TryGetProperty("driver", out var driver) ||
                !row.TryGetProperty("driver-commands", out var queue) || queue.ValueKind != JsonValueKind.Object)
                throw new InvalidDataException("Driver Setup row does not match the original properties.");

            if (driver.ValueKind != JsonValueKind.Null)
            {
                if (driver.ValueKind != JsonValueKind.Object ||
                    !driver.TryGetProperty("kuid", out var kuid) || kuid.ValueKind != JsonValueKind.String ||
                    !driver.TryGetProperty("version", out var version) || !version.TryGetInt32(out int v))
                    throw new InvalidDataException("Driver Setup portrait does not carry a KUID and version.");
                ValidateDriverCommandKeys98([new(kuid.GetString()!, v)]);
            }

            if (row.TryGetProperty("owner", out var owner) &&
                (owner.ValueKind != JsonValueKind.Array || owner.GetArrayLength() != 1 ||
                 !owner[0].TryGetInt32(out int id) || id is < -1 or > 2))
                throw new InvalidDataException("Driver Setup owner is outside the original four values.");
        }
    }

    private static JsonProperty[] ValidateDriverSetupAddedFields98(JsonElement original, JsonProperty[] updated)
    {
        var retained = new List<JsonProperty>(updated.Length);
        foreach (var field in updated)
        {
            if (original.TryGetProperty(field.Name, out _)) retained.Add(field);
            else if (field.Name == "drivers") ValidateDriverSetupRows98(field.Value);
            else if (field.Name == DriverSetupModified98) ValidateDriverSetupModified98(field.Value);
            else retained.Add(field);
        }
        return retained.ToArray();
    }

    private static void ValidateDriverSetupModified98(JsonElement value)
    {
        if (value.ValueKind != JsonValueKind.Array || value.GetArrayLength() != 1 ||
            !value[0].TryGetInt32(out int word) || word != 1)
            throw new InvalidDataException("An edited Driver Setup requires the original modified flag.");
    }
}
#endif
