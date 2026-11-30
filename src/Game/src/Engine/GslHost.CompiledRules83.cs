namespace TrainzLab.Engine;

/// <summary>M2.2 host seam for the compiled rule/wait runtime. Default OFF: nothing is
/// allocated or ticked unless TRAINZLAB_COMPILED_RULES is set. When ON, the runtime is
/// advanced on the authoritative source clock after the M1.1 router pump, observes that
/// tick's deliveries, and posts migrated rule posts through NativePostedRouter.Post.
///
/// Integration note: the staged checklist text referenced a GslHost `_nativeSession` member;
/// this tree has no such member (the session lives on the window), so the paused/suspended
/// guard is enforced at the single call site (TrainzLabWindow tick hook is already inside the
/// `_nativeSession is {Suspended:false}` guard). This file adds no other lifecycle.</summary>
public sealed partial class GslHost
{
    public const string CompiledRulesDirectoryVariable = "TRAINZLAB_COMPILED_RULES_DIR";
    private CompiledRuleRuntime83? compiledRules83;
    private bool compiledRulesInit83;
    private ulong compiledRulesObserved83;
    private long compiledRulesTicked83, compiledRulesSteps83, compiledRulesActivations83;
    private long compiledRulesWaits83, compiledRulesWakes83, compiledRulesFaults83;
    private long compiledRulesMissedDeliveries83;
    private long compiledRulesClockRewinds83, compiledRulesClockRewindRefusals83;

    public static bool CompiledRulesRequested => CompiledRuleRuntime83.Requested;
    public bool CompiledRulesAttached => compiledRules83 is not null;
    public long CompiledRulesTicked => compiledRulesTicked83;
    public long CompiledRulesSteps => compiledRulesSteps83;
    public long CompiledRulesActivations => compiledRulesActivations83;
    public long CompiledRulesWaits => compiledRulesWaits83;
    public long CompiledRulesWakes => compiledRulesWakes83;
    public long CompiledRulesFaults => compiledRulesFaults83;
    public long CompiledRulesMissedDeliveries => compiledRulesMissedDeliveries83;
    /// <summary>Structurally zero: the compiled runtime never dispatches to Python.</summary>
    public long CompiledRulesPythonDispatches => 0;
    public long CompiledRulesClockRewinds => compiledRulesClockRewinds83;

    public CompiledRuleRuntime83? EnsureCompiledRules()
    {
        if (!CompiledRuleRuntime83.Requested) return null;
        if (compiledRulesInit83) return compiledRules83;
        compiledRulesInit83 = true;
        var services = new CompiledRuleHostServices83
        {
            ClockProvider = () => LastAuthoritativeSubmittedClock,
            RouteObjectResolver = _ => false,               // M5 wires real lookups
            TrainConditionResolver = (_, _) => false,        // M5 wires real lookups
            SessionCheckpointProvider = _ => null,           // M5 session runtime
            PostSink = (source, destination, major, minor, delay) =>
                NativePostedRouter is { } router &&
                router.Post(source, destination, major, minor, delay),
            ExceptionSink98 = PostScriptException98,
            LogSink = message => Console.Error.WriteLine("compiled-rules: " + message),
        };
        compiledRules83 = new CompiledRuleRuntime83(services);
        // M2.2: no migrated programs registered in-world yet; M3/M5 register real programs.
        return compiledRules83;
    }

