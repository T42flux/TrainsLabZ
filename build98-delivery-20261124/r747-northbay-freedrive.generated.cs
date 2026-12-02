using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.SceneIntegration;
using OpenTK.Graphics.OpenGL4;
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
using OpenTK.Mathematics;
using OpenTK.Windowing.Common;
using OpenTK.Windowing.Desktop;
using OpenTK.Windowing.GraphicsLibraryFramework;
using TrainzLab.Engine;
using TrainzLab.Engine.Surveyor.EditorIntegration;
using TrainzLab.Engine.Surveyor.Native;
using TrainzLab.Engine.Surveyor.TrainAuthoring;
using TrainzLab.Platform;

static class FunctionalWindowLayout98
{
    private static readonly string? Slot = Environment.GetEnvironmentVariable("B98_FUNCTIONAL_WINDOW_SLOT");
    public static bool Enabled => Slot is "left" or "right";

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect { public int Left, Top, Right, Bottom; }

    [DllImport("user32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern nint FindWindowW(string? windowClass, string title);
    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(nint window, out uint process);
    [DllImport("user32.dll")]
    private static extern bool SystemParametersInfoW(uint action, uint parameter, out Rect rectangle, uint options);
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

    public static void Show(TrainzLabWindow window)
    {
        if (!Enabled) return;
        window.Title += " - " + Slot + " check " + Environment.ProcessId;
        nint handle = FindWindowW(null, window.Title);
        if (handle == 0 || GetWindowThreadProcessId(handle, out uint process) == 0 || process != Environment.ProcessId
            || !SystemParametersInfoW(48, 0, out var work, 0))
            throw new InvalidOperationException("Cannot arrange the owned Windows functional test window.");
        ProtectStockWindow(handle);
        int half = (work.Right - work.Left) / 2;
        int x = work.Left + (Slot == "right" ? half : 0) + 12;
        int height = Math.Min(740, work.Bottom - work.Top - 80);
        if (!SetWindowPos(handle, 0, x, work.Top + 36, half - 24, height, 0x40 | 0x10 | 0x04))
            throw new InvalidOperationException("Cannot show the owned Windows functional test window.");
    }
}


static class NorthbayFreeDriveCheck98
{
    static int Main(string[] args)
    {
        string payload = Environment.GetEnvironmentVariable("BUILD93_PAYLOAD")!;
        string fixture = Environment.GetEnvironmentVariable("B98_NORTHBAY_DRIVER_FIXTURE")!;
        string vehicle = Environment.GetEnvironmentVariable("B98_GARRATT_PACKAGE")!;
        AppContext.SetData("APP_CONTEXT_BASE_DIRECTORY", payload + Path.DirectorySeparatorChar);
        string native = Path.Combine(payload, "runtimes", "win-x64", "native");
        Environment.SetEnvironmentVariable("PATH", native + Path.PathSeparator + Environment.GetEnvironmentVariable("PATH"));
        _ = NativeLibrary.Load(Path.Combine(native, "glfw3.dll"));
        DebugLog.StartFile(Path.Combine(args[1], "logs"));
        try { Build98NorthbayDriverWindowProbe.Run(fixture, args[1], vehicle); return 0; }
        catch (Exception failure) { Console.Error.WriteLine(failure); return 1; }
    }
}

internal static class Build98NorthbayDriverWindowProbe
{
    private const string Map = "northbay-county-ts10";
    private const string RouteKuid = "44700:829045:1";
    private const string Garratt = "44700:8442";
    private const string GarrattManifest = "f56b651b55cf60c23501ca115f8b401b543f2394eeee3faf248ff5bf6f3204d3";
    private const string Engine = "5f70a602f80b11b0d2e377f033eb10d9e6e212a832123673f403dc03f12ab205";
    private const string Switch = "route:native:route:50800";
    private const string Trigger = "native:route:6098";
    private const BindingFlags Members = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;

    private sealed record ColdEvidence(int Process, string Assembly, string Save, string Sha, string RouteHash,
        NativeTrackCoordinate Coordinate, string Vehicle, string Driver, string Branch, string Trigger);

    internal static void Run(string fixture, string output, string originalGarratt)
    {
        string assets = Path.Combine(fixture, "TrainzResources");
        string state = Environment.GetEnvironmentVariable("B98_NORTHBAY_DRIVER_STATE")!;
        string evidencePath = Path.Combine(state, "northbay-driver-checkpoint.json");
        bool cold = Environment.GetEnvironmentVariable("B98_CLASSIC_FREE_DRIVE_PHASE") == "resume";
        string map = Path.Combine(assets, "maps", Map, "manifest.json");
        string triggerBank = Path.Combine(assets, "backend", "track-trigger-ranges-northbay-ts10.json");
        var checks = new List<object>();
        var phases = new List<object>();
        var elapsed = Stopwatch.StartNew();
        string step = "Original private route and prepared Garratt inputs";
        TrainzLabWindow? window = null;
        try
        {
            using var mapDoc = JsonDocument.Parse(File.ReadAllBytes(map));
            Require(mapDoc.RootElement.GetProperty("routePreparationOnly98").GetBoolean() &&
                mapDoc.RootElement.GetProperty("sourceRoute").GetProperty("kuid").GetString() == RouteKuid,
                "The engine fixture must identify the private Northbay TS10 original.");
            Require(File.Exists(triggerBank) && Hash(triggerBank) == "0f47ccc02d32d5b5af33f22f64b46b6ba34810b55d2815f3e44354219534fb34",
                "Add the verified Northbay Trigger and TrackMark bank to the full private fixture before running the window.");
            Require((cold ? File.Exists(evidencePath) : !Directory.Exists(state)) && Hash(Path.Combine(originalGarratt, "vehicle.json")) == GarrattManifest,
                "Use a fresh isolated window state and the exact prepared original Garratt package.");
            string installed = Path.Combine(state, "UserData", "local", "vehicles", "44700-8442-7");
            string? package = Environment.GetEnvironmentVariable("B98_INSTALL_GARRATT_FROM_TLKUID");
            if (cold)
                Require(Hash(Path.Combine(installed, "vehicle.json")) == GarrattManifest, "Cold state lost the exact Garratt.");
            else if (package is not null)
            {
                string inbox = Path.Combine(state, "UserData", "editing", "kuid-inbox");
                Directory.CreateDirectory(inbox);
                File.Copy(package, Path.Combine(inbox, "garratt.tlkuid"));
                AssetLoader.ApplyAndroidLocalContentAtStartup98(assets, state);
                Require(File.Exists(Path.Combine(installed, "vehicle.json")) &&
                    Hash(Path.Combine(installed, "vehicle.json")) == GarrattManifest && !Directory.EnumerateFiles(inbox).Any(),
                    "The exact prepared Garratt archive did not publish at startup.");
                Check("Prepared traincar archive installs into the normal state used by the game window", new { body = GarrattManifest });
            }
            else
                foreach (string member in Directory.EnumerateFiles(originalGarratt, "*", SearchOption.AllDirectories))
                {
                    string destination = Path.Combine(installed, Path.GetRelativePath(originalGarratt, member));
                    Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
                    File.Copy(member, destination);
                }
            if (Environment.GetEnvironmentVariable("B98_NORTHBAY_REPLAY_EDITOR_SAVE") is { } previousEditor)
            {
                string locatorFile = Path.Combine(previousEditor, "northbay-route-editor98");
                string[] locator = File.ReadAllLines(locatorFile);
                Require(locator.Length == 2 && Path.GetFileName(locator[0]) == locator[0], "The replay editor locator is invalid.");
                string folder = Path.Combine(previousEditor, locator[0]);
                using var descriptor = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(assets, "maps", Map, "surveyor", "route-only.json")));
                string originalTrack = Path.Combine(assets, descriptor.RootElement.GetProperty("sceneTrack").GetString()!);
                string savedTrack = Path.Combine(folder, "native", "route", "mapfile.trk");
                string savedTrains = Path.Combine(folder, "native", "route", "mapfile.trc");
                Require(!File.Exists(Path.Combine(folder, "native", "session", "profile.dat")) &&
                    Hash(savedTrack) == Hash(originalTrack) && Hash(savedTrains) != Hash(Path.ChangeExtension(originalTrack, ".trc")),
                    "The saved map has a profile, different original track, or no native train edit.");
                Check("The exact saved native route retains its source track and edited train bank without a DAT",
                    new { trackSha = Hash(savedTrack), trainsSha = Hash(savedTrains) });
                string target = Path.Combine(state, "UserData", "local", "routes", "surveyor");
                Directory.CreateDirectory(target);
                File.Copy(locatorFile, Path.Combine(target, "northbay-route-editor98"));
                foreach (string member in Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories))
                {
                    string destination = Path.Combine(target, locator[0], Path.GetRelativePath(folder, member));
                    Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
                    File.Copy(member, destination);
                }
            }

            step = "Launch ordinary Main Menu";
            using var activation = new FunctionalWindowLayout98.StockActivationGuard();
            window = new TrainzLabWindow(new EngineOptions
            {
                AssetsDir = assets, StateDir = state, LogDir = Path.Combine(output, "northbay-driver-logs"),
                ShellMode = true, ShellWidth = 1500, ShellHeight = 740, Vm = true, Hidden = FunctionalWindowLayout98.Enabled,
            });
            FunctionalWindowLayout98.Show(window);
            window.Context.MakeCurrent();
            Call(window, "OnLoad");
            FunctionalWindowLayout98.RequireBackground();
            if (FunctionalWindowLayout98.Enabled) Call(window, "ShellFocusChanged", true, false);
            Set(Get(window, "_shellSettings")!, "AutoPauseOnFocusLoss", false);
            var clock = Stopwatch.StartNew();
            int budget = int.TryParse(Environment.GetEnvironmentVariable("B98_NORTHBAY_WINDOW_SECONDS"), out int seconds)
                ? Math.Clamp(seconds, 200, 480) : 200;
            var frame = new FrameEventArgs(1d / 30d);
            string State() => (string)(Get(window, "_shellState")?.ToString() ?? "");
            string Message() => Get(window, "_shellMessage")?.ToString() ?? "";
            void Pump()
            {
                if (clock.Elapsed.TotalSeconds > budget)
                    throw new TimeoutException($"{step} exhausted the probe's {budget}-second frame budget in {State()}. {Message()}");
                GLFW.PollEvents();
                if (!FunctionalWindowLayout98.Enabled && !window.IsFocused) window.Focus();
                if (FunctionalWindowLayout98.Enabled && Get(window, "_shellFocus") is false)
                    Call(window, "ShellFocusChanged", true, false);
                Set(window, "_shellFocus", true);
                Call(window, "OnUpdateFrame", frame);
                Call(window, "OnRenderFrame", frame);
                if (State() == "Error" || Message().StartsWith("Load refused:", StringComparison.Ordinal))
                    throw new InvalidOperationException(step + " refused. " + Message());
                if (State() == "Loading") Thread.Sleep(1);
            }
            void Until(string phase, Func<bool> ready)
            {
                step = phase;
                var phaseClock = Stopwatch.StartNew();
                bool completed = false;
                try
                {
                    while (!ready()) Pump();
                    completed = true;
                }
                finally
                {
                    phases.Add(new { phase, elapsedSeconds = phaseClock.Elapsed.TotalSeconds, completed, state = State() });
                }
            }
            object? Control(string id)
            {
                Call(window, "LayoutShellControls");
                return ((IEnumerable)Get(window, "_shellControls")!).Cast<object>()
                    .SingleOrDefault(item => Equals(Get(item, "Id"), id));
            }
            void Click(string id)
            {
                if (!id.StartsWith("pause-", StringComparison.Ordinal))
                    Require(Control(id) is { } control && Get(control, "Enabled") is true, "No enabled ordinary control " + id);
                else Call(window, "LayoutShellControls");
                Call(window, "ShellSyntheticClick", id);
            }
            void Check(string name, object detail)
            {
                checks.Add(new { name, detail });
                Console.WriteLine("PASS " + name);
            }
            (TrainSim World, Scene Scene, NativeNormalSession Native, GslHost Host) Owners()
                => ((TrainSim)Get(window, "_sim")!, (Scene)Get(window, "_scene")!,
                    (NativeNormalSession)Get(window, "_nativeSession")!, (GslHost)Get(window, "_gslHost")!);


            void DriveBeforeCheckpoint(TrainVehicle vehicle, string label)
            {
                Until("Northbay manual DCC control is active", () => Get(window, "PlayerDrivingInputAllowed93") is true &&
                    Control("hud-dcc") is { } dcc && Get(dcc, "Enabled") is true);
                var before = vehicle.SourceGeometry!.Coordinate;
                Call(window, "SetDriverDcc", .4f);
                Require(Get(window, "_driverDcc") is float dial && dial == .4f, "Northbay DCC refused the fixture input.");
                bool Moved() => vehicle.SourceGeometry?.Coordinate is { } active &&
                    (active.Edge != before.Edge || MathF.Abs(active.Distance - before.Distance) >= .25f);
                for (int frames = 0; frames < 240 && !Moved(); frames++) Pump();
                Require(Moved(), $"Northbay Garratt did not move from {before} within eight simulated seconds.");
                Call(window, "SetDriverDcc", 0f);
                Check(label, new { before, after = vehicle.SourceGeometry!.Coordinate });
            }

            Until("Main Menu Routes control", () => State() == "MainMenu" && Control("main-routes") is not null);
            if (cold)
            {
                step = "Verify the exact Northbay writer checkpoint in a new process";
                var expected = JsonSerializer.Deserialize<ColdEvidence>(File.ReadAllBytes(evidencePath))!;
                string writerAssembly = Environment.GetEnvironmentVariable("B98_CLASSIC_FREE_DRIVE_WRITER_ASSEMBLY")
                    ?? Hash(typeof(TrainzLabWindow).Assembly.Location);
                string checkpoint = Path.Combine(state, "UserData", "saves", Map, Path.GetFileName(expected.Save));
                Require(expected.Process != Environment.ProcessId && expected.Assembly == writerAssembly &&
                    expected.Sha == Hash(expected.Save) && expected.Sha == Hash(checkpoint),
                    "Cold resume requires the exact source checkpoint and its matching isolated copy.");
                Click("main-saved");
                Until("Single isolated Northbay save row", () => Control("saved-row-0") is not null);
                Click("saved-row-0");
                Click("saved-resume");
                Until("Cold Northbay Driver resumes from Saved Sessions", () => State() == "Paused" &&
                    Get(window, "_lastShellRestoreSucceeded83") is true);
                var (coldWorld, coldScene, restoredNative, _) = Owners();
                var coldTrain = coldWorld.Trains.Single();
                var coldCar = coldTrain.Vehicles.Single();
                var coldTrigger = restoredNative.TrackTriggers?.Capture().Windows.SingleOrDefault(row => row.RouteId == Trigger);
                Require(restoredNative.Origin == NativeNormalSessionOrigin.Restored &&
                    coldScene.Assets.RouteQuickDrive115?.Hash == expected.RouteHash && coldCar.SourceKey == expected.Vehicle &&
                    coldCar.Spec.Traincar == Garratt && coldCar.Spec.Engine?.Sha256 == Engine &&
                    coldCar.SourceGeometry?.Coordinate == expected.Coordinate && coldTrain.Driver?.IdentityKey == expected.Driver &&
                    coldWorld.SourceTrackGraph!.TryJunction(Switch, out var coldPoint) &&
                    coldPoint.Control.Direction.ToString() == expected.Branch && coldTrigger?.Identity.ToString() == expected.Trigger &&
                    Hash(checkpoint) == expected.Sha,
                    "Cold process changed the Northbay checkpoint, Garratt, crew, source coordinate, junction, or trigger.");
                Check("New process restores the exact Northbay DCC checkpoint", new { expected.Process,
                    readerProcess = Environment.ProcessId, expected.Sha, expected.Coordinate, expected.Vehicle,
                    expected.Driver, expected.Branch, expected.Trigger });
                Call(window, "ResumeShell", "Northbay cold continuation");
                DriveBeforeCheckpoint(coldCar, "Restored Northbay DCC moves the Garratt from its saved coordinate");

                Click("hud-camera");
                Until("Driver Camera views offers Chase view", () => Control("hud-view-1") is not null);
                Click("hud-view-1");
                Until("Chase view shows the restored Garratt", () => Get(window, "_driverCameraMode") is "Chase view" &&
                    Get(window, "DriverMapVisible") is false);
                Pump();
                GL.ReadBuffer(ReadBufferMode.Front);
                try { Call(window, "SaveScreenshot", Environment.GetEnvironmentVariable("B98_CLASSIC_FREE_DRIVE_INSPECT")!); }
                finally { GL.ReadBuffer(ReadBufferMode.Back); }
                Write(true, null);
                return;
            }

            if (Environment.GetEnvironmentVariable("B98_NORTHBAY_REPLAY_EDITOR_SAVE") is not null)
            {
                Click("main-routes");
                Until("Northbay in Routes browser", () => State() == "Routes" && Control("route-northbay-county-ts10") is not null);
                Click("route-northbay-county-ts10");
                Click("browser-edit");
                Until("Northbay reopens the previously saved map", () => State() == "Surveyor" &&
                    Get(window, "_surveyorEditor90") is SurveyorEditorSession);
                var replayed = (SurveyorEditorSession)Get(window, "_surveyorEditor90")!;
                var replayedBundle = replayed.SnapshotBundle();
                Require(replayed.NativeTrains93.Single().Vehicles.Count == 1 &&
                    replayedBundle.RouteLayers.Layers.Single().NameBytes.AsSpan()
                        .SequenceEqual(System.Text.Encoding.UTF8.GetBytes("Northbay review\0")) &&
                    !replayedBundle.EncodeFiles().ContainsKey("session/profile.dat"),
                    "The replay contains a different native train, layer name, or session population.");
                Check("The saved map is reopened through the Northbay Routes editor", new { trains = 1 });
                CheckRouteF2();
                Write(true, null);
                return;
            }
            if (Environment.GetEnvironmentVariable("B98_NORTHBAY_ROUTE_EDITOR_ONLY") == "1")
            {
                string source = Path.Combine(Path.GetDirectoryName(output)!, "r585-northbay-route-editor-window-r2", "northbay-driver.json");
                using var captured = JsonDocument.Parse(File.ReadAllBytes(source));
                var prior = captured.RootElement.GetProperty("checks").EnumerateArray().Single(row =>
                    row.GetProperty("name").GetString() == "Normal DCC moves the restored Garratt along its source rail")
                    .GetProperty("detail").GetProperty("before");
                var coordinate = new NativeTrackCoordinate(prior.GetProperty("Edge").GetInt32(),
                    prior.GetProperty("Distance").GetSingle(), prior.GetProperty("Flipped").GetBoolean());
                CheckRouteEditor(coordinate, AssetLoader.Load(assets, Map).Placements.Count);
                Write(true, null);
                return;
            }
            if (Environment.GetEnvironmentVariable("B98_GARRATT_RAILYARD_HORN") == "1")
            {
                Click("main-railyard");
                Until("Imported Garratt Railyard preview", () => State() == "Railyard" && Get(window, "_railyardPreview") is RailyardPreview);
                var preview = (RailyardPreview)Get(window, "_railyardPreview")!;
                var entry = preview.Catalog.Entries.Single(entry => entry.Kuid == Garratt);
                preview.Select(entry);
                using var donor = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(originalGarratt, "vehicle.json")));
                var bogies = donor.RootElement.GetProperty("bogeys");
                for (int i = 0; i < bogies.GetArrayLength(); i++)
                {
                    var mount = bogies[i].GetProperty("attachmentGl").EnumerateArray().Select(row => row.GetSingle()).ToArray();
                    var parts = entry.Template.Parts.Where(part => part.Name.StartsWith($"bogey{i}_", StringComparison.Ordinal)).ToArray();
                    Require(parts.Length == bogies[i].GetProperty("parts").GetArrayLength() && parts.All(part =>
                        part.Offset.X == mount[0] && part.Offset.Y == mount[1] && part.Offset.Z == mount[2]),
                        "The Garratt Railyard bogie parts do not match the checked source mount.");
                }
                Pump();
                GL.ReadBuffer(ReadBufferMode.Front);
                try { Call(window, "SaveScreenshot", Path.Combine(output, "garratt-railyard.png")); }
                finally { GL.ReadBuffer(ReadBufferMode.Back); }
                int horns = preview.HornRequests, releases = preview.HornReleases;
                Click("railyard-horn");
                Require(preview.HornRequests == horns + 1 && preview.HornRemaining > 0 &&
                    Get(preview, "Audio") is AudioEngine audio && audio.ResolveHornForTraincar(Garratt) == preview.Controls?.Horn,
                    "The actual Garratt horn button did not start the prepared whistle.");
                Until("Garratt's one-second Railyard whistle release", () => preview.HornReleases == releases + 1);
                Check("Railyard draws the original Garratt bogie mounts and plays its prepared whistle",
                    new { parts = preview.SourceInstanceCount, horn = preview.Controls!.Horn, preview.HornRequests, preview.HornReleases });
                Click("railyard-back");
                Until("Return from Railyard to Main Menu", () => State() == "MainMenu" && Control("main-routes") is not null);
            }
            Click("main-routes");
            Until("Northbay card in private Routes menu", () => State() == "Routes" && Control("route-" + Map) is not null);
            Click("route-" + Map);
            bool fromSessions = Environment.GetEnvironmentVariable("B98_IMPORT_FROM_SESSIONS") == "1";
            if (fromSessions)
            {
                Click("routes-sessions");
                Until("Northbay Free Drive row in Sessions", () => State() == "Sessions" && Control("sessions-drive") is not null);
                Require(Get(window, "_browserSession") is ShellSession { Name: "Free Drive", RouteQuickDrive115: true, SourceIdentity: RouteKuid },
                    "Northbay Sessions did not choose the playable route-only entry.");
                Click("sessions-drive");
            }
            else Click("routes-quick");
            Until("Ordinary route-only Driver completion", () => State() is "Driver" or "Paused");
            if (State() == "Paused") Call(window, "ResumeShell", "Northbay fixture DriverSetup");
            var (world, scene, session, host) = Owners();
            var route = scene.Assets.RouteQuickDrive115 ?? throw new InvalidDataException("The launch borrowed a non-route-only context.");
            Require(route.MapId == Map && route.RouteKuid == RouteKuid &&
                scene.Assets.AuthoredSession is null && Get(host, "CurrentSession") is null &&
                Get(host, "Available") is true && Get(host, "IsInProcess83") is true &&
                world.NativeWorld is not null && ReferenceEquals(session.World, world),
                "The real Routes action did not produce a native route-only Driver world.");
            Check(fromSessions ? "Northbay launches from Sessions → Free Drive" : "Private Northbay launches from the ordinary Routes Quick Drive control",
                new { route.MapId, route.RouteKuid, route.Hash });

            if (Environment.GetEnvironmentVariable("B98_NORTHBAY_PHYSICAL_TRACKSIDE") == "1")
            {
                step = "Northbay physical trackside body admission";
                var physical = scene.Assets.Placements.Where(part => part.SourceAttached &&
                    scene.Assets.Meshes[part.MeshId].Name.StartsWith("northbay-physical-trackside/", StringComparison.Ordinal)).ToArray();
                string placementPath = Path.Combine(assets, "maps", Map, "external-northbay-physical-trackside", "placements.json");
                using var placed = JsonDocument.Parse(File.ReadAllBytes(placementPath));
                var original = placed.RootElement.EnumerateArray().ToArray();
                Require(physical.Length == 51 && original.Length == physical.Length && physical.Select(part => part.MeshId).Distinct().Count() == 7,
                    "The ordinary Northbay load did not admit all 51 bodies and seven models.");
                for (int i = 0; i < original.Length; i++)
                {
                    var position = original[i].GetProperty("savedPos");
                    Require(physical[i].Position == new Vector3(position[0].GetSingle(), position[1].GetSingle(), position[2].GetSingle()) &&
                        physical[i].YawDeg == original[i].GetProperty("yaw").GetSingle(),
                        "Northbay's original trackside pose changed for actor " + original[i].GetProperty("actor").GetInt32());
                }
                Check("Northbay draws 51 exact physical trackside placements from seven original models",
                    new { placements = physical.Length, models = physical.Select(part => part.MeshId).Distinct().Count() });
            }

            if (Environment.GetEnvironmentVariable("B98_IMPORTED_TRACKSIDE") == "1")
            {
                step = "Northbay authored junction names and toggle sounds";
                var overlay = (JunctionOverlay)Get(window, "_junctionOverlay")!;
                var network = (TrackNetwork)Get(window, "_network")!;
                overlay.MapNames(network);
                var names = NativeMapNameSource.Load(Path.Combine(assets, "maps", Map));
                var targets = overlay.Named.Where(lever => lever.MappedVertex >= 0).ToArray();
                Require(targets.Length == 109 && targets.All(lever => lever.SourceRecordId89 is uint identity &&
                    names.TryActor("route:native:route:" + identity, out var source) &&
                    overlay.NameAt(lever.MappedVertex) == source.AuthoredName),
                    "The live Northbay junction display did not bind all exact source names: " + targets.Length);
                var audio = (AudioEngine)Get(window, "_audio")!;
                var local = targets.Where(lever => lever.Kuid.StartsWith("63290:", StringComparison.Ordinal)).ToArray();
                Require(local.Length == 107 && local.Select(lever => audio.ResolveLever(lever.Kuid)).Distinct().Count() == 3 &&
                    local.All(lever => audio.ResolveLever(lever.Kuid)?.StartsWith("northbay_junction_", StringComparison.Ordinal) == true),
                    "The Northbay junctions did not resolve the three exact local WAVs.");
                var owner = network.JunctionController ?? throw new InvalidDataException("Northbay junction controller missing");
                var target = local.First();
                string key = "junction-toggle:" + target.MappedVertex;
                Require(owner.TryCycle(target.MappedVertex, world, out string reason), reason);
                if (audio.Enabled)
                    Require(audio.IsVoiceCompletionPending(key), "A committed Northbay switch did not play its WAV.");
                Check("Northbay binds 109 saved names and plays its authored local switch WAV on a committed throw",
                    new { named = targets.Length, local = local.Length, audio.Enabled, playing = audio.IsVoiceCompletionPending(key) });
            }

            var runtime = (CompiledSessionRuntime83)(Get(host, "DirectSessionRuntime83") ??
                throw new InvalidDataException("Native route-only gameplay runtime is absent."));
            bool checkWater = Environment.GetEnvironmentVariable("B98_NORTHBAY_WATER_CHECK") == "1";
            if (Environment.GetEnvironmentVariable("B98_NORTHBAY_NIGHT_CHECK") == "1")
            {
                step = "The normal scene classifies the Northbay night-only mesh parts";
                var night = Get(scene.Assets, "NorthbayNightMeshes98") as IReadOnlySet<int> ??
                    throw new InvalidDataException("The route did not load its pinned Northbay night model bank.");
                int nightParts = scene.Assets.Placements.Count(row => night.Contains(row.MeshId));
                Require(nightParts == 295 && scene.NightSceneryPlacementCount >= nightParts,
                    "Northbay's 295 night-only parts did not join the real night batches.");
                Check(step, new { nightParts, loadedNight = scene.NightSceneryPlacementCount });
            }
            int WaterRuntimeCount(GslHost actualHost)
            {
                var loading = Get(actualHost, "directIndustryLoading83") ??
                    throw new InvalidDataException("The ordinary Northbay host did not start its industry owner.");
                var capture = Call(loading, "Capture") ?? throw new InvalidDataException("Northbay industry capture missing.");
                var owners = Get(capture, "Runtime922") as System.Collections.IDictionary;
                return owners?.Values.Cast<object>().Count(state =>
                    Get(state, "Script") is { } script && Get(script, "ClassName") as string == "watertank") ?? 0;
            }
            if (checkWater)
            {
                step = "The ordinary Northbay load starts ten exact water tank owners";
                int waterTanks = WaterRuntimeCount(host);
                Require(waterTanks == 10, "The normal startup did not admit all ten exact water tank owners.");
                Check(step, new { waterTanks });
            }
            var defaultRules = runtime.Sessions[route.RuntimeId];
            var setup = defaultRules.Rules.Values.Single(rule => rule.ClassName == "DriverSetupRule");
            Until("DriverSetup timer completion and Garratt placement", () =>
            {
                if (setup.State is CompiledSessionRuleState83.Refused or CompiledSessionRuleState83.Faulted)
                    throw new InvalidDataException("The real DriverSetup rule refused. " + setup.LastError);
                return setup.State == CompiledSessionRuleState83.Ended &&
                    world.Trains.SelectMany(train => train.Vehicles).Any(vehicle => vehicle.Spec.Traincar == Garratt);
            });
            string[] classes = ["DriverSetupRule", "DriverCommandRule", "CleanUpDerailedTrains", "QuickDrive", "ConsistDataHandler"];
            var train = world.Trains.Single();
            var car = train.Vehicles.Single();
            var origin = car.SourceGeometry?.Coordinate ?? throw new InvalidDataException("Garratt has no authored rail coordinate.");
            Require(defaultRules.Rules.Values.OrderBy(rule => rule.RuleIndex).Select(rule => rule.ClassName).SequenceEqual(classes) &&
                defaultRules.Entry.Kuid.Length == 0 && setup.State == CompiledSessionRuleState83.Ended &&
                Get(window, "_northbayStarterWorld98") is null && car.Spec.Traincar == Garratt &&
                car.Spec.Engine?.Sha256 == Engine && train.Driver is { } crew && crew.VehicleKey == car.SourceKey &&
                origin.Edge == 5 && world.NativeWorld!.MovementWorldOrder.Count == 1,
                "Authored DriverSetup did not hand off to the exact prepared Garratt, crew and Gossen start span.");
            string vehicleKey = car.SourceKey;
            string driverKey = train.Driver!.IdentityKey;
            Check("Original DriverSetup timer ends before the normal Garratt admission", new
            {
                rule = setup.ClassName, state = setup.State.ToString(), vehicle = vehicleKey,
                driver = driverKey, engine = car.Spec.Engine!.Sha256, span = origin.Edge, distance = origin.Distance,
            });
            if (Environment.GetEnvironmentVariable("B98_EXPECT_NORTHBAY_CHASE_CLEAR") == "1")
            {
                var direction = (Vector3)Get(window, "_driverChaseTravel")!;
                var original = direction * 28f + Vector3.UnitY * 11f;
                var offset = (Vector3)Get(window, "_driverCameraOffset")!;
                var across = new Vector3(offset.X, 0, offset.Z).Normalized();
                var forward = new Vector3(original.X, 0, original.Z).Normalized();
                float angle = MathHelper.RadiansToDegrees(MathF.Acos(Math.Clamp(Vector3.Dot(across, forward), -1f, 1f)));
                Require(Get(window, "_driverCameraMode") is "Chase view" && angle is >= 14.9f and <= 45.1f &&
                    MathF.Abs(offset.Length - original.Length) < .01f && offset.Y == original.Y,
                    "The opening view did not choose a clear orbit while retaining Chase distance and height.");
                Check("Northbay startup clears near scenery at the ordinary Chase distance and height", new { radius = offset.Length, angle });
            }
            if (Environment.GetEnvironmentVariable("B98_MEASURE_NORTHBAY_CHASE") == "1")
            {
                var camera = (Camera)Get(window, "_camera")!;
                var orbit = (Vector3)Get(window, "_driverCameraOffset")!;
                Vector3 eye = camera.Position;
                Vector3 up = Vector3.Normalize(Vector3.Cross(camera.Right, camera.Forward));
                float height = MathF.Tan(MathHelper.DegreesToRadians(camera.EffectiveFovDegrees) * .5f);
                float aspect = (float)window.FramebufferSize.X / window.FramebufferSize.Y;
                var samples = new List<object>();
                foreach (float scale in new[] { 1f, .9f, .8f, .7f, .6f })
                foreach (float y in new[] { -.85f, -.6f, -.35f, 0f })
                foreach (float x in new[] { -.4f, 0f, .4f })
                {
                    Vector3 ray = Vector3.Normalize(camera.Forward + camera.Right * (x * height * aspect) + up * (y * height));
                    Vector3 start = eye + orbit * (scale - 1);
                    var hits = new List<(float Distance, SceneryBatch Batch)>();
                    foreach (var batch in scene.SceneryBatches)
                    for (int i = 0; i < batch.Count; i++)
                    {
                        if (batch.HiddenSlots89 is { } hidden && hidden[i]) continue;
                        float distance = RayEntry(start, ray, batch.WorldMin[i], batch.WorldMax[i]);
                        if (distance <= 14f) hits.Add((distance, batch));
                    }
                    samples.Add(new { scale, x, y, terrain = hits.OrderBy(hit => hit.Distance).Take(4)
                        .Select(hit => new { hit.Distance, hit.Batch.MeshName, hit.Batch.Material.Name,
                            hit.Batch.Material.Blend, hit.Batch.Material.AlphaCut }).ToArray() });
                }
                File.WriteAllText(Path.Combine(output, "northbay-chase-measure.json"), JsonSerializer.Serialize(new
                {
                    eye = new[] { eye.X, eye.Y, eye.Z }, orbit = new[] { orbit.X, orbit.Y, orbit.Z },
                    batches = scene.SceneryBatches.Count, samples
                }, new JsonSerializerOptions { WriteIndented = true }));

                static float RayEntry(Vector3 start, Vector3 ray, Vector3 low, Vector3 high)
                {
                    float enter = 0, leave = 14f;
                    for (int axis = 0; axis < 3; axis++)
                    {
                        if (MathF.Abs(ray[axis]) < .000001f)
                        {
                            if (start[axis] < low[axis] || start[axis] > high[axis]) return float.PositiveInfinity;
                            continue;
                        }
                        float a = (low[axis] - start[axis]) / ray[axis], b = (high[axis] - start[axis]) / ray[axis];
                        enter = MathF.Max(enter, MathF.Min(a, b));
                        leave = MathF.Min(leave, MathF.Max(a, b));
                        if (leave < enter) return float.PositiveInfinity;
                    }
                    return enter;
                }
            }
            if (Environment.GetEnvironmentVariable("B98_EXPECT_STARTER_GUIDE_HIDDEN") == "1")
            {
                Require(Control("quick-tip-close") is null, "The starter showed the empty-route placement guide.");
                Check("A route with a scheduled starting locomotive skips the empty-route guide", new { route.MapId, vehicle = vehicleKey });
            }
            for (int page = 0; page < 2 && Control("quick-tip-close") is not null; page++)
                Click("quick-tip-close");
            Require(Control("quick-tip-close") is null, "The initial QuickDrive guide did not close through its own button.");

            if (Environment.GetEnvironmentVariable("B98_NORTHBAY_LIVE_WATER") == "1")
            {
                step = "Select the original Gossen water destination and Load from the live command menu";
                var industryType = typeof(TrainVehicle).Assembly.GetType("TrainzLab.Engine.NativeIndustrySource83", throwOnError: true)!;
                var industrySource = industryType.GetMethod("Load", BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic,
                    null, [typeof(string)], null)!.Invoke(null, [Path.GetDirectoryName(map)!]);
                var loading = Get(host, "directIndustryLoading83")!;
                var tanks = ((IEnumerable)Get(industrySource!, "Industries")!).Cast<object>();
                var gossen = tanks.Single(row => Get(row, "Name") is string name && name == "Gossen Watertank");
                int offset = (int)Get(gossen, "RecordOffset")!;
                uint Water() => car.Dynamics!.Products!.Queues.Single(queue => queue.Name == "load-water").Quantity;
                uint Tank() => (uint)Call(loading, "QueueQuantity", offset, "water_out")!;

                JsonElement Menu(object request) => JsonSerializer.SerializeToElement(Call(host,
                    "HandleInProcessDriverMenu83", JsonSerializer.SerializeToElement(request)));
                IEnumerable<(string[] Labels, JsonElement Path)> Leaves(JsonElement rows, string[] parent)
                {
                    foreach (var row in rows.EnumerateArray())
                    {
                        string[] labels = [..parent, row.GetProperty("label").GetString()!.TrimEnd(' ', '>')];
                        if (row.TryGetProperty("items", out var children))
                            foreach (var child in Leaves(children, labels)) yield return child;
                        else if (row.GetProperty("kind").GetString() == "item")
                            yield return (labels, row.GetProperty("path"));
                    }
                }
                void Queue(Func<string[], bool> match)
                {
                    var menu = Menu(new { action = "open", driver = driverKey });
                    var leaves = Leaves(menu.GetProperty("items"), []).ToArray();
                    var routes = leaves.Where(leaf => match(leaf.Labels)).ToArray();
                    Require(routes.Length == 1, "The live menu did not provide one distinct command. " +
                        string.Join(" / ", leaves.Where(leaf => leaf.Labels.Any(label => label.Contains("Gossen", StringComparison.OrdinalIgnoreCase))).Select(leaf => string.Join(" > ", leaf.Labels))));
                    var result = Menu(new { action = "select", driver = driverKey,
                        generation = menu.GetProperty("generation").GetInt64(), path = routes[0].Path });
                    Require(result.GetProperty("dispatched").GetBoolean(), "The live command menu refused its own selection.");
                }
                if (Environment.GetEnvironmentVariable("B98_NORTHBAY_FIXED_DESTINATIONS") == "1")
                {
                    JsonDocument Receipt(string name, string sha)
                    {
                        string path = Path.Combine(Path.GetDirectoryName(output)!, name);
                        Require(Hash(path) == sha, "The independent destination source receipt changed: " + name);
                        return JsonDocument.Parse(File.ReadAllBytes(path));
                    }
                    using var source = Receipt("northbay-driver-destinations-original98.json",
                        "10188e3495d2731ed90cd8eb2048c41f99a6bfd33f9184c40f422f6d2289e502");
                    using var product = Receipt("northbay-product-driver-destinations-original98.json",
                        "e4ff8d0b6d12a5521ea34f4c1b5b11f7c01c8be5bcfb43d92d990239e722c2e0");
                    var menu = Menu(new { action = "open", driver = driverKey });
                    var leaves = Leaves(menu.GetProperty("items"), []).Where(leaf =>
                        leaf.Labels[0].StartsWith("Navigate To", StringComparison.OrdinalIgnoreCase)).ToArray();
                    int count = 0;
                    void Compare(int actor, JsonElement destinations)
                    {
                        var owner = tanks.Single(row => (int)Get(row, "RecordId")! == actor);
                        string name = (string)Get(owner, "Name")!;
                        foreach (var target in destinations.EnumerateArray())
                        {
                            string label = target.GetProperty("label").GetString()!;
                            string track = target.GetProperty("track").GetString()!;
                            Require(leaves.Count(leaf => leaf.Labels.Contains(name) && leaf.Labels[^1] == label) == 1,
                                "The live original menu lost " + name + " / " + label);
                            var bound = Call(host, "ResolveDirectIndustryNavigation83", name, track)!;
                            Require((string)Get(bound, "RouteKey")! == "route:" + Get(owner, "RecordOffset") &&
                                (string)Get(bound, "TrackName")! == track, "The menu destination resolved the wrong source track.");
                            count++;
                        }
                    }
                    foreach (var asset in source.RootElement.GetProperty("assets").EnumerateObject())
                        Compare(asset.Value.GetProperty("actors")[0].GetInt32(), asset.Value.GetProperty("destinations"));
                    foreach (var asset in product.RootElement.GetProperty("assets").EnumerateObject())
                    foreach (var actor in asset.Value.GetProperty("actors").EnumerateArray())
                        Compare(actor.GetProperty("recordId").GetInt32(), actor.GetProperty("freshEnglishDestinations"));
                    Require(count == 35, "A source destination was unexpectedly hidden.");
                    _ = Menu(new { action = "close" });
                    Check("Northbay offers all 35 source-backed industry destinations", new { count });
                }
                Queue(labels => labels[0].StartsWith("Navigate To", StringComparison.OrdinalIgnoreCase) &&
                    labels.Contains("Gossen Watertank", StringComparer.OrdinalIgnoreCase) &&
                    labels[^1].Equals("Water and Coal pickup", StringComparison.OrdinalIgnoreCase));
                Queue(labels => labels.Length == 1 && labels[0].Equals("Load", StringComparison.OrdinalIgnoreCase));
                uint initialWater = Water(), initialTank = Tank();
                Until("The live Garratt drives to Gossen and fills from its water tank", () =>
                    Water() == 5100 && Tank() < initialTank);
                uint finalWater = Water(), finalTank = Tank();
                Require(finalWater - initialWater <= initialTank - finalTank &&
                    car.SourceGeometry?.Coordinate.Edge == 625,
                    "The fill did not occur on the expected original Gossen water span.");
                Check(step, new { initialWater, finalWater, initialTank, finalTank, rail = car.SourceGeometry!.Coordinate.Edge });
            }

            step = "Set authored point through the native script service";
            var graph = world.SourceTrackGraph ?? throw new InvalidDataException("Driver has no source junction graph.");
            Require(graph.TryJunction(Switch, out var junction) && !junction.Source.TopologyOnly922 &&
                junction.Source.Lever?.RecordId == 50800 && junction.Source.Knot == 8674,
                "The saved 3RP09 switch has no canonical source owner.");
            JsonElement JunctionCommand(string operation, int? direction = null)
                => JsonSerializer.SerializeToElement(Call(host, "ApplyNativeTrackService",
                    JsonSerializer.SerializeToElement(new { operation, junction = junction.Identity, direction })));
            int before = JunctionCommand("Junction.GetDirection").GetProperty("value").GetInt32();
            Require(before is 0 or 2, "The script-side switch direction is outside its two saved branches.");
            int requested = 2 - before;
            var setter = JunctionCommand("Junction.SetDirection", requested);
            Require(setter.GetProperty("value").GetBoolean() &&
                JunctionCommand("Junction.GetDirection").GetProperty("value").GetInt32() == requested &&
                scene.Network.JunctionController?.Branch(8674) == requested / 2,
                "The ordinary script setter did not change the original physical rail branch.");
            uint switchIdentity = junction.Identity;
            Check("Native script Junction.SetDirection updates the saved 3RP09 point", new { switchIdentity, before, requested });

            if (Environment.GetEnvironmentVariable("B98_IMPORTED_STEAM_LOD") == "1")
            {
                var draws = scene.Consists[car.SourceConsistIndex].Parts;
                var body = draws.First(part => part.Name == "body");
                var carrier = draws.Single(part => part.Name == "bogey0_0");
                var children = draws.Where(part => part.Name.StartsWith("bogey1_", StringComparison.Ordinal) ||
                    part.Name.StartsWith("bogey2_", StringComparison.Ordinal)).ToArray();
                Vector3 target = body.Model.Row3.Xyz;
                void Detail(float depth) => Call(scene, "ApplyVehicleLod97f9", target - Vector3.UnitX * depth, Vector3.UnitX, 500f, 1000f);
                bool originalSetting = LowEnd97f10.Enabled;
                try
                {
                    LowEnd97f10.Enabled = true;
                    Detail(1000f);
                    int farHidden = children.Count(part => Get(part, "LodHidden") is true);
                    int farAlternates = draws.Sum(part => (Get(part, "LodAlternates") as ConsistDraw[])?.Length ?? 0);
                    bool carrierHidden = Get(carrier, "LodHidden") is true;
                    Require(children.Length == 91 && farHidden == 91 && !carrierHidden && farAlternates == 18,
                        $"The far Garratt selected {farAlternates} low body parts and hid {farHidden}/{children.Length} engine parts. " +
                        $"Carrier hidden={carrierHidden}; LOD owners={scene.LodVehicles97f9}, lowered={scene.LodLowered97f9}.");
                    Detail(1f);
                    Require(children.All(part => Get(part, "LodHidden") is false) && Get(body, "LodAlternates") is null,
                        "The near Garratt did not restore its separate authored engine units.");
                    Detail(1000f);
                    LowEnd97f10.Enabled = false;
                    Detail(1000f);
                    Require(children.All(part => Get(part, "LodHidden") is false) && Get(body, "LodAlternates") is null,
                        "Disabling Low-End detail did not restore the high detail Garratt.");
                    Check("Garratt swaps the complete far body and separate near engine units", new { cullParts = children.Length, lowBodyParts = 18 });
                }
                finally { LowEnd97f10.Enabled = originalSetting; }
            }

            bool checkCab = Environment.GetEnvironmentVariable("B98_IMPORTED_STEAM_CAB") == "1";
            if (Environment.GetEnvironmentVariable("B98_CAPTURE_ROUTE_FRAMES") == "1")
                Call(window, "SaveScreenshot", Path.Combine(output, "northbay-driver.png"));
            const string interior = "44700:55422";
            bool CabDrawn(Scene currentScene, TrainVehicle owner) => window.InteriorCameraActive &&
                window.InteriorCameraKuid == interior && currentScene.CabFor(interior)?.Visible == true &&
                ReferenceEquals(currentScene.CurrentCabView?.Controls?.Vehicle, owner);
            if (checkCab)
            {
                Click("hud-camera");
                Until("Northbay Driver Camera views menu", () => Control("hud-view-0") is not null);
                Click("hud-view-0");
                Until("Garratt interior draws with its bound controls", () => CabDrawn(scene, car));
                Check("Camera views opens the Garratt's source interior", new { interior, vehicleKey });
            }

            DriveBeforeCheckpoint(car, "Northbay Free Drive DCC moves the Garratt before Save Game");

            step = "Save through the ordinary Driver Save Game dialog";
            Call(window, "PauseShell", "Northbay native checkpoint");
            Click("hud-menu");
            Until("Open the ordinary Driver dropdown", () => Control("hud-menu-save") is not null);
            Click("hud-menu-save");
            Until("Driver save-name dialog", () => Control("save-name-accept") is not null);
            string save = (string)Get(window, "ShellSavePath")!;
            Require(!File.Exists(save), "The fresh window fixture already has a save.");
            var savedPose = car.Pose;
            var savedCoordinate = car.SourceGeometry!.Coordinate;
            Click("save-name-accept");
            Until("Named Driver save committed", () => File.Exists(save) && Message() == "Session saved.");
            var saved = SnapshotStore.Load(save, out string saveError) ?? throw new InvalidDataException(saveError);
            string saveSha = Hash(save);
            var savedPoint = saved.Native?.World.TrackGraph?.Junctions?.SingleOrDefault(point => point.Identity == switchIdentity);
            var savedTrigger = saved.Native?.World.TrackTriggers?.Windows.SingleOrDefault(entry => entry.RouteId == Trigger);
            Require(saved.Identity.RouteQuickDrive115?.Hash == route.Hash && saved.Identity.SessionKuid is null &&
                saved.VmStatics is not null && savedPoint?.Direction == requested && savedTrigger is not null &&
                session.TrackTriggers?.Capture().Windows.Any(entry => entry.Identity == savedTrigger.Identity && entry.RouteId == Trigger) == true,
                "The ordinary save omitted the route-only identity, script switch, or original Trigger window.");
            Check("Save Game writes the native route and script continuation", new { save, sha256 = saveSha,
                trigger = savedTrigger!.RouteId, triggerIdentity = savedTrigger.Identity, savedBranch = savedPoint!.Direction });

            var continuation = new ColdEvidence(Environment.ProcessId, Hash(typeof(TrainzLabWindow).Assembly.Location),
                save, saveSha, route.Hash, savedCoordinate, vehicleKey, driverKey, requested.ToString(), savedTrigger.Identity.ToString());
            File.WriteAllBytes(evidencePath, JsonSerializer.SerializeToUtf8Bytes(continuation));

            step = "Return to Main Menu and open Saved Sessions";
            Call(window, "ReturnToMenu");
            Until("Main Menu Saved Sessions control", () => State() == "MainMenu" && Control("main-saved") is not null);
            Click("main-saved");
            Until("Single isolated browser save row", () => Control("saved-row-0") is not null);
            Click("saved-row-0");
            Click("saved-resume");
            Until("Cold Saved Sessions restore in a replacement Driver world", () =>
                State() == "Paused" && Get(window, "_lastShellRestoreSucceeded83") is true &&
                Get(window, "_sim") is TrainSim next && !ReferenceEquals(next, world));
            var (restored, restoredScene, restoredSession, restoredHost) = Owners();
            var restoredTrain = restored.Trains.Single();
            var restoredCar = restoredTrain.Vehicles.Single();
            var restoredGraph = restored.SourceTrackGraph ?? throw new InvalidDataException("Restored source graph is missing.");
            var restoredWindow = restoredSession.TrackTriggers?.Capture().Windows.SingleOrDefault(entry => entry.RouteId == Trigger);
            Require(restoredGraph.TryJunction(Switch, out var restoredPoint) && restoredPoint.Identity == switchIdentity &&
                restoredPoint.Control.Direction == requested && restoredSession.Origin == NativeNormalSessionOrigin.Restored &&
                restoredScene.Assets.RouteQuickDrive115?.Hash == route.Hash && restoredCar.SourceKey == vehicleKey &&
                restoredCar.Spec.Traincar == Garratt && restoredCar.Spec.Engine?.Sha256 == Engine &&
                restoredCar.Pose.Equals(savedPose) && restoredCar.SourceGeometry?.Coordinate == savedCoordinate &&
                restoredTrain.Driver?.IdentityKey == driverKey && Get(window, "_northbayStarterWorld98") is null &&
                restoredWindow?.Identity == savedTrigger.Identity && restoredWindow?.State.OuterSquared == savedTrigger.State.OuterSquared &&
                Hash(save) == saveSha,
                "Cold ordinary restore changed the Garratt, crew, source point, Trigger window or writer bytes.");
            Check("Saved Sessions restores the same native Garratt, scripted point and Trigger window", new { switchIdentity,
                branch = restoredPoint.Control.Direction, vehicle = restoredCar.SourceKey, driver = driverKey, sha256 = saveSha });
            if (checkWater)
            {
                step = "Cold Northbay Resume restores all ten water tank owners";
                int waterTanks = WaterRuntimeCount(restoredHost);
                Require(waterTanks == 10, "Cold Resume lost one or more water tank owners.");
                Check(step, new { waterTanks });
            }

            Call(window, "ResumeShell", "Northbay driving check");
            if (checkCab)
            {
                Until("Resumed Garratt interior draws with its restored controls", () => CabDrawn(restoredScene, restoredCar));
                Check("Garratt interior and controls survive cold Resume", new { interior, vehicle = restoredCar.SourceKey });
                Click("hud-camera");
                Until("Northbay Camera views after Resume", () => Control("hud-view-1") is not null);
                Click("hud-view-1");
            }
            Until("The restored Garratt accepts manual driving controls", () => Get(window, "PlayerDrivingInputAllowed93") is true &&
                Control("hud-dcc") is { } dcc && Get(dcc, "Enabled") is true);
            var rearDraws = restoredScene.Consists[restoredCar.SourceConsistIndex].Parts
                .Where(part => part.Name.StartsWith("bogey1_", StringComparison.Ordinal)).ToArray();
            var rearRest = rearDraws.Select(part => Get(part, "BoneMatrix")).ToArray();
            Call(window, "SetDriverDcc", .4f);
            Require(Get(window, "_driverDcc") is float applied && applied == .4f,
                $"The normal Driver action refused the test input. {Get(window, "_driverNotice")}");
            bool Moved() => restoredCar.SourceGeometry?.Coordinate is { } active &&
                (active.Edge != savedCoordinate.Edge || MathF.Abs(active.Distance - savedCoordinate.Distance) >= .25f);
            for (int frameIndex = 0; frameIndex < 240 && !Moved(); frameIndex++) Pump();
            Require(Moved(), $"The normal DCC command did not move the Garratt within eight simulated seconds. " +
                $"Dial={Get(window, "_driverDcc")}, native throttle={Get(restoredTrain, "VmDccThrottle")}, " +
                $"speed={restoredTrain.SpeedKmh}, start={savedCoordinate}, end={restoredCar.SourceGeometry?.Coordinate}.");
            if (Environment.GetEnvironmentVariable("B98_IMPORTED_TRACKSIDE") == "1")
            {
                var audio = (AudioEngine)Get(window, "_audio")!;
                Require(audio.ResolveEngineTagForTraincar(Garratt) == "pb15" && audio.ResolveBellForTraincar83(Garratt) is null,
                    "The Garratt's exact steam or absent bell mapping changed.");
                int Changed() => rearDraws.Where((part, index) => !Equals(Get(part, "BoneMatrix"), rearRest[index])).Count();
                for (int i = 0; i < 75 && Changed() < 34; i++) Pump();
                Require(rearDraws.Length == 47 && Changed() == 34,
                    "The Garratt rear engine did not move exactly its authored 34 parts: " + Changed());
                Check("Garratt restored rear wheels and rods move with their distinct authored rig",
                    new { rearParts = rearDraws.Length, moving = Changed(), bell = audio.ResolveBellForTraincar83(Garratt) });
            }
            Call(window, "SetDriverDcc", 0f);
            Check("Normal DCC moves the restored Garratt along its source rail", new { before = savedCoordinate,
                after = restoredCar.SourceGeometry!.Coordinate });
            if (Environment.GetEnvironmentVariable("B98_NORTHBAY_ROUTE_EDITOR") == "1")
                CheckRouteEditor(savedCoordinate, scene.Assets.Placements.Count);
            Write(true, null);

            void CheckRouteEditor(NativeTrackCoordinate placement, int driverPlacements)
            {
                if (State() != "MainMenu") Call(window, "ReturnToMenu");
                Until("Main Menu before ordinary Northbay route edit", () => State() == "MainMenu" && Control("main-routes") is not null);
                Click("main-routes");
                Until("Northbay in Routes browser", () => State() == "Routes" && Control("route-northbay-county-ts10") is not null);
                Click("route-northbay-county-ts10");
                step = "Normal Northbay Edit Route action";
                Click("browser-edit");
                Until("Northbay map-only Surveyor reaches its owner", () => State() == "Surveyor" ||
                    Message().StartsWith("Editor entry refused:", StringComparison.Ordinal));
                Require(State() == "Surveyor", Message());
                Pump();
                var editor = (SurveyorEditorSession)Get(window, "_surveyorEditor90")!;
                var editorScene = (Scene)Get(window, "_scene")!;
                var beforeEdit = editor.SnapshotBundle().EncodeFiles();
                int editorPlacements = editorScene.Assets.Placements.Count;
                Require(editor.AllowsRouteEditing && !editor.AllowsSessionEditing && editorScene.Assets.AuthoredSession is null &&
                    !beforeEdit.ContainsKey("session/profile.dat") && editor.NativeTrains93.Count == 0,
                    "Map-only Surveyor created a profile or seeded a train before route editing.");
                Require(editorPlacements == driverPlacements && editorPlacements > 0,
                    $"Surveyor loaded {editorPlacements} scenery pieces and the same Driver input loaded {driverPlacements}.");
                Check("Northbay opens the original route and working layers without a profile DAT",
                    new { placements = editorPlacements, driverPlacements });
                var originalLods = ((IEnumerable)Get(Get(editorScene, "ExternalSplineLodDraw")!, "_modules")!).Cast<object>().ToArray();
                var editorLods = ((IEnumerable)Get(Get(editorScene, "SurveyorExternalSplineLod98")!, "_modules")!).Cast<object>().ToArray();
                Require(originalLods.Length > 0 && originalLods.Length == editorLods.Length &&
                    originalLods.Zip(editorLods).All(pair =>
                        Equals(Get(Get(pair.First,"Source")!, "ChordStart"), Get(Get(pair.Second,"Source")!, "ChordStart")) &&
                        Equals(Get(Get(pair.First,"Source")!, "ChordEnd"), Get(Get(pair.Second,"Source")!, "ChordEnd"))),
                    $"Current editor spline endpoints differ from Driver ({editorLods.Length}/{originalLods.Length} modules).");
                Check("Northbay draws the same seasonal rail and trestle module endpoints in Surveyor", new { modules = editorLods.Length });
                GL.ReadBuffer(ReadBufferMode.Front);
                try { Call(window, "SaveScreenshot", Path.Combine(output, "northbay-surveyor.png")); }
                finally { GL.ReadBuffer(ReadBufferMode.Back); }

                step = "Northbay installs a native train on the route layer";
                var stock = editor.NativeStockPalette93.FirstOrDefault(row => row.Vehicle.Name.Contains("Baggage", StringComparison.OrdinalIgnoreCase))
                    ?? editor.NativeStockPalette93.First();
                var placed = editor.PlaceNativeStock93(stock.Key, placement, 0);
                Require(!placed.Session && editor.NativeTrains93.Single().Vehicles.Single().Layer == 0 &&
                    Get(editor, "SurveyorTrainProjection98") is NativeVehicleSceneProjection93 preview && preview.Members.Count == 1,
                    "The placed native train must have a visible route owner.");
                Check(step, new { placed, name = stock.Vehicle.Name });
                editor.RenameLayer(0, System.Text.Encoding.UTF8.GetBytes("Northbay review\0"));
                step = "Save Northbay's native route without a session DAT";
                Click("editor-host:sv93-menu");
                Click("editor-host:sv93-menu:save");
                bool savedNotice = Message().EndsWith(" route saved.", StringComparison.Ordinal);
                if (!savedNotice)
                    File.WriteAllLines(Path.Combine(output, "northbay-save-debug.txt"),
                        DebugLog.Snapshot().Select(entry => entry.ToString()));
                Require(savedNotice, Message());
                string saveRoot = Path.Combine(state, "UserData", "local", "routes", "surveyor");
                string[] locator = File.ReadAllLines(Path.Combine(saveRoot, "northbay-route-editor98"));
                Require(locator.Length == 2 && locator[1].Length == 64, "Normal Save did not pin the Northbay editor locator.");
                string folder = Path.Combine(saveRoot, locator[0]);
                string native = Path.Combine(folder, "native");
                Require(!File.Exists(Path.Combine(native, "session/profile.dat")) &&
                    File.ReadAllBytes(Path.Combine(native, "route/mapfile.trk")).AsSpan().SequenceEqual(beforeEdit["route/mapfile.trk"]),
                    "Northbay Save emitted a DAT or rewrote the unchanged original track.");
                byte[] routeTrains = File.ReadAllBytes(Path.Combine(native, "route/mapfile.trc"));
                Require(!routeTrains.AsSpan().SequenceEqual(beforeEdit["route/mapfile.trc"]), "Native route train was not saved.");
                Check(step, new { folder, trainSha = Hash(Path.Combine(native, "route/mapfile.trc")) });
                Call(window, "RequestCloseSurveyor90");
                Until("Normal Northbay Surveyor exit after Save", () => State() == "MainMenu");
                Click("main-routes");
                Until("Northbay in Routes browser after Save", () => State() == "Routes" && Control("route-northbay-county-ts10") is not null);
                Click("route-northbay-county-ts10");
                Click("browser-edit");
                Until("Northbay route-only Save opens a fresh Surveyor scene", () => State() == "Surveyor" &&
                    Get(window, "_surveyorEditor90") is SurveyorEditorSession reopened && !ReferenceEquals(reopened, editor));
                var cold = (SurveyorEditorSession)Get(window, "_surveyorEditor90")!;
                var reopenedBundle = cold.SnapshotBundle();
                Require(cold.NativeTrains93.Single().Key == placed && reopenedBundle.RouteLayers.Layers.Single().NameBytes.AsSpan()
                    .SequenceEqual(System.Text.Encoding.UTF8.GetBytes("Northbay review\0")) &&
                    reopenedBundle.OriginalFile("route/mapfile.trc").AsSpan().SequenceEqual(routeTrains) &&
                    !reopenedBundle.EncodeFiles().ContainsKey("session/profile.dat"),
                    "The replacement editor lost the native route train or original map-only state.");
                Check("Northbay cold-reopens the native train, edited layer, and absent session", new { placed });
                if (Environment.GetEnvironmentVariable("B98_NORTHBAY_EDITOR_F2") == "1")
                    CheckRouteF2();
            }

            void CheckRouteF2()
            {
                step = "Northbay opens its saved map-only route in Driver";
                Click("editor-host:sv93-driver");
                Until(step, () => State() is "Driver" or "Paused" ||
                    State() == "Surveyor" && Get(window, "_svDriverPending96") is false);
                Require(State() is "Driver" or "Paused", Message());
                var (savedWorld, savedScene, _, _) = Owners();
                int vehicles = savedWorld.Trains.Sum(train => train.Vehicles.Count);
                Require(savedScene.Assets.MapId == Map && vehicles == 1,
                    "F2 did not preserve the native train in the route-only Northbay scene.");
                Check(step, new { savedScene.Assets.MapId, vehicles });
                if (Environment.GetEnvironmentVariable("B98_NORTHBAY_F2_SAVE_RESUME") == "1")
                {
                    step = "Save the edited Northbay Driver state";
                    string savePath = (string)Get(window, "ShellSavePath")!;
                    Require(Path.GetFileName(savePath) == "route-playtest-quick.json" &&
                        Call(window, "SaveShellSession") is true, Message());
                    var snapshot = SnapshotStore.Load(savePath, out string saveError);
                    Require(snapshot is { RoutePlaytest98: not null, UserSession93: null } &&
                        snapshot.RoutePlaytest98.Equals(Get(savedScene.Assets, "RoutePlaytest98")), saveError);
                    Check(step, new { file = Path.GetFileName(savePath) });
                    Call(window, "ReturnToMenu");
                    Until("Return to Main Menu", () => State() == "MainMenu" && Control("main-saved") is not null);
                    Click("main-saved");
                    Until("Edited map save in Saved Sessions", () => Control("saved-row-0") is not null);
                    Click("saved-row-0");
                    Click("saved-resume");
                    Until("The edited map saved world resumes", () => State() == "Paused" &&
                        Get(window, "_lastShellRestoreSucceeded83") is true);
                    var (resumed, resumedScene, native, _) = Owners();
                    Require(Get(window, "_lastShellRestoreSucceeded83") is true && native.Origin == NativeNormalSessionOrigin.Restored &&
                        !ReferenceEquals(resumed, savedWorld) && resumed.Trains.Sum(train => train.Vehicles.Count) == vehicles &&
                        snapshot!.RoutePlaytest98!.Equals(Get(resumedScene.Assets, "RoutePlaytest98")), Message());
                    Check(step = "Saved Sessions cold-resumes the same edited map and train", new { vehicles });
                }
            }
        }
        catch (Exception error)
        {
            Write(false, error.ToString());
            if (window is not null)
            {
                try
                {
                    GL.ReadBuffer(ReadBufferMode.Front);
                    Call(window, "SaveScreenshot", Path.Combine(output, "northbay-driver-failure.png"));
                }
                catch (Exception captureError) { Console.Error.WriteLine("Northbay failure screenshot unavailable. " + captureError.Message); }
                finally { GL.ReadBuffer(ReadBufferMode.Back); }
            }
            throw;
        }
        finally
        {
            window?.Close();
            window?.Dispose();
        }

        void Write(bool passed, string? error) => File.WriteAllText(Path.Combine(output, "northbay-driver.json"),
            JsonSerializer.Serialize(new { passed, step, error, fixture,
                fixtureSha256 = File.Exists(map) ? Hash(map) : null,
                assemblySha256 = Hash(typeof(TrainzLabWindow).Assembly.Location), elapsedSeconds = elapsed.Elapsed.TotalSeconds, phases, checks },
                new JsonSerializerOptions { WriteIndented = true }));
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
        try
        {
            return owner.GetType().GetMethods(Members).Single(method => method.Name == name &&
                method.GetParameters().Length == args.Length).Invoke(owner, args);
        }
        catch (TargetInvocationException error) when (error.InnerException is not null)
        {
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(error.InnerException).Throw();
            throw;
        }
    }

    private static string Hash(string path)
        => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))).ToLowerInvariant();
    private static void Require(bool valid, string error)
    {
        if (!valid) throw new InvalidDataException(error);
    }
}

