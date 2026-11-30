namespace TrainzLab.Engine;

/// <summary>The frame-driver publication batch in the decoded order (native 0x43c014).
///
/// After the world tick(s) the driver increments its per-frame count (global 0xf12f74,
/// 0x360190) and then runs, in this exact order: session publisher 0x15610c, modifier pending
/// flush 0x1890b8, deferred-split flush 0x75d7f4 (then its sample with dt), scene publication
/// 0x131980, modifier pending clear 0x189108, the named-event retire list world+0xc24
/// (0x36193c per node) and the MOSignal schedule list world+0xc2c (0x36f4a0 per node).
/// The captured world populates these lists (4 periodic session records, 55 scene objects,
/// 40 event nodes, 76 MOSignals); the port's native-world composition does not own those
/// object registries yet, so the owners below are real, empty collections with observable
/// counters, and the registries are named producers rather than fabricated entries.
/// </summary>
public sealed class NativeWorldPublicationBatch
{
    public sealed class Counters
    {
        public int Session;
        public int ModifierFlush;
        public int DeferredSplitFlush;
        public int DeferredSplitSample;
        public int Scene;
        public int ModifierClear;
        public int RetireEvents;
        public int SignalSchedule;
        public IReadOnlyList<int> Items => [Session,ModifierFlush,DeferredSplitFlush,
            DeferredSplitSample,Scene,ModifierClear,RetireEvents,SignalSchedule];
    }

    public Counters Ticks { get; } = new();
    public List<string> Trace { get; } = [];
    /// <summary>fix7: the per-frame order trace (a string per signal, event and modifier every frame) is a
    /// diagnostic; it is recorded only when TRAINZLAB_PUBLICATION_TRACE=1 (or a check sets this).</summary>
    public static bool RecordTrace83 { get; set; } = Environment.GetEnvironmentVariable("TRAINZLAB_PUBLICATION_TRACE")=="1";
    public int Runs { get; private set; }

    /// <summary>A real per-frame publication owner: the window/object registry supplies the
    /// tick that the decoded pass invokes (an entry is never an empty callback).</summary>
    public sealed class TickOwner
    {
        public required uint Identity { get; init; }
        public required Action<float> Tick { get; init; }
    }

    /// <summary>Session publisher (0x15610c): actors + periodic records re-armed every N s.</summary>
    public List<TickOwner> SessionActors { get; } = [];
    public sealed class PeriodicRecord
    {
        public required uint Object { get; init; }
        public required uint Context { get; init; }
        public required float IntervalSeconds { get; init; }
        public float Phase;
        public int ReArms;
        /// <summary>Re-arm effect supplied by the record's owning window registry.</summary>
        public Action? ReArm { get; init; }
    }
    public List<PeriodicRecord> SessionPeriodic { get; } = [];

    /// <summary>Jet::ModifierUpdateTask pending flush (0x1890b8/0x189108).</summary>
    public bool ModifierPending { get; private set; }
    public int ModifierWrites { get; private set; }
    public List<uint> ModifierOwners { get; } = [];

    /// <summary>world+0x814 deferred-split list flush (0x75d7f4).</summary>
    public List<uint> DeferredSplits { get; } = [];
    /// <summary>The sampled world+0x808 object the flush ticks with dt; 0 = none captured.</summary>
    public uint DeferredSplitSample { get; set; }

    /// <summary>Scene publication objects (0x131980): deadline +0x1a8 vs frame time.</summary>
    public sealed class SceneObject
    {
        public required uint Object { get; init; }
        public double DeadlineSeconds;
        public int Ticks;
        /// <summary>The decoded vtable tick (the publication call takes the frame time).</summary>
        public Action<double>? Tick { get; init; }
        /// <summary>The deadline-expiry action for the object.</summary>
        public Action? Expire { get; init; }
    }
    public List<SceneObject> SceneObjects { get; } = [];

    /// <summary>world+0xc24 named-event publishers (0x36193c(node+0xc,dt)).</summary>
    public List<TickOwner> EventPublishers { get; } = [];
    /// <summary>world+0xc2c MOSignal schedule nodes (0x36f4a0(node+0xc,dt)).</summary>
    public List<TickOwner> SignalSchedules { get; } = [];

    public bool MeasureFrameTimings83 {get;set;}
    public double LastSignalMs83 {get;private set;}

    // Explicit normal-window outer scope. Direct CPU Advance/Run calls retain
    // their existing one-call-as-one-outer-frame semantics unless they opt in.
    private bool _outerSignalPublication83;
    private bool _outerSignalPaused83;
    private float _outerSignalElapsed83;

    // Original43c1dc/1e4: ordered upper-only binary32 clamp. This pure source
    // scalar preserves negative/NaN/signed-zero behavior; production admission
    // remains finite/nonnegative below. Special forced0.2 mode has no producer
    // here and is not inferred from a fixed-step count.
    public static float SourceOuterSignalDelta83(float elapsed)
        =>elapsed>.2f?.2f:elapsed;

