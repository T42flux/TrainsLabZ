using System.Text.Json;
using System.Diagnostics;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

/// <summary>
/// `--vm-tests` driver (report 33): the Python acceptance harness (T1-T5,
/// `ja-lab/vm/gsl_host.py --tests`) plus two engine-side checks - a live-wire
/// run of the sidecar against the real union network/consists, and the
/// graceful fallback when the sidecar path is missing. Writes its log to
/// `ja-lab/out/vm_host/vm_host_tests.log`.
/// </summary>
public static class VmHostTests
{
    public static int Run(string assetsDir, string jaLab, string? outputDir = null)
    {
        string outDir = outputDir is null ? Path.Combine(jaLab, "out", "vm_host") : Path.GetFullPath(outputDir);
        Directory.CreateDirectory(outDir);
        string logPath = Path.Combine(outDir, "vm_host_tests.log");
        File.WriteAllText(logPath,
            $"vm-host tests {DateTime.Now:yyyy-MM-dd HH:mm:ss}\n");
        int failures = 0;
        failures += RunPythonTests(assetsDir, jaLab, outDir, logPath);
        failures += RunLiveWire(assetsDir, jaLab, logPath);
        failures += RunLiveCheckpointAndControlRouting(assetsDir, jaLab, logPath);
        failures += RunLiveAspectFeed(assetsDir, jaLab, logPath);
        failures += RunSoundBackend(assetsDir, logPath);
        failures += RunFallback(jaLab, logPath);
        Console.WriteLine(failures == 0
            ? "vm-tests: OK"
            : $"vm-tests: {failures} FAILED");
        return failures == 0 ? 0 : 1;
    }

    private static void Log(string path, string text)
    {
        Console.WriteLine(text);
        File.AppendAllText(path, text + Environment.NewLine);
    }

    private static string FindSidecar(string jaLab, string? explicitPath)
    {
        var candidates = new List<string>();
        if (!string.IsNullOrEmpty(explicitPath))
            candidates.Add(explicitPath);
        candidates.Add(RuntimePaths.Sidecar());
        candidates.Add(Path.Combine(jaLab, "vm", "gsl_host.py"));
        candidates.Add(Path.Combine(Directory.GetCurrentDirectory(), "..",
            "ja-lab", "vm", "gsl_host.py"));
        candidates.Add(Path.Combine(AppContext.BaseDirectory, "..", "..", "..",
            "..", "ja-lab", "vm", "gsl_host.py"));
        foreach (string candidate in candidates)
        {
            string full = Path.GetFullPath(candidate);
            if (File.Exists(full))
                return full;
        }
        return Path.GetFullPath(candidates[^1]);
    }

