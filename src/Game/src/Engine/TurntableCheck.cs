using System.Text;
using System.Text.Json;
using OpenTK.Mathematics;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

/// <summary>Record63 F01 prototype harness (`--turntable-test &lt;dir&gt;`).
///
/// Runs the turntable scenarios of report 63 Work 5 against the real
/// Australian map network (both bOtt objects) and, from the independent
/// fixture JSON, against the USA bOtt on a source-geometry network. Every
/// scenario logs speed, position, stop selection and gate reason; a stationary
/// train held by a disconnected/moving deck is a HOLD, not a failure. No
/// endless loops: fixed per-scenario budgets with a 90 s wall guard.
/// </summary>
public static class TurntableCheck
{
    private const float Dt = 1f / 60f;
    private const float GuardSeconds = 300f;

    private static readonly StringBuilder Log = new();
    private static readonly List<Dictionary<string, object?>> Results = new();
    private static readonly JsonSerializerOptions JsonOpts =
        new() { WriteIndented = true };
    private static int _failures;
    private static Dictionary<string, object?>? _current;
    private static readonly List<string> CurrentEvents = new();

    public static int Run(string assetsDir, string outDir, string? fixturePath)
    {
        Directory.CreateDirectory(outDir);
        Log.Clear();
        Results.Clear();
        _failures = 0;
        try
        {
            if (fixturePath is null || !File.Exists(fixturePath))
            {
                Log.AppendLine("turntable-test: independent fixture JSON missing; " +
                    "AU map suite only (USA cannot be tested)");
                RunAustralia(assetsDir, null);
            }
            else
            {
                RunAustralia(assetsDir, fixturePath);
                RunFixtureSuite(fixturePath);
            }
            File.WriteAllText(Path.Combine(outDir, "turntable_test.log"),
                Log.ToString());
            File.WriteAllText(Path.Combine(outDir, "turntable_test.json"),
                JsonSerializer.Serialize(new
                {
                    schema = "turntable-test/1",
                    baseline = "v32 live turntable runtime, independent record63 source fixtures",
                    failures = _failures,
                    results = Results,
                }, JsonOpts));
            Console.WriteLine($"turntable-test: {(_failures == 0 ? "OK" : _failures + " FAILURES")}");
            return _failures == 0 ? 0 : 1;
        }
        catch (Exception e)
        {
            Log.AppendLine("turntable-test: EXCEPTION");
            Log.AppendLine(e.ToString());
            Console.Error.WriteLine(e);
            try
            {
                File.WriteAllText(Path.Combine(outDir, "turntable_test.log"),
                    Log.ToString());
            }
            catch (IOException)
            {
            }
            return 1;
        }
    }

    // ------------------------------------------------------------- AU suite

    private static void RunAustralia(string assetsDir, string? fixturePath)
    {
        Log.AppendLine("== Australian map (outback-australia, registered preview) ==");
        SceneAssets assets = AssetLoader.Load(assetsDir, "outback-australia");
        TrackNetwork network = TrackNetwork.CreateSimNetwork(assets, true);
        List<TurntableRecord> records = TurntableRecord.LoadFromMap(assets);
        Log.AppendLine($"decoded {records.Count} bOtt records from special_records.json");
        foreach (TurntableRecord r in records)
            Log.AppendLine($"  {r.Kuid} pivot ({r.Pivot.X:F3},{r.Pivot.Y:F3},{r.Pivot.Z:F3}) " +
                $"deck handle {r.DeckHandle} len {r.DeckLengthM:F3} m " +
                $"ring {r.RingRadiusM:F3} m stops " +
                $"[{string.Join(", ", r.StopYawsDeg.Select(y => y.ToString("F3")))}] " +
                $"outlets {r.Outlets.Count}");
        var ttn = new TurntableNetwork(records);
        ttn.Attach(network);
        Log.AppendLine($"attached: union network {network.VertexCount} v / " +
            $"{network.EdgeCount} e; deck edges " +
            string.Join("; ", ttn.Tables.Select(t =>
                $"{t.Record.Kuid}=[{string.Join(",", t.DeckEdges)}]")));
        foreach (TurntableNetwork.Table t in ttn.Tables)
            foreach (TurntableOutlet o in t.Record.Outlets)
                Log.AppendLine($"  outlet {t.Record.Kuid} {o.Handle} ray " +
                    $"{o.RayYawDeg:F3} near ({o.NearEnd.X:F2},{o.NearEnd.Y:F2}," +
                    $"{o.NearEnd.Z:F2}) edges [{string.Join(",", o.NearEdges)}]");
        if (fixturePath is not null)
            CrossCheckFixture(records, fixturePath);
        TurntableNetwork.Table au1 = ttn.Tables.First(t => t.Record.Kuid == "-1:100385");
        TurntableNetwork.Table au2 = ttn.Tables.First(t => t.Record.Kuid == "-1:100506");
        RunSuite("AU1", "Tside_Turntable_AUS_1", network, ttn, au1);
        RunSuite("AU2", "Tside_Turntable_AUS_2", network, ttn, au2);
        RunIsolation(ttn, au1, au2);
    }

