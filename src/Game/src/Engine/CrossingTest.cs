using System.Text.Json;
using OpenTK.Mathematics;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

/// <summary>
/// Round 55: deterministic live crossing acceptance run (`--crossing-test`).
///
/// With the real VM sidecar live, the active train is placed on the corrected
/// graph ~140 m before a source crossing, driven through it with a
/// script-issued DCC throttle, then reversed back through it. The run records:
///
///   * the VM crossing state transitions (close -> traverse -> rear clear ->
///     reopen) with the sidecar's `n`/`side` fields;
///   * the barrier phase the renderer reached at each capture;
///   * the script-issued control state from the frame `controls` payload;
///   * the crossing bell events (extracted asset audio);
///   * before/close/during/after screenshots for both directions.
///
/// Output: &lt;dir&gt;/crossing_sequence.json + PNGs + summary.txt. The run is
/// measurement, not a controller: every crossing/control decision comes from
/// the VM (or the engine's adoption of it).
/// </summary>
public sealed partial class TrainzLabWindow
{
    private sealed class CrossingRun
    {
        public required string OutDir { get; init; }
        public int TrainIndex { get; set; }
        public GslRouteObject? Crossing { get; set; }
        public int CrossingIndex = -1;
        public string Stage { get; set; } = "setup";
        public double StageSince { get; set; }
        public double StartClock { get; set; }
        public bool Prepared;
        public bool TargetFailed;
        public double LastProgress;
        public int BeyondEdge = -1;
        public float BeyondT;
        public bool ForwardClosedSeen;
        public bool ForwardTraversed;
        public bool ForwardReopened;
        public bool ReverseClosedSeen;
        public bool ReverseTraversed;
        public bool ReverseReopened;
        public bool ThrottleLogged;
        public double ThrottleIssuedAt;
        public double BrakingAt;
        public float ThrottleSpeedBefore;
        public bool TimedOut;
        public string? BlockedReason;
        public double WatchClock;
        public double WatchDistance;
        public double LegStartDistance;
        public float LegCrossingDistance;
        public int LegDirection;
        public bool LegTouched;
        public TrackPose PreviousFrontPose;
        public double PreviousDistance;
        public readonly List<Dictionary<string, object?>> Events = new();
        public readonly List<string> Captures = new();
        public readonly List<string> Errors = new();
        public bool? MotionClosed;
        public double MotionSince;
        public bool MotionPending;
        public int AudioDropFrames;
        public readonly List<object> Motions = new();
    }

    private void StartCrossingRun(string outDir)
    {
        Directory.CreateDirectory(outDir);
        _crossingRun = new CrossingRun { OutDir = outDir };
        ToggleSimForCrossingRun();
        if (_sim is null || _gslHost is null)
        {
            _crossingRun.Errors.Add("crossing acceptance requires a bound simulation and VM sidecar");
            FinishCrossingRun(_crossingRun);
            _crossingRun.Stage = "finished";
        }
    }

    private void ToggleSimForCrossingRun()
    {
        if (_scene is null || _sim is not null)
            return;
        try
        {
            List<ResolvedConsist> resolved = ConsistLayout.Resolve(
                _scene.Assets.Consists, _scene.Assets.Meshes);
            _sim = TrainSim.Build(
                TrackNetwork.CreateSimNetwork(_scene.Assets), resolved);
            _network = _sim.Network;
            Console.WriteLine($"crossing-run: sim ON - {_sim.Trains.Count} " +
                              $"trains bound");
        }
        catch (Exception e)
        {
            _crossingRun?.Errors.Add("sim bind failed: " + e.Message);
            _sim = null;
            _network = null;
        }
    }

    private static string CrossingKey(GslRouteObject o) =>
        o.VmKey.StartsWith("route:compound-crossing:", StringComparison.Ordinal) ? o.VmKey :
        $"{o.Kuid}|{MathF.Round(o.Position.X, 1)}|" +
        $"{MathF.Round(o.Position.Z, 1)}";

    private static double? J(float v) =>
        float.IsFinite(v) ? Math.Round((double)v, 3) : null;

    private static double? J(float? v) => v is { } f ? J(f) : null;

