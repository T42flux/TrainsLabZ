using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using OpenTK.Mathematics;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

/// <summary>
/// Bounded acceptance runner for the recovered physics (P02-P06). Every case
/// has a simulated-time bound and a wall-clock stall watchdog; results are
/// numeric trajectories written under ja-lab/out/record76/captures. This is
/// prototype/implementation evidence, not native parity.
/// </summary>
public static class PhysicsCheck
{
    private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

    private sealed class Sample
    {
        public double T;
        public float V;
        public float A;
        public double D;
        public float Grade;
        public float Pipe;
        public float Cyl;
        public float Traction;
        public float Brake;
        public float Resistance;
    }

    private sealed class Scenario
    {
        public required string Id;
        public required string Kind;
        public required string Train;
        public int TrainIndex = -1;
        public float Seconds = 60f;
        public float Dt = 1f / 60f;
        public bool Uphill;
        public bool Downhill;
        public int BrakeAfterSeconds = -1;
        public TrainBrakeLevel BrakeLevel = TrainBrakeLevel.Full;
        public int PowerOffAfterSeconds = -1;
        public bool ReverseAfter;
        public bool PushFromStart;
        public bool SplitCouple;
        public bool InterlockCheck;
        public int ReleaseAfterSeconds = -1;
        public float Demand = 1f;
        public string? HitchPattern;
        public List<Sample> Samples = new();
        public Dictionary<string, object> Metrics = new();
        public List<string> Errors = new();
        public double SimSeconds;
        public double WallSeconds;
        public bool Watchdog;
    }

    public static int RunCli(string assetsDir, string outDir, string? mapId)
    {
        Directory.CreateDirectory(outDir);
        var log = new StringBuilder();
        int failures = 0;
        try
        {
            Stopwatch load = Stopwatch.StartNew();
            SceneAssets assets = AssetLoader.Load(assetsDir, mapId);
            List<ResolvedConsist> resolved = ConsistLayout.Resolve(assets.Consists, assets.Meshes);
            TrackNetwork network = TrackNetwork.CreateSimNetwork(assets);
            log.AppendLine($"# physics-check  assets={assetsDir} map={assets.MapName}");
            log.AppendLine($"# catalog: {TrainPhysicsCatalog.SourceDescription}");
            log.AppendLine($"# network: {network.VertexCount} v / {network.EdgeCount} e; " +
                           $"consists {resolved.Count}; load {load.ElapsedMilliseconds} ms");
            Console.WriteLine(log.ToString().TrimEnd());

            var scenarios = BuildScenarios(network, resolved);
            var refinement = RefinementChecks(network, resolved);
            failures += refinement.Count(c => !c.ok);
            var results = new List<object>();
            string persistNote = PersistRoundTrip();
            foreach (Scenario scenario in scenarios)
            {
                // A missing stock profile or a failed scenario must still leave
                // its diagnostics alongside every other attempted trajectory.
                try { RunScenario(network, resolved, scenario); }
                catch (Exception e)
                {
                    scenario.Errors.Add($"{e.GetType().Name}: {e.Message}");
                    scenario.Metrics["exception"] = e.ToString();
                }
                log.AppendLine(Format(scenario));
                Console.WriteLine(Format(scenario).TrimEnd());
                if (scenario.Errors.Count > 0 || scenario.Watchdog)
                    failures++;
                results.Add(new
                {
                    id = scenario.Id,
                    kind = scenario.Kind,
                    train = scenario.Train,
                    trainIndex = scenario.TrainIndex,
                    passed = scenario.Errors.Count == 0 && !scenario.Watchdog,
                    seconds = scenario.Seconds,
                    simulatedSeconds = scenario.SimSeconds,
                    wallSeconds = scenario.WallSeconds,
                    dt = scenario.Dt,
                    watchdog = scenario.Watchdog,
                    errors = scenario.Errors,
                    metrics = scenario.Metrics,
                    samples = scenario.Samples.Select(s => new
                    {
                        t = Math.Round(s.T, 4),
                        v = MathF.Round(s.V, 5),
                        a = MathF.Round(s.A, 5),
                        d = Math.Round(s.D, 4),
                        grade = MathF.Round(s.Grade, 3),
                        pipe = MathF.Round(s.Pipe, 4),
                        cyl = MathF.Round(s.Cyl, 4),
                        traction = MathF.Round(s.Traction, 1),
                        brake = MathF.Round(s.Brake, 1),
                        resistance = MathF.Round(s.Resistance, 1),
                    }).ToArray(),
                });
            }
            string jsonPath = Path.Combine(outDir, "physics-check-results.json");
            var frameRuns = scenarios.Where(s => s.Kind == "integration")
                .ToDictionary(s => s.Id, s => s);
            var integration = new Dictionary<string, object>();
            if (frameRuns.TryGetValue("frame-60hz", out Scenario? reference) &&
                reference.Metrics.TryGetValue("final_v_mps", out object? refVObj) &&
                reference.Metrics.TryGetValue("final_distance_m", out object? refDObj))
            {
                float refV = (float)refVObj;
                double refD = (double)refDObj;
                foreach (var kv in frameRuns)
                {
                    if (kv.Key == "frame-60hz")
                        continue;
                    if (!kv.Value.Metrics.TryGetValue("final_v_mps", out object? vObj) ||
                        !kv.Value.Metrics.TryGetValue("final_distance_m", out object? dObj))
                        continue;
                    float v = (float)vObj;
                    double d = (double)dObj;
                    integration[kv.Key] = new
                    {
                        v_delta_mps = MathF.Abs(v - refV),
                        distance_delta_m = Math.Abs(d - refD),
                        watchdog = kv.Value.Watchdog,
                    };
                }
                integration["reference"] = "frame-60hz";
            }
            File.WriteAllText(jsonPath,
                JsonSerializer.Serialize(new
                {
                    schema = "trainzlab-physics-check/1",
                    catalog = TrainPhysicsCatalog.SourceDescription,
                    generatedUtc = DateTime.UtcNow.ToString("o", Inv),
                    map = assets.MapName,
                    failures,
                    persistenceRoundTrip = persistNote,
                    refinement = refinement.Select(c => new { c.name, c.ok, c.detail }),
                    integrationComparison = integration,
                    scenarios = results,
                }, new JsonSerializerOptions { WriteIndented = true,
                    NumberHandling = JsonNumberHandling.AllowNamedFloatingPointLiterals }));
            File.WriteAllText(Path.Combine(outDir, "physics-check-log.txt"), log.ToString());
            Console.WriteLine($"physics-check: {(failures == 0 ? "OK" : failures + " FAILURES")}; " +
                              $"results {jsonPath}");
            return failures == 0 ? 0 : 1;
        }
        catch (Exception e)
        {
            Console.Error.WriteLine("physics-check: FAILED");
            Console.Error.WriteLine(e);
            File.WriteAllText(Path.Combine(outDir, "physics-check-log.txt"), log + "\n" + e);
            File.WriteAllText(Path.Combine(outDir, "physics-check-results.json"),
                JsonSerializer.Serialize(new
                {
                    schema = "trainzlab-physics-check/1",
                    map = mapId,
                    failures = 1,
                    fatalError = e.ToString(),
                    generatedUtc = DateTime.UtcNow.ToString("o", Inv),
                }, new JsonSerializerOptions { WriteIndented = true }));
            return 2;
        }
    }

