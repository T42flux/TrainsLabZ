using System.Text.Json;
using System.Text.Json.Serialization;

namespace TrainzLab.Engine;

/// <summary>Save-only tagged values for session statics/operand stacks. Lists and
/// dictionaries retain object identity (including cycles); no executable code,
/// reflection, type names or callbacks are deserialized.</summary>
public sealed class CompiledCheckpointValues83
{
    public sealed record Node(string Kind,JsonElement Scalar,string[]? Keys=null,int[]? Values=null);
    public sealed record Graph(IReadOnlyList<Node> Nodes,IReadOnlyList<int> Roots);
    private readonly List<Node> nodes=new();
    private readonly Dictionary<object,int> identities=new(ReferenceEqualityComparer.Instance);
    public static readonly JsonSerializerOptions Json=CheckpointMathJson83.Create(new(){IncludeFields=true,PropertyNameCaseInsensitive=true});
    private static JsonElement Scalar<T>(T value)=>JsonSerializer.SerializeToElement(value,Json);
    private int Add(object? value,int depth)
    {
        if(depth>256||nodes.Count>=65536)throw new InvalidDataException("Session checkpoint value graph exceeds bounds.");
        if(value is not null&&identities.TryGetValue(value,out int old))return old;
        int id=nodes.Count;nodes.Add(new("null",Scalar(0)));
        if(value is List<object?> or object?[] or Dictionary<string,object?> or CompiledSessionClassRef83)identities[value]=id;
        Node node=value switch
        {
            null=>new("null",Scalar(0)),bool x=>new("bool",Scalar(x)),
            int x=>new("i32",Scalar(x)),long x=>new("i64",Scalar(x)),
            uint x=>new("u32",Scalar(x)),ulong x=>new("u64",Scalar(x)),
            float x when float.IsFinite(x)=>new("f32",Scalar(x)),
            double x when double.IsFinite(x)=>new("f64",Scalar(x)),
            string x=>new("string",Scalar(x)),JsonElement x=>new("json",x.Clone()),
            List<object?> x=>new("list",Scalar(0),Values:x.Select(v=>Add(v,depth+1)).ToArray()),
            object?[] x=>new("array",Scalar(0),Values:x.Select(v=>Add(v,depth+1)).ToArray()),
            Dictionary<string,object?> x=>new("dict",Scalar(0),x.Keys.ToArray(),x.Values.Select(v=>Add(v,depth+1)).ToArray()),
            CompiledSessionClassRef83 x=>new("classref",Scalar(x.ClassIndex),x.Fields.Keys.Select(k=>k.ToString(System.Globalization.CultureInfo.InvariantCulture)).ToArray(),x.Fields.Values.Select(v=>Add(v,depth+1)).ToArray()),
            _=>throw new InvalidDataException("No typed session checkpoint value owner for "+value.GetType().Name),
        };
        nodes[id]=node;return id;
    }
    public static Graph Capture(IEnumerable<object?> roots)
    {
        var writer=new CompiledCheckpointValues83();
        int[] ids=roots.Select(v=>writer.Add(v,0)).ToArray();return new(writer.nodes.ToArray(),ids);
    }
    public static object?[] Restore(Graph graph)
    {
        ArgumentNullException.ThrowIfNull(graph);ArgumentNullException.ThrowIfNull(graph.Nodes);
        ArgumentNullException.ThrowIfNull(graph.Roots);
        if(graph.Nodes.Count>65536||graph.Roots.Count>65536)throw new InvalidDataException("Session value graph exceeds bounds.");
        var values=new object?[graph.Nodes.Count];
        for(int i=0;i<values.Length;i++)
        {
            var n=graph.Nodes[i]??throw new InvalidDataException("Session value node is null.");
            if(n.Values?.Any(id=>id<0||id>=values.Length)==true)throw new InvalidDataException("Session value reference is outside the graph.");
            values[i]=n.Kind switch
            {
                "null"=>null,"bool"=>n.Scalar.GetBoolean(),"i32"=>n.Scalar.GetInt32(),"i64"=>n.Scalar.GetInt64(),
                "u32"=>n.Scalar.GetUInt32(),"u64"=>n.Scalar.GetUInt64(),"f32"=>n.Scalar.GetSingle(),"f64"=>n.Scalar.GetDouble(),
                "string"=>n.Scalar.GetString()??throw new InvalidDataException("Null string node."),"json"=>n.Scalar.Clone(),
                "list"=>new List<object?>(),"array"=>new object?[n.Values?.Length??throw new InvalidDataException("Missing array values.")],
                "dict"=>new Dictionary<string,object?>(StringComparer.Ordinal),
                "classref"=>new CompiledSessionClassRef83(n.Scalar.GetInt32()),
                _=>throw new InvalidDataException("Unknown session checkpoint value kind: "+n.Kind),
            };
        }
        for(int i=0;i<values.Length;i++)
        {
            var n=graph.Nodes[i];
            if(n.Kind=="list")((List<object?>)values[i]!).AddRange((n.Values??throw new InvalidDataException("Missing list values.")).Select(id=>values[id]));
            if(n.Kind=="array")for(int j=0;j<n.Values!.Length;j++)((object?[])values[i]!)[j]=values[n.Values[j]];
            if(n.Kind=="dict")
            {
                if(n.Keys is null||n.Values is null||n.Keys.Length!=n.Values.Length)throw new InvalidDataException("Invalid dictionary graph node.");
                var d=(Dictionary<string,object?>)values[i]!;
                for(int j=0;j<n.Keys.Length;j++)if(!d.TryAdd(n.Keys[j],values[n.Values[j]]))throw new InvalidDataException("Duplicate session dictionary key.");
            }
            if(n.Kind=="classref")
            {
                if(n.Keys is null||n.Values is null||n.Keys.Length!=n.Values.Length)throw new InvalidDataException("Invalid class reference node.");
                var fields=((CompiledSessionClassRef83)values[i]!).Fields;
                for(int j=0;j<n.Keys.Length;j++)
                    if(!int.TryParse(n.Keys[j],out int key)||!fields.TryAdd(key,values[n.Values[j]]))
                        throw new InvalidDataException("Invalid class reference field.");
            }
        }
        return graph.Roots.Select(id=>id>=0&&id<values.Length?values[id]:throw new InvalidDataException("Invalid session value root.")).ToArray();
    }
    public static T Clone<T>(T value)=>JsonSerializer.Deserialize<T>(JsonSerializer.Serialize(value,Json),Json)!;
}

