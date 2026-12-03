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

    // TS12 0x4057e0 and 0x40428d pass the road datum plus 0.22 m through the 0x6b2810 setter.
    internal static float RoadPoseHeight(float grounded, float minimum, float maximum)
    {
        float height = grounded + .22f;
        double centimetres = Math.Floor((double)height * 100.0 + .5);
        return Math.Clamp((float)(centimetres * .01f), minimum, maximum);
    }

    // TS12 0x404c61..0x404cd8 advances an unobstructed CarObject toward
    // its desired speed, then 0x404160..0x4041a2 passes signed travel to TrackPosition.
    internal static (float Speed, float Distance) AdvanceFree(float current, float desired, float seconds)
    {
        float speed = current + seconds * MathF.Max(desired - current, 1f);
        if (speed < .05f) speed = 0f;
        speed = MathF.Min(speed, desired);
        return (speed, speed * seconds);
    }

    // TS12 0x405040 chooses a reaction from the current time headway.
    internal static float FollowSpeed(float current, float desired, float gap, float seconds)
    {
        float headway = gap / current;
        if (headway < 1f)
            current -= MathF.Max(.25f * current, 4f) * seconds;
        else if (headway < 1.6f)
            current -= MathF.Max(.1f * current, 2f) * seconds;
        else if (headway >= 2f)
            current += MathF.Max(desired - current, 2f) * seconds;
        return Math.Clamp(current, 0f, desired);
    }

    // TS12 0x4044c4..0x40465e is the regular-road pass. Freeway lane
    // numbers use a separate receiver and stay outside this profile.
    internal static (float Speed, float Progress, float Lateral, bool Complete) AdvancePass(
        float current, float desired, float targetDesired, float progress, float seconds, float gapSquared, float lateral)
    {
        progress += .1f * seconds;
        float target = progress > .2f && progress < .6f ? 1.5f * targetDesired : desired;
        current += (target - current) * seconds;
        if (progress > .5f && gapSquared < 64f)
            progress = progress < .6f ? .5f : .5f - (progress - .5f);
        bool complete = progress >= 1f;
        if (complete) progress = 0f;
        return (current, progress, lateral * MathF.Cos(progress * 6.28f), complete);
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