    private static List<(string name, bool ok, string detail)> RefinementChecks(
        TrackNetwork network, List<ResolvedConsist> resolved)
    {
        var checks = new List<(string name, bool ok, string detail)>();
        checks.AddRange(NativePhysicsCheck.Run());
        // Fixed samples from original -1:42004213 (930), not normalized
        // max-accel expectations. These distinguish the original 500 kN cab
        // force from the separate 111.2 kN DCC acceleration limit.
        EngineData original = TrainPhysicsCatalog.Engine("-1:42004213")!;
        float standstill = TrainPhysics.SampleForceTable(original.ThrottlePower, 0f, 8f) * 1000f;
        float at44 = TrainPhysics.SampleForceTable(original.ThrottlePower, 4.4f, 8f) * 1000f;
        float fractional = TrainPhysics.SampleForceTable(original.ThrottlePower, 4.4f, 7.5f) * 1000f;
        checks.Add(("original SAR 930 cab force scale and fractional notch",
            MathF.Abs(standstill - 500000f) < 1f && MathF.Abs(at44 - 320000f) < 1f &&
            MathF.Abs(fractional - 310000f) < 1f,
            $"notch 8 at 0/4.4 m/s {standstill:F0}/{at44:F0} N; notch 7.5 {fractional:F0} N"));
        float resistance = TrainPhysics.NativeCabResistanceN(original, 105000f, 10f);
        checks.Add(("original SAR 930 rolling resistance unit chain",
            MathF.Abs(resistance - 1654.7112f) < .01f,
            $"105 t at 10 m/s: {resistance:F4} N"));
        List<(float Speed, float Value)>[] sparse = new List<(float, float)>[9];
        sparse[0] = new() { (0f, 0f) };
        sparse[8] = new() { (0f, 120f), (20f, 40f) };
        checks.Add(("sparse authored rows interpolate and clamp",
            TrainPhysics.SampleForceTable(sparse, 10f, 4f) == 40f &&
            TrainPhysics.SampleForceTable(sparse, 30f, 9f) == 40f &&
            TrainPhysics.SampleForceTable(sparse, -1f, 8f) == 120f &&
            TrainPhysics.QuantizeNativeNotch(.53125f) == 4.25f,
            "mid row 40 kN; upper speed/notch clamp 40 kN; lower speed clamp 120 kN; handle .53125 -> 4.25"));
        TrainSim sim = TrainSim.Build(network, resolved);
        Train train = sim.Trains.First(t => t.Physics.HasTraction);
        train.RestoreSnapshot(-1, 0f, 0, false, false, false);
        train.TrySetReverser(1, out _);
        train.TrySetCabNotch(8, out _);
        TrainPhysics.Step(train, null, .2f);
        float forward = train.Physics.LastTractionN;
        train.RestoreSnapshot(-1, 0f, 0, false, false, false);
        train.TrySetCabNotch(8, out _);
        TrainPhysics.Step(train, null, TrainPhysics.FixedStepSeconds);
        float expectedStart = train.Vehicles.Where(v => v.Spec.Powered && v.Spec.Engine is not null)
            .Sum(v => TrainPhysics.SampleForceTable(v.Spec.Engine!.ThrottlePower, 0f, 8f) * 1000f);
        expectedStart *= .2f; // native default limit .8 x full force, slip multiplier .25
        checks.Add(("live cab solver applies native full-notch wheel slip",
            expectedStart > 0f && MathF.Abs(train.Physics.LastTractionN - expectedStart) < 1f,
            $"applied {train.Physics.LastTractionN:F0} N; authored {expectedStart:F0} N"));
        train.RestoreSnapshot(1, 0f, 0, false, false, false);
        train.TrySetReverser(-1, out _);
        train.TrySetCabNotch(8, out _);
        TrainPhysics.Step(train, null, .2f);
        checks.Add(("cab power works in both travel directions", forward > 0 &&
            train.Physics.LastTractionN > 0 && train.Direction == 1,
            $"forward {forward:F0} N reverse {train.Physics.LastTractionN:F0} N"));

        train.RestoreSnapshot(-1, 5f, 0, false, false, false);
        int before = train.Direction;
        var poses = train.Vehicles.Select(v => v.Pose).ToArray();
        train.Reverse();
        checks.Add(("moving reversal keeps travel direction until stopped",
            train.Direction == before && train.Vehicles.Select(v => v.Pose).SequenceEqual(poses),
            $"direction {before}->{train.Direction}"));

        sim = TrainSim.Build(network, resolved);
        train = sim.Trains.First(t => t.Physics.HasTraction);
        train.Throttle = true;
        train.Advance(1f / 60f, sim);
        train.Throttle = false;
        train.Advance(1f / 60f, sim);
        checks.Add(("keyboard power release removes traction demand",
            train.Physics.ThrottleNotch == 0, $"notch {train.Physics.ThrottleNotch}"));

        train = sim.Trains.First(t => t.Vehicles.Any(v => v.Spec.Powered &&
            v.Spec.Engine?.DynamicBrake.Any(c => c is { Count: > 0 } && c.Any(p => p.Value > 0)) == true));
        train.RestoreSnapshot(train.Direction, 10f, 0, false, false, false);
        // Isolate dynamic effort from the independent authored startup charge.
        foreach (var vehicle in train.Physics.Vehicles)
        {
            vehicle.Air = new PneumaticBrake(vehicle.Spec.Engine);
            vehicle.Air.Cylinder.SetPressure(PneumaticBrake.Atmosphere);
            vehicle.Air.Independent.SetPressure(PneumaticBrake.Atmosphere);
            vehicle.Air.No3.SetPressure(PneumaticBrake.Atmosphere);
        }
        train.TrySetCabNotch(0, out _);
        train.TrySetDynamicBrake(1, 0, out _);
        var initialAir = train.Physics.Vehicles.Select(v => v.Air!.Capture()).ToArray();
        TrainPhysics.Step(train, null, .1f);
        float off = train.Physics.LastBrakeN;
        var offVent = train.Physics.Vehicles.Select(v => v.Air!.VentActivity).ToArray();
        train.RestoreSnapshot(train.Direction, 10f, 0, false, false, false);
        for (int i = 0; i < initialAir.Length; i++)
            train.Physics.Vehicles[i].Air!.Restore(initialAir[i]);
        train.TrySetDynamicBrake(2, 1, out _);
        TrainPhysics.Step(train, null, .1f);
        float on = train.Physics.LastBrakeN;
        checks.Add(("recovered dynamic brake curve retards the train",
            on > off && train.Physics.LastTractionN == 0f,
            $"brake force off {off:F0} N on {on:F0} N"));
        checks.Add(("dynamic braking does not trigger air-brake audio",
            train.Physics.Vehicles.Select((v,i) => Math.Abs(v.Air!.VentActivity-offVent[i])).All(d => d < 1e-8f),
            "atmospheric exhaust matches the identical pneumatic state with dynamic brake off"));
        train.RestoreSnapshot(train.Direction, 10f, 0, false, false, false);
        train.TrySetDynamicBrake(2, .53125f, out _);
        foreach (var vehicle in train.Physics.Vehicles)
        {
            vehicle.Air!.Cylinder.SetPressure(PneumaticBrake.Atmosphere);
            vehicle.Air.Independent.SetPressure(PneumaticBrake.Atmosphere);
        }
        TrainPhysics.Step(train, null, TrainPhysics.FixedStepSeconds);
        float expectedDynamic = train.Vehicles.Where(v => v.Spec.Powered && v.Spec.Engine is not null)
            .Sum(v => TrainPhysics.SampleForceTable(v.Spec.Engine!.DynamicBrake, 10f, 4.25f) * 1000f);
        // Isolate the dynamic contribution using this step's pneumatic force.
        // Resetting cylinders alone does not clear No3/pipe state, so the
        // valve update can legitimately reapply air braking during this step.
        float appliedDynamic = train.Physics.LastBrakeN - train.Physics.LastPneumaticBrakeN;
        checks.Add(("live dynamic brake uses fractional original force",
            expectedDynamic > 0f && MathF.Abs(appliedDynamic - expectedDynamic) < 1f,
            $"dynamic {appliedDynamic:F0} N; authored {expectedDynamic:F0} N; pneumatic {train.Physics.LastPneumaticBrakeN:F0} N"));
        checks.AddRange(CoupledPerCarChecks(network, resolved));
        foreach (var check in checks)
            Console.WriteLine($"refinement: {(check.ok ? "PASS" : "FAIL")} {check.name}: {check.detail}");
        return checks;
    }

