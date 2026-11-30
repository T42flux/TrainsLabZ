namespace TrainzLab.Engine;

// M7 staged prototype (task-67). This file is NOT part of src yet: it lives under
// planning/step-cde/staging/m7/src and is copied in during the M7 window. It reuses the M1.1
// typed queue law by exposing a single CompiledRuleEvent83 adapter; it never edits the queue,
// the owners, Python or the save path.
//
// Laws staged here (see M7-TRIGGERS-DESIGN.md + M7-TRIGGERS-MAPPING.json):
//  * one physical impact => exactly one CouplingSlack event (ImpactKey dedupe; SND-06),
//  * explicit loop/one-shot state (no implicit stop on re-play; SND-02/14),
//  * one shared audio clock + clamped dt for every audio owner and cooldown (SND-08),
//  * horn precedence: driven-cab vehicle mapping -> consist mapping -> named refusal;
//    a generic horn_loco substitution is never produced (SND-03/04/05),
//  * device-required receipts: every refused audio delivery names the device state (SND-13),
//  * stable portal identity keys (authoring portal id + stable train key), positional or
//    list-index keys are refused fail-closed (session audit D2),
//  * turntable bindings installed once per world/state generation and one typed command per
//    requested action, drained once per frame; callback rebuilds are counted,
//  * default OFF: without TRAINZLAB_COMPILED_TRIGGERS the runtime allocates nothing and the
//    reference Python paths are byte-identical. verify/own are explicit modes,
//  * structural PythonDispatches == 0: this owner can never call the interpreter; the counter
//    exists so host evidence can prove it.

/// <summary>Typed trigger kinds staged for the M7 compiled trigger owner.</summary>
public enum CompiledTriggerKind83
{
    TrackTrigger,
    Sound,
    SoundScript,
    Horn,
    Bell,
    ScenerySound,
    VehicleAssetSound,
    JunctionPass,
    CouplingSlack,
    PortalPassage,
    TurntableCommand,
}

public enum CompiledTrackTriggerVariant83
{
    None,
    Enter,
    Leave,
    Stopped,
    InnerEnter,
    InnerLeave,
}

/// <summary>One physical coupling impact identity: stable member pair + contact identity.
/// Both producers must present the same key, and the key must be stable across a save/restore
/// of the two members.</summary>
public sealed record CompiledTriggerImpactKey83(string MemberA, string MemberB,
    string ContactId)
{
    public bool IsValid =>
        !string.IsNullOrWhiteSpace(MemberA) && !string.IsNullOrWhiteSpace(MemberB) &&
        !string.IsNullOrWhiteSpace(ContactId) &&
        !MemberA.Equals(MemberB, StringComparison.Ordinal);

    internal string Canonical =>
        (string.CompareOrdinal(MemberA, MemberB) <= 0 ? MemberA + "|" + MemberB
            : MemberB + "|" + MemberA) + "|" + ContactId;

    public static bool TryCreate(string? memberA, string? memberB, string? contactId,
        out CompiledTriggerImpactKey83? key)
    {
        key = null;
        if (string.IsNullOrWhiteSpace(memberA) || string.IsNullOrWhiteSpace(memberB) ||
            string.IsNullOrWhiteSpace(contactId)) return false;
        var candidate = new CompiledTriggerImpactKey83(memberA.Trim(), memberB.Trim(),
            contactId.Trim());
        if (!candidate.IsValid) return false;
        key = candidate;
        return true;
    }
}

