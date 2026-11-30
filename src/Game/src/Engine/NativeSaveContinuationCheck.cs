using System.Text.Json;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

/// <summary>R10-SAVE-1 — fresh-process native continuation with an ACTIVE split and a populated
/// deferred-owner set.
///
/// Two explicit passes, the same shape as the retained save-continuation check:
///   TrainzLab --native-save-write &lt;dir&gt; [--map id]
///     starts the ordinary normal session (NativeNormalSession.Start, the same entry point the
///     window uses), drives the installed native world, splits a powered train through the real
///     decoded 0x543518 split owner, flushes the world+0x814 deferred manager, keeps the train
///     SPLIT (no rejoin), releases a second manager through the production 0x571b08 release
///     receiver so the world+0xcc0 deferred-owner set is populated, then saves through the
///     ordinary SnapshotStore path with the native continuation block as the primary state. The
///     uninterrupted continuation is recorded as the reference trajectory, including both
///     portions' advance and the rejoin AFTER the save point.
///   TrainzLab --native-save-check &lt;dir&gt; [--map id]
///     in a NEW process rebuilds the candidate through NormalSessionCandidateService (the real
///     menu loader core) and installs the native world from the saved CURRENT state through the
///     same NativeNormalSession entry point. The restored active clone managers, their moved
///     members' manager links/WorldList registration and the deferred-owner set with its
///     manager-release context are asserted against the save, then both portions advance and are
///     rejoined on the same timeline as the writer and compared sample by sample.
///
/// Nothing here is a component fixture: the writer uses the production session entry point and
/// the reader uses the production candidate + session restore path. The headless host supplies
/// no audio seam, no VM signals and no rendered actor sink; those absences are the host's own
/// named limits (the window binds them), not a second restore implementation.
public static class NativeSaveContinuationCheck
{
    public const float Dt = 1f / 60f;
    public const int DriveFrames = 150;
    public const int SplitAdvanceFrames = 40;
    public const int DeferredFrames = 3;
    public const int SaveFrame = DriveFrames + SplitAdvanceFrames + DeferredFrames;
    public const int ContinuationFrames = 180;
    /// <summary>Frames after the save at which both processes rejoin the split portions.</summary>
    public const int RejoinOffset = 90;
    public const int SampleEvery = 20;
    private const float MaxDistanceDelta = 0.002f;
    private const float MaxBodyDelta = 0.002f;
    private const float MaxSpeedDelta = 0.01f;
    private const float MaxMomentumDelta = 2.0f;
    private const float MaxManagerStateDelta = 1e-4f;
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    /// <summary>One per-car native sample: authored coordinate, sampled body centre, solver
    /// momentum, owning manager key/identity and the car's durable deferred-owner stores.
    /// Durable identity only (SourceKey + native identity).</summary>
    public sealed record Sample(int Frame, string Id, uint Identity, int Edge, float Distance,
        bool Flipped, float BodyX, float BodyY, float BodyZ, double Momentum,
        float ManagerSpeed, int ManagerSerial, uint RefreshFlags, string Owner, int Age,
        uint Flags);

    /// <summary>One manager's committed state sample (Train or split clone).</summary>
    public sealed record ManagerSample(int Frame, string Owner, uint Identity,
        float SignedSpeed, int Serial, float Length, float Demand, float Timer, uint EmptyAge,
        uint Mode, byte PostPending);

    /// <summary>One world+0xcc0 deferred-owner element sample.</summary>
    public sealed record DeferredSample(int Frame, string Car, uint Identity, int Age, uint Flags);

    /// <summary>The deferred-owner/manager-release/clone lifecycle counters.</summary>
    public sealed record LifecycleSample(int Frame, int Deferred, int Dispatches,
        int RetireDispatches, int Releases, int ReleaseCleanups, int ActiveClones,
        int SourceMembers, int CloneMembers);

    public sealed class Reference
    {
        public string Schema { get; set; } = "trainzlabs-native-continuation-reference/2";
        public string Map { get; set; } = "";
        public int SaveFrame { get; set; }
        public int EndFrame { get; set; }
        public int RejoinFrame { get; set; }
        public float Dt { get; set; }
        public int ActiveConsistIndex { get; set; } = -1;
        public List<Sample> CarSamples { get; set; } = new();
        public List<ManagerSample> ManagerSamples { get; set; } = new();
        public List<DeferredSample> DeferredSamples { get; set; } = new();
        public List<LifecycleSample> LifecycleSamples { get; set; } = new();
    }

    private static NativeNormalSessionHost HeadlessHost() => new()
    {
        Paused = () => false,
        Signals = Array.Empty<GslSignalInfo>(),
        Audio = null,
        ActorSink = null,
    };

    /// <summary>Drive one native frame. The optional <paramref name="afterBefore"/> runs after
    /// the session published the player's command into the manager stores and before the native
    /// step, so the check can drive the split portion independently of the source portion.</summary>
    private static void Frame(TrainSim sim, NativeNormalSession? session, float dt,
        Action? afterBefore = null)
    {
        sim.FlushDeferredSplits();
        session?.BeforeFrame(dt, null);
        afterBefore?.Invoke();
        sim.Advance(dt);
        session?.AfterFrame(dt);
    }

    /// <summary>The control timeline both processes replay. It is applied to the active train's
    /// applied manual demand (the same field the readback mirrors into the native manager).</summary>
    private static void ApplyControl(Train train, int frame)
    {
        if (frame < 0) return;
        int phase = frame % 90;
        train.Brake = false;
        train.Physics.Handbrake = false;
        train.Physics.StartupParkingBrake = false;
        train.Physics.TrainBrake = phase < 70 ? TrainBrakeLevel.Release : TrainBrakeLevel.Partial;
        train.Physics.ThrottleNotch = phase < 40 ? 5 : phase < 55 ? 0 : phase < 70 ? 3 : 0;
        train.Physics.Reverser = 1;
    }

    /// <summary>The split portion's independent command timeline, written after the readback
    /// published the source train's command into every manager (it would otherwise drive the
    /// clone from the source train as well). Both processes write the same values.</summary>
    private static void ApplySplitControl(TrainSim sim, int frame)
    {
        foreach (NativeManagerClone clone in sim.ActiveCloneManagers)
        {
            if (!sim.IsSplitCloneActive(clone)) continue;
            int phase = frame % 90;
            clone.State.Demand = phase < 45 ? 0.30f : 0f;
            clone.State.Reverser = 0;
        }
    }

    private static uint SeedIdentityPool(TrainSim sim, SceneAssets assets)
    {
        string mapDir = Path.Combine(assets.AssetsDir, "maps", assets.MapId);
        string idsPath = Path.Combine(mapDir, "native_session_ids.json");
        if (!File.Exists(idsPath))
            throw new InvalidDataException("No session identity artifact for " + assets.MapId);
        using var doc = JsonDocument.Parse(File.ReadAllText(idsPath));
        if (doc.RootElement.GetProperty("schema").GetString() != "native-session-ids/1")
            throw new InvalidDataException("Unsupported identity artifact");
        uint floor = doc.RootElement.GetProperty("sessionCeiling").GetUInt32();
        if (floor == 0) throw new InvalidDataException("Identity artifact records an empty session");
        sim.BindIdentityPool(new NativeObjectIdentityAllocator(floor + 1));
        return floor + 1;
    }

    private static TurntableNetwork LoadTurntables(SceneAssets assets, TrackNetwork network)
    {
        var tables = new TurntableNetwork(TurntableRecord.LoadFromMap(assets));
        tables.Attach(network);
        return tables;
    }

    private static IReadOnlyList<TrainVehicle> PreSplitRoster(TrainSim sim, Train train,
        SnapshotNativeContinuation native)
        => NativeSplitRestorePlan.PreSplitCars(sim, train, native);

    /// <summary>Capture one car's per-vehicle physics state (the same fields
    /// SnapshotPhysics.CaptureDynamics writes) so a split member captured into the source
    /// manager's application row also carries its real solver/air owners.</summary>
    private static SnapshotVehiclePhysics CaptureVehiclePhysics(TrainVehicle car)
        => NativeSplitRestorePlan.CaptureVehiclePhysics(car);

