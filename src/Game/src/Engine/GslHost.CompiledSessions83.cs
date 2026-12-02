// Direct authored-session host seam. In-process gameplay binds real class effect /
// condition services; numeric method slots never become successful no-ops.
//
// Card: M5 stage-2. Authored under
// artifacts/compiled-gameplay-20261027/planning/step-cde/staging/m5/stage2/src/ and copied to
// src/Game/src/Engine/GslHost.CompiledSessions83.cs by the window integration. Mirror of the
// M2.2 seam (GslHost.CompiledRules83.cs): a partial class in a new file, default OFF, lazily
// attached, ticked once per outer gameplay frame, never throws into the scenario, and writes
// optional evidence under an env directory.
//
// Default-OFF gate: TRAINZLAB_COMPILED_SESSIONS unset => nothing is allocated, registered,
// activated or ticked; the reference VM keeps session ownership untouched. Catalogue path:
// TRAINZLAB_COMPILED_SESSIONS_CATALOG, else the runtime asset copy
// catalog/m5/compiled-sessions.json under the actual selected map's asset root.
// Unbound legacy hosts retain the working-directory/app-base compatibility search.
//
// TrainzLabWindow call-site anchors (patches in stage2/patches/, NOT applied by this card):
//   TrainzLabWindow.cs:778   `_gslHost?.DisposeCompiledRules();`  -> add DisposeCompiledSessions()
//   TrainzLabWindow.cs:1900  `_gslHost?.TickCompiledRules();`     -> add TickCompiledSessions()
//   TrainzLabWindow.cs:2275  `_gslHost?.DisposeCompiledRules();`  -> add DisposeCompiledSessions()
//   TrainzLabWindow.AuthoredSessions.cs:24-27 (after StartRegisteredSession) -> ActivateCompiledSession
// IMPORTANT: TrainzLabWindow.cs is being edited by the M4 lane right now (freeroam-researcher).
// The tick hook patch MUST merge AFTER M4's tick hook and its base hash revalidated before the
// window; this staged patch is conflict-prone by design and is not applied now.
//
// Copy budget: M5 owns only session registration/activation/objective/terminal state. Leaf rules
// already migrated by M2.2 stay on CompiledRuleRuntime83; event delivery uses the M1.1 typed
// queue shape. Save/restore wiring is M6 and is deliberately absent here.

namespace TrainzLab.Engine;

public sealed partial class GslHost
{
    public const string CompiledSessionsDirectoryVariable = "TRAINZLAB_COMPILED_SESSIONS_DIR";
    public const string CompiledSessionsCatalogVariable = "TRAINZLAB_COMPILED_SESSIONS_CATALOG";
    public const string CompiledSessionsMatrixVariable = "TRAINZLAB_COMPILED_SESSIONS_MATRIX_OUT";
    public const string CompiledSessionsDefaultRelative =
        "assets/local/catalog/m5/compiled-sessions.json";
    public const string CompiledSessionsStagedRelative =
        "artifacts/compiled-gameplay-20261027/planning/step-cde/staging/m5/fixtures/m5-compiled-sessions.json";

    private CompiledSessionRuntime83? compiledSessions83;
    private bool compiledSessionsInit83;
    private ulong compiledSessionsObserved83;
    private long compiledSessionsTicked83, compiledSessionsSteps83, compiledSessionsActivations83;
    private long compiledSessionsWaits83, compiledSessionsWakes83, compiledSessionsFaults83;
    private long compiledSessionsRefused83, compiledSessionsMissedDeliveries83, compiledSessionsBaseCalls83;
    private string? compiledSessionsError83;