/// <summary>One typed trigger event on the compiled owner. Defaults keep the record cheap to
/// construct from the existing producers; the owner validates every meaningful field.</summary>
public sealed record CompiledTriggerEvent83(ulong Sequence, CompiledTriggerKind83 Kind,
    string SourceStableKey, string DestStableKey = "", string Name = "", string? AssetKuid = null,
    string? Trigger = null, string TrackVariant = "none", float Gain = 1f, bool Loop = false,
    bool Stop = false, bool OneShot = false, float Amount = 0f, int Variant = 0,
    CompiledTriggerImpactKey83? ImpactKey = null, string Direction = "enter",
    string TurntableMethod = "", bool TurntableStop = false, double DueClock = 0d,
    string Owner = "")
{
    public bool IsCouplingSlack => Kind == CompiledTriggerKind83.CouplingSlack;
    public bool IsAudioKind => Kind is CompiledTriggerKind83.Sound
        or CompiledTriggerKind83.SoundScript or CompiledTriggerKind83.Horn
        or CompiledTriggerKind83.Bell or CompiledTriggerKind83.ScenerySound
        or CompiledTriggerKind83.VehicleAssetSound
        or CompiledTriggerKind83.JunctionPass or CompiledTriggerKind83.CouplingSlack;
}

/// <summary>Typed owner services for the compiled trigger runtime. All calls are synchronous
/// on the simulation thread; the runtime never starts a process, a Python host or a timer.
/// Owners are bound once by the window (M7 window); the fixture uses a recording host.</summary>
public interface ICompiledTriggerHost83
{
    double ClockSeconds { get; }
    /// <summary>SND-13: when false every audio delivery is refused with a named receipt.</summary>
    bool AudioDeviceReady { get; }
    bool StartSound(string id, string sourceKey, float gain, bool loop,
        string eventKind, string? assetKuid);
    bool StopSound(string id, string sourceKey);
    bool StartHorn(string trainStableKey, string hornId, string sourceKey);
    bool ReleaseHorn(string trainStableKey);
    bool SetBell(string trainStableKey, bool on);
    bool TriggerScenerySound(string sceneryKey, string sample, bool loop);
    bool TriggerVehicleAssetSound(string assetKuid, string trigger, string sourceKey);
    bool PlayJunctionPass(string junctionKey, float speedKmh);
    bool PlayCouplingSlack(string memberStableKey, int variant,
        CompiledTriggerImpactKey83 impact);
    bool PortalEnter(string trainStableKey, string portalStableKey, string direction);
    bool TurntableCommand(string turntableKey, string method, bool stop);
    void Log(string message);
}

/// <summary>Null host for OFF/verify structural evidence and for the fixture's negative
/// paths. It never touches audio or the world; only counters move.</summary>
public sealed class NullCompiledTriggerHost83 : ICompiledTriggerHost83
{
    public const string Reason = "no compiled trigger host is bound";
    public double ClockSeconds => 0d;
    public bool AudioDeviceReady => false;
    public long Calls { get; private set; }
    public long Refusals { get; private set; }
    private bool Refuse() { Calls++; Refusals++; return false; }
    public bool StartSound(string id, string sourceKey, float gain, bool loop,
        string eventKind, string? assetKuid) => Refuse();
    public bool StopSound(string id, string sourceKey) => Refuse();
    public bool StartHorn(string trainStableKey, string hornId, string sourceKey) => Refuse();
    public bool ReleaseHorn(string trainStableKey) => Refuse();
    public bool SetBell(string trainStableKey, bool on) => Refuse();
    public bool TriggerScenerySound(string sceneryKey, string sample, bool loop) => Refuse();
    public bool TriggerVehicleAssetSound(string assetKuid, string trigger,
        string sourceKey) => Refuse();
    public bool PlayJunctionPass(string junctionKey, float speedKmh) => Refuse();
    public bool PlayCouplingSlack(string memberStableKey, int variant,
        CompiledTriggerImpactKey83 impact) => Refuse();
    public bool PortalEnter(string trainStableKey, string portalStableKey,
        string direction) => Refuse();
    public bool TurntableCommand(string turntableKey, string method, bool stop) => Refuse();
    public void Log(string message) { }
}

