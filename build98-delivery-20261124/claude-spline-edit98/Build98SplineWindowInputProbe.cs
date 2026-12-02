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
internal static class Build98SplineWindowInputProbe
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

            // ---- choose real candidates from the live graph ---------------------------------------------------
            bool Editable(uint handle)
            {
                if (Call(editor, "TrackHandleVisible96", handle) is not true) return false;
                try { Call(editor, "CheckStretchEditable96", handle); return true; } catch { return false; }
            }
            object? OpenEnd(bool rail) => Points().FirstOrDefault(point => Get(point, "Rail") is bool r && r == rail &&
                Equals(Get(point, "IncidentLinks"), 1) && Get(point, "IsCarried98") is false &&
                Ports(Id(point)) is { Count: 1 } ports && Editable(Handle(ports[0]!)));
            object? Middle(bool rail) => Points().FirstOrDefault(point => Get(point, "Rail") is bool r && r == rail &&
                Equals(Get(point, "IncidentLinks"), 2) && Get(point, "IsCarried98") is false &&
                Ports(Id(point)).Cast<object>().All(port => Editable(Handle(port))));
            Vector3 Outward(object end)
            {
                uint id = Id(end);
                var link = Links()[Handle(Ports(id)[0]!)]!;
                uint other = (uint)Get(link, "Start")! == id ? (uint)Get(link, "End")! : (uint)Get(link, "Start")!;
                var far = Point(other) is { } p ? Pos(p) : Pos(end) - Vector3.UnitX;
                var d = Pos(end) - far; d.Y = 0;
                return d.LengthSquared > 1e-4f ? d.Normalized() : Vector3.UnitX;
            }

            foreach (bool rail in new[] { true, false })
            {
                string kind = rail ? "track" : "object spline";
                step = $"{kind}: open the tab and the Add tool";
                desktop.Cancel();
                Pump(2, host: false);
                OpenTab(rail ? "M_TK" : "M_OB");
                if (rail && Convert.ToInt32(Get(desktop, "TrackMode96")) != 0) TapTool("TSPL");
                bool splineToggle = true;
                if (!rail && Get(desktop, "SplineMode96") is not true) splineToggle = TapTool("MSPL");
                if (!rail)
                    Record("object spline: the Objects tab switches to spline mode", Get(desktop, "SplineMode96") is true,
                        new { toggleControl = splineToggle, status = Status() });
                if (!rail && Get(desktop, "SplineMode96") is not true) continue;
                string initialTool = Tool();
                string addButton = EnsureTool(rail ? "TADD" : "OADD", "TrackAdd");
                var defaultStyle = Selected() as SurveyorNativeKuid?;
                var end = OpenEnd(rail);
                if (end is null) { Record($"{kind}: an editable open end exists", false, new { }); continue; }
                uint endId = Id(end);
                string endStyle = LinkKuid(Handle(Ports(endId)[0]!));
                var endKey = WireKey(endStyle);
                Record($"{kind}: Add tool starts with a selected style", Selected() is not null, new
                {
                    initialTool, addButton, tool = Tool(), selected = SelectedText(),
                    endStyle = endKey.ToString(), endStyleInPalette = palette.Contains(endKey), status = Status(),
                });

                // Get: pick the existing span's style the way a player continues a line.
                step = $"{kind}: Get the existing style";
                int revision = Revision();
                string getButton = EnsureTool(rail ? "TGET" : "OGET", "TrackSelect");
                var middle = Middle(rail);
                string got = middle is null ? "no middle point" : TapWorld(Pos(middle));
                string? middleStyle = middle is null ? null : WireKey(LinkKuid(Handle(Ports(Id(middle))[0]!))).ToString();
                Record($"{kind}: Get picks the style of an existing span", middleStyle is not null && SelectedText() == middleStyle, new
                {
                    getButton, got, middleStyle, selected = SelectedText(), tool = Get(desktop, "Tool")?.ToString(),
                    revisionChanged = Revision() != revision, log = NewLog(), restore = Restore(revision),
                });

                // Connect: click the open end, then open ground beyond it, with three style choices:
                // the style the player just picked up with Get, the end's own style, and the tool's default.
                string? initialStyle = null;
                void Connect(string label, SurveyorNativeKuid? style) => ConnectAt(label, style, end, "");
                void ConnectAt(string label, SurveyorNativeKuid? style, object end, string scope)
                {
                    uint endId = Id(end);
                    var endKey = WireKey(LinkKuid(Handle(Ports(endId)[0]!)));
                    step = $"{kind}{scope}: Add from an open end ({label})";
                    string addAgain = EnsureTool(rail ? "TADD" : "OADD", "TrackAdd");
                    if (style is { } chosen) Call(desktop, "SelectSplinePalette98", chosen, false);
                    var asset = Selected() is SurveyorNativeKuid selectedKey ? Call(editor, "SplineAsset96", selectedKey) : null;
                    var own = Call(editor, "SplineAsset96", endKey);
                    object? Describe(object? info) => info is null ? null : new
                    {
                        kuid = Get(info, "Kuid")?.ToString(), cls = Get(info, "Class"), track = Get(info, "IsTrack97f11"),
                        road = Get(info, "IsRoadSnap98"), tunnel = Get(info, "IsTunnelSnap98"),
                    };
                    bool canSnap = asset is not null && Call(editor, "CanSnapSpline98", endId, asset, false) is true;
                    int linksBefore = Links().Count;
                    int revision = Revision();
                    var target = Pos(end);
                    string first = TapWorld(target);
                    object? chainStart = Get(desktop, "_trackStart18");
                    object? draft = Get(desktop, "_splineDraft98");
                    string second = TapWorld(target + Outward(end) * 20f);
                    int incident = Ports(endId).Count;
                    Shot((rail ? "track" : "object") + scope.Replace(" ", "").Replace("[", "-").Replace("]", "") + "-connect-" + label);
                    Record($"{kind}{scope}: Add from an open end connects ({label})", incident == 2 && Links().Count > linksBefore, new
                    {
                        addAgain, end = endId, endStyle = Describe(own), selected = Describe(asset), canSnap, first,
                        chainStart = chainStart?.ToString(), draft = draft is not null, second, linksBefore, linksAfter = Links().Count,
                        incident, revisionBefore = revision, revisionAfter = Revision(), log = NewLog(), restore = Restore(revision),
                    });
                }
                var gotKey = middleStyle is null ? (SurveyorNativeKuid?)null : Selected() as SurveyorNativeKuid?;
                Connect("style from Get", null);
                Connect("end's own style", endKey);
                if (defaultStyle is { } fallback && fallback != endKey) Connect("tool default style", fallback);

                // The first open end can be a bridge deck end, where the original refuses bare rail. Also start where
                // a player continues a line: an end of the kind's own class, and (track) a bridge's carried rail end.
                string? EndClass(object point) => Call(editor, "SplineAsset96",
                    WireKey(LinkKuid(Handle(Ports(Id(point))[0]!)))) is { } info ? Get(info, "Class") as string : null;
                object? OpenEndWhere(bool carried, Func<object, bool> accept) => Points().FirstOrDefault(point =>
                    Get(point, "Rail") is bool r && r == rail && Equals(Get(point, "IncidentLinks"), 1) &&
                    Get(point, "IsCarried98") is bool c && c == carried && Ports(Id(point)) is { Count: 1 } ports &&
                    (carried || Editable(Handle(ports[0]!))) && accept(point));
                var extraEnds = rail
                    ? new[] { (" [plain rail end]", OpenEndWhere(false, point => EndClass(point) == "rail")),
                              (" [carried bridge rail end]", OpenEndWhere(true, _ => true)) }
                    : new[] { (" [object spline end]", OpenEndWhere(false, point => EndClass(point) is { } cls &&
                              cls is not ("bridge" or "road-bridge" or "rail"))) };
                foreach (var (scope, extra) in extraEnds)
                {
                    if (extra is null) { Record($"{kind}{scope}: an open end of this kind exists", false, new { }); continue; }
                    var extraKey = WireKey(LinkKuid(Handle(Ports(Id(extra))[0]!)));
                    facts[$"{kind}{scope}"] = new { end = Id(extra), style = extraKey.ToString(), cls = EndClass(extra) };
                    ConnectAt("end's own style", extraKey, extra, scope);
                    if (gotKey is { } picked && picked != extraKey) ConnectAt("style from Get", picked, extra, scope);
                    if (defaultStyle is { } other && other != extraKey && other != gotKey) ConnectAt("tool default style", other, extra, scope);
                }
                // Move: hold the mouse on a middle point and drag it sideways.
                step = $"{kind}: Move a point with a held drag";
                string moveButton = EnsureTool(rail ? "TMOV" : "OMOV", "TrackMove");
                if (middle is null) { Record($"{kind}: Move finds a middle point", false, new { }); continue; }
                var start = Pos(middle);
                revision = Revision();
                string drag = "off-screen";
                if (Aim(start) is { } from)
                {
                    DragPixel(from, from + new Vector2(70f, 0f), 10);
                    drag = $"pixel=({from.X:0},{from.Y:0}) status='{Status()}' message='{Message()}'";
                }
                var after = Point(Id(middle));
                float distance = after is null ? -1 : (Pos(after) - start).Xz.Length;
                Shot((rail ? "track" : "object") + "-move");
                Record($"{kind}: Move drags a spline point", distance > .5f, new
                {
                    moveButton, tool = Tool(), point = Id(middle), drag, distance,
                    revisionBefore = revision, revisionAfter = Revision(), log = NewLog(), restore = Restore(revision),
                    restoredDistance = Point(Id(middle)) is { } back ? (Pos(back) - start).Xz.Length : -1,
                });
            }
            Shot("surveyor");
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
