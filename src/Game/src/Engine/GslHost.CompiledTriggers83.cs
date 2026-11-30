namespace TrainzLab.Engine;

/// <summary>M7 stage-2 host seam (staged, unapplied). Mirrors the M2.2 rule seam: default OFF
/// allocates nothing (`CompiledTriggerRuntime83.Requested` gates Ensure before any object is
/// created); when verify/own is set the runtime is attached lazily on the first tick after the
/// M4/M5 hooks, observes the same M1.1 posted-router deliveries (no second queue), advances on
/// the single authoritative clock, and writes optional evidence under
/// TRAINZLAB_COMPILED_TRIGGERS_DIR.
///
/// This file only adds the seam + the typed bridge the slack/portal producers call. It never
/// edits the M1.1 queue, the Python host or the existing owners; owner behaviour is reached
/// through the window binder (TrainzLabWindow.CompiledTriggers83.cs).</summary>
public sealed partial class GslHost
{
    public const string CompiledTriggersDirectoryVariable = "TRAINZLAB_COMPILED_TRIGGERS_DIR";
    public const string CompiledTriggersEvidenceName = "compiled-triggers-host.json";

    private CompiledTriggerRuntime83? compiledTriggers83;
    private ICompiledTriggerHost83? compiledTriggerHost83;
    private bool compiledTriggersInit83;
    private ulong compiledTriggersObserved83;
    private double compiledTriggersLastClock83;
    private long compiledTriggerTicked83, compiledTriggerFed83, compiledTriggerMissed83;
    private long compiledTriggerClockRewinds83, compiledTriggerRefusals83;
    private long compiledTriggerFaults83;
    private long compiledTriggerJunctionPending83;
    private long compiledTriggerTurntableDrains83;
    private long compiledTriggerTurntableAccepted83;
    private long compiledTriggerTurntableUnknown83;
    private Dictionary<string, Queue<string>> compiledTriggerJunctionTrains83 =
        new(StringComparer.Ordinal);

    public static bool CompiledTriggersRequested => CompiledTriggerRuntime83.Requested;
    public bool CompiledTriggersAttached => compiledTriggers83 is not null;
    public long CompiledTriggersTicked => compiledTriggerTicked83;
    public long CompiledTriggersFed => compiledTriggerFed83;
    public long CompiledTriggersMissed => compiledTriggerMissed83;
    public long CompiledTriggersClockRewinds => compiledTriggerClockRewinds83;
    public long CompiledTriggersRefusals => compiledTriggerRefusals83;
    public long CompiledTriggersFaults => compiledTriggerFaults83;
    public long CompiledTriggersJunctionPending => compiledTriggerJunctionPending83;
    public long CompiledTriggersTurntableDrains => compiledTriggerTurntableDrains83;
    public long CompiledTriggersTurntableAccepted => compiledTriggerTurntableAccepted83;
    public long CompiledTriggersTurntableUnknown => compiledTriggerTurntableUnknown83;
    public int CompiledTriggersTurntableBindings =>
        compiledTriggers83?.TurntableBindings.Count ?? 0;
    /// <summary>Structural: the compiled trigger owner has no interpreter call path.</summary>
    public long CompiledTriggersPythonDispatches => 0;

