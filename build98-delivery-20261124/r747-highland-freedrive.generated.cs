using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using OpenTK.Windowing.Common;
using OpenTK.Windowing.GraphicsLibraryFramework;
using TrainzLab.Assets;
using TrainzLab.Engine;
using TrainzLab.Engine.Surveyor.EditorIntegration;

internal static class Build98ClassicLocalFreeDriveWindowProbe
{
    private const string Map = "highland-valley-industries-legacy";
    private const string Route = "946830:100004:0";
    private const string Marker = "classic-free-drive.json";
    private const BindingFlags Members = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    private sealed record SaveEvidence(int Process, string Save, string Sha, string Assembly,
        string MarkerSha, string[] SourceKeys, string[] Stock);

    private static int Main(string[] args)
    {
        string assets = Environment.GetEnvironmentVariable("B98_CLASSIC_FREE_DRIVE_ASSETS")!;
        string state = Environment.GetEnvironmentVariable("B98_CLASSIC_FREE_DRIVE_STATE")!;
        string output = args[1];
        string payload = Environment.GetEnvironmentVariable("BUILD93_PAYLOAD")
            ?? throw new InvalidOperationException("A packaged Windows runtime is required.");
        AppContext.SetData("APP_CONTEXT_BASE_DIRECTORY", payload + Path.DirectorySeparatorChar);
        if (Environment.GetEnvironmentVariable("B98_CLASSIC_FREE_DRIVE_PHASE") == "registry")
            return VerifyRegistry(assets, payload, output);
        string nativeRuntime = Path.Combine(payload, "runtimes", "win-x64", "native");
        Environment.SetEnvironmentVariable("PATH", nativeRuntime + Path.PathSeparator + Environment.GetEnvironmentVariable("PATH"));
        _ = NativeLibrary.Load(Path.Combine(nativeRuntime, "glfw3.dll"));
        string? phase = Environment.GetEnvironmentVariable("B98_CLASSIC_FREE_DRIVE_PHASE");
        bool restore = phase == "resume", previewOnly = phase == "railyard";
        bool editorOnly = phase == "editor";
        string? singleVehicle = Environment.GetEnvironmentVariable("B98_CLASSIC_FREE_DRIVE_SINGLE_VEHICLE");
        string? importedManifest = null;
        string? queueReferencePath = Environment.GetEnvironmentVariable("B98_CLASSIC_FREE_DRIVE_QUEUE_ORIGINAL");
        string? randomReferencePath = Environment.GetEnvironmentVariable("B98_CARGO_RNG_ORIGINAL");
        string queueCase = Environment.GetEnvironmentVariable("B98_CLASSIC_FREE_DRIVE_QUEUE_CASE") ?? "attached-resource";
        using var queueReference = queueReferencePath is null ? null : JsonDocument.Parse(File.ReadAllBytes(queueReferencePath)); 
        using var randomReference = randomReferencePath is null ? null : JsonDocument.Parse(File.ReadAllBytes(randomReferencePath));
        JsonElement queueCaseSource = queueReference?.RootElement.GetProperty("cases").GetProperty(queueCase) ?? default;
        string[] originalSlots = queueReference is null ? [] :
            queueCaseSource.GetProperty("slots").EnumerateArray().Select(value => value.GetString()!).ToArray();
        var steps = queueReference is null ? [] : queueCaseSource.GetProperty("steps").EnumerateArray().ToArray();
        uint[] originalQuantities = steps.Select(value => value.GetProperty("fields").GetProperty("quantity").GetUInt32()).ToArray();
        byte[][] originalCoverage = steps.Select(value => Convert.FromHexString(value.GetProperty("coverageHex").GetString()!)).ToArray();
        bool instance = queueReference is not null && queueReference.RootElement.TryGetProperty("runtimeProduct", out _);
        bool multiple = instance && queueReference!.RootElement.TryGetProperty("variantNames", out _);
        bool generateMulti = multiple && queueCase == "fresh-multi";
        bool positiveMulti = multiple && queueCase == "positive-multi";
        bool checkInitialAdmission = randomReference is not null && (queueCase == "single-mesh" || positiveMulti);
        bool savedMulti = multiple && !generateMulti && !positiveMulti;
        int variantCount = multiple ? queueCaseSource.GetProperty("meshVariantCount").GetInt32() : 1;
        int finalQueuePhase = savedMulti ? 1 : originalQuantities.Length - 1;
        Vector3[] variantDimensions = multiple ? queueReference!.RootElement.GetProperty("localHalfExtentsTrainz")
            .EnumerateArray().Select(row => new Vector3(row[0].GetSingle(),row[2].GetSingle(),row[1].GetSingle())).ToArray() : [];
        var product = queueReference is null ? default : instance ?
            queueReference.RootElement.GetProperty("runtimeProduct") : queueCaseSource.GetProperty("product");
        string productKuid = queueReference is null ? "" : $"{product[0].GetInt32()}:{product[1].GetInt32()}";
        float massPerUnit = instance ? queueReference!.RootElement.GetProperty("unitMass").GetSingle() : 1;
        Matrix4[] fixtureMounts = instance ? originalSlots.Select(name =>
        {
            var point = queueReference!.RootElement.GetProperty("points").GetProperty(name);
            float[] orientation = name == "a.cargo03" ? [0,-1,0,1,0,0,0,0,1] : [1,0,0,0,1,0,0,0,1];
            return VehicleBoneCatalogue.ToRenderMatrix(new(point[0].GetSingle(), point[1].GetSingle(), point[2].GetSingle()), orientation);
        }).ToArray() : [];
        string step = "Source preparation";
        var checks = new List<object>();
        string assembly = Hash(typeof(TrainzLabWindow).Assembly.Location);
        string marker = Hash(Path.Combine(assets, "maps", Map, Marker));
        string evidencePath = Path.Combine(state, "classic-free-drive-check.json");
        string? error = null;
        TrainzLabWindow? window = null;
        try
        {
            Require(previewOnly || editorOnly || restore == File.Exists(evidencePath), "Use a new writer state or the exact cold-reader input.");
            if (singleVehicle is not null)
            {
                string userData = Path.Combine(state, "UserData");
                if (!restore && (!(previewOnly || editorOnly) || !Directory.Exists(state)))
                {
                    Require(!Directory.Exists(state), "Use a new private state for the portable single-car placement.");
                    string package = Environment.GetEnvironmentVariable("B98_CLASSIC_FREE_DRIVE_VEHICLE_PACKAGE")
                        ?? throw new InvalidOperationException("Supply the portable single-car package.");
                    string inbox = Path.Combine(userData, "editing", "kuid-inbox");
                    Directory.CreateDirectory(inbox);
                    File.Copy(package, Path.Combine(inbox, "vehicle.tlkuid"));
                    AssetLoader.ApplyAndroidLocalContentAtStartup98(assets, userData);
                }
                string leaf = singleVehicle.Replace(':', '-');
                string installedManifest = Path.Combine(userData, "local", "vehicles", leaf, "vehicle.json");
                Require(File.Exists(installedManifest), "Startup did not publish the exact portable traincar.");
                importedManifest = Hash(installedManifest).ToLowerInvariant();
            }
            using var activation = new StockActivationGuard();
            window = new TrainzLabWindow(new EngineOptions
            {
                AssetsDir = assets, StateDir = state, LogDir = Path.Combine(output, "logs"),
                ShellMode = true, ShellWidth = 1380, ShellHeight = 720, Vm = true, Hidden = true,
            });
            Show(window);
            window.Context.MakeCurrent();
            Call(window, "OnLoad");
            RequireBackground();
            Call(window, "ShellFocusChanged", true, false);
            Set(Get(window, "_shellSettings")!, "AutoPauseOnFocusLoss", false);
            var timer = Stopwatch.StartNew();
            var frame = new FrameEventArgs(1d / 30d);
            string State() => Get(window, "_shellState")!.ToString()!;
            string Message() => Convert.ToString(Get(window, "_shellMessage")) ?? "";
            void Pump()
            {
                if (timer.Elapsed > TimeSpan.FromSeconds(140))
                    throw new TimeoutException($"{step} timed out in {State()}. {Message()}");
                GLFW.PollEvents();
                if (Get(window, "_shellFocus") is false) Call(window, "ShellFocusChanged", true, false);
                Call(window, "OnUpdateFrame", frame);
                Call(window, "OnRenderFrame", frame);
                if (State() == "Error" || Message().StartsWith("Load refused:", StringComparison.Ordinal))
                    throw new InvalidDataException($"{step} refused. {Message()}");
                if (State() == "Loading") System.Threading.Thread.Sleep(1);
            }
            void Until(string phase, Func<bool> ready)
            {
                step = phase;
                while (!ready()) Pump();
            }
            object? Control(string id)
            {
                Call(window, "LayoutShellControls");
                return ((IEnumerable)Get(window, "_shellControls")!).Cast<object>()
                    .SingleOrDefault(item => Equals(Get(item, "Id"), id));
            }
            void Click(string id)
            {
                Require(Control(id) is { } item && Get(item, "Enabled") is true, $"Missing enabled control {id}. {Message()}");
                Call(window, "ShellSyntheticClick", id);
            }
            void Pass(string name, object facts)
            {
                checks.Add(new { name, facts });
                Console.WriteLine("PASS " + name);
            }
            (TrainSim World, Scene Scene, NativeNormalSession Native, GslHost Host) Owners()
                => ((TrainSim)Get(window, "_sim")!, (Scene)Get(window, "_scene")!,
                    (NativeNormalSession)Get(window, "_nativeSession")!, (GslHost)Get(window, "_gslHost")!);
            NativeSessionRandom SessionRandom() => (NativeSessionRandom)Get(Owners().Native, "_random")!;
            JsonElement RandomReference(string name) => randomReference!.RootElement.GetProperty("cases").GetProperty(name);
            static NativeOriginalRandom.Snapshot RngSnapshot(JsonElement value) => new(value.GetProperty("index").GetInt32(),
                value.GetProperty("words").EnumerateArray().Select(word => word.GetUInt32()).ToArray());
            static bool EqualRandom(NativeOriginalRandom.Snapshot left, NativeOriginalRandom.Snapshot right)
                => left.Index == right.Index && left.Words.SequenceEqual(right.Words);
            void Drive(Train train)
            {
                var car = train.Vehicles[0];
                var before = car.SourceGeometry!.Coordinate;
                Until("DCC is enabled for installed stock", () => Get(window, "PlayerDrivingInputAllowed93") is true &&
                    Control("hud-dcc") is { } dcc && Get(dcc, "Enabled") is true);
                Call(window, "SetDriverDcc", .4f);
                bool Moved() => car.SourceGeometry?.Coordinate is { } after &&
                    (after.Edge != before.Edge || MathF.Abs(after.Distance - before.Distance) >= .25f);
                for (int i = 0; i < 270 && !Moved(); i++) Pump();
                Require(Moved(), $"Ordinary DCC did not move {car.Spec.Traincar}. {Get(window, "_driverNotice")}");
                Call(window, "SetDriverDcc", 0f);
                Pass("Ordinary DCC moves the installed train", new { car.Spec.Traincar, before, after = car.SourceGeometry!.Coordinate });
            }

            NativeProductInventory.QueueState ReadQueue(NativeProductInventory.Snapshot productState, int phaseIndex)
            {
                var queue = productState.Queues.Single();
                Require(productState.Valid() && queue.Name == "tank" && queue.ProductKuid == productKuid &&
                    queue.Capacity == 4 && queue.Quantity == originalQuantities[phaseIndex] && queue.MassPerUnit == massPerUnit &&
                    (queue.AttachmentPoints ?? []).SequenceEqual(originalSlots) &&
                    (queue.InstanceVariants is not null) == instance &&
                    (!multiple || Get(queue,"InstanceVariantCount") is byte count && count == variantCount) &&
                    (queue.InstanceVariants ?? []).SequenceEqual(originalCoverage[phaseIndex]),
                    "The saved Product, quantity, attachment order or instance variants differ from the expected queue.");
                return queue;
            }
            void DrawCargo(TrainVehicle car, int phaseIndex, byte[]? visualChoices = null)
            {
                if (!instance) return;
                var (_, scene, _, _) = Owners();
                int ci = (int)Get(car, "SourceConsistIndex")!, vi = (int)Get(car, "SourceVehicleIndex")!;
                var group = scene.Consists[ci];
                int first = group.VehiclePartStarts[vi];
                var cargo = group.Parts.Skip(first).Take(group.VehiclePartCounts[vi])
                    .Where(part => Get(part, "QueueInstanceCargo98") is true).ToArray();
                var body = group.Parts[first];
                Require(cargo.Length == variantCount, "Shared scene did not admit every rigid Product variant.");
                var slots = Enumerable.Range(0, variantCount).Select(variant =>
                    (visualChoices ?? originalCoverage[phaseIndex]).Select((value, slot) => (value, slot))
                        .Where(entry => entry.value == variant + 1).Select(entry => entry.slot).ToArray()).ToArray();
                var phaseName = step;
                Until("Scene publishes the original cargo instances", () =>
                    cargo.Select((part,variant) => scene.VehicleAnimationDrawInstances(part)?.Count == slots[variant].Length).All(ready=>ready) &&
                    scene.VehicleAnimationState(ci, vi)?.Ready == true);
                step = phaseName;
                var bounds = new List<object>();
                for (int variant = 0; variant < variantCount; variant++)
                {
                    var part = cargo[variant];
                    if (multiple)
                    {
                        var dimensions = variantDimensions[variant];
                        Require((part.LocalMin - new Vector3(-dimensions.X,0,-dimensions.Z)).Length < .002f &&
                            (part.LocalMax - dimensions).Length < .002f,
                            "The shared scene attached a different independent mesh to this saved variant index.");
                    }
                    var draws = scene.VehicleAnimationDrawInstances(part)!;
                    var expected = slots[variant].Select(slot => fixtureMounts[slot] * body.Model).ToArray();
                    Require(draws.Select(draw => draw.Model).Zip(expected).All(pair => Close(pair.First, pair.Second)),
                        "Shared Driver rendering changed an authored variant's attachment matrix.");
                    if (expected.Length == 0)
                    {
                        Require(part.SourceInstanceModels is { Count: 0 }, "An unoccupied variant left a shadow instance.");
                        continue;
                    }
                    Vector3 min = new(float.PositiveInfinity), max = new(float.NegativeInfinity);
                    foreach (var matrix in expected)
                        foreach (float x in new[]{part.LocalMin.X,part.LocalMax.X})
                        foreach (float y in new[]{part.LocalMin.Y,part.LocalMax.Y})
                        foreach (float z in new[]{part.LocalMin.Z,part.LocalMax.Z})
                        {
                            Vector3 point = Vector3.TransformPosition(new(x,y,z),matrix);
                            min = Vector3.ComponentMin(min,point);
                            max = Vector3.ComponentMax(max,point);
                        }
                    Require((min-part.WorldMin).Length < .002f && (max-part.WorldMax).Length < .002f,
                        "Shared scene bounds differ from the authored mounted Product geometry.");
                    bounds.Add(new { variant = variant + 1, slots = slots[variant], min=part.WorldMin.ToString(), max=part.WorldMax.ToString() });
                }
                Pass("Shared Driver cargo placement and bounds", new { phaseIndex, quantity = (visualChoices ?? originalCoverage[phaseIndex]).Length, bounds });
            }
            void Transfer(TrainVehicle car, GslHost host)
            {
                var productState = car.Dynamics.Products!;
                var changed = new List<uint>();
                productState.Queues.Single().QuantityChanged += queue => changed.Add(queue.Quantity);
                ReadQueue(productState.Capture(), 0);
                DrawCargo(car, 0);
                uint Apply(string operation, string product, uint amount)
                {
                    var args = JsonSerializer.SerializeToElement(new
                    { vehicle = car.SourceKey, queue = "tank", operation, product, amount });
                    return (uint)Get(Call(host, "ObserveNativeProductQueues78", args)!, "value")!;
                }
                Require(Apply("CreateProduct", "-3:10002", 1) == 0 && changed.Count == 0,
                    "The exact singleton filter admitted a different Product.");
                if (generateMulti)
                {
                    var original = RandomReference("seven-mesh");
                    var shared = SessionRandom();
                    shared.RestoreOriginal(RngSnapshot(original.GetProperty("randomBefore")));
                    uint previous = 0;
                    for (int i = 1; i <= finalQueuePhase; i++)
                    {
                        uint target = originalQuantities[i];
                        uint amount = target > previous ? target-previous : previous-target;
                        Require(Apply(target > previous ? "CreateProduct" : "DestroyProductMatching", productKuid, amount) == amount,
                            "The ordinary ProductQueue did not transfer the exact quantity.");
                        ReadQueue(productState.Capture(), i);
                        previous = target;
                    }
                    var exact = RngSnapshot(original.GetProperty("randomAfter"));
                    Require(EqualRandom(shared.CaptureOriginal()!,exact) && changed.SequenceEqual(originalQuantities.Skip(1)),
                        "Synchronous ProductQueue mutations did not end at the captured original random state.");
                    DrawCargo(car, finalQueuePhase);
                    Pass("Normal ProductQueue replays native generated variants",
                        new { changed, coverage = Convert.ToHexString(originalCoverage[finalQueuePhase]), rngIndex = exact.Index });
                    return;
                }
                if (positiveMulti)
                {
                    var shared = SessionRandom();
                    var before = shared.CaptureOriginal()!;
                    Require(Apply("DestroyProductMatching", productKuid, 1) == 1,
                        "Ordinary unload could not release one initially authored unit.");
                    var remaining = ReadQueue(productState.Capture(), finalQueuePhase);
                    Require(EqualRandom(shared.CaptureOriginal()!,before) && changed.SequenceEqual(new[]{remaining.Quantity}),
                        "Unloading generated starting cargo consumed randomness or changed the wrong unit count.");
                    DrawCargo(car, finalQueuePhase);
                    Pass("Ordinary unload retains the prefix of the runtime-generated starting cargo",
                        new { remaining.Quantity, coverage = Convert.ToHexString(remaining.InstanceVariants!) });
                    return;
                }
                if (savedMulti)
                {
                    var random = SessionRandom();
                    var before = random.CaptureOriginal() ?? throw new InvalidDataException("The exact shared R250 owner is absent.");
                    if (typeof(NativeSessionRandom).GetMethod("DrawCargoVariants98",Members) is null)
                    {
                        try
                        {
                            _ = Apply("CreateProduct", productKuid, 1);
                            throw new InvalidOperationException("Expected a refusal for new variant generation.");
                        }
                        catch (InvalidDataException failure) when (failure.Message.Contains("original cargo random placement", StringComparison.Ordinal)) {}
                    }
                    Require(changed.Count == 0, "A refused creation changed physical inventory.");
                    ReadQueue(productState.Capture(), 0);
                    Require(Apply("DestroyProductMatching", productKuid, 1) == 1, "Normal ProductQueue could not unload the last saved slot.");
                    var remaining = ReadQueue(productState.Capture(), finalQueuePhase);
                    var after = random.CaptureOriginal()!;
                    Require(before.Index == after.Index && before.Words.SequenceEqual(after.Words),
                        "Saved-variant replay and unload unexpectedly consumed the session's shared R250 state.");
                    DrawCargo(car, finalQueuePhase);
                    Require(changed.SequenceEqual(new[] { remaining.Quantity }), "Normal unload changed the wrong physical slots.");
                    Pass("Saved variants retain prefix through ordinary ProductQueue unload", new
                    { remaining.Quantity, remaining.AttachmentPoints, coverage = Convert.ToHexString(remaining.InstanceVariants!),
                        rngIndex = after.Index, car.SourceKey });
                    return;
                }
                Require(Apply("CreateProduct", productKuid, 2) == 2, "Normal ProductQueue could not load two units.");
                ReadQueue(productState.Capture(), 1);
                DrawCargo(car, 1);
                Require(Apply("DestroyProductMatching", productKuid, 1) == 1, "Normal ProductQueue could not unload one unit.");
                ReadQueue(productState.Capture(), 2);
                DrawCargo(car, 2);
                Require(Apply("CreateProduct", productKuid, 1) == 1, "Normal ProductQueue could not refill one unit.");
                ReadQueue(productState.Capture(), 3);
                DrawCargo(car, 3);
                if (originalQuantities.Length > 4)
                {
                    Require(Apply("DestroyProductMatching", productKuid, 3) == 3, "Normal ProductQueue could not fully unload.");
                    ReadQueue(productState.Capture(), 4);
                    DrawCargo(car, 4);
                    Require(Apply("CreateProduct", productKuid, 3) == 3, "Normal ProductQueue could not reload all three units.");
                    ReadQueue(productState.Capture(), 5);
                    DrawCargo(car, 5);
                }
                var final = ReadQueue(productState.Capture(), originalQuantities.Length - 1);
                Require(changed.SequenceEqual(originalQuantities.Skip(1)), "The physical queue notifications differ on mutation.");
                Pass("Physical ProductQueue filters, loads, unloads and refills", new
                { queueCase, initial = originalQuantities[0], changed, final.AttachmentPoints,
                    instanceVariants = Convert.ToHexString(final.InstanceVariants ?? []), car.SourceKey });
            }

            Until("Main Menu", () => State() == "MainMenu" && Control("main-routes") is not null);
            if (previewOnly)
            {
                Require(instance && singleVehicle is not null, "Supply the installed authored fixture for the Railyard check.");
                Click("main-railyard");
                RailyardPreview? preview = null;
                Until("Normal Railyard opens", () => State() == "Railyard" && (preview = Get(window, "_railyardPreview") as RailyardPreview) is not null);
                string key = singleVehicle![..singleVehicle.LastIndexOf(':')];
                var selected = preview!.Catalog.Entries.Single(entry => entry.Kuid == key);
                Require(Call(window, "TrySelectRailyard98", selected) is true, "Normal Railyard rejected the prepared cargo wagon.");
                Pump();
                var cargo = selected.Template.Parts.Select((part,index) => (part,index))
                    .Where(row => Get(row.part,"QueueInstanceCargo98") is true).ToArray();
                Require(preview.Selected == selected && preview.Animation!.Ready && cargo.Length == variantCount,
                    "Railyard did not prepare all exact Product variants.");
                var gpuMeshes = (IDictionary)Get(preview,"_meshes")!;
                byte[] previewChoices = positiveMulti ? [] : originalCoverage[0];
                var published = preview.Vehicle.TakeLast(previewChoices.Length).ToArray();
                int occurrence = 0;
                for (int variant = 0; variant < cargo.Length; variant++)
                {
                    var (part,index) = cargo[variant];
                    var expected = previewChoices.Select((choice,slot) => (choice,slot))
                        .Where(row=>row.choice==variant+1).Select(row=>fixtureMounts[row.slot]).ToArray();
                    var poses = preview.Animation.PartInstancePoses(index)!;
                    Require(poses.Count == expected.Length, "Railyard selected the wrong variant for the saved slot.");
                    for (int slot = 0; slot < expected.Length; slot++)
                    {
                        var draw = published[occurrence++];
                        Require(Close(poses[slot],expected[slot]) && Close(draw.Model,expected[slot]) &&
                            ReferenceEquals(draw.Mesh,gpuMeshes[part.MeshId]) && draw.Mesh.IsGpuResident,
                            "Railyard changed the exact occupied Product mesh or its authored mounting pose.");
                    }
                }
                if (positiveMulti)
                {
                    Require(preview.SourceInstanceCount == selected.Template.Parts.Count-cargo.Length && occurrence==0,
                        "Railyard invented physical variant choices for the fresh package.");
                    step = "Railyard Information and scrollbar use the authored cargo text";
                    if (Get(window,"_railyardInfo") is false) Click("railyard-info");
                    Pump();
                    const string initial = "Initial cargo on placement includes 3 units in tank";
                    Require(Get(window,"_railyardInfo") is true && Get(window,"_railyardCollapsed") is false,
                        "The ordinary Railyard Info control did not open its panel.");
                    string information = (string)Get(selected,"InformationText98")!;
                    Require(information == (selected.Description.Length == 0 ? initial : selected.Description + "\n\n" + initial),
                        "Railyard must preserve the authored description and append the initial cargo count.");
                    float w = (float)Get(window,"ShellUiW")!, h = (float)Get(window,"ShellUiH")!;
                    float density = (float)Get(window,"_railyardInfoWrapDensity98")!;
                    var rawLines = (List<string>)Call(window,"PrepareRailyardInfoLines98",selected.Description,density)!;
                    var fullLines = (List<string>)Call(window,"PrepareRailyardInfoLines98",information,density)!;
                    Call(window,"StepRailyardInfo98",1000);
                    int desktopMaximum = (int)Get(window,"_railyardInfoScroll")!;
                    Require(Equals(Get(window,"_railyardInfoText"),information),
                        "The desktop scrollbar replaced the wrapped initial cargo text.");
                    Pump();
                    Require(Equals(Get(window,"_railyardInfoText"),information) &&
                        ((List<string>)Get(window,"_railyardInfoLines")!).SequenceEqual(fullLines),
                        "The normal desktop Railyard frame retained a different wrapped description.");
                    if (selected.Description.Length != 0)
                    {
                        Require(desktopMaximum > 0 && fullLines.Count == rawLines.Count + 2,
                            "The long authored description did not exercise overflow with the added cargo line.");
                        Require(Call(window,"RailyardThumbGeometry88",w,h) is ValueTuple<float,float,float,float,float,float,int> desktop &&
                            desktop.Item7 == desktopMaximum, "The desktop scrollbar and scroll control disagree.");
                    }
                    Pass(step,new { information, rawLines = rawLines.Count, fullLines = fullLines.Count, desktopMaximum });

                    step = "Windows invocation of mobile Railyard overflow layout";
                    int width = window.ClientSize.X, height = window.ClientSize.Y;
                    var geometry = ((float X,float Y,float Width,float Height,float Row,float Density,int Count))
                        Call(window,"MobileRailyardGeometry87",(float)width,(float)height)!;
                    var mobileLines = (List<string>)Call(window,"PrepareRailyardInfoLines98",information,3.3f)!;
                    int visible = Math.Max(1,(int)((geometry.Height - 24*geometry.Density)/(20*geometry.Density)));
                    int mobileMaximum = Math.Max(0,mobileLines.Count - visible);
                    ((IList)Get(window,"_shellControls")!).Clear();
                    Call(window,"LayoutMobileRailyard87",(float)width,(float)height);
                    Set(window,"_railyardInfoScroll",1000);
                    object ui = Get(window,"_ui")!;
                    Call(ui,"Begin",width,height);
                    try { Call(window,"DrawMobileRailyard87",(float)width,(float)height); }
                    finally { Call(ui,"End"); }
                    Require(Equals(Get(window,"_railyardInfoScroll"),mobileMaximum),
                        "The mobile panel clamped its description without the authored cargo line.");
                    if (selected.Description.Length != 0)
                        Require(mobileMaximum > 0,"The long independently authored description did not overflow the mobile panel.");
                    Pass(step,new { information, visible, mobileMaximum, wrappedLines = mobileLines.Count,
                        platform = "Windows GL, production mobile layout body invoked directly" });
                }
                Pass(step, new { key, cargoInstances = occurrence, sourceInstances = preview.SourceInstanceCount });
            }
            else if (editorOnly)
            {
                Require(positiveMulti && singleVehicle is not null, "Supply the prepared positive cargo fixture.");
                Click("main-routes");
                Until("Highland is selectable for Edit Route", () => State()=="Routes" && Control("route-"+Map) is not null);
                Click("route-"+Map);
                Click("browser-edit");
                Until("Highland Edit Route opens the ordinary Surveyor stock owner", () => State()=="Surveyor" &&
                    Get(window,"_surveyorDesktop90") is SurveyorEditorDesktop);
                var editor = (SurveyorEditorSession)Get(window,"_surveyorEditor90")!;
                var desktop = (SurveyorEditorDesktop)Get(window,"_surveyorDesktop90")!;
                var exact = editor.NativeStockPalette93.Single(row=>row.Vehicle.Resource.ToString()==singleVehicle);
                Call(desktop,"SelectTrainStock98",exact.Key);
                Pump();
                Require(desktop.Status.Contains("3 units in tank",StringComparison.Ordinal),
                    "Ordinary Surveyor selection lost the authored physical initialization quantity.");
                Pass("Surveyor stock selection displays the source initial amount",new {resource=singleVehicle,desktop.Status});
            }
            else if (restore)
            {
                var evidence = JsonSerializer.Deserialize<SaveEvidence>(File.ReadAllBytes(evidencePath))!;
                Require(Get(window, "_scene") is null && Get(window, "_sim") is null && evidence.Process != Environment.ProcessId &&
                    evidence.Assembly == assembly && evidence.MarkerSha == marker && Hash(evidence.Save) == evidence.Sha,
                    "A new process must resume the exact recorded preparation and save bytes.");
                Click("main-saved");
                Until("Saved Sessions lists the writer save", () => Control("saved-row-0") is not null);
                Click("saved-row-0");
                Click("saved-resume");
                Until("Saved Sessions resumes Highland in a fresh process", () => State() == "Paused" &&
                    Get(window, "_lastShellRestoreSucceeded83") is true);
                var (world, scene, native, host) = Owners();
                var restored = world.Trains.Single();
                Require(native.Origin == NativeNormalSessionOrigin.Restored && scene.Assets.MapId == Map &&
                    scene.Assets.AuthoredSession is null && scene.Assets.RouteQuickDrive115?.RouteKuid == Route &&
                    restored.Vehicles.Select(car => car.SourceKey).SequenceEqual(evidence.SourceKeys) &&
                    restored.Vehicles.Select(car => car.Spec.Traincar).SequenceEqual(evidence.Stock) && Hash(evidence.Save) == evidence.Sha,
                    "The cold resume changed the route, stock, identities, or writer bytes.");
                Pass(step, new { evidence.Process, reader = Environment.ProcessId, evidence.Sha, evidence.Stock });
                if (queueReference is not null)
                {
                    var restoredCar = restored.Vehicles.Single();
                    if (generateMulti || positiveMulti)
                    {
                        var saved = SnapshotStore.Load(evidence.Save,out string reason) ?? throw new InvalidDataException(reason);
                        Require(saved.Native?.World.OriginalRandom is { } expected && EqualRandom(SessionRandom().CaptureOriginal()!,expected),
                            "Normal Saved Sessions did not restore the exact shared R250 continuation.");
                    }
                    var queue = ReadQueue(restoredCar.Dynamics.Products!.Capture(), finalQueuePhase);
                    DrawCargo(restoredCar, finalQueuePhase);
                    Pass("Cold native resume retains exact queue quantity and attachment order",
                        new { queueCase, queue.Quantity, queue.AttachmentPoints, coverage = Convert.ToHexString(queue.InstanceVariants ?? []),
                            restoredCar.SourceKey, evidence.Sha });
                    if (savedMulti)
                    {
                        var transfer = JsonSerializer.SerializeToElement(new
                        { vehicle = restoredCar.SourceKey, queue = "tank", operation = "DestroyProductMatching", product = productKuid, amount = 2 });
                        Require((uint)Get(Call(host,"ObserveNativeProductQueues78",transfer)!,"value")! == 2,
                            "Ordinary cold-restored inventory did not release both saved units.");
                        ReadQueue(restoredCar.Dynamics.Products!.Capture(), 2);
                        DrawCargo(restoredCar, 2);
                    }
                    if (generateMulti)
                    {
                        var physical = restoredCar.Dynamics.Products!;
                        uint Move(string operation,uint amount)
                        {
                            var args = JsonSerializer.SerializeToElement(new { vehicle = restoredCar.SourceKey, queue = "tank", operation, product = productKuid, amount });
                            return (uint)Get(Call(host,"ObserveNativeProductQueues78",args)!,"value")!;
                        }
                        Require(Move("DestroyProductMatching",3)==3,"Cold inventory failed to unload its occupied variants.");
                        DrawCargo(restoredCar,0);
                        var shared = SessionRandom();
                        var current = shared.CaptureOriginal()!;
                        var words = (uint[])current.Words.Clone();
                        words[current.Index] = words[(current.Index+250-147)%250] ^ uint.MaxValue;
                        var forced = new NativeOriginalRandom.Snapshot(current.Index,words);
                        shared.RestoreOriginal(forced);
                        var expected = NativeOriginalRandom.FromSnapshot(forced);
                        Require(expected.NextWord()==uint.MaxValue && Move("CreateProduct",1)==1 &&
                            physical.Capture().Queues.Single().InstanceVariants!.SequenceEqual(new byte[]{8}) &&
                            EqualRandom(shared.CaptureOriginal()!,expected.Capture()),
                            "Cold live loading did not preserve the original occupied endpoint and advance the shared R250.");
                        DrawCargo(restoredCar,1,[originalCoverage[finalQueuePhase][0]]);
                        Pass("Out-of-table native draw retains prior mesh in the reused live slot",
                            new { wireVariant=8, priorVariant=originalCoverage[finalQueuePhase][0] });
                    }
                }
                Call(window, "ResumeShell", "Classic local Free Drive continuation");
                if (singleVehicle is null) Drive(restored);
                if (Environment.GetEnvironmentVariable("B98_CLASSIC_FREE_DRIVE_INSPECT") is { Length: > 0 } inspection)
                {
                    Click("hud-camera");
                    Until("Driver Camera views offers Chase view", () => Control("hud-view-1") is not null);
                    Click("hud-view-1");
                    Until("Chase view shows the restored train", () => Get(window, "_driverCameraMode") is "Chase view" &&
                        Get(window, "DriverMapVisible") is false);
                    Pump();
                    GL.ReadBuffer(ReadBufferMode.Front);
                    Call(window, "SaveScreenshot", inspection);
                }
            }
            else
            {
                Click("main-routes");
                Until("Highland listed in Routes", () => State() == "Routes" && Control("route-" + Map) is not null);
                Click("route-" + Map);
                Click("routes-sessions");
                string id = "route-quickdrive:" + Map;
                Until("Local Free Drive listed in Sessions", () => State() == "Sessions" && Control("session-" + id) is not null);
                var session = ((IEnumerable<ShellSession>)Get(window, "_shellSessions")!).Single(row => row.Id == id);
                Require(session.Name == "Free Drive (local)" && session.Kind == "classic-local-free-drive" &&
                    session.AuthoredProfileId is null && session.SourceIdentity == Route && session.State == "playable" &&
                    (Get(Control("session-" + id)!, "Text") as string)?.Contains("Free Drive (local)", StringComparison.Ordinal) == true,
                    "Sessions must distinguish the local route session from an authored profile.");
                Click("session-" + id);
                Click("sessions-drive");
                Until("Highland native route-only Driver starts", () => State() == "Driver" && Get(window, "_nativeSession") is not null);
                var (world, scene, _, host) = Owners();
                Require(scene.Assets.RouteQuickDrive115?.RouteKuid == Route && scene.Assets.AuthoredSession is null &&
                    world.Trains.Count == 0 && world.IdentityPool is not null && host.CurrentSession is null,
                    "Driver must start in the empty native map-only world.");
                Pass(step, new { route = Route, scene.Assets.MapId, engine = scene.Assets.RouteQuickDrive115!.Hash, scenery = scene.Assets.Placements.Count });

                Until("Quick Drive shows the empty-world placement guide", () => Control("quick-tip-accept") is not null);
                Click("quick-tip-accept");
                Click("quick-tip-accept");
                NativeUserConsistDefinition89? definition = null;
                if (singleVehicle is null)
                    Click("quick-newtrain-0");
                else
                {
                    string templateKey = singleVehicle[..singleVehicle.LastIndexOf(':')];
                    var model = QuickDriveVehicleTemplates.Load(scene.Assets,
                        Path.Combine(assets, "catalog", "quickdrive_vehicle_templates.json"))[templateKey];
                    Require(!model.Spec.Powered && model.Spec.Traincar == templateKey,
                        "The portable single-car fixture requires the exact unpowered model.");
                    var descriptor = new QuickDriveSavedVehicle(templateKey, true) { LocalModelSha256 = importedManifest };
                    definition = NativeUserConsistDefinition89.Create(Guid.NewGuid(), model.Name, [descriptor],
                        File.ReadAllBytes(Path.Combine(assets, "catalog", "quickdrive_vehicle_templates.json")));
                    var selected = new QuickDriveSavedConsist("", definition.Name, definition.Vehicles, definition.DefinitionSha256);
                    Call(window, "BeginQuickDrivePlacement98", selected, null, definition);
                }
                var consist = (QuickDriveSavedConsist)Get(window, "_quickDrivePlacementConsist")!;
                var templates = (IReadOnlyDictionary<string, QuickDriveVehicleTemplate>)Get(window, "_quickDriveVehicleTemplates")!;
                var route = world.AuthoredGeometry!.Route;
                Train? placed = null;
                foreach (uint edge in route.Source.Links.Keys.OrderByDescending(key => route.Route.TryLength((int)key, out float len) ? len : 0))
                {
                    if (!route.Route.TryLength((int)edge, out float length)) continue;
                    var coordinate = new NativeTrackCoordinate((int)edge, length * .75f, false);
                    NativeQuickDrivePlacementPlan proposal;
                    try
                    {
                        proposal = definition is null
                            ? NativeQuickDrivePlacement.Prepare(world, scene.Assets, consist, templates, coordinate)
                            : NativeQuickDrivePlacement.PrepareUser89(world, scene.Assets, definition, templates, coordinate);
                    }
                    catch (InvalidDataException) { continue; }
                    NativeOriginalRandom.Snapshot? singleAfter = null;
                    if (checkInitialAdmission)
                    {
                        var shared = SessionRandom();
                        var captured = RandomReference(positiveMulti ? "three-mesh-units" : "one-mesh");
                        var before = RngSnapshot(captured.GetProperty("randomBefore"));
                        var expect = NativeOriginalRandom.FromSnapshot(before);
                        for (int created = 0; created < originalQuantities[0]; created++) _ = expect.NextWord();
                        singleAfter = expect.Capture();
                        if (positiveMulti)
                            Require(EqualRandom(singleAfter,RngSnapshot(captured.GetProperty("randomAfter"))),
                                "Fixture construction uses a different source capture of initial draws.");
                        shared.RestoreOriginal(before);
                        const string Hook = "_prepareQuickDrivePublication";
                        var publication = (Func<NativeQuickDrivePlacementPlan,NativeQuickDriveAdmissionStep>)Get(world,Hook)!;
                        Set(world,Hook,new Func<NativeQuickDrivePlacementPlan,NativeQuickDriveAdmissionStep>(rejected =>
                        {
                            var originalStep = publication(rejected);
                            return new(() =>
                            {
                                ReadQueue(rejected.Train.Vehicles.Single().Dynamics!.Products!.Capture(),0);
                                Require(EqualRandom(shared.CaptureOriginal()!,singleAfter!),
                                    "The rejected proposal never reached genuine cargo generation.");
                                throw new InvalidOperationException("Cargo RNG rollback fixture");
                            },originalStep.Rollback);
                        }));
                        try
                        {
                            Require(!world.TryAdmitQuickDrivePlacement(proposal,out string refusal) &&
                                refusal.Contains("Cargo RNG rollback fixture",StringComparison.Ordinal) &&
                                world.Trains.Count==0 && proposal.Train.Vehicles.Single().Dynamics!.Products is null &&
                                EqualRandom(shared.CaptureOriginal()!,before),
                                "A late normal placement refusal did not restore the exact RNG and physical cargo state.");
                        }
                        finally { Set(world,Hook,publication); }
                        Pass("Late ordinary Quick Drive failure rolls back cargo state and shared R250", new { before.Index });
                    }
                    Require(Call(window, "HandleQuickDrivePlacementTrackClick", coordinate) is true,
                        "The installed consist was refused by the ordinary track placement owner.");
                    placed = Get(window, "_quickDriveLastPlacedTrain") as Train;
                    if (singleAfter is not null)
                    {
                        var queue = ReadQueue(placed!.Vehicles.Single().Dynamics!.Products!.Capture(),0);
                        Require(EqualRandom(SessionRandom().CaptureOriginal()!,singleAfter),
                            "Fresh initial cargo placement did not consume the exact original draws.");
                        Pass(positiveMulti ? "Fresh positive multi-variant placement matches the native initial draws"
                                           : "Fresh positive-count single-mesh placement consumes one original shared draw",
                            new {singleAfter.Index, queue.Quantity, coverage=Convert.ToHexString(queue.InstanceVariants!)});
                    }
                    break;
                }
                Require(placed is not null && world.Trains.Single() == placed && placed.Vehicles.Count > 0 &&
                    placed.Vehicles.All(world.ValidateQuickDriveVehicleOrigin), "No native installed consist was placed.");
                if (definition is null)
                    Pass("Quick Drive places installed stock on source rail", new { stock = placed!.Vehicles.Select(car => car.Spec.Traincar) });
                else
                {
                    var car = placed!.Vehicles.Single();
                    Require(car.Spec.Traincar == definition.Vehicles.Single().Kuid && !car.Spec.Powered &&
                        car.SourceGeometry is not null, "Placement must publish the exact unpowered local vehicle on authored rail.");
                    Pump();
                    Pass("Quick Drive places the exact imported passive vehicle on source rail", new
                    {
                        resource = singleVehicle, manifest = importedManifest, car.Spec.Traincar, car.SourceKey,
                        coordinate = car.SourceGeometry!.Coordinate,
                    });
                }
                Click("quick-placement-close");
                Call(window, "ResumeShell", "Deliver Quick Drive placement completion");
                Until("Quick Drive placement completion", () => Control("quick-ok") is not null && Get(window, "_quickDriveReopenPending") is false);
                Click("quick-ok");
                if (Control("quick-tip-accept") is not null) Click("quick-tip-accept");
                if (definition is null) Drive(placed);
                if (queueReference is not null) Transfer(placed!.Vehicles.Single(), host);

                step = "Normal Driver Save Game dialog";
                Call(window, "PauseShell", "Classic local Free Drive checkpoint");
                Click("hud-menu");
                Click("hud-menu-save");
                Until("Normal save-name dialog", () => Control("save-name-accept") is not null);
                string savePath = (string)Get(window, "ShellSavePath")!;
                Require(!File.Exists(savePath), "Use a fresh save output.");
                Click("save-name-accept");
                Until("Normal Save Game commits its checkpoint", () => File.Exists(savePath) && Message() == "Session saved.");
                var saved = SnapshotStore.Load(savePath, out string saveError) ?? throw new InvalidDataException(saveError);
                Require(saved.Identity.RouteQuickDrive115?.RouteKuid == Route && saved.Identity.SessionKuid is null &&
                    saved.Identity.FileSha256[Marker] == marker && saved.VmStatics is not null && saved.Native is not null &&
                    saved.Trains.Single().Vehicles.Count == placed.Vehicles.Count,
                    "Local Free Drive save omitted source or native stock identity.");
                if (queueReference is not null)
                {
                    var savedQueue = ReadQueue(saved.Trains.Single().VehicleDynamics!.Single().Products!, finalQueuePhase);
                    Pass("Normal Save Game contains queue quantity and source attachment order",
                        new { queueCase, savedQueue.Quantity, savedQueue.AttachmentPoints,
                            coverage = Convert.ToHexString(savedQueue.InstanceVariants ?? []) });
                }
                var evidence = new SaveEvidence(Environment.ProcessId, savePath, Hash(savePath), assembly, marker,
                    placed.Vehicles.Select(car => car.SourceKey).ToArray(), placed.Vehicles.Select(car => car.Spec.Traincar).ToArray());
                File.WriteAllBytes(evidencePath, JsonSerializer.SerializeToUtf8Bytes(evidence));
                Pass(step, evidence);
                var menu = (ShellMenuModel)Get(window, "_shellMenu")!;
                saved.Identity.FileSha256[Marker] = new string('0', 64);
                Require(menu.ForSavedSession(Map, saved.Identity.SessionKuid, saved.Identity) is null,
                    "A mismatched local Free Drive marker must refuse Saved Sessions admission.");
                Pass("Resume refuses a mismatched local Free Drive marker", new { expected = marker });
            }
        }
        catch (Exception failure)
        {
            error = failure.ToString();
            Console.Error.WriteLine(failure);
            if (window is not null)
                try
                {
                    GL.ReadBuffer(ReadBufferMode.Front);
                    Call(window, "SaveScreenshot", Path.Combine(output, "classic-local-free-drive-failure.png"));
                }
                catch (Exception capture) { Console.Error.WriteLine(capture.Message); }
        }
        finally
        {
            window?.Close();
            window?.Dispose();
        }
        File.WriteAllBytes(Path.Combine(output, "result.json"), JsonSerializer.SerializeToUtf8Bytes(new
        {
            passed = error is null, step, restore, assets, assembly, marker, checks, error,
        }, new JsonSerializerOptions { WriteIndented = true }));
        return error is null ? 0 : 1;
    }