    public void BeginOuterSignalPublication83(float elapsed,bool paused)
    {
        if(_outerSignalPublication83)
            throw new InvalidOperationException("An outer signal publication is already open.");
        if(!float.IsFinite(elapsed)||elapsed<0f)
            throw new ArgumentOutOfRangeException(nameof(elapsed));
        _outerSignalElapsed83=SourceOuterSignalDelta83(elapsed);
        _outerSignalPaused83=paused;
        _outerSignalPublication83=true;
    }

    public void CompleteOuterSignalPublication83()
    {
        if(!_outerSignalPublication83)
            throw new InvalidOperationException("No outer signal publication is open.");
        float elapsed=_outerSignalElapsed83;
        bool paused=_outerSignalPaused83;
        CancelOuterSignalPublication83();
        // Original world+718!=0 skips the list, rather than ticking it at0.
        if(paused){LastSignalMs83=0;return;}
        RunSignalSchedules83(elapsed);
    }

    public void CancelOuterSignalPublication83()
    {
        _outerSignalPublication83=false;
        _outerSignalPaused83=false;
        _outerSignalElapsed83=0;
    }

    private void RunSignalSchedules83(float dt)
    {
        if(RecordTrace83)Trace.Add("signal-schedule");Ticks.SignalSchedule++;
        long signalStamp=MeasureFrameTimings83?System.Diagnostics.Stopwatch.GetTimestamp():0;
        try
        {
            foreach(var node in SignalSchedules)
            {
                if(RecordTrace83)Trace.Add("signal:"+node.Identity);
                node.Tick(dt);
            }
        }
        finally
        {
            LastSignalMs83=MeasureFrameTimings83?System.Diagnostics.Stopwatch.GetElapsedTime(signalStamp).TotalMilliseconds:0;
        }
    }

    public void Run(float dt,double frameTimeSeconds)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(dt);
        Runs++;
        if(RecordTrace83)Trace.Add("session");Ticks.Session++;
        foreach(var actor in SessionActors)actor.Tick(dt);
        foreach(var record in SessionPeriodic)
        {
            record.Phase+=dt;
            if(record.Phase>=record.IntervalSeconds)
            {
                record.Phase-=record.IntervalSeconds;
                record.ReArms++;
                record.ReArm?.Invoke();
            }
        }
        if(RecordTrace83)Trace.Add("modifier-flush");Ticks.ModifierFlush++;
        if(ModifierPending)
        {
            ModifierWrites+=ModifierOwners.Count;
            foreach(var owner in ModifierOwners)if(RecordTrace83)Trace.Add("modifier:"+owner);
            ModifierPending=false;
        }
        if(RecordTrace83)Trace.Add("deferred-split-flush");Ticks.DeferredSplitFlush++;
        if(RecordTrace83&&DeferredSplits.Count!=0)
            foreach(var split in DeferredSplits.ToArray())Trace.Add("split:"+split);
        if(RecordTrace83)Trace.Add("deferred-split-sample");Ticks.DeferredSplitSample++;
        if(DeferredSplitSample!=0)if(RecordTrace83)Trace.Add("sample:"+DeferredSplitSample);
        if(RecordTrace83)Trace.Add("scene");Ticks.Scene++;
        foreach(var scene in SceneObjects.ToArray())
        {
            if(frameTimeSeconds>=scene.DeadlineSeconds)
            {
                SceneObjects.Remove(scene);
                if(RecordTrace83)Trace.Add("scene-expire:"+scene.Object);
                scene.Expire?.Invoke();
                continue;
            }
            scene.Tick?.Invoke(frameTimeSeconds);
            scene.Ticks++;
        }
        if(RecordTrace83)Trace.Add("modifier-clear");Ticks.ModifierClear++;
        ModifierPending=false;
        if(RecordTrace83)Trace.Add("retire-events");Ticks.RetireEvents++;
        foreach(var node in EventPublishers)
        {
            if(RecordTrace83)Trace.Add("event:"+node.Identity);
            node.Tick(dt);
        }
        if(_outerSignalPublication83)LastSignalMs83=0;
        else RunSignalSchedules83(dt);
    }

    /// <summary>Mark the modifier pending flag (its producing writer is a named producer).</summary>
    public void MarkModifierPending() => ModifierPending=true;
    public void AddModifierOwner(uint owner)
    {
        if(!ModifierOwners.Contains(owner))ModifierOwners.Add(owner);
        ModifierPending=true;
    }
}

/// <summary>The captured global frame time the publication uses (0xf26450), for the scene
/// deadline comparison: 3063.127197265625 s. The producer is the frame driver; the port's
/// NativeFrameClock owns it when the frame clock is implemented.</summary>
public sealed class NativeFrameTime
{
    public double Seconds { get; private set; } = 3063.127197265625;
    public void Advance(double dt)=>Seconds+=dt;
    public void Set(double seconds)=>Seconds=seconds;
}