internal static class CompiledCheckpointCounterMap83
{
    internal static void Validate(IReadOnlyDictionary<string,long> values,params string[] expected)
    {
        if(values is null||values.Count!=expected.Length||expected.Any(k=>!values.ContainsKey(k))||values.Values.Any(x=>x<0))
            throw new InvalidDataException("Checkpoint counter inventory/value differs.");
    }
}

public sealed partial class CouplerCapabilityOwner83
{
    public sealed record Checkpoint83(Dictionary<string,Capability> Capabilities,SortedDictionary<string,long> Counters);
    public Checkpoint83 CaptureCheckpoint83()=>new(new(capabilities,StringComparer.Ordinal),CaptureCountersCheckpoint83());
    internal void RestoreCheckpoint83(Checkpoint83 saved)
    {
        if(saved.Capabilities is null||saved.Capabilities.Count>65536||saved.Capabilities.Keys.Any(string.IsNullOrWhiteSpace))
            throw new InvalidDataException("Invalid coupler capability checkpoint.");
        ApplyCountersCheckpoint83(saved.Counters);
        capabilities.Clear();foreach(var pair in saved.Capabilities)capabilities.Add(pair.Key,pair.Value);
    }
}

public sealed partial class CompiledCommandRuntime83
{
    public sealed record PendingCheckpoint83(CommandRequest Request,CommandState State,float WaitSeconds,string Detail);
    public sealed record PostedCheckpoint83(uint Source,uint Destination,string Major,string Minor);
    public sealed record Checkpoint83(float Elapsed,IReadOnlyList<PendingCheckpoint83> Commands,
        IReadOnlyList<CommandResult> Results,IReadOnlyList<PostedCheckpoint83> Posted,
        CouplerCapabilityOwner83.Checkpoint83 Coupler,SortedDictionary<string,long> Counters);
    public Checkpoint83 CaptureCheckpoint83()
    {
        ObjectDisposedException.ThrowIf(disposed,this);
        return new(elapsed,CompiledCheckpointValues83.Clone(commands.Select(c=>new PendingCheckpoint83(c.Request,c.State,c.WaitSeconds,c.Detail)).ToArray()),
            results.ToArray(),posted.Select(p=>new PostedCheckpoint83(p.Source,p.Destination,p.Major,p.Minor)).ToArray(),
            coupler.CaptureCheckpoint83(),CaptureCountersCheckpoint83());
    }
    public CompiledCommandRuntime83 PrepareCheckpoint83(Checkpoint83 saved)
    {
        if(!float.IsFinite(saved.Elapsed)||saved.Elapsed<0||saved.Commands is null||saved.Results is null||saved.Posted is null||
            saved.Commands.Count>65536||saved.Results.Count>65536||saved.Posted.Count>65536)
            throw new InvalidDataException("Invalid command checkpoint bounds/clock.");
        var candidate=new CompiledCommandRuntime83();candidate.AttachPostSink(sink);
        var ids=new HashSet<ulong>();
        foreach(var c in saved.Commands)
        {
            if(c.Request is null||c.Request.Id==0||!ids.Add(c.Request.Id)||!Enum.IsDefined(c.State)||
                !Enum.IsDefined(c.Request.Kind)||!float.IsFinite(c.WaitSeconds)||c.State==CommandState.Waiting&&c.WaitSeconds<0||
                string.IsNullOrEmpty(c.Request.ActorKey))throw new InvalidDataException("Invalid command checkpoint identity/state.");
            candidate.commands.Add(new Pending{Request=CompiledCheckpointValues83.Clone(c.Request),State=c.State,WaitSeconds=c.WaitSeconds,Detail=c.Detail});
        }
        candidate.results.AddRange(saved.Results);candidate.posted.AddRange(saved.Posted.Select(p=>(p.Source,p.Destination,p.Major,p.Minor)));
        candidate.coupler.RestoreCheckpoint83(saved.Coupler);candidate.elapsed=saved.Elapsed;
        candidate.ApplyCountersCheckpoint83(saved.Counters);return candidate;
    }
}

public sealed partial class CompiledDriverQueue83
{
    public sealed record EntryCheckpoint83(Asset Asset,Lifecycle State,float WaitSeconds,string Detail);
    public sealed record Checkpoint83(float Elapsed,IReadOnlyList<EntryCheckpoint83> Entries,SortedDictionary<string,long> Counters);
    public Checkpoint83 CaptureCheckpoint83()=>new(elapsed,
        CompiledCheckpointValues83.Clone(entries.Select(e=>new EntryCheckpoint83(e.Asset,e.State,e.WaitSeconds,e.Detail)).ToArray()),CaptureCountersCheckpoint83());
    public CompiledDriverQueue83 PrepareCheckpoint83(Checkpoint83 saved)
    {
        if(!float.IsFinite(saved.Elapsed)||saved.Elapsed<0||saved.Entries is null||saved.Entries.Count>65536)
            throw new InvalidDataException("Invalid driver queue checkpoint.");
        var candidate=new CompiledDriverQueue83{Executor=Executor,IsCanonicalReceiver=IsCanonicalReceiver};
        var ids=new HashSet<ulong>();
        foreach(var e in saved.Entries)
        {
            if(e.Asset is null||e.Asset.Id==0||!ids.Add(e.Asset.Id)||!Enum.IsDefined(e.State)||!float.IsFinite(e.WaitSeconds)||e.State==Lifecycle.Waiting&&e.WaitSeconds<0)
                throw new InvalidDataException("Invalid driver queue checkpoint entry.");
            candidate.entries.Add(new Entry{Asset=CompiledCheckpointValues83.Clone(e.Asset),State=e.State,WaitSeconds=e.WaitSeconds,Detail=e.Detail});
        }
        candidate.elapsed=saved.Elapsed;candidate.ApplyCountersCheckpoint83(saved.Counters);return candidate;
    }
}

public sealed partial class CompiledAiRuntime83
{
    internal CompiledAiRuntime83 PrepareCheckpoint83(CaptureState saved)=>Restore(host,saved);
}

