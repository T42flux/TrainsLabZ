namespace TrainzLab.Engine;

/// <summary>Manager 0x57fc50..0x57fdd8 notification gates and ordered helper
/// calls. Nearby-query ownership precedes this component; main control, force
/// and driver ownership follow it. These gates do not impose a train speed cap.</summary>
public sealed class NativeManagerSpeedNotifications(NativeManagerState? sharedState=null)
{
    private readonly NativeManagerState state=sharedState??new();
    public float Limit { get=>state.Limit; set=>state.Limit=value; } // +0x180
    public float FloatingOffset { get=>state.FloatingOffset; set=>state.FloatingOffset=value; } // +0x184
    public byte FloatingEnabled { get=>state.FloatingEnabled; set=>state.FloatingEnabled=value; } // +0x188
    public float Advisory { get=>state.Advisory; set=>state.Advisory=value; } // +0x1a0
    private byte baseByte; // +0x1ac remains untouched
    public NativeManagerSpeedNotification LimitState { get; }=new();
    public NativeManagerSpeedNotification AdvisoryState { get; }=new();
    public NativeManagerSpeedNotification FloatingState { get; }=new();
    public uint Flags
    {
        get=>(uint)(baseByte|(LimitState.Active<<8)|(AdvisoryState.Active<<16)|(FloatingState.Active<<24));
        set {baseByte=(byte)value;LimitState.Active=(byte)(value>>8);AdvisoryState.Active=(byte)(value>>16);FloatingState.Active=(byte)(value>>24);}
    }
    public Action<uint,byte,float,float,string,string>? ObserveHelper { get; set; }

    public void Update(float signedSpeed,Action<string,string> message)
    {
        float speed=MathF.Abs(signedSpeed);
        Call(LimitState,0x1ad,Limit,Limit>0f,"Under speed limit","Over speed limit");
        Call(AdvisoryState,0x1ae,Advisory,Advisory>0f,"Under advisory speed limit","Over advisory speed limit");
        float floating=Limit+FloatingOffset;
        Call(FloatingState,0x1af,floating,floating>0f&&FloatingEnabled!=0,"Under floating speed limit","Over floating speed limit");

        void Call(NativeManagerSpeedNotification state,uint offset,float threshold,bool enabled,string under,string over)
        {
            if(!enabled){state.Active=0;return;}
            ObserveHelper?.Invoke(offset,state.Active,speed,threshold,under,over);
            state.Update(speed,threshold,under,over,message);
        }
    }
}
