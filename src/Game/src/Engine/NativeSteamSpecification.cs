namespace TrainzLab.Engine;

/// <summary>Steam-specific portion of original SteamEngineSpec constructor
/// 0x5ddaa8. Scalar getters return binary32 before promotion to binary64.
/// Offsets identify the original fields; they are not a serialized pointer layout.
/// This parser does not claim ownership of the live SteamEngineControls parent.</summary>
public sealed class NativeSteamSpecification
{
    private readonly Dictionary<int,double> fields=new();
    public IReadOnlyDictionary<int,double> Fields=>fields;
    public double this[int offset]=>fields[offset];
    public float[] AngularOffsets {get;}
    public int NumberCylinders {get;}
    public int PowerStrokes {get;}
    public int DuplicateCorrection {get;}
    public bool HasSpeed {get;}

    public NativeSteamSpecification(EngineData engine)
    {
        if(engine.Kind!="steam-engine"||engine.TrainzBuild is not {} build)
            throw new InvalidDataException("Original steam specification and source build required.");
        var values=engine.SteamParameters;
        float F(string name,float fallback)=>values.TryGetValue(name,out var v)&&v.Length>0?v[0]:fallback;
        double Put(int offset,string name,float fallback)
        {double value=F(name,fallback);fields.Add(offset,value);return value;}
        bool old=build<2.8f;
        double volume=Put(0x230,"boiler-volume",0);
        if(old)fields[0x230]=volume/=1000;
        Put(0x238,"minimum-volume",(float)(volume*800));
        Put(0x240,"maximum-volume",(float)(volume*900));
        Put(0x248,"fusible-plug-volume",(float)(volume*750));
        Put(0x220,"water-injector-rate",3);
        Put(0x228,"water-injector-rate2",0);
        double temperature=Put(0x250,"initial-boiler-temperature",423);
        if(old&&temperature<450)fields[0x250]=450;
        Put(0x288,"safety-valve-low-pressure",0);
        Put(0x290,"safety-valve-low-flow",.5f);
        Put(0x298,"safety-valve-high-pressure",0);
        Put(0x2a0,"safety-valve-high-flow",1);
        if(old){fields[0x290]=.5;fields[0x2a0]=1;}
        double coal=Put(0x2a8,"max-coal-mass",1000);
        Put(0x2b0,"max-fire-temperature",1300);
        Put(0x2b8,"min-fire-temperature",500);
        Put(0x2c0,"shovel-coal-mass",5);
        if(old)
        {
            fields[0x2c8]=.5;
            fields[0x2d0]=BitConverter.UInt64BitsToDouble(0x3f847ae140000000);
            fields[0x2d8]=27912000;
        }
        else
        {
            Put(0x2c8,"burn-rate",.5f);
            Put(0x2d0,"burn-rate-idle",.01f);
            Put(0x2d8,"fuel-energy",27912000);
        }
        Put(0x2e0,"fuel-specific-heat-capacity",1260);
        Put(0x2e8,"firebox-efficiency",.75f);
        double minimum=Put(0x258,"piston-volume-min",0);
        double maximum=Put(0x260,"piston-volume-max",0);
        if(old){fields[0x258]=minimum/=1000;fields[0x260]=maximum/=1000;}
        double area=Put(0x268,"piston-area",0);
        fields[0x270]=(maximum-minimum)/area;
        AngularOffsets=values.TryGetValue("piston-angular-offsets",out var offsets)&&offsets.Length>0?
            (float[])offsets.Clone():new[]{0f,MathF.PI};
        NumberCylinders=(int)F("number-cylinders",2);
        PowerStrokes=(int)F("number-power-strokes",old?1:2);
        int correction=0;
        // The original fallback creates its two angles after duplicate counting.
        if(offsets is {Length:>0})
            for(int a=0;a<offsets.Length;a++)for(int b=a+1;b<offsets.Length;b++)
                if(offsets[a]==offsets[b])correction=unchecked(correction+PowerStrokes);
        DuplicateCorrection=correction;
        Put(0x2f0,"blower-water-rate",0);
        Put(0x2f8,"boiler-efficency-idle",.75f);
        Put(0x300,"boiler-efficency",.5f);
        Put(0x308,"boiler-efficency-min",.25f);
        HasSpeed=values.ContainsKey("speed");
        Put(0x310,"speed",10);
        Put(0x318,"cutoff",.4f);
        double ideal=Put(0x398,"ideal-coal-mass",(float)(coal*.5));
        Put(0x380,"firebox-heating-surface-area",20);
        Put(0x388,"firebox-thermal-conductivity",10);
        Put(0x390,"firebox-plate-thickness",.016f);
        Put(0x320,"starting-coal",(float)ideal);
        // Native multiplies after conversion to binary32 at 0x5de6e8.
        Put(0x328,"starting-water",(float)volume*850f);
        Put(0x330,"starting-boiler-steam",10);
        fields[0x338]=0;
        Put(0x340,"steam-chest-volume",.25f);
        Put(0x350,"steam-chest-max-flow",150);
        Put(0x358,"valve-lap-percent",.05f);
        Put(0x360,"blower-effect",.5f);
        Put(0x368,"hand-brake-max-force",1000);
        double superheat=Put(0x370,"super-heating-constant",100);
        fields[0x348]=superheat+fields[0x250];
        Put(0x378,"tractive-effort-constant",(float)AngularOffsets.Length*.4f);
        Put(0x3a0,"boiler-heat-loss",2);
        Put(0x3a8,"blower-max-flow",2.5f);
    }
}
