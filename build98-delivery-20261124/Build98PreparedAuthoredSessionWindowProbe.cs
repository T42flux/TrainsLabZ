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
using OpenTK.Windowing.Common;
using OpenTK.Windowing.GraphicsLibraryFramework;
using TrainzLab.Assets;
using TrainzLab.Engine;
using TrainzLab.Engine.Surveyor.EditorIntegration;
using TrainzLab.Engine.Surveyor.TrainAuthoring;

internal static class Build98PreparedAuthoredSessionWindowProbe
{
    private const string Map = "miniature-import-yard";
    private const string Route = "971234:200001:0";
    private const string Profile = "971234:200002:0";
    private const string Session = "971234-200002";
    private const string Edited = "Yard Inspection at 15:00";
    private const string Description = "The imported native inspection with a local session-note edit.";
    private const string AuthoredDiesel = "8123456:193175:2";
    private const BindingFlags Members = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
    private sealed record DriverEvidence(int Process, string Package, string Assembly, string Dat, string Path, string Digest);

    public static int Main(string[] args)
    {
        string stage = Required("BUILD93_PAYLOAD");
        string stock = Required("B98_AUTHORED_MINIATURE_STOCK");
        string root = Required("B98_AUTHORED_MINIATURE_SOURCE");
        string phase = Required("B98_AUTHORED_MINIATURE_PHASE");
        string state = Path.Combine(root, "authored-state");
        string output = args[1];
        string evidence = Path.Combine(state, "authored-driver-evidence.json");
        string assembly = Hash(typeof(AssetLoader).Assembly.Location);
        using var source = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(root, "authored-source.json")));
        string dat = source.RootElement.GetProperty("datSha256").GetString()!;
        string package = source.RootElement.GetProperty("packaged").GetProperty("hash").GetString()!;
        bool powered = source.RootElement.TryGetProperty("vehicleKuid", out var vehicleKey) &&
            vehicleKey.GetString() == AuthoredDiesel;
        bool authoredCrew = source.RootElement.TryGetProperty("authoredDriverSetup", out var setupKuid) &&
            setupKuid.GetString() == "-16:2025:0";
        var checks = new List<object>();
        string step = "Resolve the prepared scene through ordinary game startup";
        string? error = null;
        string? assets = null;
        TrainzLabWindow? window = null;
        try
        {
            Require(phase is "edit" or "resume" or "direct" or "author-vehicle", "Choose edit, direct, resume or author-vehicle.");
            assets = PreparedRuntimeScenes98.Resolve(stock, state);
            Require(assets != stock && File.ReadAllText(Path.Combine(assets, "maps", Map, "prepared-runtime-origin98.json")) == package,
                "The normal startup resolver did not mount this exact prepared fixture.");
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
            var frame = new FrameEventArgs(1d / 30d);
            var timer = Stopwatch.StartNew();
            string State() => Get(window, "_shellState")!.ToString()!;
            string Message() => (string?)Get(window, "_shellMessage") ?? "";
            void Pump()
            {
                if (timer.Elapsed > TimeSpan.FromSeconds(100))
                    throw new TimeoutException($"{step} timed out in {State()}. {Message()}");
                GLFW.PollEvents();
                if (Get(window, "_shellFocus") is false) Call(window, "ShellFocusChanged", true, false);
                Call(window, "OnUpdateFrame", frame);
                Call(window, "OnRenderFrame", frame);
                if (State() == "Error" || Message().Contains("refused", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException($"{step}: {Message()}");
                if (State() == "Loading") System.Threading.Thread.Sleep(1);
            }
            void Until(string name, Func<bool> ready)
            {
                step = name;
                timer.Restart();
                while (!ready()) Pump();
            }
            object? Control(string id)
            {
                Call(window, "LayoutShellControls");
                return ((IEnumerable)Get(window, "_shellControls")!).Cast<object>().SingleOrDefault(item => Equals(Get(item, "Id"), id));
            }
            void Click(string id)
            {
                Require(Control(id) is { } item && Get(item, "Enabled") is true, $"Missing enabled control {id}. {Message()}");
                Call(window, "ShellSyntheticClick", id);
            }
            void Pass(string label, object facts)
            {
                checks.Add(new { name = label, facts });
                Console.WriteLine("PASS " + label);
            }
            JsonElement ClockRule()
            {
                var host = (GslHost)Get(window, "_gslHost")!;
                using var runtime = JsonDocument.Parse(host.CaptureCompiledSessionRuntime83());
                var rule = runtime.RootElement.GetProperty("rules").EnumerateArray()
                    .Single(item => item.GetProperty("className").GetString() == "TimeRateRule");
                Require(host.CurrentSession is { LifecycleStarted: true, Success: true } profile &&
                    profile.RuleCount == (authoredCrew ? 2 : 1) &&
                    profile.Kuid == Profile && profile.SourceSha256 == dat &&
                    rule.GetProperty("className").GetString() == "TimeRateRule" &&
                    (rule.GetProperty("complete").GetBoolean() || rule.GetProperty("active").GetBoolean()),
                    "The matching Time Rate rule did not enter its normal active or completed lifecycle.");
                return rule.Clone();
            }

            Until("Main Menu opens", () => State() == "MainMenu" && Control("main-routes") is not null);
            if (phase == "resume")
            {
                var previous = JsonSerializer.Deserialize<DriverEvidence>(File.ReadAllBytes(evidence))!;
                string writerAssembly = Environment.GetEnvironmentVariable("B98_AUTHORED_MINIATURE_WRITER_ASSEMBLY") ?? assembly;
                Require(previous.Process != Environment.ProcessId && previous.Package == package && previous.Assembly == writerAssembly &&
                    previous.Dat == dat && previous.Digest == Hash(previous.Path), "Cold resume needs the exact saved Driver bytes and a new process.");
                Click("main-saved");
                Until("Saved Sessions shows the edited authored checkpoint", () => Control("saved-row-0") is not null);
                Click("saved-row-0");
                Click("saved-resume");
                Until("Cold Resume opens the authored Driver checkpoint", () => State() == "Paused" &&
                    Get(window, "_lastShellRestoreSucceeded83") is true);
                var scene = (Scene)Get(window, "_scene")!;
                Require(scene.Assets.AuthoredSession is { Id: Session, Kuid: Profile } accepted && accepted.SourceSha256 == dat &&
                    Hash(previous.Path) == previous.Digest, "Cold Resume reconstructed a different source profile.");
                Pass(step, new { previous.Process, reader = Environment.ProcessId, previous.Digest, writerAssembly,
                    readerAssembly = assembly, acceptedProfile = scene.Assets.AuthoredSession.Kuid });
                if (powered)
                {
                    step = "Cold Resume preserves the driven native vehicle and active rule checkpoint";
                    var document = SnapshotStore.Load(previous.Path, out string savedError) ??
                        throw new InvalidDataException(savedError);
                    var savedLead = document.Native!.Vehicles.Single();
                    var liveTrain = ((TrainSim)Get(window, "_sim")!).Trains.Single();
                    var liveLead = liveTrain.Vehicles.Single();
                    var coordinate = liveLead.SourceGeometry!.Coordinate;
                    double hours = (double)Get(Get(window, "_environment")!, "TimeOfDayHours")!;
                    Require(liveLead.Spec is { Powered: true, Traincar: "8123456:193175" } &&
                        liveLead.SourceKey == savedLead.Id && coordinate.Edge == savedLead.Coordinate.Edge &&
                        coordinate.Flipped == savedLead.Coordinate.Flipped &&
                        BitConverter.SingleToUInt32Bits(coordinate.Distance) == BitConverter.SingleToUInt32Bits(savedLead.Coordinate.Distance) &&
                        hours.Equals(document.EnvironmentTimeHours) &&
                        (!authoredCrew || liveTrain.Driver is { } driver &&
                         document.Trains.Single().Driver?.IdentityKey == driver.IdentityKey),
                        "Cold Resume changed the saved vehicle, driver or authored clock.");
                    Pass(step, new { liveLead.SourceKey, coordinate, hours, driver = liveTrain.Driver?.Name, rule = ClockRule() });
                }
            }
            else
            {
                Click("main-routes");
                Until("Routes shows the separately installed source map", () => State() == "Routes" && Control("route-" + Map) is not null);
                Click("route-" + Map);
                Click("routes-sessions");
                Until("Sessions shows the matching authored profile", () => State() == "Sessions" && Control("session-" + Session) is not null);
                Click("session-" + Session);
                var selected = (ShellSession)Get(window, "_browserSession")!;
                Require(selected is { SourceIdentity: Profile, AuthoredProfileId: Session, Kind: "authored-profile", State: "playable" },
                    "The selected row is not the exact admitted authored session.");
                Pass(step, new { selected.SourceIdentity, selected.AuthoredProfileId, selected.Name });
                if (phase == "direct")
                {
                    Click("sessions-drive");
                }
                else
                {
                    Click("browser-edit");
                    Until("The ordinary Edit Session opens the authored native bundle", () => State() == "Surveyor");
                    Pump();
                    var editor = (SurveyorEditorSession)Get(window, "_surveyorEditor90")!;
                    var original = editor.SnapshotBundle();
                    Require(Get(window, "_surveyorDesktop90") is SurveyorEditorDesktop { SessionScope: true } &&
                        original.RouteId.ToString() == Route && original.SessionId.ToString() == Profile &&
                        Hash(original.OriginalFile("session/profile.dat")) == dat, "Edit Session used a different native source or edit scope.");
                    Pass(step, new { dat, route = original.RouteId.ToString(), profile = original.SessionId.ToString() });
                    NativeEditorTrainKey93? authoredTrain = null;
                    if (phase == "author-vehicle")
                    {
                        step = "Place the independently authored diesel on the original session layer";
                        using var handles = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(assets!, "maps", Map, "link_handles.json")));
                        int edge = handles.RootElement.GetProperty("links").EnumerateArray().Single().GetProperty("handle").GetInt32();
                        Call(editor, "RequireTrainRoute93");
                        var route = ((NativeAuthoredRouteBinding)Get(editor, "_trainRoute93")!).Route;
                        Require(route.TryLength(edge, out float length), "The yard's only original edge has no native length.");
                        var dieselStock = editor.NativeStockPalette93.Single(item => item.Vehicle.Resource.ToString() == AuthoredDiesel);
                        authoredTrain = editor.PlaceNativeStock93(dieselStock.Key, new(edge, length * .45f, true),
                            original.SessionLayers.Layers.Single().Slot);
                        Require(authoredTrain.Value.Session, "The train entered the route layer.");
                        editor.RenameNativeTrainVehicle93(authoredTrain.Value, 0, "Yard inspection diesel");
                        Pass(step, new { AuthoredDiesel, edge, length, authoredTrain.Value.Id, dieselStock.FrameSha256, dieselStock.InstalledMember });
                    }
                    Click("editor-host:sv93-session");
                    var fields = (Dictionary<string, NativeSettingsEditor>)Get(Get(window, "_svDialog96")!, "Edit")!;
                    fields["NAME"].Clear();
                    fields["NAME"].InsertText(Edited);
                    fields["DESC"].Clear();
                    fields["DESC"].InsertText(Description);
                    Click("editor-host:sv96dlg:ok");
                    Require(editor.Authoring93.Snapshot().SessionProperties == new SurveyorProperties93(Edited, Description),
                        "The normal session dialog did not commit the local properties.");
                    Click("editor-host:sv93-menu");
                    Click("editor-host:sv93-menu:save");
                    Until("Normal Save writes the authored session edit", () => Get(window, "_svLatestManualSave98") is not null &&
                        editor.ManualSaveGeneration93 > 0);
                    string envelope = (string)Get(Get(window, "_svLatestManualSave98")!, "Envelope")!;
                    var saved = SurveyorAuthoringStore93.Open(envelope);
                    string nativeDat = Path.Combine(envelope, "native", "session", "profile.dat");
                    Require(saved.SessionProperties == new SurveyorProperties93(Edited, Description) &&
                        (authoredTrain.HasValue || Hash(nativeDat) == dat) &&
                        File.ReadAllBytes(Path.Combine(envelope, "native", "route", "mapfile.trk")).SequenceEqual(original.OriginalFile("route/mapfile.trk")),
                        "Normal Save changed the source native DAT/TRK or failed to save the edited properties.");
                    if (authoredTrain is { } manager)
                    {
                        var savedTrain = new NativeTrainAuthoringBank93(File.ReadAllBytes(nativeDat), true).Read().Single();
                        var vehicle = savedTrain.Vehicles.Single();
                        Require(savedTrain.Key == manager && vehicle.Resource.ToString() == AuthoredDiesel &&
                            vehicle.Name == "Yard inspection diesel" && Hash(nativeDat) != dat,
                            "Normal Save did not preserve the new authored train's exact identity and source coordinate.");
                        File.Copy(nativeDat, Path.Combine(output, "authored-vehicle-profile.dat"));
                        Pass(step, new { envelope, nativeDatSha256 = Hash(nativeDat), savedTrain.Key, savedTrain.Sha256, vehicle });
                        return WriteResult();
                    }
                    Pass(step, new { profileDat = dat, routeTrack = Hash(original.OriginalFile("route/mapfile.trk")), envelope });
                    step = "Use the ordinary Surveyor F2 Driver action";
                    Click("editor-host:sv93-driver");
                }

                Until("Driver opens the authored profile on the independently authored track", () => State() is "Driver" or "Paused");
                var driverScene = (Scene)Get(window, "_scene")!;
                var world = (TrainSim)Get(window, "_sim")!;
                Require(driverScene.Assets.AuthoredSession is { Id: Session, Kuid: Profile } bound && bound.SourceSha256 == dat &&
                    world.NativeWorld is not null && world.Trains.Count == (powered ? 1 : 0),
                    "Driver did not retain the exact selected authored population and native world.");
                Pass(step, new { driverScene.Assets.MapId, dat, trains = world.Trains.Count, driverScene.Assets.Track.VertexCount });
                if (powered)
                {
                    var lead = world.Trains.Single().Vehicles.Single();
                    Require(lead.Spec.Traincar == "8123456:193175" && lead.Spec.Powered &&
                        lead.AuthoredSeed is not null && lead.SourceGeometry is not null,
                        "Driver used a different powered vehicle or lost its native authored seed.");
                    var environment = Get(window, "_environment")!;
                    Until("The authored Time Rate rule starts the inspection clock", () =>
                        Math.Abs((double)Get(environment, "TimeOfDayHours")! - (15 + 17d / 60)) < .02);
                    Pass(step, new { lead.Spec.Traincar, hours = Get(environment, "TimeOfDayHours"),
                        source = Get(environment, "Source"), rule = ClockRule() });
                    if (authoredCrew)
                    {
                        var train = world.Trains.Single();
                        var before = lead.SourceGeometry!.Coordinate;
                        Until("Authored Driver Setup enables normal DCC for the exact powered session member", () =>
                            train.Driver is not null && Get(window, "PlayerDrivingInputAllowed93") is true &&
                            Control("hud-dcc") is { } dcc && Get(dcc, "Enabled") is true);
                        Pass(step, new { driver = train.Driver!.Name, world.NativeDriverMode, lead.SourceKey });
                        Call(window, "SetDriverDcc", .45f);
                        Until("Ordinary DCC moves the authored diesel", () =>
                            Math.Abs(lead.SourceGeometry!.Coordinate.Distance - before.Distance) > .25f);
                        Call(window, "SetDriverDcc", 0f);
                        Pass(step, new { before, after = lead.SourceGeometry.Coordinate, lead.SourceKey });
                    }
                    else
                    {
                        Require(world.Trains.Single().Driver is null && Control("hud-dcc") is null,
                            "An unstaffed source train unexpectedly acquired a driver or DCC controls.");
                        Pass("The clock-only source correctly leaves its train unstaffed", new { lead.SourceKey });
                    }
                }
                if (Environment.GetEnvironmentVariable("B98_AUTHORED_MINIATURE_READ_CONSISTS") == "1")
                {
                    var host = (GslHost)Get(window, "_gslHost")!;
                    var properties = JsonSerializer.SerializeToElement(new { xpos = 21, ypos = 34, xsize = 311, ysize = 255 });
                    var request = new CompiledSessionEffectRequest83(Session, 0, "ConsistDataHandler",
                        "$void@ConsistDataHandler::Init()", properties, CompiledSessionEffectKind83.ConsistData);
                    var result = (CompiledSessionEffectResult83)Call(host, "ApplyCompiledSessionDomain83", request)!;
                    string expected = Hash(Path.Combine(assets!, "catalog", "quickdrive_consists.json"));
                    Require(result.Applied && host.DirectConsistController83 is
                        { SessionId: Session, X: 21, Y: 34, Width: 311, Height: 255 } controller &&
                        controller.CatalogSha256 == expected && controller.Catalog.ValueKind is JsonValueKind.Object or JsonValueKind.Array,
                        "ConsistData did not load the shared library from the published authored route's true asset root.");
                    Pass("The authored Driver domain reads the shared ConsistData library", new { digest = expected });
                }
                if (Environment.GetEnvironmentVariable("B98_AUTHORED_MINIATURE_CAPTURE_DRIVER") == "1")
                    Screenshot(window, Path.Combine(output, "authored-yard-driver.png"));
                if (phase == "edit")
                {
                    step = "Save the F2 Driver checkpoint";
                    string file = (string)Get(window, "ShellSavePath")!;
                    Require(Call(window, "SaveShellSession") is true, Message());
                    var checkpoint = SnapshotStore.Load(file, out string saveError);
                    Require(checkpoint?.Identity?.PreparedRuntimeSceneSha256 == package && checkpoint.UserSession93?.Base.NativeProfileKuid == Profile,
                        "Driver save did not carry the exact prepared scene and native user-session base. " + saveError);
                    var proof = new DriverEvidence(Environment.ProcessId, package, assembly, dat, file, Hash(file));
                    File.WriteAllText(evidence, JsonSerializer.Serialize(proof));
                    Pass(step, proof);
                }
            }
        }
        catch (Exception failure)
        {
            error = failure.ToString();
            Console.Error.WriteLine(failure);
            if (window is not null)
                try { Screenshot(window, Path.Combine(output, "authored-yard-failure.png")); }
                catch (Exception capture) { Console.Error.WriteLine(capture.Message); }
        }
        finally
        {
            if (window is not null)
            {
                Call(window, "OnUnload");
                window.Close();
                window.Dispose();
            }
        }
        return WriteResult();

        int WriteResult()
        {
            File.WriteAllText(Path.Combine(output, "result.json"), JsonSerializer.Serialize(new
            {
                passed = error is null, phase, step, assets, dat, package, assembly, checks, error,
            }, new JsonSerializerOptions { WriteIndented = true }));
            return error is null ? 0 : 1;
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WorkArea { public int Left, Top, Right, Bottom; }
    [DllImport("user32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern nint FindWindowW(string? windowClass, string title);
    [DllImport("user32.dll")]
    private static extern bool SystemParametersInfoW(uint action, uint parameter, out WorkArea rect, uint options);
    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(nint window, nint after, int x, int y, int width, int height, uint flags);

    private static void Show(TrainzLabWindow window)
    {
        window.Title += " - Authored yard check " + Environment.ProcessId;
        nint handle = FindWindowW(null, window.Title);
        Require(handle != 0 && SystemParametersInfoW(48, 0, out _, 0), "Cannot locate the owned test window.");
        Require(SystemParametersInfoW(48, 0, out var work, 0), "Cannot read the available work area.");
        int width = (work.Right - work.Left) / 2 - 24;
        int x = Environment.GetEnvironmentVariable("B98_FUNCTIONAL_WINDOW_SLOT") == "left" ? work.Left + 12 : work.Right - width - 12;
        Require(SetWindowPos(handle, 0, x, work.Top + 36, width, Math.Min(740, work.Bottom - work.Top - 80), 0x54),
            "Cannot place the independent test window.");
    }

    private static void Screenshot(TrainzLabWindow window, string path)
    {
        GL.ReadBuffer(ReadBufferMode.Front);
        try { Call(window, "SaveScreenshot", path); }
        finally { GL.ReadBuffer(ReadBufferMode.Back); }
    }

    private static object? Get(object owner, string name) => owner.GetType().GetField(name, Members)?.GetValue(owner) ??
        owner.GetType().GetProperty(name, Members)?.GetValue(owner);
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
    private static string Required(string name) => Environment.GetEnvironmentVariable(name) ??
        throw new ArgumentException("Missing probe setting " + name);
    private static string Hash(string path) => Hash(File.ReadAllBytes(path));
    private static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
    private static void Require(bool condition, string reason)
    {
        if (!condition) throw new InvalidDataException(reason);
    }
}
