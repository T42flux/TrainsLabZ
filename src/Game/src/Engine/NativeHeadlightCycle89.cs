namespace TrainzLab.Engine;

/// <summary>Driver button cycle over the existing native cab setting: power
/// and highbeam remain owned by SetNativeEngineSetting and its member router.</summary>
public static class NativeHeadlightCycle89
{
    public static float NextSetting(bool power,bool highbeam)
        => !power ? .5f : !highbeam ? 1f : 0f;
    public static string Label(bool power,bool highbeam)
        => !power ? "off" : highbeam ? "high" : "dim";
}
