using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Runtime.InteropServices;
using System.Text.Json;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using OpenTK.Windowing.Common;
using OpenTK.Windowing.GraphicsLibraryFramework;
using TrainzLab.Engine;
using TrainzLab.Engine.Surveyor.EditorIntegration;

// Claude, 2 Dec 2026: the user reported a broken station platform (end ramps part-way along the platform,
// a sunken section) in Surveyor. This probe opens Edit Route, lists the route's spline styles with their
// mesh roles, and photographs every platform-like style and every station industry from two angles.
internal static class Build98PlatformSceneProbe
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
            var timer = Stopwatch.StartNew();
            var frame = new FrameEventArgs(1d / 30d);
            string State() => Get(window, "_shellState")!.ToString()!;
            string Message() => (string?)Get(window, "_shellMessage") ?? "";
            void Pump(int count = 1)
            {
                for (int i = 0; i < count; i++)
                {
                    if (timer.Elapsed > TimeSpan.FromSeconds(600))
                        throw new TimeoutException($"{step} timed out in {State()}. {Message()}");
                    GLFW.PollEvents();
                    if (Get(window, "_shellFocus") is false) Call(window, "ShellFocusChanged", true, false);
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

            Until("Main Menu opens", () => State() == "MainMenu" && Control("main-routes") is not null);
            Click("main-routes");
            Until("The route is listed in Routes", () => State() == "Routes" && Control("route-" + map) is not null);
            Click("route-" + map);
            Click("browser-edit");
            Until("Edit Route opens Surveyor", () => State() == "Surveyor");
            Pump(20);

            var editor = (SurveyorEditorSession)Get(window, "_surveyorEditor90")!;
            var scene = (Scene)Get(window, "_scene")!;
            var splineAssets = (IDictionary)Get(scene.Assets, "SplineAssets")!;
            var links = (IDictionary)Get(Get(editor, "CurrentSource20")!, "Links")!;
            var points = ((IEnumerable)Call(editor, "CaptureSplineControls93")!).Cast<object>()
                .ToDictionary(p => (uint)Get(p, "Id")!, p => new Vector3((float)(double)Get(p, "X")!, (float)(double)Get(p, "Y")!, (float)(double)Get(p, "Z")!));
            var byStyle = links.Values.Cast<object>().GroupBy(link => Get(link, "Kuid")!.ToString()!).ToDictionary(g => g.Key, g => g.ToArray());
            var styles = byStyle.Select(group =>
            {
                var info = splineAssets.Contains(group.Key) ? splineAssets[group.Key] : null;
                var roles = info is null ? null : ((IDictionary)Get(info, "Roles")!).Keys.Cast<object>().Select(k => k.ToString()).ToArray();
                return new
                {
                    kuid = group.Key, links = group.Value.Length, name = info is null ? null : Get(info, "Username"),
                    cls = info is null ? null : Get(info, "Class"), meshes = info is null ? 0 : ((IList)Get(info, "Meshes")!).Count,
                    roles, segment = info is null ? null : Get(info, "SegmentLengthM"), sourceType = info is null ? null : Get(info, "SourceType"),
                };
            }).OrderBy(row => row.cls).ThenBy(row => row.name).ToArray();
            facts["styles"] = styles;
            foreach (var row in styles) Console.WriteLine("style " + JsonSerializer.Serialize(row));

            // Knots where "other" links meet: a joint continues one style (exactly two links, same KUID).
            var otherKuids = styles.Where(row => Equals(row.cls, "other")).Select(row => row.kuid).ToHashSet();
            var otherLinks = links.Values.Cast<object>().Where(link => otherKuids.Contains(Get(link, "Kuid")!.ToString()!)).ToArray();
            var meetings = otherLinks.SelectMany(link => new[] { ((uint)Get(link, "Start")!, link), ((uint)Get(link, "End")!, link) })
                .GroupBy(pair => pair.Item1).ToArray();
            bool Joint(IGrouping<uint, (uint, object)> at) => at.Count() == 2 &&
                at.Select(pair => Get(pair.Item2, "Kuid")!.ToString()).Distinct().Count() == 1;
            var joints = meetings.Where(Joint).ToArray();
            facts["otherLinks"] = otherLinks.Length;
            facts["otherJointKnots"] = joints.Length;
            facts["otherOpenKnots"] = meetings.Length - joints.Length;
            facts["otherJointsByStyle"] = joints.GroupBy(at => Get(at.First().Item2, "Kuid")!.ToString()!)
                .ToDictionary(group => group.Key, group => group.Count());

            var spots = new List<(string Name, Vector3 Target, Vector3 Offset)>();
            void Shot(string name, Vector3 target, Vector3 offset)
            {
                spots.Add((name, target, offset));
                Photograph(name, target, offset);
            }
            void Photograph(string name, Vector3 target, Vector3 offset)
            {
                Call(window, "TeleportCamera", target, offset);
                Pump(8);
                GL.ReadBuffer(ReadBufferMode.Front);
                try { Call(window, "SaveScreenshot", Path.Combine(output, name + ".png")); }
                finally { GL.ReadBuffer(ReadBufferMode.Back); }
            }
            var shots = new List<object>();
            int index = 0;
            foreach (var row in styles.Where(row => (row.name as string ?? "").Contains("platform", StringComparison.OrdinalIgnoreCase) ||
                (row.name as string ?? "").Contains("plat", StringComparison.OrdinalIgnoreCase)))
            {
                foreach (var link in byStyle[row.kuid].Take(3))
                {
                    uint a = (uint)Get(link, "Start")!, b = (uint)Get(link, "End")!;
                    if (!points.TryGetValue(a, out var pa) || !points.TryGetValue(b, out var pb)) continue;
                    var mid = (pa + pb) * .5f;
                    string name = $"platform-{index++:00}";
                    Shot(name + "-a", mid, new Vector3(22f, 14f, 22f));
                    Shot(name + "-b", mid, new Vector3(-30f, 40f, 4f));
                    shots.Add(new { name, style = row.kuid, styleName = row.name, start = a, end = b, mid = new[] { mid.X, mid.Y, mid.Z },
                        length = (pb - pa).Length });
                }
            }
            var industries = ((IEnumerable)Call(editor, "FindIndustryRows98", false)!).Cast<object>().Select(row =>
                (Name: (string)row.GetType().GetField("Item2")!.GetValue(row)!, World: (Vector3)row.GetType().GetField("Item3")!.GetValue(row)!)).ToArray();
            facts["industries"] = industries.Select(row => new { row.Name, x = row.World.X, y = row.World.Y, z = row.World.Z }).ToArray();
            foreach (var row in industries.Where(row => row.Name.Contains("station", StringComparison.OrdinalIgnoreCase) ||
                row.Name.Contains("depot", StringComparison.OrdinalIgnoreCase) || row.Name.Contains("passenger", StringComparison.OrdinalIgnoreCase)).Take(6))
            {
                string name = $"station-{index++:00}";
                Shot(name + "-a", row.World, new Vector3(35f, 22f, 35f));
                Shot(name + "-b", row.World, new Vector3(-45f, 30f, -10f));
                shots.Add(new { name, station = row.Name, world = new[] { row.World.X, row.World.Y, row.World.Z } });
            }
            // One joint per multi-link "other" style (platform, fence, powerline), close up from two sides.
            foreach (var group in joints.GroupBy(at => Get(at.First().Item2, "Kuid")!.ToString()!))
            {
                var at = group.First();
                if (!points.TryGetValue(at.Key, out var knot)) continue;
                string name = $"joint-{index++:00}";
                Shot(name + "-a", knot, new Vector3(9f, 6f, 9f));
                Shot(name + "-b", knot, new Vector3(-12f, 8f, 3f));
                shots.Add(new { name, joint = at.Key, style = group.Key, world = new[] { knot.X, knot.Y, knot.Z } });
            }
            facts["shots"] = shots;

            // Driver comparison: F2 from Edit Route, then the same places in free roaming view.
            step = "F2 opens Driver";
            Call(window, "StartDriverFromSurveyor96");
            Until("F2 opens Driver", () => State() is "Driver" or "Paused");
            Pump(30);
            Call(window, "EnterFreeCameraRoaming");
            // F2 into a route without trains opens QuickDrive and its Welcome tip; close both for the photographs.
            if (Get(window, "_quickDriveHelpQueue111") is { } queue) queue.GetType().GetMethod("Clear")?.Invoke(queue, null);
            Set(window, "_quickDriveTipOpen", false);
            Set(window, "_quickDriveMenuOpen", false);
            Pump(4);
            foreach (var spot in spots) Photograph(spot.Name + "-driver", spot.Target, spot.Offset);
            facts["driverShots"] = spots.Count;
            facts["driverState"] = State();
        }
        catch (Exception failure)
        {
            error = (failure is TargetInvocationException { InnerException: { } inner } ? inner : failure).ToString();
            Console.Error.WriteLine(error);
        }
        File.WriteAllBytes(Path.Combine(output, "result.json"), JsonSerializer.SerializeToUtf8Bytes(new
        {
            map, step, assets, assembly = typeof(TrainzLabWindow).Assembly.Location, facts, error,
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
        window.Title += " - platform scene check " + map + " " + Environment.ProcessId;
        nint handle = FindWindowW(null, window.Title);
        if (handle == 0) throw new InvalidOperationException("Cannot find the owned test window.");
        if (!SystemParametersInfoW(48, 0, out var work, 0)) throw new InvalidOperationException("Cannot read the work area.");
        int width = (work.Right - work.Left) / 2 - 24;
        int left = Environment.GetEnvironmentVariable("B98_FUNCTIONAL_WINDOW_SLOT") == "left"
            ? work.Left + 12 : work.Right - width - 12;
        SetWindowPos(handle, 0, left, work.Top + 36, width, Math.Min(740, work.Bottom - work.Top - 80), 0x40 | 0x10 | 0x04);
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
            if (type.GetField(name, Members | BindingFlags.DeclaredOnly) is { } field) { field.SetValue(owner, value); return; }
        throw new MissingFieldException(owner.GetType().Name, name);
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
