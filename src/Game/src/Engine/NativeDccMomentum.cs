namespace TrainzLab.Engine;

/// <summary>State owned by original TrainCarPhysicsDCC (0x89b9c0), in
/// momentum units. The shared-speed gameplay adapter also uses its arithmetic;
/// authoritative per-car world ownership remains a separate integration.</summary>
public sealed class NativeDccMomentum
{
    public double Momentum { get; set; }
    public double PreviousMomentum { get; set; }
    public double Load { get; set; } = 1;
    public double ControlImpulse { get; set; }
    public bool Inactive { get; set; }

    public void Update(double mass, float handle, float maximumSpeed,
        float accelerationLbf, float decelerationLbf, float dt, byte stopRequest,
        Func<bool> disabled, Func<int> reverser, Func<bool> bounded,
        Action<float> automaticBrake)
    {
        if (!(mass > 0)) return;
        Inactive = false;
        // A stop request bypasses the disabled-vehicle query, not this update.
        if (stopRequest == 0 && disabled()) return;
        double previous = PreviousMomentum;
        double externalForce = (Momentum - previous) / dt;
        Momentum = previous;
        double target = (double)(float)(handle * handle) * mass * maximumSpeed;
        double down = (decelerationLbf / mass) * 4.448;
        double up = (accelerationLbf / mass) * 4.448;
        int direction = reverser();
        if (direction == 0) target = -target;
        else if (direction != 2) target = 0;

        // Keep the original separate multiplication and addition order.
        Load = ((externalForce * 4) / mass) * .2 + Load * .8;
        // The original ARM PL/LE tests also clamp an unordered result to 1.
        if (!(Load < 0)) { if (!(Load > 1)) Load = 1; }
        else if (Load >= -1) Load = -1;
        if (target < 0)
        {
            if (previous > 0) { if (Load > 0) down /= Load; }
            else if (Load >= 0) up /= Load;
            else down /= -Load;
        }
        else if (previous > 0)
        {
            if (Load > 0) down /= Load;
            else up /= -Load;
        }
        else if (Load < 0) down /= -Load;

        double delta = target - previous;
        Momentum = target;
        if (!bounded())
        {
            bool release = Math.Abs(target) >= Math.Abs(previous) - mass * 2.235
                && target / previous > 0
                && Math.Abs(target / mass) > .20000000298023224;
            automaticBrake(release ? 0 : 2);
            // Only the lower-target release branch resets the adjusted rate.
            if (release && Math.Abs(target) < Math.Abs(previous))
                down = (decelerationLbf / mass) * 4.448;
        }
        // This threshold compares raw momentum, not speed times mass.
        if (Math.Abs(previous) < .10000000149011612)
        {
            double increase = (up * dt) * mass;
            if (increase < delta) Momentum = previous + increase;
            double decrease = ((-up) * dt) * mass;
            if (decrease > delta) Momentum = previous - (up * dt) * mass;
        }
        else if (previous > 0)
        {
            double increase = (up * dt) * mass;
            if (increase < delta) Momentum = previous + increase;
            double decrease = ((-down) * dt) * mass;
            if (decrease > delta) Momentum = previous - (down * dt) * mass;
        }
        else
        {
            double decrease = ((-up) * dt) * mass;
            if (decrease > delta) Momentum = previous - (up * dt) * mass;
            double increase = (down * dt) * mass;
            if (increase < delta) Momentum = previous + increase;
        }
        direction = reverser();
        if (direction == 0 && delta < 0) ControlImpulse -= delta;
        else if (direction == 2 && delta > 0) ControlImpulse += delta;
        PreviousMomentum = Momentum;
    }
}