/// <summary>Counters exposed to host evidence (`compiled-triggers-host.json`) and the fixture.
/// PythonDispatches is structural: this owner has no interpreter call path, so it must be 0
/// for every mode and is asserted by acceptance.</summary>
public sealed record CompiledTriggerCounters83(
    long Enqueued, long Delivered, long Rejected, long SoundEvents, long SoundScriptEvents,
    long HornEvents, long BellEvents, long SceneryEvents, long VehicleAssetEvents,
    long JunctionPassEvents, long CouplingSlackEvents, long PortalEvents,
    long TurntableCommandsIn, long TurntableCommandsOut, long DuplicateImpactsSuppressed,
    long LoopRetirements, long OneShotRetirements, long CooldownSuppressions,
    long GenericHornRefusals, long PortalIdentityRefusals, long DeviceRefusals,
    long TurntableBindingRebuilds, long TurntableBindingInstalls, long Ticks,
    long PythonDispatches, long OffRejections, long HostRefusals, long HornLatencySamples,
    double HornLatencyLastSeconds);

/// <summary>The shared typed trigger owner. Experimental M7 producers remain
/// opt-in; an explicitly bound in-process native bell owner needs no environment switch.</summary>
public sealed partial class CompiledTriggerRuntime83 : IDisposable
{
    public const string EnvOptIn = "TRAINZLAB_COMPILED_TRIGGERS";
    public const string EnvDiff = "TRAINZLAB_COMPILED_TRIGGERS_DIFF";
    public const int MaxQueue = 4096;
    public const int MaxDeliveriesPerTick = 512;
    public const int MaxTurntableCommandsPerFrame = 8;
    public const float ClampedMaxDt = .25f;
    public const float SlackCooldownSeconds = .2f;
    public const float HornRetriggerSeconds = .75f;

    public static string RequestedMode { get; } = ParseMode(
        Environment.GetEnvironmentVariable(EnvOptIn));

    private static string? fixtureForcedMode;

    /// <summary>Fixture seam only: lets the headless differential exercise the laws while
    /// proving the default-OFF gate in the same process. Never called by production code.</summary>
    internal static void ForceActiveForFixture(string mode) => fixtureForcedMode = mode;

    public static bool Requested => fixtureForcedMode is not null
        ? fixtureForcedMode != "off" : RequestedMode != "off";

    private static string ParseMode(string? raw)
    {
        string value = (raw ?? "").Trim().ToLowerInvariant();
        switch (value)
        {
            case "" or "0" or "off" or "false" or "no":
                return "off";
            case "1" or "on" or "true" or "yes" or "verify":
                return "verify";
            case "own" or "compiled" or "normal":
                return "own";
            default:
                Console.Error.WriteLine("compiled-triggers: unknown " + EnvOptIn +
                    " value '" + raw + "'; compiled trigger owner stays OFF.");
                return "off";
        }
    }

    private sealed class Entry
    {
        public required CompiledTriggerEvent83 Event;
        public bool Delivered;
        public bool Retired;
    }

    private readonly bool inProcessOwned137;
    private bool Enabled137=>inProcessOwned137||Requested;
    /// <summary>One actual in-process host owns its runtime independent of the
    /// legacy experimental opt-in. No global environment/fixture switch changes.</summary>
    public static CompiledTriggerRuntime83 CreateInProcess137(ICompiledTriggerHost83 host)
    {
        ArgumentNullException.ThrowIfNull(host);
        if(host is NullCompiledTriggerHost83)throw new InvalidOperationException("An in-process trigger owner requires its actual bound host.");
        return new(host,true);
    }
    private readonly ICompiledTriggerHost83 host;
    private readonly List<Entry> queue = [];
    private readonly HashSet<string> impactsSeen = new(StringComparer.Ordinal);
    private readonly Dictionary<string, float> slackCooldown = new(StringComparer.Ordinal);
    private readonly Dictionary<string, float> hornActive = new(StringComparer.Ordinal);
    private readonly Dictionary<string, bool> bellState = new(StringComparer.Ordinal);
    private readonly List<string> turntableBindings = [];
    private readonly HashSet<string> activeLoops = new(StringComparer.Ordinal);
    private readonly List<CompiledTriggerEvent83> turntablePending = [];
    private double audioClock;
    private ulong sequence;
    private bool disposed;
    private bool turntableBoundOnce;
    private bool turntableDrainedThisFrame;

