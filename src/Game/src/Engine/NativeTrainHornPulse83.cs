namespace TrainzLab.Engine;

/// <summary>Original Train.SoundHorn563cb0: set manager193 and retain the
/// longer194 timer, imposing a one-second minimum by the original ordered
/// binary32 LT comparison. A NaN remains NaN;580450's existing tick clears it.</summary>
public static class NativeTrainHornPulse83
{
    public static (byte Pulse,float Remaining) Request(float remaining)
    {
        if(remaining<1f)remaining=1f;
        return (1,remaining);
    }
}