    public static bool CompiledSessionsRequested => CompiledSessionRuntime83.Requested;
    public bool CompiledSessionsAttached => compiledSessions83 is not null;
    public long CompiledSessionsTicked => compiledSessionsTicked83;
    public long CompiledSessionsSteps => compiledSessionsSteps83;
    public long CompiledSessionsActivations => compiledSessionsActivations83;
    public long CompiledSessionsWaits => compiledSessionsWaits83;
    public long CompiledSessionsWakes => compiledSessionsWakes83;
    public long CompiledSessionsFaults => compiledSessionsFaults83;
    public long CompiledSessionsRefused => compiledSessionsRefused83;
    public long CompiledSessionsMissedDeliveries => compiledSessionsMissedDeliveries83;
    /// <summary>Successful typed source-class lifecycle/effect bindings. Unbound
    /// numeric slots are never counted as successful compatibility calls.</summary>
    public long CompiledSessionsBaseCalls => compiledSessionsBaseCalls83;
    /// <summary>Structural zero: the compiled session runtime has no Python host or dispatch path.</summary>
    public long CompiledSessionsPythonDispatches => 0;
    public string? CompiledSessionsError => compiledSessionsError83;

    private static void LogCompiledSessionRuntime107(string message)
    {
        // Runtime faults share this sink with lifecycle notices. Only the two
        // known successful notices belong on the informational stream.
        var output = message.StartsWith("compiled-session:activate ", StringComparison.Ordinal) ||
            message.StartsWith("compiled-session:terminal ", StringComparison.Ordinal)
            ? Console.Out : Console.Error;
        output.WriteLine("compiled-sessions: " + message);
    }

    /// <summary>Attach the compiled session catalogue lazily. Returns null when the gate is OFF
    /// (no I/O at all), or when the catalogue is absent/invalid (counted and logged once).</summary>
    public CompiledSessionRuntime83? EnsureCompiledSessions()
    {
        if (!CompiledSessionRuntime83.Requested && !IsInProcess83) return null;
        ValidateUserSessionWorld93();
        if (compiledSessionsInit83) return compiledSessions83;
        compiledSessionsInit83 = true;
        string? path = ResolveCompiledSessionsCatalogue();
        if (path is null)
        {
            compiledSessionsError83 = "catalogue not found" +
                (BoundCompiledSessionsCatalogue83() is { } bound ? " at " + bound : "") + " (set " +
                CompiledSessionsCatalogVariable + " or install " + CompiledSessionsDefaultRelative + ")";
            Console.Error.WriteLine("compiled-sessions: " + compiledSessionsError83);
            return null;
        }
        try
        {
            var catalog = CompiledSessionCatalog83.Load(path);
            if (userSessionLaunch93 is { } userLaunch) catalog = userLaunch.LoadCatalogue();
            if(RouteQuickDrive115 is{}routeDefaults115)catalog=NativeRouteQuickDriveDefaults115.Attach(catalog,routeDefaults115);
#if TRAINZLAB_SURVEYOR_90S1
            if (classicLocalRules98 is { } local)
                catalog = Surveyor.EditorIntegration.ClassicLocalRules98.Attach(catalog, local.Document, local.Map, local.Save);
#endif
            var services = new CompiledSessionHostServices83
            {
                ClockProvider = () => LastAuthoritativeSubmittedClock,
                UseDirectAuthoredPrograms = true,
                AuthoredEffectSink = ApplyCompiledSessionEffect83,
                DriverCommandNames98 = ReadDriverCommandNames98,
                ExpectedCommandNames98 = ReadExpectedCommandNames98,
                CommandCheckEvent98 = PostCommandCheck98,
                AuthoredConditionSink = request => EvaluateNativeAuthoredCondition83(request)??CompiledSessionConditionSink83?.Invoke(request),
                AuthoredConditionBegin=request=>BeginNativeAuthoredCondition83(request,sourceActivation:true),
                AuthoredConditionConsumed=ConsumeNativeAuthoredCondition83,
                AuthoredConditionCycleEnded=EndNativeAuthoredConditionCycle83,
                AuthoredRuleRetired=RetireDirectTimedBrowser83,
                AuthoredRuleActorProvider89=AdmitDirectRuleActor83,
                AuthoredTouchReceiverProvider89=ResolveDirectTouchReceiver89,
                StopStartOwnerProvider89=OwnsNativeStopStart89,
                StopStartExecuteProvider89=ExecuteNativeStopStart89,
                NativeWaitSleepBegin89=BeginNativeWaitSleep89,
                TriggerOwnerProvider90=OwnsNativeTrigger90,
                TriggerExecuteProvider90=ExecuteNativeTrigger90,
                AuthoredRandomInteger98 = (minimum, maximum) =>
                    (CompiledSessionRandomInteger98 ?? throw new InvalidOperationException("No session integer RNG producer is bound."))(minimum, maximum),
                AuthoredRandomRange = (minimum, maximum) =>
                    (CompiledSessionRandomRange83 ?? throw new InvalidOperationException("No original session RNG producer is bound."))(minimum, maximum),
                AuthoredTimeProvider = () => NativeServiceWorld is { } world
                    ? SourceAuthoredTimeCheck89.Seconds(world.WorldSettings.TimeFraction) : 0d,
                // M5 seam: typed session services are bound here. Unbound symbols are reported
                // to the runtime as unhandled (rule faults by name, never a fake success).
                InvokeSink = (symbol, arguments) =>
                {
                    Console.Error.WriteLine("compiled-sessions: unbound call " + symbol);
                    return (Handled: false, Result: (object?)null);
                },
                PostSink = (source, destination, major, minor, delay) =>
                    NativePostedRouter is { } router &&
                    router.Post(source, destination, major, minor, delay),
                CheckpointSink = key => ObserveDirectDriverSetupCheckpoint83(key) ?? ObserveDirectBrowserCheckpoint83(key) ?? CompiledSessionCheckpointSink83?.Invoke(key),
                ExceptionSink98 = PostScriptException98,
                LogSink = LogCompiledSessionRuntime107,
            };
            var runtime = new CompiledSessionRuntime83(services, catalog);
            int registered = runtime.RegisterAll();
            compiledSessions83 = runtime;
            compiledSessionsError83 = null;
            Console.WriteLine("compiled-sessions: attached catalogue=" +
                catalog.ContentSha256 + " sessions=" + registered);
            return runtime;
        }
        catch (Exception error)
        {
            compiledSessionsError83 = error.GetType().Name + ": " + error.Message;
            Console.Error.WriteLine("compiled-sessions: attach failed: " + compiledSessionsError83);
            return null;
        }
    }