    /// <summary>P3-COUPLED acceptance: per-car DCC orchestration. Native order
    /// for one powered car is EngineControls::update 0x8970f0: wrapper
    /// gradient read 0x897134 (0x51e578) -> physics slot 2 with dt at
    /// 0x89715c (DCC 0x89b710) -> wrapper slot 4 at 0x89717c (0x51e59c) ->
    /// physics slot 3 with dt float at 0x8971a4 (controller 0x89b9c0) ->
    /// physics slot 5 with dt double at 0x8971c8 (apply 0x89b698).
    /// Train::UpdatePhysics 0x46fa78 additionally drives the car array at
    /// train+0x8b8 with slots 0x10/0x14/0x20 (0x470d74/0x470d9c/0x47062c).
    /// These checks pin the ported contract: one controller per powered car
    /// (own handle, load, mass and authored limits), mass-weighted
    /// aggregation, facing-independent longitudinal traction, coasting,
    /// exactly-once gravity and a per-car pneumatic stop.</summary>
    private static List<(string name, bool ok, string detail)> CoupledPerCarChecks(
        TrackNetwork network, List<ResolvedConsist> resolved)
    {
        var checks = new List<(string, bool, string)>();

        static void ResetAir(Train t)
        {
            foreach (VehiclePhysicsState v in t.Physics.Vehicles)
            {
                v.Air = new PneumaticBrake(v.Spec.Engine);
                v.Air.Cylinder.SetPressure(PneumaticBrake.Atmosphere);
                v.Air.Independent.SetPressure(PneumaticBrake.Atmosphere);
                v.Air.No3.SetPressure(PneumaticBrake.Atmosphere);
                v.Air.No4.SetPressure(PneumaticBrake.Atmosphere);
                v.DccLoad = 1;
            }
        }

        static float RunFor(Train t, float need)
        {
            foreach (TrainVehicle v in t.Vehicles)
                need += v.Length + 2f;
            return need;
        }

        TrainSim multiSim = TrainSim.Build(network, resolved);
        Train? multi = multiSim.Trains.FirstOrDefault(t =>
            t.Vehicles.Count(v => v.Spec.Powered && v.Spec.Engine is not null) >= 2);
        if (multi is null)
        {
            checks.Add(("coupled multi-engine consist present", false,
                "no resolved consist has two powered cars"));
        }
        else
        {
            bool located = FindRun(network, RunFor(multi, 200f), false, false,
                out TrackPose start, out _);
            if (!located)
            {
                checks.Add(("coupled per-car controller split matches powered-car count", false,
                    "no level run long enough"));
            }
            else
            {
                multi.PlaceFrontAt(start);
                List<VehiclePhysicsState> powered = multi.Physics.Vehicles
                    .Where(v => v.Spec.Powered && v.Spec.Engine is not null).ToList();
                float demand = multi.MaxSpeedMps * .5f;
                float speedA, tractionA;
                ResetAir(multi);
                multi.TrySetTrainBrake(TrainBrakeLevel.Release, out _);
                multi.RestoreSnapshot(1, 5f, 0, false, false, false);
                TrainPhysics.Step(multi, demand, .1f);
                float perCarSum = multi.Physics.LastPerCarTractionN.Sum();
                checks.Add(("coupled per-car controller split matches powered-car count",
                    multi.Physics.LastPerCarTractionN.Count == powered.Count &&
                    powered.Count >= 2 &&
                    MathF.Abs(perCarSum - multi.Physics.LastTractionN) < 1f,
                    $"per-car {multi.Physics.LastPerCarTractionN.Count} of {powered.Count} powered; " +
                    $"sum {perCarSum:F1} N vs last traction {multi.Physics.LastTractionN:F1} N"));
                checks.Add(("coupled multi-engine handles and loads are per car",
                    powered.All(v => double.IsFinite(v.DccLoad) && v.DccLoad >= 1 &&
                        v.Air!.DccHandle > 0f),
                    string.Join("; ", powered.Select(v =>
                        $"{v.Spec.Source} handle {v.Air!.DccHandle:F3} load {v.DccLoad:F3}"))));
                bool limitsDiffer = powered.Select(v => v.Spec.Engine!.MaxAccelN)
                    .Distinct().Count() > 1;
                bool contributionsDiffer = multi.Physics.LastPerCarTractionN
                    .Distinct().Count() > 1;
                checks.Add(("coupled multi-engine contributions follow authored limits",
                    !limitsDiffer || contributionsDiffer,
                    $"limits differ {limitsDiffer}; per-car N " +
                    string.Join(',', multi.Physics.LastPerCarTractionN.Select(f => $"{f:F0}"))));
                speedA = multi.Speed; tractionA = multi.Physics.LastTractionN;

                // Opposite-facing engine: the native controller reads the
                // train-level reverser (manager+8 via 0x896120); a car's facing
                // bit must not flip the traction sign in the travel frame.
                TrainVehicle flip = multi.Vehicles.First(v => v.Spec.Powered);
                int flipIndex=multi.Vehicles.IndexOf(flip);
                var flipped=new TrainVehicle{Name=flip.Name,Length=flip.Length,
                    Reversed=!flip.Reversed,Pose=flip.Pose,Spec=flip.Spec,Dynamics=flip.Dynamics,
                    SourceConsistIndex=flip.SourceConsistIndex,SourceVehicleIndex=flip.SourceVehicleIndex,
                    // Keep world contact positions unchanged to isolate the
                    // controller's facing convention on asymmetric stock.
                    ContactFrontZ=-flip.ContactRearZ,ContactRearZ=-flip.ContactFrontZ};
                multi.Vehicles[flipIndex]=flipped;
                ResetAir(multi);
                multi.RestoreSnapshot(1, 5f, 0, false, false, false);
                TrainPhysics.Step(multi, demand, .1f);
                checks.Add(("coupled opposite-facing engine keeps train-frame traction",
                    MathF.Abs(multi.Speed - speedA) < 1e-5f &&
                    MathF.Abs(multi.Physics.LastTractionN - tractionA) < 1e-2f,
                    $"facing {flipped.Reversed}: v {multi.Speed:F6} vs {speedA:F6}, " +
                    $"traction {multi.Physics.LastTractionN:F3} vs {tractionA:F3} N"));
                multi.Vehicles[flipIndex]=flip;

                // Coasting: demand 0 decays every car's handle; no car may add
                // positive traction, and the consist must decelerate.
                ResetAir(multi);
                multi.RestoreSnapshot(1, 10f, 0, false, false, false);
                TrainPhysics.Step(multi, 0f, .1f);
                checks.Add(("coupled coasting retards with per-car handles at zero",
                    multi.Speed < 10f && multi.Physics.LastPerCarTractionN.All(f => f <= 0f) &&
                    powered.All(v => v.Air!.DccHandle == 0f),
                    $"v {multi.Speed:F4} m/s; per-car N " +
                    string.Join(',', multi.Physics.LastPerCarTractionN.Select(f => $"{f:F0}"))));
            }
        }

        // A cab-mode run can retain startup pneumatic force even at notch 0.
        // Compare independent, identical initial states on straight level and
        // inclined fixture tracks instead of reconstructing Integrate's force
        // sum. The only changed input is rail inclination. Actual route stock,
        // contact spans, facing and pneumatic updates are retained in both.
        Train? gradeStock = TrainSim.Build(network, resolved).Trains.FirstOrDefault(t =>
            t.Physics.HasTraction && t.Vehicles.Count > 1);
        if (gradeStock is null)
            checks.Add(("coupled grade applies exactly once per car", false,
                "no powered multi-car route stock for the paired grade fixture"));
        else
        {
            foreach (int direction in new[] { -1, 1 })
            foreach (float inclination in new[] { -.01f, .01f })
            {
                Train level = GradeFixture(gradeStock, 0f, direction);
                Train hill = GradeFixture(gradeStock, inclination, direction);
                ResetAir(level);
                ResetAir(hill);
                const float initialSpeed = 5f;
                const float dt = 1f / 120f;
                TrainPhysics.Step(level, null, dt);
                TrainPhysics.Step(hill, null, dt);
                // Native realistic gravity uses 9.8 m/s2. This independent
                // inclination invariant detects zero/doubled gravity without
                // reading the implementation's aggregate gravity as the oracle.
                float expectedDelta = -9.8f * inclination * direction;
                float actualDelta = hill.Physics.LastAccel - level.Physics.LastAccel;
                float velocityDelta = ((hill.Speed - initialSpeed) -
                    (level.Speed - initialSpeed)) / dt;
                bool sameOtherForces =
                    MathF.Abs(hill.Physics.LastTractionN - level.Physics.LastTractionN) < 1f &&
                    MathF.Abs(hill.Physics.LastBrakeN - level.Physics.LastBrakeN) < 1f &&
                    MathF.Abs(hill.Physics.LastResistanceN - level.Physics.LastResistanceN) < 1f;
                bool everyCar = hill.Physics.Vehicles.Select((v, i) =>
                    MathF.Abs((v.GradeN - level.Physics.Vehicles[i].GradeN) /
                        MathF.Max(v.Spec.MassKg, 1f) - expectedDelta) < 1e-3f).All(ok => ok);
                float perCarGrade = hill.Physics.Vehicles.Sum(v => v.GradeN);
                checks.Add(($"coupled grade applies exactly once per car dir={direction} slope={inclination:F2}",
                    sameOtherForces && everyCar &&
                    MathF.Abs(perCarGrade - hill.Physics.LastGradeN) < 1f &&
                    MathF.Abs(actualDelta - expectedDelta) < 1e-3f &&
                    MathF.Abs(velocityDelta - expectedDelta) < 1e-3f,
                    $"paired fixture stock {gradeStock.Name}; cars {hill.Vehicles.Count}; " +
                    $"delta accel {actualDelta:F6}, speed-derived {velocityDelta:F6}, " +
                    $"expected {expectedDelta:F6} m/s2; same nongravity forces {sameOtherForces}; " +
                    $"per-car invariant {everyCar}; level/hill brake " +
                    $"{level.Physics.LastBrakeN:F1}/{hill.Physics.LastBrakeN:F1} N"));
            }
        }

        // Per-car pneumatic stop: full train brake from 10 m/s must charge each
        // car's own cylinder and bring the consist to rest. Use the first
        // powered consist, matching the existing p04 service-brake scenario.
        TrainSim stopSim = TrainSim.Build(network, resolved);
        Train stopTrain = stopSim.Trains.First(t => t.Physics.HasTraction);
        if (FindRun(network, RunFor(stopTrain, 200f), false, false,
                out TrackPose flatStart, out _))
        {
            stopTrain.PlaceFrontAt(flatStart);
            ResetAir(stopTrain);
            stopTrain.TrySetTrainBrake(TrainBrakeLevel.Full, out _);
            stopTrain.RestoreSnapshot(1, 10f, 0, false, false, false);
            float maxCylinder = 0f;
            int validCylinders = stopTrain.Physics.Vehicles.Count(v => v.Air!.Cylinder.Valid);
            bool stopped = false;
            for (int i = 0; i < 3600; i++)
            {
                TrainPhysics.Step(stopTrain, null, 1f / 60f);
                maxCylinder = MathF.Max(maxCylinder,
                    stopTrain.Physics.Vehicles.Max(v => v.Cylinder));
                if (stopTrain.Speed <= 0.01f)
                {
                    stopped = true;
                    break;
                }
            }
            // Only authored stock with a positive cylinder volume may charge;
            // zero-volume stock stays at atmosphere (no fabricated pressure).
            checks.Add(("coupled pneumatic stop charges per-car cylinders",
                stopped && maxCylinder > .05f && stopTrain.Speed >= 0f &&
                stopTrain.Physics.Vehicles.All(v => !v.Air!.Cylinder.Valid ||
                    (v.Air.Cylinder.Pressure > PneumaticBrake.Atmosphere &&
                     v.Air.Cylinder.Amount > 0)),
                $"stopped {stopped} at {stopTrain.Speed:F4} m/s; max cylinder {maxCylinder:F3}; " +
                $"valid cylinders {validCylinders}/{stopTrain.Physics.Vehicles.Count}; " +
                $"final per-car [{(stopTrain.Physics.Vehicles.Count > 0 ? string.Join(',', stopTrain.Physics.Vehicles.Select(v => v.Cylinder.ToString("F4"))) : "")}]; " +
                $"distance {Math.Abs(stopTrain.Distance):F1} m"));
        }
        else
        {
            checks.Add(("coupled pneumatic stop charges per-car cylinders", false,
                "no level run long enough"));
        }
        return checks;
    }

