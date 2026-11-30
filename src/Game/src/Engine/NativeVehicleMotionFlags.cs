namespace TrainzLab.Engine;

/// <summary>The two speed-dependent flag bytes the first post callback clears at its tail
/// (native 0x557a14): after every other branch it reads the physics owner's momentum/mass
/// and, when the absolute speed exceeds 1.0 m/s, stores 0 to vehicle +0xc10 and +0xc11.
///
/// The captured cars have both bytes 0 (they are parked, speed 0, so the clear is a no-op in
/// the capture); the setting producer of these flags is a separate owner and is not claimed
/// here. This class models exactly the decoded clear so the post path can use it without
/// inventing a flag meaning.</summary>
public sealed class NativeVehicleMotionFlags
{
    /// <summary>The decoded speed threshold: strictly greater than 1.0 m/s.</summary>
    public const double ClearSpeedThreshold = 1.0;

    /// <summary>vehicle +0xc10.</summary>
    public byte FlagC10 { get; set; }

    /// <summary>vehicle +0xc11.</summary>
    public byte FlagC11 { get; set; }

    /// <summary>The decoded tail: clears both bytes when |speed| exceeds the threshold.
    /// Returns true when the clear happened.</summary>
    public bool PublishSpeed(double speedMetresPerSecond)
    {
        if (!double.IsFinite(speedMetresPerSecond))
            throw new ArgumentOutOfRangeException(nameof(speedMetresPerSecond),
                "The post callback only sees a finite derived speed.");
        if (!(Math.Abs(speedMetresPerSecond) > ClearSpeedThreshold))
            return false;
        FlagC10 = 0;
        FlagC11 = 0;
        return true;
    }
}
