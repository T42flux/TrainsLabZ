using OpenTK.Mathematics;

namespace TrainzLab.Engine;

internal sealed class NativeWindField98
{
    private readonly NativeWeatherVariation _direction = CreateVariation(.01f, wrap: true);
    private readonly NativeWeatherVariation _strength = CreateVariation(.5f, wrap: false);

    public Vector3 Vector { get; private set; }

    public void Advance(float dt, Func<float, float, float> originalRange)
    {
        _direction.Advance(dt, originalRange);
        _strength.Advance(dt, originalRange);
        // FXEnvironmental 0x26cd98 emits sine then cosine in Trainz's XY plane.
        float angle = _direction.Value * MathF.Tau;
        float magnitude = _strength.Value * 3f + 1f;
        Vector = new(MathF.Sin(angle) * magnitude, 0f, -MathF.Cos(angle) * magnitude);
    }

    private static NativeWeatherVariation CreateVariation(float rate, bool wrap)
    {
        var variation = new NativeWeatherVariation();
        variation.Restore(new(0f, 0f, 0f, rate, wrap, 0f));
        return variation;
    }
}