    private static Train GradeFixture(Train stock, float inclination, int direction)
    {
        const float length = 10000f;
        var network = new TrackNetwork(new TrackData
        {
            Vertices = new[] { 0f, 0f, 0f, 0f, length * inclination,
                length * MathF.Sqrt(1f - inclination * inclination) },
            Edges = new uint[] { 0, 1 },
            Junctions = Array.Empty<uint>(),
        }, smoothSampling: false);
        var train = new Train(network)
        {
            Name = stock.Name,
            ConsistIndex = stock.ConsistIndex,
            BindReconstructionError = 0f,
            BindProjectionError = 0f,
            Vehicles = stock.Vehicles.Select(v => new TrainVehicle
            {
                Name = v.Name, Length = v.Length, Reversed = v.Reversed, Spec = v.Spec,
                SourceConsistIndex = v.SourceConsistIndex, SourceVehicleIndex = v.SourceVehicleIndex,
                ContactFrontZ = v.ContactFrontZ, ContactRearZ = v.ContactRearZ,
            }).ToList(),
        };
        train.RestoreSnapshot(direction, 5f, 0, false, false, false);
        train.PlaceFrontAt(new TrackPose { Edge = 0, S = length / 2f, Dir = 1 });
        return train;
    }

    private static List<Scenario> BuildScenarios(TrackNetwork network, List<ResolvedConsist> resolved)
    {
        // Select actual bound route stock by the property being exercised.
        // Keep the required role even when absent, so RunScenario reports a
        // failing profile instead of silently dropping a case or using index -1.
        List<Train> stock = TrainSim.Build(network, resolved).Trains;
        var powered = stock.Where(t => t.Physics.HasTraction).ToList();
        Train? light = powered.OrderBy(t => t.Physics.MassKg).FirstOrDefault();
        var rakes = powered.Where(t => t.Vehicles.Count > 1 &&
            t.Vehicles.Any(v => !v.Spec.Powered)).ToList();
        Train? loaded = rakes.OrderByDescending(t => t.Physics.MassKg).FirstOrDefault();
        Train? longest = rakes.OrderByDescending(t => t.Vehicles.Sum(v => v.Length)).FirstOrDefault();
        Train? unpowered = stock.Where(t => t.Physics.PoweredCount == 0 && t.Vehicles.Count > 0)
            .OrderByDescending(t => t.Vehicles.Count).FirstOrDefault();
        var scenarios = new List<Scenario>();
        void Add(string id, string kind, Train? chosen, string role, float seconds = 60f,
            Action<Scenario>? configure = null)
        {
            var scenario = new Scenario { Id = id, Kind = kind, Train = chosen?.Name ?? role,
                TrainIndex = chosen?.ConsistIndex ?? -1, Seconds = seconds };
            scenario.Metrics["stock_role"] = role;
            scenario.Metrics["route_stock_count"] = stock.Count;
            if (chosen is not null)
            {
                scenario.Metrics["selected_mass_kg"] = chosen.Physics.MassKg;
                scenario.Metrics["selected_powered_count"] = chosen.Physics.PoweredCount;
                scenario.Metrics["selected_vehicles"] = chosen.Vehicles.Count;
                scenario.Metrics["selected_length_m"] = chosen.Vehicles.Sum(v => v.Length);
                scenario.Metrics["selected_vehicle_keys"] = chosen.Vehicles.Select(v => v.SourceKey).ToArray();
            }
            configure?.Invoke(scenario);
            scenarios.Add(scenario);
        }
        const string lightRole = "lowest-mass powered route consist";
        const string loadedRole = "highest-mass powered route rake with unpowered cars";
        Add("level-accel", "p03", light, lightRole);
        Add("coast-down", "p03", light, lightRole, 150f, s => s.PowerOffAfterSeconds = 30);
        Add("grade-uphill", "p03", light, lightRole, 90f, s => s.Uphill = true);
        Add("grade-downhill", "p03", light, lightRole, 90f, s => s.Downhill = true);
        Add("long-consist-grade", "p03", longest, "longest powered route rake with unpowered cars",
            90f, s => s.Uphill = true);
        Add("light-consist", "p03", light, lightRole);
        Add("loaded-consist", "p03", loaded, loadedRole);
        Add("unpowered-rake", "p06", unpowered, "unpowered route stock", 30f);
        Add("service-brake", "p04", light, lightRole, 75f, s => s.BrakeAfterSeconds = 25);
        Add("emergency-brake", "p04", light, lightRole, 75f,
            s => { s.BrakeAfterSeconds = 25; s.BrakeLevel = TrainBrakeLevel.Emergency; });
        Add("stop-on-grade", "p04", light, lightRole, 90f,
            s => { s.Uphill = true; s.BrakeAfterSeconds = 20; });
        Add("brake-interlock", "p04", light, lightRole, 70f,
            s => { s.Uphill = true; s.BrakeAfterSeconds = 10;
                s.InterlockCheck = true; s.ReleaseAfterSeconds = 40; });
        Add("reversal-while-moving", "p04", light, lightRole, 90f, s => s.ReverseAfter = true);
        Add("split-couple", "p06", loaded, loadedRole, 5f, s => s.SplitCouple = true);
        Add("push-rake", "p06", loaded, loadedRole, 60f, s => s.PushFromStart = true);
        Add("frame-15hz", "integration", light, lightRole, 60f, s => s.Dt = 1f / 15f);
        Add("frame-30hz", "integration", light, lightRole, 60f, s => s.Dt = 1f / 30f);
        Add("frame-60hz", "integration", light, lightRole, 60f, s => s.Dt = 1f / 60f);
        Add("frame-144hz", "integration", light, lightRole, 60f, s => s.Dt = 1f / 144f);
        Add("frame-hitch", "integration", light, lightRole, 60f, s => s.HitchPattern = "hitch");
        Add("fixed-step-replay", "integration", light, lightRole, 60f, s => s.Dt = 1f / 120f);
        return scenarios;
    }

