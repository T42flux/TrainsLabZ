using System.Text.Json;

namespace TrainzLab.Engine;

/// <summary>Differential checks against observations made by executing the
/// original ARM library. The fixture file is produced by native_reference.py.</summary>
internal static class NativePhysicsCheck
{
    public static List<(string name, bool ok, string detail)> Run()
    {
        var result = new List<(string, bool, string)>();
        string researchRoot=Program.ResolveJaLabDir(RuntimePaths.Assets(null));
        string round90=Path.Combine(researchRoot,"out/record90/research");
        using(var modes=JsonDocument.Parse(File.ReadAllText(Path.Combine(round90,"mode-oracle.json"))))
            foreach(var row in modes.RootElement.GetProperty("rows").EnumerateArray())
            {
                int mode=NativeTrainControl.NormalizeMode(row.GetProperty("raw").GetInt32());
                bool associated=row.GetProperty("associated").GetBoolean(),peak=row.GetProperty("peak").GetBoolean();
                result.Add(("ARM90 mode clamp/permission/bounded ownership",
                    mode==row.GetProperty("storedMode").GetInt32() &&
                    NativeTrainControl.IsBounded(mode,associated,peak)==(row.GetProperty("bounded").GetInt32()!=0) &&
                    NativeTrainControl.AllowsUserControl(mode,associated,peak)==(row.GetProperty("allowsUserControl").GetInt32()!=0),
                    $"mode {mode}, associated {associated}, peak {peak}"));
            }
        using(var contacts=JsonDocument.Parse(File.ReadAllText(Path.Combine(round90,"contact-oracle.json"))))
            foreach(var row in contacts.RootElement.GetProperty("rows").EnumerateArray())
            {
                OpenTK.Mathematics.Vector3 Point(string name)
                {var p=row.GetProperty(name);return new(p[0].GetSingle(),p[2].GetSingle(),-p[1].GetSingle());}
                var actual=NativeContactGeometry.Evaluate(Point("centre"),Point("ownEndpoint"),Point("otherFront"),
                    Point("otherRear"),row.GetProperty("maxGapSelf").GetSingle(),row.GetProperty("maxGapOther").GetSingle());
                result.Add(("ARM90 live contact query",
                    actual.CandidateRetained==row.GetProperty("candidateRetained").GetBoolean() &&
                    actual.Separated==row.GetProperty("separated").GetBoolean() &&
                    actual.Derail==(row.GetProperty("derails").GetArrayLength()!=0),actual.ToString()));
            }
        var modeNetwork=new TrackNetwork(new TrainzLab.Assets.TrackData{
            Vertices=[0,0,-1000,0,0,1000],Edges=[0,1],Junctions=[]},false);
        var modeEngine=TrainPhysicsCatalog.Engine("-1:42004213")!;
        var modeCar=new TrainVehicle{Name="native mode fixture",Length=18,Reversed=false,
            Pose=new TrackPose{Edge=0,S=1000,Dir=1},
            Spec=new VehiclePhysicsSpec{Name="native mode fixture",Source="recovered",Powered=true,
                MassKg=105000,Engine=modeEngine}};
        var modeTrain=new Train(modeNetwork){Name="native mode fixture",ConsistIndex=0,Vehicles=[modeCar],
            BindProjectionError=0,BindReconstructionError=0};
        modeTrain.RestoreSnapshot(1,10,0,false,false,false);
        modeTrain.ApplyVmControl(new GslTrainControl{AutopilotMode=4,Dcc=0},modeNetwork);
        result.Add(("live script mode alone owns controls and selects unbounded DCC",
            modeTrain.ControlOwner==TrainControlOwner.Script && !modeTrain.UsesNativeBoundedDcc,"mode 4"));
        modeTrain.Physics.Vehicles[0].Air ??= new PneumaticBrake(modeEngine);
        double initialEqualiser=modeTrain.Physics.Vehicles[0].Air!.Equaliser.Amount;
        TrainPhysics.Step(modeTrain,0,.01f);
        var modeAir=modeTrain.Physics.Vehicles[0].Air!;
        double beforeEqualiser=modeAir.Equaliser.Amount;
        result.Add(("unbounded brake callback affects the same substep valves",
            beforeEqualiser<initialEqualiser,$"equaliser {initialEqualiser:E6} -> {beforeEqualiser:E6}"));
        result.Add(("live unbounded DCC requests original full service brake",
            modeTrain.Physics.DccAutomaticBrake==TrainBrakeLevel.Full,"native callback 2 -> full service"));
        TrainPhysics.Step(modeTrain,0,.01f);
        result.Add(("unbounded callback reaches the following native valve update",
            modeAir.Equaliser.Amount<beforeEqualiser,$"equaliser {beforeEqualiser:E6} -> {modeAir.Equaliser.Amount:E6}"));
        bool manual=modeTrain.TryManualCommand(0,false,out _);
        result.Add(("manual stop restores native mode 1 and clears automatic override",
            manual && modeTrain.NativeAutopilotMode==1 && modeTrain.UsesNativeBoundedDcc &&
            modeTrain.Physics.DccAutomaticBrake is null,"manual stop"));
        modeTrain.ApplyVmControl(new GslTrainControl{AutopilotMode=2,Dcc=.7f},modeNetwork);
        result.Add(("autopilot mode survives its simultaneous DCC update",
            modeTrain.ControlOwner==TrainControlOwner.Autopilot && !modeTrain.UsesNativeBoundedDcc,"mode 2"));
        modeTrain.RestoreNativeControl(4,TrainBrakeLevel.Full);
        var modeSave=new SnapshotTrain{NativeAutopilotMode=modeTrain.NativeAutopilotMode,
            DccAutomaticBrake=modeTrain.Physics.DccAutomaticBrake};
        var modeRestored=JsonSerializer.Deserialize<SnapshotTrain>(JsonSerializer.Serialize(modeSave))!;
        modeTrain.RestoreNativeControl(modeRestored.NativeAutopilotMode,modeRestored.DccAutomaticBrake);
        result.Add(("native mode and pending brake callback survive save serialization",
            modeTrain.NativeAutopilotMode==4 && modeTrain.Physics.DccAutomaticBrake==TrainBrakeLevel.Full &&
            SnapshotPhysics.Validate(modeRestored) is null,"mode 4/full"));
        modeTrain.RestoreNativeControl(null,null);
        result.Add(("legacy engine saves retain original manual bounded default",
            modeTrain.NativeAutopilotMode==1 && modeTrain.UsesNativeBoundedDcc,"legacy"));
        string gradientPath=Path.Combine(researchRoot,"out/record88/research/gradient-oracle.json");
        if(File.Exists(gradientPath))
        {
            using var gradients=JsonDocument.Parse(File.ReadAllText(gradientPath));
            foreach(var c in gradients.RootElement.GetProperty("rows").EnumerateArray())
            {
                var p=c.GetProperty("glSpan").EnumerateArray().Select(x=>x.GetSingle()).ToArray();
                float actual=VehicleContactSpan.NormalizeVertical(new(p[0],p[1],p[2]));
                float error=Math.Abs(actual-c.GetProperty("gradient").GetSingle());
                result.Add(($"ARM88 vehicle contact gradient ({p[0]},{p[1]},{p[2]})",error<1e-7f,$"gradient error {error:E3}"));
            }
        }
        else result.Add(("ARM88 gradient oracle present",false,gradientPath));
        string path = Path.Combine(researchRoot, "out/record80/native-reference.json");
        if (!File.Exists(path)) { result.Add(("native oracle present", false, path)); return result; }
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        foreach (var c in doc.RootElement.GetProperty("flows").EnumerateArray())
        {
            var a = new AirReservoir(c.GetProperty("va").GetDouble(), c.GetProperty("pa").GetDouble(), c.GetProperty("fixed_a").GetBoolean());
            var b = new AirReservoir(c.GetProperty("vb").GetDouble(), c.GetProperty("pb").GetDouble(), c.GetProperty("fixed_b").GetBoolean());
            AirReservoir.Flow(a, b, c.GetProperty("flow").GetDouble(), c.GetProperty("dt").GetSingle(), c.GetProperty("ratio").GetDouble());
            double error = Math.Max(Math.Abs(a.Amount - c.GetProperty("amountA").GetDouble()), Math.Abs(b.Amount - c.GetProperty("amountB").GetDouble()));
            result.Add(($"ARM reservoir transfer dt={c.GetProperty("dt")}", error < 1e-12, $"amount error {error:E3}"));
        }
        foreach (var c in doc.RootElement.GetProperty("resistance").EnumerateArray())
        {
            var e = new EngineData { Kuid = "ARM fixture", AxleCount = 6, SurfaceArea = 80, MovingFrictionCoefficient = .03f, AirDragCoefficient = .00017f };
            double actual = TrainPhysics.NativeCabResistanceN(e, c.GetProperty("mass").GetSingle(), c.GetProperty("speed").GetSingle()) +
                c.GetProperty("psi").GetDouble() * c.GetProperty("brakeratio").GetDouble() / 50 * .3 * 907.2 / 91.2 * .474;
            double error = Math.Abs(actual - c.GetProperty("forceN").GetDouble());
            result.Add(($"ARM rolling + cylinder force speed={c.GetProperty("speed")} psi={c.GetProperty("psi")}", error < .01, $"force error {error:E3} N"));
        }
        foreach (var c in doc.RootElement.GetProperty("carValves").EnumerateArray())
        {
            var air = new PneumaticBrake(TrainPhysicsCatalog.Engine("-1:42004213"));
            var pressures = c.GetProperty("pressures").EnumerateArray().Select(v => v.GetDouble()).ToArray();
            AirReservoir[] reservoirs = { air.Pipe, air.Ep, air.No3, air.No4, air.Auxiliary, air.Cylinder, air.Independent, air.Main, air.Equaliser };
            for (int i = 0; i < reservoirs.Length; i++) reservoirs[i].SetPressure(pressures[i]);
            air.CarValves(c.GetProperty("dt").GetSingle());
            var expected = c.GetProperty("afterAmounts").EnumerateArray().Select(v => v.GetDouble()).ToArray();
            double error = reservoirs.Select((v, i) => Math.Abs(v.Amount - expected[i])).Max();
            result.Add(($"ARM CarControls valves pipe={pressures[0]} dt={c.GetProperty("dt")}", error < 1e-12, $"amount error {error:E3}"));
        }
        using var dynamicDoc = JsonDocument.Parse(File.ReadAllText(Path.Combine(researchRoot, "out/record80/native-dynamic.json")));
        foreach (var c in dynamicDoc.RootElement.GetProperty("slip").EnumerateArray())
        {
            var state = new VehiclePhysicsState { Spec = TrainPhysicsCatalog.Fallback("oracle"),
                Slipping = c.GetProperty("slipping").GetBoolean(), SlipRecovery = c.GetProperty("weight").GetSingle() };
            float force = NativeWheelSlip.Apply(state, c.GetProperty("force").GetSingle(), 100000,
                c.GetProperty("limit").GetSingle(), c.GetProperty("sand").GetBoolean(), c.GetProperty("dt").GetSingle());
            double error = Math.Abs(force - c.GetProperty("applied").GetDouble());
            result.Add(($"ARM slip force={c.GetProperty("force")} sand={c.GetProperty("sand")}", error < .02 &&
                state.Slipping == c.GetProperty("afterSlipping").GetBoolean() &&
                Math.Abs(state.SlipRecovery - c.GetProperty("afterWeight").GetSingle()) < 1e-6, $"force error {error:E3} N"));
        }
        foreach (var c in dynamicDoc.RootElement.GetProperty("engineValves").EnumerateArray())
        {
            float handle = c.GetProperty("handle").GetSingle();
            var controls = new TrainPhysicsState { TrainBrake = handle switch {
                0 => TrainBrakeLevel.Release, 1 => TrainBrakeLevel.Initial,
                1.5f => TrainBrakeLevel.Partial, 2 => TrainBrakeLevel.Full, _ => TrainBrakeLevel.Emergency },
                IndependentBrake = c.GetProperty("ind").GetSingle() };
            var air = new PneumaticBrake(TrainPhysicsCatalog.Engine("-1:42004213"));
            air.UpdateNative(controls, c.GetProperty("ind").GetSingle(), true, c.GetProperty("dt").GetSingle());
            var expected = c.GetProperty("amounts").EnumerateArray().Select(v => v.GetDouble()).ToArray();
            var actual = air.Capture();
            double error = expected.Select((v, i) => Math.Abs(v - actual[i])).Max();
            result.Add(($"ARM engine air handle={handle} ind={controls.IndependentBrake} dt={c.GetProperty("dt")}",
                error < 1e-10 && air.CompressorOn == c.GetProperty("compressor").GetBoolean(),
                $"amount error {error:E3}; indices: {string.Join(",", expected.Select((v,i) => $"{i}:{actual[i]-v:E2}"))}"));
        }
        using var dccDoc = JsonDocument.Parse(File.ReadAllText(Path.Combine(researchRoot, "out/record80/native-dcc.json")));
        foreach (var c in dccDoc.RootElement.GetProperty("cases").EnumerateArray())
        {
            double load=1;
            double speed=NativeDccController.Step(c.GetProperty("speed").GetDouble(),c.GetProperty("handle").GetSingle(),
                c.GetProperty("reverser").GetInt32(),c.GetProperty("mass").GetDouble(),c.GetProperty("maxspeed").GetSingle(),
                c.GetProperty("maxaccel").GetSingle(),c.GetProperty("maxdecel").GetSingle(),c.GetProperty("external").GetDouble(),
                ref load,c.GetProperty("dt").GetSingle());
            double error=Math.Abs(speed-c.GetProperty("afterSpeed").GetDouble());
            result.Add(($"ARM DCC v={c.GetProperty("speed")} handle={c.GetProperty("handle")} dir={c.GetProperty("reverser")} dt={c.GetProperty("dt")}",
                error<1e-7 && Math.Abs(load-c.GetProperty("load").GetDouble())<1e-6,$"speed error {error:E3} m/s; load {load}"));
        }
        AddReport81Checks(result);
        using var curves = JsonDocument.Parse(File.ReadAllText(Path.Combine(researchRoot, "out/record84/research/curve-callback-results.json")));
        foreach (var c in curves.RootElement.GetProperty("runs").EnumerateArray())
        {
            double? radius = c.GetProperty("radius").ValueKind == JsonValueKind.Null ? null : c.GetProperty("radius").GetDouble();
            OpenTK.Mathematics.Vector3 Position(double s) => radius is { } r
                ? new((float)(r*Math.Sin(s/r)),0,(float)(-r*(1-Math.Cos(s/r)))) : new((float)s,0,0);
            OpenTK.Mathematics.Vector3 Tangent(double s) => radius is { } r
                ? new((float)Math.Cos(s/r),0,(float)-Math.Sin(s/r)) : new(1,0,0);
            double actual=NativeCurveResistance.Degrees(Position(-5),Tangent(-5),Position(5),Tangent(5));
            double error=Math.Abs(actual-c.GetProperty("value").GetDouble());
            result.Add(($"ARM84 curve callback radius={radius}",error<1e-6,$"curve degrees error {error:E3}"));
        }
        return result;
    }