    /// <summary>Activate the selected authored session under the compiled owner. Called from the
    /// TrainzLabWindow authored-session start path only when the gate is ON; a failure is counted
    /// and logged, never thrown into the scenario (M2.2 precedent).</summary>
    public bool ActivateCompiledSession(string sessionId)
    {
        CompiledSessionRuntime83? runtime = EnsureCompiledSessions();
        if (runtime is null) return false;
        try
        {
            var state = runtime.Activate(sessionId);
            compiledSessionsActivations83++;
            if (state == CompiledSessionRuleState83.Refused)
                compiledSessionsError83 = "no rules activated for " + sessionId;
            string activationMessage = "compiled-sessions: activate " + sessionId + " -> " +
                state + " rules=" + runtime.Sessions[sessionId].Rules.Count;
            if (state == CompiledSessionRuleState83.Ready) Console.WriteLine(activationMessage);
            else Console.Error.WriteLine(activationMessage);
            return true;
        }
        catch (Exception error)
        {
            compiledSessionsError83 = "activate " + sessionId + ": " + error.Message;
            compiledSessionsFaults83++;
            Console.Error.WriteLine("compiled-sessions: " + compiledSessionsError83);
            return false;
        }
    }

    /// <summary>Observe this tick's M1.1 deliveries as typed CompiledRuleEvent83 records, then
    /// advance the compiled session clock. Called once per outer gameplay frame from the window
    /// tick hook (patches/0001), after the source posted-router pump, before ProcessGsl acks.</summary>
    public void TickCompiledSessions()
    {
        CompiledSessionRuntime83? runtime = EnsureCompiledSessions();
        if (runtime is null) return;
        if (!_available) return;
        try
        {
            if (NativePostedRouter is { } router)
            {
                ulong to = router.Sequence;
                if (to > compiledSessionsObserved83)
                {
                    // M5 stage-3: one M1.1 queue, deliveries observed in sequence order
                    // (single-clock ordering); the runtime rejects any out-of-order replay.
                    var delivered = router.Pending
                        .Where(delivery => delivery.Sequence > compiledSessionsObserved83)
                        .OrderBy(delivery => delivery.Sequence)
                        .Select(delivery => new CompiledRuleEvent83(delivery.Sequence,
                            delivery.Message.Source, delivery.Message.Destination,
                            delivery.Message.Major, delivery.Message.Minor)).ToArray();
                    ulong expected = to - compiledSessionsObserved83;
                    if ((ulong)delivered.Length != expected)
                        compiledSessionsMissedDeliveries83++; // named, never invented
                    foreach (var delivery in delivered)
                    {
                        ObserveInProcessMiscEvent83(delivery);
                        ObserveCompiledSessionDomainEvent83(delivery,LastAuthoritativeSubmittedClock);
                        runtime.Deliver(delivery);
                    }
                    compiledSessionsObserved83 = to;
                }
                else if (to < compiledSessionsObserved83)
                {
                    // M6 wires save/restore; never re-deliver and never invent.
                    compiledSessionsObserved83 = to;
                }
            }
            double clock = LastAuthoritativeSubmittedClock;
            TickCompiledSessionDomain83(clock);
            runtime.Step(clock);
            if (CurrentSession is { } profile && runtime.Sessions.TryGetValue(profile.Id, out var selected))
            {
                profile.Active = selected.State == CompiledSessionState83.Active;
                profile.Success = selected.State != CompiledSessionState83.Failed;
                profile.Error = selected.FaultCode;
                if (selected.FaultCode is not null) compiledSessionsError83 = selected.FaultCode;
            }
            compiledSessionsTicked83++;
            compiledSessionsSteps83 = runtime.Steps;
            compiledSessionsWaits83 = runtime.Waits;
            compiledSessionsWakes83 = runtime.Wakes;
            compiledSessionsFaults83 = runtime.RulesFaulted;
            compiledSessionsRefused83 = runtime.RulesRefused;
        }
        catch (Exception error)
        {
            compiledSessionsFaults83++;
            Console.Error.WriteLine("compiled-sessions: tick failed: " + error.Message);
        }
        if (compiledSessionsTicked83 % 120 == 0) FlushCompiledSessionsEvidence();
    }

