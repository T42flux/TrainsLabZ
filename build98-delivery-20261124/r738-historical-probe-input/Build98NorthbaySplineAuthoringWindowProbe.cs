using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using System.Text.Json;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using OpenTK.Windowing.Common;
using OpenTK.Windowing.Desktop;
using OpenTK.Windowing.GraphicsLibraryFramework;
using TrainzLab.Engine;
using TrainzLab.Engine.Surveyor.EditorIntegration;
using TrainzLab.Engine.Surveyor.Native;
using TrainzLab.Platform;

// Claude, 2 Dec 2026: the user reports they cannot connect or edit splines on the two imported routes.
// This probe drives Surveyor the way a desktop player does: queued mouse samples go through the window's
// own pointer router (tab taps, tool buttons, world clicks and held drags), never the editor API directly.
// It records what the player would see (the status line) and what changed in the live spline graph.
internal static class Build98NorthbaySplineAuthoringWindowProbe
{
    private const BindingFlags Members = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;

    public static int Main(string[] args)
    {
        string assets = Environment.GetEnvironmentVariable("B98_SPLINE_ASSETS")!;
        string state = Environment.GetEnvironmentVariable("B98_SPLINE_STATE")!;
        string map = Environment.GetEnvironmentVariable("B98_SPLINE_MAP")!;
        string stage = Environment.GetEnvironmentVariable("BUILD93_PAYLOAD")!;
        string output = args[1];
        Directory.CreateDirectory(output);
        var facts = new Dictionary<string, object?>();
        var checks = new List<object>();
        string step = "Initialize the owned visible window";
        string? error = null;
        TrainzLabWindow? window = null;
        try
        {
            AppContext.SetData("APP_CONTEXT_BASE_DIRECTORY", stage + Path.DirectorySeparatorChar);
            _ = NativeLibrary.Load(Path.Combine(stage, "runtimes", "win-x64", "native", "glfw3.dll"));
            window = new TrainzLabWindow(new EngineOptions
            {
                AssetsDir = assets, StateDir = state, LogDir = Path.Combine(output, "logs"), ShellMode = true,
                ShellWidth = 1380, ShellHeight = 720, Vm = true, Hidden = true,
            });
            Show(window, map);
            window.Context.MakeCurrent();
            Call(window, "OnLoad");
            Call(window, "ShellFocusChanged", true, false);
            var preferences = Get(window, "_shellSettings")!;
            preferences.GetType().GetProperty("AutoPauseOnFocusLoss", Members)!.SetValue(preferences, false);
            var hostFocus = typeof(NativeWindow).GetField("_isFocused", Members)
                ?? throw new InvalidOperationException("OpenTK no longer exposes its window focus snapshot.");
            var timer = Stopwatch.StartNew();
            var frame = new FrameEventArgs(1d / 30d);
            string State() => Get(window, "_shellState")!.ToString()!;
            string Message() => (string?)Get(window, "_shellMessage") ?? "";
            void Pump(int count = 1, bool host = true)
            {
                for (int i = 0; i < count; i++)
                {
                    if (timer.Elapsed > TimeSpan.FromSeconds(600))
                        throw new TimeoutException($"{step} timed out in {State()}. {Message()}");
                    if (host) GLFW.PollEvents();
                    if (Get(window, "_shellFocus") is false) Call(window, "ShellFocusChanged", true, false);
                    // Per-window queued input stands in for focused input without taking the user's foreground.
                    hostFocus.SetValue(window, true);
                    Call(window, "OnUpdateFrame", frame);
                    Call(window, "OnRenderFrame", frame);
                    if (State() == "Error") throw new InvalidDataException($"{step} failed. {Message()}");
                    if (State() == "Loading") System.Threading.Thread.Sleep(1);
                }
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
                if (Control(id) is not { } item || !Equals(Get(item, "Enabled"), true))
                    throw new InvalidDataException($"Missing enabled control {id}. {Message()}");
                Call(window, "ShellSyntheticClick", id);
            }
            void Record(string name, bool passed, object detail)
            {
                checks.Add(new { name, passed, detail });
                Console.WriteLine((passed ? "PASS " : "FAIL ") + name + " " + JsonSerializer.Serialize(detail));
            }

            Until("Main Menu opens", () => State() == "MainMenu" && Control("main-routes") is not null);

            if (Environment.GetEnvironmentVariable("B98_SPLINE_RESUME_PROOF") is { } writer)
            {
                using var prior = JsonDocument.Parse(File.ReadAllBytes(writer));
                var expected = prior.RootElement.GetProperty("facts").GetProperty("placed")
                    .EnumerateObject().ToDictionary(row => row.Name, row => row.Value.GetUInt32());
                Click("main-saved");
                Until("Saved northbay bridge edit in the ordinary browser", () => Control("saved-row-0") is not null);
                Click("saved-row-0");
                Click("saved-resume");
                Until("Cold Resume reopens Driver with the saved native splines", () => (State() is "Driver" or "Paused") &&
                    Get(window, "_lastShellRestoreSucceeded83") is true);
                Pump(4);
                var scene = Get(window, "_scene")!;
                var route = Get(Get(scene, "Assets")!, "AuthoredRoute")!;
                var links = (IDictionary)Get(route, "Links")!;
                bool unchanged = expected.All(pair => links.Contains(pair.Value) &&
                    Equals(Get(links[pair.Value]!, "Kuid"), pair.Key));
                Record($"Cold Driver Resume mounts all {expected.Count} saved native wire keys and handles", unchanged,
                    new { current = links.Count, expected });
                if (!unchanged) throw new InvalidDataException("The cold Driver scene has a different native graph.");
            }
            else
            {
            Click("main-routes");
            Until("The route is listed in Routes", () => State() == "Routes" && Control("route-" + map) is not null);
            Click("route-" + map);
            step = "Click the ordinary Edit Route control";
            Click("browser-edit");
            Until("Edit Route opens Surveyor", () => State() == "Surveyor");
            Pump(20);

            var editor = (SurveyorEditorSession)Get(window, "_surveyorEditor90")!;
            var desktop = (SurveyorEditorDesktop)Get(window, "_surveyorDesktop90")!;
            var router = Get(window, "_pointerRouter")!;
            var queue = (QueuedPointerInput)Get(router, "PlatformInput")!;
            Set(router, "FixtureMode", false);
            try { Set(router, "PollDesktopMouse", false); } catch { }
            float Scale() => Convert.ToSingle(Get(Get(window, "_ui")!, "Scale")!);
            string Status() => (string?)Get(desktop, "Status") ?? "";
            int Revision() => Convert.ToInt32(Get(editor, "Revision"));
            object? Selected() => Get(desktop, "_trackAsset18");
            string? SelectedText() => Selected()?.ToString();
            IDictionary Links() => (IDictionary)Get(Get(editor, "CurrentSource20")!, "Links")!;
            var routeTrack = Get(editor, "_routeTrack18")!;
            IList Ports(uint point) => (IList)Call(routeTrack, "PointPorts20", point)!;
            uint Handle(object port) => (uint)port.GetType().GetField("Item2")!.GetValue(port)!;
            object[] Points() => ((IEnumerable)Call(editor, "CaptureSplineControls93")!).Cast<object>().ToArray();
            uint Id(object point) => (uint)Get(point, "Id")!;
            Vector3 Pos(object point) => new((float)(double)Get(point, "X")!, (float)Get(point, "RingHeight98")!, (float)(double)Get(point, "Z")!);
            object? Point(uint id) => Points().FirstOrDefault(p => Id(p) == id);
            static SurveyorNativeKuid WireKey(string wire)
            {
                var words = wire.Split(':');
                return new SurveyorNativeKuid(uint.Parse(words[1], CultureInfo.InvariantCulture),
                    unchecked((uint)int.Parse(words[0], CultureInfo.InvariantCulture)));
            }
            string LinkKuid(uint handle) => Get(Links()[handle]!, "Kuid")!.ToString()!;
            int logStart = DebugLog.Snapshot().Length;
            string[] NewLog()
            {
                var all = DebugLog.Snapshot();
                var rows = all.Skip(logStart).Where(entry => (int)entry.Severity >= 1 || entry.Source.Contains("surveyor", StringComparison.OrdinalIgnoreCase))
                    .Select(entry => entry.Source + ": " + entry.Message.Split('\n')[0]).ToArray();
                logStart = all.Length;
                return rows;
            }

            // ---- route styles and the palette, compared in the same key form ------------------------------------
            var palette = ((IEnumerable<SurveyorNativeKuid>)Get(editor, "TrackPalette18")!).ToHashSet();
            var routeStyles = Links().Values.Cast<object>().Select(link => Get(link, "Kuid")!.ToString()!).Distinct()
                .Select(WireKey).ToArray();
            facts["entry"] = new
            {
                selectedTrack = SelectedText(),
                palette = palette.Count,
                routeStyles = routeStyles.Length,
                routeStylesInPalette = routeStyles.Count(palette.Contains),
                routeStylesMissing = routeStyles.Where(key => !palette.Contains(key)).Select(key => key.ToString()).Take(40).ToArray(),
                activeLayer = Get(desktop, "ActiveLayer"),
                status = Status(), message = Message(),
            };
            Console.WriteLine("entry " + JsonSerializer.Serialize(facts["entry"]));

            // ---- queued player input -------------------------------------------------------------------------
            int contact = 100;
            double clock = 0;
            void Sample(PlatformPointerPhase phase, Vector2 pixel) => queue.Enqueue(new PlatformPointerSample(phase,
                pixel.X, pixel.Y, contact, PlatformPointerKind.Mouse, PlatformPointerButton.Primary,
                phase == PlatformPointerPhase.Up ? 0f : 1f, clock += .033));
            void TapPixel(Vector2 pixel)
            {
                Pump(1, host: false);
                contact++;
                Sample(PlatformPointerPhase.Down, pixel);
                Pump(2, host: false);
                Sample(PlatformPointerPhase.Up, pixel);
                Pump(4, host: false);
            }
            void DragPixel(Vector2 from, Vector2 to, int steps)
            {
                Pump(1, host: false);
                contact++;
                Sample(PlatformPointerPhase.Down, from);
                Pump(2, host: false);
                for (int i = 1; i <= steps; i++)
                {
                    Sample(PlatformPointerPhase.Move, Vector2.Lerp(from, to, i / (float)steps));
                    Pump(1, host: false);
                }
                Pump(2, host: false);
                Sample(PlatformPointerPhase.Up, to);
                Pump(4, host: false);
            }
            object[] EditorControls()
            {
                Call(window, "LayoutShellControls");
                return ((IEnumerable)Get(desktop, "_controls")!).Cast<object>().ToArray();
            }
            Vector2 Centre(object control) => new((float)Get(control, "X")! + (float)Get(control, "Width")! / 2,
                (float)Get(control, "Y")! + (float)Get(control, "Height")! / 2);
            object? EditorControl(string prefix) => EditorControls().FirstOrDefault(row => ((string)Get(row, "Id")!).StartsWith(prefix, StringComparison.Ordinal));
            string Group() => (string?)Get(Get(desktop, "ActiveGroup93") ?? new object(), "Com") ?? "";
            void OpenTab(string group)
            {
                if (Group() == group) return;
                var control = EditorControl("sv93-tab:" + group) ?? throw new InvalidOperationException("No Surveyor tab " + group);
                TapPixel(Centre(control) * Scale());
                for (int i = 0; i < 90 && Get(desktop, "DrawerSettled98") is not true; i++) Pump(1, host: false);
                if (Group() != group) throw new InvalidOperationException("Surveyor tab did not take the click: " + group);
            }
            bool TapTool(string com)
            {
                var control = EditorControl("sv93:" + com + ":");
                if (control is null) return false;
                TapPixel(Centre(control) * Scale());
                return true;
            }
            string Tool() => Get(desktop, "Tool")?.ToString() ?? "";
            // A tool button toggles: tap it only when that tool is not already the active one.
            string EnsureTool(string com, string tool)
            {
                if (Tool() == tool && Get(desktop, "_tool96") is null) return "already";
                if (!TapTool(com)) return "no-button";
                return Tool() == tool ? "tapped" : "tapped-but-" + Tool();
            }
            Vector3 above = new(0f, 42f, 16f);
            Vector2? Aim(Vector3 target)
            {
                Call(window, "TeleportCamera", target, above);
                Pump(4, host: false);
                return (Vector2?)Call(window, "ProjectSurveyorUi96", target) is { } ui ? ui * Scale() : null;
            }
            string TapWorld(Vector3 target)
            {
                if (Aim(target) is not { } pixel) return "off-screen";
                TapPixel(pixel);
                return $"pixel=({pixel.X:0},{pixel.Y:0}) status='{Status()}' message='{Message()}'";
            }
            void Shot(string name)
            {
                Pump(2, host: false);
                Screenshot(window, Path.Combine(output, name + ".png"));
            }
            string Restore(int revision)
            {
                desktop.Cancel();
                if (Revision() == revision) return "unchanged";
                try { desktop.Undo(); Pump(1, host: false); return "undone"; }
                catch (Exception failure) { return "undo refused: " + failure.Message; }
            }


            bool baseline = Environment.GetEnvironmentVariable("B98_SPLINE_BASELINE") == "1";
            void Need(string label, bool passed, object detail)
            {
                Record(label, passed, detail);
                if (!passed) throw new InvalidDataException(label + ": " + JsonSerializer.Serialize(detail));
            }
            Need("All 47 actual native wire keys in the loaded palette", routeStyles.Length == 47 &&
                routeStyles.Count(palette.Contains) == (baseline ? 35 : 47), facts["entry"]!);
            if (Environment.GetEnvironmentVariable("B98_SPLINE_LEGACY_TRC_SHA256") is { } legacyTrain)
            {
                var bundle = editor.SnapshotBundle();
                var files = bundle.EncodeFiles();
                string track = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(files["route/mapfile.trk"])).ToLowerInvariant();
                string train = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(files["route/mapfile.trc"])).ToLowerInvariant();
                Need("Routes opens the exact pre-palette native save", train == legacyTrain &&
                    track == Environment.GetEnvironmentVariable("B98_SPLINE_LEGACY_TRK_SHA256") &&
                    editor.NativeTrains93.Sum(row => row.Vehicles.Count) == 1 && !files.ContainsKey("session/profile.dat"),
                    new { track, train, trains = editor.NativeTrains93.Count });
                Click("editor-host:sv93-driver");
                Until("F2 from the existing pre-palette save", () => State() is "Driver" or "Paused");
                Pump(4);
                var driverScene = Get(window, "_scene")!;
                var routeIdentity = Get(Get(driverScene, "Assets")!, "RoutePlaytest98");
                Need("Pre-palette route save reaches edited Driver", routeIdentity is not null, new { state = State() });
            }
            else if (!baseline)
            {
                var expected = new (string Wire, string? Lane, uint Flags)[] {
                    ("47439:33004", "43955:38000", 8), ("47439:33005", "43955:38000", 8),
                    ("60238:38044", "-1:100456", 0), ("60238:38169", null, 0),
                    ("63290:37002", "63290:37003", 0), ("63290:38004", "63290:38003", 0),
                    ("63290:38022", "63290:38023", 0), ("86661:38012", "35412:38066", 0),
                    ("86661:38201", "63290:38036", 0), ("86661:38202", "63290:38036", 0),
                };
                bool remaining = Environment.GetEnvironmentVariable("B98_SPLINE_REMAINING") == "1";
                var desired = remaining
                    ? new[]{"63290:37002", "60238:38044", "63290:38004", "86661:38012", "86661:38201"}
                    : new[]{"86661:38202", "63290:38022", "47439:33004", "47439:33005",
                        "60238:38169", "63290:38023", "33632005:38367"};
                var getStyles = remaining
                    ? new[]{"63290:37002", "60238:38044"}
                    : new[]{"86661:38202", "63290:38022", "33632005:38367"};
                foreach (var row in expected)
                {
                    var plan = Call(editor, "BridgeAuthoringPlan97f11", WireKey(row.Wire));
                    var offsets = plan is null ? null : (float[])Get(plan, "Offsets")!;
                    Need("Exact authored construction " + row.Wire, plan is not null &&
                        (uint)Get(plan, "Flags")! == row.Flags && offsets!.Length == (row.Lane is null ? 0 : 1) &&
                        (row.Lane is null || (SurveyorNativeKuid)Get(plan, "Carried")! == WireKey(row.Lane)),
                        new { row.Wire, row.Lane, row.Flags, offsets, directions = plan is null ? null : Get(plan, "LaneDirections98") });
                }
                var packet = Get(editor, "CurrentSource20")!;
                var realSource = Get(packet, "Source")!;
                var nativeParents = (IDictionary)Get(realSource, "CompositeParents")!;
                var before = Links().Keys.Cast<uint>().ToHashSet();
                var points = Points().Select(Pos).ToArray();
                var scene = Get(window, "_scene")!;
                var terrain = Get(Get(scene, "Assets")!, "Terrain")!;
                float? Height(float x, float z) => (float?)Call(terrain, "SampleSurfaceHeight", x, z);
                var anchor = points[points.Length / 2];
                var clearSpots = new List<Vector3>();
                for (int dz = -240; dz <= 240 && clearSpots.Count < desired.Length; dz += 60)
                    for (int dx = -240; dx <= 240 && clearSpots.Count < desired.Length; dx += 60)
                    {
                        float x = anchor.X + dx, z = anchor.Z + dz;
                        if (points.Any(p => (p.Xz - new Vector2(x, z)).LengthSquared < 56f * 56f) ||
                            Height(x, z) is not float y || Height(x + 25, z) is not float y2 || MathF.Abs(y - y2) > 3f)
                            continue;
                        clearSpots.Add(new Vector3(x, y, z));
                    }
                Need("Open ground in the actual route for isolated additions", clearSpots.Count == desired.Length,
                    new { anchors = clearSpots.Select(p => p.ToString()).ToArray() });
                bool SelectTab(SurveyorNativeKuid key)
                {
                    bool track = Call(editor, "SplineAssetIsTrack98", key) is true;
                    desktop.Cancel();
                    Call(desktop, "ClearTrackDraft90");
                    OpenTab(track ? "M_TK" : "M_OB");
                    if (track && Convert.ToInt32(Get(desktop, "TrackMode96")) != 0) TapTool("TSPL");
                    if (!track && Get(desktop, "SplineMode96") is not true) TapTool("MSPL");
                    return track;
                }
                foreach (string wire in getStyles)
                {
                    step = "Get exact native style " + wire;
                    var key = WireKey(wire);
                    bool track = SelectTab(key);
                    EnsureTool(track ? "TGET" : "OGET", "TrackSelect");
                    bool matched = false;
                    string tap = "";
                    foreach (uint handle in before.Where(h => !nativeParents.Contains(h) && LinkKuid(h) == wire).Take(5))
                    {
                        object link = Links()[handle]!;
                        var a = Point((uint)Get(link, "Start")!);
                        var b = Point((uint)Get(link, "End")!);
                        if (a is null || b is null) continue;
                        // Click the actual placement in this running Surveyor, trying the endpoint if the straight
                        // chord's centre diverges from the authored curved stretch.
                        tap = TapWorld((Pos(a) + Pos(b)) * .5f);
                        if (!Equals(Selected(), key)) tap = TapWorld(Pos(a));
                        if (Equals(Selected(), key)) { matched = true; break; }
                    }
                    Need("Queued Get selects " + wire, matched, new { selected = SelectedText(), tap, log = NewLog() });
                }
                var placed = new Dictionary<string, uint>();
                for (int i = 0; i < desired.Length; ++i)
                {
                    var wire = desired[i];
                    step = "Place the native spline " + wire;
                    var key = WireKey(wire);
                    bool track = SelectTab(key);
                    EnsureTool(track ? "TADD" : "OADD", "TrackAdd");
                    var widget = track ? "TRKS" : "OBJS";
                    if (wire is "63290:37002" or "60238:38044")
                        Need("Carried road uses the Objects spline list " + wire, !track, new { widget });
                    Need("Original palette list selects " + wire,
                        Call(desktop, "Preselect97f5", widget, key.ToString()) is true && Equals(Selected(), key),
                        new { widget, selected = SelectedText() });
                    var oldKeys = Links().Keys.Cast<uint>().ToHashSet();
                    int revision = Revision();
                    var spot = clearSpots[i];
                    string first = TapWorld(spot);
                    var afterFirst = Links().Keys.Cast<uint>().Where(h => !oldKeys.Contains(h)).ToArray();
                    float x = spot.X + 25;
                    var target = new Vector3(x, Height(x, spot.Z)!.Value, spot.Z);
                    if (Aim(target) is not { } endpoint) throw new InvalidDataException("Spline endpoint leaves the screen.");
                    var lodDraft = Get(window, "_placementGeometry98") is { } draft
                        ? ((IEnumerable?)Get(draft, "ExternalLod"))?.Cast<object>().Count() ?? 0 : 0;
                    TapPixel(endpoint);
                    desktop.Cancel();
                    Call(desktop, "ClearTrackDraft90");
                    Pump(2, host: false);
                    var additions = Links().Keys.Cast<uint>().Where(h => !oldKeys.Contains(h) && LinkKuid(h) == wire).ToArray();
                    Need("Queued Add publishes " + wire, Revision() > revision && additions.Length == 1,
                        new { first, endpoint = endpoint.ToString(), afterFirst, additions, lodDraft, status = Status(),
                            message = Message(), log = NewLog() });
                    if (wire is "63290:38022" or "63290:38023" or "33632005:38367")
                        Need("Seasonal LOD emits exact held draft modules " + wire, lodDraft > 0, new { lodDraft });
                    var added = Links()[additions[0]]!;
                    var childValues = ((IEnumerable)Get(added, "Children")!).Cast<object>().ToArray();
                    var expectedLane = expected.SingleOrDefault(row => row.Wire == wire).Lane;
                    Need("Published native lane ownership " + wire, childValues.Length == (expectedLane is null ? 0 : 1) &&
                        (expectedLane is null || LinkKuid((uint)Get(childValues[0], "Link")!) == expectedLane),
                        new { id = additions[0], kind = Get(added, "Kind"), children = childValues.Select(child =>
                            LinkKuid((uint)Get(child, "Link")!)).ToArray() });
                    placed.Add(wire, additions[0]);
                }
                facts["placed"] = placed;
                Shot("new-northbay-spline");
                step = "Save via the ordinary Surveyor menu";
                Click("editor-host:sv93-menu");
                Click("editor-host:sv93-menu:save");
                Until("Surveyor Save finishes", () => State() == "Surveyor" &&
                    Directory.EnumerateFiles(state, "mapfile.trk", SearchOption.AllDirectories).Any());
                RequireSaved();
                if (Environment.GetEnvironmentVariable("B98_SPLINE_SAVE_ONLY") != "1")
                {
                    step = "F2 via the ordinary Surveyor toolbar";
                    Click("editor-host:sv93-driver");
                    Until("Surveyor F2 publishes Driver for the new native splines", () => State() is "Driver" or "Paused");
                    Pump(4);
                    var drivingScene = Get(window, "_scene")!;
                    var trackAfter = Get(Get(drivingScene, "Assets")!, "AuthoredRoute")!;
                    var effective = (IDictionary)Get(trackAfter, "Links")!;
                    Need("Driver mounts all saved bridge and rail handles", placed.All(pair => effective.Contains(pair.Value) &&
                        Equals(Get(effective[pair.Value]!, "Kuid"), pair.Key)), new { effective = effective.Count, placed });
                    step = "Save the edited Driver world";
                    var driverSave = (string)Get(window, "ShellSavePath")!;
                    Need("Driver Save Game retains the route editor locator", Call(window, "SaveShellSession") is true &&
                        File.Exists(driverSave), new { driverSave });
                }
                void RequireSaved()
                {
                    var tracks = Directory.EnumerateFiles(state, "mapfile.trk", SearchOption.AllDirectories).ToArray();
                    Need("Save writes complete TRK in the private state", tracks.Length > 0, tracks);
                }
            }
            }

        }
        catch (Exception failure)
        {
            error = (failure is TargetInvocationException { InnerException: { } inner } ? inner : failure).ToString();
            Console.Error.WriteLine(error);
        }
        File.WriteAllBytes(Path.Combine(output, "result.json"), JsonSerializer.SerializeToUtf8Bytes(new
        {
            map, step, assets, assembly = typeof(TrainzLabWindow).Assembly.Location, facts, checks, error,
        }, new JsonSerializerOptions { WriteIndented = true }));
        try { window?.Close(); } catch { }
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

    private static void Show(TrainzLabWindow window, string map)
    {
        window.Title += " - spline input check " + map + " " + Environment.ProcessId;
        nint handle = FindWindowW(null, window.Title);
        if (handle == 0) throw new InvalidOperationException("Cannot find the owned test window.");
        if (!SystemParametersInfoW(48, 0, out var work, 0)) throw new InvalidOperationException("Cannot read the work area.");
        int width = (work.Right - work.Left) / 2 - 24;
        int left = Environment.GetEnvironmentVariable("B98_FUNCTIONAL_WINDOW_SLOT") == "left"
            ? work.Left + 12 : work.Right - width - 12;
        // 0x10 = SWP_NOACTIVATE: leave keyboard focus with the user.
        SetWindowPos(handle, 0, left, work.Top + 36, width, Math.Min(740, work.Bottom - work.Top - 80), 0x40 | 0x10 | 0x04);
    }
    private static void Screenshot(TrainzLabWindow window, string path)
    {
        GL.ReadBuffer(ReadBufferMode.Front);
        try { Call(window, "SaveScreenshot", path); }
        finally { GL.ReadBuffer(ReadBufferMode.Back); }
    }
    private static object? Get(object owner, string name)
    {
        for (var type = owner.GetType(); type is not null; type = type.BaseType)
        {
            if (type.GetField(name, Members | BindingFlags.DeclaredOnly) is { } field) return field.GetValue(owner);
            if (type.GetProperty(name, Members | BindingFlags.DeclaredOnly) is { } property) return property.GetValue(owner);
        }
        return null;
    }
    private static void Set(object owner, string name, object? value)
    {
        for (var type = owner.GetType(); type is not null; type = type.BaseType)
        {
            if (type.GetField(name, Members | BindingFlags.DeclaredOnly) is { } field) { field.SetValue(owner, value); return; }
            if (type.GetProperty(name, Members | BindingFlags.DeclaredOnly) is { CanWrite: true } property) { property.SetValue(owner, value); return; }
        }
        throw new MissingMemberException(owner.GetType().Name, name);
    }
    private static object? Call(object owner, string name, params object?[] args)
    {
        var method = owner.GetType().GetMethods(Members).Where(candidate => candidate.Name == name &&
            candidate.GetParameters().Length >= args.Length &&
            candidate.GetParameters().Skip(args.Length).All(parameter => parameter.HasDefaultValue)).OrderBy(m => m.GetParameters().Length).First();
        var full = args.Concat(method.GetParameters().Skip(args.Length).Select(parameter => parameter.DefaultValue)).ToArray();
        try { return method.Invoke(owner, full); }
        catch (TargetInvocationException failure) when (failure.InnerException is not null)
        {
            ExceptionDispatchInfo.Capture(failure.InnerException).Throw();
            throw;
        }
    }
}
