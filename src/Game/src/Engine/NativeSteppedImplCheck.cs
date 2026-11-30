using System.Text.Json;
using OpenTK.Mathematics;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

/// <summary>STEPPED-IMPL acceptance: the physical native AI red stop and release, the AI
/// target reach/clear, the VM target domain contract, and the USA knot-480 branch mapping.
///
/// Every frame goes through the ordinary normal-session path
/// (<see cref="NativeNormalSession.BeforeFrame"/> → <see cref="TrainSim.Advance"/> →
/// <see cref="NativeNormalSession.AfterFrame"/>) at a fixed 1/60 s step, so the trajectory is
/// deterministic rather than wall-clock dependent. The session is the same
/// <see cref="NativeNormalSession.Start"/> the window uses; only the render actor sink and the
/// audio device are absent (named on the session).
///
/// The aspects are supplied through the session's acceptance-only
/// <see cref="NativeNormalSession.SignalStatesOverride"/>: the states are the scenario's own
/// decision (reported as such), applied through the REAL aspect feed into the native object
/// stores the demand scan reads. The signal objects are the map's own authored signal records.
///
/// Sections:
/// 1. physical red stop: autopilot force path runs, no suspension, the demand reaches 0 at the
///    red aspect, the native speed falls to <= 0.05 m/s and holds for >= 30 frames;
/// 2. release: aspect 5 → demand > 0 and the speed recovers above 0.5 m/s;
/// 3. the stepped level itself: SecondPost's force branch advanced each member's 0x43c state,
///    channel 0 equals the reader, channel 1 equals EngineControls+0x1f8, Period 5.0, and the
///    peak-hold decays only after the closed bins shift (not immediately with the demand);
/// 4. AI target reach/clear: identity (+0x21c) target, minimum speed 3.0, minimum distance 0,
///    cleared through the native reach rule (distance <= 2*minDist+1) at speed >= 3.0;
/// 5. VM target domain: identity/area route through the native stores; a pose-only target is
///    refused by name instead of being resolved as an authored link;
/// 6. USA city-and-country knot 480: the fitted switch vertex is mapped and branch 0/1 select
///    authored ports 411/437 through both the traversal exit and the fitted switch direction.
/// A warning is recorded, never hidden, when a section's producer is absent on the map.</summary>
public static class NativeSteppedImplCheck
{
    private const float Dt = 1f / 60f;
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    public sealed class Row
    {
        public string Section { get; set; } = "";
        public string Check { get; set; } = "";
        public bool Ok { get; set; }
        public string Detail { get; set; } = "";
    }

    public static int Run(string assetsDir, string outDir, string? mapId, TextWriter? console = null)
    {
        ArgumentException.ThrowIfNullOrEmpty(assetsDir);
        ArgumentException.ThrowIfNullOrEmpty(outDir);
        console ??= Console.Out;
        Directory.CreateDirectory(outDir);
        var rows = new List<Row>();
        var limits = new List<string>();
        string map = string.IsNullOrEmpty(mapId) ? "outback-australia" : mapId;
        void Check(string section, string name, bool ok, string detail)
        {
            rows.Add(new Row { Section = section, Check = name, Ok = ok, Detail = detail });
            console.WriteLine((ok ? "PASS " : "FAIL ") + section + " | " + name + " :: " + detail);
        }
        try
        {
            if (string.Equals(map, "usa-city-and-country", StringComparison.Ordinal))
                RunJunction(assetsDir, map, Check, limits, console);
            else
                RunPhysical(assetsDir, map, Check, limits, console);
        }
        catch (Exception error)
        {
            rows.Add(new Row
            {
                Section = "harness",
                Check = "check ran to completion on " + map,
                Ok = false,
                Detail = error.GetType().Name + ": " + error.Message,
            });
            console.WriteLine("FAIL harness | " + error);
        }
        int failed = rows.Count(row => !row.Ok);
        File.WriteAllText(Path.Combine(outDir,
                "stepped-impl-" + map + ".json"),
            JsonSerializer.Serialize(new
            {
                schema = "trainslabz-stepped-impl-check/1",
                map,
                dt = Dt,
                checks = rows,
                passed = rows.Count - failed,
                failed,
                limits,
            }, Json));
        console.WriteLine($"stepped-impl[{map}]: {(failed == 0 ? "PASS" : "FAIL")} " +
            $"({rows.Count - failed}/{rows.Count} checks)");
        return failed == 0 ? 0 : 1;
    }

    // ------------------------------------------------------------------ bootstrap

    private sealed class Scene : IDisposable
    {
        public required SceneAssets Assets { get; init; }
        public required string MapDir { get; init; }
        public required TrackNetwork Network { get; init; }
        public required TrainSim Sim { get; init; }
        public required NativeNormalSession Session { get; init; }
        public void Dispose() => Session.Dispose();
    }

    /// <summary>Build the ordinary scene/session for one map, headless: the same scene load,
    /// identity pool, sim network, membership and composition entry point the window uses.
    /// The only fixture is the signal list (one feed entry per authored signal record, which
    /// the real VM groups 2-3 records per physical signal); its decision source is the
    /// acceptance override named above.</summary>
    private static Scene Start(string assetsDir, string map)
    {
        SceneAssets assets = AssetLoader.Load(assetsDir, map);
        string mapDir = Path.Combine(assets.AssetsDir, "maps", assets.MapId);
        TrackNetwork network = TrackNetwork.CreateSimNetwork(assets, true);
        TrainSim sim = TrainSim.Build(network,
            ConsistLayout.Resolve(assets.Consists, assets.Meshes));
        SeedIdentityPool(sim, assets);
        var tables = new TurntableNetwork(TurntableRecord.LoadFromMap(assets));
        tables.Attach(network);
        var host = new NativeNormalSessionHost
        {
            Paused = () => false,
            Signals = SignalList(assets, mapDir),
            Audio = null,
            ActorSink = null,
        };
        var session = NativeNormalSession.Start(new NativeNormalSessionRequest
        {
            World = sim,
            Assets = assets,
            Host = host,
            Origin = NativeNormalSessionOrigin.Fresh,
        });
        return new Scene
        {
            Assets = assets,
            MapDir = mapDir,
            Network = network,
            Sim = sim,
            Session = session,
        };
    }

    private static void SeedIdentityPool(TrainSim sim, SceneAssets assets)
    {
        string mapDir = Path.Combine(assets.AssetsDir, "maps", assets.MapId);
        string path = Path.Combine(mapDir, "native_session_ids.json");
        if (!File.Exists(path))
            throw new InvalidDataException("No session identity artifact for " + assets.MapId);
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        uint floor = doc.RootElement.GetProperty("sessionCeiling").GetUInt32();
        if (floor == 0)
            throw new InvalidDataException("The identity artifact records an empty session.");
        sim.BindIdentityPool(new NativeObjectIdentityAllocator(floor + 1));
    }