    private long enqueued, delivered, rejected, soundEvents, soundScriptEvents, hornEvents,
        bellEvents, sceneryEvents, vehicleAssetEvents, junctionPassEvents, couplingSlackEvents,
        portalEvents, turntableCommandsIn, turntableCommandsOut, duplicateImpactsSuppressed,
        loopRetirements, oneShotRetirements, cooldownSuppressions, genericHornRefusals,
        portalIdentityRefusals, deviceRefusals, turntableBindingRebuilds,
        turntableBindingInstalls, ticks, offRejections, hostRefusals, hornLatencySamples;
    private double hornLatencyLastSeconds = double.NaN;

    public CompiledTriggerRuntime83(ICompiledTriggerHost83? host = null):this(host??new NullCompiledTriggerHost83(),false) { }
    private CompiledTriggerRuntime83(ICompiledTriggerHost83 host,bool inProcessOwned)
    {
        inProcessOwned137=inProcessOwned;
        this.host = host;
        audioClock = this.host.ClockSeconds;
    }

    public double AudioClock => audioClock;
    public int QueueCount => queue.Count;
    public int TurntablePendingCount => turntablePending.Count;
    public IReadOnlyList<string> TurntableBindings => turntableBindings.ToArray();
    public long PythonDispatches => 0; // structural: no interpreter path exists here.
    public double HornLatencyLastSeconds => hornLatencyLastSeconds;
    public long HornLatencySamples => hornLatencySamples;

    public CompiledTriggerCounters83 Counters => new(enqueued, delivered, rejected,
        soundEvents, soundScriptEvents, hornEvents, bellEvents, sceneryEvents,
        vehicleAssetEvents, junctionPassEvents, couplingSlackEvents, portalEvents,
        turntableCommandsIn, turntableCommandsOut, duplicateImpactsSuppressed,
        loopRetirements, oneShotRetirements, cooldownSuppressions, genericHornRefusals,
        portalIdentityRefusals, deviceRefusals, turntableBindingRebuilds,
        turntableBindingInstalls, ticks, PythonDispatches, offRejections, hostRefusals,
        hornLatencySamples, hornLatencyLastSeconds);

    /// <summary>Resolve an SND-04 horn mapping without a generic fallback. Order: the driven
    /// cab vehicle's own mapping, then the consist mapping, then a named refusal.</summary>
    public string? ResolveHorn(string drivenCabKey,
        IReadOnlyDictionary<string, string>? vehicleHorns, string? consistHorn)
    {
        if (!string.IsNullOrWhiteSpace(drivenCabKey) && vehicleHorns is not null &&
            vehicleHorns.TryGetValue(drivenCabKey, out string? driven) &&
            !string.IsNullOrWhiteSpace(driven))
            return driven;
        if (!string.IsNullOrWhiteSpace(consistHorn)) return consistHorn;
        genericHornRefusals++;
        host.Log("compiled-triggers: horn refused; no driven-cab or consist mapping " +
            "(no generic horn_loco substitution).");
        return null;
    }

    /// <summary>Enqueue one typed trigger event. Returns false for every refusal (the caller's
    /// reference path then stays authoritative in verify mode).</summary>
    public bool Enqueue(CompiledTriggerEvent83 trigger)
    {
        ArgumentNullException.ThrowIfNull(trigger);
        if (!Requested&&!(inProcessOwned137&&trigger.Kind==CompiledTriggerKind83.Bell&&trigger.Owner=="Train.SetBellState")) { offRejections++; return false; }
        if (disposed) throw new ObjectDisposedException(nameof(CompiledTriggerRuntime83));
        if (queue.Count >= MaxQueue) { rejected++; return false; }
        if (!Validate(trigger, out string refusal))
        {
            rejected++;
            deviceRefusals += trigger.IsAudioKind && !host.AudioDeviceReady ? 1 : 0;
            host.Log("compiled-triggers: refused " + trigger.Kind + ": " + refusal);
            return false;
        }
        if (trigger.IsCouplingSlack && trigger.ImpactKey is { } impact)
        {
            // SND-06 one physical impact => one event, whichever producer reaches us first.
            if (!impactsSeen.Add(impact.Canonical))
            {
                duplicateImpactsSuppressed++;
                return false;
            }
        }
        var entry = new Entry
        {
            Event = trigger with
            {
                Sequence = ++sequence,
                DueClock = trigger.DueClock > 0 ? trigger.DueClock : audioClock,
            },
        };
        queue.Add(entry);
        enqueued++;
        return true;
    }

