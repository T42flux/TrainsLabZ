using System.Diagnostics;

namespace TrainzLab.Engine;

/// <summary>Measured stages also appear in the Shift+C diagnostic log.</summary>
public sealed class LoadTiming : IDisposable
{
    private readonly string _stage;
    private readonly Stopwatch _timer = Stopwatch.StartNew();
    public LoadTiming(string stage) => _stage = stage;
    public void Dispose() => Console.WriteLine($"loading: {_stage}: {_timer.Elapsed.TotalMilliseconds:F1} ms");
}