public sealed partial class CompiledRuleRuntime83
{
    public sealed record Checkpoint83(SnapshotContinuationDocument83 Continuation,
        IReadOnlyList<CompiledRuleInstance83> Instances,IReadOnlyList<CompiledRuleWake83> Wakes,
        IReadOnlyList<CompiledRuleEvent83> Pending,long WaitSequence,int InstanceSequence,
        long ActivationCount,SortedDictionary<string,long> Counters);
    public Checkpoint83 CaptureCheckpoint83()
    {
        ObjectDisposedException.ThrowIf(disposed,this);
        if(advanceDepth!=0)throw new InvalidOperationException("Cannot capture a rule runtime during advancement.");
        long captures=Captures;SnapshotContinuationDocument83 document;
        try{document=ExportDocument(clockSeconds);}finally{Captures=captures;}
        return new(document,CompiledCheckpointValues83.Clone(instances),wakes.ToArray(),
            pendingDeliveries.ToArray(),waitSequence,instanceSequence,activationCount,CaptureCountersCheckpoint83());
    }
    public CompiledRuleRuntime83 PrepareCheckpoint83(Checkpoint83 saved)
    {
        var candidate=Restore(saved.Continuation,programs,host);
        if(saved.WaitSequence<0||saved.InstanceSequence<0||saved.ActivationCount<0||
            saved.Instances.Count>MaxInstances||saved.Wakes.Count>MaxWakeLog)
            throw new InvalidDataException("Invalid rule checkpoint sequence/bounds.");
        var extra=saved.Instances.ToDictionary(i=>i.Id,StringComparer.Ordinal);
        if(candidate.instances.Count!=extra.Count)throw new InvalidDataException("Rule checkpoint instance inventory differs.");
        foreach(var row in candidate.instances)
        {
            var source=extra[row.Id];
            if(source.Pc!=row.Pc||source.ProgramKey!=row.ProgramKey||source.State!=row.State||source.Steps<0||source.Wakes<0)
                throw new InvalidDataException("Rule checkpoint instance metadata differs.");
            row.Steps=source.Steps;row.Wakes=source.Wakes;row.LastError=source.LastError;
        }
        candidate.waitSequence=saved.WaitSequence;candidate.instanceSequence=saved.InstanceSequence;
        candidate.activationCount=saved.ActivationCount;candidate.wakes.AddRange(saved.Wakes);
        candidate.pendingDeliveries.AddRange(saved.Pending);
        candidate.ApplyCountersCheckpoint83(saved.Counters);
        return candidate;
    }
}

public sealed partial class CompiledSignalRuntime83
{
    public sealed record SlotCheckpoint83(int Index,string Kuid,string[] Records,GslNativeSignalSchedule Schedule,
        uint DirtyWord,int State,bool Decided,string? Reason,bool Lit,float[] Colour,bool? NativeLampEnabled,
        bool IsHome,bool IsRepeater,bool FoundIsDistant,bool SearchLimit,string? HintKey,string? HintKind,string? JunctionKey);
    public sealed record Checkpoint83(CompiledSignalMode83 Mode,IReadOnlyList<SlotCheckpoint83> Slots,
        Dictionary<int,CompiledSignalDecision83> Pending,long LastReferenceRefreshes,long LastReferenceKindsFrame,
        bool WroteFailure,string OccupancySignature,bool DirtyPrimed,int ScopeCount,int VmErrorsSeen,
        int[] RefreshObserved,JsonElement Counters);
    private CompiledSignalRuntime83(CompiledSignalMode83 mode,string? summary,CompiledSignalCounters83 savedCounters)
        :this(mode,summary){counters=savedCounters;body=new(counters);}
    public Checkpoint83 CaptureCheckpoint83()=>new(Mode,slots.Select(s=>new SlotCheckpoint83(s.Index,s.Info.Kuid,s.Info.RecordIds.ToArray(),
        new(){Flags=s.Schedule.Flags,Pending=s.Schedule.Pending,PendingKind=s.Schedule.PendingKind,Elapsed=s.Schedule.Elapsed,
            OwnerState=s.Schedule.OwnerState,OwnerKind=s.Schedule.OwnerKind,Cache=s.Schedule.Cache,CachedKind=s.Schedule.CachedKind},
        s.DirtyWord,s.CurrentState,s.Decided,s.Reason,s.Lit,new[]{s.Colour.X,s.Colour.Y,s.Colour.Z},s.NativeLampEnabled,
        s.IsHome,s.IsRepeater,s.FoundIsDistant,s.SearchLimit,s.HintKey,s.HintKind,s.JunctionKey)).ToArray(),
        new(pending),lastReferenceRefreshes,lastReferenceKindsFrame,wroteFailure,occupancySignature,dirtyPrimed,scopeCount,
        vmErrorsSeen83,refreshObservedThisFrame.ToArray(),JsonSerializer.SerializeToElement(counters,CompiledCheckpointValues83.Json));
    public CompiledSignalRuntime83 PrepareCheckpoint83(Checkpoint83 saved)
    {
        if(saved.Mode!=Mode||saved.Slots is null||saved.Slots.Count!=slots.Count||saved.ScopeCount<0||saved.ScopeCount>registered)
            throw new InvalidDataException("Signal checkpoint population/mode differs.");
        var counterOptions=new JsonSerializerOptions(CompiledCheckpointValues83.Json){PreferredObjectCreationHandling=JsonObjectCreationHandling.Populate};
        var savedCounters=JsonSerializer.Deserialize<CompiledSignalCounters83>(saved.Counters.GetRawText(),counterOptions)??
            throw new InvalidDataException("Missing signal checkpoint counters.");
        var candidate=new CompiledSignalRuntime83(Mode,summaryPath,savedCounters)
        {registered=registered,defaultSignals=defaultSignals,configuredSignals=configuredSignals,
            lastReferenceRefreshes=saved.LastReferenceRefreshes,lastReferenceKindsFrame=saved.LastReferenceKindsFrame,
            wroteFailure=saved.WroteFailure,occupancySignature=saved.OccupancySignature,dirtyPrimed=saved.DirtyPrimed,
            scopeCount=saved.ScopeCount,vmErrorsSeen83=saved.VmErrorsSeen,restoredScopeAwaitingBind95=true};
        foreach(var row in saved.Slots)
        {
            if(!byIndex.TryGetValue(row.Index,out var original)||row.Kuid!=original.Info.Kuid||
                !row.Records.SequenceEqual(original.Info.RecordIds,StringComparer.Ordinal)||row.Colour.Length!=3||
                row.Colour.Any(x=>!float.IsFinite(x))||!float.IsFinite(row.Schedule.Elapsed)||candidate.byIndex.ContainsKey(row.Index))
                throw new InvalidDataException("Invalid signal checkpoint identity/timer.");
            var slot=new CompiledSignalSlot83{Index=row.Index,Info=original.Info,Config=original.Config,
                DirtyWord=row.DirtyWord,CurrentState=row.State,Decided=row.Decided,Reason=row.Reason,Lit=row.Lit,
                Colour=new(row.Colour[0],row.Colour[1],row.Colour[2]),NativeLampEnabled=row.NativeLampEnabled,
                IsHome=row.IsHome,IsRepeater=row.IsRepeater,FoundIsDistant=row.FoundIsDistant,SearchLimit=row.SearchLimit,
                HintKey=row.HintKey,HintKind=row.HintKind,JunctionKey=row.JunctionKey};
            var s=row.Schedule;slot.Schedule.Flags=s.Flags;slot.Schedule.Pending=s.Pending;slot.Schedule.PendingKind=s.PendingKind;
            slot.Schedule.Elapsed=s.Elapsed;slot.Schedule.OwnerState=s.OwnerState;slot.Schedule.OwnerKind=s.OwnerKind;
            slot.Schedule.Cache=s.Cache;slot.Schedule.CachedKind=s.CachedKind;
            candidate.slots.Add(slot);candidate.byIndex.Add(slot.Index,slot);
        }
        foreach(var pair in recordToSignal)candidate.recordToSignal.Add(pair.Key,pair.Value);
        foreach(var pair in saved.Pending)
        {if(!candidate.byIndex.ContainsKey(pair.Key))throw new InvalidDataException("Unknown pending signal checkpoint decision.");candidate.pending.Add(pair.Key,pair.Value);}
        foreach(int index in saved.RefreshObserved)
        {if(!candidate.byIndex.ContainsKey(index))throw new InvalidDataException("Unknown signal refresh checkpoint identity.");candidate.refreshObservedThisFrame.Add(index);}
        return candidate;
    }
}