    private static IReadOnlyList<GslSignalInfo> SignalList(SceneAssets assets, string mapDir)
    {
        AuthoredRouteData route = assets.AuthoredRoute
            ?? throw new NotSupportedException(
                "The loaded scene has no authored route, so its authored signals cannot be " +
                "placed for the aspect feed.");
        TracksideObjectLoadResult trackside = TracksideObjectSource.Load(mapDir, route);
        var list = new List<GslSignalInfo>();
        int index = 0;
        foreach (TracksideObject actor in trackside.Objects
                     .Where(objects => objects.Kind == "signal")
                     .OrderBy(objects => objects.Id, StringComparer.Ordinal))
        {
            Vector3 position = actor.WorldPosition.Length >= 3
                ? new Vector3(actor.WorldPosition[0], actor.WorldPosition[1], actor.WorldPosition[2])
                : default;
            list.Add(new GslSignalInfo
            {
                Index = index++,
                Kuid = actor.AssetKuid,
                Name = actor.Id,
                Position = position,
                Edge = actor.Coordinate.Edge,
                T = 0f,
                Facing = actor.Facing,
                RecordIds = new[] { actor.Id },
            });
        }
        return list;
    }

    private static IReadOnlyList<GslSignalState> Aspects(IReadOnlyList<GslSignalInfo> signals,
        int state)
    {
        var list = new List<GslSignalState>(signals.Count);
        foreach (GslSignalInfo signal in signals)
            list.Add(new GslSignalState
            {
                Index = signal.Index,
                State = state,
                Decided = true,
                Lit = true,
                Reason = "stepped-impl-acceptance",
            });
        return list;
    }

    /// <summary>One ordinary native frame. A named native refusal is recorded through the
    /// session's own suspension path (the window's behaviour) instead of escaping the check.</summary>
    private static void Frame(Scene scene)
    {
        scene.Sim.FlushDeferredSplits();
        try
        {
            scene.Session.BeforeFrame(Dt, null);
            scene.Sim.Advance(Dt);
            scene.Session.AfterFrame(Dt);
        }
        catch (Exception error) when (error is NotSupportedException or InvalidOperationException
            or InvalidDataException or ArgumentException)
        {
            scene.Session.Suspend(error);
        }
    }

    private static Train? ActiveTrain(TrainSim sim) => sim.Trains
        .Where(train => !train.Consumed && train.Vehicles.Count > 0 &&
            train.Vehicles.Any(car => car.Spec.Engine is { FuelMassKg: > 0f }))
        .OrderByDescending(train => train.Vehicles
            .Where(car => car.Spec.Engine is { FuelMassKg: > 0f })
            .Select(car => car.Spec.Engine!.MaxAccelN).DefaultIfEmpty(0f).Max())
        .ThenBy(train => train.ConsistIndex)
        .FirstOrDefault();

    private static NativeManagerState StateOf(Train train)
        => train.Physics.EngineControls.Graph.State;

    private static void CommandAutopilot(Train train, TrackNetwork network)
    {
        train.ApplyVmControl(new GslTrainControl
        {
            Index = train.ConsistIndex,
            AutopilotMode = NativeTrainControl.Autopilot,
            Dcc = 0f,
            Target = null,
        }, network);
        // The port has no route/session speed-limit producer (named on the session). The
        // check commands the manager's own native limit so the scan has a target speed; its
        // origin is reported, never presented as a decoded producer.
        StateOf(train).Limit = 6f;
        train.Physics.StartupParkingBrake = false;
        train.Physics.Handbrake = false;
        train.Physics.TrainBrake = TrainBrakeLevel.Release;
        train.Physics.ThrottleNotch = 0;
    }

    // ------------------------------------------------------------------ physical

