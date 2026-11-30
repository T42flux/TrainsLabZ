using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>
/// Service brake handle positions, recovered from the original HUD script
/// comments (traincontrolshudlib.gs "train brake 0.0 .. 4.0 { release,
/// initial .. full application, emergency }").
/// </summary>
public enum TrainBrakeLevel
{
    Release = 0,
    Initial = 1,
    Partial = 2,
    Full = 3,
    Emergency = 4,
}

/// <summary>Per-vehicle live physics state (pipe/cylinder/independent brake,
/// coupler stress and the actual local gradient).</summary>
public sealed class VehiclePhysicsState
{
    public NativeProductInventory? Products {get;set;}
    internal Func<double>? NativeMassProvider;
    public double NativeMassKg=>NativeMassProvider?.Invoke()??Spec.MassKg;
    public required VehiclePhysicsSpec Spec { get; init; }
    /// <summary>Local brake pipe pressure, normalized 0 (empty) .. 1 (charged).</summary>
    public float Pipe { get; set; } = 1f;
    /// <summary>Automatic brake cylinder, normalized 0..1.</summary>
    public float Cylinder { get; set; }
    /// <summary>Independent (locomotive) brake cylinder, normalized 0..1.</summary>
    public float Independent { get; set; }
    /// <summary>+ tension, - compression, newtons (prototype from the net force).</summary>
    public float CouplerStressN { get; set; }
    /// <summary>Signed gradient along the direction of travel, per mille.</summary>
    public float GradientPermille { get; set; }
    public PneumaticBrake? Air { get; set; }
    /// <summary>Native Vehicle +0xb14: physical front=1, rear=2. This
    /// survives membership changes; diagnostic coupler stress cannot damage it.</summary>
    public int CouplerCapabilities { get; set; } = NativeCouplerUi119.ConstructorMask;
    /// <summary>Original Vehicle+b18, independent raw signed32 decoupling mask.
    /// Constructor526af0 writes3; source setter522b90 retains every input bit.</summary>
    public int DecouplerCapabilities {get;set;}=NativeCouplerUi119.ConstructorMask;
    /// <summary>Physical-end pneumatic gates (native +0x49c/+0x4cc).
    /// Separate from physical peers and damage/coupling capabilities. Fresh
    /// port placements use the captured enabled-end policy, including free
    /// ends; constructor/authoring producers are not inferred from this default.</summary>
    public byte FrontPipeConnected { get; set; } = 1;
    public byte RearPipeConnected { get; set; } = 1;
    public bool Slipping { get; set; }
    public float SlipRecovery { get; set; }
    /// <summary>Per-car DCC load feedback (native TrainCarPhysicsDCC core+0x70).
    /// Multi-engine consists keep one load per powered car; the native
    /// controller at 0x89b9c0 runs once per car.</summary>
    public double DccLoad = 1;
    public GameplayNativeForce NativeForce { get; } = new();
    /// <summary>Per-car rolling/drag resistance this substep (newtons), from
    /// the same section-2 terms that feed the consist totals.</summary>
    public float ResistanceN;
    /// <summary>Per-car gravity along travel this substep (newtons, + pushes
    /// the train forward). Applied exactly once in the consist net force.</summary>
    public float GradeN;
    /// <summary>Per-car pneumatic brake force this substep (newtons).</summary>
    public float PneumaticBrakeN;
    internal Func<double>? CurveQuery;
}

/// <summary>One train's authoritative physics state. Owned by <see cref="Train"/>;
/// speed/distance remain the single state the renderer, HUD and VM read.</summary>
public sealed class TrainPhysicsState
{
    public float Speed;
    public float TargetSpeed;
    public GameplayEngineControls EngineControls {get;}=new();
    public int ThrottleNotch;
    public int Reverser = 1;
    public TrainBrakeLevel TrainBrake = TrainBrakeLevel.Release;
    /// <summary>Unbounded DCC's shared controls-manager callback. Native values
    /// 0/2 are release/full service, applied to valves within the same substep.</summary>
    public TrainBrakeLevel? DccAutomaticBrake;
    public float IndependentBrake;
    /// <summary>0 traction, 1 neutral, 2 brake (Train.DYNAMIC_BRAKE_*).</summary>
    public int DynamicBrakeMode = 1;
    public float DynamicBrakeLevel;
    public bool Handbrake;
    /// <summary>Fresh exported placements are parked. Released by the first
    /// motion demand or an explicit handbrake command; saved independently.
    /// This is port initialization policy, not a recovered native constructor.</summary>
    public bool StartupParkingBrake;
    internal Action<bool>? SandingRequest;
    public bool Sanding
    {
        get=>EngineControls.Graph.State.Sanding!=0;
        set{if(SandingRequest is {} request)request(value);else EngineControls.Graph.State.Sanding=(byte)(value?1:0);}
    }
    public double DccLoad = 1;
    public float Pipe = 1f;

