namespace TrainzLab.Engine;

/// <summary>Original TrainCar extra rolling loop, ARM 0x5299e8.
/// Actor +8d0 and derail +9b0 gate it; speed input is signed m/s.</summary>
public static class NativeWheelAudio
{
    public const int FadeMilliseconds=500;
    // Backend slot +0x24 ignores the caller's second (100) argument.
    // 0x18bb58 emits AL_REFERENCE_DISTANCE=15 and AL_MAX_DISTANCE=10000.
    public const float ReferenceDistance=15,MaxDistance=10000;
    public readonly record struct Update(bool Active,float Gain,bool Start,int ReleaseMs);
    public static Update Evaluate(float speedMps,bool enabled,bool derailed,bool existing)
    {
        if(!enabled || derailed)return new(false,0,false,existing?FadeMilliseconds:0);
        float kmh=(float)((double)speedMps*3.6);
        if(!existing && kmh<=20)return new(false,0,false,0);
        return new(true,Math.Clamp((kmh-20)/300,0,.5f),!existing,0);
    }
}