    /// <summary>Attach one runtime to the actual Window/audio binder. Legacy
    /// experimental OFF remains inert; native direct hosts require their live world.</summary>
    public CompiledTriggerRuntime83? EnsureCompiledTriggers(ICompiledTriggerHost83 host)
    {
        if (!CompiledTriggerRuntime83.Requested&&!IsInProcess83) return null;
        ArgumentNullException.ThrowIfNull(host);
        if(IsInProcess83&&(!Available||NativeServiceWorld is null))
            throw new InvalidOperationException("The actual in-process trigger host/world is not bound.");
        if (compiledTriggersInit83)
        {
            if(!ReferenceEquals(compiledTriggerHost83,host))
                throw new InvalidOperationException("Retain the single bound trigger/audio host.");
            return compiledTriggers83??throw new InvalidOperationException("Trigger initialization lost its live owner.");
        }
        // Existing owners above must survive quiescent detached-candidate
        // preparation. FIRST attachment still needs an installed native world;
        // UI bell demand separately requires that world on every request.
        if(IsInProcess83&&NativeServiceWorld!.NativeWorld is null)
            throw new InvalidOperationException("The actual in-process trigger world is not live.");
        var runtime=IsInProcess83?CompiledTriggerRuntime83.CreateInProcess137(host):new CompiledTriggerRuntime83(host);
        if(CompiledTriggerRuntime83.Requested)runtime.InstallTurntableBindings(TurntableBindingKeys83());
        // Publish only after validation/construction, so a wrong/null host does
        // not poison the one-owner initialization latch.
        compiledTriggerHost83 = host;
        compiledTriggers83 = runtime;
        compiledTriggersInit83 = true;
        // Producer bridge: slack/portal owners call these typed sinks instead of creating a
        // second queue. The bridge is inert (single null check) unless the runtime is attached.
        if(CompiledTriggerRuntime83.Requested)
        {
        CompiledTriggerBridge83.Owner143 = this;
        CompiledTriggerBridge83.CouplingImpact = (memberA, memberB, variant, contactToken) =>
        {
            if (!CompiledTriggerImpactKey83.TryCreate(memberA, memberB, contactToken,
                out CompiledTriggerImpactKey83? key) || key is null) return;
            if (!compiledTriggers83.Enqueue(new CompiledTriggerEvent83(0,
                CompiledTriggerKind83.CouplingSlack, memberA, Variant: variant,
                ImpactKey: key, Name: "fx_slack" + variant))) compiledTriggerRefusals83++;
        };
        CompiledTriggerBridge83.PortalPassage = (trainKey, portalKey, direction) =>
        {
            if (!compiledTriggers83.Enqueue(new CompiledTriggerEvent83(0,
                CompiledTriggerKind83.PortalPassage, trainKey,
                DestStableKey: portalKey, Direction: direction))) compiledTriggerRefusals83++;
        };
        CompiledTriggerBridge83.JunctionPass = (trainKey, junctionKey, speedKmh) =>
        {
            EnqueueCompiledJunctionPass(trainKey, junctionKey, speedKmh);
        };
        }
        DebugLog.Add(DebugSeverity.Info, "compiled-triggers", "compiled-triggers: attached (" +
            (IsInProcess83?"in-process-native":CompiledTriggerRuntime83.RequestedMode) + "); " +
            compiledTriggers83.TurntableBindings.Count + " turntable bindings installed");
        return compiledTriggers83;
    }

    private IReadOnlyList<string> TurntableBindingKeys83() =>
        Turntables is { } network
            ? network.Tables.Select(table => "turntable:" +
                table.Record.RecordOffset.ToString(System.Globalization.CultureInfo.InvariantCulture))
                .ToArray()
            : Array.Empty<string>();

    /// <summary>Observe this tick's M1.1 deliveries through the typed adapter (no second queue),
    /// then advance the shared clock. Called from the M7 window hook immediately after
    /// TickCompiledSessions (M4/M5), inside the same suspended guard.</summary>
    public void TickCompiledTriggers(ICompiledTriggerHost83 host)
    {
        CompiledTriggerRuntime83? runtime = EnsureCompiledTriggers(host);
        if (runtime is null) return;
        if (!_available) return;
        try
        {
            if (NativePostedRouter is { } router)
            {
                if (router.Sequence > compiledTriggersObserved83)
                {
                    var deliveries = router.Pending
                        .Where(delivery => delivery.Sequence > compiledTriggersObserved83)
                        .ToArray();
                    foreach (var delivery in deliveries)
                        if (runtime.TryEnqueueRuleEvent(new CompiledRuleEvent83(
                            delivery.Sequence, delivery.Message.Source,
                            delivery.Message.Destination, delivery.Message.Major,
                            delivery.Message.Minor), "route:" + delivery.Message.Major))
                            compiledTriggerFed83++;
                    ulong expected = router.Sequence - compiledTriggersObserved83;
                    if ((ulong)deliveries.Length != expected) compiledTriggerMissed83++;
                    compiledTriggersObserved83 = router.Sequence;
                }
                else if (router.Sequence < compiledTriggersObserved83)
                {
                    compiledTriggersObserved83 = router.Sequence;
                    compiledTriggerClockRewinds83++;
                }
            }
            double clock = LastAuthoritativeSubmittedClock;
            double dt = clock - compiledTriggersLastClock83;
            if (dt < 0)
            {
                compiledTriggerClockRewinds83++;
                compiledTriggersLastClock83 = clock;
            }
            else
            {
                int delivered = runtime.Advance(dt);
                if (delivered >= 0) compiledTriggersLastClock83 = clock;
                compiledTriggerTicked83++;
            }
            if (compiledTriggerTicked83 % 120 == 0) FlushCompiledTriggersEvidence();
        }
        catch (Exception error)
        {
            compiledTriggerFaults83++;
            Console.Error.WriteLine("compiled-triggers: tick failed: " + error.Message);
        }
    }

