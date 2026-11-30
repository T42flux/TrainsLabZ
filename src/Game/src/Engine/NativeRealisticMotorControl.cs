namespace TrainzLab.Engine;

/// <summary>Original generic EngineControls virtual2c=899f38. The same
/// callback serves loaded diesel and unpowered specs; motor.resistance<=0
/// returns without changing even the previous requested force.</summary>
public sealed class NativeRealisticMotorControl
{
    public NativeSteamPhysicalServices Physics {get;}=new();
    private double load;
    private NativeControlEffort? sharedEffort;
    /// <summary>Original control+218 is also the effort publisher's secondary
    /// impulse store. A live owner must not retain a separate load value after
    /// the base tick clears that store. Unbound component fixtures retain the
    /// historical scalar surface.</summary>
    public double Load {get=>sharedEffort?.SecondaryImpulse??load;set{if(sharedEffort is {} e)e.SecondaryImpulse=value;else load=value;}}
    public void BindEffort(NativeControlEffort effort)
    {
        ArgumentNullException.ThrowIfNull(effort);
        if(sharedEffort is not null&&!ReferenceEquals(sharedEffort,effort))throw new InvalidDataException("Realistic motor effort owner changed.");
        sharedEffort=effort;
    }
    private float contactSanded=1.1f,slipFactor=.25f;
    public NativeVehicleTractionState? Traction {get;set;}
    public float ContactSanded {get=>Traction?.Sanded??contactSanded;set{if(Traction is {} t)t.Sanded=value;else contactSanded=value;}}
    public float SlipFactor {get=>Traction?.Slip??slipFactor;set{if(Traction is {} t)t.Slip=value;else slipFactor=value;}}
    public void Update(EngineData engine,NativeDccMomentum motion,NativeControlEffort effort,
        float dt,float frameDt,float handle,int reverser,int dynamicMode,bool reversed,
        bool stop,double mass,double tractionLimit,bool sanding,Action publishSlip)
    {
        if(sharedEffort is not null&&!ReferenceEquals(sharedEffort,effort))throw new InvalidDataException("Foreign realistic motor effort owner.");
        if(!(engine.MotorResistance>0))return;
        float notch=(int)(handle*800f+.5f)/100f;
        void Impulse(double value)=>Physics.ApplyImpulse(motion,value,frameDt,tractionLimit,
            sanding,ContactSanded,SlipFactor,publishSlip);
        if(dynamicMode!=0)
        {
            if(dynamicMode==2&&reverser!=1)
            {
                float table=NativeForceTable.Sample(engine.DynamicBrake,MathF.Abs((float)(motion.Momentum/mass)),notch);
                double impulse=(double)((dt*1000f)*table),before=motion.Momentum;
                if(before>0)impulse=-(impulse<=before?impulse:before);
                else{double magnitude=-before;impulse=impulse<=magnitude?impulse:magnitude;}
                Physics.RequestedForce=(double)(float)(impulse/(double)dt);Impulse(impulse);return;
            }
            Physics.RequestedForce=0;return;
        }
        if(stop||reverser is not(0 or 2)){Physics.RequestedForce=0;return;}
        bool forward=reverser==2?!reversed:reversed;
        float speed=(float)(motion.Momentum/mass);if(!forward)speed=-speed;
        float force=NativeForceTable.Sample(engine.ThrottlePower,speed,notch);
        double magnitudeImpulse=(double)((dt*1000f)*force),signedImpulse=forward?magnitudeImpulse:-magnitudeImpulse;
        Physics.RequestedForce=(double)(float)(signedImpulse/(double)dt);Impulse(signedImpulse);
        motion.ControlImpulse+=magnitudeImpulse;
        Load=Math.Abs(((magnitudeImpulse*.075d)/(double)dt)/(double)engine.MaximumVoltage);
    }
    public sealed class Snapshot
    {
        public double Load {get;set;}
        public float ContactSanded {get;set;}=1.1f;
        public float SlipFactor {get;set;}=.25f;
        public NativeSteamPhysicalServices.Snapshot Physics {get;set;}=new();
        public bool Valid()=>double.IsFinite(Load)&&float.IsFinite(ContactSanded)&&float.IsFinite(SlipFactor)&&Physics is not null&&Physics.Valid();
    }
    public Snapshot Capture()=>new(){Load=Load,ContactSanded=ContactSanded,SlipFactor=SlipFactor,Physics=Physics.Capture()};
    public void Restore(Snapshot value)
    {
        if(!value.Valid())throw new InvalidDataException("Invalid original realistic motor continuation.");
        // The force/effort continuation owns +218 when bound. Keep the legacy
        // scalar for unbound component compatibility without overwriting that
        // authoritative external owner during a normal-world restore.
        load=value.Load;ContactSanded=value.ContactSanded;SlipFactor=value.SlipFactor;Physics.Restore(value.Physics);
    }
}
