using System.Text.Json;

namespace TrainzLab.Engine;

/// <summary>Native retained schedule readback, keyed by the loaded physical VM Signal.
/// The VM owns its dirty field and interpreter; C# owns publication order and the
/// shared RNG, transferring that owner only for the synchronous query batch.</summary>
public sealed class GslNativeSignalSchedule
{
    public uint Flags {get;set;}
    public int Pending {get;set;}=-1;
    public uint PendingKind {get;set;}
    public float Elapsed {get;set;}
    public uint OwnerState {get;set;}
    public uint OwnerKind {get;set;}
    public uint Cache {get;set;}
    public uint CachedKind {get;set;}=uint.MaxValue;
}

public sealed partial class GslHost
{
    private static readonly JsonSerializerOptions NativeSignalJson = new()
    {PropertyNamingPolicy=JsonNamingPolicy.CamelCase};
    public IReadOnlyDictionary<int,GslNativeSignalSchedule> NativeSignalSchedules {get;private set;}
        =new Dictionary<int,GslNativeSignalSchedule>();
    public int NativeSignalBatches {get;private set;}
    public int NativeSignalRefreshes {get;private set;}
    public double LastNativeSignalBatchMs {get;private set;}

    public void BindNativeSignalSchedules(IEnumerable<(int Index,SnapshotNativeSignal State)> owners)
    {
        if(IsInProcess83){BindInProcessSignalSchedules83(owners);return;}
        var rows=owners.GroupBy(o=>o.Index).Select(g=>new {i=g.Key,observerOrder=g.First().State.Identity,state=new GslNativeSignalSchedule {
            Flags=g.First().State.Flags,Pending=g.First().State.Pending,
            PendingKind=g.First().State.PendingKind,Elapsed=g.First().State.Elapsed,
            OwnerState=g.First().State.OwnerState,OwnerKind=g.First().State.OwnerKind,
            Cache=g.First().State.Cache,CachedKind=g.First().State.CachedKind}}).ToArray();
        NativeSignalRequest(new {id=NextId(),cmd="native-signals",op="bind",states=rows},null);
    }

    public void ReadNativeSignalSchedules()
    {
        if(IsInProcess83){ReadInProcessSignalSchedules83();return;}
        NativeSignalRequest(new {id=NextId(),cmd="native-signals",op="read"},null);
    }

    public void StepNativeSignalSchedules(float dt,NativeSessionRandom random)
    {
        if(IsInProcess83){StepInProcessSignalSchedules83(dt,random);return;}
        if(!float.IsFinite(dt)||dt<0f)throw new ArgumentOutOfRangeException(nameof(dt));
        // Compiled bodies run first so both backends see the same world point;
        // with the mode OFF (default) this is a single null check. In own mode the
        // compiled owner takes the whole batch, so the reference request is skipped
        // entirely (no Python body, no JSON round trip for the owned bodies).
        SetCompiledSignalRandom83(random);
        bool owned=StepCompiledSignalsBeforeReference83(dt);
        if(!owned)
        {
            NativeSignalRequest(new {id=NextId(),cmd="native-signals",op="step",dt,
                rng=new {original=random.CaptureOriginal(),legacy=random.State}},random);
        }
        StepCompiledSignalsAfterReference83();
        NativeSignalBatches++;
    }

    private void NativeSignalRequest(object payload,NativeSessionRandom? random)
    {
        if(!Available)throw new InvalidOperationException("Loaded native signal VM is unavailable.");
        long stamp=System.Diagnostics.Stopwatch.GetTimestamp();
        // Finish the prior source frame before capturing its mutable graph.
        // Its native callbacks can add genuine permits; a snapshot taken before
        // those callbacks would falsely retire their still-live wrappers.
        // Poll only completes submitted work: no extra frame, tick or clock.
        double deadline=Now()+10;
        while(_frameInFlight&&_available&&Now()<deadline)
        {Poll();if(_frameInFlight)_nativeDriverTraffic.WaitOne(TimeSpan.FromMilliseconds(2));}
        if(!_available)throw new InvalidOperationException("The previous source frame refused before native signal publication.");
        if(_frameInFlight)throw new TimeoutException("The previous source frame did not complete before native signal publication.");
        Poll();
        string reply=RequestSync(WithSignalQueryPublications83(JsonSerializer.Serialize(payload,NativeSignalJson)),"native signal publication",10);
        using var doc=JsonDocument.Parse(reply);
        var root=doc.RootElement;
        if(!root.TryGetProperty("ok",out var ok)||!ok.GetBoolean())
            throw new InvalidDataException("Native signal publication refused: "+
                (root.TryGetProperty("error",out var error)?error.GetString():"missing acknowledgement"));
        ParseSignalQueryAcknowledgement83(root);
        var next=new Dictionary<int,GslNativeSignalSchedule>();
        foreach(var row in root.GetProperty("schedules").EnumerateArray())
            next.Add(row.GetProperty("i").GetInt32(),
                row.GetProperty("state").Deserialize<GslNativeSignalSchedule>(NativeSignalJson)
                    ??throw new InvalidDataException("Missing signal scheduler state."));
        if(next.Count!=Signals.Count)throw new InvalidDataException("Native signal reply registration differs.");
        NativeSignalSchedules=next;
        ParseSignalFrame(root.GetProperty("signals"));
        NativeSignalRefreshes+=root.GetProperty("performed").GetInt32();
        if(random is not null)
        {
            var rng=root.GetProperty("rng");
            if(rng.GetProperty("original").ValueKind is not JsonValueKind.Null)
                random.RestoreOriginal(rng.GetProperty("original").Deserialize<NativeOriginalRandom.Snapshot>(NativeSignalJson)
                    ??throw new InvalidDataException("Missing original random owner."));
            else random.RestoreState(rng.GetProperty("legacy").GetUInt32());
        }
        LastNativeSignalBatchMs=System.Diagnostics.Stopwatch.GetElapsedTime(stamp).TotalMilliseconds;
    }
}
