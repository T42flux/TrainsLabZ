namespace TrainzLab.Engine;

/// <summary>Shared-speed application adapter around original per-car
/// TrainCarPhysicsDCC::Update (0x89b9c0). This adapter does not supply
/// native world force ordering or independent vehicle velocity ownership.</summary>
internal static class NativeDccController
{
    internal static float AutomaticBrakeHandle(double speed,float handle,int reverser,float maxSpeed)
    {
        double target=(float)(handle*handle)*maxSpeed*(reverser==0?-1:reverser==2?1:0);
        return AutomaticBrakeForTarget(speed,target);
    }
    private static float AutomaticBrakeForTarget(double speed,double target)
        =>Math.Abs(target)>=Math.Abs(speed)-2.235 && target/speed>0 &&
          Math.Abs(target)>.20000000298023224?0:2;
    internal static float SmoothHandle(float previous, float input, float rate, float dt)
    {
        // EngineControls 0x897324..38 divides dt by binary32 0.03,
        // loaded from 0x897558. The independent-brake 1/32 scale is unrelated.
        float blend = Math.Min(1, 1 - MathF.Pow(1 - Math.Clamp(rate, 0, 1), dt / .03f));
        return previous + (Math.Clamp(input, 0, 1) - previous) * blend;
    }

    internal static double Step(double speed, float handle, int reverser, double mass,
        float maxSpeed, float maxAccelLbf, float maxDecelLbf, double externalAcceleration,
        ref double load, float dt, bool bounded = true, Action<float>? automaticBrake = null)
    {
        if (mass <= 0 || dt <= 0) return speed;
        // The application's force sum is expressed as acceleration. Translate
        // it to the two momentum stores consumed by the recovered component;
        // retain the original subtraction/division and rate operation order.
        var state = new NativeDccMomentum {
            PreviousMomentum = speed * mass,
            Momentum = (speed + externalAcceleration * dt) * mass,
            Load = load
        };
        state.Update(mass, handle, maxSpeed, maxAccelLbf, maxDecelLbf, dt, 0,
            () => false, () => reverser, () => bounded,
            value => automaticBrake?.Invoke(value));
        load = state.Load;
        return state.Momentum / mass;
    }
}