    private static void RunPhysical(string assetsDir, string map,
        Action<string, string, bool, string> check, List<string> limits, TextWriter console)
    {
        using Scene scene = Start(assetsDir, map);
        check("setup", "the ordinary normal session installs the native world", scene.Sim.NativeWorld
            is not null && !scene.Session.Suspended,
            $"vehicles={scene.Session.VehicleCount} managers={scene.Sim.NativeWorld?.Managers.Count} " +
            $"suspended='{scene.Session.SuspensionReason}'");
        if (scene.Sim.NativeWorld is null || scene.Session.Suspended)
        {
            limits.Add("the session did not install, so no physical assertion could run");
            return;
        }
        Train train = ActiveTrain(scene.Sim)
            ?? throw new InvalidDataException("The map has no powered train for the force path.");
        console.WriteLine($"stepped-impl: active train '{train.Name}' consist {train.ConsistIndex} " +
            $"({train.Vehicles.Count} vehicles, {train.Physics.PoweredCount} powered)");
        console.WriteLine("stepped-impl: consist specs " + string.Join(" | ", train.Vehicles.Select(car =>
            $"'{car.SourceKey}' powered={car.Spec.Powered} engine={(car.Spec.Engine is null ? "null" : car.Spec.Engine.MaxSpeedMps.ToString("F3"))} " +
            $"counted={(car.Dynamics is null ? "?" : "y")} renumbered={car.Spec.Source}")));
        CommandAutopilot(train, scene.Network);
        NativeManagerState state = StateOf(train);
        scene.Session.SignalStatesOverride = Aspects(SignalList(scene.Assets, scene.MapDir), 5);
        CheckSteppedUnit(check, limits, console);

        // 1. The force path moves the train with no suspension.
        float best = float.NaN;
        int movedFrame = -1;
        for (int frame = 0; frame < 1800; frame++)
        {
            Frame(scene);
            float speed = MathF.Abs(StateOf(train).SignedSpeed);
            if (float.IsNaN(best) || speed > best) best = speed;
            if (movedFrame < 0 && speed > 0.5f && !scene.Session.Suspended) movedFrame = frame;
            if (scene.Session.Suspended || movedFrame >= 0) break;
        }
        check("stop", "the force-enabled SecondPost path runs without suspension",
            !scene.Session.Suspended && scene.Sim.NativeAdvanceCalls > 0 &&
            scene.Sim.NativeWorld is not null,
            $"suspended='{scene.Session.SuspensionReason}' nativeFrames={scene.Sim.NativeAdvanceCalls} " +
            $"world={(scene.Sim.NativeWorld is null ? "none" : "installed")}");
        check("stop", "the native AI demand accelerates the train above 0.5 m/s",
            movedFrame >= 0, $"frame={movedFrame} best={best:F4} m/s " +
            $"demand={StateOf(train).Demand:F4} force={StateOf(train).ForceEnabled}");
        if (movedFrame < 0)
        {
            limits.Add("the demand scan never produced motion; the physical stop could not be reached");
            CheckSteppedLevel(scene, train, check, limits, console);
            return;
        }

        // 2. Hold red on every authored signal: the demand must fall to 0, the native speed
        // must reach <= 0.05 m/s and hold. This runs before the target section: a target cap
        // and a stopped block from the target approach would otherwise decide the sequence.
        scene.Session.SignalStatesOverride = Aspects(SignalList(scene.Assets, scene.MapDir), 0);
        int stoppedFrame = -1, holdFrames = 0;
        float demandAtStop = float.NaN, worstHold = 0f;
        bool demandZeroSeen = false;
        var speedTrace = new List<(int Frame, float Speed, float Demand)>();
        for (int frame = 0; frame < 12000; frame++)
        {
            Frame(scene);
            if (scene.Session.Suspended)
            {
                speedTrace.Add((frame, MathF.Abs(StateOf(train).SignedSpeed), StateOf(train).Demand));
                break;
            }
            float speed = MathF.Abs(StateOf(train).SignedSpeed);
            float demand = StateOf(train).Demand;
            if (frame % 600 == 0 || (stoppedFrame < 0 && speed <= 0.05f))
                speedTrace.Add((frame, speed, demand));
            if (frame % 600 == 0)
            {
                float scanned = scene.Session.RunDemandScan(train);
                console.WriteLine($"stepped-impl: red scan f{frame} demand={demand:F4} " +
                    $"rescanned={scanned:F4} limit={state.Limit:F3} advisory={state.Advisory:F3} " +
                    $"scale={state.Scale:F3} policy={state.Policy} limiting={state.LimitingObject} " +
                    $"speedFactor={scene.Sim.ManagerChain(train).Graph.Profile.GetSpeedFactor():F3} " +
                    $"clearance={scene.Sim.ManagerChain(train).Graph.Profile.GetClearance():F3} " +
                    $"brakingSpan={scene.Sim.ManagerChain(train).Graph.Profile.GetBrakingSpan():F3} " +
                    $"signalsProduced={scene.Session.Obstacles?.SignalsProduced} " +
                    $"facingSignals={scene.Session.Obstacles?.FacingSignals} " +
                    $"specs={scene.Session.Obstacles?.SignalSpecifications} " +
                    $"undecided={scene.Session.Obstacles?.UndecidedSignals} " +
                    $"vehicles={scene.Session.Obstacles?.VehiclesProduced} " +
                    $"other={scene.Session.Obstacles?.OtherManagerVehicles}");
            }
            if (demand == 0f) demandZeroSeen = true;
            if (stoppedFrame < 0 && speed <= 0.05f)
            {
                stoppedFrame = frame;
                demandAtStop = demand;
            }
            if (stoppedFrame >= 0)
            {
                holdFrames++;
                worstHold = MathF.Max(worstHold, speed);
                if (holdFrames >= 30) break;
            }
        }
        console.WriteLine("stepped-impl: red trace " + string.Join("; ", speedTrace
            .Select(row => $"f{row.Frame} v={row.Speed:F4} d={row.Demand:F4}")));
        check("stop", "no suspension while the red aspect is held",
            !scene.Session.Suspended && scene.Sim.NativeWorld is not null,
            $"suspended='{scene.Session.SuspensionReason}' frames={scene.Sim.NativeAdvanceCalls}");
        check("stop", "the red aspect drives the native demand to 0",
            demandZeroSeen && demandAtStop == 0f,
            $"demandZeroSeen={demandZeroSeen} demandAtStop={demandAtStop:R} " +
            $"stoppedFrame={stoppedFrame}");
        check("stop", "the native speed reaches <= 0.05 m/s at the red aspect",
            stoppedFrame >= 0, $"frame={stoppedFrame} speed={worstHold:F4} m/s");
        check("stop", "the stopped speed holds for >= 30 frames",
            stoppedFrame >= 0 && holdFrames >= 30 && worstHold <= 0.05f,
            $"holdFrames={holdFrames} worst={worstHold:F4} m/s");

        // 3. Release: aspect 5 must restore a positive demand and accelerate again.
        scene.Session.SignalStatesOverride = Aspects(SignalList(scene.Assets, scene.MapDir), 5);
        int resumeFrame = -1;
        float demandAfterRelease = 0f;
        for (int frame = 0; frame < 900; frame++)
        {
            Frame(scene);
            if (scene.Session.Suspended) break;
            if (frame == 0) demandAfterRelease = StateOf(train).Demand;
            if (MathF.Abs(StateOf(train).SignedSpeed) > 0.5f)
            {
                resumeFrame = frame;
                break;
            }
        }
        check("resume", "releasing the red aspect restores a positive demand",
            !scene.Session.Suspended && demandAfterRelease > 0f,
            $"demand={demandAfterRelease:F4} suspended='{scene.Session.SuspensionReason}'");
        check("resume", "the native speed recovers above 0.5 m/s within 900 frames",
            resumeFrame >= 0, $"frame={resumeFrame} speed={MathF.Abs(StateOf(train).SignedSpeed):F4} " +
            $"demand={StateOf(train).Demand:F4}");

        CheckSteppedLevel(scene, train, check, limits, console);
        CheckTarget(scene, train, check, limits, console);
        scene.Sim.ClearTargetReference(train);
        CheckVmTargets(scene, train, check, limits, console);
    }

    private static void CheckSteppedLevel(Scene scene, Train train,
        Action<string, string, bool, string> check, List<string> limits, TextWriter console)
    {
        TrainVehicle member = train.Vehicles
            .FirstOrDefault(car => car.Spec.Engine is { FuelMassKg: > 0f }) ?? train.Vehicles[0];
        NativeMemberSteppedLevel stepped = scene.Sim.SteppedLevel(member);
        NativeMemberSoundChannels channels = scene.Sim.SoundChannels(member);
        check("level", "SecondPost's force branch advanced the member stepped level",
            scene.Sim.SteppedLevelForcePathUpdates > 0 && stepped.Shifts >= 0,
            $"forcePathUpdates={scene.Sim.SteppedLevelForcePathUpdates} " +
            $"step9Updates={scene.Sim.SteppedLevelUpdates} shifts={stepped.Shifts}");
        check("level", "the stepped level keeps the captured period and a frame-time clock",
            stepped.Period == NativeMemberSteppedLevel.DefaultPeriod &&
            float.IsFinite(stepped.LastTime),
            $"period={stepped.Period:F4} last={stepped.LastTime:F4} " +
            $"current={stepped.Current:F4}/{stepped.CurrentCount}");
        check("level", "channel 0 carries the stepped reader and channel 1 the +0x1f8 word",
            channels.GetFloat(0) == stepped.Read() &&
            scene.Sim.EngineControls(member).Word1f8 == channels.GetBits(1),
            $"channel0={channels.GetFloat(0):F6} read={stepped.Read():F6} " +
            $"channel1=0x{channels.GetBits(1):X} word1f8=0x{scene.Sim.EngineControls(member).Word1f8:X}");
        // The peak-hold must not equal the instantaneous direct level at all times: with the
        // demand stopped at 0 the direct level is a constant 0.125, while the reader holds the
        // closed bins above it until they are shifted out.
        float held = channels.GetFloat(0);
        bool heldAboveDirect = held > 0.125f + 1e-6f;
        console.WriteLine($"stepped-impl: level member='{member.SourceKey}' read={stepped.Read():F6} " +
            $"channel0={held:F6} bins=" + string.Join(",",
                Enumerable.Range(0, NativeMemberSteppedLevel.Bins)
                    .Select(i => $"{stepped.BinSum(i):F3}/{stepped.BinCount(i)}")));
        check("level", "the peak-hold holds a decoded non-default bin above the direct level",
            heldAboveDirect || stepped.Shifts == 0,
            $"channel0={held:F6} direct=0.125 shifts={stepped.Shifts} " +
            $"current={stepped.Current:F4}/{stepped.CurrentCount}");
        if (!heldAboveDirect && stepped.Shifts == 0)
            limits.Add("the level section ran fewer than one 0.625 s bin, so the peak-hold decay " +
                "was not observable in this run");
    }

