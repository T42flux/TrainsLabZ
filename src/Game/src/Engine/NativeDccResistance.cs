namespace TrainzLab.Engine;

/// <summary>DCC rolling/curve consumer 0x89b850, separate from base grade
/// accumulation and realistic cab resistance. Arguments retain native units.</summary>
internal static class NativeDccResistance
{
    internal static double Force(double mass, double speed, int axles, double surface,
        double movingFriction, double airDrag, double curveDegrees = 0)
    {
        if (mass <= 0) return 0;
        double tons = mass / 907.2;
        double mph = Math.Abs((float)speed) * 2.237;
        double curveScale = mph > 2 * .474 ? .800000011920929 : 1;
        double resistance = 29 * axles + 1.3 * tons + mph * tons * movingFriction
            + mph * mph * surface * airDrag + curveScale * tons * curveDegrees;
        return resistance / tons / 91.2 * .474 * mass;
    }

    /// <summary>0x89b698: opposing resistance never pushes momentum through zero.</summary>
    internal static double Apply(double speed, double mass, double force, double dt)
    {
        double decrement = Math.Max(0, force) * dt / mass;
        return speed > 0 ? Math.Max(0, speed - decrement) : Math.Min(0, speed + decrement);
    }
}
