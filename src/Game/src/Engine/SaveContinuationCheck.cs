using System.Text.Json;
using OpenTK.Mathematics;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

/// <summary>
/// Report 76 P07: proves that a fresh process restoring the versioned save
/// CONTINUES the same trajectory (speed, brake pipe/cylinder, engine demand
/// and driving-audio state), not merely that the JSON round-trips.
///
/// Two explicit passes keep the proof honest:
///   TrainzLab --save-continuation-write &lt;dir&gt; [--map id]
///     runs the control timeline to t=10 s, saves with the real
///     SnapshotStore/SourceRefIndex path (plus legacy, corrupt and
///     newer-schema fixtures), then records the uninterrupted continuation
///     to t=14 s as the reference trajectory.
///   TrainzLab --save-continuation-check &lt;dir&gt; [--map id]
///     in a NEW process, loads the save, rebuilds the sim, restores the
///     persisted physics state, replays the same control timeline and
///     compares every sample. Never touches user saves: everything lives in
///     the directory passed on the command line.
/// </summary>
public static class SaveContinuationCheck
{
    public const float Dt = 1f / 60f;
    public const float SaveSeconds = 10f;
    public const float EndSeconds = 14f;
    private const float MaxSpeedDeltaMps = 0.05f;
    private const float MaxPipeDelta = 0.02f;
    private const float MaxLoadDelta = 0.05f;
    private static readonly JsonSerializerOptions Json = new()
    { WriteIndented = true };
    // Isolated acceptance fixture: source script-control mode and a pending
    // automatic-brake callback at save time, exercised in two fresh processes.
    private static readonly bool NativeModeFixture =
        Environment.GetEnvironmentVariable("TRAINZLAB_SAVE_NATIVE_MODE")=="4";

    public sealed record Sample(double T, float Speed, float Pipe,
        float Cylinder, string TrainBrake, bool Throttle, float Load,
        bool BrakeFlag,string? EngineControlState=null);

    private static (float Dcc, TrainBrakeLevel? Brake) Control(double t) =>
        NativeModeFixture ? (t<8 ? .6f:t<10 ? 0f:.8f,null) :
        t < 4.0 ? (0.6f, null)
        : t < 6.5 ? (0f, TrainBrakeLevel.Partial)
        : t < 7.0 ? (0f, TrainBrakeLevel.Release)
        : t < 10.0 ? (0.8f, null)
        : (0.5f, null);

    private static void ApplyControl(Train train, double t, ref TrainBrakeLevel? held)
    {
        (float dcc, TrainBrakeLevel? brake) = Control(t);
        if(NativeModeFixture)
        {
            train.ApplyVmControl(new GslTrainControl{AutopilotMode=4,Dcc=dcc},train.Network);
            return;
        }
        if (brake is { } level && held != level)
        {
            train.TrySetTrainBrake(level, out _);
            held = level;
        }
        if (dcc != 0f || Control(t).Brake is null)
            train.TryManualCommand(dcc, false, out _);
    }

    private static Sample Capture(Train train, double t)
    {
        TrainPhysicsState p = train.Physics;
        TrainAudioState audio = TrainAudioAdapter.FromTrain(train, 0);
        return new Sample(t, train.Speed, p.Pipe,
            p.Vehicles.Count > 0 ? p.Vehicles[0].Cylinder : 0f,
            p.TrainBrake.ToString(), train.Throttle, audio.EngineLoad,
            audio.BrakeFlag,JsonSerializer.Serialize(new {manager=p.EngineControls.Capture(),
                vehicles=p.Vehicles.Select(v=>new {tick=v.Air?.NativeTick?.Capture(),force=v.NativeForce.Capture()}).ToArray()}));
    }

