using System.Diagnostics;
using System.Text.Json;
using OpenTK.Mathematics;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

/// <summary>
/// Report 72 T01 bounded headless acceptance for the unified train command
/// path: manual DCC both directions, stop, reverser, owner arbitration
/// (script/autopilot refusal + explicit stop takeover), VM echo handling,
/// coupled-vehicle following, junction passage on every approach incident to a
/// switch, and grade/turn following measurements. Reads the installed assets
/// read-only and writes its JSON result under the caller-provided directory.
/// Every loop is frame-bounded and the run has a wall-clock watchdog; a stall
/// yields HOLD with a reason instead of retrying.
/// </summary>
public static class TrainCommandCheck
{
    public sealed class CheckResult
    {
        public string Name { get; set; } = "";
        public bool Ok { get; set; }
        public string Detail { get; set; } = "";
        public Dictionary<string, object?> Measured { get; set; } = new();
    }

    private delegate void CheckSink(string name, bool ok, string detail,
        Dictionary<string, object?>? measured = null);

    private const float Dt = SimCheck.FixedDt;
    private static readonly Stopwatch Wall = new();

    private static bool TimedOut(int seconds, out string reason)
    {
        if (Wall.Elapsed.TotalSeconds <= seconds)
        {
            reason = "";
            return false;
        }
        reason = $"watchdog: wall {Wall.Elapsed.TotalSeconds:F1}s > {seconds}s";
        return true;
    }

    public static int Run(string assetsDir, string? outputDir = null,
        string? mapId = null)
    {
        Wall.Restart();
        var results = new List<CheckResult>();
        string resultDir = outputDir ?? Path.Combine(Directory.GetCurrentDirectory(),
            "train-command-check");
        Directory.CreateDirectory(resultDir);
        bool hold = false;
        string holdReason = "";
        int errors = 0;

        void Check(string name, bool ok, string detail,
            Dictionary<string, object?>? measured = null)
        {
            results.Add(new CheckResult
            {
                Name = name,
                Ok = ok,
                Detail = detail,
                Measured = measured ?? new Dictionary<string, object?>(),
            });
            if (!ok)
                errors++;
            Console.WriteLine($"  [{(ok ? "PASS" : "FAIL")}] {name}: {detail}");
        }

        try
        {
            SceneAssets assets = AssetLoader.Load(assetsDir, mapId);
            List<ResolvedConsist> resolved =
                ConsistLayout.Resolve(assets.Consists, assets.Meshes);
            TrackNetwork network = TrackNetwork.CreateSimNetwork(assets);
            Console.WriteLine($"train-test: {assets.MapId}, {network.VertexCount} v / " +
                              $"{network.EdgeCount} e, {resolved.Count} consists, " +
                              $"map {assets.MapId}");
            if (resolved.Count == 0)
                throw new InvalidDataException("map has no consists");

            RunManualAndOwnership(network, resolved, Check);
            if (TimedOut(60, out holdReason))
            {
                hold = true;
                throw new TimeoutException(holdReason);
            }
            RunCoupledFollowing(network, resolved, Check);
            if (TimedOut(120, out holdReason))
            {
                hold = true;
                throw new TimeoutException(holdReason);
            }
            RunJunctionPassage(network, resolved, Check);
            if (TimedOut(180, out holdReason))
            {
                hold = true;
                throw new TimeoutException(holdReason);
            }
            RunGradeAndTurn(network, resolved, Check);
            if (TimedOut(240, out holdReason))
            {
                hold = true;
                throw new TimeoutException(holdReason);
            }
        }
        catch (TimeoutException e)
        {
            hold = true;
            holdReason = e.Message;
            Console.Error.WriteLine("train-test: HOLD: " + holdReason);
        }
        catch (Exception e)
        {
            errors++;
            Console.Error.WriteLine(e);
        }

        var summary = new
        {
            schema = "trainzlab-train-command-check/1",
            mapId = mapId ?? "(default)",
            assetsDir,
            dt = Dt,
            hold,
            holdReason,
            checks = results.Count,
            failures = errors,
            elapsedSeconds = Wall.Elapsed.TotalSeconds,
            results,
        };
        string jsonPath = Path.Combine(resultDir, "train-command-check.json");
        File.WriteAllText(jsonPath, JsonSerializer.Serialize(summary,
            new JsonSerializerOptions { WriteIndented = true }));
        Console.WriteLine(hold
            ? $"train-test: HOLD {holdReason}"
            : errors == 0
                ? $"train-test: OK ({results.Count} checks, {Wall.Elapsed.TotalSeconds:F1}s)"
                : $"train-test: {errors} FAILED of {results.Count} ({Wall.Elapsed.TotalSeconds:F1}s)");
        Console.WriteLine("train-test: result " + jsonPath);
        return hold ? 2 : errors == 0 ? 0 : 1;
    }

