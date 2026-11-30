namespace TrainzLab.Engine;

/// <summary>Original WorldState44d65c/IRadio69b364 menu-icon flash stores.
/// The integer argument is a duration in seconds. A request stores the binary32
/// clock plus that duration; the two-second phase uses the shared UI clock,
/// rather than restarting a new oscillator for each message. The original
/// source draws its second bitmap with additive blending during the first half
/// of the period and ordinary alpha blending during the other half.</summary>
public sealed class NativeSystemMenuBlink
{
    public float Deadline { get; private set; }
    public float Period { get; } = 2f;

    public void Request(float clock,int seconds) => Deadline=clock+(float)seconds;
    public void Reset() => Deadline=0;
    public bool Active(float clock) => !(Period<=0) && clock<Deadline;
    public bool Additive(float clock) => Active(clock) &&
        (double)clock%(double)Period<(double)(Period*.5f);
}