    /// <summary>Sidecar T1-T5 harness (real GSL scripts, real route graph).</summary>
    private static int RunPythonTests(string assetsDir, string jaLab, string outDir, string logPath)
    {
        Log(logPath, "[vm-tests] python harness (T1-T5) ...");
        string sidecar = FindSidecar(jaLab, null);
        if (!File.Exists(sidecar))
        {
            Log(logPath, $"  FAIL: sidecar not found: {sidecar}");
            return 1;
        }
        var psi = new ProcessStartInfo
        {
            FileName = "python",
            WorkingDirectory = Path.GetDirectoryName(sidecar)!,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        foreach (string a in new[] { "-X", "utf8", sidecar, "--tests",
                     "--map", Path.Combine(assetsDir, "maps", "british-midlands"),
                     "--out", outDir })
            psi.ArgumentList.Add(a);
        using Process? proc = Process.Start(psi);
        if (proc is null)
        {
            Log(logPath, "  FAIL: could not start python");
            return 1;
        }
        string stdout = proc.StandardOutput.ReadToEnd();
        string stderr = proc.StandardError.ReadToEnd();
        proc.WaitForExit();
        foreach (string line in stdout.Split('\n'))
            if (!string.IsNullOrWhiteSpace(line))
                Log(logPath, "  " + line.TrimEnd());
        if (!string.IsNullOrWhiteSpace(stderr))
            Log(logPath, "  stderr: " + stderr.Trim());
        bool ok = proc.ExitCode == 0;
        Log(logPath, ok
            ? "  PASS: T1-T5"
            : $"  FAIL: python harness exit {proc.ExitCode}");
        return ok ? 0 : 1;
    }

    /// <summary>Live sidecar over the real union network + three consists.</summary>
    private static int RunLiveWire(string assetsDir, string jaLab, string logPath)
    {
        Log(logPath, "[vm-tests] live wire (engine network + sidecar) ...");
        try
        {
            SceneAssets assets = AssetLoader.Load(assetsDir);
            List<ResolvedConsist> resolved =
                ConsistLayout.Resolve(assets.Consists, assets.Meshes);
            TrackNetwork network = TrackNetwork.CreateSimNetwork(assets);
            TrainSim sim = TrainSim.Build(network, resolved);
            var state = new SimGslState { Sim = sim };
            // report 72 A01: the feed carries the per-locomotive horn id;
            // Train::SoundHorn must come back as that id, not a generic one.
            using var hornAudio = new AudioEngine(assetsDir);
            string? train0Horn = null;
            if (sim.Trains.Count > 0 && assets.Consists.Count > 0)
                train0Horn = hornAudio.ResolveHorn(sim.Trains[0].Name,
                    assets.Consists[0].Vehicles.Select(v => v.Name).ToList());
            state.TrainHorns = new[] { train0Horn };
            string sidecar = FindSidecar(jaLab, null);
            string mapDir = Path.Combine(assetsDir, "maps", assets.MapId);
            string bridge = RuntimePaths.Bridge(sidecar);
            string hostLog = Path.Combine(Path.GetDirectoryName(logPath)!, "vm_host_tests_host.log");
            using GslHost? host = GslHost.TryStart(sidecar, mapDir, bridge,
                null, 15f, hostLog);
            if (host is null)
            {
                Log(logPath, $"  FAIL: host unavailable ({sidecar})");
                return 1;
            }
            int br4 = host.Signals.Count(s => s.Kuid == "-1:575");
            Log(logPath, $"  sidecar: {host.Signals.Count} signals, " +
                         $"{br4} Signal_BR_4, {host.Status}");
            if (host.Signals.Count < 14 || br4 < 14)
            {
                Log(logPath, "  FAIL: fewer than 14 Signal_BR_4 connected");
                return 1;
            }
            var clock = Stopwatch.StartNew();
            int frames = 0;
            while (clock.Elapsed.TotalSeconds < 12.0 && host.Replies < 8)
            {
                sim.Advance(SimCheck.FixedDt);
                host.Frame(clock.Elapsed.TotalSeconds, state);
                host.Poll();
                if (++frames % 120 == 0)
                    Thread.Sleep(20);
            }
            host.Poll();
            int decided = host.States.Count(s => s.HasLamp);
            Log(logPath, $"  frames {frames}, replies {host.Replies}, " +
                         $"stalls {host.Stalls}, decided lamps {decided}");
            int routeObjects = host.RouteObjects.Count;
            int crossings = host.RouteObjects.Count(o => o.Kind == "crossing");
            int levers = host.RouteObjects.Count(
                o => o.Kind == "junction_lever");
            int marks = host.RouteObjects.Count(o => o.Kind == "trackmark");
            int railEnds = host.RouteObjects.Count(
                o => o.Kind == "trackside");
            Log(logPath, $"  route objects: {routeObjects} ({marks} mark / " +
                         $"{crossings} crossing / {railEnds} rail end / " +
                         $"{levers} lever), crossing views " +
                         $"{host.Crossings.Count}, lever views " +
                         $"{host.Levers.Count}");
            // report 50: the horn round-trips through Train::SoundHorn and
            // comes back as a host sound event on the next frame reply.
            host.Horn(0);
            for (int i = 0; i < 30 && host.SoundEvents == 0; i++)
            {
                sim.Advance(SimCheck.FixedDt);
                host.Frame(clock.Elapsed.TotalSeconds, state);
                host.Poll();
                Thread.Sleep(50);
            }
            IReadOnlyList<GslSoundEvent> sounds = host.DrainSounds();
            string? heard = sounds
                .Where(e => e.Name.Contains("horn",
                    StringComparison.OrdinalIgnoreCase))
                .Select(e => e.Name).FirstOrDefault();
            bool horn = train0Horn is null
                ? heard is not null
                : heard == train0Horn;
            Log(logPath, $"  sound events: {sounds.Count} (" +
                         $"{string.Join(", ", sounds.Select(e => e.Name))}), " +
                         $"horn {heard ?? "MISSING"}" +
                         (train0Horn is null ? "" :
                          $" expected {train0Horn}") +
                         $" {(horn ? "OK" : "MISMATCH")}");
            foreach (GslVmError err in host.VmErrors.Take(5))
                Log(logPath, $"  vm-error: {err.Entry} {err.Obj} {err.Error}");
            // crossing probe: park a synthetic train on a crossing's own edge
            // and watch the VM close the barrier through the frame view.
            GslRouteObject? xing = host.RouteObjects.FirstOrDefault(
                o => o.Kind == "crossing");
            bool crossingOk = false;
            if (xing is not null)
            {
                var probe = new ProbeState
                {
                    Trains = new[]
                    {
                        new GslTrainFeed(99, "XING_PROBE", 0f,
                            new[]
                            {
                                new GslVehicleFeed(0, xing.Edge, xing.T, 1,
                                    20f),
                            }),
                    },
                };
                double t = clock.Elapsed.TotalSeconds;
                for (int i = 0; i < 60 && !crossingOk; i++)
                {
                    host.Frame(t, probe);
                    t += 0.1;
                    Thread.Sleep(40);
                    host.Poll();
                    crossingOk = host.Crossings.Any(c =>
                        c.Closed && c.Index == xing.Index);
                }
                Log(logPath, $"  crossing probe [{xing.Index}] edge " +
                             $"{xing.Edge}: " +
                             (crossingOk ? "CLOSED seen" : "no closure"));
            }
            // report 55: engine-side autopilot acceptance. The VM resolves a
            // same-chain target from SetAutopilotTarget, the engine adopts the
            // frame control and reaches it; a script stop-train then changes
            // speed, and clearing it resumes.
            bool autopilotOk = false;
            try
            {
                autopilotOk = RunAutopilotCheck(sim, network, host, logPath,
                    clock);
            }
            catch (Exception e)
            {
                Log(logPath, "  FAIL: autopilot check threw: " + e.Message);
            }
            foreach (GslSignalState st in host.States)
            {
                if (st.Index < host.Signals.Count && st.Decided)
                {
                    GslSignalInfo info = host.Signals[st.Index];
                    Log(logPath, $"    lamp {info.Kuid} {info.Name} " +
                        $"state {st.State} reason {st.Reason} " +
                        $"pos {info.Position.X:F0},{info.Position.Y:F0}," +
                        $"{info.Position.Z:F0} col {st.Color.X:F2}," +
                        $"{st.Color.Y:F2},{st.Color.Z:F2}");
                }
            }
            string? statics = host.SaveStatics();
            bool staticsOk = statics is not null &&
                statics.Contains("gsl-vm-statics/v2");
            if (!staticsOk)
                Log(logPath, "  FAIL: statics save missing/invalid");
            bool objectsOk = routeObjects >= 60 && crossings >= 15 &&
                             levers >= 20 && marks >= 20 && railEnds >= 5;
            if (!objectsOk)
                Log(logPath, "  FAIL: attach registries incomplete");
            if (!horn)
                Log(logPath, "  FAIL: horn produced no sound event");
            if (!crossingOk)
                Log(logPath, "  FAIL: crossing probe did not close");
            if (!autopilotOk)
                Log(logPath, "  FAIL: autopilot target/stop check");
            bool ok = host.Replies >= 8 && staticsOk && objectsOk && horn &&
                      crossingOk && autopilotOk && host.Signals.Count >= 29;
            Log(logPath, ok
                ? "  PASS: live wire (replies + statics + objects + horn + " +
                  "crossing + autopilot)"
                : "  FAIL: live wire");
            foreach (string line in host.DrainStderr())
                Log(logPath, "  sidecar-err: " + line);
            return ok ? 0 : 1;
        }
        catch (Exception e)
        {
            Log(logPath, "  FAIL: " + e);
            return 1;
        }
    }

    /// <summary>report 55: script-issued SetAutopilotTarget resolves against
    /// the live route, the engine reaches it; a script stop-train control
    /// changes speed and clearing it resumes. All crossings of the state are
    /// made by the real engine adopt/Advance code, not by typed defaults.</summary>
    private static bool RunAutopilotCheck(TrainSim sim, TrackNetwork network,
        GslHost host, string logPath, Stopwatch clock)
    {
        Train drive = sim.Trains[0];
        // continue beyond the crossing probe's frame clock (rate limiter)
        double t = clock.Elapsed.TotalSeconds + 10.0;
        var realState = new SimGslState { Sim = sim };
        bool PublishBeforeControl(IGslStateSource feed)
        {
            // Frame() refuses a new feed while an earlier probe is in flight.
            // A fixed sleep could therefore send control against the old probe's
            // train roster. Require an acknowledged frame built from this feed.
            int before=host.FramesSent, targetFrame=0;
            var wait=Stopwatch.StartNew();
            while(wait.Elapsed.TotalSeconds<15)
            {
                host.Poll();
                if(targetFrame==0)
                {
                    host.Frame(t,feed);t+=.1;
                    if(host.FramesSent>before)targetFrame=host.FramesSent;
                }
                if(targetFrame>0 && host.FramesAcknowledged>=targetFrame)return true;
                Thread.Sleep(20);
            }
            Log(logPath,"  autopilot: required feed was not acknowledged before control");
            return false;
        }

        // Place the drive near a source crossing and target a point on the
        // far side: the crossing run proves the engine and the VM share this
        // stretch of route, so SetAutopilotTarget resolves a real placement
        // (station-yard edges stub through junctions the two graphs rank
        // differently).
        GslRouteObject? x = host.RouteObjects.FirstOrDefault(
            o => o.Kind == "crossing" && o.Edge >= 0 &&
                 o.Edge < network.Track.EdgeCount);
        if (x is null)
        {
            Log(logPath, "  autopilot: no crossing placement for the target");
            return false;
        }
        float xlen = network.Edge(x.Edge).Length;
        float crossS = Math.Clamp(x.T, 0f, 1f) * xlen;
        var cpose = new TrackPose { Edge = x.Edge, S = crossS, Dir = 1 };
        TrackPose start = network.Advance(cpose, -100f);
        drive.PlaceFrontAt(start);
        float? ahead = drive.DistanceToTarget((x.Edge, crossS));
        if (ahead is null || ahead.Value > 600f)
        {
            drive.Reverse();
            drive.PlaceFrontAt(start);
            ahead = drive.DistanceToTarget((x.Edge, crossS));
        }
        if (ahead is null)
        {
            Log(logPath, "  autopilot: crossing not reachable from either side");
            return false;
        }

        // the crossing probe replaced the feed: re-announce the real trains
        // before the script-issued control, or the sidecar has no train 0.
        if(!PublishBeforeControl(realState))return false;
        // Anchor the target on the crossing's own edge: the sidecar attached that crossing
        // there, so both graphs resolve the point. A WalkFromFront target can land on an edge
        // the two graphs rank differently (junction stubs), which the VM cannot resolve.
        float crossT = Math.Clamp(crossS / MathF.Max(xlen, 1e-3f), 0f, 0.999f);
        (int Edge, float T) target = (x.Edge, crossT);
        host.SendControl(drive.ConsistIndex, target: target, label: "vm55");
        // The sidecar can be slow under load (asset decoding has been observed at 3.6 s),
        // so wait for the control reply up to ~15 s instead of a fixed 60 frames; the frame
        // content and assertions are unchanged.
        GslTrainControl? ctl = null;
        for (int i = 0; i < 300; i++)
        {
            host.Frame(t, realState);
            t += 0.1;
            Thread.Sleep(20);
            host.Poll();
            ctl = host.Controls.FirstOrDefault(
                c => c.Index == drive.ConsistIndex);
            if (ctl?.Target is not null)
                break;
        }
        float engineAhead = drive.DistanceToTarget(target) ?? float.NaN;
        if (ctl?.Target is not { Ok: true } ct ||
            ct.Distance is not (> 5f and < 1000f))
        {
            Log(logPath, $"  autopilot: target e{target.Edge} " +
                         $"t{target.T:F3} did not resolve (ok " +
                         $"{ctl?.Target?.Ok}, dist {ctl?.Target?.Distance}, " +
                         $"err {ctl?.Target?.Error}; engine ahead " +
                         $"{engineAhead}]");
            return false;
        }
        drive.ApplyVmControl(ctl, network);
        int steps = 0;
        while (steps < 60 * 180 && !drive.VmAutopilotReached)
        {
            sim.Advance(SimCheck.FixedDt);
            steps++;
        }
        // the reached flag fires at the brake-curve standoff while the train
        // is still creeping the last metres; let it settle.
        for (int i = 0; i < 600 && MathF.Abs(drive.Speed) >= 0.05f; i++)
            sim.Advance(SimCheck.FixedDt);
        bool reached = drive.VmAutopilotReached &&
                       MathF.Abs(drive.Speed) < 0.05f;
        Log(logPath, $"  autopilot target e{target.Edge}: vm dist " +
                     $"{ctl.Target!.Distance:F1} m, engine ahead " +
                     $"{engineAhead:F1} m, reached {reached} in " +
                     $"{steps * SimCheck.FixedDt:F1} s, speed " +
                     $"{drive.Speed:F3} m/s");

        // stop train: the VM's own GetAutopilotStopTrain value (a parked
        // probe on the target point) makes the engine brake; clearing it
        // accelerates again.
        int stopId = -1;
        // Same reasoning: keep the stop probe on the crossing edge the sidecar knows, a
        // quarter of the edge beyond the first target.
        float stopT2 = Math.Clamp(crossT + 0.25f, 0.02f, 0.98f);
        (int Edge, float T) target2 = (x.Edge, stopT2);
        // the parked probe occupies the new target point; the VM's
        // SetAutopilotTarget then resolves the stop train through
        // GetAutopilotStopTrain (t7 covers the same on synthetic extents).
        // train 0 must stay in the feed or its parsed controls disappear.
        host.SendControl(drive.ConsistIndex, dcc: 0.5f);
        ProbeState Parked() => new()
        {
            Trains = new SimGslState { Sim = sim }.GslTrains
                .Where(x => x.Id == drive.ConsistIndex)
                .Append(new GslTrainFeed(99, "AP_BLOCK", 0f,
                    new[] { new GslVehicleFeed(0, target2.Edge, target2.T, 1,
                        20f) }))
                .ToArray(),
        };
        if(!PublishBeforeControl(Parked()))return false;
        host.SendControl(drive.ConsistIndex, target: (target2.Edge, target2.T), label: "vm55-stop");
        for (int i = 0; i < 120; i++)
        {
            host.Frame(t, Parked());
            t += 0.1;
            Thread.Sleep(20);
            host.Poll();
            ctl = host.Controls.FirstOrDefault(
                c => c.Index == drive.ConsistIndex);
            if (ctl?.StopTrain is int sid)
                stopId = sid;
            if (stopId == 99)
                break;
        }
        bool stopped = false, resumed = false;
        // accelerate under the script-issued DCC, then apply the VM stop.
        drive.ApplyVmControl(new GslTrainControl
        {
            Index = drive.ConsistIndex, Dcc = 0.5f,
        }, network);
        for (int i = 0; i < 300 && drive.Speed < 1f; i++)
            sim.Advance(SimCheck.FixedDt);
        bool moving = drive.Speed > 0.5f;
        drive.ApplyVmControl(new GslTrainControl
        {
            Index = drive.ConsistIndex, Dcc = 0.5f, StopTrain = 99,
        }, network);
        int stopSteps = 0;
        for (int i = 0; i < 1200 && drive.Speed > 0.05f; i++)
        {
            sim.Advance(SimCheck.FixedDt);
            stopSteps++;
        }
        stopped = drive.Speed < 0.05f;
        Log(logPath, $"  autopilot stop-train decel: {stopSteps} steps, " +
                     $"final {drive.Speed:F4} m/s");
        drive.ApplyVmControl(new GslTrainControl
        {
            Index = drive.ConsistIndex, Dcc = 0.5f,
        }, network);
        for (int i = 0; i < 300 && drive.Speed < 0.5f; i++)
            sim.Advance(SimCheck.FixedDt);
        resumed = drive.Speed > 0.5f;
        Log(logPath, $"  autopilot stop-train: vm id {stopId}, moving " +
                     $"{moving}, stopped {stopped}, resumed {resumed}");
        return reached && moving && stopped && resumed;
    }

    /// <summary>report 50/72 A01: the extracted sound manifest resolves the
    /// route roles; when horn_mapping.json is installed the per-locomotive
    /// horns must differ; OpenAL plays when a device exists (headless/CI:
    /// disabled with a status line, still a PASS).</summary>
    /// <summary>Gate 2's with-VM alias half: a live checkpoint round-trips through the
    /// real sidecar, and VM control requests route into the native ControlOwner.
    ///
    /// Both halves run against real owners: the checkpoint is the sidecar's own statics
    /// document saved from a live engine run and restored through
    /// GslHost.RestoreCheckpoint, and the routing goes through
    /// NativeManagerVmNativeServices - the same synchronous service surface the duplex
    /// bridge calls - into the car's NativeBrakeControls stores.</summary>
    private static int RunLiveCheckpointAndControlRouting(string assetsDir, string jaLab,
        string logPath)
    {
        Log(logPath, "[vm-tests] live checkpoint + ControlOwner routing ...");
        int failures = 0;
        try
        {
            SceneAssets assets = AssetLoader.Load(assetsDir);
            List<ResolvedConsist> resolved =
                ConsistLayout.Resolve(assets.Consists, assets.Meshes);
            TrackNetwork network = TrackNetwork.CreateSimNetwork(assets);
            TrainSim sim = TrainSim.Build(network, resolved);
            var state = new SimGslState { Sim = sim };
            string sidecar = FindSidecar(jaLab, null);
            string mapDir = Path.Combine(assetsDir, "maps", assets.MapId);
            string bridge = RuntimePaths.Bridge(sidecar);
            string hostLog = Path.Combine(Path.GetDirectoryName(logPath)!,
                "vm_checkpoint_host.log");
            using GslHost? host = GslHost.TryStart(sidecar, mapDir, bridge, null, 15f, hostLog);
            if (host is null)
            {
                Log(logPath, $"  FAIL: host unavailable ({sidecar})");
                return 1;
            }
            var clock = Stopwatch.StartNew();
            int frames = 0;
            while (clock.Elapsed.TotalSeconds < 12.0 && host.Replies < 8)
            {
                sim.Advance(SimCheck.FixedDt);
                host.Frame(clock.Elapsed.TotalSeconds, state);
                host.Poll();
                if (++frames % 120 == 0)
                    Thread.Sleep(20);
            }
            host.Poll();
            // ---- ControlOwner routing (native side of the duplex) --------------
            var graph = new NativeManagerControlGraph();
            var vmServices = new NativeManagerVmNativeServices();
            vmServices.BindManager(7, graph);
            float handleBefore = graph.EngineControls.Brake.TrainHandle;
            int modeBefore = graph.EngineControls.Brake.TrainMode;
            vmServices.Invoke("controls.request-train-handle", 7,
                new[] { NativeManagerVmTransaction.F32(0.75f) });
            float handleAfter = graph.EngineControls.Brake.TrainHandle;
            int modeAfter = graph.EngineControls.Brake.TrainMode;
            vmServices.Invoke("controls.request-train-mode", 7,
                new[] { NativeManagerVmTransaction.U32(4) });
            int modeRequested = graph.EngineControls.Brake.TrainMode;
            float handleRequested = graph.EngineControls.Brake.TrainHandle;
            bool routed = handleBefore != 0.75f && modeBefore != 4 &&
                          handleAfter == 0.75f && modeAfter == 0 &&
                          modeRequested == 4 && handleRequested == 3f;
            Log(logPath, $"  control routing: handle {handleBefore} -> {handleAfter}, " +
                         $"mode {modeBefore} -> {modeAfter}, requested mode {modeRequested} " +
                         $"/ handle {handleRequested} {(routed ? "OK" : "MISMATCH")}");
            if (!routed) failures++;
            float demandBefore = graph.State.Demand;
            JsonElement demandRead = vmServices.Invoke("manager.demand", 7,
                Array.Empty<JsonElement>());
            bool demandMatched = NativeManagerVmTransaction.ReadF32(demandRead) == demandBefore;
            bool unknownRefused = false;
            try { vmServices.Invoke("controls.not-a-native", 7, Array.Empty<JsonElement>()); }
            catch (NotSupportedException) { unknownRefused = true; }
            Log(logPath, $"  native reads: demand {demandBefore} " +
                         $"{(demandMatched ? "OK" : "MISMATCH")}, " +
                         $"unknown service {(unknownRefused ? "refused" : "NOT REFUSED")}");
            if (!demandMatched || !unknownRefused) failures++;

            // ---- live checkpoint ----------------------------------------------
            // Up to three save/restore/save attempts: a transient in the sidecar must not
            // hide a systematic aliasing failure, and a systematic one must not be waved
            // through by a lucky attempt.
            string? checkpoint = null;
            bool aliased = false;
            for (int attempt = 1; attempt <= 3 && !aliased; attempt++)
            {
                checkpoint = host.SaveStatics();
                if (checkpoint is null || checkpoint.Length < 100)
                {
                    Log(logPath, "  FAIL: live checkpoint is absent or empty");
                    return failures + 1;
                }
                bool restored = host.RestoreCheckpoint(checkpoint, clock.Elapsed.TotalSeconds,
                    out string restoreError);
                if (!restored)
                {
                    Log(logPath, $"  attempt {attempt}: restore FAILED: {restoreError}");
                    continue;
                }
                string? replayed = host.SaveStatics();
                aliased = replayed is not null &&
                          CanonicalJson(replayed) == CanonicalJson(checkpoint);
                Log(logPath, $"  live checkpoint attempt {attempt}: {checkpoint.Length} chars, " +
                             $"restore OK, alias {(aliased ? "exact" : "DIFFERS")}");
                if (!aliased && replayed is not null)
                    foreach (string difference in DiffJson(checkpoint, replayed).Take(8))
                        Log(logPath, "    diff: " + difference);
            }
            if (!aliased) failures++;
            // Stability: repeated round trips in the same session must also be exact.
            int repeatDiffs = 0;
            for (int pass = 1; pass <= 3; pass++)
            {
                string? passCheckpoint = host.SaveStatics();
                if (passCheckpoint is null ||
                    !host.RestoreCheckpoint(passCheckpoint, clock.Elapsed.TotalSeconds, out _))
                {
                    Log(logPath, $"    pass {pass}: save/restore failed");
                    repeatDiffs++;
                    break;
                }
                string? passReplayed = host.SaveStatics();
                bool same = passReplayed is not null &&
                            CanonicalJson(passReplayed) == CanonicalJson(passCheckpoint);
                Log(logPath, $"    stability pass {pass}: {(same ? "exact" : "DIFFERS")}");
                if (!same)
                {
                    repeatDiffs++;
                    if (passReplayed is not null)
                        foreach (string difference in DiffJson(passCheckpoint!, passReplayed).Take(6))
                            Log(logPath, "      pass diff: " + difference);
                }
            }
            if (repeatDiffs > 0) failures++;
            int repliesBefore = host.Replies;
            for (int i = 0; i < 45; i++)
            {
                sim.Advance(SimCheck.FixedDt);
                host.Frame(clock.Elapsed.TotalSeconds, state);
                host.Poll();
                Thread.Sleep(10);
            }
            bool alive = host.Replies > repliesBefore;
            Log(logPath, $"  post-restore frames: replies {repliesBefore} -> {host.Replies} " +
                         $"{(alive ? "OK" : "STALLED")}, stalls {host.Stalls}");
            if (!alive) failures++;
            Log(logPath, failures == 0
                ? "  PASS: live checkpoint + ControlOwner routing"
                : $"  FAIL: {failures} checkpoint/routing mismatch(es)");
        }
        catch (Exception e)
        {
            Log(logPath, "  FAIL: " + e.Message);
            failures++;
        }
        return failures;
    }

    /// <summary>Sort the items of every checkpoint node whose type is "set" by a structural
    /// key, resolving graph refs. This is comparison-only canonicalisation: the checkpoint
    /// document itself is untouched.</summary>
    private static string NormalizeUnorderedSets(string json)
    {
        System.Text.Json.Nodes.JsonNode? root;
        try { root = System.Text.Json.Nodes.JsonNode.Parse(json); }
        catch (JsonException) { return json; }
        if (root is not System.Text.Json.Nodes.JsonObject rootObject ||
            rootObject["nodes"] is not System.Text.Json.Nodes.JsonArray nodes) return json;
        static string ResolveKey(System.Text.Json.Nodes.JsonNode? item,
            System.Text.Json.Nodes.JsonArray nodes, int depth, HashSet<int> visiting)
        {
            if (item is System.Text.Json.Nodes.JsonObject reference &&
                reference.Count == 1 && reference["ref"] is System.Text.Json.Nodes.JsonValue rv &&
                rv.TryGetValue<int>(out int index) && index >= 0 && index < nodes.Count)
            {
                if (!visiting.Add(index)) return "cycle";
                try { return NodeKey(nodes[index]!, nodes, depth + 1, visiting); }
                finally { visiting.Remove(index); }
            }
            return NodeKey(item, nodes, depth, visiting);
        }
        static string NodeKey(System.Text.Json.Nodes.JsonNode? node,
            System.Text.Json.Nodes.JsonArray nodes, int depth, HashSet<int> visiting)
        {
            if (depth > 8) return "depth";
            switch (node)
            {
                case null: return "null";
                case System.Text.Json.Nodes.JsonValue value:
                    return value.ToJsonString();
                case System.Text.Json.Nodes.JsonArray array:
                    return "[" + string.Join(",", array.Select(item =>
                        ResolveKey(item, nodes, depth + 1, visiting))) + "]";
                case System.Text.Json.Nodes.JsonObject obj:
                    if (obj["hostKey"] is System.Text.Json.Nodes.JsonValue hostValue &&
                        hostValue.TryGetValue<string>(out string? hostKey) && hostKey != null)
                        return "host:" + hostKey;
                    return "{" + string.Join(",", obj.OrderBy(pair => pair.Key,
                        StringComparer.Ordinal).Select(pair =>
                        JsonSerializer.Serialize(pair.Key) + ":" +
                        ResolveKey(pair.Value, nodes, depth + 1, visiting))) + "}";
                default: return "?";
            }
        }
        foreach (System.Text.Json.Nodes.JsonNode? candidate in nodes)
        {
            if (candidate is not System.Text.Json.Nodes.JsonObject nodeObject ||
                nodeObject["type"] is not System.Text.Json.Nodes.JsonValue typeValue ||
                !typeValue.TryGetValue<string>(out string? typeName) || typeName != "set" ||
                nodeObject["items"] is not System.Text.Json.Nodes.JsonArray items) continue;
            var ordered = items.Select(item => (Item: item,
                    Key: ResolveKey(item, nodes, 0, new HashSet<int>())))
                .OrderBy(pair => pair.Key, StringComparer.Ordinal)
                .Select(pair => pair.Item).ToArray();
            items.Clear();
            foreach (var item in ordered) items.Add(item);
        }
        return root.ToJsonString();
    }

    /// <summary>Canonical form of a statics document: objects with sorted keys and the items    /// <summary>Canonical form of a statics document: objects with sorted keys and the items
    /// of unordered set nodes sorted by structural identity, so a restore/save round trip
    /// compares content rather than key order. Python set iteration order changes between
    /// builds and restores (element hashes), so a raw node array comparison is inherently
    /// flaky for set nodes; sorting them here expresses the checkpoint's semantic equality.
    /// </summary>
    private static string CanonicalJson(string json)
    {
        string normalized = NormalizeUnorderedSets(json);
        using var doc = JsonDocument.Parse(normalized);
        return Canonical(doc.RootElement);
        static string Canonical(JsonElement element)
        {
            switch (element.ValueKind)
            {
                case JsonValueKind.Object:
                    var builder = new System.Text.StringBuilder("{");
                    bool first = true;
                    foreach (JsonProperty property in element.EnumerateObject()
                        .OrderBy(property => property.Name, StringComparer.Ordinal))
                    {
                        if (!first) builder.Append(',');
                        first = false;
                        builder.Append(JsonSerializer.Serialize(property.Name)).Append(':')
                            .Append(Canonical(property.Value));
                    }
                    return builder.Append('}').ToString();
                case JsonValueKind.Array:
                    return "[" + string.Join(",",
                        element.EnumerateArray().Select(Canonical)) + "]";
                case JsonValueKind.String:
                    return JsonSerializer.Serialize(element.GetString());
                default:
                    return element.GetRawText();
            }
        }
    }

    /// <summary>Comparable paths where two JSON documents differ, for diagnosing a
    /// restore/save round trip without dumping whole statics documents.</summary>
    private static IEnumerable<string> DiffJson(string left, string right)
    {
        using var leftDoc = JsonDocument.Parse(CanonicalJson(left));
        using var rightDoc = JsonDocument.Parse(CanonicalJson(right));
        // Materialize inside the using scope: the documents are disposed on return, and a
        // lazy enumerable would throw "Cannot access a disposed object" exactly when the
        // aliasing check needs to report a difference.
        return Diff(leftDoc.RootElement, rightDoc.RootElement, "$", 0).ToArray();
        static IEnumerable<string> Diff(JsonElement a, JsonElement b, string path, int depth)
        {
            if (depth > 6) { yield return path + " (depth limit)"; yield break; }
            if (a.ValueKind != b.ValueKind)
            {
                yield return path + ": kind " + a.ValueKind + " vs " + b.ValueKind;
                yield break;
            }
            switch (a.ValueKind)
            {
                case JsonValueKind.Object:
                    var lefts = a.EnumerateObject().OrderBy(p => p.Name, StringComparer.Ordinal)
                        .ToList();
                    var rights = b.EnumerateObject().OrderBy(p => p.Name, StringComparer.Ordinal)
                        .ToList();
                    foreach (var l in lefts)
                    {
                        var r = rights.FirstOrDefault(p => p.Name == l.Name);
                        if (r.Name is null)
                        {
                            yield return path + "/" + l.Name + ": only in left";
                            continue;
                        }
                        foreach (string d in Diff(l.Value, r.Value, path + "/" + l.Name, depth + 1))
                            yield return d;
                    }
                    foreach (var r in rights)
                        if (lefts.All(p => p.Name != r.Name))
                            yield return path + "/" + r.Name + ": only in right";
                    yield break;
                case JsonValueKind.Array:
                    var leftItems = a.EnumerateArray().ToList();
                    var rightItems = b.EnumerateArray().ToList();
                    if (leftItems.Count != rightItems.Count)
                    {
                        yield return path + ": array " + leftItems.Count + " vs " + rightItems.Count;
                        yield break;
                    }
                    for (int i = 0; i < leftItems.Count; i++)
                        foreach (string d in Diff(leftItems[i], rightItems[i], path + "[" + i + "]", depth + 1))
                            yield return d;
                    yield break;
                default:
                    if (a.GetRawText() != b.GetRawText())
                        yield return path + ": " + Truncate(a.GetRawText()) + " vs " + Truncate(b.GetRawText());
                    yield break;
            }
            static string Truncate(string text) =>
                text.Length <= 40 ? text : text[..40] + "...";
        }
    }

    /// <summary>The missing per-object aspect producer, end to end: the sidecar's decided
    /// signal aspects are joined through the authored record ids into
    /// NativeSignalAspectFeed, and every decided signal must resolve a policy through the
    /// decoded 0x367720 map.
    ///
    /// This is the feed the native world was missing: the port had the aspect-to-policy
    /// decode and the GSL host's decisions separately, but nothing joining them into the
    /// route objects the native registry keys on.</summary>
    private static int RunLiveAspectFeed(string assetsDir, string jaLab, string logPath)
    {
        Log(logPath, "[vm-tests] live aspect feed (sidecar decisions -> native feed) ...");
        int failures = 0;
        try
        {
            SceneAssets assets = AssetLoader.Load(assetsDir);
            List<ResolvedConsist> resolved =
                ConsistLayout.Resolve(assets.Consists, assets.Meshes);
            TrackNetwork network = TrackNetwork.CreateSimNetwork(assets);
            TrainSim sim = TrainSim.Build(network, resolved);
            var state = new SimGslState { Sim = sim };
            string sidecar = FindSidecar(jaLab, null);
            string mapDir = Path.Combine(assetsDir, "maps", assets.MapId);
            string bridge = RuntimePaths.Bridge(sidecar);
            string hostLog = Path.Combine(Path.GetDirectoryName(logPath)!,
                "vm_aspect_feed_host.log");
            using GslHost? host = GslHost.TryStart(sidecar, mapDir, bridge, null, 15f, hostLog);
            if (host is null)
            {
                Log(logPath, $"  FAIL: host unavailable ({sidecar})");
                return 1;
            }
            var clock = Stopwatch.StartNew();
            int frames = 0;
            while (clock.Elapsed.TotalSeconds < 15.0 &&
                   host.States.Count(s => s.Decided) < 4)
            {
                sim.Advance(SimCheck.FixedDt);
                host.Frame(clock.Elapsed.TotalSeconds, state);
                host.Poll();
                if (++frames % 120 == 0)
                    Thread.Sleep(20);
            }
            host.Poll();
            var feed = new NativeSignalAspectFeed(host.Signals);
            int applied = feed.ApplyFrame(host.States);
            int decided = host.States.Count(s => s.Decided);
            Log(logPath, $"  signals {host.Signals.Count}, decided {decided}, " +
                         $"feed applied {applied}, decided objects {feed.DecidedObjects}, " +
                         $"unbound {feed.UnboundSignals}, changes {feed.LastFrameChanges}");
            if (host.Signals.Count == 0 || decided == 0 || applied == 0)
            {
                Log(logPath, "  FAIL: no decided aspects reached the feed");
                return failures + 1;
            }
            if (feed.UnboundSignals != 0)
                failures++;
            int missing = 0, mismatched = 0;
            foreach (GslSignalInfo signal in host.Signals)
            {
                GslSignalState? decidedState = host.States
                    .FirstOrDefault(s => s.Index == signal.Index && s.Decided);
                if (decidedState is null)
                    continue;
                foreach (string recordId in signal.RecordIds)
                {
                    if (!feed.TryPolicy(recordId, out uint policy))
                    {
                        missing++;
                        continue;
                    }
                    if (policy != NativeSignalPolicy.FromState((uint)decidedState.State))
                        mismatched++;
                }
            }
            Log(logPath, $"  policies: missing {missing}, mismatched {mismatched}");
            if (missing != 0 || mismatched != 0)
                failures++;
            Log(logPath, failures == 0
                ? "  PASS: live aspect feed"
                : $"  FAIL: aspect feed ({failures})");
        }
        catch (Exception e)
        {
            Log(logPath, "  FAIL: " + e.Message);
            failures++;
        }
        return failures;
    }

    private static int RunSoundBackend(string assetsDir, string logPath)
    {
        Log(logPath, "[vm-tests] sound backend (manifest + horns + OpenAL) ...");
        using var audio = new AudioEngine(assetsDir);
        string? deltic = audio.ResolveHorn("UK Passenger Deltic",
            new[] { "BR Deltic green" });
        string? coal37 = audio.ResolveHorn("UK Coal Class 37",
            new[] { "BR Class 37 blue" });
        string? hst = audio.ResolveHorn("UK Passenger HST",
            new[] { "BR HST Class 43" });
        string? crossing = audio.ResolveCrossing("-1:3577");
        string? lever = audio.ResolveLever("-1:100553");
        bool played = deltic is not null && audio.StartHorn(deltic,
            null, 1f, "vm-test-horn", "UK Passenger Deltic");
        audio.ReleaseHorn("vm-test-horn");
        Log(logPath, $"  {audio.Status}; manifest {audio.ManifestSounds} " +
                     $"sounds; horns {audio.HornsMapped} loaded=" +
                     $"{audio.HornMappingLoaded} [{audio.HornMappingStatus}]; " +
                     $"deltic {deltic ?? "none"}, coal37 {coal37 ?? "none"}, " +
                     $"hst {hst ?? "none"}; crossing {crossing ?? "none"}, " +
                     $"lever {lever ?? "none"}; " +
                     $"play {(played ? "OK" : "skipped/disabled")}; " +
                     $"stubs {audio.StubsLogged}");
        bool mapped = !audio.HornMappingLoaded || (deltic is not null &&
            coal37 is not null && hst is not null &&
            (deltic != hst || coal37 != hst));
        bool manifestOk = !audio.HornMappingLoaded
            ? audio.ResolveHorn("UK Passenger Deltic") == "horn_loco" &&
              audio.ResolveHorn("UK Coal Class 37") == "horn_loco"
            : deltic == "horn_hs_n12_37" &&
              coal37 == "horn_hs_n12_37" &&
              hst == "horn_hs_61109_54009";
        bool ok = audio.ManifestSounds >= 40 && mapped && manifestOk &&
                  crossing is not null && lever is not null;
        Log(logPath, ok
            ? "  PASS: sound manifest + backend"
            : "  FAIL: sound manifest/backend");
        return ok ? 0 : 1;
    }

    /// <summary>report 50 crossing probe: one synthetic train on the edge a
    /// registered crossing sits on; the VM decides the barrier state.</summary>
    private sealed class ProbeState : IGslStateSource
    {
        public TrackNetwork? Network => null;
        public IReadOnlyList<GslTrainFeed> Trains { get; set; } =
            Array.Empty<GslTrainFeed>();
        public IReadOnlyList<GslTrainFeed> GslTrains => Trains;
        public IReadOnlyList<GslJunctionFeed> GslJunctions =>
            Array.Empty<GslJunctionFeed>();
    }

    /// <summary>A missing sidecar must disable the host, not throw or hang.</summary>
    private static int RunFallback(string jaLab, string logPath)
    {
        Log(logPath, "[vm-tests] fallback (missing sidecar) ...");
        string missing = Path.Combine(Path.GetTempPath(),
            "gsl_host_does_not_exist_42.py");
        var started = Stopwatch.StartNew();
        GslHost? host = GslHost.TryStart(missing, jaLab, jaLab, null, 15f,
            Path.Combine(Path.GetDirectoryName(logPath)!, "fallback.log"));
        started.Stop();
        bool ok = host is null && started.Elapsed.TotalSeconds < 5.0;
        Log(logPath, ok
            ? $"  PASS: returned null in {started.Elapsed.TotalSeconds:F2}s"
            : "  FAIL: fallback did not return null in time");
        return ok ? 0 : 1;
    }
}
