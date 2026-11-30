using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>Source FXCorona render state. A native render call changes alpha
/// by .2, rather than a guessed duration. This state belongs to one actual
/// attachment and survives power toggles just as the native corona does.</summary>
public sealed class NativeCoronaState
{
    public float Alpha { get; set; }
    public float Growth { get; init; } = 3;
    public float DistanceScale { get; init; } = 60;
    public float MaximumDistance { get; init; } = 1000;
    public float MinimumDistance { get; init; } = 1;
    public bool Directional { get; init; } = true;
    public bool DistanceFade { get; init; } = true;
}

/// <summary>Untouched ANG1 policy/math contracts executed independently by
/// probe_light_update.py and probe_corona_render.py. Projection and OpenGL
/// surface-light photometry are separate consumers.</summary>
public static class NativeLighting
{
    /// <summary>Original TimeRateRule converts local clock hours to a phase
    /// whose zero is noon. FXEnvironmental::Sample (0x26a7bc) then supplies
    /// env+0x8c. This scalar is separate from the port's sky-color palette.</summary>
    public static float EnvironmentNightFactor(double hours)
    {
        double h=EnvironmentClock.Wrap(hours);
        float phase=(float)((h<12?h+12:h-12)/24);
        return EnvironmentNightFactorFromPhase(phase);
    }

    /// <summary>Exact original float constants and strict dawn/dusk branches;
    /// the upper dusk endpoint is one float below the rounded 0.74 literal.</summary>
    public static float EnvironmentNightFactorFromPhase(float phase)
    {
        if(phase>.26f&&phase<.32f)return (phase-.26f)/.06f;
        float duskEnd=BitConverter.Int32BitsToSingle(unchecked((int)0x3f3d70a3));
        if(phase>.68f&&phase<duskEnd)return (phase-.68f)/-.06f+1;
        return phase>=.29f&&phase<=.71f?1:0;
    }

    /// <summary>JIRF9f ATCH matrices are row bases: original2ad1a4 feeds them
    /// to b02cc4, whose quaternion13023c transforms the local point direction.
    /// All217 shipped emitter vectors were compared with those original ARM
    /// functions. Convert axes only after this source-space rotation.</summary>
    public static Vector3 AttachmentFacing(Vector3 position,IReadOnlyList<float> rotation)
    {
        if(rotation.Count!=9)throw new InvalidDataException("Original ATCH rotation requires9 floats");
        Vector3 p=new(position.X,-position.Z,position.Y);
        Vector3 raw=new(p.X*rotation[0]+p.Y*rotation[3]+p.Z*rotation[6],
            p.X*rotation[1]+p.Y*rotation[4]+p.Z*rotation[7],
            p.X*rotation[2]+p.Y*rotation[5]+p.Z*rotation[8]);
        Vector3 facing=new(raw.X,raw.Z,-raw.Y);
        if(facing.LengthSquared==0)throw new InvalidDataException("Original corona direction is zero");
        return Vector3.Normalize(facing);
    }

    public static NativeCoronaState SignalCorona()=>new()
        {Growth=3,DistanceScale=30,MinimumDistance=.1f,MaximumDistance=600};

    /// <summary>Original9f5c0c headlamp contribution before saturating addition
    /// to the existing packed vertex RGB. +48 is cone angle, +4c is range.
    /// Native highbeam changes these by .5 and .25 respectively.</summary>
    public static int SurfaceLightByte(float distance,float angleDegrees,float incidence,bool highbeam)
    {
        float power=highbeam?1f:.25f,range=400*power,cone=highbeam?45f:22.5f;
        if(distance<=0||distance>=range||incidence<=0)return 0;
        float angle=(float)Math.Cos((angleDegrees*MathF.PI)/180f);
        float threshold=(float)Math.Cos((cone*MathF.PI)/180f);
        if(angle<threshold)return 0;
        float gain=(1f/.02f)/distance;
        if(angle>0)gain*=(float)Math.Pow(angle,15f);
        if(distance<range*.1f)gain*=(1f/(range*.1f))*distance;
        float value=gain*(.3f*power+.4f*power*incidence);
        return Math.Clamp((int)(value*255),0,255);
    }

    /// <summary>0x536e08: physical control direction and raw contact references,
    /// not a train's current velocity or its pneumatic connected bytes.</summary>
    public static int ActiveEnd(bool power,bool requiresFuel,double fuel,
        byte orientation,bool frontReference,bool rearReference)
    {
        if(!power||(fuel<=0&&requiresFuel))return 0;
        return orientation==0?(frontReference?0:1):(rearReference?0:2);
    }

    /// <summary>0x536e08 per-corona target; ordinal counts primary lamps first,
    /// then ditch lamps. The flashing branch intentionally ignores beam divisor.</summary>
    public static float TargetAlpha(float environment,bool highbeam,
        bool auxiliary,bool flashing,int ordinal,float clock,float flashScale,
        float lowDivisor,float highDivisor)
    {
        float value=.8f+environment*.2f;
        if(auxiliary&&flashing)
        {
            float phase=ordinal*MathF.PI+clock*4f*flashScale;
            float wave=(float)Math.Sin((double)phase)*.65f+.5f;
            return value*Math.Clamp(wave,0,1);
        }
        return value/(highbeam?highDivisor:lowDivisor);
    }

    /// <summary>0x25d3cc: alpha ramp per render call, capped by current target.</summary>
    public static float AdvanceAlpha(float current,float target,bool visible)
        => visible?MathF.Min(current+.2f,target):MathF.Max(current-.2f,0);

    public static float Radius(float baseSize,float depth,float distanceScale,float growth)
        =>baseSize*(1+MathF.Min(depth/distanceScale,growth));

    /// <summary>0x25d3cc final packed RGBA alpha: squared-distance fade and
    /// directional dot magnitude, truncated to the original byte channel.</summary>
    public static float RenderAlpha(float current,float distanceSquared,
        float minimumDistance,float maximumDistance,float facingDot,bool directional,bool fade)
    {
        float attenuation=fade?1-Math.Clamp((distanceSquared-minimumDistance*minimumDistance)/
            (maximumDistance*maximumDistance-minimumDistance*minimumDistance),0,1):1;
        if(directional)current*=MathF.Min(MathF.Abs(facingDot),1);
        float alpha=current*attenuation;
        return Math.Clamp((int)(alpha*255),0,255)/255f;
    }

    /// <summary>Native camera-space depth bias is three metres towards camera,
    /// with the quad scaled by the same ratio so its projected size is stable.</summary>
    public static float DepthBiasScale(float depth)=>MathF.Max(depth-3,1)/depth;
}