    /// <summary>Observe this tick's typed deliveries, then advance the runtime on the
    /// authoritative clock. Called once per outer gameplay frame immediately after the
    /// source posted-router pump (TrainzLabWindow.cs tick hook), before ProcessGsl/Poll
    /// acks packets. Never throws into the scenario: runtime/clock failures are counted
    /// (faults / clockRewinds) and logged, so the default path and the scenario path stay
    /// alive while the owner is incomplete (M2.2).</summary>
    public void TickCompiledRules()
    {
        CompiledRuleRuntime83? runtime = EnsureCompiledRules();
        if (runtime is null) return;
        if (!_available) return;
        try
        {
            if (NativePostedRouter is { } router)
            {
                ulong to = router.Sequence;
                if (to > compiledRulesObserved83)
                {
                    var delivered = router.Pending
                        .Where(delivery => delivery.Sequence > compiledRulesObserved83)
                        .Select(delivery => new CompiledRuleEvent83(delivery.Sequence,
                            delivery.Message.Source, delivery.Message.Destination,
                            delivery.Message.Major, delivery.Message.Minor)).ToArray();
                    ulong expected = to - compiledRulesObserved83;
                    if ((ulong)delivered.Length != expected)
                        compiledRulesMissedDeliveries83++; // named, never invented
                    runtime.ObserveEvents(delivered);
                    compiledRulesObserved83 = to;
                }
                else if (to < compiledRulesObserved83)
                {
                    // Save/restore is deliberately not wired in M2.2; a restored router can
                    // restart its sequence. Never re-deliver and never invent: resync the
                    // observed mark and count it (documented M2.2 limit, M6 wires restore).
                    compiledRulesObserved83 = to;
                    compiledRulesClockRewinds83++;
                }
            }
            double clock = LastAuthoritativeSubmittedClock;
            try
            {
                runtime.SyncClock(clock);
            }
            catch (InvalidDataException rewind)
            {
                // Same M2.2 save/restore deferral: the reference VM restores an older
                // clock; the compiled runtime is not restored yet, so it refuses the
                // rewind and skips this tick instead of crashing the session.
                compiledRulesClockRewindRefusals83++;
                if (compiledRulesClockRewindRefusals83 == 1)
                    Console.Error.WriteLine("compiled-rules: " + rewind.Message +
                        " (runtime not restored; M2.2 save wiring deferred)");
                return;
            }
            CompiledRuleStepResult83 result = runtime.Tick();
            compiledRulesTicked83++;
            compiledRulesSteps83 += result.Steps;
            compiledRulesActivations83 += result.Activations;
            compiledRulesWaits83 = runtime.WaitsRegistered;
            compiledRulesWakes83 = runtime.Wakes;
            compiledRulesFaults83 = runtime.Faults;
        }
        catch (Exception error)
        {
            compiledRulesFaults83++;
            Console.Error.WriteLine("compiled-rules: tick failed: " + error.Message);
        }
        if (compiledRulesTicked83 % 120 == 0) FlushCompiledRulesEvidence();
    }

    /// <summary>Optional in-world evidence hook (TRAINZLAB_COMPILED_RULES_DIR); writes only
    /// under that directory, temp+replace, so a scenario run leaves counters even if the
    /// process is not disposed cleanly. No I/O at all when the variable is unset (default OFF).</summary>
    public void FlushCompiledRulesEvidence()
    {
        string? directory = Environment.GetEnvironmentVariable(CompiledRulesDirectoryVariable);
        if (string.IsNullOrWhiteSpace(directory)) return;
        try
        {
            Directory.CreateDirectory(directory);
            var report = new System.Collections.Generic.Dictionary<string, object?>
            {
                ["schema"] = "avd-m2.2-compiled-rules-host/1",
                ["utc"] = DateTime.UtcNow.ToString("O"),
                ["attached"] = CompiledRulesAttached,
                ["requestedMode"] = CompiledRuleRuntime83.RequestedMode,
                ["clock"] = LastAuthoritativeSubmittedClock,
                ["ticked"] = compiledRulesTicked83,
                ["steps"] = compiledRulesSteps83,
                ["activations"] = compiledRulesActivations83,
                ["waitsRegistered"] = compiledRulesWaits83,
                ["wakes"] = compiledRulesWakes83,
                ["faults"] = compiledRulesFaults83,
                ["missedDeliveries"] = compiledRulesMissedDeliveries83,
                ["pythonDispatches"] = 0L,
                ["clockRewinds"] = compiledRulesClockRewinds83,
                ["clockRewindRefusals"] = compiledRulesClockRewindRefusals83,
                ["instances"] = compiledRules83?.InstanceCount ?? 0,
            };
            string json = System.Text.Json.JsonSerializer.Serialize(report,
                new System.Text.Json.JsonSerializerOptions { WriteIndented = true });
            string temp = Path.Combine(directory, "compiled-rules-host.json.tmp");
            File.WriteAllText(temp, json);
            File.Move(temp, Path.Combine(directory, "compiled-rules-host.json"), overwrite: true);
        }
        catch (Exception error)
        {
            Console.Error.WriteLine("compiled-rules: evidence flush failed: " + error.Message);
        }
    }

    public void DisposeCompiledRules()
    {
        FlushCompiledRulesEvidence();
        compiledRules83?.Dispose();
        compiledRules83 = null;
        compiledRulesInit83 = false;
        compiledRulesObserved83 = 0;
    }
}