public sealed partial class CompiledTriggerRuntime83
{
    private readonly Dictionary<string,CompiledTriggerEvent83> checkpointLoops83=new(StringComparer.Ordinal);
    private static string CheckpointLoopKey83(string name,string source)=>name+"\0"+source;
    public sealed record EntryCheckpoint83(CompiledTriggerEvent83 Event,bool Delivered,bool Retired);
    public sealed record Checkpoint83(double Clock,ulong Sequence,bool BoundOnce,bool DrainedThisFrame,
        IReadOnlyList<EntryCheckpoint83> Queue,string[] Impacts,Dictionary<string,float> Cooldowns,
        Dictionary<string,float> Horns,Dictionary<string,bool> Bells,string[] TurntableBindings,
        string[] ActiveLoops,IReadOnlyList<CompiledTriggerEvent83> TurntablePending,
        Dictionary<string,CompiledTriggerEvent83> Loops,SortedDictionary<string,long> Counters,double? HornLatency);
    public Checkpoint83 CaptureCheckpoint83()
    {
        ObjectDisposedException.ThrowIf(disposed,this);
        return new(audioClock,sequence,turntableBoundOnce,turntableDrainedThisFrame,
            queue.Select(e=>new EntryCheckpoint83(e.Event,e.Delivered,e.Retired)).ToArray(),impactsSeen.ToArray(),
            new(slackCooldown,StringComparer.Ordinal),new(hornActive,StringComparer.Ordinal),new(bellState,StringComparer.Ordinal),
            turntableBindings.ToArray(),activeLoops.ToArray(),turntablePending.ToArray(),new(checkpointLoops83,StringComparer.Ordinal),
            CaptureCountersCheckpoint83(),double.IsNaN(hornLatencyLastSeconds)?null:hornLatencyLastSeconds);
    }
    public CompiledTriggerRuntime83 PrepareCheckpoint83(Checkpoint83 saved)
    {
        if(!double.IsFinite(saved.Clock)||saved.Clock<0||saved.Queue is null||saved.Queue.Count>MaxQueue||
            saved.TurntablePending.Count>MaxQueue||saved.Cooldowns.Values.Concat(saved.Horns.Values).Any(x=>!float.IsFinite(x)))
            throw new InvalidDataException("Invalid trigger checkpoint clock/queue.");
        var candidate=new CompiledTriggerRuntime83(host,inProcessOwned137){audioClock=saved.Clock,sequence=saved.Sequence,
            turntableBoundOnce=saved.BoundOnce,turntableDrainedThisFrame=saved.DrainedThisFrame,
            hornLatencyLastSeconds=saved.HornLatency??double.NaN};
        foreach(var entry in saved.Queue)
        {
            if(!Enum.IsDefined(entry.Event.Kind)||entry.Event.Sequence>saved.Sequence||
                !double.IsFinite(entry.Event.DueClock)||!float.IsFinite(entry.Event.Gain)||!float.IsFinite(entry.Event.Amount))
                throw new InvalidDataException("Invalid trigger checkpoint event.");
            candidate.queue.Add(new Entry{Event=entry.Event,Delivered=entry.Delivered,Retired=entry.Retired});
        }
        candidate.impactsSeen.UnionWith(saved.Impacts);candidate.turntableBindings.AddRange(saved.TurntableBindings);
        candidate.activeLoops.UnionWith(saved.ActiveLoops);candidate.turntablePending.AddRange(saved.TurntablePending);
        foreach(var p in saved.Cooldowns)candidate.slackCooldown.Add(p.Key,p.Value);
        foreach(var p in saved.Horns)candidate.hornActive.Add(p.Key,p.Value);
        foreach(var p in saved.Bells)candidate.bellState.Add(p.Key,p.Value);
        foreach(var p in saved.Loops)
        {
            if(!candidate.activeLoops.Contains(p.Value.Name)||CheckpointLoopKey83(p.Value.Name,p.Value.SourceStableKey)!=p.Key||!p.Value.Loop||p.Value.Stop)
                throw new InvalidDataException("Trigger loop checkpoint descriptor differs.");
            candidate.checkpointLoops83.Add(p.Key,p.Value);
        }
        if(!candidate.activeLoops.SetEquals(candidate.checkpointLoops83.Values.Select(loop=>loop.Name)))
            throw new InvalidDataException("Trigger checkpoint lost an active loop descriptor.");
        candidate.ApplyCountersCheckpoint83(saved.Counters);return candidate;
    }
    /// <summary>Call once after successful world/host publication, never while
    /// preparing a candidate or rolling back. Exact accepted loop descriptors survive.</summary>
    public void ReplayCheckpointLoops83()
    {
        ObjectDisposedException.ThrowIf(disposed,this);
        foreach(var trigger in checkpointLoops83.Values)
        {
            // Bell descriptors have their own typed per-emitter replay below;
            // never reinterpret native-hornspec-bell as a raw sample name.
            if(trigger.Kind==CompiledTriggerKind83.Bell)continue;
            bool ok=trigger.Kind==CompiledTriggerKind83.ScenerySound?
                host.TriggerScenerySound(trigger.SourceStableKey,trigger.Name,true):
                host.StartSound(trigger.Name,trigger.SourceStableKey,trigger.Gain,true,
                    trigger.Kind==CompiledTriggerKind83.SoundScript?"sound-script":"raw",trigger.AssetKuid);
            if(!ok)throw new InvalidOperationException("Could not resume checkpoint loop "+trigger.Name);
        }
        foreach(var bell in bellState)
            if(!host.SetBell(bell.Key,bell.Value))throw new InvalidOperationException("Could not resume checkpoint bell "+bell.Key);
    }
}