    private static void RunScenario(TrackNetwork network, List<ResolvedConsist> resolved,
        Scenario scenario)
    {
        if (scenario.TrainIndex < 0 || scenario.TrainIndex >= resolved.Count)
        {
            scenario.Errors.Add($"required stock unavailable: {scenario.Metrics.GetValueOrDefault("stock_role")}; " +
                $"route has {resolved.Count} resolved consists");
            return;
        }
        TrainSim sim = TrainSim.Build(network, resolved, scenario.TrainIndex);
        if (sim.Trains.Count != 1)
        {
            scenario.Errors.Add($"stock binding produced {sim.Trains.Count} trains for index {scenario.TrainIndex}");
            return;
        }
        Train train = sim.Trains[0];
        scenario.Train = train.Name;
        // Choose a start run: a long enough line for the whole rake with the
        // requested gradient profile, not a short stub (buffers would stop the
        // test before it measures anything).
        float need = 200f;
        foreach (TrainVehicle v in train.Vehicles)
            need += v.Length + 2f;
        bool located = FindRun(network, need, scenario.Uphill, scenario.Downhill,
            out TrackPose start, out float avgPermille);
        if (!located)
        {
            scenario.Errors.Add("no track run long enough for the requested profile");
            return;
        }
        int direction = 1;
        train.PlaceFrontAt(start);
        train.RestoreSnapshot(direction, 0f, 0d, false, false, false);
        scenario.Metrics["avg_grade_permille"] = avgPermille;
        train.VmDccThrottle = scenario.Demand;
        train.Throttle = scenario.Demand != 0f;
        if (scenario.PushFromStart)
        {
            // Loco at the rear pushing the rake: reversing the consist's travel
            // direction leaves the physical vehicles where they are, so the
            // powered cars now trail the rake and push it.
            train.Reverse();
            train.TrySetReverser(-1, out _);
        }

        // Split/couple case is structural: exercise both operations and check
        // mass/traction recompute, then verify the identity list round-trips.
        if (scenario.SplitCouple)
        {
            float massBefore = train.Physics.MassKg;
            float tractionBefore = train.Physics.TractiveLimitN;
            string[] identityBefore = train.Vehicles.Select(v => v.SourceKey).ToArray();
            int countBefore = train.Vehicles.Count;
            bool split = sim.TrySplit(train, countBefore / 2, out Train? detached, out string splitReason);
            bool coupled = false;
            string coupleReason = "not attempted";
            if (split && detached is not null)
            {
                float detachedMass = detached.Physics.MassKg;
                coupled = sim.TryCouple(train, detached, out coupleReason);
                scenario.Metrics["detached_mass_kg"] = detachedMass;
            }
            scenario.Metrics["split"] = split;
            scenario.Metrics["split_reason"] = splitReason;
            scenario.Metrics["couple"] = coupled;
            scenario.Metrics["couple_reason"] = coupleReason;
            scenario.Metrics["mass_before_kg"] = massBefore;
            scenario.Metrics["mass_after_kg"] = train.Physics.MassKg;
            scenario.Metrics["vehicles_before"] = countBefore;
            scenario.Metrics["vehicles_after"] = train.Vehicles.Count;
            scenario.Metrics["identity_preserved"] =
                identityBefore.SequenceEqual(train.Vehicles.Select(v => v.SourceKey));
            scenario.Metrics["tractive_limit_before_n"] = tractionBefore;
            scenario.Metrics["tractive_limit_after_n"] = train.Physics.TractiveLimitN;
            if (!split || !coupled ||
                MathF.Abs(train.Physics.MassKg - massBefore) > 1f ||
                MathF.Abs(train.Physics.TractiveLimitN - tractionBefore) > 1f ||
                !identityBefore.SequenceEqual(train.Vehicles.Select(v => v.SourceKey)) ||
                train.Vehicles.Count != countBefore)
                scenario.Errors.Add("split/couple did not preserve consist mass/identity");
            return;
        }

        double splitDistance = -1;
        var watch = Stopwatch.StartNew();
        bool reversed = false;
        bool brakeApplied = false;
        float hitchAccumulator = 0f;
        float simConsumed = 0f;
        int maxSteps = Math.Max(1, (int)MathF.Round(scenario.Seconds / scenario.Dt) * 2 + 16);
        for (int step = 0; step < maxSteps && simConsumed < scenario.Seconds; step++)
        {
            float dt = scenario.Dt;
            if (scenario.HitchPattern == "hitch")
            {
                // 1 in 8 frames behaves like a ~83 ms stall; the loop stops on
                // consumed simulated time so every run covers the same span.
                hitchAccumulator += scenario.Dt;
                dt = step % 8 == 0 ? 0.10f : scenario.Dt;
            }
            simConsumed += dt;
            float simT = simConsumed;
            if (scenario.PowerOffAfterSeconds > 0 && !brakeApplied &&
                simT >= scenario.PowerOffAfterSeconds)
            {
                train.VmDccThrottle = 0f;
                train.Throttle = false;
                train.Physics.ThrottleNotch = 0;
                brakeApplied = true;
            }
            if (scenario.BrakeAfterSeconds > 0 && !brakeApplied &&
                simT >= scenario.BrakeAfterSeconds)
            {
                train.TrySetTrainBrake(scenario.BrakeLevel, out _);
                train.VmDccThrottle = 0f;
                train.Throttle = false;
                brakeApplied = true;
                if (scenario.InterlockCheck)
                {
                    bool refused = !train.TryManualCommand(0.5f, false, out string why);
                    scenario.Metrics["interlock_refused"] = refused;
                    scenario.Metrics["interlock_reason"] = why;
                }
            }
            if (scenario.ReleaseAfterSeconds > 0 && brakeApplied &&
                simT >= scenario.ReleaseAfterSeconds && scenario.InterlockCheck)
            {
                train.TrySetTrainBrake(TrainBrakeLevel.Release, out _);
                bool accepted = train.TryManualCommand(1f, false, out string why);
                scenario.Metrics["release_accepted"] = accepted;
                scenario.Metrics["release_reason"] = why;
                scenario.ReleaseAfterSeconds = -1;
                train.Throttle = true;
            }
            if (scenario.ReverseAfter && !reversed && simT >= 25f)
            {
                train.Reverse();
                train.TrySetReverser(-1, out _);
                train.VmDccThrottle = scenario.Demand;
                reversed = true;
                splitDistance = train.Distance;
            }
            sim.Advance(dt);
            if (watch.Elapsed.TotalSeconds > 120)
            {
                scenario.Watchdog = true;
                scenario.Errors.Add($"watchdog: wall clock exceeded at step {step}");
                break;
            }
            if (!float.IsFinite(train.Speed) || !float.IsFinite((float)train.Distance))
            {
                scenario.Errors.Add($"NaN/Inf state at t={simT:F2}");
                break;
            }
            if (step % 6 == 0 || simConsumed >= scenario.Seconds)
                scenario.Samples.Add(Take(train, simT));
        }
        scenario.SimSeconds = simConsumed;
        scenario.WallSeconds = watch.Elapsed.TotalSeconds;
        float cyl = train.Physics.Vehicles.Count > 0
            ? train.Physics.Vehicles.Average(v => v.Cylinder) : 0f;
        scenario.Metrics["final_v_mps"] = train.Speed;
        scenario.Metrics["final_distance_m"] = train.Distance;
        scenario.Metrics["final_cylinder_avg"] = cyl;
        scenario.Metrics["final_pipe"] = train.Physics.Pipe;
        scenario.Metrics["mass_kg"] = train.Physics.MassKg;
        scenario.Metrics["tractive_limit_n"] = train.Physics.TractiveLimitN;
        scenario.Metrics["brake_force_full_n"] = train.Physics.BrakeForceFullN;
        scenario.Metrics["max_speed_mps"] = train.MaxSpeedMps;
        scenario.Metrics["powered_count"] = train.Physics.PoweredCount;
        scenario.Metrics["vehicles"] = train.Vehicles.Count;
        scenario.Metrics["blocked_frames"] = train.BlockedFrames;
        scenario.Metrics["max_v_mps"] = scenario.Samples.Count > 0 ? scenario.Samples.Max(s => s.V) : 0f;
        scenario.Metrics["max_abs_distance_m"] = scenario.Samples.Count > 0
            ? scenario.Samples.Max(s => Math.Abs(s.D)) : 0d;
        scenario.Metrics["hold_reason"] = train.HoldReason(sim);
        scenario.Metrics["front_edge"] = train.FrontPose.Edge;
        scenario.Metrics["front_s"] = train.FrontPose.S;
        scenario.Metrics["coupler_stress_min_n"] =
            train.Physics.Vehicles.Count > 0 ? train.Physics.Vehicles.Min(v => v.CouplerStressN) : 0f;
        scenario.Metrics["coupler_stress_max_n"] =
            train.Physics.Vehicles.Count > 0 ? train.Physics.Vehicles.Max(v => v.CouplerStressN) : 0f;
        scenario.Metrics["grade_min_permille"] = train.Physics.Vehicles.Min(v => v.GradientPermille);
        scenario.Metrics["grade_max_permille"] = train.Physics.Vehicles.Max(v => v.GradientPermille);
        if (scenario.Kind == "p03")
            scenario.Metrics["specific_accel_mps2"] =
                train.Physics.MassKg > 0f
                    ? train.Physics.TractiveLimitN / train.Physics.MassKg
                    : 0f;
        if (scenario.ReverseAfter && reversed)
        {
            scenario.Metrics["distance_at_reversal_m"] = splitDistance;
            scenario.Metrics["distance_after_reversal_m"] = train.Distance - splitDistance;
        }
        if (brakeApplied)
        {
            var brakeStart = scenario.Samples.FirstOrDefault(s => s.T >= scenario.BrakeAfterSeconds);
            float vAt = brakeStart?.V ?? 0f;
            double dAt = brakeStart?.D ?? 0d;
            float minV = 0f;
            double stopDistance = 0;
            foreach (Sample s in scenario.Samples)
            {
                if (s.T >= scenario.BrakeAfterSeconds && s.V > 0.05f)
                {
                    minV = s.V;
                    stopDistance = Math.Abs(s.D - dAt);
                }
            }
            scenario.Metrics["brake_start_v_mps"] = vAt;
            scenario.Metrics["stop_distance_m"] = stopDistance;
            scenario.Metrics["last_moving_v_mps"] = minV;
        }
        // Bounded postconditions: no NaN, no teleport (distance within speed
    // bound), no negative speed.
        if (train.Speed < 0f)
            scenario.Errors.Add("negative speed");
        if (train.Physics.HasTraction &&
            (!scenario.Samples.Any(s => s.V > .1f) || !scenario.Samples.Any(s => Math.Abs(s.D) > 1d)))
            scenario.Errors.Add("powered trajectory did not demonstrate motion (>0.1 m/s and >1 m)");
        if (scenario.Id == "unpowered-rake" &&
            (train.Physics.PoweredCount != 0 || scenario.Samples.Any(s => MathF.Abs(s.Traction) > 1f)))
            scenario.Errors.Add("unpowered stock produced traction");
        if (scenario.InterlockCheck &&
            (!Equals(scenario.Metrics.GetValueOrDefault("interlock_refused"), true) ||
             !Equals(scenario.Metrics.GetValueOrDefault("release_accepted"), true)))
            scenario.Errors.Add("brake interlock did not refuse applied power and accept release");
        double distance = Math.Abs(train.Distance);
        if (distance > scenario.Seconds * (train.MaxSpeedMps * 2f + 5f))
            scenario.Errors.Add($"distance {distance:F1} m exceeds the bounded envelope");
    }