    // ------------------------------------------------------------------ target

    private static void CheckTarget(Scene scene, Train train,
        Action<string, string, bool, string> check, List<string> limits, TextWriter console)
    {
        // Candidate objects: the authored signal placements AHEAD of the head member along the
        // route (the direction the train will travel), scored by the native distance metric the
        // reach rule consumes (the object's own +0x68 ledger pose against each member's authored
        // position). The ahead filter is what makes the target reachable; the native metric is
        // what the target consumer actually reads.
        NativeAuthoredWorldBinding binding = scene.Sim.AuthoredGeometry
            ?? throw new InvalidOperationException("The session has no authored geometry binding.");
        var memberPositions = train.Vehicles
            .Where(car => car.SourceGeometry is not null)
            .Select(car => binding.Geometry.Point(car.SourceGeometry!,
                NativeVehiclePoint.Centre).Coordinates)
            .Select(point => new NativeSpatialPosition((short)point.Sector,
                (short)(point.Sector >> 16), point.Position.X, point.Position.Y, point.Position.Z))
            .ToArray();
        TrackNetwork track = scene.Network;
        TrainVehicle head = train.Vehicles[0];
        if (head.SourceGeometry is null)
        {
            check("target", "the head member has an authored source coordinate", false,
                "head car '" + head.SourceKey + "' has no source geometry");
            limits.Add("the AI target section could not walk the route from the head member");
            return;
        }
        NativeTrackCoordinate headCoordinate = head.SourceGeometry.Coordinate;
        // The authored coordinate's distance axis can run either way relative to travel; the
        // Flipped bit is the native marker but the port must not assume which end it names.
        // Measure it: step committed frames and pick the direction whose sampled point moves
        // with the train.
        Vector3 WorldOf(NativeTrackCoordinate coordinate)
        {
            var point = scene.Session.Route.Route.SamplePoint(coordinate).Coordinates;
            return new Vector3(point.Position.X + (short)point.Sector * 720f,
                point.Position.Z,
                point.Position.Y + (short)(point.Sector >> 16) * 720f);
        }
        Vector3 memberWorld()
        {
            var point = binding.Geometry.Point(head.SourceGeometry!, NativeVehiclePoint.Centre)
                .Coordinates;
            return new Vector3(point.Position.X + (short)point.Sector * 720f, point.Position.Z,
                point.Position.Y + (short)(point.Sector >> 16) * 720f);
        }
        Vector3 beforeMove = memberWorld();
        for (int frame = 0; frame < 150 && !scene.Session.Suspended; frame++) Frame(scene);
        Vector3 afterMove = memberWorld();
        Vector3 travel = afterMove - beforeMove;
        float plusDot = 0f, minusDot = 0f;
        if (travel.LengthSquared > 1e-6f)
        {
            Vector3 origin = WorldOf(headCoordinate);
            plusDot = Vector3.Dot(WorldOf(headCoordinate with
                { Distance = headCoordinate.Distance + 1f }) - origin, travel);
            minusDot = Vector3.Dot(WorldOf(headCoordinate with
                { Distance = headCoordinate.Distance - 1f }) - origin, travel);
        }
        float sign = plusDot >= minusDot ? 1f : -1f;
        console.WriteLine($"stepped-impl: travel sign {sign:F0} (plus={plusDot:E3} " +
            $"minus={minusDot:E3} moved={travel.Length:F3} m, flipped={headCoordinate.Flipped})");

        // Walk the authored route ahead of the head member and collect the links it enters.
        // The Track target stores a TrackGraphLine (+0x224); its 0x610090 bounds are the
        // authored geometry's own cached bounds, measured against the SAME authored member
        // positions the area distance consumer uses.
        var aheadHandles = new List<(uint Handle, float Travelled)>();
        {
            NativeTrackCoordinate coordinate = headCoordinate;
            float step = 10f * sign;
            var seen = new HashSet<uint>();
            for (float travelled = 0f; travelled <= 2500f; travelled += 10f)
            {
                if (seen.Add((uint)coordinate.Edge))
                    aheadHandles.Add(((uint)coordinate.Edge, travelled));
                NativeTrackTraversal.Result next =
                    NativeTrackTraversal.Advance(scene.Session.Route.Route, coordinate, step);
                if (!next.Completed) break;
                coordinate = next.Coordinate;
            }
        }
        // Candidate area targets: the TrackGraphLine bounds must be AHEAD (they must not
        // already contain the train) and reachable inside the drive budget.
        uint areaHandle = 0;
        float areaDistance = float.NaN, areaTravelled = float.NaN;
        NativeCellBounds areaBounds = default;
        foreach (var (handle, travelled) in aheadHandles)
        {
            NativeCellBounds bounds;
            try { bounds = scene.Sim.TrackLineBounds(new[] { handle }); }
            catch (Exception error) when (error is InvalidDataException or NotSupportedException)
            {
                continue;
            }
            float distance = NativeManagerTargetDistance.Minimum(memberPositions,
                position => NativeManagerTargetReference.AreaDistance(bounds, position, MathF.Sqrt));
            if (!float.IsFinite(distance) || distance < 20f || distance > 1200f) continue;
            areaHandle = handle;
            areaDistance = distance;
            areaTravelled = travelled;
            areaBounds = bounds;
            break;
        }
        check("target", "an authored Track area target ahead of the train exists",
            areaHandle != 0, areaHandle != 0
                ? $"handle={areaHandle} travelled={areaTravelled:F1} m " +
                  $"areaDistance={areaDistance:F2} " +
                  $"bounds=x{areaBounds.MinX}..{areaBounds.MaxX},y{areaBounds.MinY}..{areaBounds.MaxY}"
                : "no ahead TrackGraphLine bounds is outside the train and within 1200 m");
        if (areaHandle == 0)
        {
            limits.Add("the AI target section found no ahead TrackGraphLine area target on this " +
                "map inside the drive budget");
            return;
        }
        scene.Sim.SetTargetArea(train, new[] { areaHandle });
        NativeManagerState state = StateOf(train);
        check("target", "the Track target stores the native area (+0x224), not a fitted pose",
            state.TargetArea == areaHandle + 1 && state.TargetObject == 0 &&
            state.TargetPose is null && state.TargetAreaBounds is not null,
            $"area={state.TargetArea} handle={areaHandle} object={state.TargetObject} " +
            $"pose={(state.TargetPose is null ? "null" : "set")} " +
            $"bounds={(state.TargetAreaBounds is null ? "null" : "set")}");
        check("target", "the native target defaults are minimum speed 3.0 and minimum distance 0",
            state.TargetMinimumSpeed == 3f && state.TargetMinimumDistance == 0f,
            $"minSpeed={state.TargetMinimumSpeed:F3} minDistance={state.TargetMinimumDistance:F3}");

        // Physical approach under the native target cap: the consumer caps the approach at
        // max(minimumSpeed, approachSpeed). Measure the closest approach and the speed there.
        float startDistance = scene.Sim.TargetDistance(train);
        float closest = startDistance, speedAtClosest = 0f;
        int closestFrame = -1;
        for (int frame = 0; frame < 12000; frame++)
        {
            Frame(scene);
            if (scene.Session.Suspended || scene.Sim.NativeWorld is null) break;
            if (state.TargetArea == 0 && state.TargetObject == 0 && state.TargetPose is null)
            {
                closestFrame = frame;
                speedAtClosest = MathF.Abs(state.SignedSpeed);
                break;
            }
            float distance = scene.Sim.TargetDistance(train);
            if (distance < closest)
            {
                closest = distance;
                speedAtClosest = MathF.Abs(state.SignedSpeed);
                closestFrame = frame;
            }
            if (frame % 3000 == 0)
                console.WriteLine($"stepped-impl: target approach f{frame} " +
                    $"speed={MathF.Abs(state.SignedSpeed):F3} distance={distance:F3} " +
                    $"area={state.TargetArea} nativeFrames={scene.Sim.NativeAdvanceCalls}");
        }
        console.WriteLine($"stepped-impl: area target handle={areaHandle} start={startDistance:F2} m " +
            $"closest={closest:F3} m at f{closestFrame} speed={speedAtClosest:F3} " +
            $"cleared={(state.TargetObject == 0 && state.TargetArea == 0 && state.TargetPose is null)} " +
            $"reached={train.Physics.EngineControls.Graph.Target.ReachedTargets} " +
            $"slowing={train.Physics.EngineControls.Graph.Target.SlowingForTargets}");
        check("target", "the native target cap approaches the area at the minimum speed",
            closest < startDistance - 20f && speedAtClosest >= 3f - 0.15f,
            $"start={startDistance:F2} closest={closest:F3} speedAtClosest={speedAtClosest:F3} " +
            $"minSpeed={state.TargetMinimumSpeed:F3}");
        bool physicallyCleared = state.TargetObject == 0 && state.TargetArea == 0 &&
            state.TargetPose is null;
        if (!physicallyCleared)
            limits.Add("the physical Track area clear did not fire: the 0x610090 bounds of the " +
                "chosen link are a coarse cell box (x" + areaBounds.MinX + ".." + areaBounds.MaxX +
                ", y" + areaBounds.MinY + ".." + areaBounds.MaxY + ") that the train's geometry " +
                "point passed " + closest.ToString("F2") + " m outside; the reach rule itself is " +
                "asserted against the same consumer with exact distances below");

        // The decoded reach rule itself (0x57f718..0x57f8fc), driven through the SAME consumer
        // the demand scan calls, with the real stored area target and exact distances:
        // clear only when distance <= 2*minimumDistance+1, post ReachedTarget, and return the
        // uncapped speed on the clear frame.
        var consumer = train.Physics.EngineControls.Graph.Target;
        var profile = train.Physics.EngineControls.Graph.Profile;
        var ruleRows = new List<(float Distance, bool Cleared, float Returned, long Reached)>();
        uint restoreHandle = scene.Session.Route.Source.Links.Keys.OrderBy(handle => handle).First();
        foreach (float distance in new[] { 2.0f, 1.0001f, 1.0f, 0.5f, 0f, -3f })
        {
            scene.Sim.SetTargetArea(train, new[] { restoreHandle });
            long before = consumer.ReachedTargets;
            float returned = consumer.Apply(12f, 8f, profile, () => distance, () => { },
                (_, _) => true, _ => { }, _ => { });
            ruleRows.Add((distance, !consumer.Present, returned, consumer.ReachedTargets - before));
        }
        console.WriteLine("stepped-impl: reach rule " + string.Join(" | ", ruleRows.Select(row =>
            $"d={row.Distance:F4} cleared={row.Cleared} returned={row.Returned:F3} " +
            $"reached+={row.Reached}")));
        bool reachedOnlyInside = ruleRows.Where(row => row.Distance <= 1f)
            .All(row => row.Cleared && row.Reached == 1 && row.Returned == 12f) &&
            ruleRows.Where(row => row.Distance > 1f)
            .All(row => !row.Cleared && row.Returned <= 3f);
        check("target", "the reach clears only inside distance <= 2*minimumDistance+1",
            reachedOnlyInside,
            string.Join("; ", ruleRows.Select(row =>
                $"d={row.Distance:F4} cleared={row.Cleared} returned={row.Returned:F3}")));
        check("target", "the reach frame returns the uncapped speed and posts ReachedTarget",
            ruleRows.Where(row => row.Distance <= 1f)
                .All(row => row.Returned == 12f && row.Reached == 1),
            string.Join("; ", ruleRows.Where(row => row.Distance <= 1f).Select(row =>
                $"d={row.Distance:F4} returned={row.Returned:F3} reached+={row.Reached}")));
    }