    private void CrossingEvent(string kind, string? note = null)
    {
        CrossingRun? run = _crossingRun;
        if (run is null || _sim is null || _network is null)
            return;
        Train train = _sim.Trains[run.TrainIndex];
        GslCrossingState? state = run.CrossingIndex >= 0 && _gslHost is not null
            ? _gslHost.Crossings.FirstOrDefault(c => c.Index == run.CrossingIndex)
            : null;
        GslTrainControl? control = _gslHost?.Controls.FirstOrDefault(
            c => c.Index == run.TrainIndex);
        var ev = new Dictionary<string, object?>
        {
            ["t"] = Math.Round(_clock - run.StartClock, 3),
            ["stage"] = run.Stage,
            ["event"] = kind,
            ["note"] = note,
            ["speed_mps"] = J(train.Speed),
            ["train_dir"] = train.Direction,
            ["front"] = new[]
            {
                J(train.FrontPosition.X),
                J(train.FrontPosition.Y),
                J(train.FrontPosition.Z),
            },
            ["crossing"] = state is null ? null : new
            {
                closed = state.Closed,
                near = state.Near,
                index = state.Index,
            },
            ["control"] = control is null ? null : new
            {
                dcc = J(control.Dcc),
                head = control.Headlight,
                ap = control.AutopilotMode,
                target_dist = J(control.Target?.Distance),
                target_ok = control.Target?.Ok,
                target_reached = control.Target?.Reached,
                target_error = control.Target?.Error,
            },
        };
        if (run.Crossing is not null)
        {
            (float Phase, bool Closed, int Updates)? phase =
                _scene?.CrossingPhase(run.Crossing.Kuid, run.Crossing.Position);
            if (phase is { } p)
            {
                ev["barrier"] = new
                {
                    phase = J(p.Phase),
                    closed = p.Closed,
                    updates = p.Updates,
                };
            }
        }
        run.Events.Add(ev);
        Console.WriteLine($"crossing-run: {kind} {note} (speed " +
                          $"{train.Speed:F2} m/s, closed " +
                          $"{state?.Closed})");
    }

    private void CrossingCapture(string name)
    {
        CrossingRun? run = _crossingRun;
        if (run is null)
            return;
        try
        {
            string path = Path.Combine(run.OutDir, name + ".png");
            SaveScreenshot(path);
            run.Captures.Add(path);
        }
        catch (Exception e)
        {
            run.Errors.Add("capture failed: " + e.Message);
        }
    }

    private GslRouteObject? PickCrossing(out float distance)
    {
        distance = float.NaN;
        if (_gslHost is null || _sim is null || _network is null)
            return null;
        Train train = _sim.Trains[_crossingRun!.TrainIndex];
        var seen = new HashSet<string>();
        int instance = 0;
        GslRouteObject? best = null;
        float bestWorld = float.MaxValue;
        foreach (GslRouteObject o in _gslHost.RouteObjects)
        {
            if (o.Kind != "crossing")
                continue;
            if (!seen.Add(CrossingKey(o)))
                continue;
            if (_options.CrossingIndex >= 0)
            {
                if (instance++ == _options.CrossingIndex)
                {
                    distance = (o.Position - train.FrontPosition).Length;
                    return o;
                }
                continue;
            }
            float d = (o.Position - train.FrontPosition).Length;
            if (d < bestWorld)
            {
                bestWorld = d;
                best = o;
            }
        }
        if (best is not null)
            distance = bestWorld;
        return best;
    }