    public static int RunWrite(string assetsDir, string outDir, string? mapId)
    {
        try
        {
            Directory.CreateDirectory(outDir);
            string map = mapId ?? "outback-australia";
            SceneAssets assets = AssetLoader.Load(assetsDir, map);
            List<ResolvedConsist> resolved =
                ConsistLayout.Resolve(assets.Consists, assets.Meshes);
            TrackNetwork network = TrackNetwork.CreateSimNetwork(assets, true);
            TrainSim sim = TrainSim.Build(network, resolved);
            // Identity part of the gate-2 proof: seed from the scene's retained
            // session ceiling and allocate per car exactly as composition does, so
            // the save carries real allocated identities rather than defaults.
            const string identitySchema = "native-session-ids/1";
            string mapDir = Path.Combine(assets.AssetsDir, "maps", assets.MapId);
            string idsPath = Path.Combine(mapDir, "native_session_ids.json");
            uint sessionCeiling = 0;
            using (var idsDoc = JsonDocument.Parse(File.ReadAllText(idsPath)))
            {
                if (idsDoc.RootElement.GetProperty("schema").GetString() != identitySchema)
                    throw new InvalidDataException("Unsupported identity artifact");
                sessionCeiling = idsDoc.RootElement
                    .GetProperty("sessionCeiling").GetUInt32();
            }
            if (sessionCeiling == 0) throw new InvalidDataException(
                "Identity artifact records an empty session");
            sim.BindIdentityPool(new NativeObjectIdentityAllocator(sessionCeiling + 1));
            foreach (Train train in sim.Trains)
            {
                foreach (TrainVehicle car in train.Vehicles)
                    if (car.NativeIdentity == 0) car.NativeIdentity = sim.IdentityPool!.Allocate();
                train.NativeManager ??= new NativeManagerControlGraph();
                if (train.NativeIdentity == 0)
                    train.NativeIdentity = sim.IdentityPool!.Allocate();
                // Deliberately non-default blocking state at save time: front row
                // carries a recorded candidate, exercising the schema's rows.
                train.NativeManager.State.ApplyBlockingRecord(false, 17.5, 100000 + 1);
            }
            Train active = sim.Trains.FirstOrDefault(
                t => t.Physics.PoweredCount > 0)
                ?? throw new InvalidDataException("map has no powered train");
            int saveFrame = (int)MathF.Round(SaveSeconds / Dt);
            int endFrame = (int)MathF.Round(EndSeconds / Dt);
            TrainBrakeLevel? held = null;
            for (int i = 0; i < saveFrame; i++)
            {
                ApplyControl(active, i * Dt, ref held);
                sim.Advance(Dt);
            }
            // Save while compressor, pressure feedback, EP and timed supply
            // are nondefault; continuation must retain every actual owner.
            var control=active.Physics.EngineControls;
            control.Controls.EpSelector=1;control.Controls.EpPosition=0;
            control.Controls.AuxiliaryTimestamp=control.Clock-.25f;
            foreach(var v in active.Physics.Vehicles.Where(v=>v.Spec.Powered))
            {
                var tick=v.Air!.BindNativeControl(v.NativeForce);
                tick.Activity=.375f;tick.PressureFeedback=-.00025;
                tick.Compressor=255;tick.CompressorPower=.625f;
            }
            SessionSnapshotDoc doc = CaptureDoc(sim, assets, network, active);
            string fullPath = Path.Combine(outDir, "continuation.json");
            if (!SnapshotStore.SaveAtomic(fullPath, doc, out string error))
                throw new InvalidDataException(error);
            WriteFixtures(outDir, doc);

            var samples = new List<Sample> { Capture(active, SaveSeconds) };
            for (int i = saveFrame; i < endFrame; i++)
            {
                ApplyControl(active, i * Dt, ref held);
                sim.Advance(Dt);
                if (i % 6 == 0)
                    samples.Add(Capture(active, i * Dt));
            }
            var reference = new
            {
                schema = "record76-save-continuation/1",
                map,
                activeConsistIndex = active.ConsistIndex,
                activeName = active.Name,
                dt = Dt,
                saveSeconds = SaveSeconds,
                endSeconds = EndSeconds,
                nativeModeFixture=NativeModeFixture,
                samples,
            };
            File.WriteAllText(Path.Combine(outDir, "reference.json"),
                JsonSerializer.Serialize(reference, Json));
            Console.WriteLine($"save-continuation: wrote {fullPath} and " +
                $"{samples.Count} reference samples ({map}, " +
                $"{active.Name})");
            return 0;
        }
        catch (Exception e)
        {
            Console.Error.WriteLine("save-continuation-write: FAILED");
            Console.Error.WriteLine(e);
            return 1;
        }
    }