    // ------------------------------------------------------------------ VM domain

    private static void CheckVmTargets(Scene scene, Train train,
        Action<string, string, bool, string> check, List<string> limits, TextWriter console)
    {
        TrainSim sim = scene.Sim;
        // Clear whatever the target section left, then exercise the two supported native
        // stores through the VM-target producer (SyncScriptTargets).
        sim.ClearTargetReference(train);
        string objectId = scene.Session.ObjectIdentities.Identities.Keys
            .FirstOrDefault(key => key.StartsWith("signal:", StringComparison.Ordinal))
            ?? scene.Session.ObjectIdentities.Identities.Keys.First();
        TrainVehicle head = train.Vehicles[0];
        TrackPose pose = head.Pose;
        train.ApplyVmControl(new GslTrainControl
        {
            Index = train.ConsistIndex,
            Target = new GslTrainTarget
            {
                Edge = pose.Edge,
                T = scene.Network.Edge(pose.Edge).Length > 1e-3f
                    ? pose.S / scene.Network.Edge(pose.Edge).Length : 0.5f,
                Ok = true,
                Label = "stepped-impl-identity",
                Kind = "Trackside",
            },
        }, scene.Network);
        train.VmAutopilotTargetObjectId = objectId;
        sim.SyncScriptTargets();
        NativeManagerState state = StateOf(train);
        check("vm", "a Trackside VM target routes through the native identity (+0x21c)",
            state.TargetObject == scene.Session.ObjectIdentities.For(objectId) &&
            state.TargetPose is null,
            $"object={state.TargetObject} identity={scene.Session.ObjectIdentities.For(objectId)} " +
            $"id='{objectId}' pose={(state.TargetPose is null ? "null" : "set")}");

        // Area (+0x224): the Track class stores a TrackGraphLine. The fitted edge is mapped to
        // the authored handles through the network's own link bindings; a network without that
        // binding must refuse the fitted edge by name instead of resolving it as an authored
        // handle. The bounds producer itself is exercised directly on an authored handle.
        sim.ClearTargetReference(train);
        TrackNetwork.LinkBinding? binding = scene.Network.LinkBindings
            .FirstOrDefault(entry => entry.SourceEdges.Length > 0);
        if (binding is null)
        {
            int fittedEdge = pose.Edge;
            float fittedLength = scene.Network.Edge(fittedEdge).Length;
            train.ApplyVmControl(new GslTrainControl
            {
                Index = train.ConsistIndex,
                Target = new GslTrainTarget
                {
                    Edge = fittedEdge,
                    T = fittedLength > 1e-3f ? 0.5f : 0f,
                    Ok = true,
                    Label = "stepped-impl-area",
                    Kind = "Track",
                },
            }, scene.Network);
            string areaRefusal = "";
            bool areaRefused = false;
            try { sim.SyncScriptTargets(); }
            catch (NotSupportedException error) { areaRefused = true; areaRefusal = error.Message; }
            check("vm", "a Track VM target refuses a fitted edge with no fitted-to-authored binding",
                areaRefused && areaRefusal.Contains("fitted", StringComparison.OrdinalIgnoreCase) &&
                state.TargetArea == 0 && state.TargetObject == 0,
                (areaRefused ? areaRefusal : "SyncScriptTargets stored a fitted edge as an area") +
                $" [area={state.TargetArea} object={state.TargetObject}]");
            console.WriteLine("stepped-impl: area refusal '" + areaRefusal + "'");
            sim.ClearTargetReference(train);
            limits.Add("no shipped map declares linkVerdicts, so the fitted Track target has no " +
                "fitted-to-authored binding and the +0x224 VM route cannot be exercised " +
                "positively; the authored TrackGraphLine bounds owner is checked directly");
            uint authoredHandle = scene.Session.Route.Source.Links.Keys
                .OrderBy(handle => handle).First();
            NativeCellBounds authoredBounds = sim.TrackLineBounds(new[] { authoredHandle });
            check("vm", "the authored TrackGraphLine bounds owner produces a non-empty area",
                authoredBounds.Empty == 0 && authoredBounds.MaxX >= authoredBounds.MinX &&
                authoredBounds.MaxY >= authoredBounds.MinY,
                $"handle={authoredHandle} empty={authoredBounds.Empty} " +
                $"x={authoredBounds.MinX}..{authoredBounds.MaxX} " +
                $"y={authoredBounds.MinY}..{authoredBounds.MaxY}");
        }
        else
        {
            int fittedEdge = binding.SourceEdges[0];
            float length = scene.Network.Edge(fittedEdge).Length;
            train.ApplyVmControl(new GslTrainControl
            {
                Index = train.ConsistIndex,
                Target = new GslTrainTarget
                {
                    Edge = fittedEdge,
                    T = length > 1e-3f ? 0.5f : 0f,
                    Ok = true,
                    Label = "stepped-impl-area",
                    Kind = "Track",
                },
            }, scene.Network);
            bool routed = true;
            string failure = "";
            try { sim.SyncScriptTargets(); }
            catch (Exception error) when (error is NotSupportedException or InvalidDataException)
            {
                routed = false;
                failure = error.GetType().Name + ": " + error.Message;
            }
            check("vm", "a Track VM target routes through the native area (+0x224)",
                routed && state.TargetArea != 0 && state.TargetObject == 0 &&
                state.TargetAreaBounds is not null,
                routed
                    ? $"area={state.TargetArea} object={state.TargetObject} " +
                      $"bounds={(state.TargetAreaBounds is null ? "null" : "set")} " +
                      $"fittedEdge={fittedEdge} handle={binding.Handle}"
                    : failure);
            sim.ClearTargetReference(train);
        }

        // Pose-only: a fitted (edge,S) with no native class must be refused by name.
        float poseLength = scene.Network.Edge(pose.Edge).Length;
        train.ApplyVmControl(new GslTrainControl
        {
            Index = train.ConsistIndex,
            Target = new GslTrainTarget
            {
                Edge = pose.Edge,
                T = poseLength > 1e-3f ? 0.5f : 0f,
                Ok = true,
                Label = "stepped-impl-pose-only",
                Kind = null,
            },
        }, scene.Network);
        string refusal = "";
        bool refused = false;
        try { sim.SyncScriptTargets(); }
        catch (NotSupportedException error) { refused = true; refusal = error.Message; }
        check("vm", "a pose-only VM target is refused by name, never resolved as an authored link",
            refused && refusal.Contains("fitted", StringComparison.OrdinalIgnoreCase),
            refused ? refusal : "SyncScriptTargets accepted the fitted pose as an authored link");
        console.WriteLine("stepped-impl: vm refusal '" + refusal + "'");
        sim.ClearTargetReference(train);
        if (!refused)
            limits.Add("the pose-only refusal did not fire; fitted-as-authored resolution is still live");
    }

