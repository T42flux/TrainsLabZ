using System.Runtime.InteropServices;
using System.Text.Json;

namespace TrainzLab.Engine;

// Artifact-only diagnostic observer. It neither substitutes a transport object
// nor parses/copies native arguments/results. Raw QPC is shared with the Python
// recorder; thread CPU is comparable only between points on the same native TID.
internal sealed class NativeIpcCost83
{
    private static int channels;
    private readonly object gate=new();
    private readonly Dictionary<string,Call> incoming=new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<string,Call> outgoing=new(ReferenceEqualityComparer.Instance);
    private readonly List<Call> calls=[];
    private readonly string path;
    private readonly int peer,channel,limit;
    private readonly long frequency;
    private readonly List<long> calibration=[];
    private int errors,dropped;

    internal sealed class Call
    {
        private readonly NativeIpcCost83 owner;
        internal Call(NativeIpcCost83 owner,int length){this.owner=owner;inputLength=length;}
        public long callbackId {get;private set;}
        public int requestId {get;private set;}
        public string? method {get;private set;}
        public string? phase {get;private set;}
        public int inputLength {get;}
        public int? replyLength {get;private set;}
        public Dictionary<string,long[]> points {get;}=new(StringComparer.Ordinal);
        internal void Identify(long callback,int request,string method,JsonElement arguments)
        {
            try
            {
                var point=Stamp();
                string? phase=arguments.ValueKind==JsonValueKind.Object&&arguments.TryGetProperty("phase",out var value)&&value.ValueKind==JsonValueKind.String?value.GetString():null;
                lock(owner.gate)
                {
                    callbackId=callback;requestId=request;this.method=method;this.phase=phase;
                    points["decoded"]=point;
                }
            }
            catch{Interlocked.Increment(ref owner.errors);}
        }
        internal void Mark(string name)
        {
            try{var point=Stamp();lock(owner.gate)points[name]=point;}
            catch{Interlocked.Increment(ref owner.errors);}
        }
        internal void Reply(string line)
        {
            try
            {
                var point=Stamp();
                lock(owner.gate)
                {
                    replyLength=line.Length;points["reply_prepared"]=point;
                    owner.outgoing.Add(line,this);
                }
            }
            catch{Interlocked.Increment(ref owner.errors);}
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct FileTime{internal uint Low,High;}
    [DllImport("kernel32.dll",SetLastError=true)]
    private static extern bool QueryPerformanceCounter(out long value);
    [DllImport("kernel32.dll",SetLastError=true)]
    private static extern bool QueryPerformanceFrequency(out long value);
    [DllImport("kernel32.dll")]
    private static extern IntPtr GetCurrentThread();
    [DllImport("kernel32.dll")]
    private static extern uint GetCurrentThreadId();
    [DllImport("kernel32.dll",SetLastError=true)]
    private static extern bool GetThreadTimes(IntPtr thread,out FileTime created,out FileTime exited,out FileTime kernel,out FileTime user);
    private static ulong Ticks(FileTime value)=>((ulong)value.High<<32)|value.Low;
    private static long[] Stamp()
    {
        if(!QueryPerformanceCounter(out var wall)||!GetThreadTimes(GetCurrentThread(),out _,out _,out var kernel,out var user))
            throw new InvalidOperationException("IPC diagnostic Windows clock unavailable.");
        return [wall,checked((long)((Ticks(kernel)+Ticks(user))*100)),GetCurrentThreadId()];
    }
    private NativeIpcCost83(string prefix,int peer)
    {
        this.peer=peer;channel=Interlocked.Increment(ref channels);
        limit=int.TryParse(Environment.GetEnvironmentVariable("TRAINZLAB_IPC_COST83_LIMIT"),out int bound)?Math.Clamp(bound,1,50000):8000;
        path=Path.GetFullPath(prefix+"-csharp-"+Environment.ProcessId+"-"+peer+"-"+channel+".json");
        if(!QueryPerformanceFrequency(out frequency))throw new InvalidOperationException("QPC unavailable.");
        for(int i=0;i<32;i++){var first=Stamp();var second=Stamp();calibration.Add(second[0]-first[0]);}
        AppDomain.CurrentDomain.ProcessExit+=(_,_)=>Flush();
    }
    internal static NativeIpcCost83? Create(int peer)
    {
        string? prefix=Environment.GetEnvironmentVariable("TRAINZLAB_IPC_COST83_PREFIX");
        if(string.IsNullOrWhiteSpace(prefix))return null;
        try{return new(prefix,peer);}catch{return null;}
    }
    internal long[]? ReadPoint()
    {
        try{return Stamp();}catch{Interlocked.Increment(ref errors);return null;}
    }
    internal void Read(string line,long[]? completed)
    {
        try
        {
            var classified=Stamp();
            lock(gate)
            {
                if(calls.Count>=limit){dropped++;return;}
                var row=new Call(this,line.Length);row.points.Add("read_done",completed??classified);
                row.points.Add("read_classified",classified);calls.Add(row);incoming.Add(line,row);
            }
        }
        catch{Interlocked.Increment(ref errors);}
    }
    internal Call? Input(string line)
    {
        try{lock(gate)return incoming.GetValueOrDefault(line);}
        catch{Interlocked.Increment(ref errors);return null;}
    }
    internal Call? Dequeue(string line)
    {
        try
        {
            var point=Stamp();
            lock(gate)
            {
                if(!incoming.Remove(line,out var row))return null;
                row.points["dequeue_done"]=point;return row;
            }
        }
        catch{Interlocked.Increment(ref errors);return null;}
    }
    internal Call? Output(string line)
    {
        try{lock(gate)return outgoing.GetValueOrDefault(line);}
        catch{Interlocked.Increment(ref errors);return null;}
    }
    internal Call? WriterDequeue(string line)
    {
        try
        {
            var point=Stamp();
            lock(gate)
            {
                if(!outgoing.Remove(line,out var row))return null;
                row.points["writer_dequeue"]=point;return row;
            }
        }
        catch{Interlocked.Increment(ref errors);return null;}
    }
    internal void Flush()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            // Serialize while protected: the reader/writer may still unwind.
            lock(gate)File.WriteAllText(path,JsonSerializer.Serialize(new
            {
                schema="native-ipc-cost83-csharp/1",pid=Environment.ProcessId,peerPid=peer,channel,limit,
                qpcFrequency=frequency,stampLayout=new[]{"raw_windows_qpc","thread_cpu_ns","native_thread_id"},
                stampPairCalibrationQpc=calibration,calls,errors,dropped,
                qualification="Artifact diagnostic. Line maps use reference identity; no additional wire parse or queue-item substitution. Enqueue-begin to dequeue includes instrumentation and scheduling; accepted-observed may race writer dequeue. Thread CPU requires same native TID. Not normal FPS acceptance."
            }));
        }
        catch{Interlocked.Increment(ref errors);}
    }
}