    // A pure observation of the candidate's mutable durable owners. In particular,
    // do not use CaptureDynamics here: its lazy Air allocation could itself store.
    private static string CandidateFingerprint(TrainSim sim)
        => JsonSerializer.Serialize(new
        {
            Ceiling = sim.IdentityPool?.Ceiling,
            Trains = sim.Trains.Select(t => new
            {
                t.Name, t.ConsistIndex, t.NativeIdentity, t.Consumed, t.Direction,
                t.Speed, t.Distance, t.Throttle, t.Brake, t.ControlOwner,
                t.NativeAutopilotMode, t.LastCommandedDcc, t.VmDccThrottle,
                t.Headlight, t.Highbeam, t.DitchFlashing,
                Controls = t.Physics.EngineControls.Capture(),
                Physics = new
                {
                    t.Physics.Speed, t.Physics.TargetSpeed, t.Physics.ThrottleNotch,
                    t.Physics.Reverser, t.Physics.TrainBrake, t.Physics.DccAutomaticBrake,
                    t.Physics.IndependentBrake, t.Physics.DynamicBrakeMode,
                    t.Physics.DynamicBrakeLevel, t.Physics.Handbrake,
                    t.Physics.StartupParkingBrake, t.Physics.Sanding, t.Physics.DccLoad,
                    t.Physics.Pipe, t.Physics.RollawaySign,
                },
                Manager = t.NativeManager is null ? null :
                    NativeSnapshotState.Capture(t.NativeManager.State, t.NativeIdentity),
                Cars = t.Vehicles.Select(v => new
                {
                    v.SourceKey, v.NativeIdentity, v.Name, v.Length, v.Reversed,
                    Pose = new { v.Pose.Edge, v.Pose.S, v.Pose.Dir },
                    v.AuthoredSeed, v.HeadlightPower, v.Highbeam, v.DitchFlashing,
                    Flags = v.ObjectFlags.Value,
                    Inputs = v.BodyInputs.Copy(), Body = v.BodyDynamics.Copy(),
                    Physics = v.Dynamics is not { } d ? null : new
                    {
                        d.Pipe, d.Cylinder, d.Independent, d.CouplerStressN,
                        d.GradientPermille, d.CouplerCapabilities,
                        d.FrontPipeConnected, d.RearPipeConnected, d.Slipping,
                        d.SlipRecovery, d.DccLoad, d.ResistanceN, d.GradeN,
                        d.PneumaticBrakeN, Air = d.Air?.Capture(),
                        Force = d.NativeForce.Capture(), Tick = d.Air?.NativeTick?.Capture(),
                    },
                }),
            }),
        }, new JsonSerializerOptions { IncludeFields = true });

    private static SessionSnapshotDoc CaptureDoc(TrainSim sim, SceneAssets assets,
        TrackNetwork network, TurntableNetwork tables, Train active, double clock,
        SnapshotNativeContinuation native)
    {
        var refs = new SourceRefIndex(assets, network);
        var doc = new SessionSnapshotDoc
        {
            // The ordinary window save is a dynamic-membership document; keeping that shape here
            // means the reader exercises the same candidate rebuild the menu loader uses.
            DynamicMembership = true,
            Identity = SnapshotIdentityBuilder.Capture(assets),
            IdentityCeiling = sim.IdentityPool?.Ceiling,
            SimClock = clock,
            Native = native,
            Ui = new SnapshotUi
            {
                ConsistIndex = active.ConsistIndex,
                CameraPosition = new[] { 0f, 0f, 0f },
            },
        };
        foreach (Train train in sim.Trains)
        {
            IReadOnlyList<TrainVehicle> cars = PreSplitRoster(sim, train, native);
            var t = new SnapshotTrain
            {
                Name = train.Name,
                ConsistIndex = train.ConsistIndex,
                Direction = train.Direction,
                Speed = train.Speed,
                Distance = train.Distance,
                Throttle = train.Throttle,
                Brake = train.Brake,
                Consumed = train.Consumed,
                ControlOwner = train.ControlOwner.ToString(),
                NativeAutopilotMode = train.NativeAutopilotMode,
                DccAutomaticBrake = train.Physics.DccAutomaticBrake,
                LastCommandedDcc = train.LastCommandedDcc,
                VmDccThrottle = train.VmDccThrottle,
                PhysicsVersion = SnapshotPhysics.CurrentVersion,
                EngineControls = train.Physics.EngineControls.Capture(),
                ThrottleNotch = train.Physics.ThrottleNotch,
                Reverser = train.Physics.Reverser,
                TrainBrake = train.Physics.TrainBrake,
                IndependentBrake = train.Physics.IndependentBrake,
                DynamicBrakeMode = train.Physics.DynamicBrakeMode,
                DynamicBrakeLevel = train.Physics.DynamicBrakeLevel,
                Handbrake = train.Physics.Handbrake,
                StartupParkingBrake = train.Physics.StartupParkingBrake,
                Sanding = train.Physics.Sanding,
                DccLoad = train.Physics.DccLoad,
                BrakePipe = train.Physics.Pipe,
                BrakeCylinders = cars.Select(v => v.Dynamics!.Cylinder).ToArray(),
                IndependentCylinders = cars.Select(v => v.Dynamics!.Independent).ToArray(),
                VehicleDynamics = cars.Select(CaptureVehiclePhysics).ToArray(),
                BrakeVehiclePipes = cars.Select(v => v.Dynamics!.Pipe).ToArray(),
                CouplerGraph = train.Coupler.Enabled ? train.Coupler.ToSnapshot() : null,
            };
            foreach (TrainVehicle vehicle in cars)
            {
                if (!refs.TryCaptureVehiclePose(vehicle, out SnapshotPoseRef pose))
                    throw new InvalidDataException(
                        "No durable source reference for " + train.Name + "/" + vehicle.Name);
                t.Vehicles.Add(new SnapshotVehicle
                {
                    SourceConsistIndex = vehicle.SourceConsistIndex,
                    SourceVehicleIndex = vehicle.SourceVehicleIndex,
                    Name = vehicle.Name,
                    Length = vehicle.Length,
                    Reversed = vehicle.Reversed,
                    Dir = vehicle.Pose.Dir,
                    Source = pose,
                    AuthoredSeed = vehicle.AuthoredSeed,
                    BodyInputs = vehicle.BodyInputs.Copy(),
                    BodyDynamics = vehicle.BodyDynamics.Copy(),
                    NativeIdentity = vehicle.NativeIdentity,
                });
                t.VehicleNames.Add(vehicle.Name);
            }
            if (train.NativeManager is { } manager)
                t.NativeManager = NativeSnapshotState.Capture(manager.State, train.NativeIdentity);
            doc.Trains.Add(t);
        }
        foreach (var table in tables.Tables)
            doc.Turntables.Add(new SnapshotTurntable
            {
                Kuid = table.Record.Kuid,
                RecordOffset = table.Record.RecordOffset,
                DeltaDeg = table.DeltaDeg,
                TargetDeltaDeg = table.TargetDeltaDeg,
                SignedVelocityDegPerSec = table.SignedVelocityDegPerSec,
                Moving = table.Moving,
                Locked = table.Locked,
                TargetStop = table.TargetStop,
            });
        return doc;
    }

    /// <summary>The world's complete car list in the deterministic order both processes sample:
    /// each Train's current roster, then any active split clone member not already in one.</summary>
    private static List<TrainVehicle> AllCars(TrainSim sim)
    {
        var cars = new List<TrainVehicle>();
        var seen = new HashSet<TrainVehicle>();
        foreach (Train train in sim.Trains)
            foreach (TrainVehicle car in train.Vehicles)
                if (seen.Add(car)) cars.Add(car);
        foreach (NativeManagerClone clone in sim.ActiveCloneManagers)
        {
            if (!sim.IsSplitCloneActive(clone)) continue;
            foreach (TrainVehicle car in clone.Members)
                if (seen.Add(car)) cars.Add(car);
        }
        return cars;
    }

    private static Sample CaptureCar(int frame, TrainSim sim, TrainVehicle car,
        IReadOnlyDictionary<TrainVehicle, string> ownerOf,
        IReadOnlyDictionary<string, NativeManagerState> managerStates)
    {
        NativeSourceVehicleGeometry.Vehicle geometry = car.SourceGeometry ??
            throw new InvalidDataException("Missing native geometry for " + car.SourceKey);
        NativeVehicleBodyPoseResult body = sim.AuthoredGeometry!.Geometry.EnsureBody(geometry);
        string owner = ownerOf.TryGetValue(car, out string? found) ? found : "";
        managerStates.TryGetValue(owner, out NativeManagerState? state);
        NativeSectorPoint centre = body.Centre.Coordinates;
        return new Sample(frame, car.SourceKey, car.NativeIdentity, geometry.Coordinate.Edge,
            geometry.Coordinate.Distance, geometry.Coordinate.Flipped,
            centre.Position.X + (short)centre.Sector * NativeNormalReadback.SectorSize,
            centre.Position.Y + (short)(centre.Sector >> 16) * NativeNormalReadback.SectorSize,
            centre.Position.Z,
            geometry.Motion.MomentumKgMps, state?.SignedSpeed ?? 0f,
            state?.MembershipSerial ?? 0, geometry.State.RefreshFlags, owner,
            geometry.Motion.MotionBlockerWord, car.ObjectFlags.Value);
    }