    private bool Validate(CompiledTriggerEvent83 trigger, out string refusal)
    {
        refusal = "";
        switch (trigger.Kind)
        {
            case CompiledTriggerKind83.Sound:
            case CompiledTriggerKind83.SoundScript:
                if (string.IsNullOrWhiteSpace(trigger.Name))
                { refusal = "sound event needs a name"; return false; }
                if (trigger.Loop && trigger.OneShot)
                { refusal = "loop and one-shot are mutually exclusive"; return false; }
                if (!host.AudioDeviceReady)
                { refusal = "audio device unavailable (SND-13)"; return false; }
                return true;
            case CompiledTriggerKind83.Horn:
                if (string.IsNullOrWhiteSpace(trigger.Name))
                { refusal = "horn event needs the resolved hornsound id"; return false; }
                if (trigger.Name.Equals("horn_loco", StringComparison.OrdinalIgnoreCase))
                { refusal = "generic horn_loco is never a typed horn event"; return false; }
                if (string.IsNullOrWhiteSpace(trigger.SourceStableKey))
                { refusal = "horn event needs a stable consist key"; return false; }
                return true;
            case CompiledTriggerKind83.Bell:
                if (string.IsNullOrWhiteSpace(trigger.SourceStableKey))
                { refusal = "bell event needs a stable consist key"; return false; }
                return true;
            case CompiledTriggerKind83.ScenerySound:
                if (string.IsNullOrWhiteSpace(trigger.SourceStableKey) ||
                    string.IsNullOrWhiteSpace(trigger.Name))
                { refusal = "scenery sound needs scenery key + sample"; return false; }
                if (trigger.Loop && trigger.OneShot)
                { refusal = "loop and one-shot are mutually exclusive"; return false; }
                return true;
            case CompiledTriggerKind83.VehicleAssetSound:
                if (string.IsNullOrWhiteSpace(trigger.AssetKuid) ||
                    string.IsNullOrWhiteSpace(trigger.Trigger))
                { refusal = "vehicle asset sound needs asset kuid + trigger"; return false; }
                return true;
            case CompiledTriggerKind83.JunctionPass:
                if (string.IsNullOrWhiteSpace(trigger.SourceStableKey))
                { refusal = "junction pass needs a stable junction key"; return false; }
                return true;
            case CompiledTriggerKind83.CouplingSlack:
                if (trigger.ImpactKey is not { } key || !key.IsValid)
                { refusal = "coupling slack needs a valid ImpactKey (stable pair + contact)"; return false; }
                if (string.IsNullOrWhiteSpace(trigger.SourceStableKey))
                { refusal = "coupling slack needs the stable member key"; return false; }
                return true;
            case CompiledTriggerKind83.PortalPassage:
                if (!IsStablePortalKey(trigger.DestStableKey))
                { portalIdentityRefusals++; refusal = "portal passage needs a stable authoring portal key" +
                    " (positional/list-index keys are refused)"; return false; }
                if (!IsStableTrainKey(trigger.SourceStableKey))
                { portalIdentityRefusals++; refusal = "portal passage needs a stable train key"; return false; }
                return true;
            case CompiledTriggerKind83.TurntableCommand:
                if (string.IsNullOrWhiteSpace(trigger.SourceStableKey))
                { refusal = "turntable command needs a stable turntable key"; return false; }
                if (string.IsNullOrWhiteSpace(trigger.TurntableMethod))
                { refusal = "turntable command needs the requested method"; return false; }
                return true;
            case CompiledTriggerKind83.TrackTrigger:
                if (string.IsNullOrWhiteSpace(trigger.Name))
                { refusal = "track trigger needs its route event name"; return false; }
                return true;
            default:
                refusal = "unknown trigger kind";
                return false;
        }
    }

