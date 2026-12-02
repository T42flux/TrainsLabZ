using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Windowing.Common;
using OpenTK.Windowing.GraphicsLibraryFramework;
using TrainzLab.Assets;
using TrainzLab.Engine;
using TrainzLab.Engine.Surveyor.Backend20;
using TrainzLab.Engine.Surveyor.EditorIntegration;
using TrainzLab.Engine.Surveyor.Native;

internal static class Build98ClassicRouteEditorWindowProbe
{
    private const string Map = "highland-valley-industries-legacy";
    private const string Layer = "Highland route edit review\0";
    private const string Locator = "classic-route-editor98-" + Map;
    private const string Locomotive = "-1:100861";
    private const string TrainBank = "route/mapfile.trc";
    private const string TrackBank = "route/mapfile.trk";
    private const BindingFlags Members = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private sealed record Evidence(int Process, string Assembly, string Descriptor, string Envelope, string Manifest,
        int Vehicles, int Placements, uint PlacedManager, string ManagerSha, string[] CarShas);
    private sealed record DriverEvidence(int Process, string Assembly, string SavePath, string SaveSha, string SourceKey);

    public static int Main(string[] args)
    {
        string assets = Environment.GetEnvironmentVariable("B98_CLASSIC_ROUTE_EDITOR_ASSETS")!;
        string state = Environment.GetEnvironmentVariable("B98_CLASSIC_ROUTE_EDITOR_STATE")!;
        string stage = Environment.GetEnvironmentVariable("BUILD93_PAYLOAD")!;
        string phase = Environment.GetEnvironmentVariable("B98_CLASSIC_ROUTE_EDITOR_PHASE") ?? "write";
        string output = args[1];
        string descriptor = Hash(Path.Combine(assets, "maps", Map, "surveyor", "route-only.json"));
        byte[] originalTrainBank = File.ReadAllBytes(Path.Combine(assets, "maps", Map, "native-source", TrainBank));
        var originalVehicles = TrainMembers(originalTrainBank, 6);
        string assembly = Hash(typeof(TrainzLabWindow).Assembly.Location);
        if (phase == "headless") return Headless(assets, state, stage, output, assembly, descriptor, originalVehicles);
        string evidencePath = Path.Combine(state, "classic-route-editor-check.json");
        string driverEvidencePath = Path.Combine(state, "classic-route-driver-check.json");
        string step = "Initialize the owned visible window";
        var checks = new List<object>();
        TrainzLabWindow? window = null;
        string? error = null;
        try
        {
            Require(phase is "write" or "reopen" or "resume-driver", "Use write, reopen or resume-driver.");
            Require(File.Exists(evidencePath) == (phase != "write") &&
                File.Exists(driverEvidencePath) == (phase == "resume-driver"), "Use each phase's exact preceding state.");
            AppContext.SetData("APP_CONTEXT_BASE_DIRECTORY", stage + Path.DirectorySeparatorChar);
            _ = NativeLibrary.Load(Path.Combine(stage, "runtimes", "win-x64", "native", "glfw3.dll"));
            window = new TrainzLabWindow(new EngineOptions
            {
                AssetsDir = assets, StateDir = state, LogDir = Path.Combine(output, "logs"), ShellMode = true,
                ShellWidth = 1380, ShellHeight = 720, Vm = true, Hidden = true,
            });
            Show(window);
            window.Context.MakeCurrent();
            Call(window, "OnLoad");
            Call(window, "ShellFocusChanged", true, false);
            var preferences = Get(window, "_shellSettings")!;
            preferences.GetType().GetProperty("AutoPauseOnFocusLoss", Members)!.SetValue(preferences, false);
            var timer = Stopwatch.StartNew();
            var frame = new FrameEventArgs(1d / 30d);
            string State() => Get(window, "_shellState")!.ToString()!;
            string Message() => (string?)Get(window, "_shellMessage") ?? "";
            void Pump()
            {
                if (timer.Elapsed > TimeSpan.FromSeconds(260))
                    throw new TimeoutException($"{step} timed out in {State()}. {Message()}");
                GLFW.PollEvents();
                if (Get(window, "_shellFocus") is false) Call(window, "ShellFocusChanged", true, false);
                Call(window, "OnUpdateFrame", frame);
                Call(window, "OnRenderFrame", frame);
                if (State() == "Error" || Message().Contains("refused:", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException($"{step} refused. {Message()}");
                if (State() == "Loading") System.Threading.Thread.Sleep(1);
            }
            void Until(string name, Func<bool> ready)
            {
                step = name;
                timer.Restart();
                while (!ready()) Pump();
            }
            object[] Controls()
            {
                Call(window, "LayoutShellControls");
                return ((IEnumerable)Get(window, "_shellControls")!).Cast<object>().ToArray();
            }
            object? Control(string id) => Controls().SingleOrDefault(item => Equals(Get(item, "Id"), id));
            void Click(string id)
            {
                Require(Control(id) is { } item && Equals(Get(item, "Enabled"), true), $"Missing enabled control {id}. {Message()}");
                Call(window, "ShellSyntheticClick", id);
            }
            void Pass(string name, object facts)
            {
                checks.Add(new { name, facts });
                Console.WriteLine("PASS " + name);
            }
            void RecordMenu(string name)
            {
                Pass(name, new { controls = Controls().Select(item => new { id = Get(item, "Id"), enabled = Get(item, "Enabled") }).ToArray() });
            }

            Until("Main Menu opens in the isolated process", () => State() == "MainMenu" && Control("main-routes") is not null);
            if (phase == "resume-driver")
            {
                var writer = JsonSerializer.Deserialize<DriverEvidence>(File.ReadAllBytes(driverEvidencePath))!;
                Require(writer.Process != Environment.ProcessId && writer.Assembly == assembly && Hash(writer.SavePath) == writer.SaveSha,
                    "Driver Resume needs the exact saved checkpoint and a fresh process.");
                Click("main-saved");
                Until("Saved Sessions lists the local editor Driver checkpoint", () => Control("saved-row-0") is not null);
                Click("saved-row-0");
                Click("saved-resume");
                Until("The local editor F2 checkpoint resumes in a cold process", () => State() == "Paused" &&
                    Get(window, "_lastShellRestoreSucceeded83") is true);
                var world = (TrainSim)Get(window, "_sim")!;
                var scene = (Scene)Get(window, "_scene")!;
                var domains = (NativeRemainingScenePlan93)Get(scene.Assets, "NativeRemainingPlan93")!;
                RequireOriginalTrain(domains.Source.Member(TrainBank), originalVehicles.manager, originalVehicles.cars);
                Require(world.Trains.Single().Vehicles.Single().SourceKey == writer.SourceKey && Hash(writer.SavePath) == writer.SaveSha,
                    "Driver Resume changed the active locomotive or the writer checkpoint bytes.");
                Pass(step, new { writer.Process, reader = Environment.ProcessId, writer.SaveSha, writer.SourceKey });
            }
            else
            {
                Click("main-routes");
                Until("Imported Highland appears in Routes", () => State() == "Routes" && Control("route-" + Map) is not null);
                Click("route-" + Map);
                RecordMenu("Highland Routes controls");
                Click("routes-sessions");
                Until("Highland Sessions opens", () => State() == "Sessions");
                RecordMenu("Highland Sessions controls");
                Call(window, "ReturnToMenu");
                Until("Return to Main Menu", () => State() == "MainMenu" && Control("main-routes") is not null);
                Click("main-routes");
                Until("Highland is selectable for Edit Route", () => State() == "Routes" && Control("route-" + Map) is not null);
                Click("route-" + Map);
                step = "Click the ordinary Edit Route control";
                Click("browser-edit");
                Until("Normal Highland Edit Route opens Surveyor", () => State() == "Surveyor");
                Pump();
                var editor = (SurveyorEditorSession)Get(window, "_surveyorEditor90")!;
                var scene = (Scene)Get(window, "_scene")!;
                var start = editor.SnapshotBundle();
                var files = start.EncodeFiles();
                Require(editor.AllowsRouteEditing && !editor.AllowsSessionEditing && scene.Assets.MapId == Map &&
                    scene.Assets.AuthoredSession is null && !files.ContainsKey("session/profile.dat"),
                    "Highland did not open with the expected original route and working layers.");
                int vehicles = editor.NativeTrains93.Sum(train => train.Vehicles.Count);
                var preview = (NativeVehicleSceneProjection93)Get(editor, "SurveyorTrainProjection98")!;
                var unavailable = ((IEnumerable)Get(preview, "UnavailableOriginalConsists98")!).Cast<object>().Single();
                string[] missing = ((IEnumerable)Get(unavailable, "Missing")!).Cast<SurveyorNativeKuid>()
                    .Select(key => key.ToString()).ToArray();
                Require(originalVehicles.cars.Length == 8 && preview.Members.Count == (phase == "write" ? 0 : 1) &&
                    DebugLog.Snapshot().Any(entry => entry.Source == "surveyor-train-catalogue" &&
                        missing.All(key => entry.Message.Contains(key, StringComparison.Ordinal))),
                    "Surveyor did not report the original unavailable traincars and retain the expected preview population.");
                Pass(step, new { vehicles, placements = scene.Assets.Placements.Count, missing, bundle = files.Keys.ToArray() });
                Screenshot(window, Path.Combine(output, "highland-surveyor-review.png"));
                if (phase == "write")
                {
                    if (typeof(NativeDomainBundle93).GetProperty("HasUnchangedRouteTrackBanks98", Members) is not null)
                    {
                        var track = new SurveyorNativeTrack(files[TrackBank]);
                        var knot = track.ReadKnot(track.RawKnots.First(row => row.Tag == 0x746b5678 && row.PayloadLength == 41).Id);
                        track.SetKnotPosition(knot.Id, knot.Position with { XBits = BitConverter.SingleToUInt32Bits(knot.Position.X + 0.5f) });
                        var moved = new Dictionary<string, byte[]>(files, StringComparer.Ordinal) { [TrackBank] = track.Encode() };
                        object ReadDomains(IReadOnlyDictionary<string, byte[]> current) => Activator.CreateInstance(typeof(NativeDomainBundle93),
                            Members, null, [files, current, false, true], null)!;
                        Require(Get(ReadDomains(files), "HasUnchangedRouteTrackBanks98") is true &&
                            Get(ReadDomains(moved), "HasUnchangedRouteTrackBanks98") is false,
                            "A real native knot edit was incorrectly eligible for fitted-track reuse.");
                        Pass("Fitted-track reuse distinguishes the exact track from a changed native knot", new { knot = knot.Id });
                    }
                    step = "Place a supported locomotive beside the retained original consist";
                    var editableLayer = start.RouteLayers.Layers.Single();
                    Require(files[TrainBank].AsSpan().SequenceEqual(originalTrainBank), "The editor changed the exact original native route train bank before editing.");
                    var stock = editor.NativeStockPalette93.First(row =>
                        $"{row.Vehicle.Resource.User}:{row.Vehicle.Resource.Content}" == Locomotive);
                    var placed = editor.PlaceNativeStock93(stock.Key, new(121, 254.91211f, false), editableLayer.Slot);
                    preview = (NativeVehicleSceneProjection93)Get(editor, "SurveyorTrainProjection98")!;
                    Require(!placed.Session && placed.Id != 6 && preview.Members.Count == 1 &&
                        preview.Members.Single().Source.TrainId == placed.Id &&
                        editor.NativeTrains93.Sum(train => train.Vehicles.Count) == vehicles + 1,
                        "Surveyor did not add one independent active locomotive while retaining all original vehicles.");
                    Pass(step, new { placed, locomotive = Locomotive });
                    step = "Rename the live route layer and use normal Surveyor Save";
                    editor.RenameLayer(editableLayer.Slot, Encoding.UTF8.GetBytes(Layer));
                    Click("editor-host:sv93-menu");
                    Click("editor-host:sv93-menu:save");
                    Require(Message() == "Highland Valley Industries route saved.", Message());
                    string saves = Path.Combine(state, "UserData", "local", "routes", "surveyor");
                    string locator = Path.Combine(saves, Locator);
                    Require(File.Exists(locator), "The route save failed to publish its locator. " + Message());
                    string[] pointer = File.ReadAllLines(locator);
                    Require(pointer.Length == 2 && pointer[1].Length == 64, "Invalid editor locator.");
                    string envelope = Path.Combine(saves, pointer[0]);
                    string native = Path.Combine(envelope, "native");
                    Require(!File.Exists(Path.Combine(native, "session", "profile.dat")), "Map-only Save introduced a session DAT.");
                    foreach (var (member, data) in files.Where(item => item.Key is not ("route/mapfile.lyr" or "route/mapfile.bmk") && item.Key != TrainBank))
                        Require(File.ReadAllBytes(Path.Combine(native, member)).AsSpan().SequenceEqual(data),
                            "Route layer edit changed a separate source member: " + member);
                    var originalBookmarks = files["route/mapfile.bmk"];
                    var savedBookmarks = File.ReadAllBytes(Path.Combine(native, "route", "mapfile.bmk"));
                    Require(originalBookmarks.Length == 330 && savedBookmarks.Length == 330 &&
                        originalBookmarks.AsSpan(0, 12).SequenceEqual(savedBookmarks.AsSpan(0, 12)) &&
                        originalBookmarks.AsSpan(40).SequenceEqual(savedBookmarks.AsSpan(40)),
                        "Saving the opening view changed the bookmark identity or one of the ten original slots.");
                    Require(!File.ReadAllBytes(Path.Combine(native, "route/mapfile.lyr")).AsSpan().SequenceEqual(files["route/mapfile.lyr"]),
                        "The original route layer name was not edited.");
                    var savedBank = File.ReadAllBytes(Path.Combine(native, TrainBank));
                    RequireOriginalTrain(savedBank, originalVehicles.manager, originalVehicles.cars);
                    Require(TrainMembers(savedBank, placed.Id).cars.Length == 1, "The added locomotive is absent from the saved native train bank.");
                    var evidence = new Evidence(Environment.ProcessId, assembly, descriptor, envelope, pointer[1], vehicles + 1,
                        scene.Assets.Placements.Count, placed.Id, originalVehicles.manager, originalVehicles.cars);
                    File.WriteAllBytes(evidencePath, JsonSerializer.SerializeToUtf8Bytes(evidence));
                    Pass(step, new { evidence, message = Message() });
                }
                else
                {
                    var evidence = JsonSerializer.Deserialize<Evidence>(File.ReadAllBytes(evidencePath))!;
                    string[] pointer = File.ReadAllLines(Path.Combine(Path.GetDirectoryName(evidence.Envelope)!, Locator));
                    Require(evidence.Process != Environment.ProcessId && evidence.Assembly == assembly && evidence.Descriptor == descriptor &&
                        Path.GetFileName(evidence.Envelope) == pointer[0] && evidence.Manifest == pointer[1] && evidence.Vehicles == vehicles &&
                        evidence.Placements == scene.Assets.Placements.Count && start.RouteLayers.Layers.Single().NameBytes.AsSpan()
                            .SequenceEqual(Encoding.UTF8.GetBytes(Layer)), "Cold reopen did not preserve the exact verified route edit.");
                    RequireOriginalTrain(files[TrainBank], evidence.ManagerSha, evidence.CarShas);
                    Require(preview.Members.Single().Source.TrainId == evidence.PlacedManager,
                        "Cold reopen did not restore the independently placed active locomotive.");
                    Pass("A new process reopens the saved route layer and stock from Routes",
                        new { evidence.Process, reader = Environment.ProcessId, vehicles, evidence.ManagerSha, evidence.CarShas });
                    step = "Use the normal Surveyor Driver action";
                    Click("editor-host:sv93-driver");
                    Until("F2 opens the edited Highland map in Driver", () => State() is "Driver" or "Paused");
                    var driver = (Scene)Get(window, "_scene")!;
                    var world = (TrainSim)Get(window, "_sim")!;
                    Require(driver.Assets.MapId == Map && driver.Assets.AuthoredSession is null && Get(driver.Assets, "RoutePlaytest98") is not null &&
                        world.Trains.Sum(train => train.Vehicles.Count) == 1,
                        "F2 did not admit only the complete locally placed consist in Driver.");
                    var admitted = world.Trains.Single().Vehicles.Single();
                    Require(admitted.Spec.Traincar == Locomotive, "F2 published a different traincar from the one placed in Surveyor.");
                    var domains = (NativeRemainingScenePlan93)Get(driver.Assets, "NativeRemainingPlan93")!;
                    RequireOriginalTrain(domains.Source.Member(TrainBank), evidence.ManagerSha, evidence.CarShas);
                    Require(DebugLog.Snapshot().Any(entry => entry.Source == "local-playtest-train-catalogue" &&
                        missing.All(key => entry.Message.Contains(key, StringComparison.Ordinal))),
                        "F2 did not report each exact retained original traincar dependency.");
                    Pass(step, new { activeVehicles = 1, retainedVehicles = vehicles - 1, map = driver.Assets.MapId });
                    if (State() == "Paused") Call(window, "ResumeShell", "Highland local editor F2 movement review");
                    Pump();
                    if (Control("quick-ok") is not null)
                    {
                        Click("quick-tab-0");
                        Click("quick-dcc");
                        Click("quick-ok");
                    }
                    Pump();
                    for (int page = 0; page < 2 && Control("quick-tip-accept") is not null; page++)
                    {
                        Click("quick-tip-accept");
                        Pump();
                    }

                    step = "The selected powered locomotive and driver have the ordinary DCC dial";
                    timer.Restart();
                    bool DccReady() => Get(window, "PlayerDrivingInputAllowed93") is true &&
                        Control("hud-dcc") is { } dcc && Equals(Get(dcc, "Enabled"), true);
                    while (!DccReady() && timer.Elapsed < TimeSpan.FromSeconds(15)) Pump();
                    var active = (IReadOnlyList<TrainVehicle>)Call(window, "ActiveUiMembers")!;
                    bool selected = active.Contains(admitted);
                    var assigned = Call(window, "ActiveUiDriver");
                    bool controllable = Get(window, "SelectedDriverAllowsUserControl115") is true;
                    var controlFacts = new { admitted.Spec.Powered, selected, assigned = assigned?.ToString(),
                        world.NativeDriverMode, controllable, dial = DccReady() };
                    Require(admitted.Spec.Powered && selected && assigned is not null &&
                        world.NativeDriverMode == 0 && controllable && DccReady(), JsonSerializer.Serialize(controlFacts));
                    Pass(step, controlFacts);
                    var before = admitted.SourceGeometry!.Coordinate;
                    Call(window, "SetDriverDcc", .4f);
                    bool Moved() => admitted.SourceGeometry?.Coordinate is { } after &&
                        (after.Edge != before.Edge || MathF.Abs(after.Distance - before.Distance) >= .25f);
                    for (int i = 0; i < 270 && !Moved(); i++) Pump();
                    Require(Moved(), "DCC did not move the newly placed locomotive in F2 Driver.");
                    Call(window, "SetDriverDcc", 0f);
                    Pass("The independently placed locomotive moves in F2 Driver", new { before, after = admitted.SourceGeometry!.Coordinate });
                    Screenshot(window, Path.Combine(output, "highland-f2-review.png"));
                    step = "Save the F2 Driver checkpoint with the inactive native source hash";
                    string savePath = (string)Get(window, "ShellSavePath")!;
                    Require(Call(window, "SaveShellSession") is true, Message());
                    var saved = SnapshotStore.Load(savePath, out string saveError);
                    Require(saved is { RoutePlaytest98: not null, UserSession93: null } &&
                        saved.Native is { } nativeCheckpoint && Get(nativeCheckpoint, "EditedDomains93") is { } edited &&
                        Get(edited, "RetainedOriginalConsists98") is string[] { Length: 1 } retained &&
                        retained[0].EndsWith(evidence.ManagerSha, StringComparison.Ordinal), saveError);
                    var driverEvidence = new DriverEvidence(Environment.ProcessId, assembly, savePath, Hash(savePath), admitted.SourceKey);
                    File.WriteAllBytes(driverEvidencePath, JsonSerializer.SerializeToUtf8Bytes(driverEvidence));
                    Pass(step, driverEvidence);
                }
            }
        }
        catch (Exception failure)
        {
            error = failure.ToString();
            Console.Error.WriteLine(failure);
            if (window is not null)
                try { Screenshot(window, Path.Combine(output, "highland-editor-failure.png")); }
                catch (Exception capture) { Console.Error.WriteLine(capture.Message); }
        }
        finally
        {
            window?.Close();
            window?.Dispose();
        }
        File.WriteAllBytes(Path.Combine(output, "result.json"), JsonSerializer.SerializeToUtf8Bytes(new
        {
            passed = error is null, phase, step, assets, assembly, descriptor, checks, error,
        }, new JsonSerializerOptions { WriteIndented = true }));
        return error is null ? 0 : 1;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rectangle { public int Left, Top, Right, Bottom; }
    [DllImport("user32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern nint FindWindowW(string? windowClass, string title);
    [DllImport("user32.dll")]
    private static extern bool SystemParametersInfoW(uint action, uint parameter, out Rectangle rect, uint options);
    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(nint window, nint after, int x, int y, int width, int height, uint flags);

    private static void Show(TrainzLabWindow window)
    {
        window.Title += " - Highland Surveyor check " + Environment.ProcessId;
        nint handle = FindWindowW(null, window.Title);
        Require(handle != 0, "Cannot find the owned test window.");
        Require(SystemParametersInfoW(48, 0, out var work, 0), "Cannot read the screen work area.");
        int width = (work.Right - work.Left) / 2 - 24;
        int left = Environment.GetEnvironmentVariable("B98_FUNCTIONAL_WINDOW_SLOT") == "left"
            ? work.Left + 12 : work.Right - width - 12;
        Require(SetWindowPos(handle, 0, left, work.Top + 36, width,
            Math.Min(740, work.Bottom - work.Top - 80), 0x40 | 0x10 | 0x04), "Cannot show the owned test window.");
    }
    private static void Screenshot(TrainzLabWindow window, string path)
    {
        GL.ReadBuffer(ReadBufferMode.Front);
        try { Call(window, "SaveScreenshot", path); }
        finally { GL.ReadBuffer(ReadBufferMode.Back); }
    }

    private static int Headless(string assets, string state, string stage, string output, string assembly, string descriptor,
        (string manager, string[] cars) original)
    {
        string? failure = null;
        string step = "Authenticate the normal editor F2 checkpoint";
        var checks = new List<object>();
        try
        {
            // Enter the ordinary F2 source receiver without making a GL window.
            // Its complete source verification and preparation run normally.
            var shell = (TrainzLabWindow)RuntimeHelpers.GetUninitializedObject(typeof(TrainzLabWindow));
            var options = typeof(TrainzLabWindow).GetField("_options", Members)!;
            options.SetValue(shell, new EngineOptions { AssetsDir = assets, StateDir = state });
            foreach (string name in new[] { "_surveyorDescriptors90", "_classicEditorSources98" })
            {
                var field = typeof(TrainzLabWindow).GetField(name, Members)!;
                field.SetValue(shell, Activator.CreateInstance(field.FieldType));
            }
            var source = Call(Call(shell, "TryClassicRouteEditor98", Map)!, "Create")!;
            string path = Path.Combine(state, "UserData", "local", "routes", "surveyor", Locator);
            string[] pointer = File.ReadAllLines(path);
            var identity = new RouteOnlyPlaytestSave98(pointer[0], pointer[1]);
            var prepare = (Func<SceneAssets, SceneAssets>)Call(shell, "PrepareRouteOnlyLaunch98", source, identity)!;
            var originalAssets = AssetLoader.Load(assets, Map, routeQuickDrive115: true, addonStateDir: state);
            step = "Prepare the saved native edited source through ordinary F2";
            var current = prepare(originalAssets);
            var plan = (NativeRemainingScenePlan93)Get(current, "NativeRemainingPlan93")!;
            RequireOriginalTrain(plan.Source.Member(TrainBank), original.manager, original.cars);
            Require(current.Consists.Count == 1 && plan.Vehicles.Members.Single().Model.Kuid == Locomotive &&
                current.AuthoredSession is null, "The normal F2 projection does not contain exactly one admitted local locomotive.");
            checks.Add(new { name = step, identity, retainedManager = original.manager, retainedCars = original.cars, current.Placements.Count });

            step = "Start the ordinary native Driver and compiled local Quick Drive sender";
            var network = TrackNetwork.CreateSimNetwork(current);
            var map = Path.Combine(assets, "maps", Map);
            using var host = GslHost.StartInProcess83(map, Path.Combine(stage, "gameplay", "bridge"), 30,
                Path.Combine(output, "native-driver.log"));
            var turntables = new TurntableNetwork(TurntableRecord.LoadFromMap(current));
            turntables.Attach(network);
            host.Turntables = turntables;
            var world = TrainSim.Build(network, ConsistLayout.Resolve(current.Consists, current.Meshes));
            var floor = typeof(GslHost).Assembly.GetType("TrainzLab.Engine.NativeRouteIdentityFloor922", throwOnError: true)!;
            uint highest = (uint)floor.GetMethod("FromSource", BindingFlags.Static | BindingFlags.NonPublic)!.Invoke(null, [current])!;
            world.BindIdentityPool(new NativeObjectIdentityAllocator(highest + 1));
            Call(world, "BindIndustrySource83", map);
            using var native = NativeNormalSession.Start(new()
            {
                Assets = current, World = world, Host = new() { Paused = () => false, Signals = host.Signals, SignalRuntime = host },
            });
            host.BindNativeWorld(world);
            host.NativeTriggerEvents = native.TrackTriggers;
            host.NativePostedRouter = world.SourcePostedRouter;
            world.BindIndustryIdentityOwner83(native.ObjectIdentities);
            host.RegisterRouteQuickDrive115(current, world, 0, restoring: false);
            Require(world.NativeWorld is not null && world.Trains.Single().Vehicles.Single().Spec.Traincar == Locomotive &&
                host.RouteQuickDrive115 is not null, "The detached native Driver failed to admit the verified local test train.");
            checks.Add(new { name = step, native.SignalScheduleCount, train = world.Trains.Single().Vehicles.Single().SourceKey });
        }
        catch (Exception error)
        {
            failure = error.ToString();
            Console.Error.WriteLine(error);
        }
        File.WriteAllBytes(Path.Combine(output, "result.json"), JsonSerializer.SerializeToUtf8Bytes(new
        {
            passed = failure is null, phase = "headless", step, assets, assembly, descriptor, checks, error = failure,
        }, new JsonSerializerOptions { WriteIndented = true }));
        return failure is null ? 0 : 1;
    }

    private static object? Get(object owner, string name) => owner.GetType().GetField(name, Members)?.GetValue(owner)
        ?? owner.GetType().GetProperty(name, Members)?.GetValue(owner);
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
    private static string Hash(string path) => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))).ToLowerInvariant();
    private static string Hash(ReadOnlySpan<byte> bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
    private static (string manager, string[] cars) TrainMembers(byte[] bytes, uint manager)
    {
        var row = new SurveyorNativeRecords(bytes, 0, null).Records.Single(record => record.Id == manager);
        var cars = new SurveyorTrainLayers20(bytes).Members.Where(car => car.TrainId == manager).OrderBy(car => car.Ordinal)
            .Select(car => Hash(bytes.AsSpan(car.BodyOffset, car.BodyLength))).ToArray();
        return (Hash(bytes.AsSpan(row.Offset, 20 + row.PayloadLength)), cars);
    }
    private static void RequireOriginalTrain(byte[] bytes, string manager, IReadOnlyList<string> cars)
    {
        var current = TrainMembers(bytes, 6);
        Require(current.manager == manager && current.cars.SequenceEqual(cars),
            "Retained Highland TrainControls manager 6 or one of its native car bodies changed.");
    }
    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidDataException(message);
    }
}
