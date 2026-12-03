namespace TrainzLab.Engine;

internal static class ClassicRoadTrafficMotion98
{
    internal const float MinimumSpawnSeparation = 25f;
    internal const int LastEligiblePopulation = 50;

    internal static (float Minimum, float Maximum) DelayRange(float rate) => (rate, 3f * rate);

    internal static (float Minimum, float Maximum) SeedArcRange(float length) => (.3f * length, .7f * length);

    internal static (float Minimum, float Maximum) SpeedRange(float sourceSpeed) =>
        (.8f * sourceSpeed, 1.1f * sourceSpeed);

    internal static float LaneOffset(bool driveOnRight) => driveOnRight ? -1.7f : 1.7f;

    // TS12 0x404c61..0x404cd8 advances an unobstructed CarObject toward
    // its desired speed, then 0x404160..0x4041a2 passes signed travel to TrackPosition.
    internal static (float Speed, float Distance) AdvanceFree(float current, float desired, float seconds)
    {
        float speed = current + seconds * MathF.Max(desired - current, 1f);
        if (speed < .05f) speed = 0f;
        speed = MathF.Min(speed, desired);
        return (speed, speed * seconds);
    }

    // When blocked by a crossing or the car in front, the same manager uses
    // 0x404f60. Distance here is the clearance after the caller's stop margin.
    internal static float ApproachStop(float current, float desired, float clearance, float seconds)
    {
        if (clearance < 1f && current > 5f) return 0f;
        if ((current == 0f || clearance / current > 5f) && clearance > 5f)
            return MathF.Min(desired, current + seconds * MathF.Max(desired - current, .5f));
        return MathF.Max(0f, current - current * current / (2f * clearance) * seconds);
    }
}
