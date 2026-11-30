using System.Diagnostics;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private static readonly bool SampleColdDriverUi97f11 =
        Environment.GetEnvironmentVariable("TRAINZLAB_SAMPLE_COLD_DRIVER_UI97F11") == "1";
    private int _driverUiSamples97f11;
    private ColdDriverUiSample97f11? _coldDriverUiDetails97f11;

    private ColdDriverUiSample97f11? CaptureColdDriverUi97f11() =>
        SampleColdDriverUi97f11 && _shellState == ShellStateKind.Driver && _driverUiSamples97f11++ < 2
            ? new() : null;

    private sealed class ColdDriverUiSample97f11
    {
        private long _time = Stopwatch.GetTimestamp();
        private long _allocated = GC.GetAllocatedBytesForCurrentThread();

        internal void Part(string name)
        {
            long current = GC.GetAllocatedBytesForCurrentThread();
            Console.WriteLine($"loading: cold Driver {name}: {Stopwatch.GetElapsedTime(_time).TotalMilliseconds:F1} ms, {current - _allocated} B");
            _time = Stopwatch.GetTimestamp();
            _allocated = GC.GetAllocatedBytesForCurrentThread();
        }
    }
}
