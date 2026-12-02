#nullable enable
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
using OpenTK.Mathematics;
using OpenTK.Windowing.Common;
using OpenTK.Windowing.GraphicsLibraryFramework;
using TrainzLab.Assets;
using TrainzLab.Engine;
using TrainzLab.Engine.Surveyor.Backend20;
using TrainzLab.Engine.Surveyor.EditorIntegration;
using TrainzLab.Engine.Surveyor.Native;
using TrainzLab.Platform;

internal static class Build98ClassicSceneryEffectsWindowProbe
{
    private const BindingFlags Members = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    public static int Main(string[] args)
    {
        string assets = Environment.GetEnvironmentVariable("B98_SCENERY_ASSETS")!;
        string cdp = Environment.GetEnvironmentVariable("B98_SCENERY_CDP")!;
        string stage = Environment.GetEnvironmentVariable("BUILD93_PAYLOAD")!;
        string output = args[1];
        string state = Environment.GetEnvironmentVariable("B98_SCENERY_STATE") ?? Path.Combine(output, "state");
        string assembly = Hash(typeof(TrainzLabWindow).Assembly.Location);
        string step = "Initialize the owned visible window";
        var checks = new List<object>();
        TrainzLabWindow? window = null;
        string? error = null;
        try
        {
            string userData = Path.Combine(state, "UserData");
            string inbox = Path.Combine(userData, "editing", "kuid-inbox");
            Directory.CreateDirectory(inbox);
            string cdpDigest = Hash(cdp);
            Require(cdpDigest == "983991aa684f1fb491af5f787cf4231cee492e16250d70a9785bf301755bc586",
                "The input differs from the retained Building_Gas_Station CDP.");
            File.Copy(cdp, Path.Combine(inbox, "gas-station.cdp"));
            typeof(AssetLoader).GetMethod("ApplyDesktopLocalContentAtStartup98", BindingFlags.Static | BindingFlags.NonPublic)!
                .Invoke(null, [assets, userData]);
            DebugLog.Install();
            DebugLog.StartFile(Path.Combine(output, "logs"));
            AppContext.SetData("APP_CONTEXT_BASE_DIRECTORY", stage + Path.DirectorySeparatorChar);
            _ = NativeLibrary.Load(Path.Combine(stage, "runtimes", "win-x64", "native", "glfw3.dll"));
            using var activation = new StockActivationGuard();
            window = new TrainzLabWindow(new EngineOptions
            {
                AssetsDir = assets, StateDir = state, LogDir = Path.Combine(output, "logs"), ShellMode = true,
                ShellWidth = 1380, ShellHeight = 720, Vm = true, Hidden = true,
            });
            Show(window);
            window.Context.MakeCurrent();
            Call(window, "OnLoad");
            RequireBackground();
            Call(window, "ShellFocusChanged", true, false);
            var preferences = Get(window, "_shellSettings")!;
            preferences.GetType().GetProperty("AutoPauseOnFocusLoss", Members)!.SetValue(preferences, false);
            var timer = Stopwatch.StartNew();
            var frame = new FrameEventArgs(1d / 30d);
            string State() => Get(window, "_shellState")!.ToString()!;
            string Message() => (string?)Get(window, "_shellMessage") ?? "";
            void Pump()
            {
                if (timer.Elapsed > TimeSpan.FromSeconds(60))
                    throw new TimeoutException($"{step} timed out in {State()}. {Message()}");
                GLFW.PollEvents();
                RequireBackground();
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
                Console.WriteLine("WAIT " + step);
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
            Until("Main Menu opens in the isolated process", () => State() == "MainMenu" && Control("main-routes") is not null);
            const string Identity = "-25:471:127", Kuid = "-25:471", Name = "Building_Gas_Station";
            const string Sample = "gas_station_2.wav", Clip = "scenery:" + Kuid + ":" + Sample;
            const string ExpectedSampleSha = "d21765e858845f8df8b3c1dcdbdeda39b39ceaf36c34983fbb499b89a892a196";
            var key = new SurveyorNativeKuid(471, unchecked((uint)-25));
            var inventory = ImportedContentInventory98.Read(assets, userData);
            Require(inventory.Find(Identity).SingleOrDefault() is { Kind: "scenery", Name: Name },
                "Startup did not install the gas station's exact authorized CDP identity.");
            string retained = Directory.GetFiles(Path.Combine(userData, "editing", "classic-source-imports"),
                "gas-station.cdp", SearchOption.AllDirectories).Single();
            Require(Hash(retained) == cdpDigest, "Startup changed the retained CDP.");
            Pass("Windows startup installs the exact gas station and retains the original archive", new { Identity, cdpDigest });

            Click("main-routes");
            Until("Routes lists its normal Create Route action", () => State() == "Routes" && Control("browser-create") is not null);
            Click("browser-create");
            Until("Create Route opens the normal New Map dialog", () => State() == "Surveyor" && Get(window, "_svDialog96") is not null);
            var dialog = Get(window, "_svDialog96")!;
            var title = ((IDictionary)Get(dialog, "Edit")!)["NAME"]!;
            Call(title, "Clear");
            Call(title, "InsertText", "Classic scenery acceptance");
            Call(window, "CloseSurveyorDialog96", true);
            Until("The authored test route is open in Surveyor", () => State() == "Surveyor" && Get(window, "_svDialog96") is null);
            Pump();
            var desktop = Get(window, "_surveyorDesktop90")!;
            var editor = (SurveyorEditorSession)Get(window, "_surveyorEditor90")!;
            byte layer = (byte)Get(desktop, "ActiveLayer")!;
            int flags = Convert.ToInt32(Call(editor, "EffectiveLayerFlags", layer));
            if ((flags & 2) != 0) Call(editor, "SetLayerLocked", layer, false);
            if ((flags & 4) != 0) Call(editor, "ToggleEffectiveLayerVisibility28", layer);
            var router = Get(window, "_pointerRouter")!;
            router.GetType().GetProperty("FixtureMode", Members)?.SetValue(router, false);
            var openTkFocus = typeof(OpenTK.Windowing.Desktop.NativeWindow).GetField("_isFocused", Members)!;
            var pointers = window.PlatformPointerInput;
            int contact = 0;
            void PumpInput(int frames)
            {
                RequireBackground();
                object? previous = openTkFocus.GetValue(window);
                openTkFocus.SetValue(window, true);
                try { for (int i = 0; i < frames; i++) Pump(); }
                finally { openTkFocus.SetValue(window, previous); }
            }
            void TapPixel(Vector2 point)
            {
                point *= (float)Get(Get(window, "_ui")!, "Scale")!;
                contact++;
                pointers.Enqueue(new(PlatformPointerPhase.Down, point.X, point.Y, contact,
                    PlatformPointerKind.Touch, PlatformPointerButton.Primary, 1, window.PlatformClock.Seconds));
                PumpInput(2);
                pointers.Enqueue(new(PlatformPointerPhase.Up, point.X, point.Y, contact,
                    PlatformPointerKind.Touch, PlatformPointerButton.Primary, 0, window.PlatformClock.Seconds));
                PumpInput(6);
            }
            object? Desk(string id)
            {
                Call(window, "LayoutShellControls");
                return ((IEnumerable)Get(desktop, "_controls")!).Cast<object>().LastOrDefault(row => Equals(Get(row, "Id"), id));
            }
            void TapDesk(string id)
            {
                var row = Desk(id) ?? throw new InvalidOperationException("The rendered object control is absent: " + id);
                TapPixel(new((float)Get(row, "X")! + (float)Get(row, "Width")! / 2,
                    (float)Get(row, "Y")! + (float)Get(row, "Height")! / 2));
            }
            void WorldTap(Vector3 location)
            {
                Call(window, "TeleportCamera", location, new Vector3(0, 90, 38));
                PumpInput(4);
                var pixel = (Vector2?)Call(window, "ProjectSurveyorUi96", location)
                    ?? throw new InvalidOperationException("The object placement is outside the visible world.");
                TapPixel(pixel);
            }
            byte[] Native(string member) => ((IDictionary<string, byte[]>)Call(editor, "CurrentFiles")!)[member];
            string Digest(ReadOnlySpan<byte> value) => Convert.ToHexString(SHA256.HashData(value)).ToLowerInvariant();
            var board = ((IEnumerable<SurveyorGndFast96.Board>)Call(editor, "Boards96")!).Single();
            Vector3 Point(float x, float y) => new(board.X * 720 + x, board.Height((int)x / 10 + 2, (int)y / 10 + 2), -(board.Y * 720 + y));
            Vector3[] sites = [Point(345, 360), Point(375, 360)];
            TapDesk("sv93-tab:M_OB");
            Until("The Objects drawer is open", () => Get(desktop, "DrawerSettled98") is true && Desk("sv98-palette-header:OBJS") is not null);
            void SelectImportedObject(SurveyorNativeKuid key, string identity, string sourceName)
            {
                step = "Find the installed Objects row for " + identity;
                string id = "sv93-list:" + identity;
                Require(key.ToString() == identity, "The packed fixture identity differs from the imported CDP.");
                _ = Desk(id);
                var rows = ((IEnumerable<(string Key, string Name, Action Pick, bool Selected)>)Get(desktop, "_paletteTypeaheadRows98")!).ToArray();
                int index = Array.FindIndex(rows, row => row.Key == identity);
                Require(index >= 0, $"The normal Objects palette lacks {identity} across {rows.Length} rows.");
                string label = rows[index].Name;
                Require(label == sourceName.Replace('_', ' ').Trim(),
                    $"The Objects palette labels {identity} as {label}.");
                if (Desk(id) is null)
                {
                    var scroll = Desk("sv11-scroll:assets") ?? throw new InvalidOperationException("The Objects asset scrollbar is absent.");
                    int current = (int)Get(desktop, "_listScroll93")!;
                    float delta = current - Math.Clamp(index - 3, 0, Math.Max(0, rows.Length - 9));
                    float x = (float)Get(scroll, "X")! + (float)Get(scroll, "Width")! / 2;
                    float y = (float)Get(scroll, "Y")! + (float)Get(scroll, "Height")! / 2;
                    Require(Call(desktop, "ScrollList97f11", x, y, delta) is true && Desk(id) is not null,
                        "Objects palette scrolling did not reveal " + identity + ".");
                }
                TapDesk(id);
                Require(Equals(Get(desktop, "Asset"), key) && Equals(Get(desktop, "Tool"), SurveyorEditorTool.Add),
                    "Objects Add selected a different KUID or tool.");
                Pass("The normal Objects palette selects the exact imported revision", new { identity, label, index });
            }
            SelectImportedObject(key, Identity, Name);
            Vector3 site = sites[0];
            WorldTap(site);
            const string Obs = "route/mapfile.obs";
            byte[] scenery = Native(Obs);
            var originalActor = new SurveyorNativeRecords(scenery, 0, 9).Records.Single(actor => actor.Asset == key);
            Pass("The real Objects tool writes a native gas station actor", new { originalActor.Id, identity = key.ToString() });

            void CheckNightDraw(string mode, Scene scene)
            {
                var renderer = (Renderer)Get(window, "_renderer")!;
                var camera = (Camera)Get(window, "_camera")!;
                Vector3 look = site + new Vector3(0, 2, 0);
                camera.Position = look + new Vector3(22, 15, 28);
                camera.LookAt(look);
                camera.Zoom = 1;
                camera.FovDegrees = 52;
                Require(scene.NightSceneryBatches.Count == 5, mode + " scene did not instantiate all five authored night parts.");
                var clock = (EnvironmentClock)Get(window, "_environment")!;
                clock.SetTimeOfDay(12, "gas station fixture midday");
                renderer.ApplyEnvironment(EnvironmentPalette.Sample(12));
                Call(window, "OnRenderFrame", frame);
                Require(renderer.NightInstancesDrawn == 0, mode + " rendered night meshes in daylight.");
                Screenshot(window, Path.Combine(output, mode + "-gas-station-day.png"));
                clock.SetTimeOfDay(0, "gas station fixture midnight");
                renderer.ApplyEnvironment(EnvironmentPalette.Sample(0));
                Call(window, "OnRenderFrame", frame);
                Require(renderer.NightInstancesDrawn == 5, mode + " rendered a different set of night meshes at midnight.");
                Screenshot(window, Path.Combine(output, mode + "-gas-station-night.png"));
                Pass(mode + " draws all five authored night parts at midnight and hides them at noon", renderer.NightInstancesDrawn);
                clock.SetTimeOfDay(12, "gas station fixture midday");
            }

            void RequireSample(string mode)
            {
                var audio = (AudioEngine)Get(window, "_audio")!;
                Require(audio is { Enabled: true }, mode + " has no live audio backend.");
                var waves = (IDictionary)Get(audio, "_preparedWaves98")!;
                Require(audio.HasSound(Clip) && waves[Clip] is byte[] bytes && Digest(bytes) == ExpectedSampleSha,
                    mode + " did not register the exact WAV from the CDP.");
                Pass(mode + " binds the exact source recording", new { Clip, ExpectedSampleSha });
            }

            var surveyor = (Scene)Get(window, "_scene")!;
            CheckNightDraw("Surveyor", surveyor);
            RequireSample("Surveyor");

            uint RailPoint(int x)
            {
                int y = 325;
                var point = SurveyorNativeCoordinate.FromLocal((short)board.X, (short)board.Y, x, y, Point(x, y).Y);
                return (uint)Call(editor, "CreateTrackPoint18", point, layer)!;
            }
            var rail = new SurveyorNativeKuid(100609, uint.MaxValue);
            Call(editor, "BeginTrackStroke20", layer);
            Call(editor, "CreateTrackStretch20", RailPoint(325), RailPoint(395), rail, layer, false, (byte)0, (byte)1, true);
            Call(editor, "EndStroke");
            Click("editor-host:sv93-menu");
            Click("editor-host:sv93-menu:save");
            Until("Manual Save publishes the OBS for the placed station", () => Get(window, "_svLatestManualSave98") is { } published &&
                Get(published, "Envelope") is string path && File.Exists(Path.Combine(path, "native", Obs)));
            var save = Get(window, "_svLatestManualSave98") ?? throw new InvalidOperationException(Message());
            string manual = (string)Get(save, "Envelope")!;
            byte[] manualObs = File.ReadAllBytes(Path.Combine(manual, "native", Obs));
            Require(manualObs.AsSpan().SequenceEqual(scenery), "Manual Save did not preserve the exact native OBS.");
            Click("editor-host:sv93-driver");
            Until("F2 starts Driver with the saved scenery", () => State() is "Driver" or "Paused");
            var driver = (Scene)Get(window, "_scene")!;
            var native = (NativeRemainingScenePlan93)Get(driver.Assets, "NativeRemainingPlan93")!;
            byte[] driverObs = native.Source.Member(Obs);
            Require(driverObs.AsSpan().SequenceEqual(manualObs), "Driver does not consume the exact manually saved OBS.");
            Pass("Manual Save and F2 use the exact native OBS bytes", Digest(driverObs));
            var actor = native.Scenery.Actors.Values.Single(row => row.Actor.Resource == key);
            Require(actor.Actor.Key.Id == originalActor.Id && actor.PlacementIndices.Count == 20,
                "Driver did not retain the actor and all fifteen day and five night parts.");
            for (int hint = 0; hint < 6; hint++)
            {
                if (Control("quick-tip-accept") is { } tip && Get(tip, "Enabled") is true) Click("quick-tip-accept");
                else if (Control("quick-ok") is { } ok && Get(ok, "Enabled") is true) Click("quick-ok");
                else break;
                Pump();
            }
            CheckNightDraw("Driver", driver);
            RequireSample("Driver");
            var sound = (ScenerySoundSystem)Get(window, "_sceneryAudio")!;
            var owner = sound.Sources.Single(row => row.Kuid == Kuid);
            Require(owner.Position == actor.RenderPosition && owner.Groups.Single().Name == "daysingle",
                "The authored SoundScript missed its physical actor or altered its day group.");
            Pass("Driver binds the imported SoundScript to the placed actor and its authored day group", new { owner.Key, owner.Kuid });
        }
        catch (Exception failure)
        {
            error = failure.ToString();
            Console.Error.WriteLine(failure);
            if (window is not null)
                try { Screenshot(window, Path.Combine(output, "native-scenery-failure.png")); }
                catch (Exception capture) { Console.Error.WriteLine(capture.Message); }
        }
        finally
        {
            window?.Close();
            window?.Dispose();
        }
        File.WriteAllBytes(Path.Combine(output, "result.json"), JsonSerializer.SerializeToUtf8Bytes(new
        {
            passed = error is null, cdp, step, assets, assembly, checks, error,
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
        window.Title += " - Classic scenery check " + Environment.ProcessId;
        nint handle = FindWindowW(null, window.Title);
        Require(handle != 0 && GetWindowThreadProcessId(handle, out uint owner) != 0 &&
            owner == Environment.ProcessId, "Cannot find the owned test window.");
        ProtectStockWindow(handle);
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
    private static void Require(bool condition, string message)
    {
        if (!condition) throw new InvalidDataException(message);
    }
}
