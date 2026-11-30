using System.Runtime.InteropServices;

namespace TrainzLab.Engine;

/// <summary>build97-fix5 (phone lag): Android ignores .NET's Thread.Priority (Mono maps it to a scheduling policy whose
/// priority range is 0..0), so the world-step worker ran at the default nice value next to every background thread.
/// Android's own display threads use nice -4 (Process.THREAD_PRIORITY_DISPLAY); the world step is on the frame's
/// critical path, so it asks for the same. No effect on other platforms; any failure leaves the thread as it was.</summary>
internal static class ThreadPriority97f5
{
    internal const int Display = -4;
    internal static string Status { get; private set; } = "not applied";
    [DllImport("libc", SetLastError = true)] private static extern int gettid();
    [DllImport("libc", SetLastError = true)] private static extern int setpriority(int which, int who, int prio);

    internal static void RaiseCurrentThreadOnAndroid(int nice = Display)
    {
        if (!OperatingSystem.IsAndroid()) { Status = "not Android"; return; }
        try
        {
            int tid = gettid();
            // PRIO_PROCESS (0) with a thread id sets that thread's nice value on Linux.
            Status = setpriority(0, tid, nice) == 0 ? $"thread {tid} nice {nice}" : $"setpriority failed ({Marshal.GetLastPInvokeError()})";
        }
        catch (Exception error) when (error is DllNotFoundException or EntryPointNotFoundException)
        {
            Status = "failed: " + error.GetType().Name;
        }
    }
}
