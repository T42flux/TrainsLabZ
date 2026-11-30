namespace TrainzLab.Engine;

public sealed class NativeDccForceSpec
{
    public double Mass { get; set; }
    public float MaximumSpeed { get; init; }
    public float Acceleration { get; init; }
    public float Deceleration { get; init; }
    public double Axles { get; init; }
    public double Surface { get; init; }
    public double MovingFriction { get; init; }
    public double AirDrag { get; init; }
}

/// <summary>Recovered EngineControls force phase: grade (0x89b710),
/// resistance (0x89b850), DCC (0x89b9c0), then resistance application
/// (0x89b698). Query/curvature services remain owned by the vehicle graph.
/// This component does not take authority from the shared-speed live mover.</summary>
public sealed class NativeDccForcePipeline
{
    public NativeDccMomentum Motion { get; } = new();
    public double ResistanceForce { get; set; }
    /// <summary>Original89bf38/89a338 initializes inherited38/40 to zero.
    /// The recovered DCC phases retain those stores while updating the distinct
    /// momentum/control208/resistance68/load70 fields. Realistic owners expose
    /// their own requested/applied forces and must not be read in DCC mode.</summary>
    public double SourceRequestedForce=>0d;
    public double SourceAppliedForce=>0d;

    public void Step(NativeDccForceSpec spec, NativeBrakeControls controls,
        NativeDccGradeOwner gradeOwner, float handle, double gradient, float dt,
        bool controlOrientation, byte stopRequest, Func<double> curveDegrees,
        Func<bool> disabled, Func<bool> bounded, Action<string>? phase = null)
        => Step(spec, controls, handle, gradient, dt, controlOrientation,
            stopRequest, gradeOwner.QueryPoweredCount, () => gradeOwner.QueryHold() != 0,
            curveDegrees, disabled, bounded, phase);

    public void Step(NativeDccForceSpec spec, NativeBrakeControls controls,
        float handle, double gradient, float dt, bool controlOrientation,
        byte stopRequest, Func<int> gradeMode, Func<bool> gradeHold,
        Func<double> curveDegrees, Func<bool> disabled, Func<bool> bounded,
        Action<string>? phase = null)
    {
        phase?.Invoke("grade");
        ApplyGrade(spec.Mass, gradient, dt, handle, gradeMode, gradeHold);
        phase?.Invoke("resistance");
        ComputeResistance(spec,curveDegrees);
        phase?.Invoke("dcc");
        Motion.Update(spec.Mass, handle, spec.MaximumSpeed, spec.Acceleration,
            spec.Deceleration, dt, stopRequest, disabled,
            () => NativeMovementStopReceiver.Reverser(controls.Reverser,
                controlOrientation, stopRequest), bounded, controls.RequestTrainHandle);
        phase?.Invoke("apply-resistance");
        ApplyResistance(dt);
    }

    // Public phase for the complete engine-control owner; Step uses this same
    // implementation so it cannot drift from the ordered per-car consumer.
    public void ComputeResistance(NativeDccForceSpec spec,Func<double> curveDegrees)
    {
        if (spec.Mass > 0)
        {
            // Keep the native producer's individual multiply/add order.
            double tons = spec.Mass / 907.2;
            double mph = Math.Abs((float)(Motion.Momentum / spec.Mass)) * 2.237;
            double value = spec.Axles * 29;
            value += tons * 1.3;
            double moving = tons * spec.MovingFriction;
            double air = spec.AirDrag * spec.Surface;
            value += mph * moving;
            air = mph * air;
            value += mph * air;
            double curve = curveDegrees();
            double scale = mph > 2 * .474 ? .800000011920929 : 1;
            scale *= tons;
            value += curve * scale;
            value += 0; // The original retains this add, including zero signs.
            value = (value / tons) / 91.2;
            ResistanceForce = (value * .474) * spec.Mass;
        }
    }

    public void ApplyGrade(double mass, double gradient, float dt, float handle,
        Func<int> mode, Func<bool> hold)
    {
        if (mode() > 0 && hold() && MathF.Abs(handle) <
            BitConverter.UInt32BitsToSingle(0x3c23d70a)) return;
        double delta = (double)(-dt) * gradient;
        delta *= mass;
        Motion.Momentum += delta * 9.8;
    }

    public void ApplyResistance(double dt)
    {
        double decrement = dt * ResistanceForce;
        double momentum = Motion.Momentum;
        if (momentum > 0)
            momentum = decrement > momentum ? 0 : momentum - decrement;
        else
            momentum = momentum > -decrement ? 0 : decrement + momentum;
        // The consumer publishes both stores. No positive-force clamp is added.
        Motion.Momentum = momentum;
        Motion.PreviousMomentum = momentum;
    }
}
