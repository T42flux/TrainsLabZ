namespace TrainzLab.Engine;

/// <summary>Original steam thermal components. Arrays retain double-slot order
/// for cross-comparison with 0x885720 constructors and the native update bodies.
/// The live cylinder/gear/wheel/SteamEngineControls owner is a separate integration;
/// this class does not replace its missing services with invented traction.</summary>
public sealed class NativeSteamThermodynamics
{
    public double[] Firebox {get;}=new double[23];
    public double[] Boiler {get;}=new double[12];
    public double[] Regulator {get;}=new double[7];
    public sealed class Valve
    {
        public double Pressure {get;init;}
        public double Flow {get;init;}
        public double Hysteresis {get;init;}
        public bool Open {get;set;}
    }
    public Valve LowValve {get;}
    public Valve HighValve {get;}
    public Valve AtmosphericValve {get;}
    /// <summary>Original generic spec parser0x5dbf78 places motor.surface-area
    /// at+0x1c8. Its tag identity is independently read from original initialized
    /// tag0xf1d8f4; this apparently unusual boiler input is preserved exactly.</summary>
    public NativeSteamThermodynamics(EngineData engine):this(new NativeSteamSpecification(engine),engine.SurfaceArea){}
    public NativeSteamThermodynamics(NativeSteamSpecification s,double sharedSpec1c8)
    {
        // 0x888078, 0x8881e0, 0x8881a0, wired in 0x885720.
        var f=Firebox;
        f[0]=s[0x320];f[2]=0;f[3]=s[0x360];f[4]=s[0x2d0];f[5]=s[0x2c8];
        f[6]=s[0x2b8];f[7]=s[0x2b0];f[8]=(f[7]+f[6])*.5;
        f[9]=s[0x2a8];f[10]=s[0x398];f[12]=s[0x2d8];f[13]=s[0x2e0];
        f[14]=s[0x310];f[15]=s[0x318];f[16]=s[0x288]*1000;
        f[17]=s[0x2e8];f[18]=s[0x380];f[19]=s[0x388];f[20]=s[0x390];
        // 0x8884f8. Shared EngineSpec+1c8 is the source surface-area scalar.
        var b=Boiler;
        b[0]=s[0x328];b[1]=s[0x250];b[2]=s[0x330];b[3]=b[1];
        b[4]=s[0x230];b[5]=sharedSpec1c8;b[6]=0;b[7]=101325.01;
        b[8]=s[0x2f8];b[9]=s[0x300];b[10]=s[0x308];b[11]=s[0x3a0];
        // 0x8887a8 and the +0x30 superheat write in the real initializer.
        var r=Regulator;
        r[0]=s[0x338];r[1]=s[0x340];r[2]=s[0x348];r[3]=s[0x350];r[4]=0;r[6]=s[0x370];
        LowValve=new(){Pressure=s[0x288]*1000,Flow=s[0x290],Hysteresis=34473};
        HighValve=new(){Pressure=s[0x298]*1000,Flow=s[0x2a0],Hysteresis=34473};
        AtmosphericValve=new(){Pressure=101325,Flow=30,Hysteresis=0};
    }