    public List<VehiclePhysicsState> Vehicles { get; } = new();

    // Derived consist totals (recomputed on bind/split/couple/load).
    public float MassKg;
    public float TractiveLimitN;
    public float DccBrakeLimitN;
    public float BrakeForceFullN;
    public float MaxSpeedMps = 100f / 3.6f;
    public bool HasTraction;
    public int PoweredCount;
    public int SoundOwnerIndex = -1;

    // Last substep diagnostics.
    public float LastTractionN;
    public float LastBrakeN;
    public float LastPneumaticBrakeN;
    public float LastResistanceN;
    public float LastGradeN;
    public float LastAccel;
    public float LastGradientPermille;
    public float LastIntegratorDt;
    public int SubSteps;
    public bool WheelSlip;
    public bool AdhesionClampEnabled;
    public float StaticHoldN;
    /// <summary>Per-car traction this substep, in consist order. Native
    /// TrainCarPhysicsDCC::Update (0x89b9c0) is per car; this keeps the split
    /// visible for the coupled orchestration tests.</summary>
    public readonly List<float> LastPerCarTractionN = new();
    /// <summary>+1/-1 when gravity beat the static hold and the train must roll
    /// in that travel-relative direction; 0 while held.</summary>
    public int RollawaySign;

    public float BrakeDecelMps2 => MassKg > 1e-3f ? BrakeForceFullN / MassKg : 0f;
    public float TractiveAccelMps2 => MassKg > 1e-3f ? TractiveLimitN / MassKg : 0f;
}

/// <summary>
/// The shared traction/inertia/resistance/brake model (P03/P04/P05) used by
/// every consumer (viewer, keyboard, HUD, VM and autopilot). Kept in one place
/// so no independent physics/render path can disagree about distance or speed.
///
/// Provenance of the shapes (details in findings.md):
///  - DCC bounded controller with per-consist acceleration limits derived
///    from each powered vehicle's engine "max-accel"/"max-decel" (native
///    TrainCarPhysicsDCC at 0x0089B9C0 applies exactly this per-car
///    target/limit scheme; the native 4.448 literal next to the limit math is
///    the lbs-force -> newton conversion used here).
///  - Cab resistance follows native 0x89c9a8's Davis/unit-conversion chain.
///    DCC rolling resistance follows its separate native 0x89b850 consumer.
///  - DCC powered engines use the complete original control/valve tick and
///    shared stores (EP and timed supply included); unpowered car valves use
///    that same manager. Remaining unpowered engine force and Cab dispatch,
///    original manager scheduling and vacuum producers remain unfinished.
///  - Native slip thresholds/recovery and DCC handle smoothing are ported.
///    Coupler forces are diagnostics; native slack/collision is unfinished.
///  - Integration is bounded fixed-step semi-implicit Euler: max 1/120 s per
///    substep and at most 0.5 s consumed per frame, so frame rate and hitches
///    cannot change the trajectory beyond the replay tolerance.
/// </summary>
public static class TrainPhysics
{
    public const float FixedStepSeconds = 1f / 120f;
    public const float MaxConsumeSeconds = 0.5f;
    public const int MaxSubSteps = 64;
    /// <summary>Rolling resistance scale: F = coefficient x mass x scale.
    /// Calibrated prototype (coefficient x mass gives newtons); the native
    /// rolling formula was not recovered - findings.md.</summary>
    public const float RollingScale = 1f;
    // Realistic physics gravity impulse at native 0x89c520 uses -9.8.
    public const float Gravity = 9.8f;
    public const float BrakeInitialFraction = 0.12f;
    public const float ServiceApplyPerSecond = 1.2f;
    public const float ServiceReleasePerSecond = 0.6f;
    public const float EmergencyApplyPerSecond = 6f;
    public const float IndependentApplyPerSecond = 3f;
    public const float PipeApplyPerSecond = 0.5f;
    public const float PipeReleasePerSecond = 0.3f;
    public const float EmergencyPipePerSecond = 3f;
    public const float DccTargetGainPerSecond = 2.5f;
    /// <summary>Speed safety bound above the consist limit (2x) so a runaway
    /// downhill train is still numerically bounded.</summary>
    public const float SpeedHardFactor = 2f;

