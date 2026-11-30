namespace TrainzLab.Engine;

/// <summary>Original Animation scalar/frame owners: ctor9900a4, flag receiver
/// 98f908, rate receiver98fac4, interpolation98fbd8 and local time99251c.
/// Resource reload, KIN matrices/events and the scheduling task remain external
/// owners; reproducing these stores alone does not implement skeletal rendering.</summary>
public sealed class NativeAnimationState
{
    public uint Flags {get;set;}
    public byte ResourceFlags {get;set;}
    public float Phase {get;set;}
    public float End {get;set;}=1;
    public byte Active {get;set;}
    public float Age {get;set;}
    public float Rate {get;set;}=1;
    public uint PreviousFrame {get;set;}
    public uint FrameA {get;set;}
    public uint FrameB {get;set;}
    public float Blend {get;set;}
    public uint FrameCount {get;set;}
    public float Duration {get;set;}
    public float Period {get;set;}
    public float Fps {get;set;}=1;
    public readonly record struct Publication(uint Previous,uint FrameA,uint FrameB,float Blend,int Loops);

    private static int Truncate(float value)=>float.IsNaN(value)?0:
        value>=2147483648f?int.MaxValue:value<=-2147483648f?int.MinValue:(int)value;

    public void SetFlag(uint mask,bool enabled)
    {
        uint old=Flags;
        if((mask&2)!=0)
        {
            if(enabled&&(old&2)==0)
            {
                if(Rate>0)Rate=-Rate;
                if(Phase<0)Phase=1;
                End=0;
            }
            else if(!enabled&&(old&2)!=0)
            {
                // 98f9b8 BMI: unordered keeps the incoming NaN sign.
                if(Rate<0)Rate=-Rate;
                if(Phase>=1)Phase=0;
                End=1;
            }
        }
        Flags=enabled?old|mask:old&~mask;
    }

    public void SetRate(float value)
    {
        // Source ordered comparisons retain signed zero/NaN branch behaviour.
        // BMI (forward) / BLE (reverse) preserve an unordered input;
        // translating these as negated comparisons would flip NaN signs.
        if((Flags&2)==0?value<0:value>0)value=-value;
        float adjusted=MathF.Abs(value)>=10000?(value<0?-1000:1000):value;
        if((Flags&0x20)==0)Rate=adjusted;
        else if(Period==0)
        {
            Rate=adjusted<0?-1:1;
            if(adjusted!=0)Active=1;
            return;
        }
        else Rate=(adjusted*Duration)/Period;
        if(adjusted!=0)Active=1;
    }

    public void Interpolate()
    {
        uint last=unchecked(FrameCount-1);
        float position=(float)last*Phase;
        int lower=Truncate(position);
        float upperPosition=position+1;
        uint upper=upperPosition>0?unchecked((uint)Truncate(upperPosition)):0;
        if((Flags&1)!=0)
        {
            if(last<=upper)upper=unchecked(upper-last);
        }
        else if(FrameCount<=upper)upper=last;
        if((Flags&2)==0)
        {
            FrameA=unchecked((uint)lower);FrameB=upper;
            Blend=position-(float)lower;
        }
        else
        {
            FrameA=upper;FrameB=unchecked((uint)lower);
            Blend=1-(position-(float)lower);
        }
    }

    /// <summary>534f14's physical direct-drive write: normalized incoming
    /// wheel angle is clamped by ordered source comparisons, then interpolated.</summary>
    public void SetDirectDrivePhase(float fraction)
    {
        float value=fraction>1?1:fraction>=0?fraction:0;
        if(Phase==value)return;
        Phase=value;Active=1;Interpolate();PreviousFrame=FrameA;
    }

    /// <summary>Local99251c time arithmetic and frame publication. A required
    /// callback separates scalar/frame proof from the actual resource/renderer
    /// owner. Reload is also explicit and returns original status3.</summary>
    public uint Advance(float dt,Action<Publication> publish,Action? reload=null)
    {
        ArgumentNullException.ThrowIfNull(publish);
        return Advance(dt, publish, static (emit, frame) => emit(frame), reload);
    }

    internal uint Advance<T>(float dt, T receiver, Action<T,Publication> publish, Action? reload = null)
    {
        if((Flags&0x100)!=0)return 0;
        Age+=dt;
        if(Active==0)return 0;
        if(Rate==0)Active=0;
        if((Flags&0x200)==0&&(ResourceFlags&1)!=0)
        {
            if(reload is null)throw new InvalidOperationException("Original animation resource reload owner is unbound.");
            reload();return 3;
        }
        float phase=Phase;
        if(FrameCount>=2)
        {
            phase=((dt*Fps)*Rate)/(float)(FrameCount-1)+phase;
            Phase=phase;
        }
        int loops=0;
        if((Flags&1)==0)
        {
            if((Flags&2)==0)
            {
                if(End<phase){loops=1;Phase=1;}
            }
            else if(!(End<=phase)){loops=1;Phase=0;}
        }
        else if(!(phase<1&&phase>=0))
        {
            float floor=MathF.Floor(phase);
            loops=Truncate(MathF.Abs(floor));Phase=phase-floor;
            if(loops>9)loops=10;
        }
        Interpolate();publish(receiver,new(PreviousFrame,FrameA,FrameB,Blend,loops));PreviousFrame=FrameA;
        return 0;
    }
}