    /// <summary>Original firebox update0x889c10. Its inputs belong to the
    /// regulator/boiler/gear owner, not the UI throttle by assumption.</summary>
    public void UpdateFirebox(float dt,double speed,double cutoff,double chestPressure,double boilerPressure,double boilerTemperature)
    {
        var p=Firebox;
        double draft=(Math.Abs(speed)/p[14])*(Math.Abs(cutoff)/p[15])*(chestPressure/p[16]);
        draft=draft+(p[2]*p[3]*(boilerPressure/p[16]))/(draft*3+1);
        p[21]=draft;
        if(draft>1)p[0]=p[0]*((draft-1)*(double)dt*(-.01)+1);
        double temperature=p[8],maximum=p[7];
        double burn=Math.Sqrt((draft*temperature)/maximum);
        double coal=p[0],ideal=p[10];p[22]=burn;
        if(coal<=ideal)burn*=coal/ideal;else burn/=((coal-ideal)/ideal+1);
        p[22]=burn;
        burn=(double)dt*(p[4]+(p[5]-p[4])*burn);
        if(coal<burn)burn=coal;
        double energy=burn*p[12]*p[17];coal-=burn;p[0]=coal;
        if(energy>0&&coal*p[13]>0){temperature=energy/(coal*p[13])+temperature;p[8]=temperature;}
        if(maximum<temperature){p[8]=maximum;coal=p[0];temperature=maximum;}
        double minimum=p[6];
        if(coal>ideal*BitConverter.UInt64BitsToDouble(0x3f847ae140000000)&&minimum<temperature)
        {
            double heat=(double)dt*p[19]*p[18]*((temperature-boilerTemperature)/p[20]);
            p[11]=heat;temperature=p[8]-heat/(p[0]*p[13]);
            if(minimum<=temperature)minimum=temperature;
        }
        p[8]=minimum;
    }
    /// <summary>Original0x888278 consumes and clears accumulated firebox heat;
    /// the parent calls this before adding heat to the boiler.</summary>
    public double TakeFireboxHeat()
    {double heat=Firebox[11];Firebox[11]=0;return heat;}