    private static int VerifyRegistry(string assets, string payload, string output)
    {
        string map = Path.Combine(assets, "maps", Map);
        var scene = AssetLoader.Load(assets, Map, routeQuickDrive115: true);
        var prepared = typeof(InProcessRouteRegistry83).Assembly.GetType("TrainzLab.Engine.PreparedGeometry97f11", throwOnError: true)!;
        using var scope = (IDisposable)prepared.GetMethod("ShareMapNames", BindingFlags.Static | BindingFlags.NonPublic)!
            .Invoke(null, [scene])!;
        var resolver = Activator.CreateInstance(typeof(InProcessRouteRegistry83).Assembly.GetType(
            "TrainzLab.Engine.ClassicScriptRegistration98", throwOnError: true)!, Members, null, [map, assets, Map], null)!;
        using var scripts = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(map, "trackside_scripts.json")));
        int tested = 0;
        var refusals = new List<string>();
        foreach (var row in scripts.RootElement.GetProperty("objects").EnumerateArray())
        {
            var host = row.GetProperty("host");
            if (!host.TryGetProperty("source_handle", out _) || host.TryGetProperty("edge", out _)) continue;
            tested++;
            try { Call(resolver, "Resolve", host, row.GetProperty("id").GetString()); }
            catch (InvalidDataException failure) { refusals.Add(failure.Message); }
        }
        int? signals = null, trackside = null, nativeSchedules = null;
        try
        {
            var registry = InProcessRouteRegistry83.Load(map);
            signals = registry.Signals.Count;
            _ = NativeDefaultSignalBindings83.Load(map);
            Require(signals == 213, "The older Highland registry must own the original 213 signal actors.");
            var track = TracksideObjectSource.Load(scene, scene.AuthoredRoute!);
            trackside = track.Objects.Count;
            Require(trackside == tested && track.ForeignHandles.Count == 0, "Classic source alias or native coordinate was lost.");
            using var host = GslHost.StartInProcess83(map, Path.Combine(payload, "gameplay", "bridge"), 30,
                Path.Combine(output, "engine_host.log"));
            var world = TrainSim.Build(TrackNetwork.CreateSimNetwork(scene), Array.Empty<ResolvedConsist>());
            var floorOwner = typeof(GslHost).Assembly.GetType("TrainzLab.Engine.NativeRouteIdentityFloor922", throwOnError: true)!;
            uint floor = (uint)floorOwner.GetMethod("FromSource", BindingFlags.NonPublic | BindingFlags.Static)!.Invoke(null, [scene])!;
            world.BindIdentityPool(new NativeObjectIdentityAllocator(floor + 1));
            Call(world, "BindIndustrySource83", map);
            using var native = NativeNormalSession.Start(new()
            {
                Assets = scene, World = world, Host = new() { Paused = () => false, Signals = host.Signals, SignalRuntime = host },
            });
            nativeSchedules = native.SignalScheduleCount;
            Require(nativeSchedules == registry.Signals.Sum(owner => owner.RecordIds.Count) && world.Trains.Count == 0,
                "Native map-only world did not admit every signal alias or started with fleet state.");
        }
        catch (Exception failure) { refusals.Add(failure.ToString()); }
        bool passed = tested == 242 && refusals.Count == 0;
        File.WriteAllBytes(Path.Combine(output, "result.json"), JsonSerializer.SerializeToUtf8Bytes(new
        {
            passed, tested, signals, trackside, nativeSchedules, refusals, assets,
            assembly = Hash(typeof(InProcessRouteRegistry83).Assembly.Location),
        }, new JsonSerializerOptions { WriteIndented = true }));
        return passed ? 0 : 1;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rectangle { public int Left, Top, Right, Bottom; }
    [DllImport("user32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern nint FindWindowW(string? windowClass, string title);
    [DllImport("user32.dll")]
    private static extern bool SystemParametersInfoW(uint action, uint parameter, out Rectangle rect, uint options);
    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(nint window, nint after, int x, int y, int width, int height, uint flags);
    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern nint GetForegroundWindow();

    private delegate nint ActivationCallback(int code, nint window, nint detail);
    [DllImport("kernel32.dll", ExactSpelling = true)]
    private static extern uint GetCurrentThreadId();
    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern nint SetWindowsHookExW(int hook, ActivationCallback callback, nint module, uint thread);
    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern nint CallNextHookEx(nint hook, int code, nint window, nint detail);
    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern bool UnhookWindowsHookEx(nint hook);

    private static readonly ActivationCallback StockActivationCallback = (code, window, detail) =>
        code == 5 /* HCBT_ACTIVATE */ ? 1 : CallNextHookEx(0, code, window, detail);

    public sealed class StockActivationGuard : IDisposable
    {
        private readonly nint hook = SetWindowsHookExW(5 /* WH_CBT */, StockActivationCallback, 0, GetCurrentThreadId());

        public StockActivationGuard()
        {
            if (hook == 0) throw new InvalidOperationException("Cannot protect the private Stock fixture thread.");
        }

        public void Dispose() => UnhookWindowsHookEx(hook);
    }

    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern nint GetWindowLongPtrW(nint window, int index);
    [DllImport("user32.dll", ExactSpelling = true)]
    private static extern nint SetWindowLongPtrW(nint window, int index, nint value);

    private static void ProtectStockWindow(nint handle)
    {
        const int extendedStyle = -20;
        const int noActivate = 0x08000000;
        nint style = GetWindowLongPtrW(handle, extendedStyle);
        SetWindowLongPtrW(handle, extendedStyle, style | noActivate);
        if ((GetWindowLongPtrW(handle, extendedStyle) & noActivate) == 0)
            throw new InvalidOperationException("Cannot mark the private Stock window as nonactivating.");
    }

    public static void RequireBackground()
    {
        nint foreground = GetForegroundWindow();
        if (foreground != 0 && GetWindowThreadProcessId(foreground, out uint owner) != 0 &&
            owner == Environment.ProcessId)
            throw new InvalidOperationException("A window owned by the private stock fixture became foreground.");
    }

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(nint window, out uint process);
    private static void Show(TrainzLabWindow window)
    {
        window.Title += " - Highland Free Drive check " + Environment.ProcessId;
        nint handle = FindWindowW(null, window.Title);
        Require(SystemParametersInfoW(48, 0, out var work, 0) && handle != 0, "Cannot locate the owned test window.");
        Require(GetWindowThreadProcessId(handle, out uint owner) != 0 && owner == Environment.ProcessId,
            "Cannot locate the owned test window process.");
        ProtectStockWindow(handle);
        int half = (work.Right - work.Left) / 2;
        int left = work.Left + 12;
        if (Environment.GetEnvironmentVariable("B98_FUNCTIONAL_WINDOW_SLOT") == "right") left += half;
        Require(SetWindowPos(handle, 0, left, work.Top + 36, half - 24,
            Math.Min(740, work.Bottom - work.Top - 80), 0x40 | 0x10 | 0x04), "Cannot show the owned test window.");
    }
    private static object? Get(object owner, string name) => owner.GetType().GetField(name, Members)?.GetValue(owner)
        ?? owner.GetType().GetProperty(name, Members)?.GetValue(owner);
    private static void Set(object owner, string name, object value)
    {
        if (owner.GetType().GetField(name, Members) is { } field) field.SetValue(owner, value);
        else owner.GetType().GetProperty(name, Members)!.SetValue(owner, value);
    }
    private static object? Call(object owner, string name, params object?[] args)
    {
        try { return owner.GetType().GetMethods(Members).Single(method => method.Name == name &&
            method.GetParameters().Length == args.Length).Invoke(owner, args); }
        catch (TargetInvocationException error) when (error.InnerException is not null)
        {
            ExceptionDispatchInfo.Capture(error.InnerException).Throw();
            throw;
        }
    }
    private static bool Close(Matrix4 left, Matrix4 right)
        => (left.Row0 - right.Row0).Length < .002f && (left.Row1 - right.Row1).Length < .002f &&
            (left.Row2 - right.Row2).Length < .002f && (left.Row3 - right.Row3).Length < .002f;

    private static string Hash(string path)
    {
        using var stream = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(stream));
    }
    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidDataException(message);
    }
}
