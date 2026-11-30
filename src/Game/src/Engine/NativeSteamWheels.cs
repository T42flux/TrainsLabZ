namespace TrainzLab.Engine;

/// <summary>Original steam wheel torque, Davis resistance, brake and adhesion
/// bodies0x88e910/0x889700/0x88e7b0/0x88e858. Slot names retain their native byte
/// offsets where the external producer's physical meaning is not established.</summary>
public sealed class NativeSteamWheels
{
    public double[] State {get;}=new double[19];
    public double[] Inputs {get;}=new double[10];
    public bool Slipping {get;set;}
    private readonly NativeSteamMechanical mechanical;
    private readonly float[] offsets;
    public NativeSteamWheels(EngineData engine,NativeSteamSpecification spec,
        NativeSteamMechanical mechanical,double mass,double sourceDiameter)
    {
        this.mechanical=mechanical;offsets=(float[])spec.AngularOffsets.Clone();
        var p=State;p[0]=1;p[3]=sourceDiameter==0?1:sourceDiameter;p[5]=mass;
        p[10]=spec[0x368];p[12]=.3;p[13]=(double)engine.BrakeRatio/50;
        p[15]=40000;p[17]=engine.DrivingWheelWeightRatio;p[18]=(double)(engine.MaxSpeedMps*1.1f);
        Inputs[0]=engine.AxleCount;Inputs[1]=engine.SurfaceArea;
        Inputs[3]=engine.MovingFrictionCoefficient;Inputs[4]=engine.AirDragCoefficient;
        Inputs[6]=40000;Inputs[7]=30000;
    }
    public double ResistanceImpulse(float dt)
    {
        var p=State;var q=Inputs;double speed=Math.Abs(p[2]*p[3]*.5)*2.237;
        // Original889700 calls internal89af98(2), whose source literal is.474.
        // The native comparison threshold is.948; no unit reinterpretation.
        double coefficient=speed<=2*.474?1:(double).8f;
        if(p[2]==0)return 0;
        double sign=p[2]<0?-1:1,tons=(p[5]*2.204)/2240;
        return (q[0]*29+tons*1.3+q[3]*tons*speed+q[4]*q[1]*speed*speed+
            coefficient*tons*Math.Abs(q[5]))*(-4.448)*sign*p[3]*.5*(double)dt;
    }
    public void UpdateHandBrake(float dt)
    {
        var p=State;double before=p[2];if(before==0)return;
        double sign=before<0?1:-1,radius=p[3]*.5;
        double change=((sign*p[10]*p[11]*radius*(double)dt)/(radius*radius))/p[5];
        double after=before+change+change;p[2]=after;if(before/after<0)p[2]=0;
    }
    public void UpdateAirBrake(float dt)
    {
        var p=State;double before=p[2];if(before==0)return;
        double sign=before<0?-1:1,radius=p[3]*.5;
        double change=((p[12]*p[14]*p[13]*(-4.448)*sign*radius*(double)dt)/(radius*radius))/p[5];
        double after=before+change+change;p[2]=after;if(before/after<0)p[2]=0;
    }
    public void Update(float dt)
    {
        var p=State;var q=Inputs;double torque=0;
        for(int i=0;i<mechanical.Cylinders.Count;i++)
        {
            var c=mechanical.Cylinders[i];double force=c[10];c[10]=0;
            torque+=Math.Cos(p[1]+(double)offsets[i])*force*c[4]*.5;
        }
        double time=dt,angular=p[2],diameter=p[3];
        torque=torque+time*p[8]+time*p[9];p[8]=0;p[9]=0;
        double limit=q[6]*p[0]*p[17],requested=Math.Abs(torque/(diameter*.5));
        double oldSpeed=diameter*angular*.5;
        bool applyResistance;
        if(limit<requested){Slipping=true;applyResistance=false;}
        else if(Slipping&&limit*q[8]<=requested)applyResistance=false;
        else {Slipping=false;applyResistance=true;}
        if(applyResistance)
        {
            double grade=((p[5]*2.204)/2240)*20*q[2]*4.448,radius=diameter*.5;
            torque=ResistanceImpulse(dt)+(torque-time*grade*radius);
            angular=p[2];diameter=p[3];
        }
        else if(1<Math.Abs(angular*diameter*.5))torque*=q[8];
        double acceleration=(((torque*time)/(diameter*.5))/(diameter*.5))/p[5];
        p[2]=acceleration+acceleration+angular;UpdateHandBrake(dt);UpdateAirBrake(dt);
        if(!Slipping){diameter=p[3];p[16]=p[2]*diameter*.5*p[5];}
        else
        {
            angular=p[2];diameter=p[3];double mass=p[5];
            double momentum=p[16]+(angular*diameter*.5-oldSpeed)*mass*q[9];p[16]=momentum;
            if(angular!=0)
            {
                double difference=((momentum+momentum)/diameter)/mass-angular;
                double sign=difference<0?-1:difference>0?1:0,radius=diameter*.5;
                double maximum=((time*mass*p[0]*.6*radius)/(radius*radius))/mass;maximum+=maximum;
                if(Math.Abs(difference)<=maximum)maximum=Math.Abs(difference);
                p[2]=angular+sign*maximum;
            }
            double grade=0-time*((mass*2.204)/2240)*20*q[2]*4.448*diameter*.5;
            double resistance=ResistanceImpulse(dt);diameter=p[3];
            double change=((time*(resistance+grade))/(diameter*.5))/p[5];
            p[16]=p[16]+change+change;
        }
        double maximumSpeed=p[18];
        if(0<maximumSpeed)
        {
            angular=p[2];double speed=Math.Abs(angular*diameter*.5);
            if(maximumSpeed<speed&&Math.Abs(oldSpeed)<speed)
            {double sign=angular<0?-1:angular!=0?1:0;p[2]=(maximumSpeed*sign+maximumSpeed*sign)/diameter;}
        }
        mechanical.WheelAngle=p[1];mechanical.AngularVelocity=p[2];mechanical.TotalAngle=p[7];
    }
    /// <summary>Original0x889bc8 accepts the current physical momentum and then
    /// advances wheel/cylinder phase once. Slip retains independent wheel speed.</summary>
    public void SetMomentumAndAdvance(double momentum,float dt)
    {
        var p=State;p[16]=momentum;
        if(!Slipping){double speed=momentum/p[5];p[2]=(speed+speed)/p[3];}
        mechanical.WheelAngle=p[1];mechanical.AngularVelocity=p[2];mechanical.TotalAngle=p[7];
        mechanical.AdvanceAngles(dt);p[1]=mechanical.WheelAngle;p[7]=mechanical.TotalAngle;
    }
    /// <summary>Original8894c0 mass receiver preserves wheel angular momentum.</summary>
    public void SetMass(double mass)
    {var p=State;double before=p[5];p[5]=mass;p[2]*=before/mass;mechanical.AngularVelocity=p[2];}
}
