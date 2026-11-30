namespace TrainzLab.Engine;

public sealed partial class TrainSim
{
    public NativeRealisticMotorControl? MotorControl(TrainVehicle car)
        =>_controlOwners.TryGetValue(car,out var control)?control.Motor:null;
    private NativeEngineControlTick.Services BindNativeMotorOwner(TrainVehicle car,NativeVehicleControlOwner control,
        NativeEngineControlTick.Services dcc)
    {
        if(car.Spec.Engine is not {} engine){BindNativeTractionOwner(car,control,car.Spec.MaxTractiveEffortN);return dcc;}
        var state=car.Dynamics??throw new InvalidDataException("No source realistic physical owner for "+car.SourceKey);
        var motor=control.Motor??new NativeRealisticMotorControl();control.Motor=motor;
        motor.BindEffort(control.Tick.Effort);
        var traction=BindNativeTractionOwner(car,control,car.Spec.MaxTractiveEffortN);
        var motion=state.NativeForce.Pipeline.Motion;
        NativeManagerState Manager()=>ManagerOfCar(car) switch
        {
            Train train=>train.Physics.EngineControls.Graph.State,
            NativeManagerClone clone=>clone.State,
            _=>throw new InvalidDataException("No current realistic control manager for "+car.SourceKey),
        };
        bool Sanding()=>Manager().Sanding!=0;
        double Mass()=>_motionSamples.TryGetValue(car,out var sample)&&sample.MassKg>0?sample.MassKg:car.Spec.MassKg;
        return motor.Physics.WrapControl(dcc,dt=>
        {
            var shared=control.SharedControls??throw new InvalidDataException("No source motor shared controls.");
            motor.Update(engine,motion,control.Tick.Effort,dt,_lastFrameDt,control.Tick.Handle,
                shared.Brake.Reverser,shared.Brake.DynamicMode,PhysicalMembership!.ControlOrientation(car)!=0,
                _vehicleRecords[car].GuardFlag()!=0,Mass(),traction.Maximum,Sanding(),()=>Manager().Damping+=1);
        },motion,engine,()=>control.SharedControls?.Mode??throw new InvalidDataException("No source realistic mode."),
            Mass,()=>state.CurveQuery?.Invoke()??throw new InvalidDataException("No source realistic curve owner."),
            ()=>NativeEnginePressure.Maximum(control.Tick.ScriptBrakePressure,control.Quantities[0xb8].Pressure,control.Quantities[0xd8].Pressure),
            ()=>traction.Maximum,Sanding,()=>motor.ContactSanded);
    }
}