    private static void AddReport81Checks(List<(string name, bool ok, string detail)> result)
    {
        string researchRoot=Program.ResolveJaLabDir(RuntimePaths.Assets(null));
        string root = Path.Combine(researchRoot, "out/record81/research");
        using var numeric = JsonDocument.Parse(File.ReadAllText(Path.Combine(root, "numeric-results.json")));
        foreach (var c in numeric.RootElement.GetProperty("resistance").EnumerateArray())
        {
            double actual = NativeDccResistance.Force(c.GetProperty("mass").GetDouble(),
                c.GetProperty("speed").GetDouble(), 6, 80, .03, .00017, c.GetProperty("brakeCallback").GetDouble());
            double error = Math.Abs(actual - c.GetProperty("dccForceN").GetDouble());
            result.Add(($"ARM81 DCC resistance v={c.GetProperty("speed")} brake={c.GetProperty("brakeCallback")}",
                error <= 1e-8, $"force error {error:E3} N"));
        }
        foreach (var c in numeric.RootElement.GetProperty("dcc").EnumerateArray())
        {
            double load = 1; var callbacks = new List<float>();
            double speed = NativeDccController.Step(c.GetProperty("speed").GetDouble(), c.GetProperty("handle").GetSingle(),
                c.GetProperty("reverser").GetInt32(), c.GetProperty("mass").GetDouble(), 35, 25000, 45000,
                c.GetProperty("externalAcceleration").GetDouble(), ref load, c.GetProperty("dt").GetSingle(),
                c.GetProperty("bounded").GetBoolean(), callbacks.Add);
            double error = Math.Abs(speed - c.GetProperty("afterSpeed").GetDouble());
            var expectedCallbacks = c.GetProperty("powerDemandCallbacks").EnumerateArray().Select(x => x.GetSingle());
            result.Add(($"ARM81 DCC v={c.GetProperty("speed")} h={c.GetProperty("handle")} dir={c.GetProperty("reverser")} bounded={c.GetProperty("bounded")}",
                error < 1e-6 && Math.Abs(load - c.GetProperty("load").GetDouble()) < 1e-6 && callbacks.SequenceEqual(expectedCallbacks),
                $"speed error {error:E3}; callbacks {string.Join(',',callbacks)}"));
        }
        using var brakes = JsonDocument.Parse(File.ReadAllText(Path.Combine(researchRoot, "out/record82/research/brake-results.json")));
        var original = TrainPhysicsCatalog.Engine("-1:42004213")!;
        foreach (var c in brakes.RootElement.GetProperty("runs").EnumerateArray())
        {
            // This native fixture explicitly supplies EP volume. Keep that
            // override isolated: it does not prove the installed decoder key.
            var volumes = new Dictionary<string,float>(original.Volumes);
            volumes["epreservoir"] = volumes.GetValueOrDefault("epreservoirpipe");
            var engine = new EngineData { Kuid = "ARM81 supplied EP fixture", Volumes = volumes,
                Pressures = original.Pressures, Flowsizes = original.Flowsizes };
            var air = new PneumaticBrake(engine);
            foreach (var reservoir in new[] {air.No3,air.No4,air.Cylinder,air.Independent})
                reservoir.SetPressure((float)PneumaticBrake.Atmosphere);
            var controls = new TrainPhysicsState { TrainBrake = TrainBrakeLevel.Partial };
            double error = 0;
            foreach (var frame in c.GetProperty("trace").EnumerateArray())
            {
                air.UpdateNative(controls,c.GetProperty("independentInput").GetSingle(),true,.1f,
                    c.GetProperty("epSelector").GetInt32(),c.GetProperty("epPosition").GetInt32());
                var actual = air.Capture();
                error = Math.Max(error,frame.GetProperty("amounts").EnumerateArray()
                    .Select((x,i) => Math.Abs(actual[i]-x.GetDouble())).Max());
            }
            result.Add(($"ARM81 valve trajectory independent={c.GetProperty("independentInput")} EP={c.GetProperty("epSelector")}/{c.GetProperty("epPosition")}",
                error < 1e-10,$"maximum reservoir amount error {error:E3}; final differences " +
                string.Join(',',c.GetProperty("trace").EnumerateArray().Last().GetProperty("amounts").EnumerateArray().Select((x,i) => $"{i}:{air.Capture()[i]-x.GetDouble():E3}"))));
        }
        var normal = new PneumaticBrake(original); var raw = new PneumaticBrake(original);
        var half = new TrainPhysicsState { IndependentBrake = .5f };
        for(int i=0;i<30;i++) { normal.Update(half,true,.1f);raw.UpdateNative(half,16,true,.1f); }
        result.Add(("Independent normalized 0.5 maps once to native 16",normal.Capture().SequenceEqual(raw.Capture()),
            $"independent cylinder {normal.Independent.Pressure:E9}"));
    }
}