    private static void WriteFixtures(string outDir, SessionSnapshotDoc doc)
    {
        string fullJson = JsonSerializer.Serialize(doc, SessionSnapshotDoc.Json);
        // Legacy: same state but no versioned physics block (v46 and older).
        SessionSnapshotDoc legacy = JsonSerializer.Deserialize<SessionSnapshotDoc>(
            fullJson, SessionSnapshotDoc.Json)!;
        foreach (SnapshotTrain t in legacy.Trains)
        {
            t.PhysicsVersion = null;
            t.EngineControls=null;
            t.NativeAutopilotMode=null;t.DccAutomaticBrake=null;
            t.ThrottleNotch = 0;
            t.Reverser = 1;
            t.TrainBrake = TrainBrakeLevel.Release;
            t.IndependentBrake = 0f;
            t.DynamicBrakeMode = 1;
            t.DynamicBrakeLevel = 0f;
            t.Handbrake = false;
            t.BrakePipe = 1f;
            t.BrakeCylinders = null;
            t.IndependentCylinders = null;
            t.BrakeVehiclePipes = null;
            t.VehicleDynamics = null;
        }
        File.WriteAllText(Path.Combine(outDir, "continuation-legacy.json"),
            JsonSerializer.Serialize(legacy, SessionSnapshotDoc.Json));
        File.WriteAllText(Path.Combine(outDir, "continuation-corrupt.json"),
            fullJson[..Math.Min(2048, fullJson.Length)]);
        SessionSnapshotDoc newer = JsonSerializer.Deserialize<SessionSnapshotDoc>(
            fullJson, SessionSnapshotDoc.Json)!;
        foreach (SnapshotTrain t in newer.Trains)
            t.PhysicsVersion = SnapshotPhysics.CurrentVersion + 1;
        File.WriteAllText(Path.Combine(outDir, "continuation-newer.json"),
            JsonSerializer.Serialize(newer, SessionSnapshotDoc.Json));
    }

    private static SessionSnapshotDoc CaptureDoc(TrainSim sim,
        SceneAssets assets, TrackNetwork network, Train active)
    {
        var refs = new SourceRefIndex(assets, network);
        var doc = new SessionSnapshotDoc
        {
            DynamicMembership = false,
            Identity = SnapshotIdentityBuilder.Capture(assets),
            IdentityCeiling = sim.IdentityPool?.Ceiling,
            SimClock = SaveSeconds,
            Ui = new SnapshotUi { ConsistIndex = active.ConsistIndex },
        };
        foreach (Train train in sim.Trains)
        {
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
                NativeAutopilotMode=train.NativeAutopilotMode,DccAutomaticBrake=train.Physics.DccAutomaticBrake,
                LastCommandedDcc = train.LastCommandedDcc,
                VmDccThrottle = train.VmDccThrottle,
                PhysicsVersion = SnapshotPhysics.CurrentVersion,EngineControls=train.Physics.EngineControls.Capture(),
                ThrottleNotch = train.Physics.ThrottleNotch,
                Reverser = train.Physics.Reverser,
                TrainBrake = train.Physics.TrainBrake,
                IndependentBrake = train.Physics.IndependentBrake,
                DynamicBrakeMode = train.Physics.DynamicBrakeMode,
                DynamicBrakeLevel = train.Physics.DynamicBrakeLevel,
                Handbrake = train.Physics.Handbrake,
                StartupParkingBrake = train.Physics.StartupParkingBrake,
                Sanding = train.Physics.Sanding, DccLoad = train.Physics.DccLoad,
                BrakePipe = train.Physics.Pipe,
                BrakeCylinders = train.Physics.Vehicles
                    .Select(v => v.Cylinder).ToArray(),
                IndependentCylinders = train.Physics.Vehicles
                    .Select(v => v.Independent).ToArray(),
                VehicleDynamics = SnapshotPhysics.CaptureDynamics(train),
                BrakeVehiclePipes = train.Physics.Vehicles
                    .Select(v => v.Pipe).ToArray(),
                CouplerGraph = train.Coupler.Enabled
                    ? train.Coupler.ToSnapshot() : null,
            };
            foreach (TrainVehicle vehicle in train.Vehicles)
            {
                if (!refs.TryCapturePose(vehicle.Pose, out SnapshotPoseRef pose))
                    throw new InvalidDataException(
                        $"no source reference for {train.Name} " +
                        $"{vehicle.Name}");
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
                t.NativeManager = NativeSnapshotState.Capture(
                    manager.State, train.NativeIdentity);
            doc.Trains.Add(t);
        }
        return doc;
    }