public sealed partial class CompiledSessionRuntime83
{
    public sealed record RuleCheckpoint83(string Id,int RuleIndex,int NativeManagerIndex,string ClassName,
        string ProgramKey,string ProgramSha256,string Method,int Pc,CompiledSessionRuleState83 State,
        IReadOnlyList<SnapshotLocal83> Locals,SnapshotContinuationOwner83? Owner,string? ParentId,
        string[] Children,int[]? StateFlags,string? PropertiesJson,CompiledSessionWait83? Wait,
        double Clock,long Steps,string? LastError,int StackRoot);
    public sealed record SessionCheckpoint83(string Id,string Name,CompiledSessionState83 State,
        CompiledSessionResult83 Result,IReadOnlyList<RuleCheckpoint83> Rules,string[] ActivationOrder,
        string[] TerminalResults,int StaticsRoot,double Clock,string? FaultCode,long Steps);
    public sealed record Checkpoint83(string CatalogSha256,IReadOnlyList<SessionCheckpoint83> Sessions,
        CompiledCheckpointValues83.Graph Values,SortedDictionary<string,long> Counters,
        ulong LastDeliveredSequence,string[] LastWakeOrder,IReadOnlyList<CompiledRuleEvent83> TypedDeliveries);
    public Checkpoint83 CaptureCheckpoint83()
    {
        ThrowIfDisposed();var roots=new List<object?>();var sessions=new List<SessionCheckpoint83>();
        foreach(var session in _sessions.Values)
        {
            int statics=roots.Count;roots.Add(session.Statics);var rules=new List<RuleCheckpoint83>();
            foreach(var rule in session.Rules.Values)
            {
                int stack=roots.Count;roots.Add(rule.Stack);
                rules.Add(new(rule.Id,rule.RuleIndex,rule.NativeManagerIndex,rule.ClassName,rule.ProgramKey,
                    rule.ProgramSha256,rule.Method,rule.Pc,rule.State,rule.Locals.Select(CloneLocal).ToArray(),
                    CompiledCheckpointValues83.Clone(rule.Owner),rule.ParentId,rule.Children.ToArray(),
                    rule.StateFlags?.ToArray(),rule.PropertiesJson,CompiledCheckpointValues83.Clone(rule.Wait),
                    rule.ClockSeconds,rule.Steps,rule.LastError,stack));
            }
            sessions.Add(new(session.Id,session.Name,session.State,session.Result,rules,
                session.ActivationOrder.ToArray(),session.TerminalResults.ToArray(),statics,
                session.ClockSeconds,session.FaultCode,session.Steps));
        }
        return new(Catalog.ContentSha256,sessions,CompiledCheckpointValues83.Capture(roots),CaptureCountersCheckpoint83(),
            LastDeliveredSequence,LastWakeOrder.ToArray(),typedDeliveries83.ToArray());
    }
    public CompiledSessionRuntime83 PrepareCheckpoint83(Checkpoint83 saved)
    {
        if(saved.CatalogSha256!=Catalog.ContentSha256||saved.Sessions is null||saved.Sessions.Count>MaxSessions)
            throw new InvalidDataException("Session checkpoint catalogue/population differs.");
        ValidateDirectTouchCheckpoint89(saved);
        var values=CompiledCheckpointValues83.Restore(saved.Values);
        var candidate=new CompiledSessionRuntime83(_host,Catalog);
        foreach(var session in saved.Sessions)
        {
            if(!Catalog.SessionMap.TryGetValue(session.Id,out var entry)||!Enum.IsDefined(session.State)||
                !Enum.IsDefined(session.Result)||!double.IsFinite(session.Clock)||session.Clock<0||session.Steps<0||
                session.Rules is null||session.Rules.Count>MaxRulesPerSession||candidate._sessions.ContainsKey(session.Id)||
                session.StaticsRoot<0||session.StaticsRoot>=values.Length||values[session.StaticsRoot] is not Dictionary<string,object?> statics)
                throw new InvalidDataException("Invalid session checkpoint owner/state.");
            var owner=new CompiledSessionInstance83{Id=session.Id,Name=session.Name,Entry=entry,State=session.State,
                Result=session.Result,ClockSeconds=session.Clock,FaultCode=session.FaultCode,Steps=session.Steps};
            owner.Statics=statics;
            owner.ActivationOrder.AddRange(session.ActivationOrder);owner.TerminalResults.AddRange(session.TerminalResults);
            foreach(var rule in session.Rules)
            {
                var descriptor=entry.Rule(rule.RuleIndex);
                if(descriptor is null||rule.Id!=descriptor.InstanceId(session.Id)||descriptor.ScriptClass!=rule.ClassName||
                    !Enum.IsDefined(rule.State)||!double.IsFinite(rule.Clock)||rule.Clock<0||rule.Steps<0||
                    rule.StackRoot<0||rule.StackRoot>=values.Length||values[rule.StackRoot] is not List<object?> stack||
                    candidate._rulesById.ContainsKey(rule.Id))
                    throw new InvalidDataException("Invalid session checkpoint rule/wait: "+rule.Id);
                bool dormantDefinition=rule.State==CompiledSessionRuleState83.Dormant&&rule.Pc==0&&rule.Steps==0&&
                    rule.Wait is null&&rule.Locals.Count==0&&stack.Count==0&&!session.ActivationOrder.Contains(rule.Id)&&
                    rule.ProgramKey==(descriptor.ProgramKey??"")&&rule.ProgramSha256==(descriptor.ProgramSha256??"");
                if(!IsCheckpointProgram83(rule.ProgramKey,rule.ProgramSha256,rule.ClassName,rule.Pc)&&!dormantDefinition)
                    throw new InvalidDataException("Invalid session checkpoint program: "+rule.Id+" "+rule.State+" "+rule.ProgramKey+" pc="+rule.Pc);
                if(rule.State==CompiledSessionRuleState83.Waiting&&rule.Wait is null&&
                    !(UsesDirectAuthoredPrograms&&IsCheckpointProgram83(rule.ProgramKey,rule.ProgramSha256,rule.ClassName,rule.Pc)&&
                      (rule.Pc is DirectChildren83 or DirectPenalty83 or DirectUndoVariable83 or DirectActiveEffect83 ||
                       rule.Pc == 0 && rule.ClassName is StationVisitRule98.Class or TriggerRule98.Class or InputTableRule98.Class or DeveloperRules98.CustomClass)))
                    throw new InvalidDataException("Session checkpoint wait has no descriptor or exact direct polling phase: "+rule.Id);
                string? parentId=descriptor.Parent is{}parentIndex?"session:"+session.Id+":rule:"+
                    parentIndex.ToString(System.Globalization.CultureInfo.InvariantCulture):null;
                if(rule.ParentId!=parentId||!rule.Children.SequenceEqual(descriptor.Children.Select(i=>
                    "session:"+session.Id+":rule:"+i.ToString(System.Globalization.CultureInfo.InvariantCulture)),StringComparer.Ordinal))
                    throw new InvalidDataException("Session checkpoint authored hierarchy differs: "+rule.Id);
                if(rule.Wait is{}wait&&(!Enum.IsDefined(wait.Kind)||string.IsNullOrEmpty(wait.Id)||
                    !double.IsFinite(wait.CreatedClockSeconds)||wait.CreatedClockSeconds<0||
                    wait.DueClockSeconds is{}due&&(!double.IsFinite(due)||due<wait.CreatedClockSeconds)))
                    throw new InvalidDataException("Invalid session checkpoint timer.");
                var item=new CompiledSessionRuleInstance83{Id=rule.Id,RuleIndex=rule.RuleIndex,NativeManagerIndex=rule.NativeManagerIndex,
                    ClassName=rule.ClassName,ProgramKey=rule.ProgramKey,ProgramSha256=rule.ProgramSha256,Method=rule.Method,
                    Pc=rule.Pc,State=rule.State,Owner=CompiledCheckpointValues83.Clone(rule.Owner),ParentId=rule.ParentId,
                    Children=rule.Children.ToList(),StateFlags=rule.StateFlags?.ToList(),PropertiesJson=rule.PropertiesJson,
                    Wait=CompiledCheckpointValues83.Clone(rule.Wait),ClockSeconds=rule.Clock,Steps=rule.Steps,LastError=rule.LastError};
                item.Locals.AddRange(rule.Locals.Select(CloneLocal));item.Stack=stack;
                owner.Rules.Add(item.Id,item);candidate._rulesById.Add(item.Id,item);
            }
            foreach(var item in owner.Rules.Values)
                if(item.ParentId is{}parent&&!owner.Rules.ContainsKey(parent)||item.Children.Any(id=>!owner.Rules.ContainsKey(id)))
                    throw new InvalidDataException("Session checkpoint rule hierarchy is incomplete.");
            if(owner.ActivationOrder.Any(id=>!owner.Rules.ContainsKey(id)))
                throw new InvalidDataException("Session checkpoint activation order has an unknown rule.");
            candidate._sessions.Add(owner.Id,owner);
        }
        candidate.ApplyCountersCheckpoint83(saved.Counters);candidate.LastDeliveredSequence=saved.LastDeliveredSequence;
        candidate.LastWakeOrder.AddRange(saved.LastWakeOrder);candidate.typedDeliveries83.AddRange(saved.TypedDeliveries);
        return candidate;
    }
}

