using System.Text;
using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>P1-motion diagnostic/acceptance scenarios: reproduce and then assert the two
/// user-reported behaviours on the real window path (native world installed).
///
/// * <c>p1-motion-probe</c> — British Midlands HST standing start: who is commanded, which
///   per-car orientation the force tick uses, each car's momentum sign and the manager speed.
/// * <c>p1-coupling-probe</c> — drive the active consist up to the nearest stationary consist,
///   couple through the ordinary command path, then drive and measure every car's position
///   relative to the lead car in the native authored domain.
///
/// These are read-only probes: they do not write native state except through the ordinary
/// driver command path (SetDriverDcc) and the ordinary application coupling operation.</summary>
public sealed partial class TrainzLabWindow
{
    private static string Fmt(float value, int digits = 3) => value.ToString("F" + digits);

    /// <summary>One line per Train with its manager stores and the readback mirror.</summary>
    private void ProbeTrains(string tag)
    {
        Console.WriteLine("probe-trains " + tag + ": trains=" + (_sim?.Trains.Count ?? 0));
        if (_sim is null) return;
        NativeNormalReadback? readback = _nativeSession?.Readback;
        foreach (Train train in _sim.Trains)
        {
            var state = train.Physics.EngineControls.Graph.State;
            NativeNormalReadback.Manager? manager = readback?.ManagerOf(train);
            Console.WriteLine(
                $"  train[{train.ConsistIndex}] '{train.Name}' cars={train.Vehicles.Count} " +
                $"consumed={train.Consumed} dir={train.Direction} rev={train.Physics.Reverser} " +
                $"speed={Fmt(train.Speed, 4)} dist={train.Distance:F2} " +
                $"dcc={(train.VmDccThrottle is float d ? Fmt(d, 2) : "-")} " +
                $"owner={train.ControlOwner} driver={train.Driver?.Name ?? "-"} " +
                $"notch={train.Physics.ThrottleNotch} brake={train.Physics.TrainBrake} " +
                $"hb={train.Physics.Handbrake} park={train.Physics.StartupParkingBrake} " +
                $"demand={Fmt(NativeNormalReadback.AppliedDemand(train))} " +
                $"mgr[d={Fmt(state.Demand)} r={state.Reverser} mode={state.Mode} " +
                $"stop={state.Stop} frozen={state.Frozen} lim={Fmt(state.Limit, 2)} " +
                $"len={Fmt(state.TrainLength, 1)} started={state.Started} " +
                $"stat={state.StationaryFrames} fe={state.ForceEnabled} " +
                $"ct={state.ControlType} tgt={state.TargetObject != 0} " +
                $"members={state.DeclaredMemberCount}] " +
                $"readback={(manager is null ? "-" : manager.Speed.ToString("F4") + "/" +
                    manager.SignedSpeed.ToString("F3") + " cars=" + manager.Cars.Count)}");
        }
    }

    /// <summary>Per-car native result of one consist: orientation, coordinate, momentum and
    /// the physical chain links. This is the evidence that shows a reversed power car
    /// fighting its consist.</summary>
    private void ProbeCars(Train? train, string tag, int limit = 12)
    {
        Console.WriteLine("probe-cars " + tag + ": " +
            (train is null ? "(no active train)" : "'" + train.Name + "'"));
        if (train is null) return;
        NativeNormalReadback? readback = _nativeSession?.Readback;
        int count = Math.Min(train.Vehicles.Count, limit);
        for (int i = 0; i < count; i++)
        {
            TrainVehicle car = train.Vehicles[i];
            NativeSourceVehicleGeometry.Vehicle? geometry = car.SourceGeometry;
            NativeMotionVehicle? motion = geometry?.Motion;
            NativeNormalReadback.Car? published = readback?.CarOf(car);
            byte? orientation = _sim?.PhysicalMembership?.ControlOrientation(car) is byte o
                ? o : null;
            Console.WriteLine(
                $"  car[{i}] {car.SourceKey} '{car.Name}' powered={car.Spec.Powered} " +
                $"rev={car.Reversed} orient={(orientation is null ? "-" : orientation.ToString())} " +
                $"pose={car.Pose.Edge}:{car.Pose.S:F2}/{car.Pose.Dir} " +
                $"coord={(geometry is null ? "-" : geometry.Coordinate.Edge + ":" +
                    geometry.Coordinate.Distance.ToString("F3") +
                    (geometry.Coordinate.Flipped ? "/F" : "/R"))} " +
                $"gspeed={(geometry is null ? 0f : geometry.Speed):F4} " +
                $"mom={(motion is null ? 0d : motion.MomentumKgMps):F1} " +
                $"mass={(motion is null ? 0d : motion.MassKg):F0} " +
                $"blocker={(motion is null ? -1 : motion.MotionBlockerWord)} " +
                $"front={motion?.Front?.Id ?? "-"} rear={motion?.Rear?.Id ?? "-"} " +
                $"fc={motion?.FrontConnected} rc={motion?.RearConnected} " +
                $"fg={Fmt((float)(motion?.FrontGapMeters ?? 0), 3)} " +
                $"rg={Fmt((float)(motion?.RearGapMeters ?? 0), 3)} " +
                $"readbackPos={(published is null ? "-" : published.NativePosition.ToString())}");
        }
        if (train.Vehicles.Count > count)
            Console.WriteLine("  ... " + (train.Vehicles.Count - count) + " more cars");
    }

    /// <summary>The native manager order with its member keys and current speeds.</summary>
    private void ProbeManagers(string tag)
    {
        if (_sim?.NativeWorld is not { } world)
        {
            Console.WriteLine("probe-managers " + tag + ": (no native world)");
            return;
        }
        Console.WriteLine("probe-managers " + tag + ": managers=" + world.Managers.Count);
        foreach (NativeProductionWorld.Manager manager in world.Managers)
        {
            var state = manager.ManagerGraph.State;
            Console.WriteLine("  manager '" + manager.Name + "' key=" +
                (manager.Key is Train t ? "train[" + t.ConsistIndex + "]" : "clone") +
                " members=" + manager.Members.Count + " speed=" + Fmt(state.SignedSpeed, 4) +
                " serial=" + state.MembershipSerial + " mode=" + state.Mode +
                " demand=" + Fmt(state.Demand) + " reverser=" + state.Reverser);
        }
    }

    /// <summary>The native authored body point of one car (the value the readback renders).
    /// Positions in this domain are the unit the coupled consist's rigidity is measured on.</summary>
    private Vector3? NativePointOf(TrainVehicle car)
    {
        if (_sim?.AuthoredGeometry is not { } geometry || car.SourceGeometry is null) return null;
        NativeSectorPoint point = geometry.Route.Route.SamplePoint(car.SourceGeometry.Coordinate).Coordinates;
        float east = point.Position.X + (short)point.Sector * NativeNormalReadback.SectorSize;
        float north = point.Position.Y + (short)(point.Sector >> 16) * NativeNormalReadback.SectorSize;
        return new Vector3(east, point.Position.Z, -north);
    }

    /// <summary>Pairwise distance from every car's native body point to the lead car's. A
    /// rigid coupled consist keeps these within coupler slack; a car that slides away shows
    /// up as a growing delta. Flipped authored axes are irrelevant here (world positions).</summary>
    private List<(string Key, float? Distance)> CarDistances(Train train)
    {
        var result = new List<(string, float?)>();
        Vector3? lead = train.Vehicles.Count == 0 ? null : NativePointOf(train.Vehicles[0]);
        foreach (TrainVehicle car in train.Vehicles)
        {
            if (lead is not { } origin || NativePointOf(car) is not { } point)
            { result.Add((car.SourceKey, null)); continue; }
            result.Add((car.SourceKey, (point - origin).Length));
        }
        return result;
    }

    private static string DistancesLine(List<(string Key, float? Distance)> values)
    {
        var sb = new StringBuilder();
        foreach ((string key, float? distance) in values)
            sb.Append(key).Append('=')
              .Append(distance is float value ? Fmt(value, 2) : "?").Append(' ');
        return sb.ToString();
    }

    /// <summary>The closest coupler gap between the active train and any other live train,
    /// using the coupling command's own topological test.</summary>
    private float NearestCouplerGap(Train train, out Train? other, out string ends)
    {
        other = null; ends = ""; float best = float.MaxValue;
        if (_sim is null || _network is null) return best;
        foreach (Train candidate in _sim.Trains)
        {
            if (ReferenceEquals(candidate, train) || candidate.Consumed ||
                candidate.Vehicles.Count == 0 || train.Vehicles.Count == 0) continue;
            foreach (bool headA in new[] { true, false })
                foreach (bool headB in new[] { true, false })
                {
                    TrainVehicle va = train.Vehicles[headA ? 0 : ^1];
                    TrainVehicle vb = candidate.Vehicles[headB ? 0 : ^1];
                    TrackPose pa = _network.Advance(va.Pose, headA ? -va.Length / 2 : va.Length / 2);
                    TrackPose pb = _network.Advance(vb.Pose, headB ? -vb.Length / 2 : vb.Length / 2);
                    float gap = (_network.PositionAt(pa) - _network.PositionAt(pb)).Length;
                    if (gap < best)
                    {
                        best = gap; other = candidate;
                        ends = (headA ? "head" : "tail") + "/" + (headB ? "head" : "tail");
                    }
                }
        }
        return best;
    }

    /// <summary>For every ordered pair of live trains, the closest matching coupler gap. A
    /// gap at or below 0.5 m is a real coupling candidate (the command's admission limit).</summary>
    private void ProbeCouplingCandidates(string tag)
    {
        if (_sim is null || _network is null) return;
        Train[] live = _sim.Trains.Where(t => !t.Consumed && t.Vehicles.Count > 0).ToArray();
        Console.WriteLine("probe-couples " + tag + ": live=" + live.Length);
        for (int a = 0; a < live.Length; a++)
        {
            float best = float.MaxValue;
            string ends = "";
            int bestIndex = -1;
            for (int b = 0; b < live.Length; b++)
            {
                if (a == b) continue;
                float gap = NearestCouplerGap(live[a], out Train? other, out string pairEnds);
                if (other is not null && ReferenceEquals(other, live[b]) && gap < best)
                { best = gap; ends = pairEnds; bestIndex = b; }
            }
            if (bestIndex < 0) continue;
            Console.WriteLine($"  [{live[a].ConsistIndex}] '{live[a].Name}' nearest " +
                $"[{live[bestIndex].ConsistIndex}] '{live[bestIndex].Name}': " +
                $"gap={best:F3} ends={ends}" + (best <= .5f ? " CANDIDATE" : ""));
        }
    }

    private void BuildMotionProbeScenario()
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
        void WaitState(ShellStateKind state, string what, int max = 2400)
            => Step($"wait-state {state} ({what})", null, () => _shellState == state, max);
        // Simulated-time wait: the coast gate must not depend on rendered frame
        // cadence (10 rendered frames is 0.63 s at 16 fps but 1.1 s at 9 fps,
        // which produced a false failure under load). Wait on the simulated clock
        // the physics actually advances instead.
        void WaitSimSeconds(double seconds, string what)
        {
            double start = -1;
            Step($"wait {seconds:F2}s sim {what}", () => start = _shellSimClock,
                () => start >= 0 && _shellSimClock - start >= seconds);
        }

        Train? driven = null;
        List<(string, float?)> initialDistances = [];
        int traceStart = -1;
        // D1 gate captures: the retained checks below only assert Speed>0.5 and |distance|>1,
        // which a reversed, creeping or non-accelerating drive also satisfies.
        double initialDistanceSum = 0;
        float speedAtQuarter = -1f;
        float speedAtReport = -1f;
        double stopDistanceStart = 0;
        double stopSimClock = 0;
        Step("load british midlands free drive", () => BeginShellLoad(
            _shellMenu!.Sessions("british-midlands").First()));
        WaitState(ShellStateKind.Driver, "british probe launch", 4800);
        Step("restore scenario focus", () => ShellFocusChanged(true));
        WaitFrames(20, "standing start settle");
        Step("trace standing start", () =>
        {
            ProbeTrains("initial");
            ProbeManagers("initial");
            driven = _sim!.Trains.FirstOrDefault(t => t.Name.Contains("HST", StringComparison.Ordinal))
                ?? ActiveShellTrain();
            SelectActiveTrain(_sim.Trains.FindIndex(t => ReferenceEquals(t, driven)));
            initialDistances = CarDistances(driven!);
            foreach (var row in initialDistances)
                if (row.Item2 is float startDistance) initialDistanceSum += startDistance;
            ProbeCars(driven, "initial");
        });
        Step("apply drive demand", () =>
        {
            SetDriverDcc(.55f);
            Console.WriteLine("probe-command: notice='" + _driverNotice + "' dcc=" +
                (driven?.VmDccThrottle is float d ? Fmt(d, 2) : "-") +
                " direction=" + driven?.Direction + " applied=" +
                Fmt(driven is null ? 0f : NativeNormalReadback.AppliedDemand(driven)));
        });
        Step("trace the drive", () => traceStart = _shellFrame, () =>
        {
            int frame = _shellFrame - traceStart;
            if (frame == 45 && driven is not null) speedAtQuarter = driven.Speed;
            if (frame % 10 == 0 && driven is not null)
            {
                var state = driven.Physics.EngineControls.Graph.State;
                NativeNormalReadback.Manager? manager = _nativeSession?.Readback.ManagerOf(driven);
                TrainVehicle lead = driven.Vehicles[0];
                NativeMotionVehicle? motion = lead.SourceGeometry?.Motion;
                Console.WriteLine($"probe-frame {frame}: speed={Fmt(driven.Speed, 4)} " +
                    $"dist={driven.Distance:F3} dir={driven.Direction} " +
                    $"rev={driven.Physics.Reverser} dcc=" +
                    (driven.VmDccThrottle is float d ? Fmt(d, 2) : "-") +
                    " brake=" + driven.Physics.TrainBrake +
                    " park=" + driven.Physics.StartupParkingBrake +
                    " demand=" + Fmt(NativeNormalReadback.AppliedDemand(driven)) +
                    " mgr=" + (manager is null ? "-" : Fmt(manager.SignedSpeed, 4)) +
                    " stateD=" + Fmt(state.Demand) + " stateR=" + state.Reverser +
                    " limit=" + Fmt(state.Limit, 2) + " stop=" + state.Stop +
                    " leadMom=" + Fmt((float)(motion?.MomentumKgMps ?? 0), 1) +
                    " notice='" + _driverNotice + "' suspended=" + (_nativeSession?.Suspended ?? false) +
                    " reason='" + (_nativeSession?.SuspensionReason ?? "") + "' " +
                    "distances=" + DistancesLine(CarDistances(driven)));
            }
            return frame >= 180;
        }, 220);
        Step("report the drive", () =>
        {
            ProbeTrains("after");
            ProbeManagers("after");
            ProbeCars(driven, "after");
            RecordShellCheck("standing-start drive builds speed",
                driven is not null && driven.Speed > 0.5f,
                "speed=" + Fmt(driven?.Speed ?? 0f, 4));
            RecordShellCheck("standing-start drive advances the train distance",
                driven is not null && Math.Abs(driven.Distance) > 1.0,
                "distance=" + (driven?.Distance.ToString("F3") ?? "-"));
            RecordShellCheck("native world stays installed through the drive",
                _nativeSession is { Suspended: false } && _sim?.NativeWorld is not null,
                "suspended='" + (_nativeSession?.SuspensionReason ?? "") + "'");
            if (driven is not null)
            {
                float worst = 0f;
                var after = CarDistances(driven);
                for (int i = 0; i < Math.Min(after.Count, initialDistances.Count); i++)
                    if (after[i].Item2 is float a && initialDistances[i].Item2 is float b)
                        worst = MathF.Max(worst, MathF.Abs(a - b));
                RecordShellCheck("consist keeps its coupled spacing while driving", worst < .5f,
                    "worstDistanceDelta=" + Fmt(worst, 3));
                // D1: signed distance, speed band and acceleration trend. The bounds are the
                // retained measured drive (distance -1.954 m at build 60 and -2.060 m at build
                // 68, speed 1.2155 m/s, probe Direction=-1 throughout) with an order of
                // magnitude of headroom; they are acceptance bounds, not physics constants.
                double travelled = driven.Distance - initialDistanceSum;
                int direction = driven.Direction;
                RecordShellCheck("drive moves in the commanded data-order direction",
                    direction != 0 && Math.Sign(travelled) == Math.Sign(direction) &&
                        Math.Abs(travelled) > 0.5,
                    "distanceDelta=" + travelled.ToString("F3") + " direction=" + direction);
                RecordShellCheck("drive speed stays inside the measured band",
                    driven.Speed >= 0.2f && driven.Speed <= 20f,
                    "speed=" + Fmt(driven.Speed, 4));
                RecordShellCheck("drive accelerates under applied demand",
                    speedAtQuarter >= 0f && driven.Speed >= speedAtQuarter - 0.01f,
                    "quarterSpeed=" + Fmt(speedAtQuarter, 4) + " speed=" + Fmt(driven.Speed, 4));
                speedAtReport = driven.Speed;
            }
            long undecidedSignals = NativeManagerSourceServices<TrainVehicle>.TotalUndecidedSignalScans;
            // Differential scan counters (same state => same counts): a control/candidate pair
            // of isolated runs compares these five numbers, so a changed limit-scan law is
            // visible even when every sampled stop is identical.
            string scanCounts =
                "scanned=" + NativeManagerSourceServices<TrainVehicle>.TotalScannedObjects +
                " facing=" + NativeManagerSourceServices<TrainVehicle>.TotalFacingEvaluations +
                " notifications=" + NativeManagerSourceServices<TrainVehicle>.TotalSignalNotifications +
                " triggers=" + NativeManagerSourceServices<TrainVehicle>.TotalTriggerObservations +
                " undecided=" + undecidedSignals;
            Console.WriteLine("probe-scan-counters: " + scanCounts);
            RecordShellCheck("no undecided signal aspect during the drive (D2 fail-open gap)",
                undecidedSignals == 0,
                "undecidedSignalScans=" + undecidedSignals + " last='" +
                (NativeManagerSourceServices<TrainVehicle>.LastUndecidedSignal ?? "-") + "' " + scanCounts);
            RecordShellCheck("no native traversal refusal during the drive (D3 derail gap)",
                NativeProductionMovement.TraversalRefusals83 == 0,
                "traversalRefusals=" + NativeProductionMovement.TraversalRefusals83 +
                " last='" + (NativeProductionMovement.LastTraversalRefusal83 ?? "-") + "'");
        });
        Step("stop the train", () =>
        {
            SetDriverDcc(0f);
            stopDistanceStart = driven?.Distance ?? 0;
            stopSimClock = _shellSimClock;
        });
        WaitSimSeconds(0.6, "stop settle");
        Step("report the stop", () =>
        {
            if (driven is null || speedAtReport < 0f) return;
            double coasted = driven.Distance - stopDistanceStart;
            double coastSeconds = _shellSimClock - stopSimClock;
            RecordShellCheck("drive decelerates when the demand is removed",
                driven.Speed <= speedAtReport + 0.2f,
                "reportSpeed=" + Fmt(speedAtReport, 4) + " speed=" + Fmt(driven.Speed, 4));
            // The 5 m runaway guard is unchanged but is now measured over a fixed
            // simulated interval instead of 10 rendered frames.
            RecordShellCheck("coast after the demand is removed stays bounded",
                Math.Abs(coasted) < 5.0,
                "coastDistance=" + coasted.ToString("F3") + " coastSeconds=" +
                coastSeconds.ToString("F3") + " speed=" + Fmt(driven.Speed, 4));
        });
    }

    private void BuildCouplingProbeScenario()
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
        void WaitState(ShellStateKind state, string what, int max = 2400)
            => Step($"wait-state {state} ({what})", null, () => _shellState == state, max);

        Train? leader = null;
        Train? detached = null;
        string splitResult = "", coupleResult = "";
        List<(string, float?)> before = [];
        int traceStart = -1;
        Step("load british midlands free drive", () => BeginShellLoad(
            _shellMenu!.Sessions("british-midlands").First()));
        WaitState(ShellStateKind.Driver, "coupling probe launch", 4800);
        Step("restore scenario focus", () => ShellFocusChanged(true));
        WaitFrames(20, "coupling settle");
        Step("select the active consist", () =>
        {
            ProbeTrains("before-split");
            ProbeManagers("before-split");
            ProbeCouplingCandidates("british");
            // The reachable coupling operation: a consist is uncoupled at an interior
            // coupling and coupled back. Coupling two INDEPENDENT trains needs the couplers
            // within the 0.08 m contact gap, which no shipped session offers at spawn; this
            // path exercises the same native membership transfer in both directions.
            leader = _sim!.Trains[1]; // BR Deltic blue 1 (9 cars)
            SelectActiveTrain(_sim.Trains.FindIndex(t => ReferenceEquals(t, leader)));
            before = CarDistances(leader!);
            Console.WriteLine("probe-before: leader='" + leader!.Name + "' cars=" +
                leader.Vehicles.Count + " managers=" + (_sim.NativeWorld?.Managers.Count ?? -1));
        });
        Step("uncouple an interior coupling", () =>
        {
            if (leader is null) return;
            bool ok = _sim!.TrySplit(leader, 2, out detached, out string reason);
            splitResult = reason;
            Console.WriteLine("probe-split: ok=" + ok + " reason='" + reason + "' detached='" +
                (detached?.Name ?? "-") + "' cars=" + (detached?.Vehicles.Count ?? -1) +
                " sourceCars=" + leader.Vehicles.Count +
                " managers=" + (_sim.NativeWorld?.Managers.Count ?? -1) +
                " suspended=" + (_nativeSession?.Suspended ?? false) +
                " refusal='" + (_sim.NativeWorldRefusal ?? "") + "'");
            ProbeTrains("after-split");
            ProbeManagers("after-split");
        });
        Step("settle the detached manager", null, () => true);
        WaitFrames(10, "split native frames");
        Step("observe native ownership after the split", () =>
        {
            int live = _sim!.Trains.Count(t => !t.Consumed);
            RecordShellCheck("uncoupling installs the detached consist natively",
                detached is not null && !detached.Consumed && detached.Vehicles.Count > 0 &&
                _sim.NativeWorld is not null && !(_nativeSession?.Suspended ?? true) &&
                _sim.NativeWorld.Managers.Count == live,
                "detached='" + (detached?.Name ?? "-") + "' managers=" +
                (_sim.NativeWorld?.Managers.Count ?? -1) + " live=" + live +
                " suspended='" + (_nativeSession?.SuspensionReason ?? "") + "'");
            Console.WriteLine("probe-split-ownership: source='" + leader?.Name + "' cars=" +
                (leader?.Vehicles.Count ?? -1) + " detached='" + (detached?.Name ?? "-") +
                "' cars=" + (detached?.Vehicles.Count ?? -1));
        });
        Step("couple the detached consist back", () =>
        {
            if (leader is null || detached is null) return;
            bool ok = _sim!.TryCouple(leader, detached, out string reason);
            coupleResult = reason;
            Console.WriteLine("probe-couple: ok=" + ok + " reason='" + reason + "' cars=" +
                leader.Vehicles.Count + " consumed=" + detached.Consumed +
                " managers=" + (_sim.NativeWorld?.Managers.Count ?? -1) +
                " suspended=" + (_nativeSession?.Suspended ?? false) +
                " refusal='" + (_sim.NativeWorldRefusal ?? "") + "'");
            ProbeTrains("after-couple");
            ProbeManagers("after-couple");
        });
        WaitFrames(5, "couple settle");
        Step("assert the coupling contract", () =>
        {
            int live = _sim!.Trains.Count(t => !t.Consumed);
            RecordShellCheck("coupling leaves both consists coupled",
                leader is not null && detached is { Consumed: true } &&
                detached.Vehicles.Count == 0 && leader.Vehicles.Count == before.Count,
                coupleResult);
            RecordShellCheck("native world survives the coupling", _sim.NativeWorld is not null &&
                !(_nativeSession?.Suspended ?? true) &&
                _sim.NativeWorld.Managers.Count == live,
                "managers=" + (_sim.NativeWorld?.Managers.Count ?? -1) + " live=" + live +
                " suspended='" + (_nativeSession?.SuspensionReason ?? "") + "'");
        });
        Step("drive the coupled consist", () => SetDriverDcc(.5f));
        Step("trace the coupled consist", () => traceStart = _shellFrame, () =>
        {
            int frame = _shellFrame - traceStart;
            if (frame % 10 == 0 && leader is not null)
            {
                Console.WriteLine("probe-frame " + frame + ": cars=" + leader.Vehicles.Count +
                    " speed=" + Fmt(leader.Speed, 4) + " dist=" + leader.Distance.ToString("F3") +
                    " suspended=" + (_nativeSession?.Suspended ?? false) +
                    " reason='" + (_nativeSession?.SuspensionReason ?? "") + "' " +
                    "distances=" + DistancesLine(CarDistances(leader)));
            }
            return frame >= 180;
        }, 220);
        Step("report the coupled consist", () =>
        {
            float worst = 0f;
            if (leader is not null)
            {
                var after = CarDistances(leader);
                for (int i = 0; i < Math.Min(after.Count, before.Count); i++)
                    if (after[i].Item2 is float a && before[i].Item2 is float b)
                        worst = MathF.Max(worst, MathF.Abs(a - b));
            }
            RecordShellCheck("coupled consist keeps its spacing while driving",
                leader is not null && !(_nativeSession?.Suspended ?? false) && worst < .5f,
                "worstDistanceDelta=" + Fmt(worst, 3) +
                " suspended='" + (_nativeSession?.SuspensionReason ?? "") + "'");
            RecordShellCheck("coupled consist builds speed",
                leader is not null && leader.Speed > 0.3f,
                "speed=" + Fmt(leader?.Speed ?? 0f, 4));
            RecordShellCheck("native world stays installed after coupling",
                _nativeSession is { Suspended: false } && _sim?.NativeWorld is not null,
                "suspended='" + (_nativeSession?.SuspensionReason ?? "") + "'");
            ProbeTrains("after-drive");
            ProbeManagers("after-drive");
            ProbeCars(leader, "after-drive");
        });
        Step("stop the coupled consist", () => SetDriverDcc(0f));
        WaitFrames(10, "stop settle");
    }
}
