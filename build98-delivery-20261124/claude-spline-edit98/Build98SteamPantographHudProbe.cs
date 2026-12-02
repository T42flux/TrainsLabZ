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
using OpenTK.Windowing.Common;
using OpenTK.Windowing.GraphicsLibraryFramework;
using TrainzLab.Engine;

// Claude, 2 Dec 2026: the user found the electric (Pantographs) HUD icon still working on the Garratt. This probe opens
// the imported route's Free Drive through the ordinary Routes > Sessions > Drive buttons and reads the DCC HUD button,
// the old and new predicates, the disabled reason, and the End/keypad-1 crew toggle (CyclePantographs98).
internal static class Build98SteamPantographHudProbe
{
    private const BindingFlags Members = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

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
        void Check(string name, bool passed, object? detail = null)
        {
            checks.Add(new { name, passed, detail });
            Console.WriteLine((passed ? "PASS " : "FAIL ") + name + (detail is null ? "" : " :: " + JsonSerializer.Serialize(detail)));
        }
        try
        {
            if (Environment.GetEnvironmentVariable("B98_GARRATT_PACKAGE") is { } garratt)
            {
                // Same layout the importer publishes: UserData/local/vehicles/<kuid>.
                string installed = Path.Combine(state, "UserData", "local", "vehicles", "44700-8442-7");
                foreach (string member in Directory.EnumerateFiles(garratt, "*", SearchOption.AllDirectories))
                {
                    string destination = Path.Combine(installed, Path.GetRelativePath(garratt, member));
                    Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
                    File.Copy(member, destination, true);
                }
                facts["garrattPackage"] = garratt;
            }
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
            object? Control(string id) => Controls().FirstOrDefault(item => Equals(Get(item, "Id"), id));
            void Click(string id)
            {
                Until("Control " + id + " is enabled", () => Control(id) is { } item && Equals(Get(item, "Enabled"), true));
                Call(window, "ShellSyntheticClick", id);
            }

            Until("Main Menu opens", () => State() == "MainMenu" && Control("main-routes") is not null);
            Click("main-routes");
            Until("The route is listed in Routes", () => State() == "Routes" && Control("route-" + map) is not null);
            Click("route-" + map);
            Click("routes-sessions");
            Until("Sessions opens", () => State() == "Sessions");
            Pump(5);
            var sessions = Controls().Where(item => (Get(item, "Id") as string ?? "").StartsWith("session-", StringComparison.Ordinal))
                .Select(item => (Id: (string)Get(item, "Id")!, Text: Get(item, "Text") as string ?? "")).ToArray();
            facts["sessions"] = sessions.Select(s => new { s.Id, s.Text }).ToArray();
            var chosen = sessions.FirstOrDefault(s => s.Text.Contains("Free", StringComparison.OrdinalIgnoreCase));
            if (chosen.Id is null) chosen = sessions.First();
            facts["session"] = chosen.Id;
            Click(chosen.Id);
            Click("sessions-drive");
            Until("Sessions Drive opens Driver", () => State() is "Driver" or "Paused");
            Pump(90);
            facts["state"] = State();

            var members = ((IEnumerable)Call(window, "ActiveUiMembers")!).Cast<object>().ToArray();
            facts["activeMembers"] = members.Select(car => new
            {
                name = Get(car, "Name"), traincar = Get(Get(car, "Spec")!, "Traincar"),
                engineKind = Get(Get(car, "Spec")!, "Engine") is { } engine ? Get(engine, "Kind") : null,
                preparedSteam = Get(Get(car, "Spec")!, "PreparedSteam98") is not null,
            }).ToArray();
            bool slots = (bool)Call(window, "ActiveTrainHasPantographs98")!;
            bool hud = (bool)Call(window, "ActiveTrainHasHudPantographs98")!;
            Check("The active Garratt still carries its authored pantograph (crew) slots", slots);
            Check("The HUD predicate ignores the steam locomotive", !hud);
            var horn = Control("hud-horn");
            Check("The Driver HUD is live (Horn enabled)", horn is not null && Equals(Get(horn, "Enabled"), true));
            var button = Control("hud-pantographs");
            facts["pantographButton"] = button is null ? null : new
            {
                enabled = Get(button, "Enabled"), reason = Get(button, "DisabledReason"), text = Get(button, "Text"),
            };
            Check("The HUD Pantographs button is shown disabled", button is not null && Equals(Get(button, "Enabled"), false));
            Check("Its reason names the steam locomotive",
                button is not null && Equals(Get(button, "DisabledReason"), "Steam locomotive: no electric pantographs."),
                button is null ? null : Get(button, "DisabledReason"));
            uint before = (uint)Call(window, "ActivePantographState98")!;
            Call(window, "CyclePantographs98");
            Pump(10);
            uint after = (uint)Call(window, "ActivePantographState98")!;
            facts["crewToggle"] = new { before, after };
            Check("The End/keypad-1 crew toggle still cycles the slot state", after != before, new { before, after });
            Call(window, "CyclePantographs98");
            Call(window, "CyclePantographs98");
            Call(window, "CyclePantographs98");
            Pump(10);
            facts["crewToggleRestored"] = (uint)Call(window, "ActivePantographState98")!;
            GL.ReadBuffer(ReadBufferMode.Front);
            try { Call(window, "SaveScreenshot", Path.Combine(output, "garratt-hud.png")); }
            finally { GL.ReadBuffer(ReadBufferMode.Back); }
        }
        catch (Exception failure)
        {
            error = (failure is TargetInvocationException { InnerException: { } inner } ? inner : failure).ToString();
            Console.Error.WriteLine(error);
        }
        bool passed = error is null && checks.All(c => (bool)c.GetType().GetProperty("passed")!.GetValue(c)!);
        File.WriteAllBytes(Path.Combine(output, "result.json"), JsonSerializer.SerializeToUtf8Bytes(new
        {
            map, step, passed, assets, assembly = typeof(TrainzLabWindow).Assembly.Location, checks, facts, error,
        }, new JsonSerializerOptions { WriteIndented = true }));
        try { window?.Close(); } catch { }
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

    private static void Show(TrainzLabWindow window, string map)
    {
        window.Title += " - steam pantograph HUD check " + map + " " + Environment.ProcessId;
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
    private static object? Call(object owner, string name, params object?[] args)
    {
        var method = owner.GetType().GetMethods(Members).Where(candidate => candidate.Name == name &&
            candidate.GetParameters().Length >= args.Length &&
            candidate.GetParameters().Skip(args.Length).All(parameter => parameter.HasDefaultValue)).OrderBy(m => m.GetParameters().Length).First();
        var full = args.Concat(method.GetParameters().Skip(args.Length).Select(parameter => parameter.DefaultValue)).ToArray();
        try { return method.Invoke(method.IsStatic ? null : owner, full); }
        catch (TargetInvocationException failure) when (failure.InnerException is not null)
        {
            ExceptionDispatchInfo.Capture(failure.InnerException).Throw();
            throw;
        }
    }
}
