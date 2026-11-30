namespace TrainzLab.Engine;

/// <summary>M3.2a acceptance scenario: live compiled command dispatch with the effect sink
/// bound. Requires <c>TRAINZLAB_COMPILED_COMMANDS=verify|own</c>; exercises the actual C#
/// command entry points (GslHost.Horn/Bell/SendControl and the driver queue decouple asset)
/// and asserts zero Python dispatch with zero fallback. Run:
/// --shell-scenario compiled-commands-live (env opt-in required).</summary>
public sealed partial class TrainzLabWindow
{
    private void BuildCompiledCommandsLiveScenario()
    {
        void Step(string label, Action? run = null, Func<bool>? done = null,
            int max = 900) => _shellSteps.Enqueue(new ShellStep
            {
                Name = label, Run = run, Done = done, MaxFrames = max
            });
        void WaitFrames(int frames, string what)
        {
            int start = -1;
            Step($"wait {frames}f {what}", () => start = _shellFrame,
                () => start >= 0 && _shellFrame - start >= frames);
        }
        void WaitState(ShellStateKind state, string what, int max = 2400)
            => Step($"wait-state {state} ({what})", null, () => _shellState == state, max);
        void Capture(string capture) => Step($"capture {capture}",
            () => _shellPendingCapture = capture, () => _shellPendingCapture is null);

        Train? live = null;
        Step("load british midlands free drive", () => BeginShellLoad(
            _shellMenu!.Sessions("british-midlands").First()));
        WaitState(ShellStateKind.Driver, "compiled commands driver", 4800);
        Step("restore scenario focus", () => ShellFocusChanged(true));
        Step("require the compiled command opt-in and effect sink", () =>
        {
            if (!CompiledCommandRuntime83.Requested)
                throw new ShellPrerequisiteException(
                    "compiled-commands-live requires TRAINZLAB_COMPILED_COMMANDS=verify|own");
            if (_gslHost is null || !_gslHost.CompiledCommandEffectsBound)
                throw new ShellPrerequisiteException(
                    "compiled-commands-live: the compiled effect sink is not bound");
        });
        WaitFrames(30, "initial VM feed");
        Step("select a stopped driven multi-car manual train", () =>
        {
            live = _sim!.Trains
                .Where(t => !t.Consumed && t.Vehicles.Count >= 2 && t.Driver is not null &&
                    t.ControlOwner == TrainControlOwner.Manual)
                .OrderByDescending(t => t.Vehicles.Count).FirstOrDefault();
            if (live is null)
                throw new ShellPrerequisiteException(
                    "compiled-commands-live: no driven multi-car manual consist");
            SelectActiveTrain(_sim.Trains.IndexOf(live));
            SetDriverDcc(0f);
            Console.WriteLine("compiled-commands-live: train='" + live.Name + "' cars=" +
                live.Vehicles.Count);
        });
        WaitFrames(8, "selected train layout");
        Step("compiled horn dispatch", () =>
        {
            long before = _gslHost!.CompiledCommandsMigrated;
            _gslHost.Horn(ActiveTrainId);
            RecordShellCheck("compiled horn dispatch migrated with no fallback",
                _gslHost.CompiledCommandsMigrated > before &&
                _gslHost.CompiledCommandFallbacks == 0 &&
                _gslHost.CompiledCommandRefusals == 0,
                $"migrated={_gslHost.CompiledCommandsMigrated} " +
                $"fallbacks={_gslHost.CompiledCommandFallbacks} " +
                $"refusals={_gslHost.CompiledCommandRefusals}");
        });
        WaitFrames(6, "horn start frames");
        Step("compiled bell dispatch", () =>
        {
            long before = _gslHost!.CompiledCommandsMigrated;
            _gslHost.Bell(ActiveTrainId, true);
            bool bellOn = _bellOn;
            RecordShellCheck("compiled bell dispatch migrated and applied",
                _gslHost.CompiledCommandsMigrated > before && bellOn &&
                _gslHost.CompiledCommandFallbacks == 0,
                $"migrated={_gslHost.CompiledCommandsMigrated} bell={bellOn} " +
                $"fallbacks={_gslHost.CompiledCommandFallbacks}");
        });
        Step("compiled control dispatch", () =>
        {
            var train = ActiveShellTrain()!;
            SetDriverDcc(0f);
            long before = _gslHost!.CompiledCommandsMigrated;
            _gslHost.SendControl(ActiveTrainId, dcc: .35f, head: true);
            RecordShellCheck("compiled control dispatch migrated and applied",
                _gslHost.CompiledCommandsMigrated > before &&
                _gslHost.CompiledCommandFallbacks == 0 &&
                train.Headlight,
                $"migrated={_gslHost.CompiledCommandsMigrated} " +
                $"fallbacks={_gslHost.CompiledCommandFallbacks} " +
                $"headlight={train.Headlight}");
        });
        Step("dispatch the decouple driver command", () =>
        {
            var train = ActiveShellTrain()!;
            SetDriverDcc(0f);
            long before = _gslHost!.CompiledCommandsMigrated;
            bool dispatched = _gslHost.TryCompiledDriverCommand(train, "-3:10082",
                out string result);
            RecordShellCheck("compiled decouple command dispatched with no fallback",
                dispatched && result.Length == 0 &&
                _gslHost.CompiledCommandsMigrated > before &&
                _gslHost.CompiledCommandFallbacks == 0 && DecoupleModeActive,
                $"dispatched={dispatched} migrated={_gslHost.CompiledCommandsMigrated} " +
                $"fallbacks={_gslHost.CompiledCommandFallbacks} " +
                $"decoupleMode={DecoupleModeActive} result=\x27{result}\x27");
        });
        WaitFrames(6, "decouple dispatch frames");
        Step("compiled autopilot control dispatch", () =>
        {
            var train = ActiveShellTrain()!;
            long before = _gslHost!.CompiledCommandsMigrated;
            _gslHost.SendControl(ActiveTrainId, autopilotMode: 3);
            RecordShellCheck("compiled autopilot control dispatch migrated and applied",
                _gslHost.CompiledCommandsMigrated > before &&
                _gslHost.CompiledCommandFallbacks == 0 &&
                train.NativeAutopilotMode == 3,
                $"migrated={_gslHost.CompiledCommandsMigrated} " +
                $"fallbacks={_gslHost.CompiledCommandFallbacks} " +
                $"autopilot={train.NativeAutopilotMode}");
        });
        Step("zero python dispatch for the compiled commands", () =>
            RecordShellCheck("compiled command dispatch uses zero python transport",
                _gslHost!.CompiledCommandsPythonDispatches == 0,
                $"pythonDispatches={_gslHost.CompiledCommandsPythonDispatches}"));
        Capture("compiled-commands-live");
    }
}
