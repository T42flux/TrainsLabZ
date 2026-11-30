namespace TrainzLab.Engine;

/// <summary>Realistic core 0x89c558/0x89c740. Native Vehicle callbacks
/// supply the traction limit; the script adhesion percentage is obsolete.</summary>
public static class NativeWheelSlip
{
    public static float Apply(VehiclePhysicsState state, float requestedN,
        float momentum, float limitN, bool sanding, float dt)
    {
        double limit = Math.Max(0, limitN) * (sanding ? (double)1.1f : 1);
        if (!state.Slipping && Math.Abs(requestedN) > limit) state.Slipping = true;
        else if (state.Slipping && Math.Abs(requestedN) < limit * (double).8f &&
                 (double)requestedN * momentum >= -1) state.Slipping = false;
        state.SlipRecovery = state.Slipping ? 1 : Math.Max(0, state.SlipRecovery - dt);
        double effective = limit * ((1 - state.SlipRecovery) + .25 * state.SlipRecovery);
        return (float)Math.Clamp((double)requestedN, -effective, effective);
    }
}