    public bool EnqueueCompiledTurntableCommand(int offset, string method, int stop) =>
        compiledTriggers83?.EnqueueTurntable("turntable:" + offset, method, stop != 0) == true;

    /// <summary>Stable-key portal entry for the typed owner: resolve the live train by its
    /// native identity (never by list index), then reuse the existing GslHost.PortalEnter.</summary>
    public bool PortalEnterByStableKey(string trainStableKey, string portalStableKey,
        string direction)
    {
        if (string.IsNullOrWhiteSpace(portalStableKey) ||
            !CompiledTriggerRuntime83.IsStablePortalKey(portalStableKey)) return false;
        if (NativeServiceWorld is not { } world) return false;
        for (int index = 0; index < world.Trains.Count; index++)
        {
            Train train = world.Trains[index];
            string stable = "native-train:" + train.NativeIdentity.ToString(
                System.Globalization.CultureInfo.InvariantCulture);
            if (!string.Equals(stable, trainStableKey, StringComparison.Ordinal)) continue;
            PortalEnter(index);
            return true;
        }
        return false;
    }

    /// <summary>Junction adapter: the typed envelope keeps the junction authoring key and
    /// the train stable key. The runtime host contract passes only (junctionKey, speed), so
    /// the seam queues the matching train key in arrival order; the binder pops it when the
    /// typed delivery is played. Nothing is inferred from a list index.</summary>
    public bool EnqueueCompiledJunctionPass(string trainStableKey, string junctionKey,
        float speedKmh)
    {
        if (compiledTriggers83 is null || string.IsNullOrWhiteSpace(trainStableKey) ||
            string.IsNullOrWhiteSpace(junctionKey)) return false;
        if (!compiledTriggerJunctionTrains83.TryGetValue(junctionKey, out var queue))
            compiledTriggerJunctionTrains83[junctionKey] = queue = new Queue<string>();
        // Reserve before the typed event is admitted, then append only on success.
        // A rejected new event must not dequeue an older train awaiting playback.
        queue.EnsureCapacity(queue.Count+1);
        if (!compiledTriggers83.Enqueue(new CompiledTriggerEvent83(0,
            CompiledTriggerKind83.JunctionPass, junctionKey, DestStableKey: trainStableKey,
            Amount: speedKmh)))
        {
            compiledTriggerRefusals83++;
            return false;
        }
        queue.Enqueue(trainStableKey);
        compiledTriggerJunctionPending83++;
        return true;
    }

    public bool TryTakeCompiledJunctionTrainKey(string junctionKey, out string trainKey)
    {
        trainKey = "";
        if (compiledTriggerJunctionTrains83.TryGetValue(junctionKey, out var queue) &&
            queue.Count > 0) { trainKey = queue.Peek(); return true; }
        return false;
    }

    public void CompleteCompiledJunctionPass(string junctionKey)
    {
        if (compiledTriggerJunctionTrains83.TryGetValue(junctionKey, out var queue) &&
            queue.Count > 0) { queue.Dequeue(); compiledTriggerJunctionPending83--; }
    }

    /// <summary>Turntable adapter counters: the existing window owner drains the same
    /// typed command queue; the drain result is published back here for evidence.</summary>
    public void NoteCompiledTurntableDrain(int drained, int accepted, int unknown)
    {
        compiledTriggerTurntableDrains83 += drained;
        compiledTriggerTurntableAccepted83 += accepted;
        compiledTriggerTurntableUnknown83 += unknown;
    }

    /// <summary>Reinstall the seven typed turntable bindings once per state generation;
    /// the runtime reports installs/rebuilds and is a no-op when the set is unchanged.</summary>
    public void RefreshCompiledTriggerTurntableBindings()
    {
        compiledTriggers83?.InstallTurntableBindings(TurntableBindingKeys83());
    }

