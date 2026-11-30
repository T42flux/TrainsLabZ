namespace TrainzLab.Engine;

/// <summary>Application ownership bridge for the recovered DCC force phase.
/// The application's shared velocity, contact gradient, pneumatic force and
/// control arbitration remain explicit producers. This is not the original
/// independently moving per-car world schedule.</summary>
public sealed class GameplayNativeForce
{
    public NativeDccForcePipeline Pipeline { get; } = new();
    public NativeBrakeControls Controls { get; } = new();
    public NativeControlEffort Effort { get; } = new();

    public double Step(VehiclePhysicsState vehicle, EngineData engine, float speed,
        float handle, float dt, bool bounded, Func<double> curve,
        Action<float> automaticBrake)
    {
        double mass = MathF.Max(vehicle.Spec.MassKg, 1f);
        var motion = Pipeline.Motion;
        // Translation from shared application authority is intentional. No
        // supplied native force/query outcome or captured after-image is used.
        motion.PreviousMomentum = speed * mass;
        motion.Momentum = motion.PreviousMomentum - (speed > 0 ? vehicle.PneumaticBrakeN * (double)dt : 0);
        motion.Load = vehicle.DccLoad;
        Controls.TransitionInput = 0;
        Controls.RequestReverser(2); // positive application travel frame
        Pipeline.Step(new NativeDccForceSpec {
            Mass=mass, MaximumSpeed=engine.MaxSpeedMps,
            Acceleration=engine.MaxAccelN/EngineData.LbfToN,
            Deceleration=engine.MaxDecelN/EngineData.LbfToN,
            Axles=engine.AxleCount, Surface=engine.SurfaceArea,
            MovingFriction=engine.MovingFrictionCoefficient, AirDrag=engine.AirDragCoefficient
        }, Controls, new NativeDccGradeOwner(true,true,0,0), handle,
            vehicle.GradientPermille/1000d, dt, false, 0, curve, ()=>false, ()=>bounded);
        if(!bounded) automaticBrake(Controls.TrainHandle);
        vehicle.DccLoad = motion.Load;
        Effort.Publish(motion,dt);
        return motion.Momentum/mass;
    }

    /// <summary>Normal DCC engines run the full recovered force/valve/handle
    /// tick against their actual air objects. Shared movement/curve/admission
    /// remain explicit application services until independent authority lands.</summary>
    private NativeEngineControlTick.Services? controlServices;
    private NativeDccForceSpec? controlSpec;
    private EngineData? controlEngine;
    private VehiclePhysicsState? controlVehicle;
    private TrainPhysicsState? controlState;
    private Func<double>? controlCurve;
    private bool controlBounded;
    private Func<byte>? nativeStopRequest83;
    private Func<NativeEngineControlTick.Controls?>? nativeControlsOwner83;
    private Func<bool>? nativeBoundedOwner83;
    /// <summary>The actual per-car EngineControls+164 owner, retained through
    /// manager migration. Its existing native continuation owns the byte.</summary>
    internal void BindNativeStopRequest83(Func<byte> read)
        =>nativeStopRequest83=read??throw new ArgumentNullException(nameof(read));
    /// <summary>The car's physical control orientation (+0x2a4-family source direction /
    /// the membership owner's orientation byte): true means the native reverser request is
    /// applied along the opposite coordinate axis. The native manager reverser getter
    /// (0x896120) needs this per car: a consist whose cars are not all authored in the same
    /// direction must push each car along its own axis or the units fight each other. The
    /// application shared-speed bridge leaves it null (its own travel frame is positive).</summary>
    private Func<bool>? controlOrientation;
    private NativeEngineControlTick? serviceTick;
    /// <summary>The per-car engine tick services built from the car's actual owners:
    /// its air tick, force pipeline, loaded engine specification and the train's shared
    /// engine controls. This is the same construction the application's own solver uses, so
    /// the production chain aliases exactly the objects gameplay already steps.</summary>
    public NativeEngineControlTick.Services EnsureControlServices(VehiclePhysicsState vehicle,
        EngineData engine,TrainPhysicsState state,bool bounded,Func<double> curve,
        Func<bool>? orientation = null,Func<NativeEngineControlTick.Controls?>? nativeControls=null,
        Func<bool>? nativeBounded=null)
    {
        ArgumentNullException.ThrowIfNull(vehicle);
        ArgumentNullException.ThrowIfNull(engine);
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(curve);
        if(nativeControls is not null)nativeControlsOwner83=nativeControls;
        if(nativeBounded is not null)nativeBoundedOwner83=nativeBounded;
        var air=vehicle.Air??throw new InvalidOperationException("Missing vehicle air owner.");
        var tick=air.BindNativeControl(this);
        if(orientation is not null)controlOrientation=orientation;
        bool rebind=!ReferenceEquals(controlEngine,engine)||!ReferenceEquals(controlVehicle,vehicle)||
            controlServices is null||!ReferenceEquals(serviceTick,tick)||
            !ReferenceEquals(controlState,state)||!ReferenceEquals(controlCurve,curve)||
            controlBounded!=bounded;
        controlEngine=engine;controlVehicle=vehicle;controlState=state;controlCurve=curve;controlBounded=bounded;
        if(rebind)
        {
            serviceTick=tick;
            controlSpec=GameplayControlSpecification.Force(vehicle.Spec,engine);
            controlServices=NativeEngineDccServices.Create(tick,Pipeline,controlSpec,
                ()=>nativeControlsOwner83?.Invoke()??controlState!.EngineControls.Controls,()=>controlVehicle!.GradientPermille/1000d,
                // +1d4 is powered membership, derived from the loaded engine
                // flags. The original stopped-notification producer (+1ec)
                // is still outside this application's force bridge.
                ()=>new NativeDccGradeOwner(true,true,controlState!.PoweredCount,0),()=>controlCurve!(),
                ()=>NativeDccVehicleSpecification.Query(controlVehicle!.Spec.DccDisabledByte)!=0,
                ()=>nativeBoundedOwner83?.Invoke()??controlBounded,()=>nativeStopRequest83?.Invoke()??0,
                // The native force tick reads the car's physical control orientation every
                // frame; the delegate is stable (it reads this field) so a coupling that
                // flips the orientation applies immediately without rebuilding the tick.
                ()=>controlOrientation?.Invoke()??false,
                offset=>GameplayControlSpecification.Read(controlEngine!,offset),
                ()=>controlState!.EngineControls.Clock,brakeRequest:value=>controlState!.DccAutomaticBrake=
                    value==0?TrainBrakeLevel.Release:TrainBrakeLevel.Full,
                mass:()=>controlVehicle!.NativeMassKg);
        }
        return controlServices!;
    }