    // ---------------------------------------------------------- manual + owner

    private static void RunManualAndOwnership(TrackNetwork network,
        IReadOnlyList<ResolvedConsist> resolved,
        CheckSink check)
    {
        Console.WriteLine("train-test: manual DCC / owner arbitration");
        TrainSim sim = TrainSim.Build(network, resolved, onlyConsist: 0);
        Train train = sim.Trains[0];
        float startDistance = (float)train.Distance;

        bool accepted = train.TryManualCommand(0.5f, false, out string reason);
        check("manual throttle accepted", accepted && train.VmDccThrottle == 0.5f,
            $"accepted={accepted} vmDcc={train.VmDccThrottle} owner={train.ControlOwner} reason={reason}",
            new() { ["vmDcc"] = train.VmDccThrottle, ["owner"] = train.ControlOwner.ToString() });

        for (int i = 0; i < 300; i++)
            sim.Advance(Dt);
        float moved = (float)train.Distance - startDistance;
        check("manual throttle moves the train",
            train.Speed > 0.05f && MathF.Abs(moved) > 0.5f,
            $"v={train.Speed:F3} m/s distance={moved:F2} m | {train.PhysicsReadback()}",
            new() { ["speed"] = train.Speed, ["distance"] = moved,
                ["readback"] = train.PhysicsReadback() });

        bool stopped = train.TryManualCommand(0f, false, out reason);
        int stopFrames = 0;
        while (train.Speed > 0.01f && stopFrames < 1200)
        {
            sim.Advance(Dt);
            stopFrames++;
        }
        check("manual stop brings the train to rest",
            stopped && train.Speed <= 0.01f,
            $"speed={train.Speed:F4} m/s after {stopFrames} frames, vmDcc={train.VmDccThrottle}",
            new() { ["speed"] = train.Speed, ["frames"] = stopFrames });

        int beforeDirection = train.Direction;
        bool reversed = train.TryManualCommand(-0.5f, flipDirection: true,
            out reason);
        check("manual reverser flips direction without moving the rake",
            reversed && train.Direction == -beforeDirection,
            $"direction {beforeDirection} -> {train.Direction}, vmDcc={train.VmDccThrottle}",
            new() { ["directionBefore"] = beforeDirection, ["directionAfter"] = train.Direction });

        float reverseStart = (float)train.Distance;
        for (int i = 0; i < 240; i++)
            sim.Advance(Dt);
        float reverseMoved = (float)train.Distance - reverseStart;
        check("reverse DCC moves the train the other way",
            train.Speed > 0.05f && MathF.Sign(reverseMoved) == train.Direction,
            $"v={train.Speed:F3} moved {reverseMoved:F2} m along direction {train.Direction}",
            new() { ["speed"] = train.Speed, ["distance"] = reverseMoved, ["direction"] = train.Direction });
        train.TryManualCommand(0f, false, out _);
        for (int i = 0; i < 600 && train.Speed > 0.01f; i++)
            sim.Advance(Dt);

        // Script DCC (VM frame value different from the engine's command).
        train.ApplyVmControl(new GslTrainControl { Index = 0, Dcc = 0.7f }, network);
        check("script DCC claims ownership",
            train.ControlOwner == TrainControlOwner.Script &&
            train.VmDccThrottle == 0.7f,
            $"owner={train.ControlOwner} vmDcc={train.VmDccThrottle} reason={train.ControlOwnerReason}",
            new() { ["owner"] = train.ControlOwner.ToString(), ["vmDcc"] = train.VmDccThrottle });

        bool refused = !train.TryManualCommand(0.5f, false, out reason);
        check("manual throttle refused under script owner with reason",
            refused && reason.Contains("script control", StringComparison.OrdinalIgnoreCase) &&
            train.VmDccThrottle == 0.7f,
            $"refused={refused} reason='{reason}' vmDcc={train.VmDccThrottle}",
            new() { ["reason"] = reason, ["vmDcc"] = train.VmDccThrottle });

        // The VM echoing the engine's own last command must not look like a
        // script change (this is what would make manual driving impossible).
        train.TryManualCommand(0f, false, out _);
        train.ApplyVmControl(new GslTrainControl { Index = 0, Dcc = 0f }, network);
        check("VM echo of the manual stop keeps manual ownership",
            train.ControlOwner == TrainControlOwner.Manual,
            $"owner={train.ControlOwner} vmDcc={train.VmDccThrottle}",
            new() { ["owner"] = train.ControlOwner.ToString() });

        train.TryManualCommand(0.4f, false, out _);
        train.ApplyVmControl(new GslTrainControl { Index = 0, Dcc = 0.4f }, network);
        check("VM echo of a manual DCC command keeps manual ownership",
            train.ControlOwner == TrainControlOwner.Manual &&
            train.VmDccThrottle == 0.4f,
            $"owner={train.ControlOwner} vmDcc={train.VmDccThrottle}");

        // Autopilot target claims ownership; stop releases it.
        int targetEdge = train.FrontPose.Edge;
        train.ApplyVmControl(new GslTrainControl
        {
            Index = 0,
            Target = new GslTrainTarget
            {
                Edge = targetEdge,
                T = 0.8f,
                Ok = true,
                Label = "train-test",
            },
        }, network);
        check("autopilot target claims ownership",
            train.ControlOwner == TrainControlOwner.Autopilot,
            $"owner={train.ControlOwner} reason={train.ControlOwnerReason}",
            new() { ["owner"] = train.ControlOwner.ToString() });
        bool refusedAp = !train.TryManualCommand(0.5f, false, out reason);
        check("manual throttle refused under autopilot owner",
            refusedAp && reason.Contains("autopilot", StringComparison.OrdinalIgnoreCase),
            $"refused={refusedAp} reason='{reason}'");
        bool stopAp = train.TryManualCommand(0f, false, out reason);
        check("stop releases autopilot to manual",
            stopAp && train.ControlOwner == TrainControlOwner.Manual &&
            train.VmAutopilotTarget is null && !train.VmAutopilotStop,
            $"owner={train.ControlOwner} target={(train.VmAutopilotTarget is null ? "none" : "set")} reason='{reason}'");

        bool stopAlways = train.TryManualCommand(0f, false, out reason);
        check("stop is idempotent and never refused",
            stopAlways && reason.Length == 0,
            $"accepted={stopAlways} reason='{reason}'");
    }