    /// <summary>Round-trip the additive P03-P06 snapshot fields through the
    /// real save serializer to prove old/new save schema handling without
    /// touching a user save.</summary>
    private static string PersistRoundTrip()
    {
        var saved = new SnapshotTrain
        {
            Name = "physics-persistence-probe",
            Direction = 1,
            Speed = 7.5f,
            Distance = 42.5,
            ThrottleNotch = 6,
            Reverser = -1,
            TrainBrake = TrainBrakeLevel.Partial,
            IndependentBrake = 0.4f,
            DynamicBrakeMode = 2,
            DynamicBrakeLevel = 0.7f,
            Handbrake = false,
            BrakePipe = 0.55f,
            BrakeCylinders = new[] { 0.1f, 0.5f, 0.9f },
            PhysicsVersion = 1,
        };
        string json = JsonSerializer.Serialize(saved, SessionSnapshotDoc.Json);
        SnapshotTrain? back = JsonSerializer.Deserialize<SnapshotTrain>(json,
            SessionSnapshotDoc.Json);
        bool ok = back is not null && back.ThrottleNotch == 6 && back.Reverser == -1 &&
                  back.TrainBrake == TrainBrakeLevel.Partial &&
                  MathF.Abs(back.BrakePipe - 0.55f) < 1e-5f &&
                  back.BrakeCylinders is { Length: 3 } &&
                  MathF.Abs(back.BrakeCylinders[2] - 0.9f) < 1e-5f;
        // Old saves lack the fields entirely: they must deserialize to the
        // documented defaults (release, charged pipe, idle notch).
        SnapshotTrain? legacy = JsonSerializer.Deserialize<SnapshotTrain>(
            "{\"name\":\"legacy\"}", SessionSnapshotDoc.Json);
        bool legacyOk = legacy is not null && legacy.ThrottleNotch == 0 &&
                        legacy.Reverser == 1 &&
                        legacy.TrainBrake == TrainBrakeLevel.Release &&
                        legacy.BrakePipe == 1f && legacy.BrakeCylinders is null;
        return $"roundTrip={ok} legacyDefaults={legacyOk}";
    }

