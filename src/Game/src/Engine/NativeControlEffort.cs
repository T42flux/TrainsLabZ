namespace TrainzLab.Engine;

/// <summary>The later EngineControls effort publication (0x897360–0x8973f8).
/// PreviousElapsed is the retained +0x228 interval, not the current tick. The
/// two impulses are cleared after publication, even when dt is nonpositive.
/// Pneumatic valves and throttle-handle production remain separate owners.</summary>
public sealed class NativeControlEffort
{
    public double SecondaryImpulse { get; set; }
    public double SmoothedForce { get; set; }
    public double SmoothedSecondary { get; set; }
    public float PreviousElapsed { get; set; }

    public void Publish(NativeDccMomentum motion, float dt)
    {
        if (PreviousElapsed > 0)
        {
            double elapsed = PreviousElapsed;
            double primary = motion.ControlImpulse / elapsed;
            double secondary = SecondaryImpulse / elapsed;
            primary *= .10000000149011612;
            secondary *= .10000000149011612;
            SmoothedForce = primary + SmoothedForce * .8999999761581421;
            SmoothedSecondary = secondary + SmoothedSecondary * .8999999761581421;
        }
        if (dt > 0) PreviousElapsed = dt;
        motion.ControlImpulse = 0;
        SecondaryImpulse = 0;
    }
}