    // ------------------------------------------------------- coupled following

    private static void RunCoupledFollowing(TrackNetwork network,
        IReadOnlyList<ResolvedConsist> resolved,
        CheckSink check)
    {
        Console.WriteLine("train-test: coupled-vehicle following");
        if (resolved.Count < 3)
        {
            check("coupled following fixture available", false,
                $"map has {resolved.Count} consists, need >= 3");
            return;
        }
        TrainSim sim = TrainSim.Build(network, resolved);
        // P06: prefer an unpowered rake as the stationary leader (the recovered
        // physics gives it no traction, making this gate test deterministic);
        // otherwise the slowest powered consist. The follower must be powered.
        Train? follower = sim.Trains.FirstOrDefault(t => t.Physics.PoweredCount > 0);
        if (follower is null)
        {
            check("coupled following fixture available", false,
                "map has no powered follower consist");
            return;
        }
        var candidates = sim.Trains
            .Where(t => !ReferenceEquals(t, follower))
            .OrderBy(t => t.Physics.PoweredCount > 0 ? 1 : 0)
            .ThenBy(t => t.Physics.TractiveAccelMps2)
            .ToList();
        Train? leader = null;
        bool placed = false;
        string placeReason = "no placement candidate";
        foreach (Train candidate in candidates)
        {
            try
            {
                TrackPose rear = candidate.RearPose();
                TrackPose probe = network.Advance(rear, 40f);
                // Face the follower toward the leader so the gate is approached
                // on the leader's line instead of running away from it.
                Vector3 toLeader = network.PositionAt(rear) - network.PositionAt(probe);
                int dir = Vector3.Dot(network.DirectionAt(probe), toLeader) >= 0f ? 1 : -1;
                follower.RestoreSnapshot(dir, 0f, 0d, false, false, false);
                follower.PlaceFrontAt(probe);
                follower.RestoreSnapshot(dir, 0f, 0d, false, false, false);
                bool alreadyOverlapping = follower.Vehicles.Any(v =>
                    candidate.OccupiesEdge(v.Pose.Edge));
                if (alreadyOverlapping)
                {
                    placeReason = $"placement {candidate.Name} overlaps";
                    continue;
                }
                leader = candidate;
                placed = true;
                break;
            }
            catch (Exception e)
            {
                placeReason = e.Message;
            }
        }
        if (!placed || leader is null)
        {
            check("coupled following placement", false, placeReason);
            return;
        }
        leader.TryManualCommand(0f, false, out _);
        follower.TryManualCommand(1f, false, out _);
        bool overlap = false;
        float minGap = float.MaxValue;
        int frames = 0;
        for (; frames < 3600 && !overlap; frames++)
        {
            sim.Advance(Dt);
            foreach (TrainVehicle vehicle in follower.Vehicles)
                if (leader.OccupiesEdge(vehicle.Pose.Edge))
                {
                    overlap = true;
                    break;
                }
            float gap = (network.PositionAt(follower.FrontPose) -
                         network.PositionAt(leader.RearPose())).Length;
            minGap = MathF.Min(minGap, gap);
            if (follower.BlockedFrames > 0 && follower.Speed <= 0f)
                break;
        }
        check("follower never enters a leader-occupied edge",
            !overlap,
            $"overlap={overlap} min centre gap {minGap:F2} m after {frames} frames",
            new() { ["overlap"] = overlap, ["minGapM"] = minGap, ["frames"] = frames });
        check("follower applies the occupancy gate before the leader",
            follower.BlockedFrames > 0 && follower.Speed <= 0.01f,
            $"blockedFrames={follower.BlockedFrames} followerSpeed={follower.Speed:F4} leaderSpeed={leader.Speed:F3}",
            new()
            {
                ["followerBlockedFrames"] = follower.BlockedFrames,
                ["followerSpeed"] = follower.Speed,
                ["leaderSpeed"] = leader.Speed,
                ["followerVehicles"] = follower.Vehicles.Count,
                ["leaderVehicles"] = leader.Vehicles.Count,
            });
    }

