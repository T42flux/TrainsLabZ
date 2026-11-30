using System.Diagnostics;

namespace TrainzLab.Engine;

/// <summary>A real upper bound between rendered frame starts, independent of
/// the monitor's refresh rate. VSync can still select a lower cadence.</summary>
internal sealed class RenderFrameLimiter
{
    private long _last;
    public void Wait()=>Wait(SimulationCadence.MaximumFramesPerSecond);

    /// <summary>Zero means uncapped. Reset the old deadline when disabled so
    /// re-enabling a limit never repays a previous capped/uncapped interval.</summary>
    public void Wait(double maximumFramesPerSecond)
    {
        if(!double.IsFinite(maximumFramesPerSecond)||maximumFramesPerSecond<0)
            throw new ArgumentOutOfRangeException(nameof(maximumFramesPerSecond));
        if(maximumFramesPerSecond==0){_last=0;return;}
        long minimumTicks=(long)Math.Ceiling(Stopwatch.Frequency/maximumFramesPerSecond);
        long now = Stopwatch.GetTimestamp();
        if (_last != 0)
        {
            long deadline = _last + minimumTicks;
            while (now < deadline)
            {
                double remainingMs = (deadline - now) * 1000.0 / Stopwatch.Frequency;
                if (remainingMs > 2) Thread.Sleep(1);
                else if (remainingMs > .5) Thread.Yield();
                else Thread.SpinWait(32);
                now = Stopwatch.GetTimestamp();
            }
        }
        _last = now;
    }
}
