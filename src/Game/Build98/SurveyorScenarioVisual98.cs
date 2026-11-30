using System.Text.Json;
using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private static (Vector4 Colour, float Duration) ReadAuthoredFade98(JsonElement properties)
    {
        float Percentage(string key, int fallback)
        {
            double value = CompiledSessionProperties83.Number(properties, key, fallback);
            // The original property loader replaces out-of-range values with the constructor defaults.
            return (value is >= 0 and <= 100 ? (float)value : fallback) / 100f;
        }
        return (new(Percentage("red", 0), Percentage("green", 0), Percentage("blue", 0), Percentage("alpha", 100)),
            (float)CompiledSessionProperties83.Number(properties, "time"));
    }

    private CompiledSessionEffectResult83 ApplyAuthoredFade98(JsonElement properties)
    {
        var fade = ReadAuthoredFade98(properties);
        float duration = Math.Max(0, fade.Duration);
        StartCompiledFade83(fade.Colour, duration);
        return new(true, WaitSeconds: duration);
    }
}
