namespace TrainzLab.Engine;

/// <summary>DiscreetRampingSound::Update (original ARM 0x1dfbd8).
/// State 0 steady, 1 rising, 2 falling, 3 reversed down, 4 reversed up.</summary>
public static class NativeEngineSchedule
{
    // TrainCar 0x5382cc binds this table (0xe18268), terminated by -100.
    // Normal diesel branch 0x5423a8 / 0x542c80 supplies a 0.125 idle floor
    // or throttle * 0.875. Peak-history mode has a separate native producer.
    public static readonly float[] Thresholds = [.1f,.2f,.3f,.4f,.5f,.6f,.7f,.8f];
    public static float Input(float throttle)
    {
        throttle=Math.Clamp(throttle,0,1);
        return throttle<=.125f?.125f:throttle+throttle*-.125f;
    }
    public static int Target(float input)
    {
        int index=0;
        while(index<Thresholds.Length && input>=Thresholds[index])index++;
        return index;
    }
    public readonly record struct Action(int State,int Notch);
    public static Action? Next(int state,int notch,int desired,double now,double deadline)
    {
        switch(state)
        {
            case 0:
                if(desired>notch)return new(1,notch);
                if(desired<notch)return new(2,notch);
                break;
            case 1:
                if(desired<=notch)return new(3,notch);
                if(now>deadline)return new(0,notch+1);
                break;
            case 2:
                if(desired>notch)return new(4,notch-1);
                if(now>deadline)return new(0,notch-1);
                break;
            case 3:
                if(desired>notch)return new(4,notch);
                if(now>deadline)return new(0,notch);
                break;
            case 4:
                if(desired<=notch)return new(3,notch);
                if(now>deadline)return new(0,notch+1);
                break;
        }
        return null;
    }
    public static (int From,int To) Clip(int state,int notch) => state switch
    {
        1 or 4 => (notch,notch+1),
        2 => (notch,notch-1),
        3 => (notch+1,notch),
        _ => (notch,notch),
    };
    /// <summary>Original transition setter1df150 +4c deadline, consumed by
    /// factory1dd8f4 before its separate500ms steady release. Falling state2
    /// uses source float0x3f333333; incoming fade duration is a distinct owner.</summary>
    public static float SteadyHoldSeconds(int state)=>state switch
    {
        1 or 3 or 4 => .5f,
        2 => .7f,
        _ => 0f,
    };
    public static int FadeInMs(int state)=>state is 3 or 4?250:500;
}