    private static Sample Take(Train train, double t) => new()
    {
        T = t,
        V = train.Speed,
        A = train.Physics.LastAccel,
        D = train.Distance,
        Grade = train.Physics.LastGradientPermille,
        Pipe = train.Physics.Pipe,
        Cyl = train.Physics.Vehicles.Count > 0
            ? train.Physics.Vehicles.Average(v => v.Cylinder) : 0f,
        Traction = train.Physics.LastTractionN,
        Brake = train.Physics.LastBrakeN,
        Resistance = train.Physics.LastResistanceN,
    };

    private static string Format(Scenario s)
    {
        var sb = new StringBuilder();
        sb.AppendLine($"[{s.Kind}] {s.Id}: {s.Train} dt {s.Dt:F5} sim {s.Seconds:F0}s " +
                      $"wall {s.WallSeconds:F2}s");
        sb.Append($"  final v {s.Metrics.GetValueOrDefault("final_v_mps", 0f):F3} m/s, " +
                  $"dist {s.Metrics.GetValueOrDefault("final_distance_m", 0d):F1} m, " +
                  $"mass {s.Metrics.GetValueOrDefault("mass_kg", 0f):F0} kg, " +
                  $"tractive {s.Metrics.GetValueOrDefault("tractive_limit_n", 0f):F0} N, " +
                  $"brake {s.Metrics.GetValueOrDefault("brake_force_full_n", 0f):F0} N, " +
                  $"grade [{s.Metrics.GetValueOrDefault("grade_min_permille", 0f):F2}," +
                  $"{s.Metrics.GetValueOrDefault("grade_max_permille", 0f):F2}]‰");
        if (s.Metrics.ContainsKey("stop_distance_m"))
            sb.Append($", stop-dist {s.Metrics["stop_distance_m"]:F1} m");
        foreach (var kv in s.Metrics)
            if (kv.Key.EndsWith("_reason", StringComparison.Ordinal) ||
                kv.Key is "split" or "couple" or "powered_count" or "vehicles" or
                "distance_at_reversal_m" or "distance_after_reversal_m" or
                "interlock_refused" or "release_accepted" or "hold_reason")
                sb.Append($", {kv.Key}={kv.Value}");
        if (s.Errors.Count > 0)
            sb.Append("  ERRORS: " + string.Join("; ", s.Errors));
        return sb.ToString();
    }