    public static float ServiceFraction(TrainBrakeLevel level) => level switch
    {
        TrainBrakeLevel.Release => 0f,
        TrainBrakeLevel.Initial => 0.15f,
        TrainBrakeLevel.Partial => 0.5f,
        TrainBrakeLevel.Full => 0.85f,
        _ => 1f,
    };

    /// <summary>Recompute consist totals from the per-vehicle specs (mass,
    /// traction, braking, limit speed, sound owner). Safe to call any time.</summary>
    public static void Recompute(Train train)
    {
        TrainPhysicsState s = train.Physics;
        s.MassKg = 0f;
        s.TractiveLimitN = 0f;
        s.DccBrakeLimitN = 0f;
        s.BrakeForceFullN = 0f;
        float limit = 0f;
        s.PoweredCount = 0;
        s.SoundOwnerIndex = -1;
        for (int i = 0; i < train.Vehicles.Count; i++)
        {
            TrainVehicle v = train.Vehicles[i];
            VehiclePhysicsSpec spec = v.Spec ??=
                TrainPhysicsCatalog.Resolve(v.Name);
            s.MassKg += MathF.Max(spec.MassKg, 1f);
            if (spec.Powered && spec.Engine is { } e)
            {
                s.PoweredCount++;
                s.TractiveLimitN += e.MaxAccelN;
                s.DccBrakeLimitN += e.MaxDecelN;
                if (e.MaxSpeedMps > 0.1f &&
                    (limit <= 0f || e.MaxSpeedMps < limit))
                    limit = e.MaxSpeedMps;
                if (s.SoundOwnerIndex < 0)
                    s.SoundOwnerIndex = i;
            }
            float decel = spec.Engine?.MaxDecelN ?? 9000f * EngineData.LbfToN;
            s.BrakeForceFullN += decel;
        }
        s.MaxSpeedMps = limit > 0.1f ? limit : train.FallbackMaxSpeedMps;
        s.HasTraction = s.PoweredCount > 0 && s.TractiveLimitN > 0f;
        // Reservoirs belong to vehicle identities, including identical cars.
        s.Vehicles.Clear();
        var queryNetwork=train.Network;
        foreach (TrainVehicle vehicle in train.Vehicles)
        {
            var dynamics=vehicle.Dynamics??=new VehiclePhysicsState{Spec=vehicle.Spec};
            dynamics.CurveQuery??=()=>NativeCurveResistance.Sample(queryNetwork,vehicle.Pose);
            s.Vehicles.Add(dynamics);
        }
    }

    /// <summary>True when the cached consist totals are stale (vehicle list or
    /// resolved specs changed, e.g. a tool-built train that bypassed Bind).</summary>
    public static bool NeedsRecompute(Train train)
    {
        TrainPhysicsState s = train.Physics;
        if (s.Vehicles.Count != train.Vehicles.Count || s.MassKg <= 0f)
            return true;
        foreach (TrainVehicle v in train.Vehicles)
            if (v.Spec is null)
                return true;
        return false;
    }

    /// <summary>One bounded physics step for a train. <paramref name="targetSpeed"/>
    /// is the DCC/autopilot speed demand in m/s (null = no target demand).</summary>
    public static void Step(Train train, float? targetSpeed, float dt)
    {
        if(targetSpeed is > 0 || train.Speed>0 || train.Throttle || train.Physics.ThrottleNotch>0 || train.VmAutopilotTarget is not null)
            train.Physics.StartupParkingBrake=false;
        if (dt <= 0f || !float.IsFinite(dt))
            return;
        if (NeedsRecompute(train))
            Recompute(train);
        dt = MathF.Min(dt, MaxConsumeSeconds);
        int steps = Math.Clamp((int)MathF.Ceiling(dt / FixedStepSeconds), 1, MaxSubSteps);
        float h = dt / steps;
        train.Physics.SubSteps = steps;
        train.Physics.LastIntegratorDt = h;
        for (int i = 0; i < steps; i++)
            Integrate(train, targetSpeed, h);
    }

