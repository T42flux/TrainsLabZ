namespace TrainzLab.Engine;

/// <summary>Original realistic physics virtual phases89c520/89c9a8/89c558/
/// 89c6a0. Momentum aliases the existing force/constraint owner. The steam
/// virtual2c callback881f20 publishes wheel momentum; DCC services stay intact.</summary>
public sealed class NativeSteamPhysicalServices
{
    public double Resistance {get;set;}
    public double RequestedForce {get;set;}
    public bool Slipping {get;set;}
    public bool DisableSlip {get;set;}
    public float SlipBlend {get;set;}
    public double PublishedForce {get;set;}
    public double UnappliedImpulse {get;set;}
    /// <summary>Original89c740 realistic impulse receiver. The elapsed value
    /// is the original global frame float, separately owned from899f38's dt.</summary>
    public void ApplyImpulse(NativeDccMomentum motion,double impulse,float frameDt,
        double tractionLimit,bool sanding,double sandedMultiplier,double slipFactor,Action publishSlip)
    {
        double limit=tractionLimit;if(sanding)limit*=sandedMultiplier;
        float blend;
        if(slipFactor>=1)Slipping=false;
        if(slipFactor<1&&Slipping)blend=SlipBlend=1;
        else{blend=SlipBlend-frameDt;if(blend<0)blend=0;SlipBlend=blend;}
        if(Slipping)publishSlip();
        double factor=(1d-(double)blend)+slipFactor*(double)SlipBlend;
        limit=(double)frameDt*(limit*factor);
        if(Math.Abs(impulse)<=limit)UnappliedImpulse=0;
        else
        {
            double sign=impulse>0?1:impulse<0?-1:0;
            double accepted=limit*sign;
            UnappliedImpulse=(double)(float)(impulse-accepted);impulse=accepted;
        }
        motion.Momentum+=impulse;PublishedForce=(double)(float)(impulse/(double)frameDt);
    }
    public void ApplyGrade(NativeDccMomentum motion,double mass,float dt,double grade)
        =>motion.Momentum+=((double)dt*grade*mass)*(-9.8);
    public void ComputeResistance(NativeDccMomentum motion,double mass,EngineData e,
        double curve,double pressure)
    {
        double tons=mass/907.2,mph=(double)MathF.Abs((float)(motion.Momentum/mass))*2.237;
        double value=(double)e.AxleCount*29;
        value+=tons*1.3;
        value+=mph*(tons*(double)e.MovingFrictionCoefficient);
        double air=(double)e.AirDragCoefficient*(double)e.SurfaceArea;
        air=mph*air;value+=mph*air;
        value+=(tons*20)*0;
        double coefficient=mph>2*.474?(double).8f:1;
        coefficient*=tons;value+=curve*coefficient;
        double psi=(pressure-.00103341)/.0000703;if(psi<0)psi=0;
        value+=(((double)e.BrakeRatio/50)*psi)*.3;
        value=(value/tons)/91.2;Resistance=(value*.474)*mass;
    }
    public void UpdateControl(NativeDccMomentum motion,double tractionLimit,
        bool sanding,double sandedMultiplier,Action callback)
    {
        double limit=tractionLimit;if(sanding)limit*=sandedMultiplier;
        if(!DisableSlip)
        {
            if(!Slipping){if(limit<Math.Abs(RequestedForce))Slipping=true;}
            else if(Math.Abs(RequestedForce)<limit*(double).8f&&-1<=RequestedForce*motion.Momentum)Slipping=false;
        }
        callback();
    }
    public void ApplyResistance(NativeDccMomentum motion,double dt)
    {
        double m=motion.Momentum,decrement=Resistance*dt;
        if(m>0)m=m<Resistance*.05||decrement>m?0:m-decrement;
        else m=m>Resistance*(-.05)||m> -decrement?0:m+decrement;
        motion.Momentum=m;
    }
    public sealed class Snapshot
    {
        public double Resistance {get;set;}
        public double RequestedForce {get;set;}
        public bool Slipping {get;set;}
        public bool DisableSlip {get;set;}
        public float SlipBlend {get;set;}
        public double PublishedForce {get;set;}
        public double UnappliedImpulse {get;set;}
        public bool Valid()=>double.IsFinite(Resistance)&&double.IsFinite(RequestedForce)&&float.IsFinite(SlipBlend)&&double.IsFinite(PublishedForce)&&double.IsFinite(UnappliedImpulse);
    }
    public Snapshot Capture()=>new(){Resistance=Resistance,RequestedForce=RequestedForce,Slipping=Slipping,DisableSlip=DisableSlip,SlipBlend=SlipBlend,PublishedForce=PublishedForce,UnappliedImpulse=UnappliedImpulse};
    public void Restore(Snapshot s)
    {if(!s.Valid())throw new InvalidDataException("Invalid realistic physics continuation.");Resistance=s.Resistance;RequestedForce=s.RequestedForce;Slipping=s.Slipping;DisableSlip=s.DisableSlip;SlipBlend=s.SlipBlend;PublishedForce=s.PublishedForce;UnappliedImpulse=s.UnappliedImpulse;}
    public NativeEngineControlTick.Services Wrap(NativeEngineControlTick.Services dcc,
        NativeSteamControlOwner steam,NativeDccMomentum motion,EngineData engine,
        Func<uint> mode,Func<double> mass,Func<double> curve,Func<double> pressure,
        Func<double> tractionLimit,Func<bool> sanding)
        =>WrapControl(dcc,dt=>steam.LiveServices!.PhysicalUpdate(dt,steam.Wheels.State[16]),motion,engine,mode,mass,curve,pressure,tractionLimit,sanding,()=>steam.ContactSanded);
    public NativeEngineControlTick.Services WrapControl(NativeEngineControlTick.Services dcc,
        Action<float> physicalControl,NativeDccMomentum motion,EngineData engine,
        Func<uint> mode,Func<double> mass,Func<double> curve,Func<double> pressure,
        Func<double> tractionLimit,Func<bool> sanding,Func<double> sandedMultiplier)
    {
        bool Realistic()=>mode()!=1;
        return new(){Grade=dcc.Grade,PhysicsPresent=dcc.PhysicsPresent,
            PhysicsGrade=(dt,grade)=>{if(Realistic())ApplyGrade(motion,mass(),dt,grade);else dcc.PhysicsGrade(dt,grade);},
            PhysicsResistance=()=>{if(Realistic())ComputeResistance(motion,mass(),engine,curve(),pressure());else dcc.PhysicsResistance();},
            PhysicsControl=dt=>{
                if(Realistic())UpdateControl(motion,tractionLimit(),sanding(),sandedMultiplier(),()=>physicalControl(dt));
                else dcc.PhysicsControl(dt);
            },
            PhysicsApplyResistance=dt=>{if(Realistic())ApplyResistance(motion,dt);else dcc.PhysicsApplyResistance(dt);},
            SharedControls=dcc.SharedControls,Specification=dcc.Specification,Power=dcc.Power,Clock=dcc.Clock};
    }
}
