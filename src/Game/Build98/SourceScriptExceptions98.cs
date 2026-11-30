using System.Globalization;

namespace TrainzLab.Engine;

internal sealed class SourceScriptExceptions98
{
    internal sealed record Report(string Source, string Message, string Stack, int Count)
    {
        internal string Label => Source + " : " + Message + " (" +
            (Count == 10001 ? ">" : "") + Count.ToString(CultureInfo.InvariantCulture) + ")";
        internal string Details => Message + "\r\n\r\nStack dump:\r\n\r\n" + Stack;
    }

    private readonly List<Report> _reports = [];
    private double _flashUntil;
    internal bool Open { get; private set; }
    internal IReadOnlyList<Report> Reports => _reports;

    internal bool Post(string? source, string message, string stack, double now)
    {
        if (Open) return false;
        var index = _reports.FindIndex(report => string.Equals(report.Message, message, StringComparison.Ordinal));
        Report next;
        if (index >= 0)
        {
            var prior = _reports[index];
            next = prior with { Count = Math.Min(prior.Count + 1, 10001) };
            _reports.RemoveAt(index);
        }
        else next = new(string.IsNullOrEmpty(source) ? "Unknown" : source, message, stack, 1);
        if (_reports.Count == 100) _reports.RemoveAt(99);
        _reports.Insert(0, next);
        if (now > _flashUntil) _flashUntil = now + 1;
        return true;
    }

    internal bool Flash(double now) => now < _flashUntil && now % 1 < .5;

    internal bool Show()
    {
        Open = _reports.Count != 0;
        return Open;
    }

    internal void Close() => Open = false;

    internal void Clear()
    {
        Open = false;
        _flashUntil = 0;
        _reports.Clear();
    }
}

public sealed partial class GslHost
{
    internal SourceScriptExceptions98 SourceExceptions98 { get; } = new();
    private void PostScriptException98(string? source, string message, string stack)
        => SourceExceptions98.Post(source, message, stack, MonotonicClock98());

    internal static double MonotonicClock98()
        => System.Diagnostics.Stopwatch.GetTimestamp() / (double)System.Diagnostics.Stopwatch.Frequency;
}