    private static void Integrate(Train train, float? targetSpeed, float h)
    {
        TrainPhysicsState s = train.Physics;
        TrackNetwork network = train.Network;
        s.TargetSpeed = targetSpeed ?? 0f;
        float travelSign = train.Direction >= 0 ? 1f : -1f;

        bool tractionCut = s.Handbrake || s.StartupParkingBrake || s.TrainBrake >= TrainBrakeLevel.Partial;
        float totalBrakeN = 0f;
        foreach(var vehicle in s.Vehicles)vehicle.Air??=new PneumaticBrake(vehicle.Spec.Engine);
        // Prepare before member dispatch; callbacks mutate this same shared owner.
        if(targetSpeed is float controlDemand)
            s.EngineControls.Prepare(s,tractionCut||s.Reverser==0?0:Math.Clamp(controlDemand/s.MaxSpeedMps,0,1));
        s.EngineControls.Clock+=h;

        // 2. Resistance and gravity, per vehicle (P03) -----------------------
        float totalRoll = 0f, totalDrag = 0f, totalGrade = 0f;
        float vAbs = MathF.Abs(s.Speed);
        for (int i = 0; i < s.Vehicles.Count && i < train.Vehicles.Count; i++)
        {
            VehiclePhysicsState v = s.Vehicles[i];
            VehiclePhysicsSpec spec = v.Spec;
            float mass = MathF.Max(spec.MassKg, 1f);
            EngineData? e = spec.Engine;
            float mfc = e?.MovingFrictionCoefficient ?? 0f;
            float adc = e?.AirDragCoefficient ?? 0f;
            float roll = 0f, drag = 0f;
            if (targetSpeed is null && e is not null && spec.Source != "fallback")
                roll = NativeCabResistanceN(e, mass, vAbs);
            else
            {
                if (e is not null && spec.Source != "fallback")
                    // 0x542edc -> 0x542ee8 is geometric curve degrees, not a
                    // brake callback. Pneumatic force remains separate.
                    roll = (float)NativeDccResistance.Force(mass, s.Speed,
                        e.AxleCount, e.SurfaceArea, mfc, adc,
                        NativeCurveResistance.Sample(network,train.Vehicles[i].Pose));
                else
                {
                    roll = mfc * mass * RollingScale;
                    drag = adc * mass * vAbs * vAbs;
                }
            }
            v.ResistanceN = roll + drag;
            totalRoll += roll;
            totalDrag += drag;
            float along = VehicleContactSpan.Sample(network,train.Vehicles[i]) * travelSign;
            v.GradientPermille = along * 1000f;
            // Native gradient callback (wrapper vtable slot 2, 0x51e578) feeds
            // 0x89a600 per car; gravity is summed here and applied once in the
            // section-4 net force. Never add it again per controller step.
            v.GradeN = -mass * Gravity * along;
            totalGrade += v.GradeN;
        }

        // 3. Traction (P03) ---------------------------------------------------
        // Native per-powered-car order, address-level evidence:
        //   EngineControls::update 0x8970f0 (per car, controls slot 3):
        //     0x897134  wrapper slot 2  (0x51e578 gradient read)
        //     0x89715c  physics slot 2  (DCC 0x89b710 / Realistic 0x89c520)
        //     0x89717c  wrapper slot 4  (0x51e59c enabled check)
        //     0x8971a4  physics slot 3  (DCC 0x89b9c0 controller, dt float)
        //     0x8971c8  physics slot 5  (DCC 0x89b698 apply core+0x68, dt double)
        //   Train::UpdatePhysics 0x46fa78 also drives per-car slots
        //   0x10/0x14 (0x470d74/0x470d9c) and slot 0x20 (0x47062c).
        // The controller is per powered car with its own handle (controls+0x22c),
        // load (core+0x70), mass (core+0x20) and authored limits; a coupled
        // consist's momentum change is the mass-weighted sum of those per-car
        // outcomes. Opposite-facing vehicles use the train-level reverser, not
        // the car's facing bit (verified below in the coupled checks).
        float tractionN = 0f;
        bool wheelSlip = false;
        s.LastPerCarTractionN.Clear();
        if (targetSpeed is not null)
        {
            {
                for (int i = 0; i < s.Vehicles.Count && i < train.Vehicles.Count; i++)
                {
                    var v=s.Vehicles[i];
                    UpdatePneumaticForce(v,s);
                    if(v.Spec.Powered && v.Spec.Engine is {} e)
                    {
                        float mass=MathF.Max(v.Spec.MassKg,1f);
                        double next=v.NativeForce.StepControl(v,e,s.Speed,h,s,
                            train.UsesNativeBoundedDcc,v.CurveQuery!);
                        // Cancel aggregate copies of the grade/resistance/brake
                        // terms already included by the per-engine force phase.
                        float perCar=(float)((next-s.Speed)/h*mass)-v.GradeN+
                            (s.Speed>0||next>0?v.ResistanceN+v.PneumaticBrakeN:0);
                        s.LastPerCarTractionN.Add(perCar);tractionN+=perCar;
                    }
                    else v.Air!.UpdateCarControls(v.NativeForce,s.EngineControls,h);
                    ExchangePhysicalPipes(train,i,h);
                    UpdatePneumaticForce(v,s);
                    totalBrakeN+=v.PneumaticBrakeN;
                }
                // Save/echo field keeps the previous single-value contract for
                // existing consumers; use the sound owner (first powered car).
                int owner = s.SoundOwnerIndex >= 0 ? s.SoundOwnerIndex : 0;
                if (owner < s.Vehicles.Count)
                    s.DccLoad = s.Vehicles[owner].DccLoad;
            }
        }
        else if (s.ThrottleNotch > 0 && s.Reverser != 0 && !tractionCut)
        {
            // Cab mode: the throttle-power table shape along the selected
            // reverser (signed in the travel frame; reverser=+1 = train's
            // data-forward way).
            tractionN = CabTractiveEffort(train, s, vAbs) * -s.Reverser * travelSign;
        }
        if(targetSpeed is null)
        {
            for(int i=0;i<s.Vehicles.Count&&i<train.Vehicles.Count;i++)
            {
                var v=s.Vehicles[i];v.Air!.Update(s,v.Spec.Powered,h);
                ExchangePhysicalPipes(train,i,h);UpdatePneumaticForce(v,s);totalBrakeN+=v.PneumaticBrakeN;
            }
        }
        if(s.Vehicles.Count>0)s.Pipe=s.Vehicles[Math.Max(s.SoundOwnerIndex,0)].Pipe;
        s.LastPneumaticBrakeN=totalBrakeN;
        // EngineControls::update at native 0x899f38 evaluates the original
        // two-dimensional tables and multiplies their kN values by 1000.
        if (targetSpeed is null && s.DynamicBrakeMode == 2 && s.DynamicBrakeLevel > 0f)
        {
            tractionN = 0f;
            foreach (TrainVehicle vehicle in train.Vehicles)
            {
                if (!vehicle.Spec.Powered || vehicle.Spec.Engine is not { } e)
                    continue;
                var curves = e.DynamicBrake;
                totalBrakeN += MathF.Max(0f, SampleForceTable(curves,
                    vAbs, QuantizeNativeNotch(s.DynamicBrakeLevel))) * 1000f;
            }
        }
        if (s.AdhesionClampEnabled && tractionN > 0f)
        {
            float adhesionLimit = AdhesionLimitN(train, s);
            if (adhesionLimit > 0f && tractionN > adhesionLimit)
            {
                tractionN = adhesionLimit;
                wheelSlip = true;
            }
        }
        s.WheelSlip = wheelSlip || s.Vehicles.Any(v => v.Slipping);

        // 4. Net force and integration ---------------------------------------
        float motionSign = s.Speed > 1e-4f ? 1f : s.Speed < -1e-4f ? -1f : 0f;
        float resisting = totalBrakeN + totalRoll + totalDrag;
        float net = tractionN + totalGrade;
        s.RollawaySign = 0;
        if (motionSign != 0f)
            net -= motionSign * resisting;
        else
        {
            // Stopped: static friction/brakes hold up to their force; otherwise
            // the train rolls away in the direction gravity pulls (P04 hold on
            // grade, P03 both directions).
            s.StaticHoldN = totalBrakeN + totalRoll;
            if (MathF.Abs(net) <= s.StaticHoldN)
                net = 0f;
            else
            {
                net -= MathF.Sign(net) * s.StaticHoldN;
                // Only motion opposite the travel direction is a roll-away;
                // forward acceleration from traction/gravity is normal motion.
                if (net < 0f)
                    s.RollawaySign = -1;
            }
        }
        float accel = s.MassKg > 1e-3f ? net / s.MassKg : 0f;
        float newSpeed = s.Speed + accel * h;
        // Braking/controller demand must not push through zero into a bounce.
        if (motionSign != 0f && newSpeed * motionSign < 0f)
        {
            bool rollingAway = s.RollawaySign != 0 && s.RollawaySign != motionSign;
            if (!rollingAway)
                newSpeed = 0f;
        }
        float hard = s.MaxSpeedMps * SpeedHardFactor;
        newSpeed = Math.Clamp(newSpeed, 0f, hard);
        s.Speed = newSpeed;

        // 5. Coupler stress diagnostics (P06, prototype Newtonian reading):
        // + tension / - compression at the coupling behind vehicle i, from the
        // mass behind it and its net acceleration (accel minus local gravity).
        float behindMass = 0f, behindGradeForce = 0f;
        for (int i = s.Vehicles.Count - 1; i >= 0 && i < train.Vehicles.Count; i--)
        {
            s.Vehicles[i].CouplerStressN = behindMass * accel - behindGradeForce;
            behindMass += MathF.Max(train.Vehicles[i].Spec.MassKg, 1f);
            behindGradeForce += MathF.Max(train.Vehicles[i].Spec.MassKg, 1f) * Gravity *
                (s.Vehicles[i].GradientPermille / 1000f);
        }

        s.LastTractionN = tractionN;
        s.LastBrakeN = totalBrakeN;
        s.LastResistanceN = totalRoll + totalDrag;
        s.LastGradeN = totalGrade;
        s.LastAccel = accel;
        s.LastGradientPermille = s.MassKg > 1e-3f
            ? totalGrade / (s.MassKg * Gravity) * 1000f
            : 0f;
    }