// BEGIN EXPLICIT CHECKPOINT COUNTERS
public sealed partial class CompiledRuleRuntime83
{
    private SortedDictionary<string,long> CaptureCountersCheckpoint83()=>new(StringComparer.Ordinal)
    {
        [nameof(Steps)]=Steps,
        [nameof(WaitsRegistered)]=WaitsRegistered,
        [nameof(Wakes)]=Wakes,
        [nameof(ConditionPolls)]=ConditionPolls,
        [nameof(EventsObserved)]=EventsObserved,
        [nameof(PostsIssued)]=PostsIssued,
        [nameof(Faults)]=Faults,
        [nameof(InstructionBudgetExceeded)]=InstructionBudgetExceeded,
        [nameof(Refusals)]=Refusals,
        [nameof(Captures)]=Captures,
        [nameof(Restores)]=Restores,
    };
    private void ApplyCountersCheckpoint83(SortedDictionary<string,long> values)
    {
        CompiledCheckpointCounterMap83.Validate(values,nameof(Steps),nameof(WaitsRegistered),nameof(Wakes),nameof(ConditionPolls),nameof(EventsObserved),nameof(PostsIssued),nameof(Faults),nameof(InstructionBudgetExceeded),nameof(Refusals),nameof(Captures),nameof(Restores));
        Steps=values[nameof(Steps)];
        WaitsRegistered=values[nameof(WaitsRegistered)];
        Wakes=values[nameof(Wakes)];
        ConditionPolls=values[nameof(ConditionPolls)];
        EventsObserved=values[nameof(EventsObserved)];
        PostsIssued=values[nameof(PostsIssued)];
        Faults=values[nameof(Faults)];
        InstructionBudgetExceeded=values[nameof(InstructionBudgetExceeded)];
        Refusals=values[nameof(Refusals)];
        Captures=values[nameof(Captures)];
        Restores=values[nameof(Restores)];
    }
}

