namespace TrainzLab.Engine;

/// <summary>Persistent longitudinal state shared by the force and coupler
/// components. This is not a substitute for source-coordinate, manager,
/// resource or save ownership. The owning schedule supplies geometry and
/// control services; it must retain the actual world and manager list orders.</summary>
public sealed class NativeDccCoupledVehicle
{
    public required NativeMotionVehicle Coupler { get; init; }
    public NativeDccForcePipeline Force { get; init; } = new();
    public NativeControlEffort Effort { get; init; } = new();

    /// <summary>Commit changes current momentum only. PreviousMomentum remains
    /// the preceding force result so DCC can observe the coupler's feedback.</summary>
    public void AdoptCommittedMomentum() => Force.Motion.Momentum = Coupler.MomentumKgMps;

    public void PublishForceMomentum() => Coupler.MomentumKgMps = Force.Motion.Momentum;
}

public static class NativeDccCoupledState
{
    /// <summary>Original 0x4139ec order: all predictions, 30 ordered constraint
    /// and correction passes, then all commits. Manager force updates follow
    /// this phase; do not run forces first or reset previous force momentum.</summary>
    public static void Move(IReadOnlyList<NativeDccCoupledVehicle> vehicles,
        float dt, Action<NativeMotionVehicle, double> advance,
        Func<NativeMotionVehicle, double, double>? movementFilter = null,
        Action<NativeDccCoupledVehicle>? afterCommit = null,
        Action? beforeCommits = null,
        Action<NativeDccCoupledVehicle,double,float>? physicsCommit = null)
    {
        var motion = new NativeMotionVehicle[vehicles.Count];
        for (int i = 0; i < vehicles.Count; i++)
        {
            vehicles[i].PublishForceMomentum();
            motion[i] = vehicles[i].Coupler;
        }
        NativeCouplerMotion.Solve(motion, dt);
        beforeCommits?.Invoke();
        // build93-fix1: Commit invokes its physics callback synchronously, so one
        // delegate per call (reading the current vehicle) replaces one per vehicle.
        NativeDccCoupledVehicle? current93 = null;
        Action<NativeMotionVehicle,double,float> commit93 = (_,momentum,time)=>{current93!.AdoptCommittedMomentum();physicsCommit?.Invoke(current93,momentum,time);};
        for (int i = 0; i < vehicles.Count; i++)
        {
            var vehicle = vehicles[i]; current93 = vehicle;
            NativeCouplerMotion.Commit(vehicle.Coupler, dt, advance, movementFilter, commit93);
            vehicle.AdoptCommittedMomentum();
            afterCommit?.Invoke(vehicle);
        }
    }

    // Force publication and every commit/callback stay on the owning thread.
    internal static void MoveParallel24(IReadOnlyList<NativeDccCoupledVehicle> vehicles,
        NativeParallelCouplerSolver24 solver, NativeMotionVehicle[] motion,
        float dt, Action<NativeMotionVehicle, double> advance,
        Func<NativeMotionVehicle, double, double>? movementFilter = null,
        Action<NativeDccCoupledVehicle>? afterCommit = null,
        Action? beforeCommits = null,
        Action<NativeDccCoupledVehicle,double,float>? physicsCommit = null)
    {
        for (int i = 0; i < vehicles.Count; i++)
        {
            vehicles[i].PublishForceMomentum();
            motion[i] = vehicles[i].Coupler;
        }
        solver.Solve(motion, dt);
        beforeCommits?.Invoke();
        // build93-fix1: Commit invokes its physics callback synchronously, so one
        // delegate per call (reading the current vehicle) replaces one per vehicle.
        NativeDccCoupledVehicle? current93 = null;
        Action<NativeMotionVehicle,double,float> commit93 = (_,momentum,time)=>{current93!.AdoptCommittedMomentum();physicsCommit?.Invoke(current93,momentum,time);};
        for (int i = 0; i < vehicles.Count; i++)
        {
            var vehicle = vehicles[i]; current93 = vehicle;
            NativeCouplerMotion.Commit(vehicle.Coupler, dt, advance, movementFilter, commit93);
            vehicle.AdoptCommittedMomentum();
            afterCommit?.Invoke(vehicle);
        }
    }
}