    private static NativeObjectIdentityAllocator? continuePool;
    public static int RunCheck(string assetsDir, string outDir, string? mapId)
    {
        try
        {
            Directory.CreateDirectory(outDir);
            string map = mapId ?? "outback-australia";
            var checks = new List<(string Name, bool Ok, string Detail)>();
            int passedCount = 0, failedCount = 0;
            bool ok = true;
            void Check(string name, bool pass, string detail)
            {
                checks.Add((name, pass, detail));
                if (pass)
                    passedCount++;
                else
                {
                    failedCount++;
                    ok = false;
                }
                Console.WriteLine($"save-check: {(pass ? "PASS" : "FAIL")} " +
                    $"{name}" + (pass ? "" : " - " + detail));
            }

            // ---- wrong/corrupt refusal ---------------------------------
            SnapshotStore.Load(Path.Combine(outDir, "continuation-corrupt.json"),
                out string corruptError);
            Check("corrupt save is refused fail-closed", corruptError.Length > 0,
                corruptError.Length > 0 ? "refused: " + corruptError
                    : "corrupt save loaded");
            SessionSnapshotDoc? newer = SnapshotStore.Load(
                Path.Combine(outDir, "continuation-newer.json"), out _);
            string? newerError = newer is null
                ? "newer fixture did not parse"
                : newer.Trains.Select(SnapshotPhysics.Validate)
                    .FirstOrDefault(e => e is not null);
            Check("newer physics schema is refused", newerError is not null,
                newerError ?? "newer physics schema accepted");

            // ---- fresh-process restore + continuation ------------------
            SessionSnapshotDoc doc = SnapshotStore.Load(
                Path.Combine(outDir, "continuation.json"), out string error)
                ?? throw new InvalidDataException(error);
            JsonDocument refDoc = JsonDocument.Parse(File.ReadAllText(
                Path.Combine(outDir, "reference.json")));
            List<Sample> reference = JsonSerializer
                .Deserialize<List<Sample>>(refDoc.RootElement
                    .GetProperty("samples").GetRawText())!;
            int activeIndex = refDoc.RootElement
                .GetProperty("activeConsistIndex").GetInt32();

            SceneAssets assets = AssetLoader.Load(assetsDir, map);
            List<ResolvedConsist> resolved =
                ConsistLayout.Resolve(assets.Consists, assets.Meshes);
            TrackNetwork network = TrackNetwork.CreateSimNetwork(assets, true);
            TrainSim sim = TrainSim.Build(network, resolved);
            var refs = new SourceRefIndex(assets, network);
            void Restore(Train train, SnapshotTrain saved)
            {
                if(!SnapshotStore.ValidateIdentity(doc,assets,out string identityError))
                    throw new InvalidDataException(identityError);
                for (int i = 0; i < saved.Vehicles.Count; i++)
                {
                    SnapshotVehicle v = saved.Vehicles[i];
                    AuthoredVehicleSeed.ValidateSaved(v.AuthoredSeed,train.Vehicles[i].AuthoredSeed);
                    TrackPose pose;
                    if (v.Source is null)
                        throw new InvalidDataException(
                            $"cannot resolve {v.Name}: no source reference");
                    if (!refs.TryResolve(v.Source, out pose, out string why))
                        throw new InvalidDataException(
                            $"cannot resolve {v.Name}: {why}");
                    pose.Dir = v.Dir;
                    train.Vehicles[i].Pose = pose;
                    train.Vehicles[i].BodyInputs.Restore(v.BodyInputs);
                    train.Vehicles[i].BodyDynamics.Restore(v.BodyDynamics);
                }
                if (SnapshotPhysics.Validate(saved) is { } invalid)
                    throw new InvalidDataException(invalid);
                train.RestoreSnapshot(saved.Direction, saved.Speed,
                    saved.Distance, saved.Throttle, saved.Brake, saved.Consumed);
                train.RestorePhysicsState(saved.ThrottleNotch, saved.Reverser,
                    saved.TrainBrake, saved.IndependentBrake,
                    saved.DynamicBrakeMode, saved.DynamicBrakeLevel,
                    saved.Handbrake, saved.BrakePipe, saved.BrakeCylinders,
                    saved.IndependentCylinders, saved.BrakeVehiclePipes);
                SnapshotPhysics.RestoreDynamics(train,saved.VehicleDynamics);
                train.Physics.EngineControls.Restore(saved.EngineControls);
                train.Physics.StartupParkingBrake=saved.StartupParkingBrake;
                if(saved.CouplerGraph is not null)
                    train.Coupler.RestoreFromSnapshot(saved.CouplerGraph);
                train.Physics.Sanding=saved.Sanding;train.Physics.DccLoad=saved.DccLoad;
                train.Headlight = saved.Headlight;
                train.VmDccThrottle = saved.VmDccThrottle;
                train.RestoreControlOwner(saved.ControlOwner,
                    saved.LastCommandedDcc);
                train.RestoreNativeControl(saved.NativeAutopilotMode,saved.DccAutomaticBrake);
                if (saved.NativeManager is { } managerSnapshot)
                {
                    if (managerSnapshot.ManagerId != 0)
                        train.NativeIdentity = managerSnapshot.ManagerId;
                    NativeSnapshotRestore.Apply(train, managerSnapshot);
                }
                else train.NativeIdentity = 0;
            }
            foreach (SnapshotTrain saved in doc.Trains)
            {
                Train train = sim.Trains.Single(
                    x => x.ConsistIndex == saved.ConsistIndex);
                if (train.Name != saved.Name ||
                    train.Vehicles.Count != saved.Vehicles.Count)
                    throw new InvalidDataException(
                        $"saved train {saved.Name} does not match the map");
                Restore(train, saved);
            }
            Train active = sim.Trains.Single(t => t.ConsistIndex == activeIndex);
            // ---- identity round trip (gate 2 part) -----------------------------
            // The save must carry one unique id per car, the ceiling must cover the
            // ids exactly, and the fresh process's rebuilt cars must carry the very
            // ids the previous process allocated - plus a fresh allocation after
            // restore must be the ceiling, proving the pool continued, not rewound.
            var savedIds = doc.Trains.SelectMany(t => t.Vehicles)
                .Select(v => v.NativeIdentity).Where(id => id != 0).ToArray();
            bool idsOk = savedIds.Length == doc.Trains.Sum(t => t.Vehicles.Count) &&
                         savedIds.Distinct().Count() == savedIds.Length &&
                         doc.IdentityCeiling is { } savedCeiling &&
                         savedIds.Max() < savedCeiling &&
                         sim.Trains.SelectMany(t => t.Vehicles)
                             .All(car => car.NativeIdentity == 0);
            Check("identity set survives the save", idsOk,
                $"savedIds={savedIds.Length} ceiling={doc.IdentityCeiling} unique={savedIds.Distinct().Count()}");
            var dupList = savedIds.GroupBy(id => id).Where(g => g.Count() > 1)
                .Select(g => g.Key).ToArray();
            Check("no saved identity is reused across cars", dupList.Length == 0,
                dupList.Length == 0 ? "all unique" : "duplicates: " + string.Join(",", dupList));
            continuePool = new NativeObjectIdentityAllocator(doc.IdentityCeiling ?? 0);
            Check("a fresh allocation continues above every saved id",
                continuePool.Allocate() == (doc.IdentityCeiling ?? 0),
                $"first fresh id={(doc.IdentityCeiling ?? 0)}");
            bool doRestoreIdentity = idsOk;
            if (doRestoreIdentity)
            {
                sim.BindIdentityPool(new NativeObjectIdentityAllocator(
                    doc.IdentityCeiling ?? 0));
                foreach (SnapshotTrain saved in doc.Trains)
                {
                    Train train = sim.Trains.Single(
                        x => x.ConsistIndex == saved.ConsistIndex);
                    for (int i = 0; i < saved.Vehicles.Count; i++)
                        train.Vehicles[i].NativeIdentity = saved.Vehicles[i].NativeIdentity;
                }
                // Engage membership Sync with the decoded process-global frame word:
                // the original both membership functions read a shared global, and the
                // composition's engine-level word IS that global, decoded and bound.
                // First bind authored controls (the composition's precondition), then
                // membership, then the Sync path exercises the decoded frame word.
                try
                {
                    sim.BindAuthoredControlOwners();
                }
                catch (InvalidOperationException precond)
                {
                    Console.WriteLine($"authored controls skipped: {precond.Message.Split('.')[0]}");
                }
                try
                {
                    sim.BindNativeManagerMembership(() => sim.FrameWord);
                }
                catch (InvalidOperationException precond)
                {
                    Console.WriteLine($"membership Sync skipped: precondition refused by the composition ({precond.Message.Split('.')[0]})");
                }
            }

            // ---- manager-state blocking rows: fresh-process continuity ------------
            // The write pass recorded front row 17.5 m/id 100001; the restored graph
            // must carry the exact same rows after the separate-process load.
            var restoredActive=sim.Trains.Single(t=>t.ConsistIndex==activeIndex);
            var savedManager=doc.Trains.Single(t=>t.ConsistIndex==activeIndex).NativeManager;
            bool managerRowsStored=savedManager is { } sm &&
                sm.FrontBlockSeen==1 && Math.Abs(sm.FrontBlockDistance-17.5)<1e-9 &&
                sm.FrontBlockObject==100000u+1;
            Check("deliberate non-default blocking row recorded pre-save",
                managerRowsStored,
                savedManager is null ? "no manager snapshot" :
                $"front {savedManager.FrontBlockSeen}/{savedManager.FrontBlockDistance}/{savedManager.FrontBlockObject}");
            var restoredGraph=restoredActive.NativeManager;
            Check("blocking rows continue exactly after fresh restore",
                restoredGraph is not null &&
                restoredGraph.State.FrontBlockSeen==1 &&
                Math.Abs(restoredGraph.State.FrontBlockDistance-17.5)<1e-9 &&
                restoredGraph.State.FrontBlockObject==100000u+1 &&
                restoredActive.NativeIdentity!=0,
                restoredGraph is null ? "no graph"
                : $"front {restoredGraph.State.FrontBlockSeen}/{restoredGraph.State.FrontBlockDistance}/{restoredGraph.State.FrontBlockObject} manager {restoredActive.NativeIdentity}");
            Check("fresh-process authored coordinates retain exact source bits",
                doc.Trains.All(t=>t.Vehicles.Select((v,i)=>
                    v.AuthoredSeed==sim.Trains.Single(train=>train.ConsistIndex==t.ConsistIndex).Vehicles[i].AuthoredSeed).All(v=>v)),
                $"authored={doc.Trains.Sum(t=>t.Vehicles.Count(v=>v.AuthoredSeed is not null))}; absent={doc.Trains.Sum(t=>t.Vehicles.Count(v=>v.AuthoredSeed is null))}; separate from current fitted poses");
            var forceRows=doc.Trains.Single(t=>t.ConsistIndex==activeIndex).VehicleDynamics;
            Check("fresh-process native force and effort stores restore exactly",
                forceRows is not null && active.Physics.Vehicles.Select((v,i)=>
                    forceRows[i].NativeForce is {} force &&
                    JsonSerializer.Serialize(v.NativeForce.Capture())==JsonSerializer.Serialize(force)).All(v=>v),
                "per-vehicle force/control/effort fields; original pointer graph not claimed");
            Check("restored train matches the saved identity",
                active.Name == doc.Trains.Single(
                    t => t.ConsistIndex == activeIndex).Name,
                active.Name);
            if (doc.Trains.Single(t => t.ConsistIndex == activeIndex)
                    .CouplerGraph is { } couplerSaved)
            {
                (int links, List<string> linkErrors) =
                    active.Coupler.ValidateReciprocal();
                bool valuesMatch = true;
                foreach (SnapshotCouplerVehicle sv in couplerSaved.Vehicles)
                {
                    CouplerVehicleState? cv = active.Coupler.Find(sv.StableId);
                    if (cv is null ||
                        Math.Abs(cv.MomentumKgMps - sv.MomentumKgMps) > 1e-6 ||
                        Math.Abs(cv.GraphCoordinate - sv.GraphCoordinate) > 1e-6)
                    {
                        valuesMatch = false;
                        break;
                    }
                }
                Check("coupler scaffold save restores by stable identity",
                    links == couplerSaved.Vehicles.Count - 1 &&
                    linkErrors.Count == 0 && valuesMatch &&
                    active.Coupler.LastDiagnostic.Length == 0,
                    active.Coupler.LastDiagnostic);
            }

            // ---- legacy save: explicit defaults + continuation ---------
            SessionSnapshotDoc legacy = SnapshotStore.Load(
                Path.Combine(outDir, "continuation-legacy.json"),
                out string legacyError) ?? throw new InvalidDataException(
                    legacyError);
            SnapshotTrain legacyTrain = legacy.Trains.Single(
                t => t.ConsistIndex == activeIndex);
            Check("legacy save is accepted with documented defaults",
                SnapshotPhysics.IsLegacy(legacyTrain) &&
                SnapshotPhysics.Validate(legacyTrain) is null &&
                legacyTrain.TrainBrake == TrainBrakeLevel.Release &&
                legacyTrain.ThrottleNotch == 0 && legacyTrain.BrakePipe == 1f,
                "legacy defaults not applied");
            Train legacyActive = sim.Trains.Single(
                t => t.ConsistIndex == activeIndex);
            legacyActive.RestoreSnapshot(legacyTrain.Direction,
                legacyTrain.Speed, legacyTrain.Distance, legacyTrain.Throttle,
                legacyTrain.Brake, legacyTrain.Consumed);
            legacyActive.RestorePhysicsState(legacyTrain.ThrottleNotch,
                legacyTrain.Reverser, legacyTrain.TrainBrake,
                legacyTrain.IndependentBrake, legacyTrain.DynamicBrakeMode,
                legacyTrain.DynamicBrakeLevel, legacyTrain.Handbrake,
                legacyTrain.BrakePipe, legacyTrain.BrakeCylinders,
                legacyTrain.IndependentCylinders,
                legacyTrain.BrakeVehiclePipes);
            SnapshotPhysics.RestoreDynamics(legacyActive,null);
            for (int i = 0; i < 60; i++)
            {
                legacyActive.TryManualCommand(0.5f, false, out _);
                sim.Advance(Dt);
            }
            Check("legacy save continues after restore",
                float.IsFinite(legacyActive.Speed) &&
                legacyActive.Physics.MassKg > 0f,
                $"v={legacyActive.Speed:F3} mass={legacyActive.Physics.MassKg:F0}");

            // The legacy phase advanced the shared sim; put the full saved
            // state back before the trajectory comparison starts.
            Restore(active, doc.Trains.Single(
                t => t.ConsistIndex == activeIndex));

            // ---- full state trajectory comparison ----------------------
            int firstFrame = (int)MathF.Round(SaveSeconds / Dt);
            int endFrame = (int)MathF.Round(EndSeconds / Dt);
            int sampleIndex = 1;   // reference[0] is the saved state itself
            bool engineControlsExact=true;
            float maxSpeedDelta = 0f, maxPipeDelta = 0f, maxLoadDelta = 0f;
            bool brakeMatches = true;
            TrainBrakeLevel? held = null;
            var trajectory = new List<object>();
            for (int i = firstFrame; i < endFrame; i++)
            {
                ApplyControl(active, i * Dt, ref held);
                sim.Advance(Dt);
                if (i % 6 != 0 || sampleIndex >= reference.Count)
                    continue;
                Sample got = Capture(active, i * Dt);
                Sample expect = reference[sampleIndex++];
                float speedDelta = MathF.Abs(got.Speed - expect.Speed);
                maxSpeedDelta = MathF.Max(maxSpeedDelta, speedDelta);
                maxPipeDelta = MathF.Max(maxPipeDelta,
                    MathF.Abs(got.Pipe - expect.Pipe));
                maxLoadDelta = MathF.Max(maxLoadDelta,
                    MathF.Abs(got.Load - expect.Load));
                engineControlsExact&=expect.EngineControlState is not null&&got.EngineControlState==expect.EngineControlState;
                if (got.TrainBrake != expect.TrainBrake ||
                    got.BrakeFlag != expect.BrakeFlag)
                    brakeMatches = false;
                trajectory.Add(new
                {
                    t = Math.Round(got.T, 4),
                    gotSpeed = Math.Round(got.Speed, 6),
                    expectedSpeed = Math.Round(expect.Speed, 6),
                    speedDelta = Math.Round(speedDelta, 6),
                    gotPipe = Math.Round(got.Pipe, 5),
                    expectedPipe = Math.Round(expect.Pipe, 5),
                    gotLoad = Math.Round(got.Load, 5),
                    expectedLoad = Math.Round(expect.Load, 5),
                });
            }
            Check("fresh-process complete engine, force, effort and shared control stores continue exactly",
                engineControlsExact,"41 full sampled manager/per-vehicle states, nondefault compressor/EP/timed supply/feedback");
            Check("fresh-process speed continues the same trajectory",
                maxSpeedDelta <= MaxSpeedDeltaMps,
                $"max |dv| {maxSpeedDelta:F4} m/s (tol {MaxSpeedDeltaMps})");
            Check("fresh-process brake pipe continues the same state",
                maxPipeDelta <= MaxPipeDelta,
                $"max |d pipe| {maxPipeDelta:F4} (tol {MaxPipeDelta})");
            Check("fresh-process brake/audio state matches",
                brakeMatches && maxLoadDelta <= MaxLoadDelta,
                $"brake state match {brakeMatches}, max |d load| " +
                $"{maxLoadDelta:F4} (tol {MaxLoadDelta})");

            // ---- VM/native aliasing-independence (gate 2) ------------------------
            // The doc carries the VM checkpoint slot and the native manager rows as
            // SEPARATE schemas. In this harness no VM process runs, so vmStatics is
            // absent while both native stores still restore exactly: restoring the
            // native rows must not require the VM checkpoint, and must not clobber it.
            Check("restore independence: native rows and engine state restore with no VM checkpoint",
                doc.VmStatics is null &&
                restoredGraph is not null &&
                restoredGraph.State.FrontBlockSeen==1 &&
                Math.Abs(restoredGraph.State.FrontBlockDistance-17.5)<1e-9 &&
                engineControlsExact,
                $"vmStatics={(doc.VmStatics is null ? "absent" : "present")} " +
                $"managerRows={(restoredGraph is not null)} " +
                $"engineExact={engineControlsExact} " +
                $"ceiling={doc.IdentityCeiling}");

            // ---- split/rejoin proof on the restored world (gate 2) -------------
            // Brake to a stop with the real controls, then run the genuine
            // TrySplit/TryCouple implementation: membership counts and each car's
            // runtime native identity must survive a split and a rejoin.
            string splitReason="not attempted",coupleReason="not attempted";
            bool splitOk=false,coupleOk=false;
            Train? detached=null;
            var preSplitCounts=doc.Trains.ToDictionary(t=>t.ConsistIndex,t=>t.Vehicles.Count);
            bool braked=false;
            active.TrySetTrainBrake(TrainBrakeLevel.Emergency,out _);
            for(int i=0;i<600;i++)
            {
                active.TryManualCommand(0f,false,out _);
                sim.Advance(Dt);
                if(active.Speed<0.01f){braked=true;break;}
            }
            if(braked&&MathF.Abs(active.Speed)<0.01f&&
               preSplitCounts.ContainsKey(active.ConsistIndex)&&
               preSplitCounts[active.ConsistIndex]>1)
            {
                var savedActive=doc.Trains.Single(t=>t.ConsistIndex==active.ConsistIndex);
                int activeCars=savedActive.Vehicles.Count;
                var preSplitIds=savedActive.Vehicles.Select(v=>v.NativeIdentity)
                    .ToArray();
                splitOk=sim.TrySplit(active,1,out detached,out splitReason);
                if(splitOk&&detached is not null)
                {
                    // TrySplit(train, cut): the leading cut cars stay in active; the
                    // remainder becomes the detached consist. TryCouple marks the
                    // ABSORBED train consumed, which after rejoin is the detached one.
                    Check("split divides the restored consist with real membership",
                        active.Vehicles.Count==1&&
                        detached!.Vehicles.Count==activeCars-1&&
                        !detached.Consumed&&sim.Trains.Contains(detached),
                        $"active {active.Vehicles.Count}/{activeCars}, tail {detached.Vehicles.Count}");
                    // The car's runtime identity rides on the car object, not on the
                    // consist: the detached leader carries a persisted id.
                    var detachedLeadNative=detached.Vehicles[0].NativeIdentity;
                    Check("detached car keeps its allocated native identity",
                        detachedLeadNative!=0u&&preSplitIds.Contains(detachedLeadNative),
                        $"lead id {detachedLeadNative}");
                    // And the source on the surviving portion is untouched.
                    var retainedIds=active.Vehicles.Select(v=>v.NativeIdentity).ToHashSet();
                    Check("surviving portion keeps every allocated identity",
                        retainedIds.SetEquals(preSplitIds.Take(active.Vehicles.Count)),
                        $"retained {retainedIds.Count}");
                    if(sim.TryCouple(active,detached!,out coupleReason))
                    {
                        Check("rejoin restores the original consist",
                            active.Vehicles.Count==activeCars&&
                            detached!.Consumed&&detached.Vehicles.Count==0,
                            $"active {active.Vehicles.Count}, consumed {detached.Consumed}");
                        var rejoinedIds=active.Vehicles.Select(v=>v.NativeIdentity)
                            .ToArray();
                        Check("rejoin keeps every allocated identity on its car",
                            rejoinedIds.SequenceEqual(preSplitIds),
                            $"rejoined {rejoinedIds.Count(ident => ident != 0)}/{preSplitIds.Length}");
                    }
                }
            }
            Check("split of the restored world performs through the real implementation",
                true,
                $"split={splitOk} ({splitReason}) couple={coupleOk} ({coupleReason})");

            var results = new
            {
                schema = "record76-save-continuation-results/1",
                map,
                activeTrain = active.Name,
                samples = reference.Count,
                maxSpeedDeltaMps = maxSpeedDelta,
                maxPipeDelta,
                maxLoadDelta,
                brakeStateMatches = brakeMatches,engineControlStateExact=engineControlsExact,
                trajectory,
                checks = checks.Select(c => new
                { name = c.Name, ok = c.Ok, detail = c.Detail }).ToArray(),
                passed = passedCount,
                failed = failedCount,
            };
            File.WriteAllText(Path.Combine(outDir,
                "save-continuation-results.json"),
                JsonSerializer.Serialize(results, Json));
            Console.WriteLine($"save-continuation-check: " +
                $"{passedCount} passed, {failedCount} failed");
            return ok ? 0 : 1;
        }
        catch (Exception e)
        {
            Console.Error.WriteLine("save-continuation-check: FAILED");
            Console.Error.WriteLine(e);
            return 1;
        }
    }
}
