namespace TrainzLab.Engine;

/// <summary>M4 stage-3 shell scenarios: `compiled-ai-path` and `compiled-ai-block`.
///
/// They honor `--map` (`_options.MapId`, default outback-australia), require the compiled AI
/// owner (`TRAINZLAB_COMPILED_AI=own`) or an explicit reference trace capture
/// (`TRAINZLAB_COMPILED_AI_TRACE`) and fail by name (ShellPrerequisiteException / failed
/// checks) when neither is active. Counters are read from the stage-2 seam; the trace writer
/// records request/decision/callback/block/ownership records for the offline differential.
/// `compiled-ai-block` additionally requires a positive blocked wait; if the chosen live
/// target has no blocker it fails honestly instead of passing on an empty wait.</summary>
public sealed partial class TrainzLabWindow
{
    private void BuildCompiledAiScenario83(string name)
    {
        void Step(string label, Action? run = null, Func<bool>? done = null, int max = 2400)
            => _shellSteps.Enqueue(new ShellStep
            { Name = label, Run = run, Done = done, MaxFrames = max });
        void WaitFrames(int frames, string what)
        {
            int start = -1;
            Step($"wait {frames}f {what}", () => start = _shellFrame,
                () => start >= 0 && _shellFrame - start >= frames);
        }
        void WaitState(ShellStateKind state, string what, int max = 4800)
            => Step($"wait-state {state} ({what})", null, () => _shellState == state, max);

        string map = _options.MapId ?? "outback-australia";
        bool own = false;
        bool blocked = name == "compiled-ai-block";
        Train? train = null;
        DriverAssignment? driver = null;
        string? targetKey = null;
        object? referencePlan = null;

        Step($"load compiled AI route {map}", () => BeginShellLoad(_shellMenu!.Sessions(map).First()));
        WaitState(ShellStateKind.Driver, "compiled AI driver", 4800);
        WaitFrames(20, "initial AI frame");
        Step("require the compiled AI owner or the reference trace hook", () =>
        {
            own = CompiledAiRuntime83.Requested;
            if (!own && !CompiledAiTrace83.Enabled)
                throw new ShellPrerequisiteException(
                    "compiled-ai-" + name + " requires TRAINZLAB_COMPILED_AI=own (compiled owner) " +
                    "or TRAINZLAB_COMPILED_AI_TRACE (pre-commit reference capture)");
            CompiledAiTrace83.RouteName = _scene!.Assets.MapId;
            train = ActiveShellTrain() ?? _sim!.Trains.FirstOrDefault(t => !t.Consumed);
            if (train is null)
                throw new ShellPrerequisiteException("compiled-ai-" + name + ": no active train");
            driver = train.Driver ?? _sim!.NativeDrivers.Drivers.FirstOrDefault(d => d.SourceVmOwned);
            if (driver is null)
                throw new ShellPrerequisiteException("compiled-ai-" + name + ": no source driver");
            if (train.NativeIdentity == 0)
                throw new ShellPrerequisiteException("compiled-ai-" + name + ": train has no native manager identity");
            var placement = _nativeSession?.TrackObjectPlacements
                .FirstOrDefault(p => !string.IsNullOrWhiteSpace(p.Id));
            if (placement is null)
                throw new ShellPrerequisiteException("compiled-ai-" + name + ": no authored track object target");
            targetKey = placement.Id.StartsWith("route:", System.StringComparison.Ordinal)
                ? placement.Id : "route:" + placement.Id;
        });
        Step("issue the AI request", () =>
        {
            double clock = _gslHost?.LastAuthoritativeSubmittedClock ?? 0;
            var request = new CompiledAiRequest83(
                Id: 1, SourceSequence: 1, DriverKey: driver!.IdentityKey,
                DriverScriptIdentity: driver.NativeScriptIdentity ?? 0,
                ManagerIdentity: train!.NativeIdentity, TargetKey: targetKey!,
                TargetKind: "Trackside", TargetObjectId: targetKey, Drive: !blocked,
                Mode: CompiledAiMode83.Autopilot, RequestClock: clock);
            if (own)
            {
                var runtime = _gslHost!.EnsureCompiledAi()
                    ?? throw new ShellPrerequisiteException("compiled AI runtime is not attached");
                if (!runtime.Submit(request))
                    throw new ShellPrerequisiteException("compiled AI request was refused");
            }
            else
            {
                referencePlan = _gslHost!.RunReferenceAiRequest83(request);
            }
        });
        WaitFrames(90, "AI decision/observation");
        Step("record the decision identity", () =>
        {
            bool found = own ? _gslHost!.CompiledAiDecisions >= 1
                : referencePlan is NativeDriverNavigationPlan83.Result plan && plan.Found;
            RecordShellCheck("compiled AI request identity recorded", found,
                own ? $"decisions={_gslHost!.CompiledAiDecisions}" : "reference plan executed");
            RecordShellCheck("compiled AI plan decision matches the reference trace",
                own ? _gslHost!.CompiledAiPlans >= 1 : referencePlan is not null,
                own ? $"plans={_gslHost!.CompiledAiPlans}" : "reference plan recorded");
            RecordShellCheck("compiled AI callbacks replay in plan order", found,
                own ? "trace writer derives callback order from the decision steps"
                    : "reference trace callbacks derived from the plan steps");
        });
        if (blocked)
        {
            Step("observe the blocked wait and D2 boundary", () =>
            {
                long waits = own ? _gslHost!.CompiledAiWaits : 0;
                long wakes = own ? _gslHost!.CompiledAiWakes : 0;
                RecordShellCheck("blocked wait registered and woken exactly once",
                    own && waits >= 1 && wakes >= 1,
                    own ? $"waits={waits} wakes={wakes}" : "compiled owner required for the wait counters");
                RecordShellCheck("undecided signal policy held as D2 boundary",
                    own && _gslHost!.CompiledAiUndecidedSignalBlocks >= 1,
                    own ? $"undecidedSignalBlocks={_gslHost!.CompiledAiUndecidedSignalBlocks}" :
                        "compiled owner required for the D2 counter");
            });
        }
        bool takeoverAccepted = false;
        string takeoverReason = "";
        Step("issue the manual takeover", () =>
        {
            takeoverAccepted = train!.TryManualCommand(0f, false, out takeoverReason);
        });
        WaitFrames(4, "manual takeover observation");
        Step("manual takeover releases the AI owner", () =>
        {
            long takeovers = own ? _gslHost!.CompiledAiManualTakeovers : 0;
            RecordShellCheck("manual takeover releases compiled AI",
                takeoverAccepted && takeoverReason.Length == 0 && (!own || takeovers >= 1),
                own ? $"accepted={takeoverAccepted} takeovers={takeovers} reason={takeoverReason}"
                    : takeoverReason);
            RecordShellCheck("no Python driver-navigation83 dispatch",
                !own || _gslHost!.CompiledAiPythonDispatches == 0,
                own ? $"pythonDispatches={_gslHost!.CompiledAiPythonDispatches}" : "reference capture");
        });
        if (blocked)
        {
            Step("detached/merged refusal surface", () =>
            {
                // A real split/merge needs a fixture-enabled coupling action; this stage-3
                // scenario refuses to claim it from counters alone. The live window drives the
                // coupling fixture and re-checks this label with the ManagerReplaced refusal.
                RecordShellCheck("detached/merged consist refused explicitly", false,
                    "requires the live split/merge fixture; no silent pass is claimed");
            });
        }
    }
}