    private static void UpdatePneumaticForce(VehiclePhysicsState v,TrainPhysicsState s)
    {
        var air=v.Air!;
        double charged=v.Spec.Engine?.Pressures.GetValueOrDefault("brakepipe")??0;
        v.Pipe=(float)Math.Clamp((air.Pipe.Pressure-PneumaticBrake.Atmosphere)/Math.Max(charged-PneumaticBrake.Atmosphere,1e-6),0,1);
        v.Cylinder=(float)Math.Clamp(PneumaticBrake.Psi(air.Cylinder.Pressure)/50,0,1);
        v.Independent=(float)Math.Clamp(PneumaticBrake.Psi(air.Independent.Pressure)/50,0,1);
        v.PneumaticBrakeN=(float)air.BrakeForceN(v.Spec.Engine?.BrakeRatio??0);
        if(s.Handbrake||s.StartupParkingBrake)v.PneumaticBrakeN+=v.Spec.Engine?.MaxDecelN??9000*EngineData.LbfToN;
    }

    /// <summary>Physical front then rear receiver, matching 0x51d8e4.
    /// Each endpoint calls its own oriented transfer; a physical bond is
    /// intentionally visited by both members. Member list order is supplied by
    /// the application, separately from original world-manager scheduling.</summary>
    internal static void ExchangePhysicalPipes(Train train,int index,float dt)
    {
        var vehicle=train.Vehicles[index];var state=vehicle.Dynamics!;
        int front=vehicle.Reversed?index+1:index-1;
        int rear=vehicle.Reversed?index-1:index+1;
        if(front>=0&&front<train.Vehicles.Count&&state.FrontPipeConnected!=0)
            state.Air!.Connect(train.Vehicles[front].Dynamics!.Air!,dt);
        if(rear>=0&&rear<train.Vehicles.Count&&state.RearPipeConnected!=0)
            state.Air!.Connect(train.Vehicles[rear].Dynamics!.Air!,dt);
    }