    public void FlushCompiledTriggersEvidence()
    {
        string? directory = Environment.GetEnvironmentVariable(
            CompiledTriggersDirectoryVariable);
        if (string.IsNullOrWhiteSpace(directory) || compiledTriggers83 is null) return;
        try
        {
            Directory.CreateDirectory(directory);
            CompiledTriggerCounters83 counters = compiledTriggers83.Counters;
            var report = new System.Collections.Generic.Dictionary<string, object?>
            {
                ["schema"] = "avd-m7-compiled-triggers-host/1",
                ["utc"] = DateTime.UtcNow.ToString("O"),
                ["attached"] = CompiledTriggersAttached,
                ["requestedMode"] = CompiledTriggerRuntime83.RequestedMode,
                ["clock"] = LastAuthoritativeSubmittedClock,
                ["ticked"] = compiledTriggerTicked83,
                ["fedFromM1"] = compiledTriggerFed83,
                ["missedDeliveries"] = compiledTriggerMissed83,
                ["clockRewinds"] = compiledTriggerClockRewinds83,
                ["refusals"] = compiledTriggerRefusals83,
                ["faults"] = compiledTriggerFaults83,
                ["pythonDispatches"] = 0L,
                ["deviceReady"] = compiledTriggerHost83?.AudioDeviceReady ?? false,
                ["counters"] = counters,
                ["junctionPending"] = compiledTriggerJunctionPending83,
                ["turntableDrains"] = compiledTriggerTurntableDrains83,
                ["turntableAccepted"] = compiledTriggerTurntableAccepted83,
                ["turntableUnknown"] = compiledTriggerTurntableUnknown83,
                ["turntableBindings"] = compiledTriggers83.TurntableBindings,
            };
            string json = System.Text.Json.JsonSerializer.Serialize(report,
                new System.Text.Json.JsonSerializerOptions { WriteIndented = true });
            string temp = Path.Combine(directory, CompiledTriggersEvidenceName + ".tmp");
            File.WriteAllText(temp, json);
            File.Move(temp, Path.Combine(directory, CompiledTriggersEvidenceName),
                overwrite: true);
        }
        catch (Exception error)
        {
            Console.Error.WriteLine("compiled-triggers: evidence flush failed: " +
                error.Message);
        }
    }

    public void DisposeCompiledTriggers()
    {
        FlushCompiledTriggersEvidence();
        // Old-host retirement must not clear a newer host's optional bridge.
        if(ReferenceEquals(CompiledTriggerBridge83.Owner143,this))
        {
            CompiledTriggerBridge83.CouplingImpact = null;
            CompiledTriggerBridge83.PortalPassage = null;
            CompiledTriggerBridge83.JunctionPass = null;
            CompiledTriggerBridge83.Owner143 = null;
        }
        compiledTriggers83?.Dispose();
        compiledTriggers83 = null;
        compiledTriggerHost83 = null;
        compiledTriggersInit83 = false;
        compiledTriggersObserved83 = 0;
        compiledTriggersLastClock83 = 0;
    }
}

/// <summary>Typed producer bridge: the existing slack and portal producers call this static
/// sink instead of constructing events themselves. OFF/unattached = one null check, no
/// allocation, no behaviour change. Keys are the stable host keys: `vehicle:<SourceKey>` and
/// `native-train:<NativeIdentity>` (the same keys NativeTriggerIdentityKeys already emits).
/// Integration requirement: the contact token must become the native contact identity; the
/// staged default (`native-contact`) is deliberately pair-scoped so both producers dedupe to
/// one event even before the contact id is decoded.</summary>
public static class CompiledTriggerBridge83
{
    public static Action<string, string, string>? PortalPassage;
    public static Action<string, string, int, string>? CouplingImpact;
    public static Action<string, string, float>? JunctionPass;
    internal static GslHost? Owner143;

    public static void NotifyCouplingImpact(TrainVehicle member, TrainVehicle peer,
        int variant = 1, string contactToken = "native-contact")
    {
        if (CouplingImpact is not { } sink) return;
        sink("vehicle:" + member.SourceKey, "vehicle:" + peer.SourceKey, variant,
            contactToken);
    }

    /// <summary>Junction producer sink: stable train key + authoring junction key + the
    /// measured pass speed (km/h). OFF/unattached sink = no-op.</summary>
    public static void NotifyJunctionPass(Train train, string junctionStableKey,
        float speedKmh)
    {
        if (JunctionPass is not { } sink || train.NativeIdentity == 0) return;
        sink("native-train:" + train.NativeIdentity.ToString(
            System.Globalization.CultureInfo.InvariantCulture), junctionStableKey, speedKmh);
    }

    public static void NotifyPortalPassage(Train? train, string portalStableKey,
        string direction = "enter")
    {
        if (PortalPassage is not { } sink || train is not { NativeIdentity: > 0 } live) return;
        sink("native-train:" + live.NativeIdentity.ToString(
            System.Globalization.CultureInfo.InvariantCulture), portalStableKey, direction);
    }
}