    private static void CaptureFrame(int frame, TrainSim sim,
        List<Sample> cars, List<ManagerSample> managers, List<DeferredSample> deferred,
        List<LifecycleSample> lifecycle)
    {
        var world = sim.NativeWorld ?? throw new InvalidDataException("No installed native world");
        var ownerOf = new Dictionary<TrainVehicle, string>();
        var states = new Dictionary<string, NativeManagerState>(StringComparer.Ordinal);
        var identities = new Dictionary<string, uint>(StringComparer.Ordinal);
        foreach (NativeProductionWorld.Manager manager in world.Managers)
        {
            string key = manager.Clone is null
                ? "train:" + manager.Train.ConsistIndex
                : "clone:" + manager.Clone.ManagerIdentity;
            states[key] = manager.ManagerGraph.State;
            identities[key] = manager.Clone?.ManagerIdentity ?? manager.Train.NativeIdentity;
            foreach (TrainVehicle car in manager.Members) ownerOf[car] = key;
        }
        foreach (TrainVehicle car in AllCars(sim))
            cars.Add(CaptureCar(frame, sim, car, ownerOf, states));
        foreach (var pair in states)
        {
            NativeManagerState state = pair.Value;
            managers.Add(new ManagerSample(frame, pair.Key,
                identities.TryGetValue(pair.Key, out uint identity) ? identity : 0,
                state.SignedSpeed, state.MembershipSerial, state.TrainLength, state.Demand,
                state.Timer, state.EmptyAge, state.Mode, state.PostPending));
        }
        foreach (NativeDeferredOwnerRecord record in sim.DeferredOwnerQueue.Records
            .OrderBy(record => record.Identity))
            deferred.Add(new DeferredSample(frame,
                record.Owner?.SourceKey ?? "", record.Identity, record.Age, record.Flags));
        int sourceMembers = 0, cloneMembers = 0;
        foreach (NativeProductionWorld.Manager manager in world.Managers)
            if (manager.Clone is null) sourceMembers += manager.Members.Count;
            else cloneMembers += manager.Members.Count;
        lifecycle.Add(new LifecycleSample(frame, sim.DeferredOwnerQueue.Count,
            sim.DeferredDispatchCount, sim.DeferredRetireDispatches, sim.ManagerReleases,
            sim.ManagerReleaseCleanupMessages, sim.ActiveCloneManagers.Count, sourceMembers,
            cloneMembers));
    }

    /// <summary>Drive one native-served frame with the shared control timeline (and the split
    /// portion's own command when one is active) and optionally collect the frame's samples.</summary>
    private static void AdvanceFrame(TrainSim sim, NativeNormalSession session, Train active,
        int frame, List<Sample>? cars, List<ManagerSample>? managers,
        List<DeferredSample>? deferred = null, List<LifecycleSample>? lifecycle = null)
    {
        ApplyControl(active, frame);
        Frame(sim, session, Dt, () => ApplySplitControl(sim, frame));
        if (cars is not null && managers is not null)
            CaptureFrame(frame, sim, cars, managers,
                deferred ?? new List<DeferredSample>(), lifecycle ?? new List<LifecycleSample>());
    }

    /// <summary>Stop the world through the real brake stores and split at an interior coupling
    /// through the decoded 0x543518 owner (never a list edit), then flush world+0x814.</summary>
    private static NativeManagerClone SplitForSave(TrainSim sim, NativeNormalSession session,
        Train active, List<string> log)
    {
        if (sim.SplitServices is null)
            throw new InvalidOperationException("The native split owner is not composed.");
        active.Physics.TrainBrake = TrainBrakeLevel.Emergency;
        active.Physics.ThrottleNotch = 0;
        active.Physics.StartupParkingBrake = false;
        for (int i = 0; i < 900; i++)
        {
            Frame(sim, session, Dt);
            if (sim.NativeWorld?.Managers.All(m =>
                    MathF.Abs(m.ManagerGraph.State.SignedSpeed) < 0.02f) == true)
                break;
        }
        TrainVehicle? owner = null, peer = null;
        for (int i = 0; i + 1 < active.Vehicles.Count; i++)
        {
            TrainVehicle left = active.Vehicles[i], right = active.Vehicles[i + 1];
            NativeMotionVehicle? lm = left.SourceGeometry?.Motion, rm = right.SourceGeometry?.Motion;
            if (lm is null || rm is null) continue;
            if ((ReferenceEquals(lm.Rear, rm) && ReferenceEquals(rm.Front, lm)) ||
                (ReferenceEquals(lm.Front, rm) && ReferenceEquals(rm.Rear, lm)))
            {
                owner = left; peer = right; break;
            }
        }
        if (owner is null || peer is null)
            throw new InvalidDataException("No reciprocal interior coupling for a native split");
        int before = active.Vehicles.Count;
        if (!NativeManagerSplit.Split(owner, peer, false, sim.SplitServices))
            throw new InvalidDataException("The decoded native split owner refused the split.");
        int flushed = sim.FlushDeferredSplits();
        NativeManagerClone clone = sim.ActiveCloneManagers.LastOrDefault() ??
            throw new InvalidDataException("The split clone was not activated.");
        int moved = clone.Members.Count;
        log.Add($"native split: {moved} member(s) moved from '{active.Name}' " +
            $"({before} -> {active.Vehicles.Count} in the source roster), {flushed} clone manager flushed; " +
            "the save is taken while the train is STILL split (no rejoin)");
        active.Physics.TrainBrake = TrainBrakeLevel.Release;
        active.Physics.ThrottleNotch = 4;
        return clone;
    }

    /// <summary>The rejoin-after-restore reversal. Both the writer's reference continuation and
    /// the fresh-process reader call this at the same frame.</summary>
    private static void RejoinActiveClones(TrainSim sim, List<string> log)
    {
        foreach (NativeManagerClone clone in sim.ActiveCloneManagers.ToArray())
        {
            if (!sim.IsSplitCloneActive(clone)) continue;
            float cloneSpeed = clone.State.SignedSpeed;
            int members = clone.Members.Count;
            if (!sim.RejoinSplitManager(clone))
                throw new InvalidDataException("The decoded rejoin did not return every member.");
            log.Add($"native rejoin at frame: clone '{clone.Name}' emptied ({members} member(s), " +
                $"{cloneSpeed:F4} m/s independent manager speed), source roster " +
                $"{clone.Source.Vehicles.Count}");
        }
    }

    private static List<string> SplitAndRejoin(TrainSim sim, NativeNormalSession session, Train active,
        List<string> log)
    {
        SplitForSave(sim, session, active, log);
        for (int i = 0; i < SplitAdvanceFrames; i++) Frame(sim, session, Dt,
            () => ApplySplitControl(sim, i));
        RejoinActiveClones(sim, log);
        for (int i = 0; i < 40; i++) Frame(sim, session, Dt);
        return log;
    }