    // -------------------------------------------------------- junction passage

    private static void RunJunctionPassage(TrackNetwork network,
        IReadOnlyList<ResolvedConsist> resolved,
        CheckSink check)
    {
        Console.WriteLine("train-test: junction passage (all approach directions)");
        // Pick a real junction. The sim graph is the 5 m TLTR tessellation, so
        // a junction's own incident edges are short chords: the loco is placed
        // a couple of metres back on the approaching chord, which is where the
        // native switch throw applies.
        int vertex = -1;
        int bestApproaches = 0;
        int scanned = 0;
        for (int v = 0; v < network.VertexCount && scanned < 3000; v++)
        {
            if (!network.IsSwitch(v))
                continue;
            scanned++;
            int approaches = 0;
            foreach (int incident in network.IncidentEdges(v))
                if (network.IsDrivable(incident) &&
                    network.Edge(incident).Length >= 0.55f &&
                    network.Branches(v, incident).Count >= 2)
                    approaches++;
            if (approaches > bestApproaches)
            {
                bestApproaches = approaches;
                vertex = v;
            }
            if (bestApproaches >= 3)
                break;
        }
        if (vertex < 0)
        {
            check("switch vertex found", false, "network has no degree>=3 vertex");
            return;
        }
        Console.WriteLine($"  junction fixture: vertex {vertex} " +
                          $"({network.JunctionLabel(vertex)}, " +
                          $"{network.IncidentEdges(vertex).Length} incident, " +
                          $"{bestApproaches} long approaches)");

        // Occupancy interlock refusal on the same consumer.
        TrainSim sim = TrainSim.Build(network, resolved, onlyConsist: 0);
        Train train = sim.Trains[0];
        int tested = 0;
        int passed = 0;
        foreach (int incoming in network.IncidentEdges(vertex))
        {
            List<int> branches = network.Branches(vertex, incoming);
            if (!network.IsDrivable(incoming) || branches.Count < 2 ||
                network.Edge(incoming).Length < 0.55f)
                continue;
            if (!PlaceApproaching(sim, train, network, incoming, vertex, 0.4f,
                    out string placeReason))
            {
                check($"junction approach e{incoming}", false, placeReason);
                continue;
            }
            int chosen = branches[1];
            network.SetSwitchDirection(vertex, incoming, 1);
            train.TryManualCommand(1f, false, out _);
            int frames = 0;
            int firstEdge = incoming;
            for (; frames < 900; frames++)
            {
                sim.Advance(Dt);
                if (train.FrontPose.Edge != incoming)
                {
                    firstEdge = train.FrontPose.Edge;
                    break;
                }
            }
            bool tookBranch = firstEdge == chosen;
            tested++;
            if (tookBranch)
                passed++;
            check($"approach e{incoming} takes displayed branch e{chosen}",
                tookBranch,
                $"first edge after junction e{firstEdge} (expected e{chosen}), " +
                $"after {frames} frames, {network.Branches(vertex, incoming).Count} branches");
            // Reset the switch and the train between approaches.
            network.SetSwitchDirection(vertex, incoming, 0);
            train.TryManualCommand(0f, false, out _);
        }
        check("junction passage exercised every approach direction",
            tested >= 2 && passed == tested,
            $"{passed}/{tested} approaches took the displayed branch");

        // Locked-junction refusal: a vehicle sitting on the junction makes the
        // occupancy predicate true, which is the gate the switch consumer uses.
        TrainSim blocked = TrainSim.Build(network, resolved);
        int occupant = -1;
        for (int t = 0; t < blocked.Trains.Count; t++)
            if (blocked.Trains[t].Vehicles.Count > 0)
            {
                occupant = t;
                break;
            }
        if (occupant >= 0)
        {
            int lockEdge = network.IncidentEdges(vertex)[0];
            TrackNetwork.EdgeInfo info = network.Edge(lockEdge);
            blocked.Trains[occupant].PlaceFrontAt(new TrackPose
            {
                Edge = lockEdge,
                S = info.B == vertex ? info.Length : 0f,
                Dir = info.B == vertex ? (sbyte)1 : (sbyte)-1,
            });
            bool locked = blocked.IsVertexLockedByAnyTrain(vertex);
            check("junction occupancy lock predicate reports the occupant",
                locked, $"vertex {vertex} locked={locked}");
        }
    }


