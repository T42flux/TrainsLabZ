namespace TrainzLab.Engine;

/// <summary>Enginespec load 0x5db884..0x5db8cc: legacy limits are
/// converted before the DCC controller consumes them. This is asset-version
/// handling, independent of locomotive type and consist weight.</summary>
internal static class NativeEngineLimits
{
    public const float MissingBuild=1.3f; // original asset producer 0x7c239c
    public static float Acceleration(float raw,float build) => Convert(raw,build,6000f);
    public static float Deceleration(float raw,float build) => Convert(raw,build,10000f);
    private static float Convert(float raw,float build,float threshold)
        => (int)(build*100f)<(int)(2.8f*100f) && raw<threshold ? raw*4.5f : raw;
}