    /// <summary>Adhesion limit (P05). The shipped script Train::SetAdhesion
    /// reports "Adhesion values are no longer used in Trainz EE", so this is
    /// off by default and only used by explicit slip tests.</summary>
    public static float AdhesionLimitN(Train train, TrainPhysicsState s)
    {
        float limit = 0f;
        foreach (TrainVehicle v in train.Vehicles)
        {
            if (!v.Spec.Powered || v.Spec.Engine is not { } e || e.Adhesion <= 0f)
                continue;
            limit += v.Spec.MaxTractiveEffortN;
        }
        return limit;
    }

    /// <summary>Original cab force table, in kN. Native 0x899f38 consumes
    /// enginespec+0x18c and applies dt * 1000 * tableValue. The independent
    /// DCC max-accel limit does not rescale cab force.</summary>
    private static float CabTractiveEffort(Train train, TrainPhysicsState s, float v)
    {
        float force = 0f;
        foreach (TrainVehicle vehicle in train.Vehicles)
        {
            if (!vehicle.Spec.Powered || vehicle.Spec.Engine is not { } e)
                continue;
            List<(float Speed, float Value)>[] tables = e.ThrottlePower;
            if (!tables.Any(t => t is { Count: > 0 }) && vehicle.Spec.Source == "fallback")
            {
                // Fallback/unknown spec: linear notch scaling of the recovered
                // (or documented fallback) acceleration limit.
                force += e.MaxAccelN * Math.Clamp(s.ThrottleNotch / 8f, 0f, 1f);
                continue;
            }
            float request = MathF.Max(0f, SampleForceTable(tables, v,
                Math.Clamp(s.ThrottleNotch, 0, 8))) * 1000f;
            force += NativeWheelSlip.Apply(vehicle.Dynamics!, request, v * vehicle.Spec.MassKg,
                vehicle.Spec.MaxTractiveEffortN, s.Sanding, s.LastIntegratorDt);
        }
        return force;
    }

