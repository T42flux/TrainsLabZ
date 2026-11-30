namespace TrainzLab.Platform.Android;

/// <summary>Uses Android's monotonic uptime domain, shared with MotionEvent.EventTime.
/// Simulation pause and wall clock changes do not alter these timestamps.</summary>
public sealed class AndroidClock : IPlatformClock
{
    public double Seconds => global::Android.OS.SystemClock.UptimeMillis() * 0.001;
    public static double FromEventTime(long uptimeMilliseconds) => uptimeMilliseconds * 0.001;
}
