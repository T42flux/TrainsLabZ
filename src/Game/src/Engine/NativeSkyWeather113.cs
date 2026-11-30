using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public readonly record struct NativeSkyWeatherFrame113(Vector3 UpperSky, Vector3 MiddleSky,
    Vector3 FogColor, float WeatherBlend, float NightBlend, float StarsAlpha,
    Vector2 TextureOffset, float SunVisibility, float SunBaseSize);

/// <summary>Original25ed54 sky UV timer,26cd98 sky-colour producer and2685d4
/// star alpha law. Camera-centred desktop projection stays a presentation
/// adapter; source textures/mesh UVs and all three original colour slots remain.</summary>
public static class NativeSkyWeather113
{
    public static float StarsAlpha(float night, float weather)
    {
        if (night <= .3f) return 0;
        float value = MathF.Min((night - .3f) / .7f, 1f - weather);
        return Math.Clamp((int)(value * 255f), 0, 255) / 255f;
    }

    public static NativeSkyWeatherFrame113 Sample(NativeWorldEnvironmentSample111 original,
        float rain, float snow, float sourceCloudOffsetV)
        => SampleWithCamera113(original, rain, snow, sourceCloudOffsetV, 0);

    public static NativeSkyWeatherFrame113 SampleWithCamera113(NativeWorldEnvironmentSample111 original,
        float rain, float snow, float sourceCloudOffsetV, float sourceCameraX)
    {
        float ratio = WeatherPrecipitation113.RainFraction(rain);
        Vector3 upper = original.CloudColor113, middle = original.SkyColor113;
        Vector3 grey = new(1f + ratio * -.7f);
        if (ratio > .5f) upper = middle = grey;
        else if (rain > 0)
        {
            float blend = (ratio + .2f + ratio + .2f) - .4f;
            upper += (grey - upper) * blend;
            middle = upper + (grey - upper) * blend;
        }
        float weather = MathF.Max(rain, snow);
        // Original26eb20 writes absolute source camera X to sky13c.
        // Original268f80 applies that X*.0004 to BOTH U and V; sky140
        // receives camera Y but is not consumed by this source UV law.
        // Desktop camera X is the same absolute source axis, without sectors.
        float parallax = sourceCameraX * .0004f;
        Vector2 offset = new(.5f + parallax, sourceCloudOffsetV + parallax);
        float sunWeather = rain < .7f ? 1f + rain / -.7f : 0;
        float sun = (1f - original.NightFactor) * sunWeather;
        return new(upper, middle, original.FogColor, weather, original.NightFactor,
            StarsAlpha(original.NightFactor, weather), offset, sun, sunWeather * 100f);
    }
}