public sealed partial class CompiledCommandRuntime83
{
    private SortedDictionary<string,long> CaptureCountersCheckpoint83()=>new(StringComparer.Ordinal)
    {
        [nameof(Submitted)]=Submitted,
        [nameof(Admitted)]=Admitted,
        [nameof(Completed)]=Completed,
        [nameof(Waiting)]=Waiting,
        [nameof(Cancelled)]=Cancelled,
        [nameof(Failed)]=Failed,
        [nameof(PythonDispatches)]=PythonDispatches,
        [nameof(DrivenLocoHorns)]=DrivenLocoHorns,
        [nameof(ConsistHorns)]=ConsistHorns,
        [nameof(FirstMappedFallbackHorns)]=FirstMappedFallbackHorns,
        [nameof(RefusedHorns)]=RefusedHorns,
    };
    private void ApplyCountersCheckpoint83(SortedDictionary<string,long> values)
    {
        CompiledCheckpointCounterMap83.Validate(values,nameof(Submitted),nameof(Admitted),nameof(Completed),nameof(Waiting),nameof(Cancelled),nameof(Failed),nameof(PythonDispatches),nameof(DrivenLocoHorns),nameof(ConsistHorns),nameof(FirstMappedFallbackHorns),nameof(RefusedHorns));
        Submitted=values[nameof(Submitted)];
        Admitted=values[nameof(Admitted)];
        Completed=values[nameof(Completed)];
        Waiting=values[nameof(Waiting)];
        Cancelled=values[nameof(Cancelled)];
        Failed=values[nameof(Failed)];
        PythonDispatches=values[nameof(PythonDispatches)];
        DrivenLocoHorns=values[nameof(DrivenLocoHorns)];
        ConsistHorns=values[nameof(ConsistHorns)];
        FirstMappedFallbackHorns=values[nameof(FirstMappedFallbackHorns)];
        RefusedHorns=values[nameof(RefusedHorns)];
    }
}

public sealed partial class CouplerCapabilityOwner83
{
    private SortedDictionary<string,long> CaptureCountersCheckpoint83()=>new(StringComparer.Ordinal)
    {
        [nameof(PostsPosted)]=PostsPosted,
        [nameof(PairsCoupled)]=PairsCoupled,
        [nameof(PairsDecoupled)]=PairsDecoupled,
        [nameof(BadCouples)]=BadCouples,
        [nameof(Repairs)]=Repairs,
        [nameof(BreakageEnables)]=BreakageEnables,
        [nameof(RefusedPosts)]=RefusedPosts,
    };
    private void ApplyCountersCheckpoint83(SortedDictionary<string,long> values)
    {
        CompiledCheckpointCounterMap83.Validate(values,nameof(PostsPosted),nameof(PairsCoupled),nameof(PairsDecoupled),nameof(BadCouples),nameof(Repairs),nameof(BreakageEnables),nameof(RefusedPosts));
        PostsPosted=values[nameof(PostsPosted)];
        PairsCoupled=values[nameof(PairsCoupled)];
        PairsDecoupled=values[nameof(PairsDecoupled)];
        BadCouples=values[nameof(BadCouples)];
        Repairs=values[nameof(Repairs)];
        BreakageEnables=values[nameof(BreakageEnables)];
        RefusedPosts=values[nameof(RefusedPosts)];
    }
}

public sealed partial class CompiledDriverQueue83
{
    private SortedDictionary<string,long> CaptureCountersCheckpoint83()=>new(StringComparer.Ordinal)
    {
        [nameof(PythonDispatches)]=PythonDispatches,
        [nameof(Submitted)]=Submitted,
        [nameof(Completed)]=Completed,
        [nameof(Waiting)]=Waiting,
        [nameof(Failed)]=Failed,
        [nameof(Cancelled)]=Cancelled,
        [nameof(CanonicalRefusals)]=CanonicalRefusals,
    };
    private void ApplyCountersCheckpoint83(SortedDictionary<string,long> values)
    {
        CompiledCheckpointCounterMap83.Validate(values,nameof(PythonDispatches),nameof(Submitted),nameof(Completed),nameof(Waiting),nameof(Failed),nameof(Cancelled),nameof(CanonicalRefusals));
        PythonDispatches=values[nameof(PythonDispatches)];
        Submitted=values[nameof(Submitted)];
        Completed=values[nameof(Completed)];
        Waiting=values[nameof(Waiting)];
        Failed=values[nameof(Failed)];
        Cancelled=values[nameof(Cancelled)];
        CanonicalRefusals=values[nameof(CanonicalRefusals)];
    }
}

public sealed partial class CompiledSessionRuntime83
{
    private SortedDictionary<string,long> CaptureCountersCheckpoint83()=>new(StringComparer.Ordinal)
    {
        [nameof(SessionsRegistered)]=SessionsRegistered,
        [nameof(SessionsActivated)]=SessionsActivated,
        [nameof(RulesActivated)]=RulesActivated,
        [nameof(RulesEnded)]=RulesEnded,
        [nameof(RulesRefused)]=RulesRefused,
        [nameof(RulesFaulted)]=RulesFaulted,
        [nameof(Steps)]=Steps,
        [nameof(Waits)]=Waits,
        [nameof(Wakes)]=Wakes,
        [nameof(WakesLate)]=WakesLate,
        [nameof(UnboundCalls)]=UnboundCalls,
        [nameof(Posts)]=Posts,
        [nameof(Restores)]=Restores,
        [nameof(RestoreRefusals)]=RestoreRefusals,
        [nameof(ClassCalls)]=ClassCalls,
        [nameof(MultiCaseWaits)]=MultiCaseWaits,
        [nameof(MultiCaseMatches)]=MultiCaseMatches,
        [nameof(NoMatchFallthroughs)]=NoMatchFallthroughs,
        [nameof(WaitRetirements)]=WaitRetirements,
        [nameof(AmbiguousWaitRefusals)]=AmbiguousWaitRefusals,
        [nameof(OutOfOrderDeliveries)]=OutOfOrderDeliveries,
        [nameof(TieBreaks)]=TieBreaks,
        [nameof(TypedEffects83)]=TypedEffects83,
        [nameof(TypedConditions83)]=TypedConditions83,
    };
    private void ApplyCountersCheckpoint83(SortedDictionary<string,long> values)
    {
        CompiledCheckpointCounterMap83.Validate(values,nameof(SessionsRegistered),nameof(SessionsActivated),nameof(RulesActivated),nameof(RulesEnded),nameof(RulesRefused),nameof(RulesFaulted),nameof(Steps),nameof(Waits),nameof(Wakes),nameof(WakesLate),nameof(UnboundCalls),nameof(Posts),nameof(Restores),nameof(RestoreRefusals),nameof(ClassCalls),nameof(MultiCaseWaits),nameof(MultiCaseMatches),nameof(NoMatchFallthroughs),nameof(WaitRetirements),nameof(AmbiguousWaitRefusals),nameof(OutOfOrderDeliveries),nameof(TieBreaks),nameof(TypedEffects83),nameof(TypedConditions83));
        SessionsRegistered=values[nameof(SessionsRegistered)];
        SessionsActivated=values[nameof(SessionsActivated)];
        RulesActivated=values[nameof(RulesActivated)];
        RulesEnded=values[nameof(RulesEnded)];
        RulesRefused=values[nameof(RulesRefused)];
        RulesFaulted=values[nameof(RulesFaulted)];
        Steps=values[nameof(Steps)];
        Waits=values[nameof(Waits)];
        Wakes=values[nameof(Wakes)];
        WakesLate=values[nameof(WakesLate)];
        UnboundCalls=values[nameof(UnboundCalls)];
        Posts=values[nameof(Posts)];
        Restores=values[nameof(Restores)];
        RestoreRefusals=values[nameof(RestoreRefusals)];
        ClassCalls=values[nameof(ClassCalls)];
        MultiCaseWaits=values[nameof(MultiCaseWaits)];
        MultiCaseMatches=values[nameof(MultiCaseMatches)];
        NoMatchFallthroughs=values[nameof(NoMatchFallthroughs)];
        WaitRetirements=values[nameof(WaitRetirements)];
        AmbiguousWaitRefusals=values[nameof(AmbiguousWaitRefusals)];
        OutOfOrderDeliveries=values[nameof(OutOfOrderDeliveries)];
        TieBreaks=values[nameof(TieBreaks)];
        TypedEffects83=values[nameof(TypedEffects83)];
        TypedConditions83=values[nameof(TypedConditions83)];
    }
}

