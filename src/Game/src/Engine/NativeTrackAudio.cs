namespace TrainzLab.Engine;

/// <summary>Original ARM 0x57e428 / 0x57e894 and OpenAL 0x18bb58.
/// Distances are metres; the speed envelope and frequency use km/h.</summary>
public static class NativeTrackAudio
{
    public readonly record struct Band(float Min, float Max, float FadeIn, float FadeOut);
    public static readonly Band Slow = new(40,80,10,20);
    public static readonly Band Medium = new(60,1000,20,0);
    public readonly record struct Subvoice(bool Active, float? Gain, int FrequencyHz);

    public static float Kmh(float speedMps) => (float)(Math.Abs((double)speedMps)*3.6);
    public static Subvoice UpdateBand(float speedMps, Band band, bool existing)
    {
        float speed=Kmh(speedMps);
        if(speed<band.Min || speed>band.Max)return new(false,null,0);
        int hz=(int)(speed*240+22050);
        if(!existing)return new(true,.4f,hz);
        // At a plateau native code leaves the last gain command intact.
        float? gain=null;
        if(speed>band.Min && speed<band.Min+band.FadeIn)
            gain=(speed-band.Min)/band.FadeIn*.4f;
        else if(speed>band.Max-band.FadeOut && speed<band.Max)
            gain=(1-(speed-(band.Max-band.FadeOut))/band.FadeOut)*.4f;
        return new(true,gain,hz);
    }

    public readonly record struct Joint(bool Play, int Variant, float Gain, int Bucket);
    public static Joint TickJoint(ref float distance, ref int bucket, ref int rotation,
        float speedMps,float dt,bool soundsEnabled=true)
    {
        distance+=MathF.Abs(dt*speedMps);
        int next=distance<5?0:distance<7.5f?1:distance<15?2:distance<17.5f?3:0;
        if(distance>=17.5f)distance-=17.5f;
        bool changed=next!=bucket;bucket=next;
        float speed=Kmh(speedMps);
        if(!soundsEnabled || !changed || speed>=50)return new(false,0,0,next);
        int variant=rotation+1;rotation=(rotation+1)&3;
        return new(true,variant,speed<40?.35f:(1-(speed-40)/10)*.35f,next);
    }
    public static float Pitch(int frequencyHz)=>Math.Clamp(frequencyHz/22050f,.01f,10f);
}

/// <summary>0x18e784: original backend fade, driven by integer milliseconds.</summary>
public struct NativeSoundFade
{
    public float Gain;
    public int RemainingMs;
    public bool FadeIn;
    public void Step(int dtMs)
    {
        if(RemainingMs<=0 || dtMs<=0)return;
        if(dtMs>=RemainingMs){Gain=FadeIn?1:0;RemainingMs=0;return;}
        if(FadeIn)Gain=MathF.Min(1,Gain+(1-Gain)*dtMs/RemainingMs);
        else Gain=MathF.Max(0,Gain-Gain*dtMs/RemainingMs);
        RemainingMs-=dtMs;
    }
}
