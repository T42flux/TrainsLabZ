namespace TrainzLab.Engine;

/// <summary>The one native GSContext posted-packet owner. Original ctor/Init
/// 8f5b8c/8f9ab8, intern8f952c, post8f4a38 and outer-clock/promote/drain
/// 8f7240 contracts. Compiled receiver update/retirement is a separate owner;
/// advancing this packet queue does not pretend to execute that lifecycle.</summary>
public sealed partial class NativeScriptRouter : IDisposable
{
    public sealed record Delivery(ulong Sequence,NativePostedMessages.Message Message);
    public sealed record State(NativeMessageRouter.SourceState Names,byte Enabled,
        uint ClockWord,float ClockFraction,IReadOnlyList<NativePostedMessages.Message> Ready,
        IReadOnlyList<NativePostedMessages.Message> Delayed,IReadOnlyList<Delivery> Pending,
        ulong Sequence,ulong Acknowledged,
        [property: System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        CompiledEventRuntime83.CaptureState? Compiled = null);

    public NativeMessageRouter Names { get; }
    public NativePostedMessages Posted { get; }
    private readonly NativePostedMessagePump.ClockAccumulator clock=new();
    private readonly List<Delivery> pending=[];
    private readonly List<CompiledEventRuntime83.PostedEvent> compiledDue=[];
    // M1.1: the typed compiled event queue. Null unless explicitly opted in with
    // TRAINZLAB_COMPILED_EVENTS, so the default path below is unchanged.
    private readonly CompiledEventRuntime83? compiled;
    private ulong sequence,acknowledged;
    private bool disposed;
    public IReadOnlyList<Delivery> Pending=>pending.ToArray();
    public ulong Sequence=>sequence;
    public ulong Acknowledged=>acknowledged;
    public float ClockFraction=>clock.Fraction;

    /// <summary>M1.1 typed queue when the explicit opt-in is active; null on the
    /// default decoded path (no compiled code touches the world).</summary>
    public CompiledEventRuntime83? Compiled=>compiled;

    /// <summary>Only publish this owner after construction returns. Managed
    /// allocation failure propagates; it cannot create an enabled partial
    /// router. Source null-returning throwing-new fixtures fault before enable.</summary>
    public NativeScriptRouter():this(NativeMessageRouter.CreateSourceInitialized(),
        CompiledEventRuntime83.Requested) { }
    private NativeScriptRouter(NativeMessageRouter names,bool compiledEvents,
        CompiledEventRuntime83? restoredCompiled=null)
    {
        Names=names;Posted=new(names.Services);
        // The sole positive source writer is Init8f9ab8+2bc, after containers.
        Posted.Enabled=1;
        compiled=restoredCompiled??(compiledEvents?new CompiledEventRuntime83(names):null);
    }

    /// <summary>M1.1 fixture factory: force the decoded path (false) or the compiled
    /// typed queue (true) regardless of the process environment. Never used by the
    /// game itself; it exists so the differential/producer checks are deterministic.</summary>
    internal static NativeScriptRouter CreateForCheck(bool compiledEvents)
        =>new(NativeMessageRouter.CreateSourceInitialized(),compiledEvents);

    public NativePostedMessages.Sender Sender(uint identity)
    {ObjectDisposedException.ThrowIf(disposed,this);return new(){Identity=identity,Router=Posted};}

    public bool Post(uint source,uint destination,string major,string minor,uint rawDelay=0)
    {
        ObjectDisposedException.ThrowIf(disposed,this);
        // M1.1 migrated producer path: when the typed queue is active the packet is
        // posted exactly once, into the compiled queue. The decoded queue is not
        // written, so no duplicate delivery can occur.
        if(compiled is not null)return compiled.Post(source,destination,major,minor,rawDelay);
        var sender=Sender(source);using var token=NativePostedMessages.Create(sender,major,minor,destination,rawDelay);
        return token is not null&&NativePostedMessages.Post(sender,token);
    }

    /// <summary>Call once after the actual fixed-world loop, with its original
    /// outer elapsed. No per-manager clocks or interleaved drains.</summary>
    public int AdvancePostedPackets(float outerElapsed)
    {
        ObjectDisposedException.ThrowIf(disposed,this);
        clock.Advance(Posted,outerElapsed);
        if(compiled is null)
        {
            Posted.PromoteDue();int count=0;
            while(Posted.ConsumeReady(message=>pending.Add(new(checked(++sequence),message))))count++;
            return count;
        }
        // One authoritative clock: the decoded accumulator owns the clock word and
        // fraction, and the compiled owner mirrors them before its delayed promotion.
        compiled.SyncClock(Posted.ClockWord,clock.Fraction);
        int total=0;
        // Non-migrated direct producers still queue on the decoded packet owner; keep
        // delivering them through this same owner first (M1.1 transition order: the
        // decoded stream then the migrated compiled stream).
        Posted.PromoteDue();
        while(Posted.ConsumeReady(message=>pending.Add(new(checked(++sequence),message))))total++;
        compiledDue.Clear();
        total+=compiled.AdvanceEvents(compiledDue);
        foreach(var value in compiledDue)
            pending.Add(new(checked(++sequence),CompiledEventRuntime83.ToMessage(value)));
        compiled.MirrorSequence(sequence,acknowledged);
        return total;
    }

    public void Acknowledge(ulong through)
    {
        ObjectDisposedException.ThrowIf(disposed,this);
        if(through<acknowledged||through>sequence)
            throw new InvalidDataException("Native script-router acknowledgement is outside emitted sequence.");
        pending.RemoveAll(p=>p.Sequence<=through);acknowledged=through;
        compiled?.MirrorSequence(sequence,acknowledged);
    }

    public State Capture()
    {
        ObjectDisposedException.ThrowIf(disposed,this);
        var typed=compiled?.Capture();
        if(typed is not null)
        {
            // The enclosing router, not the typed queue, owns integrated delivery
            // sequence/pending packets. Capture only the queue's ready/delayed state;
            // the shared pending stream below carries each delivery exactly once.
            if(typed.Pending.Count!=0)
                throw new InvalidDataException("An integrated compiled queue has standalone pending deliveries.");
            typed=typed with{Sequence=0,Acknowledged=0};
        }
        return new(Names.CaptureSourceNames(),Posted.Enabled,Posted.ClockWord,clock.Fraction,
            Posted.ReadyMessages,Posted.DelayedHeap,Pending,sequence,acknowledged,typed);
    }

    public static NativeScriptRouter Restore(State state)
    {
        ArgumentNullException.ThrowIfNull(state);ArgumentNullException.ThrowIfNull(state.Ready);
        ArgumentNullException.ThrowIfNull(state.Delayed);ArgumentNullException.ThrowIfNull(state.Pending);
        if(state.Enabled>1||!float.IsFinite(state.ClockFraction)||state.Acknowledged>state.Sequence)
            throw new InvalidDataException("Invalid native script-router continuation header.");
        ulong expected=state.Acknowledged;
        foreach(var delivery in state.Pending)
            if(delivery.Sequence!=checked(++expected))
                throw new InvalidDataException("Native script-router pending sequence is not contiguous.");
        if(expected!=state.Sequence)throw new InvalidDataException("Native script-router pending tail is missing.");
        CompiledEventRuntime83? typed=null;
        if(state.Compiled is{}savedTyped)
        {
            if(savedTyped.Sequence!=0||savedTyped.Acknowledged!=0||savedTyped.Pending.Count!=0||
                savedTyped.Names.Counter!=state.Names.Counter||
                !savedTyped.Names.Names.SequenceEqual(state.Names.Names))
                throw new InvalidDataException("Compiled router payload differs from the shared name/delivery owner.");
            typed=CompiledEventRuntime83.Restore(savedTyped);
        }
        // Restore ownership from the payload, not the current process opt-in. Old
        // decoded saves remain readable and compiled queues retain delayed posts.
        var names=typed?.Names??NativeMessageRouter.RestoreSourceNames(state.Names);
        var codes=state.Names.Names.ToDictionary(n=>n.Name,n=>n.Code,StringComparer.Ordinal);
        ushort Code(string name)=>name.Length==0?(ushort)1:codes.TryGetValue(name,out var value)?value:
            throw new InvalidDataException("Saved native packet references an absent interned name.");
        foreach(var message in state.Ready.Concat(state.Delayed).Concat(state.Pending.Select(d=>d.Message)))
            if(message.Source==uint.MaxValue||string.IsNullOrEmpty(message.Major)||
                message.Major.Contains('\0')||message.Minor.Contains('\0')||
                Code(message.Major)!=message.MajorCode||Code(message.Minor)!=message.MinorCode||
                (message.TimeWord&~NativePostedMessages.TimeMask)!=0)
                throw new InvalidDataException("Invalid source native packet identity.");
        var owner=new NativeScriptRouter(names,false,typed);
        try
        {
            owner.Posted.RestoreQueued(state.Enabled,state.ClockWord,state.Ready,state.Delayed);
            // Clock +114 is the full uint32 counter; packet due words alone
            // use the30-bit mask. Keep the legacy RestoreQueued policy local.
            owner.Posted.ClockWord=state.ClockWord;
            owner.clock.Fraction=state.ClockFraction;owner.sequence=state.Sequence;
            owner.acknowledged=state.Acknowledged;owner.pending.AddRange(state.Pending);
            typed?.MirrorSequence(state.Sequence,state.Acknowledged);return owner;
        }
        catch{owner.Dispose();throw;}
    }

    public void Dispose()
    {
        if(disposed)return;disposed=true;Posted.RetireQueued();pending.Clear();compiled?.Dispose();Names.Dispose();
    }
}
