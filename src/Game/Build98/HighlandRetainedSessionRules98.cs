using System.Text.Json;
using TrainzLab.Engine.Surveyor.EditorIntegration;

namespace TrainzLab.Engine;

internal static class HighlandRetainedSessionRules98
{
    internal const string ControlAsset = "-16:2030:127";
    internal const string TimeAsset = "-25:889:127";
    internal const string WeatherAsset = "-25:960:127";

    internal static bool Applies(SurveyorAuthoringDocument93 document) =>
        Matches(document.RouteId, document.SessionId, document.SourceSha256) && document.RuleGraph is null;

    internal static bool Matches(string route, string session, string profileSha) =>
        route == HighlandProfile4Placement98.RouteKuid && session == HighlandProfile4Placement98.ProfileKuid &&
        profileSha == HighlandProfile4Placement98.ProfileSha;

    internal static bool Editable(SurveyorRule93? rule) =>
        rule?.Kuid is ControlAsset or TimeAsset or WeatherAsset or HighlandRetainedDriverCommands98.Asset;

    internal static void Validate(SurveyorRule93 original, SurveyorRule93 edited)
    {
        var before = original.Instance.EnumerateObject().ToArray();
        var after = edited.Instance.EnumerateObject().ToArray();
        if (!before.Select(row => row.Name).SequenceEqual(after.Select(row => row.Name), StringComparer.Ordinal))
            throw new InvalidDataException("The retained Highland rule field layout changed.");

        bool commandRule = original.Kuid == HighlandRetainedDriverCommands98.Asset;
        if (commandRule) HighlandRetainedDriverCommands98.Validate(original.Instance, edited.Instance);
        for (int index = 0; index < before.Length; ++index)
        {
            string property = before[index].Name;
            JsonElement value = after[index].Value;
            if (commandRule && property is ("commands" or "drivercommandrule.modified")) continue;
            if (Maximum(original.Kuid, property) is { } maximum)
            {
                if (value.ValueKind != JsonValueKind.Array || value.GetArrayLength() != 1 ||
                    value[0].ValueKind != JsonValueKind.Number || !value[0].TryGetInt32(out int mode) ||
                    mode < 0 || mode > maximum)
                    throw new InvalidDataException("Invalid retained Highland rule setting: " + property);
            }
            else if (!JsonSerializer.SerializeToUtf8Bytes(before[index].Value).AsSpan()
                         .SequenceEqual(JsonSerializer.SerializeToUtf8Bytes(value)))
                throw new InvalidDataException("The retained Highland rule field is immutable: " + property);
        }
    }

    private static int? Maximum(string kuid, string property) => (kuid, property) switch
    {
        (ControlAsset, SessionModeRules98.ControlField) => 2,
        (TimeAsset, "timeraterule.hour") => 23,
        (TimeAsset, "timeraterule.mins") => 59,
        (TimeAsset, "timeraterule.rate") => EnvironmentClock.NativeRateMultipliers.Length,
        (WeatherAsset, "weatherrule.type") => 7,
        (WeatherAsset, "weatherrule.changeability") => 2,
        _ => null
    };
}