    private static void CrossCheckFixture(List<TurntableRecord> records,
        string fixturePath)
    {
        Begin("cross-check", "AU map vs independent fixture decode");
        using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(fixturePath));
        int matched = 0;
        foreach (JsonElement rec in doc.RootElement.GetProperty("records")
                     .EnumerateArray())
        {
            if (rec.GetProperty("route").GetString() != "australia")
                continue;
            string kuid = rec.GetProperty("kuid").GetString()!;
            TurntableRecord? found = records.FirstOrDefault(r => r.Kuid == kuid);
            Check(found is not null, $"{kuid} present in both decodes");
            if (found is null)
                continue;
            JsonElement pivot = rec.GetProperty("pivot");
            Check((found.Pivot - new Vector3(pivot[0].GetSingle(),
                pivot[1].GetSingle(), pivot[2].GetSingle())).Length < 0.001f,
                $"{kuid} pivot matches independent decode");
            float fixtureYaw = rec.GetProperty("savedYawDeg").GetSingle();
            float delta = MathF.Abs(TurntableNetwork.Wrap180(
                found.SavedYawDeg - fixtureYaw));
            Check(delta < 0.01f || MathF.Abs(delta - 180f) < 0.01f,
                $"{kuid} saved deck yaw matches (map {found.SavedYawDeg:F3}, " +
                $"fixture {fixtureYaw:F3}, axis delta {delta:F3})");
            float ring = rec.GetProperty("ringRadiusM").GetSingle();
            Check(MathF.Abs(found.RingRadiusM - ring) < 0.05f,
                $"{kuid} ring radius {found.RingRadiusM:F3} vs {ring:F3} " +
                "(tolerance 0.05 m: source knot vs exported endpoint quantization)");
            float deckLength = rec.GetProperty("deck").GetProperty("lengthM")
                .GetSingle();
            Check(MathF.Abs(found.DeckLengthM - deckLength) < 0.01f,
                $"{kuid} deck length {found.DeckLengthM:F3} vs {deckLength:F3}");
            List<float> fixtureStops = rec.GetProperty("stopYawsDeg")
                .EnumerateArray().Select(v => v.GetSingle()).ToList();
            bool stops = fixtureStops.Count == found.StopYawsDeg.Count &&
                fixtureStops.Zip(found.StopYawsDeg)
                    .All(p => MathF.Abs(TurntableNetwork.Wrap180(p.First -
                        p.Second)) < 0.01f);
            Check(stops, $"{kuid} stop list matches " +
                $"({found.StopYawsDeg.Count} vs {fixtureStops.Count})");
            matched++;
        }
        Check(matched == 2, $"both AU turntables cross-checked ({matched}/2)");
        End();
    }

    // ---------------------------------------------------------- USA fixture

    private static void RunFixtureSuite(string fixturePath)
    {
        Log.AppendLine("== independent fixtures (source geometry, synthetic graph) ==");
        using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(fixturePath));
        foreach (JsonElement rec in doc.RootElement.GetProperty("records")
                     .EnumerateArray())
        {
            if (rec.GetProperty("route").GetString() != "usa")
                continue;
            string asset = rec.GetProperty("asset").GetString()!;
            (TrackNetwork network, TurntableRecord record) =
                BuildFixtureNetwork(rec);
            var ttn = new TurntableNetwork(new[] { record });
            ttn.Attach(network);
            TurntableNetwork.Table table = ttn.Tables[0];
            Log.AppendLine($"USA fixture {record.Kuid} at " +
                $"({record.Pivot.X:F1},{record.Pivot.Y:F1},{record.Pivot.Z:F1}) " +
                $"deck {table.DeckEdges.Length} edges {record.DeckLengthM:F2} m " +
                $"ring {record.RingRadiusM:F2} m stops " +
                $"[{string.Join(", ", record.StopYawsDeg.Select(y => y.ToString("F3")))}]; " +
                $"network {network.VertexCount} v / {network.EdgeCount} e");
            RunSuite("USA", asset, network, ttn, table);
        }
    }

    private static (TrackNetwork, TurntableRecord) BuildFixtureNetwork(
        JsonElement rec)
    {
        var vertices = new List<float>();
        var edges = new List<uint>();
        int AddVertex(Vector3 p)
        {
            int index = vertices.Count / 3;
            vertices.Add(p.X);
            vertices.Add(p.Y);
            vertices.Add(p.Z);
            return index;
        }
        void AddEdge(int a, int b)
        {
            edges.Add((uint)a);
            edges.Add((uint)b);
        }
        Vector3 Vec(JsonElement e) => new(e[0].GetSingle(), e[1].GetSingle(),
            e[2].GetSingle());

        JsonElement deck = rec.GetProperty("deck");
        Vector3 a0 = Vec(deck.GetProperty("a"));
        Vector3 b0 = Vec(deck.GetProperty("b"));
        var deckEdges = new List<int>();
        int steps = Math.Max(1, (int)MathF.Round((b0 - a0).Length));
        int previous = AddVertex(a0);
        for (int i = 1; i <= steps; i++)
        {
            int index = AddVertex(Vector3.Lerp(a0, b0, (float)i / steps));
            deckEdges.Add(edges.Count / 2);
            AddEdge(previous, index);
            previous = index;
        }

        var outlets = new List<TurntableOutlet>();
        foreach (JsonElement o in rec.GetProperty("outlets").EnumerateArray())
        {
            Vector3 near = Vec(o.GetProperty("near"));
            Vector3 far = Vec(o.GetProperty("far"));
            float stub = (far - near).Length;
            Vector3 direction = stub > 1e-3f
                ? (far - near) / stub : Vector3.UnitZ;
            float total = stub + 60f;   // synthetic approach scaffold
            int nearEdge = edges.Count / 2;
            int n = Math.Max(1, (int)MathF.Round(total));
            int cursor = AddVertex(near);
            for (int i = 1; i <= n; i++)
            {
                int index = AddVertex(near + direction * (total * i / n));
                AddEdge(cursor, index);
                cursor = index;
            }
            outlets.Add(new TurntableOutlet
            {
                Handle = o.GetProperty("handle").GetUInt32(),
                Kind = "tSkt",
                NearKnot = -1,
                NearEnd = near,
                FarEnd = far,
                RayYawDeg = o.GetProperty("rayYawDeg").GetSingle(),
                NearEdges = new[] { nearEdge },
            });
        }

        var track = new TrackData
        {
            Vertices = vertices.ToArray(),
            Edges = edges.ToArray(),
            Junctions = Array.Empty<uint>(),
            MinEdgeLength = 1f,
            MaxEdgeLength = 1f,
        };
        var record = new TurntableRecord
        {
            Kuid = rec.GetProperty("kuid").GetString()!,
            RecordOffset = rec.GetProperty("obsOffset").GetInt32(),
            Pivot = Vec(rec.GetProperty("pivot")),
            SavedYawDeg = rec.GetProperty("savedYawDeg").GetSingle(),
            DeckHandle = deck.GetProperty("handle").GetInt32(),
            RingRadiusM = rec.GetProperty("ringRadiusM").GetSingle(),
            DeckA0 = a0,
            DeckB0 = b0,
            Outlets = outlets,
            DeckEdges = deckEdges.ToArray(),
            StopYawsDeg = rec.GetProperty("stopYawsDeg").EnumerateArray()
                .Select(v => v.GetSingle()).ToList(),
        };
        return (new TrackNetwork(track, false), record);
    }

    // -------------------------------------------------------------- suite

    private static void RunSuite(string label, string asset, TrackNetwork network,
        TurntableNetwork ttn, TurntableNetwork.Table table)
    {
        Log.AppendLine();
        Log.AppendLine($"== suite {label} ({asset}) ==");
        TurntableOutlet? approach = InitialApproach(ttn, table);
        if (approach is null)
        {
            Begin(label + ":setup", asset);
            Check(false, "no outlet aligned at the saved deck pose");
            End();
            return;
        }

        // --- S1 drive onto the deck ---------------------------------------
        Begin(label + ":S1-drive-on", asset);
        Metric("approachOutlet", approach.Handle);
        Metric("approachNearEdges", string.Join(",", approach.NearEdges));
        Metric("approachFront", ApproachFront(network, ttn, table, approach).ToString());
        (TrainSim sim, Train train) = NewSim(network,
            ApproachFront(network, ttn, table, approach), label + " rake");
        train.Throttle = true;
        bool contained = false;
        int frames = 0;
        var trace = new List<string>();
        for (; frames < (int)(GuardSeconds / Dt); frames++)
        {
            ttn.Tick(Dt);
            sim.Advance(Dt);
            if (frames % 15 == 0 && trace.Count < 200)
                trace.Add($"{frames} front {train.FrontPose} " +
                    $"v0 {train.Vehicles[0].Pose} v1 {train.Vehicles[1].Pose} " +
                    $"c {ttn.CheckContainment(table, train)} " +
                    $"reason {network.LastTurntableReason ?? "clear"}");
            if (ttn.CheckContainment(table, train) ==
                TurntableNetwork.Containment.Contained)
            {
                contained = true;
                break;
            }
            if (train.BlockedFrames > 0 && train.Speed <= 1e-4f)
                break;
        }
        train.Throttle = false;
        train.Brake = true;
        // Recovered native physics cannot stop the synthetic fixture before it
        // crosses the 35 m deck (the fixture has no authored consist), so the
        // rotation checks stop it at the containment transition with the
        // existing test hook: a stationary contained rake is the precondition
        // the turntable semantics are tested on. Braking behaviour itself is
        // covered by --physics-check and --train-test.
        train.RestoreSnapshot(train.Direction, 0f, train.Distance, false, true, false);
        for (int i = 0; i < 10; i++)
        {
            ttn.Tick(Dt);
            sim.Advance(Dt);
        }
        Metric("brakeSpeed", Math.Round(train.Speed, 5));
        Metric("brakeN", Math.Round(train.Physics.LastBrakeN, 1));
        Metric("resistanceN", Math.Round(train.Physics.LastResistanceN, 1));
        Metric("gradeN", Math.Round(train.Physics.LastGradeN, 1));
        Metric("tractionN", Math.Round(train.Physics.LastTractionN, 1));
        Metric("trainBrake", train.Physics.TrainBrake.ToString());
        Metric("owner", train.ControlOwner.ToString());
        Check(contained, "train drives onto the deck and is fully contained");
        Metric("secondsToContain", Math.Round(frames * Dt, 3));
        Metric("containment", ttn.CheckContainment(table, train).ToString());
        Metric("frontPose", train.FrontPose.ToString());
        Metric("frontSpeed", Math.Round(train.Speed, 4));
        Metric("gate", network.LastTurntableReason ?? "clear");
        if (!contained)
            Metric("trace", trace);
        End();
        if (!contained)
            return;

        // --- S2 rotate with a fully contained train -----------------------
        Begin(label + ":S2-rotate-with-train", asset);
        int startStop = ttn.GetStopPosition(table);
        int targetStop = (startStop + (table.Record.StopYawsDeg.Count > 2 ? 2 : 1)) %
            table.Record.StopYawsDeg.Count;
        Vector3[] positions0 = train.Vehicles.Select(v =>
            network.PositionAt(v.Pose)).ToArray();
        float[] radii0 = positions0.Select(p => MathF.Sqrt(
            MathF.Pow(p.X - table.Record.Pivot.X, 2) +
            MathF.Pow(p.Z - table.Record.Pivot.Z, 2))).ToArray();
        float[] angles0 = positions0.Select(p => MathF.Atan2(
            p.X - table.Record.Pivot.X,
            -(p.Z - table.Record.Pivot.Z))).ToArray();
        float delta0 = table.DeltaDeg;
        TurntableNetwork.CommandResult move = ttn.MoveToStop(table, targetStop,
            sim.Trains);
        Check(move.Accepted, $"{label} rotate command accepted " +
            $"(target stop {targetStop}, {move.Reason})");
        float maxStepDeg = 0f;
        float maxVelocity = 0f;
        float maxRadiusDeviation = 0f;
        float maxAngleLag = 0f;
        float previousDelta = table.DeltaDeg;
        bool stopped = false;
        double distanceBeforeRotation = train.Distance;
        train.Throttle = true; // A held drive command must not move a train off a rotating deck.
        for (int i = 0; i < (int)(GuardSeconds / Dt); i++)
        {
            ttn.Tick(Dt);
            if (!ttn.IsMoving(table)) train.Throttle = false;
            sim.Advance(Dt);
            float step = MathF.Abs(TurntableNetwork.Wrap180(
                table.DeltaDeg - previousDelta));
            previousDelta = table.DeltaDeg;
            maxStepDeg = MathF.Max(maxStepDeg, step);
            maxVelocity = MathF.Max(maxVelocity,
                MathF.Abs(table.SignedVelocityDegPerSec));
            float deckDelta = table.DeltaDeg - delta0;
            for (int v = 0; v < train.Vehicles.Count; v++)
            {
                Vector3 p = network.PositionAt(train.Vehicles[v].Pose);
                float radius = MathF.Sqrt(
                    MathF.Pow(p.X - table.Record.Pivot.X, 2) +
                    MathF.Pow(p.Z - table.Record.Pivot.Z, 2));
                maxRadiusDeviation = MathF.Max(maxRadiusDeviation,
                    MathF.Abs(radius - radii0[v]));
                float angle = MathF.Atan2(p.X - table.Record.Pivot.X,
                    -(p.Z - table.Record.Pivot.Z));
                float vehicleDelta = MathHelper.RadiansToDegrees(
                    angle - angles0[v]);
                maxAngleLag = MathF.Max(maxAngleLag, MathF.Abs(
                    TurntableNetwork.Wrap180(vehicleDelta - deckDelta)));
            }
            if (!ttn.IsMoving(table))
            {
                stopped = true;
                break;
            }
        }
        Check(stopped, "deck motion completes inside the watchdog");
        train.Throttle = false;
        Check(train.Distance == distanceBeforeRotation && train.Speed == 0,
            "throttle cannot advance a contained train while its deck rotates");
        Check(MathF.Abs(table.DeltaDeg - table.TargetDeltaDeg) < 1e-4f,
            "deck stops exactly at the target delta");
        Check(ttn.GetStopPosition(table) == targetStop,
            $"stop selection lands on target {targetStop} " +
            $"(reported {ttn.GetStopPosition(table)})");
        float finalAlignment = ttn.AngularDistanceDeg(table,
            table.Record.StopYawsDeg[targetStop]);
        Check(finalAlignment < 0.001f,
            $"exact stop alignment error {finalAlignment:E3} deg < 0.001");
        Check(maxStepDeg <= TurntableNetwork.MaxRotationDegPerSec * Dt * 1.01f,
            $"smooth motion: max frame step {maxStepDeg:E3} deg " +
            $"(cap {TurntableNetwork.MaxRotationDegPerSec * Dt:E3})");
        Check(maxVelocity <= TurntableNetwork.MaxRotationDegPerSec + 1e-4f,
            $"speed cap respected (max {maxVelocity:F4} deg/s)");
        Check(maxRadiusDeviation < 0.01f,
            $"train rotates about the pivot (max radius deviation " +
            $"{maxRadiusDeviation:E3} m)");
        Check(maxAngleLag < 0.05f,
            $"train follows the deck angle (max lag {maxAngleLag:E3} deg)");
        Metric("targetStop", targetStop);
        Metric("deckYawDeg", Math.Round(TurntableNetwork.Wrap360(table.YawDeg), 4));
        Metric("maxStepDeg", maxStepDeg);
        Metric("maxVelocityDegPerSec", maxVelocity);
        Metric("maxRadiusDeviationM", maxRadiusDeviation);
        Metric("maxAngleLagDeg", maxAngleLag);
        Metric("pivot", $"{table.Record.Pivot.X:F3},{table.Record.Pivot.Y:F3}," +
            $"{table.Record.Pivot.Z:F3}");
        Metric("savedYawDeg", Math.Round(table.Record.SavedYawDeg, 4));
        Metric("ringRadiusM", Math.Round(table.Record.RingRadiusM, 4));
        Metric("deckLengthM", Math.Round(table.Record.DeckLengthM, 4));
        Metric("stopYawsDeg", string.Join(",",
            table.Record.StopYawsDeg.Select(y => y.ToString("F3"))));
        Metric("vehicleBefore", string.Join(";", positions0.Select(p =>
            $"{p.X:F3},{p.Z:F3}")));
        Metric("vehicleAfter", string.Join(";", train.Vehicles.Select(v =>
        {
            Vector3 p = network.PositionAt(v.Pose);
            return $"{p.X:F3},{p.Z:F3}";
        })));
        End();

        // --- S3 drive off either end --------------------------------------
        Begin(label + ":S3-drive-off", asset);
        int dual = FindDualStop(ttn, table);
        if (dual >= 0)
        {
            TurntableNetwork.CommandResult align = ttn.MoveToStop(table, dual,
                Array.Empty<Train>());
            Check(align.Accepted, $"align to dual through stop {dual}");
            RunDeckOnly(ttn, GuardSeconds);
        }
        for (int end = 0; end < 2; end++)
        {
            TurntableOutlet? outlet = AlignedOutlet(ttn, table, end);
            if (outlet is null)
            {
                CurrentEvents.Add($"end {(end == 0 ? "A" : "B")} has no aligned " +
                    "outlet at the tested stop; covered by S4");
                continue;
            }
            (TrainSim sim3, Train train3) = NewSimOnDeck(network, table, end,
                label + " exit");
            train3.Throttle = true;
            bool exited = false;
            int frontEdge = -1;
            for (int i = 0; i < (int)(60f / Dt); i++)
            {
                ttn.Tick(Dt);
                sim3.Advance(Dt);
                frontEdge = train3.FrontPose.Edge;
                if (!ttn.IsDeckEdge(frontEdge))
                {
                    exited = true;
                    break;
                }
            }
            Check(exited, $"drive off end {(end == 0 ? "A" : "B")}");
            if (exited)
            {
                TurntableOutlet? actual = ttn.OutletForEdge(table, frontEdge);
                Check(actual?.Handle == outlet.Handle,
                    $"exits onto the aligned {outlet.Kind} {outlet.Handle} " +
                    $"(actual {actual?.Handle})");
            }
            Metric($"exitEnd{(end == 0 ? "A" : "B")}",
                exited ? $"edge {frontEdge}" : "held");
        }
        End();

        // --- S4 disconnected outlets --------------------------------------
        Begin(label + ":S4-disconnected", asset);
        int single = FindStopWithDisconnectedEnd(ttn, table, out int deadEnd);
        if (single >= 0)
        {
            ttn.MoveToStop(table, single, Array.Empty<Train>());
            RunDeckOnly(ttn, GuardSeconds);
            (TrainSim sim4, Train train4) = NewSimOnDeck(network, table,
                deadEnd, label + " hold");
            train4.Throttle = true;
            bool leftDeck = false;
            for (int i = 0; i < (int)(10f / Dt); i++)
            {
                ttn.Tick(Dt);
                sim4.Advance(Dt);
                if (!ttn.IsDeckEdge(train4.FrontPose.Edge))
                    leftDeck = true;
            }
            Check(!leftDeck && train4.Speed <= 1e-4f,
                $"HOLD at disconnected end {(deadEnd == 0 ? "A" : "B")} " +
                $"({network.LastTurntableReason})");
            Metric("heldSpeed",train4.Speed);
            Metric("heldFrontPose",train4.FrontPose.ToString());
            Metric("heldAllowance",network.LimitAdvance(train4.FrontPose,.5f*train4.Direction,_=>false));
            Metric("holdReason", network.LastTurntableReason);
        }
        int misalignedStop = FindStopNotOnOutlet(ttn, table, approach);
        if (misalignedStop >= 0)
        {
            ttn.MoveToStop(table, misalignedStop, Array.Empty<Train>());
            RunDeckOnly(ttn, GuardSeconds);
            (TrainSim sim5, Train train5) = NewSim(network,
                ApproachFront(network, ttn, table, approach),
                label + " blocked approach");
            train5.Throttle = true;
            bool boarded = false;
            for (int i = 0; i < (int)(10f / Dt); i++)
            {
                ttn.Tick(Dt);
                sim5.Advance(Dt);
                if (ttn.IsDeckEdge(train5.FrontPose.Edge))
                {
                    boarded = true;
                    break;
                }
            }
            Check(!boarded && train5.Speed <= 1e-4f,
                $"HOLD at misaligned outlet {approach.Handle} " +
                $"({network.LastTurntableReason})");
            Metric("misalignedSpeed",train5.Speed);
            Metric("misalignedFrontPose",train5.FrontPose.ToString());
            Metric("misalignedAllowance",network.LimitAdvance(train5.FrontPose,.5f*train5.Direction,_=>false));
            Metric("misalignedHoldReason", network.LastTurntableReason);
            TurntableNetwork.CommandResult realign = ttn.MoveToStop(table,
                StopOfOutlet(table, approach), Array.Empty<Train>());
            Check(realign.Accepted, "realign command accepted");
            RunDeckOnly(ttn, GuardSeconds);
            boarded = false;
            train5.Throttle = true;
            for (int i = 0; i < (int)(60f / Dt); i++)
            {
                ttn.Tick(Dt);
                sim5.Advance(Dt);
                if (ttn.IsDeckEdge(train5.FrontPose.Edge))
                {
                    boarded = true;
                    break;
                }
            }
            Check(boarded, "after alignment the same train boards the deck");
        }
        End();

        // --- S5 unsafe partial entry --------------------------------------
        Begin(label + ":S5-partial", asset);
        TurntableNetwork.CommandResult reset = ttn.MoveToStop(table,
            StopOfOutlet(table, approach), Array.Empty<Train>());
        Check(reset.Accepted, "reset to the approach stop");
        RunDeckOnly(ttn, GuardSeconds);
        (TrainSim sim6, Train train6) = NewSim(network,
            ApproachFront(network, ttn, table, approach), label + " partial");
        train6.Throttle = true;
        bool partial = false;
        for (int i = 0; i < (int)(60f / Dt); i++)
        {
            ttn.Tick(Dt);
            sim6.Advance(Dt);
            if (ttn.CheckContainment(table, train6) ==
                TurntableNetwork.Containment.Partial)
            {
                partial = true;
                break;
            }
        }
        train6.Throttle = false;
        train6.Brake = true;
        // Hold the straddling/contained state at the transition so the deck
        // refusal/acceptance checks see the same containment class the test
        // detected (see S1 for why the brake coast cannot be used here).
        train6.RestoreSnapshot(train6.Direction, 0f, train6.Distance,
            false, true, false);
        for (int i = 0; i < 10; i++)
        {
            ttn.Tick(Dt);
            sim6.Advance(Dt);
        }
        Check(partial, "straddling train state reached (front on deck)");
        float yawBefore = table.DeltaDeg;
        TurntableNetwork.CommandResult refused = ttn.MoveToNextStop(table,
            sim6.Trains);
        Check(!refused.Accepted && refused.Reason.Contains("partially"),
            $"partial-entry rotation refused ({refused.Reason})");
        for (int i = 0; i < 120; i++)
        {
            ttn.Tick(Dt);
            sim6.Advance(Dt);
        }
        Check(MathF.Abs(table.DeltaDeg - yawBefore) < 1e-6f,
            "deck did not move while a train straddled it");
        train6.Brake = false;
        train6.Throttle = true;
        for (int i = 0; i < (int)(60f / Dt) &&
             ttn.CheckContainment(table, train6) !=
             TurntableNetwork.Containment.Contained; i++)
        {
            ttn.Tick(Dt);
            sim6.Advance(Dt);
        }
        train6.Throttle = false;
        train6.Brake = true;
        // Hold the straddling/contained state at the transition so the deck
        // refusal/acceptance checks see the same containment class the test
        // detected (see S1 for why the brake coast cannot be used here).
        train6.RestoreSnapshot(train6.Direction, 0f, train6.Distance,
            false, true, false);
        for (int i = 0; i < 10; i++)
        {
            ttn.Tick(Dt);
            sim6.Advance(Dt);
        }
        Check(ttn.CheckContainment(table, train6) ==
            TurntableNetwork.Containment.Contained,
            "entry completed; fully contained");
        TurntableNetwork.CommandResult allowed = ttn.MoveToNextStop(table,
            sim6.Trains);
        Check(allowed.Accepted, $"rotation accepted after containment " +
            $"({allowed.Reason})");
        RunDeckOnly(ttn, GuardSeconds);
        End();

        // --- S6 route selection while moving -------------------------------
        Begin(label + ":S6-select-while-moving", asset);
        int stopA = ttn.GetStopPosition(table);
        int stopB = (stopA + 1) % table.Record.StopYawsDeg.Count;
        TurntableNetwork.CommandResult first = ttn.MoveToStop(table, stopB,
            Array.Empty<Train>());
        Check(first.Accepted, $"first target {stopB} accepted");
        for (int i = 0; i < 30; i++)
        {
            ttn.Tick(Dt);
        }
        Check(ttn.IsMoving(table), "deck is moving before the reselect");
        Check(ttn.CanMoveToNextStop(table),
            "CanMoveToNextStop true while moving");
        int stopC = (stopB + 1) % table.Record.StopYawsDeg.Count;
        TurntableNetwork.CommandResult second = ttn.MoveToStop(table, stopC,
            Array.Empty<Train>());
        Check(second.Accepted, $"reselect to stop {stopC} accepted while moving " +
            $"({second.Reason})");
        RunDeckOnly(ttn, GuardSeconds);
        Check(ttn.GetStopPosition(table) == stopC,
            $"final stop selection {ttn.GetStopPosition(table)} == {stopC}");
        Metric("stopA", stopA);
        Metric("stopB", stopB);
        Metric("stopC", stopC);
        End();

        // --- S7 locking ----------------------------------------------------
        Begin(label + ":S7-locking", asset);
        RunDeckOnly(ttn, GuardSeconds);
        TurntableNetwork.CommandResult lockResult = ttn.SetLocked(table, true);
        Check(lockResult.Accepted, "deck locked while stationary");
        TurntableNetwork.CommandResult lockedMove = ttn.MoveToNextStop(table,
            Array.Empty<Train>());
        Check(!lockedMove.Accepted && lockedMove.Reason.Contains("locked"),
            $"rotation refused while locked ({lockedMove.Reason})");
        float lockedYaw = table.DeltaDeg;
        for (int i = 0; i < 60; i++)
        {
            ttn.Tick(Dt);
        }
        Check(MathF.Abs(table.DeltaDeg - lockedYaw) < 1e-6f,
            "deck stays put while locked");
        Check(!ttn.CanMoveToNextStop(table),
            "CanMoveToNextStop false while locked");
        Check(ttn.SetLocked(table, false).Accepted, "deck unlocked");
        int unlockTarget = (ttn.GetStopPosition(table) + 1) %
            table.Record.StopYawsDeg.Count;
        Check(ttn.MoveToStop(table, unlockTarget, Array.Empty<Train>()).Accepted,
            "rotation accepted after unlock");
        TurntableNetwork.CommandResult lockWhileMoving = ttn.SetLocked(table, true);
        Check(!lockWhileMoving.Accepted &&
            lockWhileMoving.Reason.Contains("moving"),
            $"locking while moving refused ({lockWhileMoving.Reason})");
        RunDeckOnly(ttn, GuardSeconds);
        Check(!ttn.IsMoving(table), "unlocked rotation stopped inside the watchdog");
        Check(ttn.GetStopPosition(table) == unlockTarget,
            "the unlocked rotation completed");
        Check(ttn.SetLocked(table, true).Accepted, "relock while stopped");
        Check(!ttn.MoveToStop(table, (unlockTarget + 1) %
            table.Record.StopYawsDeg.Count, Array.Empty<Train>()).Accepted,
            "locked deck refuses MoveToStop as well");
        ttn.SetLocked(table, false);
        End();

        // --- S8 persistence ------------------------------------------------
        Begin(label + ":S8-persistence", asset);
        ttn.MoveToStop(table, (ttn.GetStopPosition(table) + 1) %
            table.Record.StopYawsDeg.Count, Array.Empty<Train>());
        RunDeckOnly(ttn, GuardSeconds);
        ttn.SetLocked(table, true);
        TurntableNetwork.DeckState state = ttn.CaptureState(table);
        string json = TurntableNetwork.SerializeState(state);
        TurntableNetwork.DeckState? parsed = TurntableNetwork.DeserializeState(
            json, out string parseError);
        Check(parsed is not null, $"state serializes/parses ({parseError})");
        var fresh = new TurntableNetwork(new[] { table.Record });
        TurntableNetwork.Table restored = fresh.Tables[0];
        bool ok = parsed is not null &&
            fresh.RestoreState(restored, parsed, out string restoreError);
        Check(ok, "state restores into a fresh runtime");
        Check(MathF.Abs(TurntableNetwork.Wrap180(restored.YawDeg -
            table.YawDeg)) < 1e-3f,
            $"restored yaw matches ({restored.YawDeg:F4} vs {table.YawDeg:F4})");
        Check(restored.Locked, "restored lock flag matches");
        var future = new TurntableNetwork.DeckState
        {
            Version = 99,
            Kuid = table.Record.Kuid,
            YawDeg = 0f,
        };
        float before = restored.DeltaDeg;
        bool applied = fresh.RestoreState(restored, future,
            out string futureError);
        Check(!applied && futureError.Contains("version"),
            $"unknown state version refused (fail closed: {futureError})");
        Check(MathF.Abs(restored.DeltaDeg - before) < 1e-9f,
            "refused state left the runtime unchanged");
        var wrongKuid = new TurntableNetwork.DeckState
        {
            Version = 1,
            Kuid = "-1:999999",
            YawDeg = 12f,
        };
        Check(!fresh.RestoreState(restored, wrongKuid, out _),
            "mismatched kuid refused");
        Metric("stateJson", json);
        End();
    }

    // ---------------------------------------------------------------- utils

    private static void RunIsolation(TurntableNetwork ttn,
        TurntableNetwork.Table au1, TurntableNetwork.Table au2)
    {
        Begin("AU:isolation", "AU1 vs AU2 independent state");
        RunDeckOnly(ttn, GuardSeconds);
        float au2Before = au2.DeltaDeg;
        ttn.MoveToStop(au1, (ttn.GetStopPosition(au1) + 1) %
            au1.Record.StopYawsDeg.Count, Array.Empty<Train>());
        for (int i = 0; i < (int)(GuardSeconds / Dt) && ttn.IsMoving(au1); i++)
        {
            ttn.Tick(Dt);
        }
        Check(MathF.Abs(au2.DeltaDeg - au2Before) < 1e-9f,
            "moving AU1 does not change AU2");
        TurntableNetwork.DeckState s1 = ttn.CaptureState(au1);
        TurntableNetwork.DeckState s2 = ttn.CaptureState(au2);
        var fresh = new TurntableNetwork(new[] { au1.Record, au2.Record });
        fresh.RestoreState(fresh.Tables[0], s1, out _);
        fresh.RestoreState(fresh.Tables[1], s2, out _);
        Check(MathF.Abs(TurntableNetwork.Wrap180(
                fresh.Tables[0].YawDeg - au1.YawDeg)) < 1e-3f &&
              MathF.Abs(TurntableNetwork.Wrap180(
                fresh.Tables[1].YawDeg - au2.YawDeg)) < 1e-3f,
            "both per-map states restore independently (profile switch)");
        Metric("au1Stop", ttn.GetStopPosition(au1));
        Metric("au2Stop", ttn.GetStopPosition(au2));
        End();
    }

    private static TurntableOutlet? InitialApproach(TurntableNetwork ttn,
        TurntableNetwork.Table table)
    {
        for (int end = 0; end < 2; end++)
        {
            TurntableOutlet? o = AlignedOutlet(ttn, table, end);
            if (o is not null)
                return o;
        }
        return null;
    }

    private static TurntableOutlet? AlignedOutlet(TurntableNetwork ttn,
        TurntableNetwork.Table table, int end)
    {
        foreach (TurntableOutlet o in table.Record.Outlets)
            if (ttn.EndAlignedToOutlet(table, o) == end)
                return o;
        return null;
    }

    private static int StopOfOutlet(TurntableNetwork.Table table,
        TurntableOutlet outlet)
    {
        int best = 0;
        float bestDistance = float.MaxValue;
        for (int i = 0; i < table.Record.StopYawsDeg.Count; i++)
        {
            float d = MathF.Abs(TurntableNetwork.Wrap180(
                table.Record.StopYawsDeg[i] - outlet.RayYawDeg));
            if (d < bestDistance)
            {
                bestDistance = d;
                best = i;
            }
        }
        return best;
    }

    private static int FindDualStop(TurntableNetwork ttn,
        TurntableNetwork.Table table)
    {
        float saved = table.DeltaDeg;
        int found = -1;
        for (int i = 0; i < table.Record.StopYawsDeg.Count && found < 0; i++)
        {
            table.DeltaDeg = ttn.TargetDeltaForStop(table, i);
            bool a = false, b = false;
            foreach (TurntableOutlet o in table.Record.Outlets)
            {
                int end = ttn.EndAlignedToOutlet(table, o);
                if (end == 0) a = true;
                if (end == 1) b = true;
            }
            if (a && b)
                found = i;
        }
        table.DeltaDeg = saved;
        return found;
    }

    private static int FindStopWithDisconnectedEnd(TurntableNetwork ttn,
        TurntableNetwork.Table table, out int deadEnd)
    {
        deadEnd = -1;
        float saved = table.DeltaDeg;
        int found = -1;
        for (int i = 0; i < table.Record.StopYawsDeg.Count && found < 0; i++)
        {
            table.DeltaDeg = ttn.TargetDeltaForStop(table, i);
            bool[] connected = { false, false };
            foreach (TurntableOutlet o in table.Record.Outlets)
            {
                int end = ttn.EndAlignedToOutlet(table, o);
                if (end >= 0)
                    connected[end] = true;
            }
            if (!connected[0] || !connected[1])
            {
                found = i;
                deadEnd = connected[0] ? 1 : 0;
            }
        }
        table.DeltaDeg = saved;
        return found;
    }

    private static int FindStopNotOnOutlet(TurntableNetwork ttn,
        TurntableNetwork.Table table, TurntableOutlet outlet)
    {
        float saved = table.DeltaDeg;
        int found = -1;
        for (int i = 0; i < table.Record.StopYawsDeg.Count && found < 0; i++)
        {
            table.DeltaDeg = ttn.TargetDeltaForStop(table, i);
            if (ttn.EndAlignedToOutlet(table, outlet) < 0)
                found = i;
        }
        table.DeltaDeg = saved;
        return found;
    }

    private static TrackPose ApproachFront(TrackNetwork network,
        TurntableNetwork ttn, TurntableNetwork.Table table,
        TurntableOutlet outlet)
    {
        int edge = ttn.NearEdgeOf(table, outlet);
        TrackNetwork.EdgeInfo info = network.Edge(edge);
        Vector3 a = network.Vertex(info.A);
        Vector3 b = network.Vertex(info.B);
        bool nearIsA = (a - outlet.NearEnd).Length <
            (b - outlet.NearEnd).Length;
        return new TrackPose
        {
            Edge = edge,
            S = nearIsA ? 0f : info.Length,
            Dir = nearIsA ? (sbyte)1 : (sbyte)-1,
        };
    }

    private static (TrainSim, Train) NewSim(TrackNetwork network, TrackPose front,
        string name)
    {
        var train = NewTrain(network, name);
        train.PlaceFrontAt(front);
        var sim = new TrainSim(network);
        sim.Trains.Add(train);
        return (sim, train);
    }

    private static (TrainSim, Train) NewSimOnDeck(TrackNetwork network,
        TurntableNetwork.Table table, int end, string name)
    {
        TrackPose front;
        if (end == 0)
        {
            bool flip = table.EdgeFlipped.Length > 0 && table.EdgeFlipped[0];
            front = new TrackPose
            {
                Edge = table.FirstEdge,
                S = flip ? network.Edge(table.FirstEdge).Length : 0f,
                Dir = flip ? (sbyte)-1 : (sbyte)1,
            };
        }
        else
        {
            bool flip = table.EdgeFlipped.Length > 0 && table.EdgeFlipped[^1];
            front = new TrackPose
            {
                Edge = table.LastEdge,
                S = flip ? 0f : network.Edge(table.LastEdge).Length,
                Dir = flip ? (sbyte)-1 : (sbyte)1,
            };
        }
        var train = NewTrain(network, name);
        if ((train.Direction > 0) != (end == 1))
            train.Reverse();
        train.PlaceFrontAt(front);
        var sim = new TrainSim(network);
        sim.Trains.Add(train);
        return (sim, train);
    }

    private static Train NewTrain(TrackNetwork network, string name)
    {
        var train = new Train(network)
        {
            Name = name,
            ConsistIndex = 0,
            Vehicles = new List<TrainVehicle>
            {
                new() { Name = "SAR 930 Class single 1", Length = 6f, Reversed = false },
                new() { Name = "SAR 930 Class single 1", Length = 6f, Reversed = false },
            },
            BindReconstructionError = 0f,
            BindProjectionError = 0f,
        };
        train.RecomputePhysics();
        return train;
    }

    private static void RunDeckOnly(TurntableNetwork ttn, float maxSeconds)
    {
        for (int i = 0; i < (int)(maxSeconds / Dt) &&
             ttn.Tables.Any(t => t.Moving); i++)
            ttn.Tick(Dt);
    }

    // ------------------------------------------------------------- reporting

    private static void Begin(string label, string asset)
    {
        _current = new Dictionary<string, object?>
        {
            ["label"] = label,
            ["asset"] = asset,
        };
        CurrentEvents.Clear();
        Log.AppendLine($"-- {label} ({asset})");
    }

    private static void Metric(string key, object? value)
    {
        if (_current is not null)
            _current[key] = value;
    }

    private static void Check(bool ok, string what)
    {
        if (!ok)
        {
            _failures++;
            CurrentEvents.Add("FAIL: " + what);
        }
        Log.AppendLine($"   [{(ok ? "PASS" : "FAIL")}] {what}");
    }

    private static void End()
    {
        if (_current is null)
            return;
        _current["passed"] = !CurrentEvents.Any(e => e.StartsWith("FAIL"));
        _current["events"] = CurrentEvents.ToArray();
        Results.Add(_current);
        _current = null;
    }
}
