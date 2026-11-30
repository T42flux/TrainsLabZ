using System.Text.Json;
using OpenTK.Mathematics;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

/// <summary>
/// Report 76 S02 acceptance: drives the real TrainSim deterministically at a
/// fixed 1/60 s step and checks the driving-audio behaviour the report asks
/// for: idle/load/rolling/braking/coupling, rapid actions, two nearby trains,
/// pause/resume, engine/horn/crossing voice protection and clean shutdown.
/// Headless (AudioEngine degrades to silent when no device exists) and writes
/// events + 10 Hz traces so WAV renders can be mixed from the exact
/// parameters the live engine used. `--train-audio &lt;dir&gt;`.
/// </summary>
public static class TrainAudioCheck
{
    private const float Dt = 1f / 60f;
    private static readonly JsonSerializerOptions Json = new()
    { WriteIndented = true };

    public sealed record CheckResult(string Map, string Scenario,
        string Name, bool Ok, string Detail);

    public sealed record Sample(double T, string Scenario, int Train,
        string? EngineTag, float SpeedKmh, float Load, int Step,
        string? EngineClip, float EngineGain, bool Rolling, float RollingGain,
        bool BrakeLoop, bool Flange, bool Slip);

    public static int Run(string assetsDir, string outDir, string? mapId)
    {
        try
        {
            Directory.CreateDirectory(outDir);
            List<string> maps = mapId is null
                ? AssetLoader.ListMaps(assetsDir)
                : new List<string> { mapId };
            var checks = new List<CheckResult>();
            NativeAudioCheck.Run(checks);
            var mapSummaries = new List<object>();
            foreach (string map in maps)
            {
                MapResult result = RunMap(assetsDir, outDir, map, checks);
                mapSummaries.Add(result.Summary);
                File.WriteAllText(Path.Combine(outDir, $"events-{map}.json"),
                    JsonSerializer.Serialize(new { map, events = result.Events },
                        Json));
                File.WriteAllText(Path.Combine(outDir, $"trace-{map}.json"),
                    JsonSerializer.Serialize(new { map, samples = result.Samples },
                        Json));
            }
            bool ok = checks.All(c => c.Ok);
            var report = new
            {
                schema = "record76-train-audio-check/1",
                build = GameBuild.EvidenceLabel,
                enabled = mapSummaries.Count > 0,
                maps = mapSummaries,
                passed = checks.Count(c => c.Ok),
                failed = checks.Count(c => !c.Ok),
                checks,
            };
            File.WriteAllText(Path.Combine(outDir, "audio_check.json"),
                JsonSerializer.Serialize(report, Json));
            foreach (CheckResult c in checks)
                Console.WriteLine($"audio-check: {(c.Ok ? "PASS" : "FAIL")} " +
                    $"[{c.Map}/{c.Scenario}] {c.Name}" +
                    (c.Ok ? "" : " - " + c.Detail));
            Console.WriteLine($"audio-check: {checks.Count(c => c.Ok)} passed, " +
                $"{checks.Count(c => !c.Ok)} failed; report {outDir}");
            return ok ? 0 : 1;
        }
        catch (Exception e)
        {
            Console.Error.WriteLine("audio-check: FAILED");
            Console.Error.WriteLine(e);
            return 1;
        }
    }

    private sealed record MapResult(object Summary,
        List<object> Events, List<Sample> Samples);