    /// <summary>Find a continuous straightest-walk run of at least
    /// <paramref name="need"/> metres whose average gradient matches the case:
    /// level (|avg| &lt;= 2 permille), uphill (5..25 permille) or downhill
    /// (-5..-25 permille). Returns a front pose ~60 m into the run so the whole
    /// rake stands on the run when laid out behind it.</summary>
    private static bool FindRun(TrackNetwork network, float need, bool uphill,
        bool downhill, out TrackPose start, out float avgPermille)
    {
        start = default;
        avgPermille = 0f;
        int bestScore = int.MinValue;
        bool found = false;
        double debugMaxDs = 0;
        int debugSeeds = 0;
        for (int seed = 0; seed < network.EdgeCount; seed += 97)
        {
            if (network.Edge(seed).Length < 0.5f)
                continue;
            TrackPose walk = new() { Edge = seed, S = 0f, Dir = 1 };
            double ds = 0, dy = 0;
            for (int guard = 0; guard < 4096 && ds < need + 140; guard++)
            {
                int edgeId = walk.Edge;
                TrackNetwork.EdgeInfo edge = network.Edge(edgeId);
                float toEnd = walk.Dir > 0 ? edge.Length - walk.S : walk.S;
                Vector3 a = network.PositionAt(walk);
                TrackPose end = network.Advance(walk, toEnd + 1e-3f);
                Vector3 b = network.PositionAt(end);
                ds += MathF.Max(toEnd, 0f);
                dy += b.Y - a.Y;
                int vertex = walk.Dir > 0 ? edge.B : edge.A;
                if (!network.TryChooseStraightest(vertex, edgeId, out int next,
                        out sbyte nextDir))
                    break;
                walk = new TrackPose
                {
                    Edge = next,
                    S = nextDir > 0 ? 0f : network.Edge(next).Length,
                    Dir = nextDir,
                };
            }
            if (ds < need)
            {
                if (debugSeeds++ < 400)
                    debugMaxDs = Math.Max(debugMaxDs, ds);
                continue;
            }
            float avg = (float)(dy / Math.Max(ds, 1.0) * 1000.0);
            bool match = (uphill && avg is >= 5f and <= 25f) ||
                         (downhill && avg is <= -5f and >= -25f) ||
                         (!uphill && !downhill && MathF.Abs(avg) <= 2.0f);
            if (!match)
                continue;
            // Prefer the case-tightest match (most level, or closest to 10 permille).
            int score = uphill ? (int)(100 - MathF.Abs(avg - 10f))
                : downhill ? (int)(100 - MathF.Abs(avg + 10f))
                : (int)(100 - MathF.Abs(avg));
            if (score <= bestScore)
                continue;
            bestScore = score;
            start = network.Advance(new TrackPose { Edge = seed, S = 0f, Dir = 1 }, 60f);
            avgPermille = avg;
            found = true;
        }
        if (!found)
        {
            int longEdges = 0, sampled = 0;
            double lenSum = 0;
            for (int i = 0; i < network.EdgeCount; i += 97)
            {
                sampled++;
                float len = network.Edge(i).Length;
                if (len >= 0.5f) longEdges++;
                lenSum += len;
            }
            Console.WriteLine($"physics-check: FindRun need {need:F0} m, " +
                              $"best short run {debugMaxDs:F1} m over {debugSeeds} seeds; " +
                              $"sampled {sampled} edges, {longEdges} >=3 m, " +
                              $"avg len {(sampled > 0 ? lenSum / sampled : 0):F3}");
        }
        return found;
    }
}
