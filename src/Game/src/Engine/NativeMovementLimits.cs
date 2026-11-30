namespace TrainzLab.Engine;

/// <summary>Cached directional admission from original 0x53aa78. This filter
/// consumes existing +0xb6c/+0xb6d and +0xb70/+0xb80 limits; it does not produce
/// signal, collision or coupler limits. Stops and violations have distinct
/// owning receivers, and a violation retains the requested movement.</summary>
public sealed class NativeMovementLimits
{
    public bool FrontEnabled { get; set; }
    public bool RearEnabled { get; set; }
    public double FrontRemaining { get; set; }
    public double RearRemaining { get; set; }
    public float FrontSpeed { get; set; }
    public float RearSpeed { get; set; }
    public float CurrentSpeed { get; set; }

    public double Filter(double delta, Action<bool> stop, Action<bool> violation)
        => Filter(delta, (Stop: stop, Violation: violation),
            static (actions, rear) => actions.Stop(rear), static (actions, rear) => actions.Violation(rear));

    internal double Filter<TState>(double delta, TState state,
        Action<TState, bool> stop, Action<TState, bool> violation)
    {
        FrontRemaining -= delta;
        RearRemaining += delta;
        if (FrontEnabled && delta > 0 && delta > FrontRemaining)
        {
            if (FrontSpeed > CurrentSpeed)
            {
                double admitted = FrontRemaining < 0 ? 0 : FrontRemaining;
                stop(state, false);
                return admitted;
            }
            violation(state, false);
            return delta;
        }
        if (RearEnabled && delta < 0 && RearRemaining < -delta)
        {
            if (-CurrentSpeed < RearSpeed)
            {
                double admitted = -RearRemaining;
                if (admitted > 0) admitted = 0;
                stop(state, true);
                return admitted;
            }
            violation(state, true);
        }
        return delta;
    }
}
