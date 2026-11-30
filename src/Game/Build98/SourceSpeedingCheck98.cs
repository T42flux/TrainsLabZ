namespace TrainzLab.Engine;

internal static class SourceSpeedingCheck98
{
    internal const string ToleranceTag = "speedingcheck.overspeedtolerance";
    internal const string UnitsTag = "speedingcheck.units";
    internal const float DefaultTolerance = 5f * .447f;

    private static float UnitScale(int units) => units switch { 1 => .278f, 2 => .447f, _ => 1f };

    internal static float DisplayedTolerance(float metresPerSecond, int units) => metresPerSecond / UnitScale(units);
    internal static float StoredTolerance(float displayed, int units) => displayed * UnitScale(units);
    internal static int NextUnits(int units) => unchecked(units + 1) % 3;

    internal static bool IsSpeeding(float velocity, float advisory, float limit, float tolerance)
    {
        float threshold = MathF.Abs(velocity) - tolerance;
        return advisory > .1f && MathF.Abs(advisory) < threshold || limit < threshold;
    }
}
