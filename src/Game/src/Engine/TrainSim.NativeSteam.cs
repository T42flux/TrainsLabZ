namespace TrainzLab.Engine;

public sealed partial class TrainSim
{
    public NativeSteamControlOwner? SteamControl(TrainVehicle car)
        =>_controlOwners.TryGetValue(car,out var control)?control.Steam:null;
    /// <summary>Actual world+bc5 byte. Zero selects DCC; nonzero permits the
    /// original manager policy to select realistic mode (AI/hold guards remain).</summary>
    public byte NativeDriverMode
    {get=>_worldDriverMode.Read();set=>_worldDriverMode.Receiver(value);}
    private NativeEngineControlTick.Services BindNativeSteamOwner(TrainVehicle car,NativeVehicleControlOwner control,
        NativeEngineControlTick.Services tick)
    {
        if(_secondPostInputs?.ProductCatalog is {} products&&car.Dynamics is {} productState)
            products.Bind(productState,car.Spec);
        if(car.Spec.Engine is not {Kind:"steam-engine"} engine)return BindNativeMotorOwner(car,control,tick);
        var catalog=_secondPostInputs?.SteamCatalog??throw new InvalidDataException("No source steam catalogue for "+car.SourceKey);
        var state=car.Dynamics??throw new InvalidDataException("No steam physical owner.");
        float diameter=catalog.WheelDiameter(car.Spec.Traincar);
        var steam=control.Steam??new NativeSteamControlOwner(engine,car.Spec.MassKg,diameter);
        control.Steam=steam;
        steam.BaseControl=control.Tick;
        if(steam.SafetySound is null&&_audioSeam?.CreateSteamSafetyVoice is {} safetyFactory)
        {
            var disabled=_audioSeam.AudioDisabled??throw new InvalidDataException("No original safety audio gate owner.");
            steam.BindSafetySound(new NativeSteamSafetySound(disabled,()=>safetyFactory(car)));
        }
        var traction=BindNativeTractionOwner(car,control,(float)SourceSteamTractionLimit(car.Spec,steam,diameter));
        NativeManagerState Manager()=>ManagerOfCar(car) switch
        {
            Train train=>train.Physics.EngineControls.Graph.State,
            NativeManagerClone clone=>clone.State,
            _=>throw new InvalidDataException("No current steam control manager for "+car.SourceKey),
        };
        TrainPhysicsState? ApplicationManager()=>ManagerOfCar(car) switch
        {Train train=>train.Physics,_=>null};
        double Mass()=>_motionSamples.TryGetValue(car,out var motion)&&motion.MassKg>0?motion.MassKg:car.Spec.MassKg;
        steam.LiveServices=new()
        {
            Mode=()=>control.SharedControls?.Mode??throw new InvalidDataException("Unassigned steam control owner."),
            Demand=()=>control.SharedControls?.Input??throw new InvalidDataException("Unassigned steam throttle owner."),
            Speed=()=>state.NativeForce.Pipeline.Motion.Momentum/Mass(),
            Stopped=()=>_derailStates[car].Read(),Automatic=()=>steam.Automatic,
            Environment=()=>
            {
                double grade=tick.Grade(),mass=Mass();bool reversed=PhysicalMembership!.ControlOrientation(car)!=0;
                steam.Wheels.SetMass(mass);
                // Handbrake is a separate input to the original wheel receiver.
                steam.Wheels.State[11]=_vehicleRecords.TryGetValue(car,out var record)?record.GuardFlag():0;
                double pressure=NativeEnginePressure.Maximum(control.Tick.ScriptBrakePressure,
                    control.Quantities[0xb8].Pressure,control.Quantities[0xd8].Pressure);
                double psi=(pressure-.00103341)/.0000703;
                return new(Manager().Sanding!=0?steam.ContactSanded:steam.ContactNormal,
                    (reversed?-1:1)*grade*100,state.CurveQuery?.Invoke()??throw new InvalidDataException("No steam curve owner."),
                    NativeSteamControlOwner.AdhesionLimit(mass,grade,reversed),steam.SourceEffort(Manager().Mode,diameter),
                    steam.SlipFriction,steam.SlipRecovery,psi);
            },
            ConsumeProduct=(name,request)=>ConsumeNativeSteamProduct(car,control,name,request),
            PublishBurnRate=value=>steam.BurnRate=value,
            PublishSlip=()=>Manager().Damping+=1,
            // Exact SteamControls881f20 callback: write physical momentum from
            // wheels, then8894c0 binds total mass and preserves angular momentum.
            PhysicalUpdate=(_,momentum)=>{state.NativeForce.Pipeline.Motion.Momentum=momentum;steam.Wheels.SetMass(Mass());},
        };
        double Pressure()=>NativeEnginePressure.Maximum(control.Tick.ScriptBrakePressure,
            control.Quantities[0xb8].Pressure,control.Quantities[0xd8].Pressure);
        return steam.Realistic.Wrap(tick,steam,state.NativeForce.Pipeline.Motion,engine,
            ()=>control.SharedControls?.Mode??throw new InvalidDataException("Unassigned steam mode."),
            Mass,()=>state.CurveQuery?.Invoke()??throw new InvalidDataException("No source steam curve owner."),Pressure,
            ()=>traction.Maximum,()=>Manager().Sanding!=0);
    }
    /// <summary>Original TrainCarSpec5cb4fc..5cb560 fallback for a source
    /// SteamEngineSpec when the config/table limit is nonpositive. This is
    /// distinct from the current-pressure SteamControls effort query881f50.</summary>
    public static double SourceSteamTractionLimit(VehiclePhysicsSpec car,
        NativeSteamControlOwner steam,double diameter)
    {
        float authored=car.MaxTractiveEffortN;if(authored>0)return authored;
        var s=steam.Specification;
        // +278 is the authored piston-angle ARRAY count (four on BigBoy),
        // distinct from the later number-cylinders scalar (two on BigBoy).
        double value=((double)(uint)s.AngularOffsets.Length*.42)*(s[0x288]*1000);
        value*=s[0x260]-s[0x258];value*=1.273;
        return (double)(float)(value/diameter);
    }
    private float ConsumeNativeSteamProduct(TrainVehicle car,NativeVehicleControlOwner control,string name,float request)
    {
        var local=car.Dynamics?.Products??throw new InvalidDataException("No original local product queues for "+car.SourceKey);
        NativeProductInventory? Rear()
        {
            var motion=car.SourceGeometry?.Motion.Rear;
            return motion is not null&&TryCarOfMotion(motion,out var peer)?peer.Dynamics?.Products:null;
        }
        return NativeProductInventory.Consume(local,Rear,name,request,control.Steam is not null,control.SharedControls is not null);
    }
}