    public static int RunWrite(string assetsDir, string outDir, string? mapId)
    {
        try
        {
            Directory.CreateDirectory(outDir);
            string map = mapId ?? "outback-australia";
            SceneAssets assets = AssetLoader.Load(assetsDir, map);
            TrackNetwork network = TrackNetwork.CreateSimNetwork(assets, true);
            TrainSim sim = TrainSim.Build(network,
                ConsistLayout.Resolve(assets.Consists, assets.Meshes));
            SeedIdentityPool(sim, assets);
            TurntableNetwork tables = LoadTurntables(assets, network);
            foreach (Train candidate in sim.Trains)
            {
                var powered = candidate.Vehicles
                    .Where(v => v.Spec.Engine is { FuelMassKg: > 0f })
                    .Select(v => v.Spec.Engine!)
                    .ToArray();
                if (powered.Length == 0) continue;
                Console.WriteLine("native-save-write: powered train '" + candidate.Name +
                    "' consist " + candidate.ConsistIndex + ": " + string.Join(", ",
                        candidate.Vehicles.Where(v => v.Spec.Engine is { FuelMassKg: > 0f })
                            .Select(v => v.Name + "(" + v.Spec.MassKg.ToString("F0") + "kg, " +
                                v.Spec.Engine!.MaxAccelN.ToString("F0") + "N, " +
                                v.Spec.Engine.FuelMassKg.ToString("F0") + "kg)")));
            }
            Train active = sim.Trains
                .Where(t => t.Vehicles.Any(v => v.Spec.Engine is { FuelMassKg: > 0f }))
                .OrderByDescending(t => t.Vehicles
                    .Where(v => v.Spec.Engine is { FuelMassKg: > 0f })
                    .Select(v => v.Spec.Engine!.MaxAccelN).DefaultIfEmpty(0f).Max())
                .ThenByDescending(t => t.Vehicles
                    .Where(v => v.Spec.Engine is { FuelMassKg: > 0f })
                    .Select(v => v.Spec.Engine!.FuelMassKg).DefaultIfEmpty(0f).Max())
                .ThenBy(t => t.ConsistIndex)
                .FirstOrDefault() ?? throw new InvalidDataException("map has no powered train");
            Console.WriteLine($"native-save-write: active train '{active.Name}' (consist " +
                $"{active.ConsistIndex}, {active.Vehicles.Count} vehicles, " +
                $"{active.Physics.PoweredCount} powered, direction {active.Direction})");
            var session = NativeNormalSession.Start(new NativeNormalSessionRequest
            {
                World = sim, Assets = assets, Host = HeadlessHost(),
                Origin = NativeNormalSessionOrigin.Fresh,
            });
            if (session.Suspended)
                throw new InvalidDataException("The native world suspended: " + session.SuspensionReason);
            var log = new List<string>();
            // Drive the installed world so the saved state is deliberately nondefault.
            for (int i = 0; i < DriveFrames; i++)
                AdvanceFrame(sim, session, active, i, null, null);
            float drivenSpeed = sim.NativeWorld!.Managers
                .Where(m => ReferenceEquals(m.Train, active))
                .Select(m => m.ManagerGraph.State.SignedSpeed).FirstOrDefault();
            if (!(MathF.Abs(drivenSpeed) > 0.05f))
                throw new InvalidDataException(
                    "The native world did not advance before the split (speed " + drivenSpeed + ").");
            // Split and leave the train split. Drive both portions before the save.
            NativeManagerClone clone = SplitForSave(sim, session, active, log);
            for (int i = DriveFrames; i < DriveFrames + SplitAdvanceFrames; i++)
                AdvanceFrame(sim, session, active, i, null, null);
            // Populate the world+0xcc0 deferred-owner set through the production manager-release
            // receiver: consume a second manager between frames. ReleaseManager is only reached
            // for a consumed manager, so this is the real producer path.
            Train? released = sim.Trains.FirstOrDefault(t => !ReferenceEquals(t, active) &&
                !t.Consumed && t.Vehicles.Count > 0);
            if (released is not null)
            {
                released.Consumed = true;
                for (int i = 0; i < DeferredFrames; i++)
                    AdvanceFrame(sim, session, active,
                        DriveFrames + SplitAdvanceFrames + i, null, null);
                log.Add($"native release: manager '{released.Name}' (consist " +
                    $"{released.ConsistIndex}) released through 0x571b08; " +
                    $"{sim.DeferredOwnerQueue.Count} deferred world+0xcc0 owner(s), " +
                    $"{sim.ManagerReleases} release(s)");
            }
            else log.Add("native release: no second manager is reachable on this map");
            if (sim.ActiveCloneManagers.Count == 0 || !sim.IsSplitCloneActive(clone))
                throw new InvalidDataException(
                    "The split clone is not active at the save point; the save would not carry " +
                    "the state this card restores.");
            int allCars = AllCars(sim).Count;
            // Audio is deliberately detached in this continuation host. Exercise nondefault
            // scheduler words on EVERY manager row the capture will write (including a manager
            // released before the save, whose state row is still persisted) and on the live
            // split clone's own state, rather than accepting a zero-only round trip.
            foreach(Train train in sim.Trains)
                if(train.Physics.EngineControls.Graph is {} managerGraph)
                {
                    managerGraph.State.TrackAudioBucket=2;
                    managerGraph.State.TrackAudioRotation=3;
                }
            foreach(NativeManagerClone activeClone in sim.ActiveCloneManagers)
            {
                activeClone.State.TrackAudioBucket=2;
                activeClone.State.TrackAudioRotation=3;
            }
            SnapshotNativeContinuation native = session.CaptureContinuation(
                assets.NativeVehicleInitialInputs?.Sha256 ?? "");
            if (native.Clones.Count == 0)
                throw new InvalidDataException("The save block did not capture the active split clone.");
            if (native.Vehicles.Count != allCars)
                throw new InvalidDataException(
                    "The save block captured " + native.Vehicles.Count + " of " + allCars + " cars.");
            SessionSnapshotDoc doc = CaptureDoc(sim, assets, network, tables, active,
                SaveFrame * (double)Dt, native);
            if (!SnapshotStore.SaveAtomic(Path.Combine(outDir, "native-continuation.json"), doc,
                    out string error))
                throw new InvalidDataException(error);
            File.WriteAllText(Path.Combine(outDir, "save.json"), JsonSerializer.Serialize(new
            {
                map,
                saveFrame = SaveFrame,
                rejoinFrame = SaveFrame + RejoinOffset,
                cars = native.Vehicles.Count,
                managers = native.Managers.Count,
                clones = native.Clones.Count,
                cloneMembers = native.Clones.Sum(c => c.Members.Count),
                activeSourceMembers = active.Vehicles.Count,
                deferredOwners = native.World.DeferredOwners.Count,
                deferredReachable = released is not null,
                deferredAges = native.World.DeferredOwners.Select(d => d.Age).ToArray(),
                messages = native.MessageQueues.Sum(q => q.Ready.Count + q.Delayed.Count),
                vehiclesWithNonzeroMomentum =
                    native.Vehicles.Count(v => Math.Abs(v.MomentumKgMps) > 0.01),
                namedUnsupported = native.NamedUnsupported.Count,
                state = "save taken with the train STILL SPLIT (no rejoin before save)",
            }, Json));

            // Uninterrupted continuation: the reference trajectory, including the rejoin AFTER
            // the save point. The writer keeps the same world running; the reader restores a
            // copy of the saved state and must reproduce this trajectory.
            var reference = new Reference
            {
                Map = map,
                SaveFrame = SaveFrame,
                EndFrame = SaveFrame + ContinuationFrames,
                RejoinFrame = SaveFrame + RejoinOffset,
                Dt = Dt,
                ActiveConsistIndex = active.ConsistIndex,
            };
            var cars = new List<Sample>();
            var managers = new List<ManagerSample>();
            var deferred = new List<DeferredSample>();
            var lifecycle = new List<LifecycleSample>();
            var rejoinLog = new List<string>();
            for (int i = SaveFrame; i < SaveFrame + ContinuationFrames; i++)
            {
                if (i == SaveFrame + RejoinOffset) RejoinActiveClones(sim, rejoinLog);
                bool sample = (i - SaveFrame) % SampleEvery == 0;
                AdvanceFrame(sim, session, active, i, sample ? cars : null,
                    sample ? managers : null, sample ? deferred : null,
                    sample ? lifecycle : null);
            }
            reference.CarSamples = cars;
            reference.ManagerSamples = managers;
            reference.DeferredSamples = deferred;
            reference.LifecycleSamples = lifecycle;
            File.WriteAllText(Path.Combine(outDir, "reference.json"),
                JsonSerializer.Serialize(reference, Json));
            File.WriteAllText(Path.Combine(outDir, "write-log.json"), JsonSerializer.Serialize(new
            {
                map, active = active.Name, activeConsistIndex = active.ConsistIndex,
                drivenSpeed, split = log, rejoin = rejoinLog,
                nativeFrames = session.Readback.PublishedFrames,
                carsSaved = cars.Count, managersSaved = managers.Count,
                deferredSamples = deferred.Count,
            }, Json));
            Console.WriteLine($"native-save-write: wrote the active-split native continuation save " +
                $"({native.Clones.Count} clone manager(s), {native.Clones.Sum(c => c.Members.Count)} " +
                $"moved member(s), {native.World.DeferredOwners.Count} deferred owner(s)) and " +
                $"{cars.Count} car / {managers.Count} manager reference samples " +
                $"({map}, {active.Name}, {native.Vehicles.Count} cars)");
            session.Dispose();
            return 0;
        }
        catch (Exception e)
        {
            Console.Error.WriteLine("native-save-write: FAILED");
            Console.Error.WriteLine(e);
            return 1;
        }
    }