    /// <summary>Positional keys are forbidden: only authoring ids/KUIDs are stable. A bare
    /// integer is exactly the old list index and is refused fail-closed.</summary>
    public static bool IsStablePortalKey(string? key) =>
        !string.IsNullOrWhiteSpace(key) &&
        !int.TryParse(key, out _) &&
        !key.TrimStart().StartsWith("index:", StringComparison.OrdinalIgnoreCase) &&
        !key.TrimStart().StartsWith("portal-index:", StringComparison.OrdinalIgnoreCase);

    public static bool IsStableTrainKey(string? key) =>
        !string.IsNullOrWhiteSpace(key) && !int.TryParse(key, out _) &&
        !key.TrimStart().StartsWith("index:", StringComparison.OrdinalIgnoreCase);

    /// <summary>Install the seven original turntable host bindings once. Re-installing the same
    /// set is a no-op; a changed state generation rebuilds and is counted.</summary>
    public bool InstallTurntableBindings(IReadOnlyList<string> bindingHosts)
    {
        ArgumentNullException.ThrowIfNull(bindingHosts);
        if (!Requested) { offRejections++; return false; }
        if (bindingHosts.Count == 0) { rejected++; return false; }
        bool same = bindingHosts.Count == turntableBindings.Count &&
            bindingHosts.SequenceEqual(turntableBindings, StringComparer.Ordinal);
        if (turntableBoundOnce && same) return false;
        if (turntableBoundOnce) turntableBindingRebuilds++;
        else turntableBindingInstalls++;
        turntableBindings.Clear();
        turntableBindings.AddRange(bindingHosts);
        turntableBoundOnce = true;
        return true;
    }

    public bool EnqueueTurntable(string turntableKey, string method, bool stop = false)
    {
        if (!Requested) { offRejections++; return false; }
        if (string.IsNullOrWhiteSpace(turntableKey) || string.IsNullOrWhiteSpace(method))
        { rejected++; return false; }
        foreach (CompiledTriggerEvent83 pending in turntablePending)
            if (pending.SourceStableKey == turntableKey &&
                pending.TurntableMethod == method && pending.TurntableStop == stop)
                return false; // one typed command per requested action
        var trigger = new CompiledTriggerEvent83(0, CompiledTriggerKind83.TurntableCommand,
            turntableKey, Name: method, TurntableMethod: method, TurntableStop: stop);
        if (!Validate(trigger, out _)) { rejected++; return false; }
        turntablePending.Add(trigger);
        turntableCommandsIn++;
        return true;
    }

    /// <summary>Advance the one shared audio clock and deliver everything due. Loop events stay
    /// active; one-shots retire; cooldowns and the horn voice policy are applied here.</summary>
    public int Advance(double dt)
    {
        if (!Enabled137) { offRejections++; return 0; }
        if (disposed) throw new ObjectDisposedException(nameof(CompiledTriggerRuntime83));
        if (!double.IsFinite(dt) || dt < 0)
            throw new InvalidDataException("compiled-triggers: invalid dt " + dt);
        float clamped = (float)Math.Min(dt, ClampedMaxDt);
        audioClock += clamped;
        ticks++;
        turntableDrainedThisFrame = false;
        int deliveredThisTick = 0;
        foreach (Entry entry in queue.ToArray())
        {
            if (entry.Delivered || entry.Retired) continue;
            if (deliveredThisTick >= MaxDeliveriesPerTick) break;
            if (entry.Event.DueClock > audioClock) continue;
            Deliver(entry);
            deliveredThisTick++;
        }
        queue.RemoveAll(entry => entry.Retired);
        DrainTurntableFrame();
        return deliveredThisTick;
    }