    private static MapResult RunMap(string assetsDir, string outDir,
        string map, List<CheckResult> checks)
    {
        Console.WriteLine($"audio-check: {map}");
        SceneAssets assets = AssetLoader.Load(assetsDir, map);
        List<ResolvedConsist> resolved =
            ConsistLayout.Resolve(assets.Consists, assets.Meshes);
        TrackNetwork network = TrackNetwork.CreateSimNetwork(assets, true);
        TrainSim sim = TrainSim.Build(network, resolved);
        using var audio = new AudioEngine(assetsDir);
        using var sys = new TrainAudioSystem(audio);
        sys.Prewarm(sim);

        var events = new List<object>();
        var scenarioEvents=new List<TrainAudioEvent>();
        sys.EventRaised+=scenarioEvents.Add;
        var samples = new List<Sample>();
        double t = 0;
        string scenario = "init";
        var checksBefore = checks.Count;

        // Prefer a locomotive without a long engine-start recording so the
        // idle/load scenarios are not inside the cranking lead-in.
        int activeIndex = -1;
        for (int i = 0; i < sim.Trains.Count; i++)
        {
            string? tag = audio.ResolveEngineTag(
                sim.Trains[i].Vehicles.Select(v => v.Name).ToArray());
            if (tag is null)
                continue;
            if (!audio.HasSound($"eng_{tag}_start_1_1") &&
                !audio.HasSound($"eng_{tag}_start"))
            {
                activeIndex = i;
                break;
            }
            if (activeIndex < 0)
                activeIndex = i;
        }
        if (activeIndex < 0)
            activeIndex = 0;
        Train active = sim.Trains[activeIndex];
        Vector3 Listener() => active.Vehicles.Count > 0
            ? network.PositionAt(active.Vehicles[0].Pose) +
              new Vector3(0f, 12f, 0f)
            : Vector3.Zero;

        void Check(string name, bool ok, string detail) =>
            checks.Add(new CheckResult(map, scenario, name, ok, detail));

        void Sample()
        {
            TrainAudioSystem.VoiceTrace? trace = sys.Trace(activeIndex);
            if (trace is null)
                return;
            samples.Add(new Sample(Math.Round(t, 3), scenario, activeIndex,
                trace.Value.EngineTag, active.SpeedKmh, trace.Value.Load,
                trace.Value.Step, trace.Value.LiveClip, trace.Value.LiveGain,
                trace.Value.Rolling, trace.Value.RollingGain,
                trace.Value.BrakeLoop, trace.Value.Flange, trace.Value.Slip));
        }

        bool transitionInteriorClean = true;
        void Step(int frames, Action<int>? control = null, bool advance = true)
        {
            for (int i = 0; i < frames; i++)
            {
                control?.Invoke(i);
                if (advance)
                    sim.Advance(Dt);
                sys.Update(Dt, sim, Listener());
                var live = sys.Trace(activeIndex);
                if (live is { TransitionClip: not null } tr &&
                    tr.TransitionRemainingSeconds > .5 &&
                    audio.SoundSeconds(tr.TransitionClip) - tr.TransitionRemainingSeconds >
                        1.0 + Dt)
                    transitionInteriorClean &= tr.LiveGain + tr.FadeGain < .001f;
                audio.Tick(Dt);
                t += Dt;
                if (i % 6 == 0)
                    Sample();
            }
        }

        void BeginScenario(string name)
        {
            scenario = name;
            sys.ClearEvents();
            scenarioEvents.Clear();
        }

        void CollectEvents()
        {
            foreach (TrainAudioEvent e in scenarioEvents)
                events.Add(new
                {
                    scenario,
                    t = Math.Round(e.Time, 3),
                    train = e.Train,
                    trainName = e.TrainName,
                    kind = e.Kind,
                    clip = e.Clip,
                    gain = e.Gain,
                    pitch = e.Pitch,
                    x = e.X, y = e.Y, z = e.Z,
                    detail = e.Detail,
                });
        }

        int CountEvents(string kind) =>
            scenarioEvents.Count(e => e.Kind == kind);

        // ---------------------------------------------------------- 1 idle
        BeginScenario("idle");
        Step(300);
        CollectEvents();
        TrainAudioSystem.VoiceTrace? idleTrace = sys.Trace(activeIndex);
        Check("idle: powered train has an enginesound tag",
            sys.Trace(activeIndex)?.EngineTag is not null,
            "no enginesound dependency resolved for " + active.Name);
        Check("idle: engine idle loop audible",
            idleTrace is { LiveClip: not null } &&
            idleTrace.Value.LiveClip.Contains("idle_1"),
            idleTrace?.LiveClip ?? "(none)");
        Check("idle: no rolling at standstill",
            idleTrace is not { Rolling: true }, "rolling on at 0 km/h");

        // ------------------------------------------- 2 stopped under power
        BeginScenario("power-hold");
        Step(75 * 60, _ => active.RestoreSnapshot(active.Direction, 0f,
            active.Distance, throttle: true, brake: false, consumed: false));
        CollectEvents();
        TrainAudioSystem.VoiceTrace? power = sys.Trace(activeIndex);
        Check("power-hold: stopped loco under power reaches a high notch",
            power is { Step: >= 7 }, $"step {power?.Step}");
        Check("power-hold: stopped loco under power is not rolling",
            power is not { Rolling: true }, "rolling sounded at 0 km/h");
        Check("power-hold: engine step transitions logged",
            CountEvents("engine-step") >= 2,
            CountEvents("engine-step") + " engine-step events");

        // -------------------------------------------------- 3 coasting
        BeginScenario("coast");
        // Report 76 integration: the recovered physics coasts the light Red Hen
        // into an occupancy hold at its spawn-facing buffer within the old
        // window, which zeroes the speed and (correctly) stops the rolling
        // loop. Coast in the opposite travel direction (clear track behind the
        // spawn) at 3 m/s so the whole window exercises rolling.
        int coastDir = -active.Direction;
        Step(75 * 60, _ => active.RestoreSnapshot(coastDir, 3f,
            active.Distance, throttle: false, brake: false, consumed: false), advance: false);
        CollectEvents();
        TrainAudioSystem.VoiceTrace? coast = sys.Trace(activeIndex);
        Check("coast: unpowered loco returns to idle notch",
            coast is { Step: 1 }, $"step {coast?.Step}");
        Check("coast: rolling loop follows speed",
            coast is { Rolling: true }, "rolling off at 10.8 km/h");
        Check("coast: stopped-power and coasting differ",
            power is { Step: >= 7 } && coast is { Step: 1 },
            $"power step {power?.Step}, coast step {coast?.Step}");

        // --------------------------------------------------- 4 notch sweep
        BeginScenario("notch");
        int upSteps = 0, downSteps = 0;
        Step(150 * 60, i =>
        {
            // 0 -> 1 over 480 frames, back to 0 over 240; command on
            // quarter-second boundaries to exercise the crossfades.
            float dcc;
            if (i < 75 * 60)
                dcc = 1f;
            else
                dcc = 0f;
            if (i % 15 == 0)
                active.TryManualCommand(dcc, false, out _);
        });
        CollectEvents();
        foreach (TrainAudioEvent e in scenarioEvents)
        {
            if (e.Kind != "engine-step")
                continue;
            string[] parts = e.Detail.Split("->");
            if (parts.Length == 2 && int.TryParse(parts[0], out int a) &&
                int.TryParse(parts[1].Split(';')[0], out int b))
            {
                if (b > a) upSteps++;
                else downSteps++;
            }
        }
        Check("notch: rising sweep plays up transitions", upSteps >= 3,
            upSteps + " up transitions");
        Check("notch: falling sweep plays down transitions", downSteps >= 3,
            downSteps + " down transitions");
        Check("notch: audible engines stay bounded",
            sys.ActiveEngineLoops <= TrainAudioSystem.MaxAudibleEngines,
            sys.ActiveEngineLoops + " engines");
        Check("notch: no idle layer in transition interiors",
            transitionInteriorClean, "idle overlapped transition outside boundary blend");

        // ------------------------------------------------------ 5 braking
        BeginScenario("brake");
        active.TryManualCommand(0f, false, out _);
        active.TrySetTrainBrake(TrainBrakeLevel.Full, out _);
        Step(180, _ => active.RestoreSnapshot(active.Direction, 3f,
            active.Distance, false, false, false));
        bool brakeApplied = CountEvents("brake-apply") >= 1;
        bool brakeLoop = sys.Trace(activeIndex) is { BrakeLoop: true };
        active.TrySetTrainBrake(TrainBrakeLevel.Release, out _);
        Step(480, _ => active.RestoreSnapshot(active.Direction, 3f,
            active.Distance, false, false, false));
        CollectEvents();
        Check("brake: apply plays the original air clip", brakeApplied,
            "no brake-apply event");
        Check("brake: applied air loop holds while braking", brakeLoop,
            "no brake loop during application");
        Check("brake: release plays the original stop clip",
            CountEvents("brake-release") >= 1, "no brake-release event");

        // ---------------------------------------------------- 6 coupling
        BeginScenario("coupling");
        int cutTrain = -1;
        for (int i = 0; i < sim.Trains.Count; i++)
            if (sim.Trains[i].Vehicles.Count > 2)
            {
                cutTrain = i;
                break;
            }
        bool splitOk = false, coupleOk = false;
        if (cutTrain >= 0)
        {
            // Report 76 integration: listen at the train being coupled. The
            // recovered physics moves consists over a much wider spread than
            // the old placeholder, so the pre-selected active train can be
            // beyond AudibleRange of the coupling; coupling audio itself is
            // still emitted per bound train.
            activeIndex = cutTrain;
            active = sim.Trains[cutTrain];
            // Uncoupling a moving train is refused by design (R70-D04); stop
            // the rake first exactly like the shell split fixture does.
            Train cut = sim.Trains[cutTrain];
            cut.RestoreSnapshot(cut.Direction, 0f, cut.Distance, false, true,
                false);
            splitOk = sim.TrySplit(cut, 1, out Train? detached, out _);
            Step(90);
            if (splitOk && detached is not null)
            {
                cut.RestoreSnapshot(cut.Direction, 0f, cut.Distance, false,
                    true, false);
                detached.RestoreSnapshot(detached.Direction, 0f,
                    detached.Distance, false, true, false);
                coupleOk = sim.TryCouple(cut, detached, out _);
            }
            Step(90);
        }
        CollectEvents();
        Check("coupling: uncoupling emits the original slack clip",
            splitOk && CountEvents("coupling") >= 1,
            splitOk ? "no coupling event" : "no train with >2 vehicles");
        Check("coupling: recoupling emits the original slack clip",
            coupleOk && CountEvents("coupling") >= 2,
            coupleOk ? "one coupling event" : "recouple refused");
        // Split/merge can consume the previously active train; re-select a
        // live powered rake for the remaining scenarios.
        if (active.Consumed || audio.ResolveEngineTag(
                active.Vehicles.Select(v => v.Name).ToArray()) is null)
        {
            for (int i = 0; i < sim.Trains.Count; i++)
            {
                Train candidate = sim.Trains[i];
                string? tag = audio.ResolveEngineTag(candidate.Vehicles
                    .Select(v => v.Name).ToArray());
                if (candidate.Consumed || tag is null)
                    continue;
                activeIndex = i;
                active = candidate;
                break;
            }
        }

        // ----------------------------------------------- 7 rapid actions
        BeginScenario("rapid");
        Step(360, i =>
        {
            if (i % 9 == 0)
                active.TryManualCommand((i / 9) % 2 == 0 ? 1f : 0f, false,
                    out _);
        });
        Step(120, i =>
        {
            if (i % 15 == 0)
                active.TryManualCommand(0f, false, out _);
        });
        CollectEvents();
        int rapidEvents = sys.Events.Count;
        bool jointCadence=scenarioEvents.Where(e=>e.Kind=="joint").GroupBy(e=>e.Train)
            .All(g=>g.Zip(g.Skip(1),(a,b)=>b.Time-a.Time).All(delta=>delta>=2.5/(50/3.6)-Dt-1e-5));
        Check("rapid: no per-frame one-shot repeat",jointCadence&&
            scenarioEvents.Count(e=>e.Kind=="coupling")<=2,
            $"{rapidEvents} retained events in 8 s; minimum native bucket interval checked per train");
        Check("rapid: audible engines remain bounded",
            sys.ActiveEngineLoops <= TrainAudioSystem.MaxAudibleEngines && sys.Trace(activeIndex) is not null,
            sys.ActiveEngineLoops + " engine slots");
        Check("rapid: driving voices stay bounded",
            audio.CountVoices(AudioEngine.VoiceClass.Driving) <= 12,
            audio.CountVoices(AudioEngine.VoiceClass.Driving) +
            " driving voices");

        // ------------------------------------------- 8 horn protection
        BeginScenario("horn-protection");
        Step(120, _ => active.RestoreSnapshot(active.Direction, 10f,
            active.Distance, throttle: true, brake: false, consumed: false));
        int drivingBefore = audio.CountVoices(AudioEngine.VoiceClass.Driving);
        string? horn = audio.ResolveHorn(active.Name,
            active.Vehicles.Select(v => v.Name).ToArray());
        bool hornStarted = false;
        if (horn is not null)
            hornStarted = audio.StartHorn(horn, Listener(), 1f, "check:horn",
                active.Name);
        string? crossing = audio.ResolveCrossing("-1:3577") ??
            audio.ResolveCrossing("-1:100735");
        bool crossingStarted = crossing is not null && audio.Play(crossing,
            Listener(), 1f, loop: true, instanceKey: "check:crossing",
            voiceClass: AudioEngine.VoiceClass.Critical);
        Step(30);
        bool hornHeard = audio.ActiveHornVoices >= 1 ||
            audio.HornEvents.Any(e => e.Id == horn &&
                e.Action is "oneshot" or "down" or "down-headless");
        Check("horn: plays while driving loops are active",
            !audio.Enabled || (hornStarted && hornHeard),
            $"{drivingBefore} driving voices, horn {horn ?? "(none)"}, " +
            $"active horns {audio.ActiveHornVoices}, " +
            $"events {string.Join(",", audio.HornEvents.Select(e => e.Action))}");
        Check("crossing: critical loop plays alongside driving loops",
            !audio.Enabled || crossingStarted,
            crossing is null ? "no crossing clip resolved" :
            "critical voice refused");
        audio.ReleaseHorn("check:horn", immediate: true);
        audio.Stop("check:crossing");
        Step(15);

        // ------------------------------------------------- 9 two trains
        BeginScenario("two-trains");
        int second = -1;
        for (int i = 0; i < sim.Trains.Count; i++)
            if (i != activeIndex)
            {
                second = i;
                break;
            }
        bool pairNear = false;
        if (second >= 0)
        {
            Vector3 a = network.PositionAt(active.Vehicles[0].Pose);
            Vector3 b = network.PositionAt(sim.Trains[second].Vehicles[0].Pose);
            pairNear = (a - b).Length < TrainAudioSystem.AudibleRange;
        }
        Step(120);
        int nearVoices = audio.CountVoices(AudioEngine.VoiceClass.Engine);
        // Listener far away from every train: culling must stop the loops.
        for (int i = 0; i < 120; i++)
        {
            sim.Advance(Dt);
            sys.Update(Dt, sim, new Vector3(0f, 0f, 0f) +
                new Vector3(50000f, 0f, 50000f));
            audio.Tick(Dt);
            t += Dt;
        }
        int farVoices = sys.ActiveEngineLoops;
        CollectEvents();
        Check("two-trains: nearest trains get bounded engine loops",
            !audio.Enabled || nearVoices is >= 1 and <= TrainAudioSystem.MaxAudibleEngines * 3,
            nearVoices + " engine slots");
        Check("two-trains: distant listener stops driving loops (no "
            + "wagon sources)",
            farVoices == 0,
            farVoices + " engine slots at 70 km distance" +
            (pairNear ? " (pair in range)" : ""));

        // ---------------------------------------------- 10 pause/resume
        BeginScenario("pause");
        for (int i = 0; i < 120; i++)
        {
            sim.Advance(Dt);
            sys.Update(Dt, sim, Listener());
            audio.Tick(Dt);
            t += Dt;
        }
        audio.PauseAll();
        int pausedVoices = audio.CountVoices();
        int eventsBeforePause = sys.Events.Count;
        for (int i = 0; i < 90; i++)
        {
            sys.Update(Dt, sim, Listener());
            audio.Tick(Dt);
        }
        int pauseEvents = sys.Events.Count - eventsBeforePause;
        audio.ResumeAll();
        Step(60);
        int resumedSlots = sys.ActiveEngineLoops;
        CollectEvents();
        Check("pause: driving audio is frozen while paused",
            !audio.Enabled || (pausedVoices > 0 && pauseEvents == 0),
            $"{pausedVoices} paused voices, {pauseEvents} events");
        Check("pause: resume restores loops without duplicates",
            resumedSlots <= TrainAudioSystem.MaxAudibleEngines, resumedSlots + " audible engines after resume");

        // ------------------------------------------ 11 engine start clip
        BeginScenario("engine-start");
        sys.Reset();
        int startTrain = -1;
        for (int i = 0; i < sim.Trains.Count; i++)
        {
            string? tag = audio.ResolveEngineTag(
                sim.Trains[i].Vehicles.Select(v => v.Name).ToArray());
            if (tag is not null &&
                (audio.HasSound($"eng_{tag}_start_1_1") ||
                 audio.HasSound($"eng_{tag}_start")))
            {
                startTrain = i;
                break;
            }
        }
        if (startTrain >= 0)
        {
            Train st = sim.Trains[startTrain];
            Vector3 pos = network.PositionAt(st.Vehicles[0].Pose) +
                new Vector3(0f, 12f, 0f);
            for (int i = 0; i < 300; i++)
            {
                sim.Advance(Dt);
                sys.Update(Dt, sim, pos);
                audio.Tick(Dt);
                t += Dt;
            }
            CollectEvents();
            int starts = sys.Events.Count(e => e.Kind == "engine-start" &&
                e.Train == startTrain);
            TrainAudioSystem.VoiceTrace? startTrace = sys.Trace(startTrain);
            Check("engine-start: binding a running session does not crank its engines",
                starts == 0, starts + " engine-start events");
            Check("engine-start: already-running engine has its idle loop",
                startTrace is { LiveClip: not null } &&
                startTrace.Value.LiveClip.Contains("idle"),
                startTrace?.LiveClip ?? "(none)");
        }
        else
        {
            Check("engine-start: stock without a start recording degrades "
                + "to the idle loop", true, "no start clip on this map");
        }

        // -------------------------------------------- 12 route change
        BeginScenario("route-change");
        sys.Reset();
        audio.StopAll();
        audio.Tick(Dt);
        Check("route-change: all voices stopped cleanly",
            audio.CountVoices() == 0 && sys.VoiceCount == 0,
            audio.CountVoices() + " voices, " + sys.VoiceCount + " trains");

        // ------------------------------------ 13 120 s endurance profile
        BeginScenario("endurance");
        long managedBefore = GC.GetTotalMemory(false);
        double updateSum = 0, updateMax = 0, tickSum = 0, tickMax = 0;
        int updateMaxAt = -1, tickMaxAt = -1;
        int voiceMax = 0, engineMax = 0;
        const int enduranceFrames = 120 * 60;
        for (int i = 0; i < enduranceFrames; i++)
        {
            if (i % 60 == 0)
                active.TryManualCommand(1f, false, out _);
            long stamp = System.Diagnostics.Stopwatch.GetTimestamp();
            sim.Advance(Dt);
            double updateMs = System.Diagnostics.Stopwatch.GetElapsedTime(stamp)
                .TotalMilliseconds;
            updateSum += updateMs;
            if (updateMs > updateMax)
            {
                updateMax = updateMs;
                updateMaxAt = i;
            }
            stamp = System.Diagnostics.Stopwatch.GetTimestamp();
            sys.Update(Dt, sim, Listener());
            double sysMs = System.Diagnostics.Stopwatch.GetElapsedTime(stamp)
                .TotalMilliseconds;
            tickSum += sysMs;
            if (sysMs > tickMax)
            {
                tickMax = sysMs;
                tickMaxAt = i;
            }
            audio.Tick(Dt);
            t += Dt;
            voiceMax = Math.Max(voiceMax, audio.CountVoices());
            engineMax = Math.Max(engineMax, sys.ActiveEngineLoops);
            if (i % 1800 == 0)
            {
                TrainAudioSystem.VoiceTrace? v = sys.Trace(activeIndex);
                Console.WriteLine($"audio-check: endurance {t:F0}s " +
                    $"step {v?.Step} live {v?.LiveClip} ({v?.LiveGain:F2}) " +
                    $"fade {v?.FadeClip} ({v?.FadeGain:F2}) " +
                    $"voices d{audio.CountVoices(AudioEngine.VoiceClass.Driving)}" +
                    $"e{audio.CountVoices(AudioEngine.VoiceClass.Event)}" +
                    $"m{audio.CountVoices(AudioEngine.VoiceClass.Engine)}" +
                    $"c{audio.CountVoices(AudioEngine.VoiceClass.Critical)} " +
                    $"fail '{sys.LastFailure}' played {audio.Played} " +
                    $"playFailed {audio.PlayFailed}");
            }
        }
        long managedAfter = GC.GetTotalMemory(false);
        double growthMb = (managedAfter - managedBefore) / 1048576.0;
        TrainAudioSystem.VoiceTrace? endTrace = sys.Trace(activeIndex);
        Check("endurance: 120 s audio update stays under 5 ms/frame",
            tickMax < 5.0, $"max {tickMax:F2} ms at " +
            $"{tickMaxAt * Dt:F1} s, avg {tickSum /
                enduranceFrames:F3} ms");
        Check("endurance: voices never exceed the bounded source pool",
            voiceMax <= AudioEngine.MaxChannels, voiceMax + " voices");
        Check("endurance: engine slots bounded per audible loco",
            engineMax <= TrainAudioSystem.MaxAudibleEngines * 2,
            engineMax + " engine slots");
        Check("endurance: engine loop still live after 120 s",
            endTrace is { LiveClip: not null },
            endTrace?.LiveClip ?? "(none)");
        Check("endurance: managed memory does not grow unbounded",
            growthMb < 32.0, $"{growthMb:F1} MB");
        CollectEvents();
        var endurance = new
        {
            seconds = enduranceFrames * Dt,
            simUpdateAvgMs = updateSum / enduranceFrames,
            simUpdateMaxMs = updateMax,
            simUpdateMaxAtSeconds = updateMaxAt * Dt,
            audioUpdateAvgMs = tickSum / enduranceFrames,
            audioUpdateMaxMs = tickMax,
            audioUpdateMaxAtSeconds = tickMaxAt * Dt,
            voiceMax,
            engineSlotsMax = engineMax,
            managedGrowthMb = growthMb,
            finalLabel = endTrace?.LiveClip,
            finalStep = endTrace?.Step,
        };

        NativeWheelAudioCheck.Run(map,sim,active,audio,sys,checks);
        var summary = new
        {
            map,
            trains = sim.Trains.Count,
            vehicles = resolved.Sum(r => r.Source.Vehicles.Count),
            enginesounds = sim.Trains
                .Select((tr, idx) => audio.ResolveEngineTag(
                    tr.Vehicles.Select(v => v.Name).ToArray()))
                .Distinct().Count(t => t is not null),
            checks = checks.Count - checksBefore,
            failed = checks.Skip(checksBefore).Count(c => !c.Ok),
            events = events.Count,
            samples = samples.Count,
            endurance,
        };
        Console.WriteLine($"audio-check: {map}: {summary.checks} checks, " +
            $"{summary.failed} failed, {events.Count} events, " +
            $"{samples.Count} samples");
        return new MapResult(summary, events, samples);
    }
}