    private void CrossingTick(double dt)
    {
        CrossingRun? run = _crossingRun;
        if (run is null || _scene is null || _gslHost is null ||
            _sim is null || _network is null)
            return;
        run.StageSince += dt;
        if (run.StartClock == 0)
            run.StartClock = _clock;
        if (run.Stage is "forward" or "reverse")
        {
            Train measured = _sim.Trains[run.TrainIndex];
            if (measured.FrontPose.Edge == run.Crossing!.Edge)
                run.LegTouched = true;
            float swept = (float)(measured.Distance - run.PreviousDistance);
            if (MathF.Abs(swept) > 1e-5f)
            {
                float untilCrossing = _network.LimitAdvance(run.PreviousFrontPose,
                    swept, edge => edge == run.Crossing.Edge);
                if (MathF.Abs(untilCrossing) + 1e-4f < MathF.Abs(swept))
                    run.LegTouched = true;
            }
            run.PreviousFrontPose = measured.FrontPose;
            run.PreviousDistance = measured.Distance;
            if (Math.Abs(measured.Distance - run.WatchDistance) >= 3.0)
            {
                run.WatchClock = _clock;
                run.WatchDistance = measured.Distance;
            }
            else if (_clock - run.WatchClock > 15.0)
            {
                run.BlockedReason = measured.HoldReason(_sim);
                if (run.BlockedReason == "clear")
                    run.BlockedReason = "no movement under the current train control";
                CrossingEvent("blocked", run.BlockedReason);
                _gslHost.SendControl(run.TrainIndex, dcc: 0f);
                run.Stage = "done";
            }
        }
        if (run.Crossing is { } probeCrossing &&
            _scene.CrossingPhase(probeCrossing.Kuid, probeCrossing.Position) is { } phase)
        {
            if (run.MotionClosed != phase.Closed)
            {
                run.MotionClosed = phase.Closed;
                run.MotionSince = _clock;
                run.MotionPending = true;
            }
            bool settled = phase.Closed ? phase.Phase <= 0.001f : phase.Phase >= 15.999f;
            if (run.MotionPending && settled)
            {
                run.Motions.Add(new { closed = phase.Closed,
                    seconds = Math.Round(_clock - run.MotionSince, 3), stage = run.Stage });
                run.MotionPending = false;
            }
            if (run.Stage is "forward" or "reverse" && _audio is { Enabled: true } &&
                (phase.Closed || !settled) &&
                !_audio.IsPlaying("crossing:" + CrossingKey(probeCrossing)))
                run.AudioDropFrames++;
        }
        if (_clock - run.StartClock > 300.0 && run.Stage != "done")
        {
            run.TimedOut = true;
            run.Stage = "done";
            run.StageSince = 0;
        }

        switch (run.Stage)
        {
            case "setup":
            {
                if (!run.Prepared)
                {
                    run.TrainIndex = _options.CrossingTrain >= 0
                        ? Math.Clamp(_options.CrossingTrain, 0,
                            _sim.Trains.Count - 1)
                        : 0;
                    Train train = _sim.Trains[run.TrainIndex];
                    _consistIndex = run.TrainIndex;
                    GslRouteObject? crossing = PickCrossing(
                        out float distance);
                    if (crossing is null || float.IsNaN(distance))
                    {
                        run.Errors.Add("no crossing ahead on the active route");
                        run.Stage = "done";
                        break;
                    }
                    run.Crossing = crossing;
                    run.CrossingIndex = _gslHost.Crossings
                        .FirstOrDefault(c => c.Index == crossing.Index)
                        ?.Index ?? -1;
                    float length = _network.Edge(crossing.Edge).Length;
                    float crossS = Math.Clamp(crossing.T, 0f, 1f) * length;
                    var cpose = new TrackPose
                    {
                        Edge = crossing.Edge,
                        S = crossS,
                        Dir = 1,
                    };
                    // deterministic test start on the crossing's own approach
                    // chain (independent of where the exported rake happens to
                    // sit): 140 m back from the crossing, then face it.
                    TrackPose start = _network.Advance(cpose, -140f);
                    train.PlaceFrontAt(start);
                    float? ahead = train.DistanceToTarget(
                        (crossing.Edge, crossS));
                    if (ahead is null || ahead.Value > 600f)
                    {
                        train.Reverse();
                        train.PlaceFrontAt(start);
                        ahead = train.DistanceToTarget(
                            (crossing.Edge, crossS));
                    }
                    if (ahead is null)
                    {
                        run.Errors.Add("crossing not reachable in either " +
                                       "direction");
                        run.Stage = "done";
                        break;
                    }
                    // Leave space for the entire selected rake to clear the
                    // source trigger zones, including long freight consists.
                    float trainLength = 0f;
                    foreach (TrainVehicle v in train.Vehicles)
                        trainLength += v.Length;
                    TrackPose beyond = train.WalkFromFront(ahead.Value +
                        MathF.Max(250f, trainLength + 120f));
                    float beyondT = _network.Edge(beyond.Edge).Length > 1e-3f
                        ? beyond.S / _network.Edge(beyond.Edge).Length : 0.5f;
                    run.BeyondEdge = beyond.Edge;
                    run.BeyondT = beyondT;
                    _camera?.TeleportTo(crossing.Position,
                        new Vector3(30f, 9f, 28f));
                    run.Prepared = true;
                    run.ThrottleSpeedBefore = train.Speed;
                    string feedText = "no feed";
                    foreach (GslTrainFeed ft in _gslState.GslTrains)
                        if (ft.Id == run.TrainIndex)
                        {
                            feedText = string.Join(";", ft.Vehicles.Select(v =>
                                $"{v.Edge}:{v.T:F3}:{v.Dir}:{v.Length:F0}"));
                            break;
                        }
                    CrossingEvent("placed",
                        $"crossing {crossing.Kuid} edge {crossing.Edge}, " +
                        $"ahead {ahead.Value:F0} m, dir {train.Direction}, " +
                        $"target edge {beyond.Edge} | {feedText}");
                    break;
                }
                Train activeTrain = _sim.Trains[run.TrainIndex];
                // wait for the sidecar to have the engine train, then issue
                // the script-issued throttle (SetDCCThrottle through the VM).
                // The autopilot-target resolve/reach acceptance is verified in
                // --vm-tests on a same-chain target; the crossing run drives
                // on DCC alone and stops by dcc:0 after the reopen.
                _gslHost.SendControl(run.TrainIndex, head: true);
                GslTrainControl? mine = _gslHost.Controls.FirstOrDefault(
                    c => c.Index == run.TrainIndex);
                if (mine is null)
                {
                    if (run.StageSince > 25.0)
                    {
                        run.Errors.Add("sidecar never reported the train");
                        run.TargetFailed = true;
                    }
                    else
                    {
                        break;
                    }
                }
                run.ThrottleIssuedAt = _clock;
                run.ThrottleSpeedBefore = activeTrain.Speed;
                BeginCrossingLeg(run, activeTrain);
                CrossingEvent("throttle-issued", "dcc 0.5, headlight on");
                _gslHost.SendControl(run.TrainIndex, dcc: 0.5f, head: true);
                CrossingCapture("forward_before");
                run.Stage = "forward";
                run.StageSince = 0;
                break;
            }
            case "forward":
            {
                GslCrossingState? state = run.CrossingIndex >= 0
                    ? _gslHost.Crossings.FirstOrDefault(
                        c => c.Index == run.CrossingIndex)
                    : null;
                Train train = _sim.Trains[run.TrainIndex];
                if (!run.ThrottleLogged &&
                    _clock - run.ThrottleIssuedAt > 1.5)
                {
                    run.ThrottleLogged = true;
                    CrossingEvent("throttle-movement",
                        $"speed {run.ThrottleSpeedBefore:F2} -> " +
                        $"{train.Speed:F2} m/s");
                }
                bool settled = run.StageSince > 3.0;
                float length = _network.Edge(run.Crossing!.Edge).Length;
                float? d = train.DistanceToTarget((run.Crossing.Edge,
                    Math.Clamp(run.Crossing.T, 0f, 1f) * length));
                if (run.StageSince - run.LastProgress > 3.0)
                {
                    run.LastProgress = run.StageSince;
                    CrossingEvent("progress",
                        $"dist {d:F0} m, speed {train.Speed:F2}, " +
                        $"edge {train.FrontPose.Edge} dir " +
                        $"{train.FrontPose.Dir} travel " +
                        $"{train.Direction} vmdcc " +
                        $"{train.VmDccThrottle} gate " +
                        $"{train.NextEdgeHeld(_sim)}");
                }
                bool approaching = d is float dd && dd < 150f;
                bool passed = CrossingLegPassed(run, train);
                if (settled && state is { Closed: true } &&
                    !run.ForwardClosedSeen && approaching)
                {
                    run.ForwardClosedSeen = true;
                    CrossingEvent("close", $"front {d:F0} m from crossing");
                    CrossingCapture("forward_close");
                }
                if (run.ForwardClosedSeen && !run.ForwardTraversed && passed)
                {
                    run.ForwardTraversed = true;
                    CrossingEvent("traverse");
                    CrossingCapture("forward_traverse");
                }
                if (run.ForwardTraversed && CrossingRearClear(run, train) && state is { Closed: false } &&
                    !run.ForwardReopened)
                {
                    run.ForwardReopened = true;
                    CrossingEvent("reopen");
                    CrossingCapture("forward_reopen");
                    _gslHost.SendControl(run.TrainIndex, dcc: 0f, head: true);
                    run.BrakingAt = _clock;
                }
                bool stopped = train.Speed < 0.05f &&
                    (run.BrakingAt > 0 && _clock - run.BrakingAt > 2.0);
                if (stopped || run.StageSince > 150.0)
                {
                    if (!run.ForwardReopened)
                        run.Errors.Add("forward pass never reopened");
                    // reverse pass: turn around and come back through.
                    // Clear the forward brake timestamp: the train is still
                    // creeping at < 0.05 m/s when the direction flips, and a
                    // stale timestamp would make the reverse stage's stop
                    // check fire on its first tick (the record-55 failure).
                    train.Reverse();
                    _gslHost.SendControl(run.TrainIndex, dcc: 0.5f, head: true);
                    run.BrakingAt = 0;
                    CrossingEvent("reverse-issued",
                        $"dir {train.Direction}");
                    run.Stage = "reverse";
                    run.StageSince = 0;
                    BeginCrossingLeg(run, train);
                }
                break;
            }
            case "reverse":
            {
                GslCrossingState? state = run.CrossingIndex >= 0
                    ? _gslHost.Crossings.FirstOrDefault(
                        c => c.Index == run.CrossingIndex)
                    : null;
                Train train = _sim.Trains[run.TrainIndex];
                bool settled = run.StageSince > 3.0;
                float length = _network.Edge(run.Crossing!.Edge).Length;
                float? d = train.DistanceToTarget((run.Crossing.Edge,
                    Math.Clamp(run.Crossing.T, 0f, 1f) * length));
                if (run.StageSince - run.LastProgress > 3.0)
                {
                    run.LastProgress = run.StageSince;
                    CrossingEvent("reverse-progress",
                        $"dist {d:F0} m, speed {train.Speed:F2}, " +
                        $"edge {train.FrontPose.Edge} dir " +
                        $"{train.FrontPose.Dir} travel " +
                        $"{train.Direction} vmdcc " +
                        $"{train.VmDccThrottle} gate " +
                        $"{train.NextEdgeHeld(_sim)}");
                }
                bool approaching = d is float dd && dd < 150f;
                bool passed = CrossingLegPassed(run, train);
                if (settled && state is { Closed: true } &&
                    !run.ReverseClosedSeen && approaching)
                {
                    run.ReverseClosedSeen = true;
                    CrossingEvent("reverse-close",
                        $"front {d:F0} m from crossing");
                    CrossingCapture("reverse_close");
                }
                if (run.ReverseClosedSeen && !run.ReverseTraversed && passed)
                {
                    run.ReverseTraversed = true;
                    CrossingEvent("reverse-traverse");
                    CrossingCapture("reverse_traverse");
                }
                if (run.ReverseTraversed && CrossingRearClear(run, train) && state is { Closed: false } &&
                    !run.ReverseReopened)
                {
                    run.ReverseReopened = true;
                    CrossingEvent("reverse-reopen");
                    CrossingCapture("reverse_reopen");
                    _gslHost.SendControl(run.TrainIndex, dcc: 0f, head: true);
                    run.BrakingAt = _clock;
                }
                bool stopped = train.Speed < 0.05f &&
                    (run.BrakingAt > 0 && _clock - run.BrakingAt > 2.0);
                if (stopped || run.StageSince > 150.0)
                {
                    if (!run.ReverseReopened)
                        run.Errors.Add("reverse pass never reopened");
                    run.Stage = "done";
                    run.StageSince = 0;
                }
                break;
            }
        }

        if (run.Stage == "done" && run.StageSince >= 0.0)
        {
            FinishCrossingRun(run);
            run.Stage = "finished";
        }
    }

