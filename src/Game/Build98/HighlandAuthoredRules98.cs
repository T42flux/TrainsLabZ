namespace TrainzLab.Engine;

internal static class HighlandAuthoredRules98
{
    internal const string EditorSourceFile = "authored-rules.json";
    internal const string EditorSourceSha = "2690bdc6d632e3b497eaf09be50a9c6f8f1e0b9c2336823271c5f02c17ace4d1";
    internal const string TimeClass = "TimeRateRule";
    internal const string WeatherClass = "WeatherRule";
    internal const string TimeSha = "efac59009e8b34fc190fad26cab4ece85e98dc096551d289228e36d351b9b82a";
    internal const string WeatherSha = "55ada5ff3ee2298c60d70f1ed3764d5d851279c98d5cbd53ab2c5ec3d64b0d33";

    internal static bool SourceLibrary(string className, string? sha) =>
        (className, sha) is (TimeClass, TimeSha) or (WeatherClass, WeatherSha);

    internal static bool SourceRule(CompiledSessionRuleDescriptor83 rule) =>
        (rule.ScriptClass, rule.ResolvedScriptAsset, rule.LibraryScript, rule.LibrarySha256) is
            (TimeClass, "-25:889:127", "timeraterule.gs", TimeSha) or
            (WeatherClass, "-25:960:127", "weatherrule.gs", WeatherSha) or
            (SessionModeRules98.ControlClass, "-16:2030:127", "behaviour.gs",
                "909cd7c8c900d8740ac237aa2b0a3e93c20e399e042c11998017b0c096d7d475");

    // Original TimeRateRule splits the two offsets at noon. GS floating
    // operations round to binary32 after each division and addition.
    internal static float TimeFraction(int hour, int minutes) =>
        hour < 12 ? .5f + hour / 24f + minutes / 1440f : (hour - 12) / 24f + minutes / 1440f;
}