    private void Deliver(Entry entry)
    {
        CompiledTriggerEvent83 trigger = entry.Event;
        bool ok = trigger.Kind switch
        {
            CompiledTriggerKind83.Sound => trigger.Stop
                ? host.StopSound(trigger.Name, trigger.SourceStableKey)
                : host.StartSound(trigger.Name, trigger.SourceStableKey, trigger.Gain,
                    trigger.Loop, "raw", trigger.AssetKuid),
            CompiledTriggerKind83.SoundScript => trigger.Stop
                ? host.StopSound(trigger.Name, trigger.SourceStableKey)
                : host.StartSound(trigger.Name, trigger.SourceStableKey, trigger.Gain,
                    trigger.Loop, "sound-script", trigger.AssetKuid),
            CompiledTriggerKind83.Horn => DeliverHorn(trigger),
            CompiledTriggerKind83.Bell => DeliverBell(trigger),
            CompiledTriggerKind83.ScenerySound => host.TriggerScenerySound(
                trigger.SourceStableKey, trigger.Name, trigger.Loop),
            CompiledTriggerKind83.VehicleAssetSound => host.TriggerVehicleAssetSound(
                trigger.AssetKuid ?? "", trigger.Trigger ?? "", trigger.SourceStableKey),
            CompiledTriggerKind83.JunctionPass => host.PlayJunctionPass(
                trigger.SourceStableKey, trigger.Amount),
            CompiledTriggerKind83.CouplingSlack => DeliverSlack(trigger),
            CompiledTriggerKind83.PortalPassage => host.PortalEnter(trigger.SourceStableKey,
                trigger.DestStableKey, trigger.Direction),
            CompiledTriggerKind83.TurntableCommand => host.TurntableCommand(
                trigger.SourceStableKey, trigger.TurntableMethod, trigger.TurntableStop),
            _ => false,
        };
        // SND-13: refusals are receipts, not silent drops.
        if (!ok && trigger.IsAudioKind) deviceRefusals += host.AudioDeviceReady ? 0 : 1;
        if (!ok) { hostRefusals++; rejected++; entry.Retired = true; return; }
        entry.Delivered = true;
        delivered++;
        switch (trigger.Kind)
        {
            case CompiledTriggerKind83.Sound: soundEvents++; break;
            case CompiledTriggerKind83.SoundScript: soundScriptEvents++; break;
            case CompiledTriggerKind83.Horn: hornEvents++; break;
            case CompiledTriggerKind83.Bell: bellEvents++; break;
            case CompiledTriggerKind83.ScenerySound: sceneryEvents++; break;
            case CompiledTriggerKind83.VehicleAssetSound: vehicleAssetEvents++; break;
            case CompiledTriggerKind83.JunctionPass: junctionPassEvents++; break;
            case CompiledTriggerKind83.CouplingSlack: couplingSlackEvents++; break;
            case CompiledTriggerKind83.PortalPassage: portalEvents++; break;
        }
        if (trigger.Loop && trigger.OneShot)
        {
            // validated earlier; unreachable, kept as a defensive law statement.
            oneShotRetirements++;
        }
        if (trigger.Loop && !trigger.Stop)
        {
            // Loop stays active until an explicit stop/off event retires it.
            activeLoops.Add(trigger.Name);
            checkpointLoops83[CheckpointLoopKey83(trigger.Name,trigger.SourceStableKey)]=trigger;
            loopRetirements++;
            entry.Retired = true;
        }
        else if (trigger.Stop)
        {
            activeLoops.Remove(trigger.Name);
            checkpointLoops83.Remove(CheckpointLoopKey83(trigger.Name,trigger.SourceStableKey));
            if(checkpointLoops83.Values.Any(loop=>loop.Name==trigger.Name))activeLoops.Add(trigger.Name);
            oneShotRetirements++;
            entry.Retired = true;
        }
        else if (trigger.OneShot || !trigger.Loop)
        {
            oneShotRetirements++;
            entry.Retired = true;
        }
    }

