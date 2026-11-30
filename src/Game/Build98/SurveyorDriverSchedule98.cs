#if TRAINZLAB_SURVEYOR_90S1
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace TrainzLab.Engine.Surveyor.EditorIntegration;

public sealed partial class SurveyorAuthoring93
{
    internal const string DriverScheduleKuid98 = "82445:90001:8";

    internal void SetDriverSchedule98(string sourceKey, JsonObject fields)
    {
        var (rule, index) = HudOptionRule98(sourceKey, DriverScheduleKuid98);
        var saved = JsonSerializer.SerializeToElement(fields);
        ValidateDriverSchedule98(rule.Instance, saved);
        CommitHudOption98(rule, index, saved, "Edit Driver Schedule");
    }

    private static void ValidateDriverSchedule98(JsonElement source, JsonElement edited)
    {
        var before = SurveyorSetHtmlPages98.Parse(source);
        var after = SurveyorSetHtmlPages98.Parse(edited);
        if (JsonNode.DeepEquals(before, after)) return;
        var selector = edited.GetProperty("s_driver");
        if (selector.GetProperty("t_driver").ValueKind != JsonValueKind.String)
            throw new InvalidDataException("Driver Schedule requires an original driver name.");
        before["s_driver"]!["t_driver"] = after["s_driver"]!["t_driver"]!.DeepClone();

        for (int index = 1; index <= 4; index++)
        {
            string key = "option" + index.ToString(CultureInfo.InvariantCulture);
            if (!IsFlag(edited.GetProperty("s_options").GetProperty(key)))
                throw new InvalidDataException("Driver Schedule requires the four original option words.");
            before["s_options"]![key] = after["s_options"]![key]!.DeepClone();
        }

        var oldQueue = before["driver-commands"]!.AsObject();
        var nextQueue = after["driver-commands"]!.AsObject();
        var allowed = new JsonObject();
        int count = 0;
        foreach (var row in edited.GetProperty("driver-commands").EnumerateObject())
        {
            if (row.Name == "drivercommands.repeat")
            {
                if (!IsFlag(row.Value)) throw new InvalidDataException("Driver Schedule repeat requires an original Boolean tag.");
                allowed.Add(row.Name, nextQueue[row.Name]!.DeepClone());
                continue;
            }
            if (int.TryParse(row.Name, NumberStyles.None, CultureInfo.InvariantCulture, out _))
            {
                if (row.Name != count.ToString(CultureInfo.InvariantCulture) || ++count > 4096 ||
                    row.Value.ValueKind != JsonValueKind.Object ||
                    !row.Value.TryGetProperty("command", out var command) || command.ValueKind != JsonValueKind.Object ||
                    !command.TryGetProperty("kuid", out var kuid) || kuid.ValueKind != JsonValueKind.String ||
                    !command.TryGetProperty("version", out var version) || !version.TryGetInt32(out int revision) ||
                    row.Value.TryGetProperty("properties", out var properties) && properties.ValueKind != JsonValueKind.Object)
                    throw new InvalidDataException("Driver Schedule command is outside the original row layout.");
                ValidateDriverCommandKeys98([new(kuid.GetString()!, revision)]);
                allowed.Add(row.Name, nextQueue[row.Name]!.DeepClone());
                continue;
            }
            if (!oldQueue.TryGetPropertyValue(row.Name, out var old))
                throw new InvalidDataException("Driver Schedule command metadata is read-only.");
            allowed.Add(row.Name, old?.DeepClone());
        }
        foreach (var field in oldQueue.Where(field => field.Key.StartsWith("__", StringComparison.Ordinal)))
            if (!allowed.ContainsKey(field.Key)) allowed.Add(field.Key, field.Value?.DeepClone());
        before["driver-commands"] = allowed;
        if (!JsonNode.DeepEquals(before, after))
            throw new InvalidDataException("Driver Schedule changed a field outside its original editor.");

        static bool IsFlag(JsonElement value) => value.ValueKind == JsonValueKind.Array &&
            value.GetArrayLength() == 1 && value[0].TryGetInt32(out int word) && word is 0 or 1;
    }
}
#endif