    private static bool PlaceApproaching(TrainSim sim, Train train,
        TrackNetwork network, int incoming, int vertex, float back,
        out string reason)
    {
        reason = "";
        TrackNetwork.EdgeInfo info = network.Edge(incoming);
        bool vertexAtB = info.B == vertex;
        float startS = vertexAtB ? info.Length - back : back;
        if (startS < 0f || startS > info.Length)
        {
            reason = $"edge {incoming} too short for a {back} m approach";
            return false;
        }
        // Keep the pose in +spine (A->B) and set the travel direction toward
        // the vertex: with ds = speed*dt*Direction, Direction = +1 moves
        // toward B, -1 toward A. Facing the pose the other way would send the
        // train out the far end of the edge.
        int wantedDirection = vertexAtB ? 1 : -1;
        if (train.Direction != wantedDirection)
            train.Reverse();
        var pose = new TrackPose { Edge = incoming, S = startS, Dir = 1 };
        train.PlaceFrontAt(pose);
        if (train.FrontPose.Edge != incoming)
        {
            reason = $"front placement left edge {incoming}";
            return false;
        }
        return true;
    }

    // ---------------------------------------------------------- grade / turns

    private static void RunGradeAndTurn(TrackNetwork network,
        IReadOnlyList<ResolvedConsist> resolved,
        CheckSink check)
    {
        Console.WriteLine("train-test: grade and turn following");
        TrainSim sim = TrainSim.Build(network, resolved, onlyConsist: 0);
        Train train = sim.Trains[0];
        train.TryManualCommand(1f, false, out _);
        float minY = float.MaxValue, maxY = float.MinValue;
        float maxDeviation = 0f;
        float maxHeadingStep = 0f;
        float totalHeading = 0f;
        float previousYaw = float.NaN;
        bool nan = false;
        int frames = 0;
        for (; frames < 2400; frames++)
        {
            sim.Advance(Dt);
            if (!float.IsFinite(train.Speed) ||
                !float.IsFinite((float)train.Distance))
            {
                nan = true;
                break;
            }
            Vector3 front = network.PositionAt(train.FrontPose);
            minY = MathF.Min(minY, front.Y);
            maxY = MathF.Max(maxY, front.Y);
            (float distance, _) = network.Project(front);
            maxDeviation = MathF.Max(maxDeviation, distance);
            float yaw = network.YawDegAt(train.FrontPose);
            if (float.IsFinite(previousYaw))
            {
                float delta = (yaw - previousYaw) % 360f;
                if (delta > 180f) delta -= 360f;
                if (delta < -180f) delta += 360f;
                maxHeadingStep = MathF.Max(maxHeadingStep, MathF.Abs(delta));
                totalHeading += MathF.Abs(delta);
            }
            previousYaw = yaw;
        }
        check("full-throttle run stays finite and on the network",
            !nan && maxDeviation < 0.01f,
            $"frames={frames} nan={nan} max offset {maxDeviation * 1000:F2} mm",
            new() { ["frames"] = frames, ["maxOffsetM"] = maxDeviation });
        check("track geometry sampled in 3D (grade/turn measurement)",
            maxY - minY >= 0f && totalHeading > 0f,
            $"Y range {minY:F2}..{maxY:F2} m ({maxY - minY:F2} m), " +
            $"total heading {totalHeading:F1} deg, max step {maxHeadingStep:F2} deg/frame",
            new()
            {
                ["minY"] = minY,
                ["maxY"] = maxY,
                ["gradeRangeM"] = maxY - minY,
                ["totalHeadingDeg"] = totalHeading,
                ["maxHeadingStepDeg"] = maxHeadingStep,
                ["maxOffsetM"] = maxDeviation,
            });
        train.TryManualCommand(0f, false, out _);
    }

}