    private bool DeliverHorn(CompiledTriggerEvent83 trigger)
    {
        hornLatencySamples++;
        hornLatencyLastSeconds = audioClock - trigger.DueClock;
        if (hornActive.TryGetValue(trigger.SourceStableKey, out float active) &&
            audioClock - active < HornRetriggerSeconds)
        { cooldownSuppressions++; return false; }
        hornActive[trigger.SourceStableKey] = (float)audioClock;
        return host.StartHorn(trigger.SourceStableKey, trigger.Name, trigger.SourceStableKey);
    }

    private bool DeliverBell(CompiledTriggerEvent83 trigger)
    {
        bool on = !trigger.Stop && trigger.Name != "off";
        if (bellState.TryGetValue(trigger.SourceStableKey, out bool state) && state == on)
        { cooldownSuppressions++; return false; }
        bool existed=bellState.ContainsKey(trigger.SourceStableKey);
        // The real Window reconciler reads this state during SetBell. Publish
        // before invoking it, but never retain success when the host refuses.
        bellState[trigger.SourceStableKey] = on;
        try
        {
            if(host.SetBell(trigger.SourceStableKey,on))return true;
        }
        catch
        {
            if(existed)bellState[trigger.SourceStableKey]=state;else bellState.Remove(trigger.SourceStableKey);
            throw;
        }
        if(existed)bellState[trigger.SourceStableKey]=state;else bellState.Remove(trigger.SourceStableKey);
        return false;
    }

    private bool DeliverSlack(CompiledTriggerEvent83 trigger)
    {
        CompiledTriggerImpactKey83 impact = trigger.ImpactKey!;
        if (slackCooldown.TryGetValue(impact.Canonical, out float last) &&
            audioClock - last < SlackCooldownSeconds)
        { cooldownSuppressions++; return false; }
        slackCooldown[impact.Canonical] = (float)audioClock;
        return host.PlayCouplingSlack(trigger.SourceStableKey, trigger.Variant, impact);
    }

    private void DrainTurntableFrame()
    {
        if (turntableDrainedThisFrame) return;
        turntableDrainedThisFrame = true;
        int deliveredThisFrame = 0;
        foreach (CompiledTriggerEvent83 command in turntablePending.ToArray())
        {
            if (deliveredThisFrame >= MaxTurntableCommandsPerFrame) break;
            bool ok = host.TurntableCommand(command.SourceStableKey,
                command.TurntableMethod, command.TurntableStop);
            turntableCommandsOut++;
            turntablePending.Remove(command);
            if (ok) deliveredThisFrame++;
            else hostRefusals++;
        }
    }

    /// <summary>Explicit loop/one-shot state for a named sound instance (SND-02/14).</summary>
    public bool IsLoopActive(string id) => activeLoops.Contains(id);

    /// <summary>M1.1 queue adapter: map a direct engine event (major/minor packet) onto a typed
    /// trigger without changing the M1 queue. Returns false for majors with no trigger mapping
    /// so the caller's reference reply path stays authoritative.</summary>
    public bool TryEnqueueRuleEvent(CompiledRuleEvent83 delivery, string sourceStableKey,
        string destStableKey = "", bool loop = false, bool oneShot = false)
    {
        ArgumentNullException.ThrowIfNull(delivery);
        CompiledTriggerKind83? kind = (delivery.Major, delivery.Minor) switch
        {
            ("Sound", "Play") => CompiledTriggerKind83.Sound,
            ("Sound", "Script") => CompiledTriggerKind83.SoundScript,
            ("Train", "SoundHorn") => CompiledTriggerKind83.Horn,
            ("Train", "SetBellState") => CompiledTriggerKind83.Bell,
            ("Scenery", "Sound") => CompiledTriggerKind83.ScenerySound,
            _ => null,
        };
        if (kind is not { } mapped) return false;
        return Enqueue(new CompiledTriggerEvent83(0, mapped, sourceStableKey,
            DestStableKey: destStableKey, Name: delivery.Minor, Loop: loop,
            OneShot: oneShot));
    }

    public void ResetTurntableFrame() => turntableDrainedThisFrame = false;

    public void Dispose() => disposed = true;
}