    private void FinishCrossingRun(CrossingRun run)
    {
        try
        {
            // attach the bell events recorded while the run was active
            var bells = _crossingBells
                .Where(b => run.Crossing is not null &&
                            b.Key == CrossingKey(run.Crossing) && b.Time >= run.StartClock)
                .Select(b => new
                {
                    t = Math.Round(b.Time - run.StartClock, 3),
                    kuid = b.Kuid,
                    instance = b.Key,
                    closed = b.Closed,
                }).ToList();
            bool bellOnClose = bells.Any(b => b.closed);
            bool bellOnOpen = bells.Any(b => !b.closed);
            bool throttleRose = run.Events.Any(e =>
                (string?)e["event"] == "throttle-movement");
            GslCrossingState? state = run.CrossingIndex >= 0
                ? _gslHost?.Crossings.FirstOrDefault(
                    c => c.Index == run.CrossingIndex) : null;
            var doc = new
            {
                schema = "trainzlab-crossing-run/1",
                crossing = run.Crossing is null ? null : new
                {
                    kuid = run.Crossing.Kuid,
                    name = run.Crossing.Name,
                    edge = run.Crossing.Edge,
                    t = run.Crossing.T,
                    pos = new[]
                    {
                        run.Crossing.Position.X, run.Crossing.Position.Y,
                        run.Crossing.Position.Z,
                    },
                },
                train = run.TrainIndex,
                forward = new
                {
                    closed_seen = run.ForwardClosedSeen,
                    reopened = run.ForwardReopened,
                },
                reverse = new
                {
                    closed_seen = run.ReverseClosedSeen,
                    reopened = run.ReverseReopened,
                },
                throttle_movement = throttleRose,
                bells,
                bell_on_close = bellOnClose,
                bell_on_open = bellOnOpen,
                barrier_strokes = run.Motions,
                audio_drop_frames = run.AudioDropFrames,
                final_state = state is null ? null : new
                {
                    closed = state.Closed,
                    near = state.Near,
                },
                captures = run.Captures,
                errors = run.Errors,
                timed_out = run.TimedOut,
                blocked = run.BlockedReason,
                events = run.Events,
            };
            string json = JsonSerializer.Serialize(doc,
                new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(Path.Combine(run.OutDir,
                "crossing_sequence.json"), json);
            bool pass = run.ForwardClosedSeen && run.ForwardReopened &&
                run.ReverseClosedSeen && run.ReverseReopened &&
                bellOnClose && bellOnOpen && throttleRose &&
                run.ForwardTraversed && run.ReverseTraversed &&
                run.BlockedReason is null && !run.TimedOut && run.Errors.Count == 0 && run.AudioDropFrames == 0;
            ExitCode = pass ? 0 : run.BlockedReason is not null ? 2 : 1;
            File.WriteAllText(Path.Combine(run.OutDir, "summary.txt"),
                $"crossing run {(pass ? "PASS" : run.BlockedReason is not null ? "BLOCKED" : "FAIL")}\n" +
                $"blocked: {run.BlockedReason ?? "none"}\n" +
                $"crossing {run.Crossing?.Kuid} {run.Crossing?.Name} at " +
                $"{run.Crossing?.Position.X:F1},{run.Crossing?.Position.Z:F1}\n" +
                $"forward closed {run.ForwardClosedSeen} reopened " +
                $"{run.ForwardReopened}\n" +
                $"reverse closed {run.ReverseClosedSeen} reopened " +
                $"{run.ReverseReopened}\n" +
                $"bell close {bellOnClose} open {bellOnOpen}, throttle " +
                $"{throttleRose}, captures {run.Captures.Count}, " +
                $"errors {run.Errors.Count}, timeout {run.TimedOut}\n" +
                $"audio drop frames {run.AudioDropFrames}\n" +
                string.Join("\n", run.Errors.Select(e => "  " + e)));
            Console.WriteLine($"crossing-run: {(pass ? "PASS" : run.BlockedReason is not null ? "BLOCKED" : "FAIL")} " +
                              $"({run.Captures.Count} captures, " +
                              $"{run.Errors.Count} errors) -> {run.OutDir}");
            Close();
        }
        catch (Exception e)
        {
            ExitCode = 1;
            Console.Error.WriteLine("crossing-run: finish failed: " + e);
            Close();
        }
    }

    private void BeginCrossingLeg(CrossingRun run, Train train)
    {
        run.LastProgress = 0;
        run.WatchClock = _clock;
        run.WatchDistance = run.LegStartDistance = train.Distance;
        run.LegDirection = train.Direction;
        run.LegTouched = false;
        run.PreviousFrontPose = train.FrontPose;
        run.PreviousDistance = train.Distance;
        float s = run.Crossing!.T * _network!.Edge(run.Crossing.Edge).Length;
        run.LegCrossingDistance = train.DistanceToTarget((run.Crossing.Edge, s)) ?? float.PositiveInfinity;
    }

    private static bool CrossingLegPassed(CrossingRun run, Train train) =>
        run.LegTouched && (train.Distance - run.LegStartDistance) * run.LegDirection > run.LegCrossingDistance + 0.5f;

    private static bool CrossingRearClear(CrossingRun run, Train train) =>
        CrossingLegPassed(run, train) &&
        (train.Distance - run.LegStartDistance) * run.LegDirection >
        run.LegCrossingDistance + train.Vehicles.Sum(v => v.Length);
}