    public static int RunCheck(string assetsDir, string outDir, string? mapId)
    {
        try
        {
            Directory.CreateDirectory(outDir);
            string map = mapId ?? "outback-australia";
            var checks = new List<(string Name, bool Ok, string Detail)>();
            int failed = 0;
            void Check(string name, bool pass, string detail)
            {
                checks.Add((name, pass, detail));
                if (!pass) failed++;
                Console.WriteLine($"native-check: {(pass ? "PASS" : "FAIL")} {name}" +
                    (pass ? "" : " - " + detail));
            }
            bool Refused(Action action, string needle, out string message)
            {
                try { action(); message = ""; return false; }
                catch (Exception e) when (e is InvalidDataException or NotSupportedException
                    or InvalidOperationException)
                {
                    message = e.Message;
                    return e.Message.Contains(needle, StringComparison.OrdinalIgnoreCase);
                }
            }

            SessionSnapshotDoc doc = SnapshotStore.Load(
                Path.Combine(outDir, "native-continuation.json"), out string loadError) ??
                throw new InvalidDataException(loadError);
            Reference reference = JsonSerializer.Deserialize<Reference>(
                File.ReadAllText(Path.Combine(outDir, "reference.json")))!;
            using JsonDocument saveJson = JsonDocument.Parse(
                File.ReadAllText(Path.Combine(outDir, "save.json")));
            bool deferredReachable = saveJson.RootElement.GetProperty("deferredReachable").GetBoolean();
            Check("saved session carries the active-split native continuation block",
                doc.Native is { Version: 1 } && doc.Native.Vehicles.Count > 0 &&
                doc.Native.Managers.Count > 0 && doc.Native.Clones.Count > 0,
                doc.Native is null ? "no native block" :
                $"v{doc.Native.Version} cars={doc.Native.Vehicles.Count} " +
                $"managers={doc.Native.Managers.Count} clones={doc.Native.Clones.Count} " +
                $"deferred={doc.Native.World.DeferredOwners.Count} " +
                $"messages={doc.Native.MessageQueues.Sum(q => q.Ready.Count + q.Delayed.Count)}");
            // M6 stage-2: when the compiled-save gate wrote the additive v2 block, the headless
            // check validates it against the checkpoint token (statics digest/pre-teardown).
            if(CompiledGameplaySave83.Requested)
                Check("saved session carries the additive compiled-save v2 block",
                    doc.ContinuationsV2 is not null,
                    doc.ContinuationsV2 is null?"missing":"present");
            if(doc.ContinuationsV2 is{} compiledSaveV2)
            {
                var compiledSaveToken=CompiledSaveStaticsToken83.FromSavedCheckpoint(doc.VmStatics,
                    doc.SimClock,0,CompiledSaveV2Identity83.FromSnapshot(doc.Identity));
                var compiledSaveResult=CompiledSaveStage2Validator83.Validate(compiledSaveV2,
                    compiledSaveToken,null,requireStatics:true,
                    expectedIdentity: CompiledSaveV2Identity83.FromSnapshot(doc.Identity));
                Check("compiled-save v2 block validates on the loaded candidate",
                    compiledSaveResult.Ok,
                    compiledSaveResult.Ok?"ok":compiledSaveResult.RefusalCode+": "+
                        compiledSaveResult.Message);
            }
            var unsupportedItems = NativeContinuationInventory.Items
                .Where(item => !item.Persisted).ToArray();
            Check("the native block carries its producer/named-unsupported classification",
                doc.Native!.NamedUnsupported.Count == unsupportedItems.Length &&
                unsupportedItems.All(item =>
                    doc.Native.NamedUnsupported.Contains(
                        "[" + item.Area + "] " + item.Item_ + ": " + item.Producer)) &&
                NativeContinuationInventory.Items.All(item => item.Producer.Length > 0),
                $"{doc.Native.NamedUnsupported.Count}/{unsupportedItems.Length} named-unsupported, " +
                $"{NativeContinuationInventory.Items.Count(item => item.Persisted)} persisted rows");
            File.WriteAllText(Path.Combine(outDir, "native-continuation-inventory.json"),
                JsonSerializer.Serialize(new
                {
                    schema = "trainzlabs-native-continuation-inventory/1",
                    persisted = NativeContinuationInventory.Items.Count(item => item.Persisted),
                    namedUnsupported = unsupportedItems.Length,
                    items = NativeContinuationInventory.Items.Select(item => new
                    {
                        item.Area, item.Item_, item.Producer, item.Persisted,
                    }),
                }, Json));
            string fullJson = JsonSerializer.Serialize(doc, SessionSnapshotDoc.Json);

            // ---- refusals -------------------------------------------------------------
            SessionSnapshotDoc newer = JsonSerializer.Deserialize<SessionSnapshotDoc>(fullJson,
                SessionSnapshotDoc.Json)!;
            newer.Native!.Version = SnapshotNativeContinuation.CurrentVersion + 1;
            SceneAssets refusalAssets = AssetLoader.Load(assetsDir, map);
            TrackNetwork refusalNetwork = TrackNetwork.CreateSimNetwork(refusalAssets, true);
            TurntableNetwork refusalTables = LoadTurntables(refusalAssets, refusalNetwork);
            var refusalCandidate = NormalSessionCandidateService.Build(refusalAssets,
                refusalNetwork, refusalTables.Tables, Array.Empty<CrossingVisual>(), doc);
            TrainSim refusalSim = refusalCandidate.Candidate;
            bool newerRefused = Refused(() =>
                NativeContinuation.ValidateForRestore(newer.Native!, refusalSim, refusalAssets,
                    allowActiveClones: true), "newer than supported", out string newerMessage);
            Check("a newer native continuation schema is refused fail-closed",
                newerRefused, newerMessage);

            SessionSnapshotDoc legacy = JsonSerializer.Deserialize<SessionSnapshotDoc>(fullJson,
                SessionSnapshotDoc.Json)!;
            legacy.Native = null;
            var legacyCandidate = NormalSessionCandidateService.Build(
                LegacyAssets(refusalAssets), refusalNetwork, refusalTables.Tables,
                Array.Empty<CrossingVisual>(), legacy);
            bool legacyRefused = Refused(() =>
            {
                using var ignored = NativeNormalSession.Start(new NativeNormalSessionRequest
                {
                    World = legacyCandidate.Candidate, Assets = refusalAssets,
                    Host = HeadlessHost(), Origin = NativeNormalSessionOrigin.Restored,
                });
            }, "requires the saved native continuation block", out string legacyMessage);
            Check("a save without the native block keeps the named legacy fallback",
                legacyRefused, legacyMessage);

            SessionSnapshotDoc missing = JsonSerializer.Deserialize<SessionSnapshotDoc>(fullJson,
                SessionSnapshotDoc.Json)!;
            missing.Native!.Vehicles[0].Coordinate.Distance = -5f;
            string refusalBefore = CandidateFingerprint(refusalSim);
            bool staleRegistryRefused = Refused(() =>
                NativeContinuation.ValidateForRestore(missing.Native!, refusalSim, refusalAssets,
                    allowActiveClones: true),
                "Physical registry contains foreign, stale or nonfinite coordinates",
                out string staleRegistryMessage);
            Check("inconsistent saved coordinate aliases are refused before any candidate store",
                staleRegistryRefused && CandidateFingerprint(refusalSim) == refusalBefore,
                staleRegistryMessage);

            // Corrupt BOTH saved aliases to reach the independent vehicle-domain
            // validator. The previous single-copy mutation now correctly fails
            // earlier in the registry consistency guard; preserve both checks.
            var malformedCar = missing.Native.Vehicles[0];
            var malformedRegistry = missing.Native.PhysicalContacts?.Registry?.Entries
                .SingleOrDefault(e => e.Id == malformedCar.Id);
            if (malformedRegistry is null)
                throw new InvalidDataException("Current save fixture omitted its physical registry vehicle.");
            malformedRegistry.DistanceBits = BitConverter.SingleToUInt32Bits(-5f);
            refusalBefore = CandidateFingerprint(refusalSim);
            bool badStateRefused = Refused(() =>
                NativeContinuation.ValidateForRestore(missing.Native!, refusalSim, refusalAssets,
                    allowActiveClones: true), "Invalid saved native vehicle state", out string badMessage);
            Check("malformed saved native state is refused before any store",
                badStateRefused && CandidateFingerprint(refusalSim) == refusalBefore, badMessage);

            // A validation caller that does not authorize the active-split lifecycle must fail
            // closed instead of loading the save while silently dropping its managers. This is
            // the authorization guard, not the old "restore is unimplemented" refusal.
            bool unauthorizedRefused = Refused(() =>
                NativeContinuation.ValidateForRestore(doc.Native!, refusalSim, refusalAssets),
                "did not authorize", out string unauthorizedMessage);
            Check("an unauthorized validation caller refuses the split save instead of dropping managers",
                unauthorizedRefused, unauthorizedMessage);

            // ---- the real fresh-process restore + continuation ------------------------
            SceneAssets assets = AssetLoader.Load(assetsDir, map);
            TrackNetwork network = TrackNetwork.CreateSimNetwork(assets, true);
            TurntableNetwork tables = LoadTurntables(assets, network);
            var candidate = NormalSessionCandidateService.Build(assets, network, tables.Tables,
                Array.Empty<CrossingVisual>(), doc);
            foreach (Action commit in candidate.Commits) commit();
            TrainSim sim = candidate.Candidate;
            // The shared candidate composes the PRE-SPLIT application roster (the source Train
            // carries the clone's moved members again) so the world solver/control order has
            // every car. Record that count before the native restore moves the members into the
            // clone manager, then assert the composed world covered the complete saved roster.
            int candidateTrains = sim.Trains.Count;
            int candidateCarsBeforeRestore = sim.Trains.Sum(t => t.Vehicles.Count);
            int restoredIdentityCars = sim.Trains.SelectMany(t => t.Vehicles)
                .Count(car => car.NativeIdentity != 0);
            var session = NativeNormalSession.Start(new NativeNormalSessionRequest
            {
                World = sim, Assets = assets, Host = HeadlessHost(),
                Origin = NativeNormalSessionOrigin.Restored, Restored = doc.Native,
            });
            Check("the restored world is the installed native world",
                !session.Suspended && ReferenceEquals(sim.NativeWorld, session.NativeWorld) &&
                session.Origin == NativeNormalSessionOrigin.Restored,
                session.SuspensionReason ?? $"installed, {session.VehicleCount} vehicles");
            Check("restored cars keep their saved identities",
                restoredIdentityCars == doc.Native!.Vehicles.Count,
                $"{restoredIdentityCars}/{doc.Native.Vehicles.Count}");
            Check("the shared candidate is the normal loader core",
                candidateTrains == doc.Trains.Count &&
                candidateCarsBeforeRestore == doc.Native.Vehicles.Count &&
                sim.ActiveCloneManagers.Sum(clone => clone.Members.Count) ==
                    doc.Native.Clones.Sum(clone => clone.Members.Count),
                $"{candidateTrains} trains, {candidateCarsBeforeRestore} pre-split cars, " +
                $"{sim.ActiveCloneManagers.Sum(clone => clone.Members.Count)} moved into " +
                $"{sim.ActiveCloneManagers.Count} clone manager(s)");

            // ---- the active split clone is a live manager again ----------------------
            SnapshotNativeClone savedClone = doc.Native.Clones.Single();
            NativeManagerClone? restoredClone = sim.ActiveCloneManagers
                .FirstOrDefault(clone => clone.ManagerIdentity == savedClone.ManagerIdentity);
            Check("the saved active split clone is restored as a live manager",
                restoredClone is not null && sim.IsSplitCloneActive(restoredClone) &&
                sim.ActiveCloneManagers.Count == doc.Native.Clones.Count &&
                restoredClone.Members.Select(car => car.SourceKey)
                    .SequenceEqual(savedClone.Members, StringComparer.Ordinal),
                restoredClone is null
                    ? $"{sim.ActiveCloneManagers.Count} active clone manager(s)"
                    : $"identity {restoredClone.ManagerIdentity:X}, " +
                      $"{restoredClone.Members.Count} members, WorldList slot " +
                      $"{restoredClone.WorldListSlot}");
            Check("the restored clone manager state is the saved state",
                restoredClone is not null &&
                restoredClone.State.MembershipSerial == savedClone.State!.MembershipSerial &&
                MathF.Abs(restoredClone.State.Demand - savedClone.State.Demand) < 1e-6f &&
                MathF.Abs(restoredClone.State.Timer - savedClone.State.Timer) < 1e-6f &&
                restoredClone.State.Mode == savedClone.State.Mode &&
                restoredClone.State.PostPending == savedClone.State.PostPending &&
                restoredClone.State.DeclaredMemberCount == savedClone.State.DeclaredMemberCount,
                restoredClone is null ? "no restored clone" :
                $"serial {restoredClone.State.MembershipSerial}, demand " +
                $"{restoredClone.State.Demand:F4}, timer {restoredClone.State.Timer:F4}");
            Check("the restored clone keeps its saved WorldList registration",
                restoredClone is not null &&
                restoredClone.WorldListSlot == savedClone.WorldListSlot &&
                sim.WorldRegistrationList.Entries.Any(entry =>
                    entry.Slot == savedClone.WorldListSlot &&
                    entry.CloneIdentity == savedClone.ManagerIdentity),
                restoredClone is null ? "no restored clone" :
                $"slot {restoredClone.WorldListSlot}, " +
                $"{sim.WorldRegistrationList.Entries.Count} registration(s)");
            // The moved members left the source application roster and their manager link names
            // the clone identity; the source manager's native collection excludes them.
            Train sourceTrain = sim.Trains.Single(t =>
                t.ConsistIndex == savedClone.SourceConsistIndex);
            var movedCars = restoredClone?.Members.ToArray() ?? Array.Empty<TrainVehicle>();
            bool movedContainers = restoredClone is not null &&
                movedCars.All(car => !sourceTrain.Vehicles.Contains(car));
            bool linksBound = movedCars.All(car =>
                sim.ManagerMembership is { } membership &&
                membership.MemberState.TryGetValue(car, out var state) &&
                state.ManagerLink.Word8 == savedClone.ManagerIdentity);
            Check("the moved members have live clone containers and clone manager links",
                movedContainers && linksBound,
                $"{movedCars.Length} moved member(s), source roster {sourceTrain.Vehicles.Count}, " +
                $"links {(linksBound ? "bound" : "FOREIGN")}");

            // The member collection is coupling-adjacency ordered, so the restored managers must
            // rebuild the SAME native order the save carried, not merely the same set.
            var memberOrderMismatch = new List<string>();
            foreach (SnapshotNativeTrain savedTrain in doc.Native.Trains)
            {
                Train savedTrainContainer = sim.Trains.Single(t =>
                    t.ConsistIndex == savedTrain.ConsistIndex);
                if (sim.ManagerMembership is not { } membership ||
                    !membership.Owners.TryGetValue(savedTrainContainer, out var owner) ||
                    !owner.Members.Ordered.Select(car => car.SourceKey)
                        .SequenceEqual(savedTrain.Members, StringComparer.Ordinal))
                    memberOrderMismatch.Add(savedTrain.Name);
            }
            Check("restored manager member order is the saved native order",
                memberOrderMismatch.Count == 0,
                memberOrderMismatch.Count == 0
                    ? $"{doc.Native.Trains.Count} managers in the saved adjacency order"
                    : "differs for " + string.Join(", ", memberOrderMismatch.Take(3)));

            // ---- the deferred-owner set is restored with its release context ---------
            var savedDeferred = doc.Native.World.DeferredOwners
                .OrderBy(owner => owner.Identity).ToArray();
            var restoredDeferred = sim.DeferredOwnerQueue.Records
                .OrderBy(record => record.Identity).ToArray();
            bool deferredMatch = savedDeferred.Length == restoredDeferred.Length;
            for (int i = 0; deferredMatch && i < savedDeferred.Length; i++)
                deferredMatch = savedDeferred[i].Identity == restoredDeferred[i].Identity &&
                    savedDeferred[i].Age == restoredDeferred[i].Age &&
                    (savedDeferred[i].Flags & 0x40000001u) ==
                    (restoredDeferred[i].Flags & 0x40000001u) &&
                    savedDeferred[i].Car == (restoredDeferred[i].Owner?.SourceKey ?? "");
            Check("the populated deferred-owner set is restored with its saved ages/flags",
                deferredMatch && sim.DeferredOwnerQueue.Count == doc.Native.World.DeferredOwners.Count,
                $"{restoredDeferred.Length}/{savedDeferred.Length} element(s), " +
                (deferredReachable ? "reachable through 0x571b08" : "no release was reachable"));
            Check("the manager-release context is restored without repeating the release",
                sim.RestoredManagerReleases == doc.Native.World.ManagerReleaseCount &&
                sim.ManagerReleases == doc.Native.World.ManagerReleaseCount &&
                sim.ManagerReleaseCleanupMessages ==
                    doc.Native.World.ManagerReleaseCleanupMessages &&
                sim.DeferredDispatchCount == doc.Native.World.DeferredDispatchCount &&
                sim.DeferredRetireDispatches == doc.Native.World.DeferredRetireDispatches,
                $"{sim.RestoredManagerReleases} release(s), " +
                $"{sim.DeferredDispatchCount} dispatch(es), " +
                $"{sim.ManagerReleaseCleanupMessages} Cleanup send(s)");

            // Initial restored state must be the SAVE's current state, not the authored seed.
            var restoredByKey = sim.Trains.SelectMany(t => t.Vehicles)
                .ToDictionary(car => car.SourceKey, StringComparer.Ordinal);
            foreach (NativeManagerClone clone in sim.ActiveCloneManagers)
                foreach (TrainVehicle car in clone.Members) restoredByKey[car.SourceKey] = car;
            int seedReapplied = 0, stateMismatch = 0, advancedBeforeSave = 0;
            float maxCoordinateDelta = 0f, maxMomentumDelta = 0f, maxGapDelta = 0f;
            foreach (SnapshotNativeVehicle row in doc.Native.Vehicles)
            {
                TrainVehicle car = restoredByKey[row.Id];
                NativeSourceVehicleGeometry.Vehicle geometry = car.SourceGeometry!;
                AuthoredVehicleSeed seed = car.AuthoredSeed!;
                bool savedDiffersFromSeed = !(row.Coordinate.Edge == (int)seed.Handle &&
                    Math.Abs(row.Coordinate.Distance -
                        BitConverter.UInt32BitsToSingle(seed.DistanceBits)) < 1e-6f);
                if (savedDiffersFromSeed)
                {
                    advancedBeforeSave++;
                    if (geometry.Coordinate.Edge == (int)seed.Handle &&
                        Math.Abs(geometry.Coordinate.Distance -
                            BitConverter.UInt32BitsToSingle(seed.DistanceBits)) < 1e-6f)
                        seedReapplied++;
                }
                if (geometry.Coordinate.Edge != row.Coordinate.Edge ||
                    BitConverter.SingleToUInt32Bits(geometry.Coordinate.Distance) !=
                        BitConverter.SingleToUInt32Bits(row.Coordinate.Distance) ||
                    geometry.Coordinate.Flipped != row.Coordinate.Flipped)
                    stateMismatch++;
                maxCoordinateDelta = MathF.Max(maxCoordinateDelta,
                    MathF.Abs(geometry.Coordinate.Distance - row.Coordinate.Distance));
                maxMomentumDelta = MathF.Max(maxMomentumDelta,
                    (float)Math.Abs(geometry.Motion.MomentumKgMps - row.MomentumKgMps));
                maxGapDelta = MathF.Max(maxGapDelta,
                    (float)Math.Max(Math.Abs(geometry.Motion.FrontGapMeters - row.FrontGapMeters),
                        Math.Abs(geometry.Motion.RearGapMeters - row.RearGapMeters)));
            }
            Check("restored authored coordinates are the saved CURRENT state", stateMismatch == 0,
                $"{stateMismatch} mismatched, max distance delta {maxCoordinateDelta:E2}");
            Check("no authored initial seed is reapplied to a restored car",
                advancedBeforeSave > 0 && seedReapplied == 0,
                $"{advancedBeforeSave} car(s) advanced before the save, {seedReapplied} of them " +
                "sit exactly on their seed coordinate");
            Check("restored solver momentum and retained gaps are the saved values",
                maxMomentumDelta < 1e-6f && maxGapDelta < 1e-6f,
                $"max momentum delta {maxMomentumDelta:E2}, max gap delta {maxGapDelta:E2}");
            SnapshotNativeManager savedManager = doc.Native.Managers[0];
            Train managerTrain = sim.Trains.Single(t => t.ConsistIndex == savedManager.ConsistIndex);
            Check("restored manager stores are the saved values",
                managerTrain.Physics.EngineControls.Graph.State.MembershipSerial ==
                savedManager.MembershipSerial &&
                Math.Abs(managerTrain.Physics.EngineControls.Graph.State.TrainLength -
                    savedManager.TrainLength) < 1e-6f &&
                Math.Abs(managerTrain.Physics.EngineControls.Graph.State.SignedSpeed -
                    savedManager.SignedSpeed) < 1e-6f,
                $"serial {managerTrain.Physics.EngineControls.Graph.State.MembershipSerial}, " +
                $"speed {managerTrain.Physics.EngineControls.Graph.State.SignedSpeed:F4}");
            Check("restored frame owners, session clock and RNG continue the saved words",
                sim.FrameCountOwner?.Value == doc.Native.World.FrameCount &&
                sim.FrameStampOwner?.Current == doc.Native.World.FrameStamp &&
                Math.Abs(sim.FrameTime.Seconds - doc.Native.World.FrameTimeSeconds) < 1e-6 &&
                session.CaptureContinuation("").World.SessionSeconds ==
                doc.Native.World.SessionSeconds,
                $"frame {sim.FrameCountOwner?.Value} stamp {sim.FrameStampOwner?.Current} " +
                $"time {sim.FrameTime.Seconds:F3}");
            Check("the scene-load object identity table continues the saved ids",
                session.ObjectIdentities.Identities.Count ==
                doc.Native.World.ObjectIdentities.Count &&
                doc.Native.World.ObjectIdentities.All(pair =>
                    session.ObjectIdentities.TryFor(pair.Key, out uint id) && id == pair.Value),
                $"{session.ObjectIdentities.Count} authored objects");
            static bool SameMessages(List<SnapshotNativeMessage> a, List<SnapshotNativeMessage> b)
                => a.Count == b.Count && a.Zip(b).All(pair =>
                    pair.First.Source == pair.Second.Source &&
                    pair.First.Destination == pair.Second.Destination &&
                    pair.First.Major == pair.Second.Major &&
                    pair.First.Minor == pair.Second.Minor &&
                    pair.First.RawDelay == pair.Second.RawDelay &&
                    pair.First.TimeWord == pair.Second.TimeWord &&
                    pair.First.Flags == pair.Second.Flags);
            SnapshotNativeContinuation restoredBlock = session.CaptureContinuation("");
            bool cloneBlockMatch = restoredBlock.Clones.Count == doc.Native.Clones.Count;
            foreach (SnapshotNativeClone saved in doc.Native.Clones)
            {
                SnapshotNativeClone? live = restoredBlock.Clones
                    .FirstOrDefault(clone => clone.ManagerIdentity == saved.ManagerIdentity);
                cloneBlockMatch &= live is not null &&
                    live.Members.SequenceEqual(saved.Members, StringComparer.Ordinal) &&
                    live.SourceConsistIndex == saved.SourceConsistIndex &&
                    live.WorldListSlot == saved.WorldListSlot &&
                    live.MembershipSerial == saved.MembershipSerial &&
                    live.PostPending == saved.PostPending &&
                    live.Mode == saved.Mode && live.ControlType == saved.ControlType &&
                    live.State is not null && saved.State is not null &&
                    live.State.MembershipSerial == saved.State.MembershipSerial &&
                    live.State.ThresholdValues.Length == 4 &&
                    live.State.ThresholdValues.Zip(saved.State.ThresholdValues)
                        .All(pair => MathF.Abs(pair.First - pair.Second) < 1e-6f) &&
                    live.State.SpeedNotificationFlags == saved.State.SpeedNotificationFlags;
            }
            Check("the live split clone re-captures the saved manager graph exactly",
                cloneBlockMatch,
                $"{restoredBlock.Clones.Count}/{doc.Native.Clones.Count} clone row(s), " +
                "identity/members/state/thresholds/speed-flags compared");
            Check("track bucket and variant rotation survive a fresh process",
                doc.Native.Managers.All(saved => saved.TrackAudioBucket == 2 &&
                    saved.TrackAudioRotation == 3 &&
                    restoredBlock.Managers.Any(live => live.ConsistIndex == saved.ConsistIndex &&
                        live.TrackAudioBucket == saved.TrackAudioBucket &&
                        live.TrackAudioRotation == saved.TrackAudioRotation)),
                $"{doc.Native.Managers.Count} manager(s), nonzero bucket 2 / rotation 3");
            bool queuesMatch = restoredBlock.MessageQueues.Count ==
                doc.Native.MessageQueues.Count;
            foreach (SnapshotNativeMessageQueue saved in doc.Native.MessageQueues)
            {
                SnapshotNativeMessageQueue? live = restoredBlock.MessageQueues
                    .FirstOrDefault(queue => queue.Owner == saved.Owner);
                queuesMatch &= live is not null && live.Enabled == saved.Enabled &&
                    live.ClockWord == saved.ClockWord &&
                    SameMessages(live.Ready, saved.Ready) &&
                    SameMessages(live.Delayed, saved.Delayed);
            }
            Check("restored queued-message timing continues the saved queues (world/train/clone)",
                queuesMatch,
                $"{restoredBlock.MessageQueues.Count} queue(s), " +
                $"{restoredBlock.MessageQueues.Sum(q => q.Ready.Count + q.Delayed.Count)} " +
                $"message(s) vs {doc.Native.MessageQueues.Count} saved queue(s), " +
                $"{doc.Native.MessageQueues.Sum(q => q.Ready.Count + q.Delayed.Count)} saved");

            // ---- trajectory comparison (both portions, then the rejoin) --------------
            Train active = sim.Trains.Single(t => t.ConsistIndex == reference.ActiveConsistIndex);
            int carIndex = 0, managerIndex = 0, deferredIndex = 0, lifecycleIndex = 0;
            int orderMismatch = 0;
            float maxDistance = 0f, maxBody = 0f, maxSpeed = 0f, maxMomentum = 0f;
            float maxManagerState = 0f;
            bool coordinateExact = true, managerSerialExact = true, flagsExact = true;
            bool deferredExact = true, lifecycleExact = true, idsExact = true;
            var rejoinLog = new List<string>();
            for (int i = reference.SaveFrame; i < reference.EndFrame; i++)
            {
                if (i == reference.RejoinFrame) RejoinActiveClones(sim, rejoinLog);
                bool sample = (i - reference.SaveFrame) % SampleEvery == 0;
                if (!sample) { AdvanceFrame(sim, session, active, i, null, null); continue; }
                var cars = new List<Sample>();
                var managers = new List<ManagerSample>();
                var deferred = new List<DeferredSample>();
                var lifecycle = new List<LifecycleSample>();
                AdvanceFrame(sim, session, active, i, cars, managers, deferred, lifecycle);
                foreach (Sample got in cars)
                {
                    if (carIndex >= reference.CarSamples.Count)
                        throw new InvalidDataException("reference car sample count mismatch");
                    Sample expect = reference.CarSamples[carIndex++];
                    if (got.Id != expect.Id || got.Owner != expect.Owner)
                    {
                        orderMismatch++;
                        continue;
                    }
                    if (got.Identity != expect.Identity) idsExact = false;
                    if (got.Edge != expect.Edge || got.Flipped != expect.Flipped)
                        coordinateExact = false;
                    maxDistance = MathF.Max(maxDistance,
                        MathF.Abs(got.Distance - expect.Distance));
                    float dx = got.BodyX - expect.BodyX, dy = got.BodyY - expect.BodyY,
                        dz = got.BodyZ - expect.BodyZ;
                    maxBody = MathF.Max(maxBody, MathF.Sqrt(dx * dx + dy * dy + dz * dz));
                    maxMomentum = MathF.Max(maxMomentum,
                        (float)Math.Abs(got.Momentum - expect.Momentum));
                    if (got.RefreshFlags != expect.RefreshFlags) flagsExact = false;
                }
                foreach (ManagerSample got in managers)
                {
                    if (managerIndex >= reference.ManagerSamples.Count)
                        throw new InvalidDataException("reference manager sample count mismatch");
                    ManagerSample expect = reference.ManagerSamples[managerIndex++];
                    if (got.Owner != expect.Owner || got.Identity != expect.Identity)
                    {
                        orderMismatch++;
                        continue;
                    }
                    maxSpeed = MathF.Max(maxSpeed,
                        MathF.Abs(got.SignedSpeed - expect.SignedSpeed));
                    maxManagerState = MathF.Max(maxManagerState,
                        MathF.Max(MathF.Abs(got.Demand - expect.Demand),
                            MathF.Abs(got.Timer - expect.Timer)));
                    if (got.Serial != expect.Serial) managerSerialExact = false;
                    if (got.EmptyAge != expect.EmptyAge || got.Mode != expect.Mode ||
                        got.PostPending != expect.PostPending ||
                        MathF.Abs(got.Length - expect.Length) > MaxManagerStateDelta)
                        managerSerialExact = false;
                }
                foreach (DeferredSample got in deferred)
                {
                    if (deferredIndex >= reference.DeferredSamples.Count) { deferredExact = false; break; }
                    DeferredSample expect = reference.DeferredSamples[deferredIndex++];
                    if (got.Car != expect.Car || got.Identity != expect.Identity ||
                        got.Age != expect.Age || got.Flags != expect.Flags)
                        deferredExact = false;
                }
                foreach (LifecycleSample got in lifecycle)
                {
                    if (lifecycleIndex >= reference.LifecycleSamples.Count)
                    { lifecycleExact = false; break; }
                    LifecycleSample expect = reference.LifecycleSamples[lifecycleIndex++];
                    if (got != expect) lifecycleExact = false;
                }
            }
            int expectedCars = reference.CarSamples.Count;
            int expectedManagers = reference.ManagerSamples.Count;
            Check("the native authored coordinate trajectory continues exactly across the rejoin",
                orderMismatch == 0 && carIndex == expectedCars &&
                coordinateExact && maxDistance <= MaxDistanceDelta,
                $"{carIndex}/{expectedCars} samples, max |d distance| {maxDistance:E3} m " +
                $"(tol {MaxDistanceDelta}), exact={coordinateExact}, order mismatches {orderMismatch}");
            Check("the native body position trajectory continues", maxBody <= MaxBodyDelta,
                $"max |d body| {maxBody:E3} m (tol {MaxBodyDelta})");
            Check("the committed manager speeds continue",
                maxSpeed <= MaxSpeedDelta,
                $"max |d signed speed| {maxSpeed:E3} m/s (tol {MaxSpeedDelta})");
            Check("manager membership serials and manager stores continue",
                managerIndex == expectedManagers && managerSerialExact &&
                maxManagerState <= MaxManagerStateDelta,
                $"{managerIndex}/{expectedManagers} samples, max manager-state delta " +
                $"{maxManagerState:E3}, serials {(managerSerialExact ? "exact" : "changed")}");
            Check("the per-car solver momentum trajectory continues",
                maxMomentum <= MaxMomentumDelta,
                $"max |d momentum| {maxMomentum:E3} kg m/s (tol {MaxMomentumDelta})");
            Check("the retained cache generation words continue exactly", flagsExact,
                flagsExact ? "every sampled 0x8f4 word matched" : "cache generation changed");
            Check("car and manager durable identities continue exactly", idsExact,
                idsExact ? "every sampled car/manager identity matched" : "identity changed");
            Check("the deferred-owner lifecycle (set, ages, flags, dispatch counters) continues",
                deferredExact && lifecycleExact &&
                deferredIndex == reference.DeferredSamples.Count &&
                lifecycleIndex == reference.LifecycleSamples.Count,
                $"{deferredIndex}/{reference.DeferredSamples.Count} deferred samples, " +
                $"{lifecycleIndex}/{reference.LifecycleSamples.Count} lifecycle samples");
            Check("the split portions rejoin after restore and retire the clone manager",
                sim.ActiveCloneManagers.Count == 0 && rejoinLog.Count > 0,
                string.Join("; ", rejoinLog));

            // ---- split/advance/rejoin still performs on the restored world ----------
            int moved = 0;
            var splitLog = new List<string>();
            moved = SplitAndRejoin(sim, session, active, splitLog).Count > 0
                ? active.Vehicles.Count : 0;
            Check("split and rejoin perform on the restored world",
                moved > 0 && sim.ActiveCloneManagers.Count == 0 &&
                active.Vehicles.Count == doc.Trains.Single(t =>
                    t.ConsistIndex == active.ConsistIndex).Vehicles.Count,
                string.Join("; ", splitLog));

            var results = new
            {
                schema = "trainzlabs-native-continuation-results/1",
                map,
                version = doc.Native!.Version,
                cars = doc.Native.Vehicles.Count,
                managers = doc.Native.Managers.Count,
                savedClones = doc.Native.Clones.Count,
                savedDeferredOwners = doc.Native.World.DeferredOwners.Count,
                deferredReachable,
                maxDistanceDelta = maxDistance,
                maxBodyDelta = maxBody,
                maxSpeedDelta = maxSpeed,
                maxManagerStateDelta = maxManagerState,
                checks = checks.Select(c => new { name = c.Name, ok = c.Ok, detail = c.Detail }),
                passed = checks.Count - failed,
                failed,
            };
            File.WriteAllText(Path.Combine(outDir, "native-continuation-results.json"),
                JsonSerializer.Serialize(results, Json));
            Console.WriteLine($"native-save-check: {checks.Count - failed} passed, {failed} failed");
            session.Dispose();
            return failed == 0 ? 0 : 1;
        }
        catch (Exception e)
        {
            Console.Error.WriteLine("native-save-check: FAILED");
            Console.Error.WriteLine(e);
            return 1;
        }
    }

    /// <summary>The legacy-route fixture uses the same scene assets; no scene object is
    /// constructed for the headless path (crossings are renderer-owned).</summary>
    private static SceneAssets LegacyAssets(SceneAssets assets) => assets;
}