    public double StepControl(VehiclePhysicsState vehicle,EngineData engine,float speed,float dt,
        TrainPhysicsState state,bool bounded,Func<double> curve)
    {
        var air=vehicle.Air??throw new InvalidOperationException("Missing vehicle air owner.");
        var tick=air.BindNativeControl(this);
        var services=EnsureControlServices(vehicle,engine,state,bounded,curve);
        var spec=controlSpec!;var motion=Pipeline.Motion;
        motion.PreviousMomentum=speed*spec.Mass;
        motion.Momentum=motion.PreviousMomentum-(speed>0?vehicle.PneumaticBrakeN*(double)dt:0);
        motion.Load=vehicle.DccLoad;
        air.UpdateComplete(tick,dt,controlServices!);
        vehicle.DccLoad=motion.Load;
        return motion.Momentum/spec.Mass;
    }

    /// <summary>Independent schedule entry. Commit already owns current
    /// momentum and DCC retains its previous result; never replace either from
    /// the application's shared speed. Complete grade/control/query services
    /// are supplied by their actual owners.</summary>
    public void StepIndependentControl(VehiclePhysicsState vehicle,float dt,NativeEngineControlTick.Services services)
    {
        var air=vehicle.Air??throw new InvalidOperationException("Missing independent vehicle air owner.");
        var tick=air.BindNativeControl(this);
        air.UpdateComplete(tick,dt,services);
        vehicle.DccLoad=Pipeline.Motion.Load;
    }

    public Snapshot Capture() => new() {
        Values=[Pipeline.Motion.Momentum,Pipeline.Motion.PreviousMomentum,Pipeline.Motion.Load,
            Pipeline.Motion.ControlImpulse,Pipeline.ResistanceForce,Effort.SecondaryImpulse,
            Effort.SmoothedForce,Effort.SmoothedSecondary],
        PreviousElapsed=Effort.PreviousElapsed, Inactive=Pipeline.Motion.Inactive,
        Handle=Controls.TrainHandle,Mode=Controls.TrainMode,Reverser=Controls.Reverser,
        DynamicMode=Controls.DynamicMode,Transition=Controls.TransitionInput
    };
    public void Restore(Snapshot snapshot)
    {
        if(!snapshot.Valid())throw new InvalidDataException("Invalid native application force state.");
        var d=snapshot.Values;var m=Pipeline.Motion;
        m.Momentum=d[0];m.PreviousMomentum=d[1];m.Load=d[2];m.ControlImpulse=d[3];
        Pipeline.ResistanceForce=d[4];Effort.SecondaryImpulse=d[5];Effort.SmoothedForce=d[6];Effort.SmoothedSecondary=d[7];
        Effort.PreviousElapsed=snapshot.PreviousElapsed;m.Inactive=snapshot.Inactive;
        Controls.TrainHandle=snapshot.Handle;Controls.TrainMode=snapshot.Mode;
        Controls.Reverser=snapshot.Reverser;Controls.DynamicMode=snapshot.DynamicMode;
        Controls.TransitionInput=snapshot.Transition;
    }
    /// <summary>Additive application save data; no native pointer or diagnostic
    /// checkpoint is embedded in the application's durable identity scheme.</summary>
    public sealed class Snapshot
    {
        public int Version { get; set; } = 1;
        public double[] Values { get; set; } = [];
        public float PreviousElapsed { get; set; }
        public bool Inactive { get; set; }
        public float Handle { get; set; }
        public int Mode { get; set; }
        public int Reverser { get; set; }
        public int DynamicMode { get; set; }
        public float Transition { get; set; }
        public bool Valid()=>Version==1 && Values is {Length:8} && Values.All(double.IsFinite) &&
            float.IsFinite(PreviousElapsed) && PreviousElapsed>=0 && float.IsFinite(Handle) &&
            float.IsFinite(Transition) && Mode is >=0 and <=4 && Reverser is >=0 and <=2 && DynamicMode is >=0 and <=2;
    }
}