    private double BoilerVolume()
    {
        var p=Boiler;
        double volume=(((1/((p[1]-277)*.000088+1))/((p[7]-101325.01)*(-2.15109e-9)+1))*p[0])/(-1000)+p[4];
        return volume<=0?.1:volume;
    }
    public double BoilerSteamVolume()=>BoilerVolume();
    /// <summary>Original0x8881f0 coal consumption receiver; temperature is
    /// binary32 before promotion, including the authored273K incoming fuel.</summary>
    public void AddCoal(float amount)
    {
        var p=Firebox;double mass=p[0]+(double)amount;
        double temperature=((double)(amount*273f)+p[0]*p[8])/mass;
        p[0]=mass;p[8]=temperature;if(p[9]<mass)p[0]=p[9];if(temperature<p[6])p[8]=p[6];
    }
    /// <summary>Original0x88ed48 water receiver, retaining its source capacity
    /// branch and heat mixing rather than clipping to a guessed boiler level.</summary>
    public void AddWater(double amount,float temperature)
    {
        var p=Boiler;double old=p[0],oldTemperature=p[1],volume=p[4];
        double expansion=(1/((oldTemperature-277)*.000088+1))/((p[7]-101325.01)*(-2.15109e-9)+1);
        double total=old+amount;
        if(!(volume/100<volume+(total*expansion)/(-1000)))
        {amount=((old*expansion)/(-1000)+volume*.99)*expansion;total=old+amount;}
        p[0]=total;p[1]=((double)temperature*amount+old*oldTemperature)/total;
    }
    /// <summary>Original0x88d4e0; the atmospheric floor also changes steam mass.</summary>
    public double BoilerPressure()
    {
        var p=Boiler;double volume=BoilerVolume();
        double pressure=(p[2]*55.6*8.3145*p[3])/volume;
        if(pressure<101325.01){p[2]=(volume*101325.01)/(p[3]*8.3145*55.6);pressure=101325.01;}
        return pressure;
    }
    /// <summary>Original0x888838; pressure floor updates chest steam quantity.</summary>
    public double ChestPressure()
    {
        var p=Regulator;double pressure=(p[0]*8.3145*p[2])/p[1];
        if(pressure<101325.01){p[0]=((p[1]*101325.01)/8.3145)/p[2];pressure=101325.01;}
        return pressure;
    }
    /// <summary>Original boiler update0x88d8a8. All repeated pressure calls are
    /// retained because the pressure floor has a state mutation.</summary>
    public void UpdateBoiler(float dt,double fireboxInput,double blowerWater,double normalizedDraft)
    {
        var p=Boiler;p[3]=p[1];p[7]=BoilerPressure();
        if(p[0]<=0)p[1]=290;
        else p[1]-=((p[1]-290)*(double)dt*p[11])/p[0];
        double pressure=BoilerPressure();double log=Math.Log(pressure/100000);
        double pressureAgain=BoilerPressure();double oldTemperature=p[1];
        double efficiency=p[8]+(p[9]-p[8])*normalizedDraft;
        if(efficiency<p[10])efficiency=p[10];
        double target=99.63+log*29.719+pressureAgain/100000+273;
        double span=target-273;p[6]*=efficiency;
        double vapourTerm=Math.Log(BoilerPressure()/100000)*125.8;
        double highPressure=BoilerPressure();double correction=0;
        if(highPressure/100000>=2)correction=(BoilerPressure()/100000-2)*5.7;
        double heat=((target-oldTemperature)/span)*(417.51+vapourTerm+correction)*1000*p[0];
        double water,steam,temperature;
        if(heat>=0)
        {
            double available=p[6];
            if(available<=0){temperature=p[1];steam=p[2];goto Finish;}
            if(available<heat)
            {
                p[6]=0;steam=p[2];temperature=p[1]+(available/heat)*(target-p[1]);p[1]=temperature;goto Finish;
            }
            p[6]=available-heat;p[1]=target;
        }
        else
        {
            p[1]+=(target-p[1])*(double)dt*.05;
            p[6]+=heat*(double)dt*(-.05);
        }
        if(p[6]>0)
        {
            double coefficient=Math.Log(BoilerPressure()/100000)*(-81.267);
            double ratio=BoilerPressure()/100000;
            double additional=ratio>=4?ratio*5.7:0;
            double available=p[6];water=p[0];p[6]=0;temperature=p[1];
            double latent=(2257.92+coefficient-additional)*1000;
            if(latent<1)latent=1;
            double converted=available/latent;if(water<converted)converted=water;
            steam=p[2]+converted;p[2]=steam;p[0]=water-converted;
        }
        else{steam=p[2];temperature=p[1];}
        Finish:
        p[3]=temperature;p[2]=steam-blowerWater*fireboxInput*(double)dt;
    }
    /// <summary>Original regulator update0x88d5f8.</summary>
    public void UpdateRegulator(float dt)
    {
        var p=Regulator;var b=Boiler;p[2]=p[6]+b[1];
        double chest=ChestPressure();double chestVolume=p[1],chestTemperature=p[2];
        double boilerPressure=BoilerPressure();double boilerTemperature=b[1],volume=BoilerVolume();
        double quantity=p[0],limit=(double)dt*p[3]*p[4];
        double gain=(p[1]*((((chest*chestVolume)/chestTemperature+(boilerPressure*volume)/boilerTemperature)*boilerTemperature)/(p[1]+volume)))/(p[2]*8.3145)-quantity;
        if(limit<gain)gain=(quantity+limit)-quantity;
        gain/=55.6;
        if(gain<=0)gain=0;else if(b[2]<=gain)gain=b[2];
        b[2]-=gain;p[0]+=gain*55.6;
    }
    /// <summary>Original safety/vent valve update0x88d7b0.</summary>
    public void UpdateValve(Valve valve,float dt)
    {
        double pressure=BoilerPressure();
        if(pressure<=valve.Pressure&&(!valve.Open||BoilerPressure()<=valve.Pressure-valve.Hysteresis))
        {valve.Open=false;return;}
        if(BoilerPressure()>101400)
        {
            valve.Open=true;double transfer=(double)dt*valve.Flow;
            if(transfer<=0)transfer=0;else if(Boiler[2]<=transfer)transfer=Boiler[2];
            Boiler[2]-=transfer;return;
        }
        valve.Open=false;
    }
}