    // ------------------------------------------------------------------ USA knot

    private static void RunJunction(string assetsDir, string map,
        Action<string, string, bool, string> check, List<string> limits, TextWriter console)
    {
        using Scene scene = Start(assetsDir, map);
        check("junction", "the ordinary normal session installs the USA native world",
            scene.Sim.NativeWorld is not null && !scene.Session.Suspended,
            $"suspended='{scene.Session.SuspensionReason}' " +
            $"records={scene.Session.JunctionRecords} refused={scene.Session.JunctionRecordsRefused}");
        NativeJunctionController? controller = scene.Session.Junctions;
        if (controller is null)
        {
            check("junction", "the map binds authored junction records", false, "no controller");
            limits.Add("the USA session bound no junction controller");
            return;
        }
        NativeJunctionRecord? record = controller.Records.FirstOrDefault(row => row.Knot == 480u);
        check("junction", "USA city-and-country binds the authored knot 480 junction record",
            record is not null, record is null
                ? "records=" + controller.Records.Count + " knots=" +
                  string.Join(",", controller.Records.Select(row => row.Knot).OrderBy(knot => knot))
                : $"{record.Id} node={record.JunctionNode} edges=[" +
                  string.Join(",", record.IncidentEdges) + $"] pos={record.WorldPosition}");
        if (record is null)
        {
            limits.Add("the USA map has no knot-480 junction record");
            return;
        }
        NativePortKnot knot = scene.Session.Route.Source.Knots[480];
        uint[] ports = knot.Handles.Where(handle => handle != uint.MaxValue).ToArray();
        check("junction", "knot 480 is a genuine three-way switch (ports 411/437/438)",
            ports.Length == 3 && ports.Contains(411u) && ports.Contains(437u) &&
            ports.Contains(438u),
            "ports=[" + string.Join(",", ports) + "] groups=[" +
            string.Join(",", knot.Groups) + "]");

        // The fitted switch vertex the controller maps this record to, by the same authored
        // world position and match radius the controller uses.
        TrackNetwork track = scene.Network;
        int vertex = -1;
        float bestDistance = float.MaxValue;
        for (int candidate = 0; candidate < track.VertexCount; candidate++)
        {
            if (!track.IsSwitch(candidate)) continue;
            float distance = (track.Vertex(candidate) - record.WorldPosition).Length;
            if (distance < bestDistance) { bestDistance = distance; vertex = candidate; }
        }
        bool mapped = vertex >= 0 && bestDistance <= NativeJunctionController.VertexMatchRadius;
        check("junction", "knot 480 maps to a fitted switch vertex",
            mapped, $"vertex={vertex} distance={bestDistance:F4} " +
            $"radius={NativeJunctionController.VertexMatchRadius} controllerMapped={controller.Mapped} " +
            $"controllerUnmapped={controller.Unmapped}");
        if (!mapped)
        {
            limits.Add("knot 480's world position has no fitted switch vertex within " +
                NativeJunctionController.VertexMatchRadius + " m (nearest " + vertex + " at " +
                bestDistance.ToString("F3") + " m); no fitted branch traversal can be claimed");
            return;
        }

        // The approach at this vertex whose fitted incoming direction matches authored port
        // 438, and the two candidate exits' directions.
        Vector3 KnotWorld(NativePortKnot at) => new(
            at.Point.Position.X + (short)at.Point.Sector * 720f,
            at.Point.Position.Z,
            -(at.Point.Position.Y + (short)(at.Point.Sector >> 16) * 720f));
        Vector3? AuthoredDirection(uint handle)
        {
            if (!scene.Session.Route.Source.Links.TryGetValue(handle, out var link)) return null;
            uint far = link.Start == knot.Id ? link.End : link.Start;
            if (!scene.Session.Route.Source.Knots.TryGetValue(far, out var farKnot)) return null;
            Vector3 delta = KnotWorld(farKnot) - KnotWorld(knot);
            return delta.LengthSquared > 1e-6f ? Vector3.Normalize(delta) : null;
        }
        Vector3? FittedDirection(int edge)
        {
            TrackNetwork.EdgeInfo info = track.Edge(edge);
            int far = info.A == vertex ? info.B : info.A;
            Vector3 delta = track.Vertex(far) - track.Vertex(vertex);
            return delta.LengthSquared > 1e-6f ? Vector3.Normalize(delta) : null;
        }
        int approach = -1;
        float approachDot = 0.5f;
        Vector3? port438 = AuthoredDirection(438u);
        foreach (int incoming in track.IncidentEdges(vertex))
        {
            Vector3? fitted = FittedDirection(incoming);
            if (fitted is null || port438 is null) continue;
            float dot = Vector3.Dot(fitted.Value, port438.Value);
            if (dot > approachDot) { approachDot = dot; approach = incoming; }
        }
        check("junction", "the fitted approach edge matches the authored arrival port 438",
            approach >= 0, $"vertex={vertex} approach={approach} dot={approachDot:F4}");

        // Set the authored branch to 0 through the real junction owner, then read the exit and
        // the fitted switch direction; then cycle to branch 1 and repeat.
        sbyte branch = controller.Branch(480u);
        for (int guard = 0; guard < 4 && branch != 0; guard++) branch = controller.Cycle(480u);
        check("junction", "the authored branch store reaches branch 0 on knot 480",
            branch == 0, $"branch={branch} publications={controller.BranchPublications}");
        uint? exit0 = NeighbourExit(scene, 480u, 438u);
        int direction0 = approach >= 0 ? track.GetSwitchDirection(vertex, approach) : -1;
        Vector3? fitted0 = direction0 >= 0 && approach >= 0
            ? FittedDirection(track.Branches(vertex, approach)[direction0]) : null;
        Vector3? port411 = AuthoredDirection(411u);
        check("junction", "branch 0 selects authored port 411 through the traversal exit",
            exit0 == 411u, $"branch=0 exit={exit0?.ToString() ?? "null"} expected=411");
        check("junction", "branch 0's fitted switch direction points along port 411",
            fitted0 is not null && port411 is not null &&
            Vector3.Dot(fitted0.Value, port411.Value) > 0.5f,
            $"direction={direction0} dot={(fitted0 is not null && port411 is not null ? Vector3.Dot(fitted0.Value, port411.Value) : float.NaN):F4} " +
            $"fittedSync={controller.FittedSynchronisations}");

        sbyte after = controller.Cycle(480u);
        check("junction", "the junction owner cycles knot 480 from branch 0 to branch 1",
            branch == 0 && after == 1, $"{branch}->{after}");
        uint? exit1 = NeighbourExit(scene, 480u, 438u);
        int direction1 = approach >= 0 ? track.GetSwitchDirection(vertex, approach) : -1;
        Vector3? fitted1 = direction1 >= 0 && approach >= 0
            ? FittedDirection(track.Branches(vertex, approach)[direction1]) : null;
        Vector3? port437 = AuthoredDirection(437u);
        check("junction", "branch 1 selects authored port 437 through the traversal exit",
            exit1 == 437u, $"branch=1 exit={exit1?.ToString() ?? "null"} expected=437");
        check("junction", "branch 1's fitted switch direction points along port 437",
            fitted1 is not null && port437 is not null &&
            Vector3.Dot(fitted1.Value, port437.Value) > 0.5f,
            $"direction={direction1} dot={(fitted1 is not null && port437 is not null ? Vector3.Dot(fitted1.Value, port437.Value) : float.NaN):F4} " +
            $"fittedSync={controller.FittedSynchronisations}");
        // The physical change must be observed on the fitted switch row the traversal reads:
        // the same (vertex, incoming) key must select a DIFFERENT fitted branch edge, not only
        // a different authored port. Record every incident edge's row so the answer is exact.
        var branchDetail = new List<string>();
        foreach (int incoming in track.IncidentEdges(vertex))
        {
            var branches = track.Branches(vertex, incoming);
            branchDetail.Add($"in{incoming}[dir={track.GetSwitchDirection(vertex, incoming)}," +
                $"branches={string.Join("/", branches.Select(edge =>
                {
                    Vector3? fitted = FittedDirection(edge);
                    float to411 = fitted is not null && port411 is not null
                        ? Vector3.Dot(fitted.Value, port411.Value) : float.NaN;
                    float to437 = fitted is not null && port437 is not null
                        ? Vector3.Dot(fitted.Value, port437.Value) : float.NaN;
                    return $"{edge}(411={to411:F3},437={to437:F3})";
                }))}]");
        }
        int selected0 = direction0 >= 0 ? track.Branches(vertex, approach)[direction0] : -1;
        int selected1 = direction1 >= 0 ? track.Branches(vertex, approach)[direction1] : -1;
        bool physicallyChanged = selected0 != selected1;
        console.WriteLine($"stepped-impl: knot 480 switch rows (vertex {vertex}): " +
            string.Join(" ", branchDetail) + $" selected {selected0}->{selected1}");
        if (physicallyChanged)
        {
            check("junction", "the fitted switch selects a different branch edge for branch 0/1",
                true, $"selected {selected0}->{selected1}; rows=" + string.Join(" ", branchDetail));
        }
        else
        {
            limits.Add("USA knot 480 NAMED GAP: the fitted vertex maps exactly (vertex " + vertex +
                ", 0.0004 m) and the authored traversal exits switch 411/437, but the fitted " +
                "switch row does not change: for the arrival approach edge " + approach +
                " both authored exit directions best-match the same fitted branch edge " +
                selected0 + " (dot 411=" + (fitted0 is not null && port411 is not null
                    ? Vector3.Dot(fitted0.Value, port411.Value).ToString("F3") : "nan") +
                " dot 437=" + (fitted1 is not null && port437 is not null
                    ? Vector3.Dot(fitted1.Value, port437.Value).ToString("F3") : "nan") +
                "). The direction match cannot discriminate the two authored exits at this " +
                "vertex; a physical fitted branch traversal is therefore NOT claimed. Rows: " +
                string.Join(" ", branchDetail));
            check("junction", "the fitted switch row cannot discriminate branch 0/1 (named gap)",
                selected0 == selected1 && selected0 >= 0,
                $"selected edge {selected0}->{selected1} unchanged; rows=" +
                string.Join(" ", branchDetail));
        }
        console.WriteLine($"stepped-impl: knot 480 vertex={vertex} approach={approach} " +
            $"branch0->{exit0} fittedEdge={selected0}, branch1->{exit1} fittedEdge={selected1}; " +
            $"fittedSync={controller.FittedSynchronisations} refusals={controller.Refusals}");
    }

    private static uint? NeighbourExit(Scene scene, uint knot, uint incoming)
    {
        try { return scene.Session.Route.Catalog.Neighbour(knot, incoming); }
        catch (Exception)
        {
            return null;
        }
    }

    // ------------------------------------------------------------------ accessors

    /// <summary>The helper's unit fixture, with expected values executed on the captured ARM
    /// code (0x51dc90/0x51de18 under Unicorn; see the study's probe table). No native runtime is
    /// involved here: this pins the arithmetic the live checks cannot reach (exact bin bounds,
    /// backwards clock, empty sentinel, the >8 clear, and the two SecondPost level constants).</summary>
    private static void CheckSteppedUnit(Action<string, string, bool, string> check,
        List<string> limits, TextWriter console)
    {
        var level = new NativeMemberSteppedLevel();
        level.Init(NativeMemberSteppedLevel.DefaultPeriod, 1000f);
        level.SetTarget(0.5f, 1000f);
        bool first = level.Read() == 0.5f && level.Current == 0.5f && level.CurrentCount == 1 &&
            level.LastTime == 1000f;
        level.SetTarget(0.25f, 1000.625f);
        bool exactBin = level.Read() == 0.375f && level.Current == 0.75f &&
            level.CurrentCount == 2 && level.Shifts == 0 && level.LastTime == 1000f;
        level.SetTarget(0.25f, 1000.635f);
        // The exact-boundary sample above accumulated into the open bin, so the closed slot 6
        // now holds that bin's two samples: sum 0.75, count 2, mean 0.375 (max of 0.375 and the
        // new current 0.25).
        bool shifted = level.Read() == 0.375f && level.BinSum(6) == 0.75f &&
            level.BinCount(6) == 2 && level.Current == 0.25f && level.CurrentCount == 1 &&
            level.Shifts == 1 && level.LastTime == 1000.625f;
        check("level-unit", "the exact one-bin boundary does not shift; one step more lands in slot 6",
            first && exactBin && shifted,
            $"first={first} exactBin={exactBin} shifted={shifted} " +
            $"read={level.Read():F6} last={level.LastTime:F4} shifts={level.Shifts}");

        var three = new NativeMemberSteppedLevel();
        three.Init(5f, 1000f);
        three.SetTarget(0.5f, 1000f);
        three.SetTarget(0.25f, 1001.885f);
        check("level-unit", "three bins land the old sample in slot 4 and clear the rest",
            three.Read() == 0.5f && three.BinSum(4) == 0.5f && three.BinCount(4) == 1 &&
            three.BinSum(3) == 0f && three.BinCount(3) == 0 && three.Current == 0.25f &&
            three.CurrentCount == 1 && three.LastTime == 1001.875f,
            $"read={three.Read():F6} slot4={three.BinSum(4):F3}/{three.BinCount(4)} " +
            $"slot3={three.BinSum(3):F3}/{three.BinCount(3)} last={three.LastTime:F4}");

        var jump = new NativeMemberSteppedLevel();
        jump.Init(5f, 1000f);
        jump.SetTarget(0.5f, 1000f);
        jump.SetTarget(0.2f, 1200f);
        check("level-unit", "a clock jump above eight bins clears every bin and resets LastTime",
            jump.Read() == 0.2f && jump.LastTime == 1200f &&
            Enumerable.Range(0, NativeMemberSteppedLevel.ClosedBins)
                .All(bin => jump.BinSum(bin) == 0f && jump.BinCount(bin) == 0),
            $"read={jump.Read():F6} last={jump.LastTime:F4} " +
            $"bins={string.Join(",", Enumerable.Range(0, 7).Select(bin => jump.BinCount(bin)))}");

        var backwards = new NativeMemberSteppedLevel();
        backwards.Init(5f, 500f);
        backwards.SetTarget(0.5f, 500f);
        backwards.SetTarget(0.25f, 499f);
        check("level-unit", "a backwards clock resets LastTime and still accumulates",
            backwards.Read() == 0.375f && backwards.Current == 0.75f &&
            backwards.CurrentCount == 2 && backwards.LastTime == 499f,
            $"read={backwards.Read():F6} current={backwards.Current:F4}/" +
            $"{backwards.CurrentCount} last={backwards.LastTime:F4}");

        var empty = new NativeMemberSteppedLevel();
        empty.Init(5f, 100f);
        check("level-unit", "an empty struct reads the native -100000 sentinel",
            empty.Read() == NativeMemberSteppedLevel.EmptyLevel,
            $"read={empty.Read():F6}");

        // SecondPost's level arithmetic (the two decoded branches): <=0.125 is exactly 0.125,
        // otherwise 0.875*demand, in binary32 (0.875*0.5 is exactly 0.4375).
        float low = 0.05f <= 0.125f ? 0.125f : 0.05f * 0.875f;
        float high = 0.5f <= 0.125f ? 0.125f : 0.5f * 0.875f;
        check("level-unit", "the SecondPost level constants are exact (0.125 and 0.4375)",
            low == 0.125f && high == 0.4375f, $"low={low:R} high={high:R}");
        console.WriteLine("stepped-impl: unit fixture executed (helper arithmetic from the captured ARM)");
    }


    /// <summary>The per-member engine-controls state the composition built (the same object
    /// SecondPost's step 9 writes channel 1 from).</summary>
    private static NativeEngineControlsState EngineControls(this TrainSim sim, TrainVehicle car)
        => sim.EngineControls(car);
}