public sealed partial class CompiledTriggerRuntime83
{
    private SortedDictionary<string,long> CaptureCountersCheckpoint83()=>new(StringComparer.Ordinal)
    {
        [nameof(enqueued)]=enqueued,
        [nameof(delivered)]=delivered,
        [nameof(rejected)]=rejected,
        [nameof(soundEvents)]=soundEvents,
        [nameof(soundScriptEvents)]=soundScriptEvents,
        [nameof(hornEvents)]=hornEvents,
        [nameof(bellEvents)]=bellEvents,
        [nameof(sceneryEvents)]=sceneryEvents,
        [nameof(vehicleAssetEvents)]=vehicleAssetEvents,
        [nameof(junctionPassEvents)]=junctionPassEvents,
        [nameof(couplingSlackEvents)]=couplingSlackEvents,
        [nameof(portalEvents)]=portalEvents,
        [nameof(turntableCommandsIn)]=turntableCommandsIn,
        [nameof(turntableCommandsOut)]=turntableCommandsOut,
        [nameof(duplicateImpactsSuppressed)]=duplicateImpactsSuppressed,
        [nameof(loopRetirements)]=loopRetirements,
        [nameof(oneShotRetirements)]=oneShotRetirements,
        [nameof(cooldownSuppressions)]=cooldownSuppressions,
        [nameof(genericHornRefusals)]=genericHornRefusals,
        [nameof(portalIdentityRefusals)]=portalIdentityRefusals,
        [nameof(deviceRefusals)]=deviceRefusals,
        [nameof(turntableBindingRebuilds)]=turntableBindingRebuilds,
        [nameof(turntableBindingInstalls)]=turntableBindingInstalls,
        [nameof(ticks)]=ticks,
        [nameof(offRejections)]=offRejections,
        [nameof(hostRefusals)]=hostRefusals,
        [nameof(hornLatencySamples)]=hornLatencySamples,
    };
    private void ApplyCountersCheckpoint83(SortedDictionary<string,long> values)
    {
        CompiledCheckpointCounterMap83.Validate(values,nameof(enqueued),nameof(delivered),nameof(rejected),nameof(soundEvents),nameof(soundScriptEvents),nameof(hornEvents),nameof(bellEvents),nameof(sceneryEvents),nameof(vehicleAssetEvents),nameof(junctionPassEvents),nameof(couplingSlackEvents),nameof(portalEvents),nameof(turntableCommandsIn),nameof(turntableCommandsOut),nameof(duplicateImpactsSuppressed),nameof(loopRetirements),nameof(oneShotRetirements),nameof(cooldownSuppressions),nameof(genericHornRefusals),nameof(portalIdentityRefusals),nameof(deviceRefusals),nameof(turntableBindingRebuilds),nameof(turntableBindingInstalls),nameof(ticks),nameof(offRejections),nameof(hostRefusals),nameof(hornLatencySamples));
        enqueued=values[nameof(enqueued)];
        delivered=values[nameof(delivered)];
        rejected=values[nameof(rejected)];
        soundEvents=values[nameof(soundEvents)];
        soundScriptEvents=values[nameof(soundScriptEvents)];
        hornEvents=values[nameof(hornEvents)];
        bellEvents=values[nameof(bellEvents)];
        sceneryEvents=values[nameof(sceneryEvents)];
        vehicleAssetEvents=values[nameof(vehicleAssetEvents)];
        junctionPassEvents=values[nameof(junctionPassEvents)];
        couplingSlackEvents=values[nameof(couplingSlackEvents)];
        portalEvents=values[nameof(portalEvents)];
        turntableCommandsIn=values[nameof(turntableCommandsIn)];
        turntableCommandsOut=values[nameof(turntableCommandsOut)];
        duplicateImpactsSuppressed=values[nameof(duplicateImpactsSuppressed)];
        loopRetirements=values[nameof(loopRetirements)];
        oneShotRetirements=values[nameof(oneShotRetirements)];
        cooldownSuppressions=values[nameof(cooldownSuppressions)];
        genericHornRefusals=values[nameof(genericHornRefusals)];
        portalIdentityRefusals=values[nameof(portalIdentityRefusals)];
        deviceRefusals=values[nameof(deviceRefusals)];
        turntableBindingRebuilds=values[nameof(turntableBindingRebuilds)];
        turntableBindingInstalls=values[nameof(turntableBindingInstalls)];
        ticks=values[nameof(ticks)];
        offRejections=values[nameof(offRejections)];
        hostRefusals=values[nameof(hostRefusals)];
        hornLatencySamples=values[nameof(hornLatencySamples)];
    }
}
