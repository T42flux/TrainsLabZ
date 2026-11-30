namespace TrainzLab.Engine;

/// <summary>The first post callback's speed/creep publication (native 0x557a14).
///
/// Decoded structure and constants read from the shipped image:
///
///  * when the member has no motion owner the callback publishes 0 to vehicle +0xb0c and
///    +0xb10 and returns;
///  * otherwise it publishes the derived speed when the new speed differs from the stored one
///    by more than **0.3** m/s, or when the new magnitude is below **0.1** m/s; it stores the
///    speed at +0xb0c and its magnitude at +0xb10;
///  * then (with a two-entry axle list, which every captured car has) it forms
///    `(axleA - axleB) * magnitude * -0.05 * wheelFactor`, clamps that to `[-0.1, 0.1]` and
///    smooths vehicle +0x4f8 toward it with the frame's dt (dt clamped to at most 1).
///
/// Constants are the captured values: 0.3, 0.1, -0.05, -0.1 and the +0xb58 wheel factor.
/// The semantic name of +0x4f8 is not claimed; the arithmetic is the decode.</summary>
public sealed class NativeVehiclePostSpeed
{
    /// <summary>vehicle +0xb0c: the published speed.</summary>
    public float PublishedSpeed { get; private set; }

    /// <summary>vehicle +0xb10: the published magnitude.</summary>
    public float PublishedMagnitude { get; private set; }

    /// <summary>vehicle +0x4f8: the smoothed axle-difference value.</summary>
    public float SmoothedValue { get; private set; }

    /// <summary>vehicle +0xb58: the wheel factor used by the smoothing formula.</summary>
    public float WheelFactor { get; set; }

    public const float ChangeThreshold = 0.3f;
    public const float MagnitudeThreshold = 0.1f;
    public const float DifferenceScale = -0.05f;
    public const float SmoothingClamp = 0.1f;

    /// <summary>No motion owner: the callback publishes zero and returns.</summary>
    public void PublishMissing()
    {
        PublishedSpeed = 0f;
        PublishedMagnitude = 0f;
    }

    /// <summary>Publish the derived speed, then smooth the axle difference toward its
    /// clamped value with dt. Returns the value stored in +0x4f8.</summary>
    public float Publish(double derivedSpeed, float axleA, float axleB, float dt)
    {
        if (!double.IsFinite(derivedSpeed) || !float.IsFinite(axleA) || !float.IsFinite(axleB) ||
            !float.IsFinite(dt) || dt < 0)
            throw new ArgumentOutOfRangeException(nameof(derivedSpeed),
                "The post callback only publishes finite values and a nonnegative dt.");
        float speed = (float)derivedSpeed;
        float magnitude = Math.Abs(speed);
        if (Math.Abs(speed - PublishedSpeed) > ChangeThreshold || magnitude < MagnitudeThreshold)
        {
            PublishedSpeed = speed;
            PublishedMagnitude = magnitude;
        }
        float value = (axleA - axleB) * PublishedMagnitude * DifferenceScale * WheelFactor;
        value = Math.Clamp(value, -SmoothingClamp, SmoothingClamp);
        float step = Math.Min(dt, 1f);
        SmoothedValue = (1f - step) * SmoothedValue + value * step;
        return SmoothedValue;
    }
}
