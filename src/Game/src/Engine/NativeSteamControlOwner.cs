namespace TrainzLab.Engine;

/// <summary>SteamEngineControls0x882690 post-base owner. The caller executes
/// generic8970f0 once before this method. External core/environment/cargo inputs
/// have explicit services; this owner never supplies their native after-images.</summary>
public sealed class NativeSteamControlOwner
{
    public readonly record struct WheelEnvironment(double Cohesion,double Grade,
        double Curve,double Adhesion,double BrakeForce,double SlipFriction,
        double Recovery,double BrakePressure);
    public sealed class Services
    {
        public required Func<uint> Mode {get;init;}
        public required Func<float> Demand {get;init;}
        public required Func<double> Speed {get;init;}
        public required Func<bool> Stopped {get;init;}
        public required Func<bool> Automatic {get;init;}
        public required Func<WheelEnvironment> Environment {get;init;}
        public required Func<string,float,float> ConsumeProduct {get;init;}
        public required Action<float> PublishBurnRate {get;init;}
        public required Action PublishSlip {get;init;}
        public required Action<float,double> PhysicalUpdate {get;init;}
    }
    public NativeSteamSpecification Specification {get;}
    public NativeSteamThermodynamics Thermal {get;}
    public NativeSteamMechanical Mechanical {get;}
    public NativeSteamWheels Wheels {get;}
    public NativeSteamPhysicalServices Realistic {get;}=new();
    public Services? LiveServices {get;set;}
    public float Elapsed {get;private set;}
    public float SimulationTime {get;private set;}
    public double RegulatorDemand {get;set;}
    public double CutoffDemand {get;set;}
    public double Injector1 {get;set;}
    public double Injector2 {get;set;}
    public double BlowerDemand {get;set;} // original+4c0; setter also writes Firebox[2]
    public double WaterAccumulator {get;private set;}
    public float CoalTimer {get;private set;}
    public long Updates {get;private set;}
    // Original885720/883d58 initialize both bytes to0. They are the last
    // published safety-valve states, distinct from current Valve.Open owners.
    public byte LowValvePublished {get;set;}
    public byte HighValvePublished {get;set;}
    public NativeSteamSafetySound? SafetySound {get;private set;}
    private NativeSteamSafetySound.Snapshot? _pendingSafetySound;
    private bool _hasPendingSafetySound;
    public void BindSafetySound(NativeSteamSafetySound sound)
    {
        if(!ReferenceEquals(SafetySound,sound))SafetySound?.Dispose();SafetySound=sound;
    }
    /// <summary>Explicit post-commit desktop audio rehydration. Validation and
    /// physics snapshot construction never start or stop backend voices.</summary>
    public void RehydrateSafetySound()
    {
        if(!_hasPendingSafetySound||SafetySound is not {} sound)return;
        if(_pendingSafetySound is {} state)sound.Restore(state);else sound.Dispose();
        _hasPendingSafetySound=false;_pendingSafetySound=null;
    }
    // Original TrainCar initialization527814..527960. Dynamic surface/script
    // updates are external setters, separate from these exact initial stores.
    private float contactNormal=1,contactSanded=1.1f,slipFriction=.25f,slipRecovery=.13f;
    public NativeVehicleTractionState? Traction {get;set;}
    public float ContactNormal {get=>Traction?.Normal??contactNormal;set{if(Traction is {} t)t.Normal=value;else contactNormal=value;}}
    public float ContactSanded {get=>Traction?.Sanded??contactSanded;set{if(Traction is {} t)t.Sanded=value;else contactSanded=value;}}
    public float SlipFriction {get=>Traction?.Slip??slipFriction;set{if(Traction is {} t)t.Slip=value;else slipFriction=value;}}
    public float SlipRecovery {get=>Traction?.Momentum??slipRecovery;set{if(Traction is {} t)t.Momentum=value;else slipRecovery=value;}}
    public bool Automatic {get;set;}
    private double minimumBrakePressure;
    public NativeEngineControlTick? BaseControl {get;set;}
    public double MinimumBrakePressure {get=>BaseControl?.ScriptBrakePressure??minimumBrakePressure;set{if(BaseControl is {} owner)owner.ScriptBrakePressure=value;else minimumBrakePressure=value;}}
    public float BurnRate {get;set;}
    /// <summary>Original SteamControlsvirtual14(881b30), reached by mode2
    /// physicsvirtual24(89c660) during SecondPost's total-mass query.</summary>
    public double PhysicalMassOffset()=>(Thermal.Boiler[0]+0d)+Thermal.Firebox[0];
    public NativeSteamControlOwner(EngineData engine,double mass,double sourceDiameter)
    {
        Specification=new(engine);Thermal=new(engine);Mechanical=new(Specification,Thermal);
        Wheels=new(engine,Specification,Mechanical,mass,sourceDiameter);
    }
    public void UpdateAfterBase(float dt,NativeEngineControlTick.Services unused)
        =>UpdateAfterBase(dt,LiveServices??throw new InvalidOperationException("Steam core/environment services are not bound."));
    /// <summary>Original physics89a4e8 virtual28; grade and orientation are
    /// explicit caller inputs, and source literals/order remain unchanged.</summary>
    public static double AdhesionLimit(double mass,double grade,bool reversed)
    {double sign=reversed?-1:1;return ((Math.Abs((sign*grade)*100)/(-100)+1)*mass)*.23*9.81;}
    public double SourceEffort(uint mode,double diameter)
    {
        if(diameter==0)return 0;var s=Specification;
        double value=(s[0x268]/(double)MathF.PI)*4*s[0x270]*s[0x378];
        value=mode==1?value*s[0x288]*1000:value*Thermal.BoilerPressure();
        return (double)(float)(value/diameter);
    }
    /// <summary>Original0x8820a0, including binary32 intermediate and clamps.
    /// Original parent calls this same query for both automatic injector tests.</summary>
    public float WaterLevel()
    {
        var s=Specification;var b=Thermal.Boiler;double a=s[0x238]/(s[0x230]*(-1000));
        double numerator=a+(double)(float)((b[4]-Thermal.BoilerSteamVolume())/b[4]);
        double value=numerator/(a+s[0x240]/(s[0x230]*1000));
        return (float)(!(value>0)?0:value>1?1:value);
    }
    public void UpdateAfterBase(float dt,Services services)
    {
        var s=Specification;var f=Thermal.Firebox;var b=Thermal.Boiler;var r=Thermal.Regulator;
        Elapsed+=dt;uint mode=services.Mode();
        if(mode==1)
        {
            RegulatorDemand=services.Demand();float speed=(float)services.Speed();
            CutoffDemand=(s[0x310]/((double)MathF.Abs(speed)+.1))*s[0x318];
        }
        RegulatorDemand=RegulatorDemand<=0?0:RegulatorDemand>1?1:RegulatorDemand;
        // Original882690 clamps the automatic demand at source literal.1;
        // the manually operated signed gear cutoff is a different field.
        CutoffDemand=CutoffDemand<=.1?.1:CutoffDemand>.75?.75:CutoffDemand;
        bool stopped=services.Stopped();
        if(stopped){RegulatorDemand=0;r[4]=0;}
        if(mode==1){r[4]=RegulatorDemand;Mechanical.Cutoff=(float)CutoffDemand;}
        float time=dt;if(SimulationTime<Elapsed-3)time*=10;
        for(float next=time+SimulationTime;next<=Elapsed;next=time+SimulationTime)
        {
            SimulationTime=next;double speed=mode==1?Math.Abs((float)services.Speed()):Math.Abs(Wheels.State[2]*Wheels.State[3]*.5);
            Thermal.UpdateFirebox(time,speed,Math.Abs(Mechanical.Cutoff),Thermal.ChestPressure(),Thermal.BoilerPressure(),b[1]);
            services.PublishBurnRate((float)f[21]);b[6]+=Thermal.TakeFireboxHeat();
            Thermal.UpdateBoiler(time,f[2],(s[0x360]*s[0x3a8])/1000,f[22]);
            Thermal.UpdateValve(Thermal.LowValve,time);Thermal.UpdateValve(Thermal.HighValve,time);
            if(services.Stopped()||b[4]-Thermal.BoilerSteamVolume()<s[0x248]/1000)Thermal.UpdateValve(Thermal.AtmosphericValve,time);
            Thermal.UpdateRegulator(time);Mechanical.UpdateGear();
            // The original reads chest pressure here even when no cylinder consumes it.
            Thermal.ChestPressure();foreach(var cylinder in Mechanical.Cylinders)NativeSteamMechanical.UpdateCylinderForce(cylinder);
            var e=services.Environment();var w=Wheels.State;var q=Wheels.Inputs;
            w[0]=e.Cohesion;q[2]=e.Grade;q[5]=e.Curve;q[6]=e.Adhesion;q[7]=e.BrakeForce;
            q[8]=e.SlipFriction;q[9]=e.Recovery;w[14]=e.BrakePressure;Wheels.Update(time);
            if(Wheels.Slipping)services.PublishSlip();
            bool automatic=mode==1||services.Automatic();
            double first=automatic?(WaterLevel()<.7?1:0):Injector1;
            double second=automatic?(WaterLevel()<.5?1:0):Injector2;
            if(first+second>0&&(double)(float)(b[4]-Thermal.BoilerSteamVolume())<s[0x240])
            {
                WaterAccumulator=second*(double)time*s[0x228]+first*(double)time*s[0x220]+WaterAccumulator;
                while(WaterAccumulator>=1)
                {
                    WaterAccumulator-=1;float amount=services.ConsumeProduct("load-water",1);
                    if(amount>0)Thermal.AddWater(1,BitConverter.UInt32BitsToSingle(0x43960000));
                }
            }
            if(automatic)
            {
                float timer=CoalTimer;if(timer>0){timer-=time;CoalTimer=timer;}
                if(f[0]/f[10]<1&&timer<=0)
                {
                    double amount=s[0x2c0]/(double).86f;if(amount<=1)amount=1;
                    float available=services.ConsumeProduct("load-coal",(float)amount);
                    if(available>0){Thermal.AddCoal((float)((double)available*.86));CoalTimer+=15;}
                }
            }
            if(mode!=1)services.PhysicalUpdate(time,Wheels.State[16]);
            Updates++;
        }
    }
    public void SetMomentumAndAdvance(double momentum,float dt)=>Wheels.SetMomentumAndAdvance(momentum,dt);
    public sealed class Snapshot
    {
        public int Version {get;set;}=1;
        public double[] Firebox {get;set;}=[];
        public double[] Boiler {get;set;}=[];
        public double[] Regulator {get;set;}=[];
        public double[][] Cylinders {get;set;}=[];
        public double[] Wheels {get;set;}=[];
        public double[] Inputs {get;set;}=[];
        public bool Slipping {get;set;}
        public bool[] Valves {get;set;}=[];
        public float Elapsed {get;set;}
        public float SimulationTime {get;set;}
        public float Cutoff {get;set;}
        public int? GearDirection {get;set;}
        public double[] Controls {get;set;}=[];
        public long Updates {get;set;}
        public float[] Contact {get;set;}=[1,1.1f,.25f,.13f];
        public bool Automatic {get;set;}
        public double MinimumBrakePressure {get;set;}
        public double? BlowerDemand {get;set;}
        public float BurnRate {get;set;}
        public NativeSteamPhysicalServices.Snapshot? Realistic {get;set;}
        public byte? LowValvePublished {get;set;}
        public byte? HighValvePublished {get;set;}
        public NativeSteamSafetySound.Snapshot? SafetySound {get;set;}
        public bool Valid()=>Version==1&&Firebox is {Length:23}&&Boiler is {Length:12}&&Regulator is {Length:7}&&
            Cylinders is {Length:>0 and <=10}&&Cylinders.All(c=>c is {Length:14}&&c.All(double.IsFinite))&&
            Wheels is {Length:19}&&Inputs is {Length:10}&&Valves is {Length:3}&&Controls is {Length:6}&&
            Firebox.Concat(Boiler).Concat(Regulator).Concat(Wheels).Concat(Inputs).Concat(Controls).All(double.IsFinite)&&
            Contact is {Length:4}&&Contact.All(float.IsFinite)&&double.IsFinite(MinimumBrakePressure)&&(BlowerDemand is null||double.IsFinite(BlowerDemand.Value))&&float.IsFinite(BurnRate)&&float.IsFinite(Elapsed)&&float.IsFinite(SimulationTime)&&float.IsFinite(Cutoff)&&Updates>=0&&(Realistic?.Valid()??true)&&(GearDirection is null or -1 or 1)&&(SafetySound?.Valid()??true);
    }
    public Snapshot Capture()=>new(){Firebox=(double[])Thermal.Firebox.Clone(),Boiler=(double[])Thermal.Boiler.Clone(),
        Regulator=(double[])Thermal.Regulator.Clone(),Cylinders=Mechanical.Cylinders.Select(c=>(double[])c.Clone()).ToArray(),
        Wheels=(double[])Wheels.State.Clone(),Inputs=(double[])Wheels.Inputs.Clone(),Slipping=Wheels.Slipping,
        Valves=[Thermal.LowValve.Open,Thermal.HighValve.Open,Thermal.AtmosphericValve.Open],Elapsed=Elapsed,SimulationTime=SimulationTime,
        Cutoff=Mechanical.Cutoff,GearDirection=Mechanical.Direction,Controls=[RegulatorDemand,CutoffDemand,Injector1,Injector2,WaterAccumulator,CoalTimer],Updates=Updates,
        Contact=[ContactNormal,ContactSanded,SlipFriction,SlipRecovery],Automatic=Automatic,MinimumBrakePressure=MinimumBrakePressure,BlowerDemand=BlowerDemand,BurnRate=BurnRate,Realistic=Realistic.Capture(),
        LowValvePublished=LowValvePublished,HighValvePublished=HighValvePublished,
        SafetySound=_hasPendingSafetySound?_pendingSafetySound:SafetySound?.Capture()};
    internal void ValidateContinuation98(Snapshot state)
    {
        if(!state.Valid()||state.Cylinders.Length!=Mechanical.Cylinders.Count)
            throw new InvalidDataException("Invalid steam control continuation.");
    }
    public void Restore(Snapshot state)
    {
        ValidateContinuation98(state);
        state.Firebox.CopyTo(Thermal.Firebox,0);state.Boiler.CopyTo(Thermal.Boiler,0);state.Regulator.CopyTo(Thermal.Regulator,0);
        for(int i=0;i<state.Cylinders.Length;i++)state.Cylinders[i].CopyTo(Mechanical.Cylinders[i],0);
        state.Wheels.CopyTo(Wheels.State,0);state.Inputs.CopyTo(Wheels.Inputs,0);Wheels.Slipping=state.Slipping;
        Thermal.LowValve.Open=state.Valves[0];Thermal.HighValve.Open=state.Valves[1];Thermal.AtmosphericValve.Open=state.Valves[2];
        Elapsed=state.Elapsed;SimulationTime=state.SimulationTime;Mechanical.Cutoff=state.Cutoff;
        if(state.GearDirection is {} direction)Mechanical.RestoreDirection(direction);
        RegulatorDemand=state.Controls[0];CutoffDemand=state.Controls[1];Injector1=state.Controls[2];Injector2=state.Controls[3];
        WaterAccumulator=state.Controls[4];CoalTimer=(float)state.Controls[5];Updates=state.Updates;
        ContactNormal=state.Contact[0];ContactSanded=state.Contact[1];SlipFriction=state.Contact[2];SlipRecovery=state.Contact[3];
        Automatic=state.Automatic;MinimumBrakePressure=state.MinimumBrakePressure;BurnRate=state.BurnRate;
        BlowerDemand=state.BlowerDemand??state.Firebox[2];
        if(state.Realistic is {} physical)Realistic.Restore(physical);
        LowValvePublished=state.LowValvePublished??0;HighValvePublished=state.HighValvePublished??0;
        _pendingSafetySound=state.SafetySound;_hasPendingSafetySound=true;
        Mechanical.WheelAngle=Wheels.State[1];Mechanical.AngularVelocity=Wheels.State[2];Mechanical.TotalAngle=Wheels.State[7];
    }
}
