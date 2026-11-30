namespace TrainzLab.Engine;

/// <summary>M7 stage-4 in-world diagnostic (task-81, staged). Exercises the compiled trigger
/// owner's portal and turntable adapters by stable authoring key and files the per-check
/// evidence in the normal shell scenario report.
///
/// Gate: the scenario is only reachable when invoked explicitly with
/// `--shell-scenario compiled-portal-turntable`; it changes no default path. If the compiled
/// trigger owner is inactive (default OFF, or the seam was not attached) it records a NAMED
/// failure and returns, so the diagnostic can never pass silently.
///
/// Nothing here edits the runtime, the owners, Python or the fallbacks: it calls the staged
/// host seam's public counters and the window binder that the M7 window step installs.</summary>
public sealed partial class TrainzLabWindow
{
    private const string CompiledPortalTurntableScenario = "compiled-portal-turntable";

    private void BuildCompiledPortalTurntableScenario()
    {
        void Step(string label, Action? run = null, Func<bool>? done = null, int max = 900)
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

        bool requested = CompiledTriggerRuntime83.Requested;
        bool attached = _gslHost?.CompiledTriggersAttached == true;
        RecordShellCheck(CompiledPortalTurntableScenario + ": compiled trigger owner active",
            requested && attached,
            "requested=" + requested + " attached=" + attached +
            " mode=" + CompiledTriggerRuntime83.RequestedMode);
        if (!requested || !attached || _gslHost is null)
        {
            // Default OFF must fail by name, never skip and never pass silently. No other
            // scenario or reference path is touched: this is a new diagnostic only.
            RecordShellCheck(
                CompiledPortalTurntableScenario + ": inactive owner is a named diagnostic failure",
                false,
                "owner inactive; start the window with TRAINZLAB_COMPILED_TRIGGERS=verify|own " +
                "and the M7 window seam installed");
            return;
        }

        int portalsExercised = 0, portalsRefused = 0;
        string portalKeys = "";
        int turntableOffset = -1;
        long drainsBefore = 0, drainsAfter = 0;
        long acceptedBefore = 0, acceptedAfter = 0;
        int commandsQueued = 0;
        bool turntableBound = false;

        Step("attach the typed window binder", () =>
        {
            _gslHost.TickCompiledTriggers(
                _compiledTriggerHost83 ??= new CompiledTriggerWindowHost83(this));
        });
        Step("load a portal/turntable route", () => BeginShellLoad(
            _shellMenu!.Sessions(_options.MapId ?? "british-midlands").First()));
        WaitState(ShellStateKind.Driver, "compiled portal/turntable route");
        WaitFrames(20, "compiled portal/turntable settle");

        Step("exercise portals by stable authoring key", () =>
        {
            if (_gslHost is not { } host || _sim is not { } world || _scene is not { } scene ||
                ActiveShellTrain() is not { } train) return;
            string trainKey = "native-train:" + train.NativeIdentity.ToString(
                System.Globalization.CultureInfo.InvariantCulture);
            string[] keys = scene.Assets.Portals
                .Select(portal => "portal:" + portal.KuidUser.ToString(
                    System.Globalization.CultureInfo.InvariantCulture) + ":" +
                    portal.KuidContent.ToString(
                        System.Globalization.CultureInfo.InvariantCulture))
                .Distinct(StringComparer.Ordinal)
                .Take(2).ToArray();
            portalKeys = string.Join("|", keys);
            foreach (string key in keys)
            {
                if (host.PortalEnterByStableKey(trainKey, key, "enter")) portalsExercised++;
                else portalsRefused++;
                if (host.PortalEnterByStableKey(trainKey, key, "leave")) portalsExercised++;
                else portalsRefused++;
            }
        });
        WaitFrames(2, "compiled portal ticks");

        Step("exercise one turntable command per action", () =>
        {
            if (_gslHost is not { } host || _scene is not { } scene) return;
            if (scene.Turntables.Tables.FirstOrDefault() is not { } table) return;
            turntableOffset = table.Record.RecordOffset;
            string key = "turntable:" + turntableOffset.ToString(
                System.Globalization.CultureInfo.InvariantCulture);
            turntableBound = host.CompiledTriggersTurntableBindings ==
                scene.Turntables.Tables.Count;
            drainsBefore = host.CompiledTriggersTurntableDrains;
            acceptedBefore = host.CompiledTriggersTurntableAccepted;
            // The typed owner queues one command per requested action; the existing window
            // drain owner executes it. The duplicate typed request is deduped by the runtime
            // queue (headless fixture 13/13), so the world queue only sees one command.
            if (_compiledTriggerHost83 is { } binder &&
                binder.TurntableCommand(key, "MoveToNextStop", false)) commandsQueued++;
            UpdateTurntableRuntime(0);
            drainsAfter = host.CompiledTriggersTurntableDrains;
            acceptedAfter = host.CompiledTriggersTurntableAccepted;
        });
        WaitFrames(2, "compiled turntable drain");

        Step("record portal evidence", () =>
            RecordShellCheck(
                CompiledPortalTurntableScenario +
                ": portal enter/leave by stable authoring key",
                portalsExercised > 0 && portalsRefused == 0,
                "exercised=" + portalsExercised + " refused=" + portalsRefused +
                " keys=" + portalKeys));
        Step("record turntable evidence", () =>
        {
            RecordShellCheck(
                CompiledPortalTurntableScenario +
                ": turntable binds one per authored deck (7 on the reference map)",
                turntableBound,
                "bindings=" + (_gslHost?.CompiledTriggersTurntableBindings ?? -1) +
                " tables=" + (_scene?.Turntables.Tables.Count ?? -1));
            RecordShellCheck(
                CompiledPortalTurntableScenario +
                ": one typed turntable command per action reaches the world queue",
                commandsQueued == 1 && drainsAfter - drainsBefore == 1 &&
                acceptedAfter - acceptedBefore >= 1,
                "queued=" + commandsQueued + " drained=" + (drainsAfter - drainsBefore) +
                " accepted=" + (acceptedAfter - acceptedBefore) +
                " offset=" + turntableOffset);
            RecordShellCheck(
                CompiledPortalTurntableScenario +
                ": compiled trigger owner never dispatches to Python (structural)",
                (_gslHost?.CompiledTriggersPythonDispatches ?? -1) == 0,
                "pythonDispatches=" + (_gslHost?.CompiledTriggersPythonDispatches ?? -1));
        });
    }
}