    /// <summary>Optional in-world evidence hook (TRAINZLAB_COMPILED_SESSIONS_DIR); writes only
    /// under that directory (temp+replace) so a scenario leaves counters even on unclean exit.
    /// No I/O at all when the variable is unset.</summary>
    public void FlushCompiledSessionsEvidence()
    {
        string? directory = Environment.GetEnvironmentVariable(CompiledSessionsDirectoryVariable);
        if (string.IsNullOrWhiteSpace(directory)) return;
        try
        {
            Directory.CreateDirectory(directory);
            var report = new Dictionary<string, object?>(StringComparer.Ordinal)
            {
                ["schema"] = "avd-m5-compiled-sessions-host/1",
                ["utc"] = DateTime.UtcNow.ToString("O"),
                ["requested"] = CompiledSessionRuntime83.Requested,
                ["attached"] = CompiledSessionsAttached,
                ["catalogueContentSha256"] = compiledSessions83?.Catalog.ContentSha256,
                ["error"] = compiledSessionsError83,
                ["clock"] = LastAuthoritativeSubmittedClock,
                ["ticked"] = compiledSessionsTicked83,
                ["steps"] = compiledSessionsSteps83,
                ["activations"] = compiledSessionsActivations83,
                ["waits"] = compiledSessionsWaits83,
                ["wakes"] = compiledSessionsWakes83,
                ["faults"] = compiledSessionsFaults83,
                ["refused"] = compiledSessionsRefused83,
                ["missedDeliveries"] = compiledSessionsMissedDeliveries83,
                ["pythonDispatches"] = 0L,
                ["baseMethodCalls"] = compiledSessionsBaseCalls83,
                ["sessions"] = compiledSessions83 is null
                    ? new Dictionary<string, object?>()
                    : compiledSessions83.Sessions.Values.ToDictionary(
                        session => session.Id,
                        session => (object?)new Dictionary<string, object?>
                        {
                            ["state"] = session.State.ToString(),
                            ["result"] = session.Result.ToString(),
                            ["rules"] = session.Rules.Count,
                            ["faultCode"] = session.FaultCode,
                        },
                        StringComparer.Ordinal),
            };
            string json = System.Text.Json.JsonSerializer.Serialize(report,
                new System.Text.Json.JsonSerializerOptions { WriteIndented = true });
            string temp = Path.Combine(directory, "compiled-sessions-host.json.tmp");
            File.WriteAllText(temp, json);
            File.Move(temp, Path.Combine(directory, "compiled-sessions-host.json"), overwrite: true);
        }
        catch (Exception error)
        {
            Console.Error.WriteLine("compiled-sessions: evidence flush failed: " + error.Message);
        }
    }

