using System.Diagnostics;
using System.Text.Json;

namespace TrainzLab.Engine;

// Optional desktop diagnostics. No callback arguments/results or native state
// are retained, changed, delayed or replayed. Normal play leaves this disabled.
internal static class NativeCallbackCost83
{
    private static readonly string? output=Environment.GetEnvironmentVariable("TRAINZLAB_CALLBACK_COST83");
    private static readonly Dictionary<string,Metric> totals=new(StringComparer.Ordinal);
    private static readonly object gate=new();
    private sealed class Metric
    {
        public long Calls {get;set;}
        public double Milliseconds {get;set;}
        public double MaximumMilliseconds {get;set;}
    }
    static NativeCallbackCost83()
    {
        if(!string.IsNullOrWhiteSpace(output))AppDomain.CurrentDomain.ProcessExit+=(_,_)=>Flush();
    }
    internal static Scope? Begin()=>string.IsNullOrWhiteSpace(output)?null:new Scope();
    internal sealed class Scope:IDisposable
    {
        private readonly long started=Stopwatch.GetTimestamp();
        private long previous=Stopwatch.GetTimestamp();
        private string key="unknown";
        private bool disposed;
        internal void Identify(string method,JsonElement arguments)
        {
            string phase=arguments.ValueKind==JsonValueKind.Object&&arguments.TryGetProperty("phase",out var value)&&value.ValueKind==JsonValueKind.String?value.GetString()??"":"";
            key=method+"."+phase;
        }
        internal void Mark(string phase)
        {
            long now=Stopwatch.GetTimestamp();
            Record(key+"."+phase,Stopwatch.GetElapsedTime(previous,now).TotalMilliseconds);previous=now;
        }
        public void Dispose()
        {
            if(disposed)return;disposed=true;
            Record(key+".total",Stopwatch.GetElapsedTime(started).TotalMilliseconds);
        }
    }
    private static void Record(string key,double elapsed)
    {
        lock(gate)
        {
            if(!totals.TryGetValue(key,out var metric))totals.Add(key,metric=new());
            metric.Calls++;metric.Milliseconds+=elapsed;
            metric.MaximumMilliseconds=Math.Max(metric.MaximumMilliseconds,elapsed);
        }
    }
    private static void Flush()
    {
        try
        {
            if(string.IsNullOrWhiteSpace(output))return;
            string path=Path.GetFullPath(output);Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            lock(gate)File.WriteAllText(path,JsonSerializer.Serialize(new
            {
                schema="native-callback-cost83/1",pid=Environment.ProcessId,metrics=totals,
                qualification="Optional C# callback scopes; decode/engine/serialization/submission measured separately. Total includes diagnostic overhead. Not a performance acceptance result."
            },new JsonSerializerOptions{WriteIndented=true}));
        }
        catch{/* Diagnostics must not change shutdown or callback outcomes. */}
    }
}
