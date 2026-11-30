namespace TrainzLab.Engine;

/// <summary>Original cylinder/valve-gear/angle components. Field slots match
/// 0x88a9b8 and helpers0x88dc60/0x88dda0/0x889a60 for independent comparisons.
/// Wheel force integration and the complete controls parent are separate owners.</summary>
public sealed class NativeSteamMechanical
{
    public IReadOnlyList<double[]> Cylinders=>cylinders;
    private readonly List<double[]> cylinders=new();
    private readonly float[] offsets;
    private readonly NativeSteamThermodynamics thermal;
    public float Cutoff {get;set;}=.75f;
    public double Lap {get;}
    public int Direction {get;private set;}=-1;
    internal void RestoreDirection(int direction)
    {if(direction is not(-1 or 1))throw new InvalidDataException("Invalid steam gear direction.");Direction=direction;}
    public double WheelAngle {get;set;}
    public double TotalAngle {get;set;}
    public double AngularVelocity {get;set;}
    private const double Atmospheric=101325.01,Gas=8.3145;
    public NativeSteamMechanical(NativeSteamSpecification spec,NativeSteamThermodynamics thermal)
    {
        this.thermal=thermal;Lap=spec[0x358];offsets=(float[])spec.AngularOffsets.Clone();
        foreach(float angle in offsets)
        {
            var p=new double[14];p[0]=spec[0x268];p[2]=spec[0x258];p[3]=spec[0x260];
            p[4]=(p[3]-p[2])/p[0];p[1]=p[3]+p[2];
            ClampCylinder(p);p[5]=(double)(angle/MathF.PI);p[8]=273;p[9]=273;
            ClampCylinder(p);cylinders.Add(p);
        }
    }
    private static void ClampCylinder(double[] p)
    {
        if(p[0]<=0)p[0]=.2441;if(p[1]<=0)p[1]=.2;if(p[2]<=0)p[2]=.0273;
        if(p[4]<=0)p[4]=.7;if(p[5]<0)p[5]=0;if(p[6]<0)p[6]=0;
        if(p[7]<0)p[7]=0;if(p[8]<=0)p[8]=273;if(p[9]<=0)p[9]=273;
        if(double.IsNaN(p[10]))p[10]=0;if(p[11]<0)p[11]=0;if(p[12]<0)p[12]=0;
        if(double.IsNaN(p[13]))p[13]=0;
    }
    public static double CylinderVolume(double[] p,int side)=>side!=0?
        p[2]+(p[5]+1)*.5*(p[3]-p[2]):
        p[2]+((p[5]+1)*(-.5)+1)*(p[3]-p[2]);
    public static double CylinderPressure(double[] p,int side)
    {
        int q=side!=0?11:12,t=side!=0?8:9;double volume=CylinderVolume(p,side);
        double pressure=(p[q]*Gas*p[t])/volume;
        if(pressure<Atmospheric){p[q]=((volume*Atmospheric)/Gas)/p[t];return Atmospheric;}
        return pressure;
    }
    /// <summary>Original0x88dd50 accumulator; wheel update consumes this once.</summary>
    public static void UpdateCylinderForce(double[] p)
    {double front=CylinderPressure(p,1),rear=CylinderPressure(p,0);p[10]+=(front-rear)*p[0];}
    private void Admit(double[] p,int side)
    {
        var r=thermal.Regulator;int q=side!=0?11:12,t=side!=0?8:9;
        double chest=thermal.ChestPressure(),chestVolume=r[1],chestTemperature=r[2];
        double pressure=CylinderPressure(p,side),volume=CylinderVolume(p,side),targetTemperature=r[2];
        double amount=(volume*((((chest*chestVolume)/chestTemperature+(pressure*volume)/p[t])*targetTemperature)/(volume+r[1])))/(targetTemperature*Gas)-p[q];
        if(amount>0)
        {
            p[t]=targetTemperature;double remaining=r[0]-amount;r[0]=remaining;
            if(remaining<0){amount+=remaining;r[0]=0;}
            p[q]+=amount;
        }
    }
    private static void Exhaust(double[] p,int side)
    {
        double pressure=CylinderPressure(p,side);int q=side!=0?11:12,t=side!=0?8:9;
        p[q]=((pressure+Atmospheric)*.5*CylinderVolume(p,side))/(p[t]*Gas);
    }
    private static void OppositeExhaust(double[] p,int side,double pressurePlusAtmosphere)
    {
        int q=side!=0?11:12,t=side!=0?8:9;
        p[q]=(pressurePlusAtmosphere*.5*CylinderVolume(p,side))/(p[t]*Gas);
    }
    /// <summary>Original0x88dda0 branch ordering and binary32 cutoff expressions.</summary>
    public void UpdateGear()
    {
        foreach(var p in cylinders)
        {
            double position=(p[5]+1)*.5;
            int initial=p[6]<(double)MathF.PI*.5||p[6]>(double)MathF.PI*1.5?1:-1;
            Direction=initial;float cutoff=Cutoff;
            if(cutoff>0)
            {
                Direction=-initial;
                if(Direction==1)
                {
                    if((double)(1f-cutoff)-Lap<position)
                    {
                        if((double)(1f-cutoff)<position)Admit(p,0);
                        p[8]=300;p[11]=(CylinderVolume(p,1)*Atmospheric)/2494.3500000000004;
                    }
                    else if(position<Lap)Exhaust(p,0);else Exhaust(p,1);
                }
                else
                {
                    if(position<(double)cutoff+Lap)
                    {
                        double pressure=CylinderPressure(p,1)+Atmospheric;
                        if(position<(double)cutoff)Admit(p,1);
                        OppositeExhaust(p,0,pressure);
                    }
                    else if(position<=1-Lap)Exhaust(p,0);else Exhaust(p,1);
                }
            }
            else if(cutoff<0)
            {
                if(initial==1)
                {
                    if(position>(double)(cutoff+1f)-Lap)
                    {
                        double pressure=CylinderPressure(p,0)+Atmospheric;
                        if((double)(cutoff+1f)<position)Admit(p,0);
                        OppositeExhaust(p,1,pressure);
                    }
                    else if(position<Lap)Exhaust(p,0);else Exhaust(p,1);
                }
                else
                {
                    if((double)(-cutoff)+Lap<=position)
                    {if(position<=1-Lap)Exhaust(p,0);else Exhaust(p,1);}
                    else
                    {
                        double pressure=CylinderPressure(p,1)+Atmospheric;
                        if(position<(double)(-cutoff))Admit(p,1);
                        OppositeExhaust(p,0,pressure);
                    }
                }
            }
        }
    }
    /// <summary>Original0x889a60; source angular offsets remain radians and the
    /// exact native two-pi literal is twice binary32 pi, not Math.PI.</summary>
    public void AdvanceAngles(float dt)
    {
        double delta=(double)dt*AngularVelocity;double angle=WheelAngle+delta;
        TotalAngle+=delta;double period=2d*MathF.PI;
        while(angle<0)angle+=period;
        angle%=period;WheelAngle=angle;
        for(int i=0;i<cylinders.Count;i++)
        {
            var p=cylinders[i];p[6]=(angle+(double)offsets[i])%period;
            p[5]=Math.Sin(p[6]);
            double sign=AngularVelocity<0?-1:AngularVelocity!=0?1:0;
            p[13]=Math.Cos(angle+(double)offsets[i])*sign;
        }
    }
}