    public void DisposeCompiledSessions()
    {
        try
        {
        FlushCompiledSessionsEvidence();
        compiledSessions83?.Dispose();
        directWaitSleeps89.Clear(); // whole session owner retires its native Sleep frames
        compiledSessions83 = null;
        compiledSessionsInit83 = false;
        compiledSessionsObserved83 = 0;
        }
        finally { RetireUserSessionLaunch93(); }
    }

    private string CompiledSessionAssetRoot98(string cataloguePath, string? dataPath = null)
    {
        if (!string.IsNullOrWhiteSpace(compiledSignalMapDir83))
        {
            string map = Path.GetFileName(Path.TrimEndingDirectorySeparator(compiledSignalMapDir83));
            string actualRoot = Path.GetFullPath(Path.Combine(compiledSignalMapDir83, "..", ".."));
            if (RouteCatalogues98.AuthoredProfiles98(actualRoot, map) is { } files &&
                string.Equals(cataloguePath, files.Programs, OperatingSystem.IsWindows()
                    ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal))
            {
                if (dataPath is not null) RouteCatalogues98.RequireAuthoredProfileMember98(map, dataPath);
                return actualRoot;
            }
        }
        return Path.GetFullPath(Path.Combine(Path.GetDirectoryName(cataloguePath)!, "..", ".."));
    }

    private string? BoundCompiledSessionsCatalogue83(string? profile = null)
    {
        if (string.IsNullOrWhiteSpace(compiledSignalMapDir83)) return null;
        string route = Path.GetFileName(Path.TrimEndingDirectorySeparator(compiledSignalMapDir83));
        string assets = Path.GetFullPath(Path.Combine(compiledSignalMapDir83, "..", ".."));
        return RouteQuickDrive115 is null ? NativeRouteContent111.AuthoredProgramPath98(assets, route, profile) :
            Path.Combine(assets, "catalog", "m5", NativeRouteContent111.SessionFile(route, profile));
    }

    /// <summary>Explicit override first, then the actual selected assets. A bound host must
    /// not pick another working directory's catalogue. Only unbound legacy hosts use the
    /// working-directory/app-base compatibility search.</summary>
    private string? ResolveCompiledSessionsCatalogue()
    {
        if (userSessionLaunch93 is { } userLaunch) return userLaunch.OriginalCataloguePath;
        string? configured = Environment.GetEnvironmentVariable(CompiledSessionsCatalogVariable);
        if (!string.IsNullOrWhiteSpace(configured))
            return File.Exists(configured) ? Path.GetFullPath(configured) : null;
        if (BoundCompiledSessionsCatalogue83() is { } bound)
            return File.Exists(bound) ? bound : null;
        foreach (string relative in new[] { CompiledSessionsDefaultRelative,
                     CompiledSessionsStagedRelative })
        {
            DirectoryInfo? directory = new(Directory.GetCurrentDirectory());
            for (int depth = 0; directory is not null && depth < 8;
                 depth++, directory = directory.Parent)
            {
                string candidate = Path.Combine(directory.FullName,
                    relative.Replace('/', Path.DirectorySeparatorChar));
                if (File.Exists(candidate)) return candidate;
            }
            string baseCandidate = Path.Combine(AppContext.BaseDirectory,
                relative.Replace('/', Path.DirectorySeparatorChar));
            if (File.Exists(baseCandidate)) return baseCandidate;
        }
        return null;
    }
}
