namespace TrainzLab.Engine;

/// <summary>Connects the complete control tick to the existing DCC owners.
/// Physical query and specification producers remain explicit dependencies.
/// The force impulse and brake request stores are shared, never copied.</summary>
public static class NativeEngineDccServices
{
    public static NativeEngineControlTick.Services Create(
        NativeEngineControlTick tick,NativeDccForcePipeline physics,NativeDccForceSpec spec,
        Func<NativeEngineControlTick.Controls?> controls,Func<double> grade,
        Func<NativeDccGradeOwner> gradeOwner,Func<double> curve,Func<bool> disabled,
        Func<bool> bounded,Func<byte> stop,Func<bool> orientation,
        Func<int,float> specification,Func<float> clock,
        Action<string,float,double>? phase=null,Action<float>? brakeRequest=null,
        Func<double>? mass=null)
    {
        if(!ReferenceEquals(tick.Impulses,physics.Motion))
            throw new ArgumentException("Control and physics must share the same impulse owner.",nameof(physics));
        NativeEngineControlTick.Controls RequiredControls()=>controls()??
            throw new InvalidOperationException("Native DCC controls owner is missing.");
        // Retain delegates, but reload their owning services at invocation.
        // Allocating these inside every phase creates avoidable tick garbage.
        Func<int> gradeMode=()=>gradeOwner().QueryPoweredCount();
        Func<bool> gradeHold=()=>gradeOwner().QueryHold()!=0;
        Func<int> reverser=()=>NativeMovementStopReceiver.Reverser(RequiredControls().Brake.Reverser,orientation(),stop());
        Action<float> request=value=>{RequiredControls().Brake.RequestTrainHandle(value);brakeRequest?.Invoke(value);};
        void RefreshMass(){if(mass is {} read)spec.Mass=read();}
        return new(){Grade=grade,PhysicsPresent=()=>true,
            PhysicsGrade=(dt,value)=>{
                RefreshMass();
                phase?.Invoke("0x89715c",dt,value);
                physics.ApplyGrade(spec.Mass,value,dt,tick.Handle,
                    gradeMode,gradeHold);
            },
            PhysicsResistance=()=>{
                RefreshMass();
                phase?.Invoke("0x89717c",0,0);physics.ComputeResistance(spec,curve);
            },
            PhysicsControl=dt=>{
                RefreshMass();
                phase?.Invoke("0x8971a4",dt,0);
                physics.Motion.Update(spec.Mass,tick.Handle,spec.MaximumSpeed,
                    spec.Acceleration,spec.Deceleration,dt,stop(),disabled,
                    reverser,bounded,request);
            },
            PhysicsApplyResistance=dt=>{
                RefreshMass();
                phase?.Invoke("0x8971c8",0,dt);physics.ApplyResistance(dt);
            },SharedControls=controls,Specification=specification,
            Power=NativeControlPower.Pow,Clock=clock};
    }
}