    /// <summary>Native 0x899f8c..0x899f9c: normalized handle to a 0..8
    /// notch coordinate, rounded to 0.01. Dynamic brake retains fractions.</summary>
    internal static float QuantizeNativeNotch(float handle) =>
        (int)(Math.Clamp(handle, 0f, 1f) * 800f + 0.5f) / 100f;

    /// <summary>Rolling/aerodynamic portion of native realistic resistance
    /// at 0x89c9a8. Keep the shipped unit constants, including 0.474 and 91.2;
    /// substituting modern conversion constants would change its behaviour.
    /// Pneumatic and handbrake terms are handled separately until their
    /// pressure consumers are recovered.</summary>
    internal static float NativeCabResistanceN(EngineData engine, float massKg, float speed)
    {
        double tons = Math.Max(massKg, 1f) / 907.2;
        double mph = Math.Abs(speed) * 2.237;
        double resistance = 29.0 * engine.AxleCount + tons * 1.3
            + mph * tons * engine.MovingFrictionCoefficient
            + mph * mph * engine.SurfaceArea * engine.AirDragCoefficient;
        return (float)(resistance / tons / 91.2 * 0.474 * Math.Max(massKg, 1f));
    }

    /// <summary>Original bilinear lookup at 0x5bf0ec, with endpoint clamping
    /// and interpolation between the actual authored row keys. An absent row
    /// is not a zero-force row. No allocations in the simulation loop.</summary>
    internal static float SampleForceTable(List<(float Speed, float Value)>[] tables,
        float speed, float notch)
    {
        int low = -1;
        for (int high = 0; high < tables.Length; high++)
        {
            if (tables[high] is not { Count: > 0 } row) continue;
            if (notch <= high)
            {
                float upper = Sample(row, speed);
                if (low < 0) return upper;
                float t = (notch - low) / (high - low);
                return Sample(tables[low], speed) * (1f - t) + upper * t;
            }
            low = high;
        }
        return low >= 0 ? Sample(tables[low], speed) : 0f;
    }

    private static float Sample(List<(float Speed, float Value)> table, float v)
    {
        if (table.Count == 0)
            return 0f;
        if (v <= table[0].Speed)
            return table[0].Value;
        for (int i = 1; i < table.Count; i++)
        {
            if (v <= table[i].Speed)
            {
                float t = (v - table[i - 1].Speed) /
                          MathF.Max(table[i].Speed - table[i - 1].Speed, 1e-6f);
                return table[i - 1].Value + (table[i].Value - table[i - 1].Value) * t;
            }
        }
        return table[^1].Value;
    }

    private static float MoveTowards(float value, float target, float maxDelta)
    {
        float delta = target - value;
        if (MathF.Abs(delta) <= maxDelta)
            return target;
        return value + MathF.Sign(delta) * maxDelta;
    }
}
