using System.Text;

namespace TrainzLab.Engine;

public enum DebugSeverity { Info, Warning, Error }
public sealed record DebugEntry(long Id, DateTime Time, DebugSeverity Severity, string Map, string Source, string Message);

/// <summary>Capture both console streams, including sidecar and loader messages.
/// The bounded UI history never replaces the original streams or the full disk log.</summary>
public static class DebugLog
{
    private static readonly object Sync = new();
    private static readonly Queue<DebugEntry> Entries = new();
    private static readonly Queue<DebugEntry> GameErrors98 = new();
    private static long _lastGameErrorId98;
    private static DebugLogWriter108? _disk;
    private static readonly TextWriter OriginalError108 = Console.Error;
    public static Exception? DiskFailure108 { get; private set; }
    private static long _sequence;
    private static readonly long[] Totals = new long[3];
    public static string Map { get; set; } = "startup";
    public static string? FilePath { get; private set; }
    public static int Capacity => 4000;
    public static void Install()
    {
        Console.SetOut(TextWriter.Synchronized(new CaptureWriter(Console.Out, false)));
        Console.SetError(TextWriter.Synchronized(new CaptureWriter(Console.Error, true)));
    }
    public static void StartFile(string directory)
    {
        try
        {
            Directory.CreateDirectory(directory);
            string path=Path.Combine(directory,$"run-{DateTime.Now:yyyyMMdd-HHmmss}-{Environment.ProcessId}.jsonl");
            lock(Sync)
            {
                if(_disk is not null)throw new InvalidOperationException("The run log is already open.");
                FilePath=path;
                _disk=new DebugLogWriter108(path,DiskFailed108);
                foreach(var entry in Entries)_disk.Add(entry);
            }
        }
        catch(Exception error)
        {
            DiskFailed108(error);
            throw;
        }
    }
    public static DebugEntry[] Snapshot() { lock(Sync) return Entries.ToArray(); }
    public static long[] Counts() { lock(Sync) return (long[])Totals.Clone(); }
    private static DebugEntry Remember108(DebugSeverity level,string source,string message)
    {
        var entry=new DebugEntry(++_sequence,DateTime.Now,level,Map,source,message);
        Entries.Enqueue(entry);Totals[(int)level]++;
        while(Entries.Count>Capacity)Entries.Dequeue();
        return entry;
    }
    public static void Add(DebugSeverity level,string source,string message)
        => Write98(level, source, message, report: level == DebugSeverity.Error);

    private static void Write98(DebugSeverity level, string source, string message, bool report)
    {
        lock (Sync)
        {
            var entry = Remember108(level, source, message);
            if (report)
            {
                GameErrors98.Enqueue(entry);
                if (GameErrors98.Count > 100) GameErrors98.Dequeue();
                System.Threading.Volatile.Write(ref _lastGameErrorId98, entry.Id);
            }
            _disk?.Add(entry);
        }
    }

    internal static DebugEntry[] ReadGameErrors98(ref long cursor)
    {
        if (System.Threading.Volatile.Read(ref _lastGameErrorId98) <= cursor) return [];
        lock (Sync)
        {
            long previous = cursor;
            var pending = GameErrors98.Where(entry => entry.Id > previous).ToArray();
            cursor = pending[^1].Id;
            return pending;
        }
    }
    // Explicit durability boundaries may wait for physical storage. Ordinary callbacks
    // never serialize/write/flush a disk stream. A full bounded queue applies backpressure.
    public static void Flush()
    {
        DebugLogWriter108? disk;
        lock(Sync)disk=_disk;
        disk?.Flush();
        if(DiskFailure108 is {} error)throw new IOException("Run log persistence failed.",error);
    }
    public static void Shutdown()
    {
        DebugLogWriter108? disk;
        lock(Sync){disk=_disk;_disk=null;}
        disk?.Dispose();
        if(DiskFailure108 is {} error)throw new IOException("Run log persistence failed.",error);
    }
    private static void DiskFailed108(Exception error)
    {
        lock(Sync)
        {
            if(DiskFailure108 is not null)return;
            DiskFailure108=error;
            Remember108(DebugSeverity.Error,"debug-log","Run log persistence failed; logging is incomplete: "+error);
        }
        ReportFatal108(error);
    }
    // Bypass CaptureWriter on sink failure: recursion must not hide the original
    // error. The same error remains visible in the in-memory debug Error history.
    public static void ReportFatal108(Exception error)
    {
        OriginalError108.WriteLine("debug-log: "+error);
        OriginalError108.Flush();
    }
    private static void Capture(string message,bool stderr)
    {
        if(string.IsNullOrWhiteSpace(message)) return;
        string lower=System.Text.RegularExpressions.Regex.Replace(message.ToLowerInvariant(),@"\b0 (warnings?|errors?|failures?|stalls?)\b","");
        lower=System.Text.RegularExpressions.Regex.Replace(lower,@"\blegacy fallback 0 spans\b","");
        var level=stderr || System.Text.RegularExpressions.Regex.IsMatch(lower,@"\b(error:|exception:|failed\b|failure:|fail:|[1-9][0-9]* errors\b)")
            ? DebugSeverity.Error
            : new[]{"warn", "missing", "unresolved", "unavailable", "unsupported", "fallback", "stub", "stall", "not implemented"}.Any(lower.Contains)
                ? DebugSeverity.Warning : DebugSeverity.Info;
        int colon=message.IndexOf(':');
        string source=colon>0 && colon<36 ? message[..colon].Trim() : stderr ? "stderr" : "engine";
        Write98(level, source, message.TrimEnd(), report: false);
    }
    private sealed class CaptureWriter(TextWriter original,bool stderr) : TextWriter
    {
        private readonly StringBuilder _line=new();
        public override Encoding Encoding => original.Encoding;
        public override void Write(char value)
        {
            original.Write(value);
            CaptureChar(value);
        }
        private void CaptureChar(char value)
        {
            if(value=='\n') { Capture(_line.ToString().TrimEnd('\r'),stderr); _line.Clear(); }
            else _line.Append(value);
        }
        public override void Write(string? value)
        {
            if(value is null)return;
            original.Write(value);
            foreach(char c in value)CaptureChar(c);
        }
        public override void WriteLine(string? value)
        {
            original.WriteLine(value);
            if(value is not null)foreach(char c in value)CaptureChar(c);
            CaptureChar('\n');
        }
        public override void Flush() { original.Flush(); DebugLog.Flush(); }
    }
}
