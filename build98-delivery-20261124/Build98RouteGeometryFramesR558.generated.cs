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

    public static void Show(TrainzLabWindow window)
    {
        if (!Enabled) return;
        window.Title += " - " + Slot + " check " + Environment.ProcessId;
        nint handle = FindWindowW(null, window.Title);
        if (handle == 0 || GetWindowThreadProcessId(handle, out uint process) == 0 || process != Environment.ProcessId
            || !SystemParametersInfoW(48, 0, out var work, 0))
            throw new InvalidOperationException("Cannot arrange the owned Windows functional test window.");
        int half = (work.Right - work.Left) / 2;
        int x = work.Left + (Slot == "right" ? half : 0) + 12;
        int height = Math.Min(740, work.Bottom - work.Top - 80);
        if (!SetWindowPos(handle, 0, x, work.Top + 36, half - 24, height, 0x40 | 0x10 | 0x04))
            throw new InvalidOperationException("Cannot show the owned Windows functional test window.");
    }
}

static class Build98LocalAddonsProbe
{
    const BindingFlags Members = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    const uint Packed = (2u << 25) | 8123456u;
    static readonly SurveyorNativeKuid Paint = new(193001, Packed);
    static readonly SurveyorNativeKuid Object = new(193002, Packed);
    static readonly SurveyorNativeKuid Road = new(193003, Packed);
    static readonly SurveyorNativeKuid Rail = new(100609, uint.MaxValue);
    static readonly SurveyorNativeKuid FreshWagon = new(16080, (1u << 25) | 92263u);

    static object? Get(object owner, string name) => owner.GetType().GetField(name, Members)?.GetValue(owner)
        ?? owner.GetType().GetProperty(name, Members)?.GetValue(owner);

    static void Set(object owner, string name, object value)
    {
        if (owner.GetType().GetField(name, Members) is { } field) field.SetValue(owner, value);
        else owner.GetType().GetProperty(name, Members)!.SetValue(owner, value);
    }

    static object? Call(object owner, string name, params object?[] args)
    {
        try { return owner.GetType().GetMethods(Members).Single(m => m.Name == name && m.GetParameters().Length == args.Length).Invoke(owner, args); }
        catch (TargetInvocationException error) when (error.InnerException is { } cause)
        {
            ExceptionDispatchInfo.Capture(cause).Throw();
            throw;
        }
    }

    static void MainLoop(string payload, string state, string output,
        Action<string, bool, object?> check, ref TrainzLabWindow? owned)
    {
        int pickerRequests = 0;
        var window = owned = new TrainzLabWindow(new EngineOptions
        {
            AssetsDir = Path.Combine(payload, "TrainzResources"), ShellMode = true, ShellWidth = 1600, ShellHeight = 720,
            Hidden = FunctionalWindowLayout98.Enabled,
            PickLocalKuidPackage98 = () => pickerRequests++,
            StateDir = state, LogDir = Path.Combine(output, "logs"), ShellCaptureDir = Path.Combine(output, "captures")
        });
        FunctionalWindowLayout98.Show(window);
        window.Context.MakeCurrent();
        Call(window, "OnLoad");
        if (FunctionalWindowLayout98.Enabled) Call(window, "ShellFocusChanged", true, false);
        Set(Get(window, "_shellSettings")!, "AutoPauseOnFocusLoss", false);
        string State() => Get(window, "_shellState")!.ToString()!;
        string Message() => Convert.ToString(Get(window, "_shellMessage")) ?? "";
        var timer = Stopwatch.StartNew();
        var frame = new FrameEventArgs(.033);
        var cachedHostFocus = FunctionalWindowLayout98.Enabled
            ? typeof(NativeWindow).GetField("_isFocused", Members)
                ?? throw new InvalidOperationException("OpenTK no longer exposes its window focus snapshot.")
            : null;
        void Pump(int count = 1, bool pollHost = true)
        {
            for (int i = 0; i < count; i++)
            {
                if (timer.Elapsed.TotalSeconds > 220) throw new TimeoutException("Local add-on Surveyor smoke exceeded its limit.");
                if (pollHost) GLFW.PollEvents();
                if (!FunctionalWindowLayout98.Enabled && !window.IsFocused) window.Focus();
                if (FunctionalWindowLayout98.Enabled && Get(window, "_shellFocus") is false)
                    Call(window, "ShellFocusChanged", true, false);
                Set(window, "_shellFocus", true);
                Call(window, "OnUpdateFrame", frame);
                Call(window, "OnRenderFrame", frame);
                if (State() == "Error") throw new InvalidOperationException(Message());
                if (State() == "Loading") System.Threading.Thread.Sleep(1);
            }
        }
        void PumpQueuedPointer(int count, bool simulateFocus = true, Action? inspect = null)
        {
            bool previous = window.IsFocused;
            bool virtualFocus = simulateFocus && cachedHostFocus is not null;
            // Per-window queued input stands in for focused input without changing foreground ownership.
            if (virtualFocus) cachedHostFocus!.SetValue(window, true);
            try
            {
                Pump(count, pollHost: false);
                inspect?.Invoke();
            }
            finally
            {
                if (virtualFocus) cachedHostFocus!.SetValue(window, previous);
            }
        }
        void Until(Func<bool> ready)
        {
            while (!ready()) Pump();
        }
        Until(() => State() == "MainMenu");
        // The Win32 position and size changes arrive through the first event pumps.
        if (FunctionalWindowLayout98.Enabled) Pump(3);
        check("Game starts in Main Menu", State() == "MainMenu", null);
        var storedSessions = (List<ShellSession>)Get(window, "_shellSessions")!;
        var storedSelection = Get(window, "_browserSession");
        try
        {
            var routeOnly = new ShellSession
            {
                RouteId = "usa-city-and-country", Name = "Free Drive", Id = "route-only-fixture",
                State = "playable", Kind = "native-route-quickdrive", RouteQuickDrive115 = true
            };
            Set(window, "_shellSessions", new List<ShellSession> { routeOnly });
            Set(window, "_browserSession", routeOnly);
            var editorSource = Call(window, "SurveyorBrowserSession90", true) as ShellSession;
            check("Edit Route selects the installed and pinned fresh USA profile for a route-only row",
                editorSource is { AuthoredProfileId: "fresh-session-usa-city-and-country", RouteQuickDrive115: false } &&
                Call(window, "CanOpenSurveyor90", true) is true, editorSource?.SourceIdentity);
            check("Edit Session still resolves the selected session instead of silently switching to the fresh profile",
                ReferenceEquals(Call(window, "SurveyorBrowserSession90", false), routeOnly), null);
            var unavailable = new ShellSession
            {
                RouteId = "new-route", Name = "Free Drive", Id = "no-fresh-package-fixture",
                State = "playable", Kind = "native-route-quickdrive", RouteQuickDrive115 = true
            };
            Set(window, "_shellSessions", new List<ShellSession> { unavailable });
            check("A route with no fresh descriptor keeps its current source selection",
                ReferenceEquals(Call(window, "SurveyorBrowserSession90", true), unavailable), null);
        }
        finally
        {
            Set(window, "_shellSessions", storedSessions);
            Set(window, "_browserSession", storedSelection!);
        }
        var menuQueue = window.PlatformPointerInput;
        void TapHostPixel(Vector2 point)
        {
            // Settle host events before injecting a complete per-window gesture.
            Pump();
            var scale = (float)Get(Get(window, "_ui")!, "Scale")!;
            point *= scale;
            menuQueue.Enqueue(new(PlatformPointerPhase.Down, point.X, point.Y, 40,
                PlatformPointerKind.Touch, PlatformPointerButton.Primary, 1, window.PlatformClock.Seconds));
            PumpQueuedPointer(2);
            menuQueue.Enqueue(new(PlatformPointerPhase.Up, point.X, point.Y, 40,
                PlatformPointerKind.Touch, PlatformPointerButton.Primary, 0, window.PlatformClock.Seconds));
            PumpQueuedPointer(6);
        }
        object HostControl(string id)
        {
            Call(window, "LayoutShellControls");
            var candidates = ((IEnumerable)Get(window, "_shellControls")!).Cast<object>().ToArray();
            return candidates.SingleOrDefault(control => Equals(Get(control, "Id"), id))
                ?? throw new InvalidOperationException("Missing control " + id + ". Current: " +
                    string.Join(",", candidates.Select(control => Get(control, "Id"))));
        }
        Vector2 HostCentre(object control) => new((float)Get(control, "X")! + (float)Get(control, "W")! / 2,
            (float)Get(control, "Y")! + (float)Get(control, "H")! / 2);
        void TapHost(string id) => TapHostPixel(HostCentre(HostControl(id)));
        void SetClientHeight(int height)
        {
            window.ClientSize = new Vector2i(1600, height);
            Until(() => window.ClientSize.Y == height);
            Pump(8);
        }
        if (Environment.GetEnvironmentVariable("B98_FIND_STOCK_WORLD_ORIGIN") == "1")
        {
            var shellMenu = (ShellMenuModel)Get(window, "_shellMenu")!;
            var stateType = window.GetType().GetField("_shellState", Members)!.FieldType;
            Call(window, "SelectBrowserRoute", shellMenu.Routes.Single(route => route.Id == "usa-city-and-country"));
            Call(window, "SetShellState", Enum.Parse(stateType, "Routes"), "World Origin stock actor review");
            var edit = HostControl("browser-edit");
            check("The normal USA Routes browser admits Edit Route", Get(edit, "Enabled") is true, Message());
            Call(window, "ShellSyntheticClick", "browser-edit");
            Until(() => State() == "Surveyor");
            Pump(8);
            var originEditor = Get(window, "_surveyorEditor90")!;
            var originDesktop = Get(window, "_surveyorDesktop90")!;
            var marker = (SurveyorNativeCoordinate?)Call(originEditor, "WorldOriginMarker98");
            check("The USA route reads the actual compact World Origin actor",
                marker is { SectorX: -2, SectorY: 0 } position &&
                Math.Abs(position.X - 635.1731f) < .001f && Math.Abs(position.Y - 36.478733f) < .001f, marker);
            Call(window, "OpenSurveyorEnvironment96", originDesktop, originEditor);
            var worldDialog = Get(window, "_svDialog96")!;
            ((Action)((IDictionary)Get(worldDialog, "Commands")!)["WOFD"]!)();
            var rover = Get(window, "_svRoam96")!;
            var pivot = (Vector3)Get(rover, "DesiredGroundPivot")!;
            check("The Environment Find action frames the authored World Origin with a 30 metre orbit",
                Get(window, "_svDialog96") is null &&
                MathF.Abs(pivot.X - (-1440f + 635.1731f - 10f)) < .01f &&
                MathF.Abs(pivot.Z + 36.478733f) < .01f && Equals(Get(rover, "DesiredDollyDistance"), 30f), pivot);
            Pump(3);
            Call(window, "CaptureUiReference74", "stock-world-origin-find");
            return;
        }
        if (!FunctionalWindowLayout98.Enabled && !window.IsFocused) window.Focus();
        if (FunctionalWindowLayout98.Enabled)
        {
            HostControl("main-content");
            Call(window, "ShellSyntheticClick", "main-content");
        }
        else TapHost("main-content");
        Until(() => Get(window, "_importedInventory98") is not null && Get(window, "_importedRead98") is null);
        var inventory = (ImportedContentInventory98)Get(window, "_importedInventory98")!;
        bool legacyImportBatch = Environment.GetEnvironmentVariable("B98_LEGACY_MAP_INBOX_FIXTURE") is not null;
        if (legacyImportBatch)
        {
            var map = inventory.Rows.Single(row => row.Kuid == "946830:100004:0");
            bool listedAsPlayable = ((ShellMenuModel)Get(window, "_shellMenu")!).Routes
                .Any(route => route.SourceIdentity == map.Kuid && route.State.StartsWith("playable", StringComparison.Ordinal));
            bool transfer = Environment.GetEnvironmentVariable("B98_PREPARED_MAP_DROP_TEST") == "1";
            check("Imported Content lists the original prepared Highland and its resource requirements",
                map.Section == "Routes" && map.Description.StartsWith("Source prepared", StringComparison.Ordinal) &&
                map.Dependencies.Count > 250 && map.Dependencies.Any(dependency => dependency.Kuid == "591356:100076:0") &&
                !listedAsPlayable && !inventory.Rows.Any(row => row.Kuid == "962128:100002:0") &&
                (!transfer || Get(map, "PreparedMap") is true) &&
                Directory.EnumerateDirectories(Path.Combine(state, "UserData", "editing", "partitioned-profile-inbox")).Any(),
                new { map.Name, dependencies = map.Dependencies.Count, listedAsPlayable });
            Pump(2);
            Call(window, "CaptureUiReference74", "imported-content-frame");
        }
        var traxx = inventory.Rows.Single(row => row.Kuid == "494602:100632:0");
        SetClientHeight(400);
        TapHost("imported98-details-" + traxx.Kuid);
        Until(() => ReferenceEquals(Get(window, "_importedSelected98"), traxx));
        object compactUp = HostControl("imported98-dep-up");
        object compactThumb = HostControl("imported98-dep-thumb");
        object compactDown = HostControl("imported98-dep-down");
        float Number(object control, string name) => (float)Get(control, name)!;
        string? HitAt(Vector2 point) => Get(Call(window, "UiControlAt", point)!, "Id") as string;
        float downBottom = Number(compactDown, "Y") + Number(compactDown, "H");
        var downPoint = HostCentre(compactDown);
        downPoint.Y = Number(compactDown, "Y") + 1;
        string? compactTarget = HitAt(downPoint);
        TapHostPixel(downPoint);
        int compactOffset = (int)Get(window, "_importedDependencyScroll98")!;
        float compactThumbTop = Number(compactThumb, "Y");
        float compactTravel = Number(compactDown, "Y") - Number(compactThumb, "H") - compactThumbTop;
        bool compactOk = compactTravel >= 0 && compactTarget == "imported98-dep-down" && compactOffset == 1;
        check("Imported Content dependency scrollbar remains usable at 1600x400",
            compactOk, new { traxx.Kuid, Dependencies = traxx.Dependencies.Count,
                UpTop = Number(compactUp, "Y"), ThumbTop = compactThumbTop,
                DownTop = Number(compactDown, "Y"), DownBottom = downBottom,
                ThumbHeight = Number(compactThumb, "H"), AvailableThumbTravel = compactTravel,
                HitAtDownY = downPoint.Y, ActualHit = compactTarget, OffsetAfterTap = compactOffset });
        if (!compactOk)
        {
            int width = window.ClientSize.X, height = window.ClientSize.Y;
            byte[] rgb = new byte[width * height * 4];
            byte[] upright = new byte[rgb.Length];
            GL.ReadBuffer(ReadBufferMode.Front);
            GL.ReadPixels(0, 0, width, height, PixelFormat.Rgba, PixelType.UnsignedByte, rgb);
            GL.ReadBuffer(ReadBufferMode.Back);
            for (int row = 0; row < height; row++)
                Array.Copy(rgb, row * width * 4, upright, (height - row - 1) * width * 4, width * 4);
            using var target = File.Create(Path.Combine(output, "imported-dependency-scroll-overlap.png"));
            new StbImageWriteSharp.ImageWriter().WritePng(upright, width, height, StbImageWriteSharp.ColorComponents.RedGreenBlueAlpha, target);
        }
        SetClientHeight(720);
        Call(window, "SelectImportedContentRow98", traxx.Kuid);
        var regularDown = HostControl("imported98-dep-down");
        TapHostPixel(HostCentre(regularDown));
        check("Imported Content dependency down arrow works at the normal viewport",
            (int)Get(window, "_importedDependencyScroll98")! == 1,
            new { Dependencies = traxx.Dependencies.Count, ActualOffset = Get(window, "_importedDependencyScroll98") });
        TapHost("imported98-import");
        check("Imported Content dispatches its platform package picker", pickerRequests == 1, pickerRequests);
        TapHost("placeholder93-back");
        Pump(4);
        Call(window, "CreateBlankRoute96", "Local Add-on KUID Test Route", "Default", "Europe", "1:87 HO", "metric");
        Until(() => State() == "Surveyor");
        Pump(30);
        var desktop = Get(window, "_surveyorDesktop90")!;
        var editor = Get(window, "_surveyorEditor90")!;
        var router = Get(window, "_pointerRouter")!;
        var queue = (QueuedPointerInput)Get(router, "PlatformInput")!;
        Set(router, "FixtureMode", false);
        check("New Route opens in Surveyor", State() == "Surveyor", Message());
        if (legacyImportBatch)
        {
            var previous = (float)Get(desktop, "HeightValue96")!;
            Set(desktop, "HeightValue96", 12.345f);
            Call(desktop, "BeginNumber96", "TOHT");
            Call(desktop, "EndTextEntry90");
            float untouched = (float)Get(desktop, "HeightValue96")!;
            Set(desktop, "HeightValue96", previous);
            check("An untouched Surveyor numeric field preserves its exact height",
                BitConverter.SingleToInt32Bits(untouched) == BitConverter.SingleToInt32Bits(12.345f), untouched);
        }
        check("Exact revised KUIDs enter their palettes",
            ((IEnumerable<SurveyorNativeKuid>)Get(editor, "GroundPalette18")!).Contains(Paint) &&
            ((IEnumerable<SurveyorNativeKuid>)Get(editor, "TrackPalette18")!).Contains(Road), null);
        string paintTexture = (string)Call(editor, "GroundTexturePath94", Paint)!;
        byte[] Native(string name) => ((IDictionary<string, byte[]>)Call(editor, "CurrentFiles")!)[name];
        byte layer = (byte)Get(desktop, "ActiveLayer")!;
        int flags = Convert.ToInt32(Call(editor, "EffectiveLayerFlags", layer));
        if ((flags & 2) != 0) Call(editor, "SetLayerLocked", layer, false);
        if ((flags & 4) != 0) Call(editor, "ToggleEffectiveLayerVisibility28", layer);
        float Height(float x, float z) => (float?)Call(window, "TerrainHeightAt", x, z) ?? 0;
        var board = ((IEnumerable<SurveyorGndFast96.Board>)Call(editor, "Boards96")!).Single();
        var centre = new Vector3(board.X * 720 + 360, board.Height(38, 38), -(board.Y * 720 + 360));
        int contact = 0;
        double pointerClock = 0;
        float UiScale() => (float)Get(Get(window, "_ui")!, "Scale")!;
        void TapPixel(Vector2 pixel)
        {
            Pump();
            contact++;
            void Sample(PlatformPointerPhase phase) => queue.Enqueue(new PlatformPointerSample(phase,
                pixel.X, pixel.Y, contact, PlatformPointerKind.Touch, PlatformPointerButton.Primary, 1f, pointerClock += .016));
            Sample(PlatformPointerPhase.Down);
            PumpQueuedPointer(2);
            Sample(PlatformPointerPhase.Up);
            PumpQueuedPointer(6);
        }
        var history = Get(window, "ExceptionHistory98")!;
        IEnumerable<object> Reports(object owner) => ((IEnumerable)Get(owner, "Reports")!).Cast<object>();
        check("Refused package reaches the original Surveyor report owner",
            Reports(history).Any(row => Equals(Get(row, "Source"), "checksum.tlkuid") &&
                ((string)Get(row, "Message")!).Contains("checksum differs", StringComparison.Ordinal)), null);
        string reason = "Window fixture: managed renderer recovered";
        DebugLog.Add(TrainzLab.Engine.DebugSeverity.Error, "renderer", reason + "\nFull fixture diagnostic");
        Console.Error.WriteLine("Window fixture: raw console output");
        Pump(4);
        var icon = Call(window, "ExceptionIconBox98", (float)Get(window, "ShellUiW")!, (float)Get(window, "ShellUiH")!)!;
        Vector2 Center(object box) => new((float)Get(box,"X")! + (float)Get(box,"W")! / 2,
            (float)Get(box,"Y")! + (float)Get(box,"H")! / 2);
        TapPixel(Center(icon) * UiScale());
        var report = Reports(history).FirstOrDefault(row => Equals(Get(row, "Message"), reason));
        check("Touch opens the original bug icon with named diagnostics and full details",
            Get(window, "ExceptionModal98") is true && Get(window, "_exceptionIdle98") is not null &&
            report is not null && Equals(Get(report, "Source"), "renderer") &&
            ((string)Get(report, "Details")!).Contains("Full fixture diagnostic",StringComparison.Ordinal) &&
            !Reports(history).Any(row => ((string)Get(row, "Message")!).Contains("raw console output", StringComparison.Ordinal)), null);
        Call(window, "DismissScriptExceptions98");
        Pump(3);

        void TapWorld(Vector3 target)
        {
            Call(window, "TeleportCamera", target, new Vector3(0, 140, 55));
            Pump(6);
            var pixel = (Vector2?)Call(window, "ProjectSurveyorUi96", target)
                ?? throw new InvalidOperationException("Fixture world point is outside the view.");
            TapPixel(pixel * UiScale());
        }
        void OpenTab(string group)
        {
            if (Equals(Get(Get(desktop, "ActiveGroup93") ?? desktop, "Com"), group)) return;
            Call(window, "LayoutShellControls");
            var control = ((IEnumerable)Get(desktop, "_controls")!).Cast<object>()
                .Single(row => Equals(Get(row, "Id"), "sv93-tab:" + group));
            var centre = new Vector2((float)Get(control, "X")! + (float)Get(control, "Width")! / 2,
                (float)Get(control, "Y")! + (float)Get(control, "Height")! / 2);
            TapPixel(centre * UiScale());
            Until(() => Get(desktop, "DrawerSettled98") is true);
            if (!Equals(Get(Get(desktop, "ActiveGroup93") ?? desktop, "Com"), group))
                throw new InvalidOperationException("Surveyor tab did not receive its queued input: " + group);
        }
        OpenTab("M_PT");
        Call(desktop, "SetTool", SurveyorEditorTool.Paint);
        Call(desktop, "SelectPaintAsset18", Paint);
        Set(desktop, "BrushRadius", 28f);
        {
            var brushUi = (UiBatch)Get(window, "_ui")!;
            var brushArt = brushUi.Res97f10("sv98_radius.png")
                ?? throw new InvalidOperationException("The source Surveyor brush art is missing.");
            var size = window.ClientSize;
            var pixels = new byte[size.X * size.Y * 4];
            var viewport = new int[4];
            var clear = new float[4];
            GL.GetInteger(GetPName.Viewport, viewport);
            GL.GetFloat(GetPName.ColorClearValue, clear);
            GL.GetInteger(GetPName.DrawFramebufferBinding, out int oldDraw);
            GL.GetInteger(GetPName.ReadFramebufferBinding, out int oldRead);
            GL.GetInteger(GetPName.ActiveTexture, out int oldUnit);
            GL.ActiveTexture(TextureUnit.Texture0);
            GL.GetInteger(GetPName.TextureBinding2D, out int oldTexture);
            bool hadScissor = GL.IsEnabled(EnableCap.ScissorTest);
            int framebuffer = GL.GenFramebuffer();
            int color = GL.GenTexture();
            var originalCamera = (Camera)Get(window, "_camera")!;
            var brushCamera = new Camera(centre, 0, 0);
            var clock = (Stopwatch)Get(window, "_surveyorHostWall28")!;
            bool clockRan = clock.IsRunning;
            clock.Stop();
            var originalRay = Get(window, "_surveyorBrushRay98");
            var sampler = new float[1];
            GL.BindTexture(TextureTarget.Texture2D, brushArt.Handle);
            GL.GetTexParameter(TextureTarget.Texture2D, GetTextureParameter.TextureMinFilter, sampler);
            var production = (TextureMinFilter)(int)sampler[0];
            void BindFilter(TextureMinFilter filter)
            {
                GL.ActiveTexture(TextureUnit.Texture0);
                GL.BindTexture(TextureTarget.Texture2D, brushArt.Handle);
                GL.TexParameter(TextureTarget.Texture2D, TextureParameterName.TextureMinFilter, (int)filter);
            }
            (int Bands, int Peak, int Bright, int Span) Sample(Vector3 offset, TextureMinFilter filter)
            {
                BindFilter(filter);
                GL.BindFramebuffer(FramebufferTarget.Framebuffer, framebuffer);
                GL.Viewport(0, 0, size.X, size.Y);
                GL.Disable(EnableCap.ScissorTest);
                GL.ClearColor(0, 0, 0, 1);
                GL.Clear(ClearBufferMask.ColorBufferBit);
                var ray = new SurveyorWorldRay(centre + Vector3.UnitY * 100, -Vector3.UnitY);
                Call(window, "UpdateSurveyorBrush98", desktop, true, ray);
                brushCamera.TeleportTo(centre + Vector3.UnitY, offset);
                Set(window, "_camera", brushCamera);
                brushUi.Begin(size.X, size.Y);
                Call(window, "DrawSurveyorBrush98", desktop, 1f);
                brushUi.End();
                GL.ReadPixels(0, 0, size.X, size.Y, PixelFormat.Rgba, PixelType.UnsignedByte, pixels);
                int peak = 0, bright = 0, first = size.X, last = -1;
                for (int i = 0; i < pixels.Length; i += 4)
                {
                    int light = pixels[i];
                    peak = Math.Max(peak, light);
                    if (light < 160) continue;
                    bright++;
                    int x = (i / 4) % size.X;
                    first = Math.Min(first, x);
                    last = Math.Max(last, x);
                }
                return ((int)Get(window, "SurveyorBrushSegmentsDrawn98")!, peak, bright, Math.Max(0, last - first + 1));
            }
            var nearOffset = new Vector3(0, 90, 27);
            var farOffset = nearOffset * 6;
            void RestoreTarget()
            {
                GL.BindFramebuffer(FramebufferTarget.DrawFramebuffer, oldDraw);
                GL.BindFramebuffer(FramebufferTarget.ReadFramebuffer, oldRead);
                GL.Viewport(viewport[0], viewport[1], viewport[2], viewport[3]);
                GL.ClearColor(clear[0], clear[1], clear[2], clear[3]);
                if (hadScissor) GL.Enable(EnableCap.ScissorTest);
                else GL.Disable(EnableCap.ScissorTest);
                GL.ActiveTexture(TextureUnit.Texture0);
                GL.BindTexture(TextureTarget.Texture2D, oldTexture);
                GL.ActiveTexture((TextureUnit)oldUnit);
                Set(window, "_camera", originalCamera);
            }
            try
            {
                GL.BindTexture(TextureTarget.Texture2D, color);
                GL.TexImage2D(TextureTarget.Texture2D, 0, PixelInternalFormat.Rgba8, size.X, size.Y,
                    0, PixelFormat.Rgba, PixelType.UnsignedByte, IntPtr.Zero);
                GL.BindFramebuffer(FramebufferTarget.Framebuffer, framebuffer);
                GL.FramebufferTexture2D(FramebufferTarget.Framebuffer, FramebufferAttachment.ColorAttachment0,
                    TextureTarget.Texture2D, color, 0);
                if (GL.CheckFramebufferStatus(FramebufferTarget.Framebuffer) != FramebufferErrorCode.FramebufferComplete)
                    throw new InvalidOperationException("The Surveyor brush readback framebuffer is incomplete.");
                BindFilter(production);
                GL.GenerateMipmap(GenerateMipmapTarget.Texture2D);
                RestoreTarget();

                foreach (string tab in new[] { "M_PT", "M_TP" })
                {
                    OpenTab(tab);
                    Set(desktop, "BrushRadius", 28f);
                    var expectedTool = tab == "M_PT" ? SurveyorEditorTool.Paint : SurveyorEditorTool.Raise;
                    var near = Sample(nearOffset, production);
                    var far = Sample(farOffset, production);
                    var oldFar = Sample(farOffset, TextureMinFilter.LinearMipmapLinear);
                    BindFilter(production);
                    RestoreTarget();
                    check($"{(tab == "M_PT" ? "Paint" : "Topology")} world brush stays visible at six times the camera distance",
                        Equals(Get(desktop, "Tool"), expectedTool) && production == TextureMinFilter.Linear &&
                        near.Bands == 32 && far.Bands == 32 && oldFar.Bands == 32 &&
                        far.Span > 0 && far.Span < near.Span && far.Peak >= near.Peak * .7f &&
                        far.Peak >= oldFar.Peak + 10 && far.Bright > oldFar.Bright,
                        $"radius=28, centre={centre}, offset={nearOffset}/{farOffset}, phase={clock.Elapsed.TotalSeconds * .4:0.000}, " +
                        $"viewport={size}, min={production}, (32 bands, peak, bright pixels, span) near={near}, far={far}, old far={oldFar}");
                }
            }
            finally
            {
                BindFilter(production);
                RestoreTarget();
                typeof(TrainzLabWindow).GetField("_surveyorBrushRay98", Members)!.SetValue(window, originalRay);
                if (clockRan) clock.Start();
                GL.DeleteFramebuffer(framebuffer);
                GL.DeleteTexture(color);
            }
            OpenTab("M_PT");
            Call(desktop, "SetTool", SurveyorEditorTool.Paint);
            Call(desktop, "SelectPaintAsset18", Paint);
            Set(desktop, "BrushRadius", 28f);
        }
        TapWorld(centre);
        var gnd = new SurveyorNativeGround(Native("route/mapfile.gnd"));
        check("Live paint writes the exact GND KUID", gnd.PaletteAt(board.X, board.Y).Contains(Paint), Get(desktop, "Status"));

        OpenTab("M_OB");
        Call(desktop, "SetTool", SurveyorEditorTool.Add);
        Call(desktop, "SelectAsset", Object);
        TapWorld(centre + Vector3.UnitX * 34);
        var obs = new SurveyorNativeRecords(Native("route/mapfile.obs"), 0, 9);
        check("Live object placement writes the exact OBS KUID", obs.Records.Any(r => r.Asset == Object), Get(desktop, "Status"));

        Call(window, "OpenSurveyorDeleteLayer96", desktop, editor);
        var occupiedLayerDialog = Get(window, "_svDialog96")!;
        var occupiedHidden = ((IEnumerable)Get(occupiedLayerDialog, "Hidden")!).Cast<string>().ToArray();
        var occupiedCommands = (IDictionary)Get(occupiedLayerDialog, "Commands")!;
        check("Occupied Layer Delete offers Merge without an empty-layer Yes",
            Call(editor, "LayerContainsAssets98", layer) is true && occupiedHidden.Contains("_YES") &&
            !occupiedHidden.Contains("MRGE") && occupiedCommands["MRGE"] is Action, string.Join(",", occupiedHidden));
        ((Action)occupiedCommands["MRGE"]!)();
        bool openedMerge = Get(window, "_svDialog96") is { } merge && !ReferenceEquals(merge, occupiedLayerDialog);
        Call(window, "CloseSurveyorDialog96", false);
        Call(window, "CloseSurveyorDialog96", false);
        check("Occupied layer Merge opens its destination dialog and cancel preserves the asset", openedMerge &&
            new SurveyorNativeRecords(Native("route/mapfile.obs"), 0, 9).Records.Any(row => row.Asset == Object), null);

        Call(desktop, "AddLayer96", "Batch empty layer", false);
        byte emptyLayer = (byte)Get(desktop, "ActiveLayer")!;
        Call(window, "OpenSurveyorDeleteLayer96", desktop, editor);
        var emptyDialog = Get(window, "_svDialog96")!;
        var emptyHidden = ((IEnumerable)Get(emptyDialog, "Hidden")!).Cast<string>().ToArray();
        var emptyCommands = (IDictionary)Get(emptyDialog, "Commands")!;
        bool mayDelete = emptyLayer != layer && Call(editor, "LayerContainsAssets98", emptyLayer) is false &&
            !emptyHidden.Contains("_YES") && emptyHidden.Contains("MRGE");
        if (mayDelete) ((Action)emptyCommands["_YES"]!)();
        check("Empty Layer Delete retains Yes and retires the empty layer when confirmed", mayDelete &&
            !((IEnumerable)Call(editor,"Layers", (byte)1)!).Cast<object>().Any(row => Equals(Get(row,"Slot"),emptyLayer)), emptyLayer);
        if (Get(window,"_svDialog96") is not null) Call(window, "CloseSurveyorDialog96", false);
        Pump(3);

        void AddLink(SurveyorNativeKuid key, float z)
        {
            uint Point(float x)
            {
                var point = SurveyorNativeCoordinate.FromLocal((short)board.X, (short)board.Y,
                    x - board.X * 720, -z - board.Y * 720, Height(x, z));
                return (uint)Call(editor, "CreateTrackPoint18", point, layer)!;
            }
            Call(editor, "BeginTrackStroke20", layer);
            uint start = Point(centre.X - 36), end = Point(centre.X + 36);
            Call(editor, "CreateTrackStretch20", start, end, key, layer, false, (byte)0, (byte)1, true);
            Call(editor, "EndStroke");
        }
        AddLink(Road, centre.Z - 26);
        AddLink(Rail, centre.Z + 26);
        var trk = new SurveyorNativeTrack(Native("route/mapfile.trk"));
        check("Published road stretch keeps the exact TRK KUID", trk.RawLinks.Count(r => r.Asset == Road) == 1, Get(desktop, "Status"));

        NativeEditorTrainKey93? wagonTrain = null;
        if (Environment.GetEnvironmentVariable("B98_PREPARED_VEHICLE_FIXTURE") is { Length: > 0 })
        {
            OpenTab("M_TN");
            var palette = ((IEnumerable<NativeTrainStock93>)Get(editor, "NativeStockPalette93")!).ToArray();
            var wagon = palette.Single(stock => stock.Vehicle.Resource == FreshWagon);
            check("Surveyor offers the donor-free wagon with its fresh original-format frame",
                wagon.Key.TrainId == 2 && wagon.Key.VehicleOrdinal == 0, wagon.FrameSha256);
            Call(editor, "RequireTrainRoute93");
            var binding = (NativeAuthoredRouteBinding)Get(editor, "_trainRoute93")!;
            int handle = checked((int)trk.RawLinks.Single(link => link.Asset == Rail).Id);
            if (!binding.Route.TryLength(handle, out float length))
                throw new InvalidDataException("The Surveyor fixture has no native rail length.");
            wagonTrain = (NativeEditorTrainKey93)Call(editor, "PlaceNativeStock93", wagon.Key,
                new NativeTrackCoordinate(handle, length * .50f, true), layer, false)!;
            var trains = (IEnumerable<NativeEditorTrain93>)Get(editor, "NativeTrains93")!;
            var first = trains.Single(train => train.Key == wagonTrain.Value).Vehicles.Single();
            var end = (NativeTrackCoordinate)Call(editor, "StockContactPlane98", first, true)!;
            var approach = NativeTrackTraversal.Advance(binding.Route, end, 2f);
            if (!approach.Completed) throw new InvalidDataException("The wagon has no route for the powered approach.");
            var templates = (IReadOnlyDictionary<string, QuickDriveVehicleTemplate>)Get(editor, "_trainModels93")!;
            var power = palette.First(stock => templates.TryGetValue($"{stock.Vehicle.Resource.User}:{stock.Vehicle.Resource.Content}", out var model) &&
                model.Spec.Powered && model.Offsets.FrontCoupler < length / 4 && model.Offsets.RearCoupler < length / 4);
            var coupled = (NativeEditorTrainKey93)Call(editor, "PlaceNativeStock93", power.Key, approach.Coordinate, layer, false)!;
            check("Surveyor places the fresh wagon and couples its powered test engine",
                coupled == wagonTrain && ((IEnumerable<NativeEditorTrain93>)Get(editor, "NativeTrains93")!)
                    .Single(train => train.Key == coupled).Vehicles.Count == 2, power.Vehicle.Name);
        }

        if (Environment.GetEnvironmentVariable("B98_CAPTURE_ROUTE_FRAMES") == "1")
            Call(window, "SaveScreenshot", Path.Combine(output, "surveyor.png"));
        if (Environment.GetEnvironmentVariable("B98_ENVIRONMENT_OWNERS_CHECK") == "1")
        {
            var authoring = Get(editor, "Authoring93")!;
            Call(window, "OpenOrRestoreSurveyorEnvironment97f4");
            var draft = Get(window, "_svDialog96") ?? throw new InvalidOperationException("Environment did not open.");
            ((IDictionary)Get(draft, "Values")!)["TIME"] = .375f;
            ((Action)((IDictionary)Get(draft, "Commands")!)["TIME:change"]!)();
            Call(window, "OpenOrRestoreSurveyorMiniMap98");
            var mapDialog = Get(window, "_svDialog96");
            Pump(3);
            check("Mini Map keeps the in-progress Environment preview reachable", mapDialog is not null &&
                !ReferenceEquals(mapDialog, draft) && ReferenceEquals(Get(window, "_svEnvironmentMinimized97f4"), draft) &&
                Get(authoring, "PreviewActive") is true, null);
            Call(window, "OpenOrRestoreSurveyorEnvironment97f4");
            check("Environment restores the same draft while Mini Map is minimized", ReferenceEquals(Get(window, "_svDialog96"), draft) &&
                ReferenceEquals(Get(window, "_svMiniMapMinimized98"), mapDialog) &&
                Equals(((IDictionary)Get(draft, "Values")!)["TIME"], .375f), null);
            Call(window, "CloseSurveyorDialog96", false);
            check("Canceling the restored Environment draft frees the save owner", Get(authoring, "PreviewActive") is false, null);
        }
        bool checkWorldOrigin = Environment.GetEnvironmentVariable("B98_SURVEYOR_ORIGIN_CHECK") == "1";
        byte[]? editedOriginConfig = null;
        const string originConfigMember = "route/config.chump";
        const double originLatitude = -(45d + 12.75d / 60d), originLongitude = -(120d + 30.25d / 60d);
        const float originAltitude = -32.125f;
        bool HasEditedOrigin(object? origin) => origin is not null &&
            Equals(Get(origin, "Latitude"), originLatitude) && Equals(Get(origin, "Longitude"), originLongitude) &&
            Equals(Get(origin, "Altitude"), originAltitude);
        bool DriverHasEditedOrigin() => Get(window, "_sim") is TrainSim sim &&
            HasEditedOrigin(Get(sim.WorldSettings, "AuthoredWorldOrigin98"));
        if (checkWorldOrigin)
        {
            var originalConfig = Native(originConfigMember);
            object ActiveDialog() => Get(window, "_svDialog96") ?? throw new InvalidOperationException("No active Surveyor dialog.");
            int Index(object dialog, string key)
            {
                var elements = ((IEnumerable)Get(Get(dialog, "Def")!, "Elements")!).Cast<object>().ToArray();
                int index = Array.FindIndex(elements, element => Equals(Get(element, "Key"), key));
                return index >= 0 ? index : throw new InvalidOperationException("Missing Surveyor dialog field: " + key);
            }
            void Press(object dialog, string key) => TapHost("editor-host:sv96dlg:b" + Index(dialog, key));
            object OpenOrigin()
            {
                Call(window, "OpenOrRestoreSurveyorEnvironment97f4");
                var environmentDialog = ActiveDialog();
                Press(environmentDialog, "TABL");
                Press(environmentDialog, "WOED");
                return ActiveDialog();
            }
            bool Selected(object dialog, string key) => ((IEnumerable)Get(dialog, "On")!).Cast<string>().Contains(key);
            bool HasValues(object dialog, params (string Field, string Value)[] values)
            {
                var fields = (IDictionary)Get(dialog, "Edit")!;
                return values.All(pair => fields[pair.Field] is NativeSettingsEditor entry && entry.Text == pair.Value);
            }
            var originDialog = OpenOrigin();
            bool initial = Selected(originDialog, "SOTH") && Selected(originDialog, "EAST") &&
                HasValues(originDialog, ("LATD", "27"), ("LATM", "28"), ("LNGD", "153"), ("LNGM", "2"), ("ALTD", "0"));
            Press(originDialog, "WEST");
            Press(originDialog, "RSET");
            check("The source World Origin opens from the route and Reset restores North and East",
                initial && Selected(originDialog, "NRTH") && Selected(originDialog, "EAST") &&
                HasValues(originDialog, ("LATD", "0"), ("LATM", "0"), ("LNGD", "0"), ("LNGM", "0"), ("ALTD", "0")), null);
            Press(originDialog, "CNCL");
            check("Cancelling World Origin Reset leaves the exact source config unchanged",
                Native(originConfigMember).AsSpan().SequenceEqual(originalConfig), null);

            originDialog = OpenOrigin();
            var editFields = (IDictionary)Get(originDialog, "Edit")!;
            void Enter(Keys key = Keys.Enter) => Call(window, "OnKeyDown", new KeyboardKeyEventArgs(key, 0, default, false));
            foreach (var (field, value) in new[] { ("LATD", "45"), ("LATM", "12.75"), ("LNGD", "120"), ("LNGM", "30.25"), ("ALTD", "-32.125") })
            {
                TapHost("editor-host:sv96dlg:e" + Index(originDialog, field));
                ((NativeSettingsEditor)editFields[field]!).Clear();
                if (Call(window, "HandleSurveyorText90", value) is not true)
                    throw new InvalidOperationException("World Origin text input lost focus: " + field);
                Enter();
                if (!ReferenceEquals(originDialog, ActiveDialog()) || Get(originDialog, "Focus") is not null)
                    throw new InvalidOperationException("A focused World Origin field did not consume Enter: " + field);
            }
            Press(originDialog, "SOTH");
            Press(originDialog, "WEST");
            Enter(Keys.KeyPadEnter);
            Pump(3);
            var renderer = Get(window, "_renderer")!;
            var liveSettings = Get(renderer, "_worldEnvironmentSettings111")!;
            editedOriginConfig = Native(originConfigMember);
            var native = new SurveyorNativeConfig(editedOriginConfig);
            check("World Origin confirmation updates the live Surveyor world and native config",
                Get(window, "_svDialog96") is null && HasEditedOrigin(Get(liveSettings, "AuthoredWorldOrigin98")) &&
                HasEditedOrigin(Call(native, "ReadWorldOrigin98")) && !editedOriginConfig.AsSpan().SequenceEqual(originalConfig), null);
            string manual = Call(window, "SaveSurveyorCopy98") as string ??
                throw new InvalidOperationException("Manual World Origin save refused: " + Message());
            byte[] published = File.ReadAllBytes(Path.Combine(manual, "native", originConfigMember));
            check("Manual Save writes the exact edited native World Origin config",
                published.AsSpan().SequenceEqual(editedOriginConfig), Convert.ToHexString(SHA256.HashData(published)));
        }
        check("Surveyor prepares a save for the new route", Call(editor, "PrepareSave") is not null, null);
        bool checkMapRetirement = Environment.GetEnvironmentVariable("B98_MINIMAP_RETIREMENT_CHECK") == "1";
        if (checkMapRetirement)
        {
            Call(window, "OpenOrRestoreSurveyorMiniMap98");
            Pump(4);
            check("Surveyor Mini Map draws terrain before F2", Get(window, "_svDialog96") is not null &&
                Get(window, "_svMinimapTiles96") is IDictionary { Count: > 0 }, null);
        }
        Call(window, "StartDriverFromSurveyor96");
        Until(() => Get(window, "_svDriverEnvelope98") is string || State() is "Driver" or "Paused");
        string envelope = Get(window, "_svDriverEnvelope98") as string ?? throw new InvalidOperationException("No F2 envelope. " + Message());
        byte[] Saved(string member) => File.ReadAllBytes(Path.Combine(envelope, "native", member));
        foreach (string member in new[] { "route/mapfile.gnd", "route/mapfile.obs", "route/mapfile.trk" })
        {
            byte[] saved = Saved(member);
            byte[] live = Native(member);
            if (member == "route/mapfile.gnd")
            {
                var liveBoard = SurveyorGndFast96.Read(live).Single();
                var pixels = (ushort[])Call(window,"RenderSurveyorMinimap96",live,liveBoard)!;
                live = SurveyorGndFast96.SetMinimap(live,liveBoard.X,liveBoard.Y,pixels);
            }
            check("F2 exports the exact native " + member + (member.EndsWith(".gnd") ? " with its refreshed minimap" : ""),
                saved.AsSpan().SequenceEqual(live), Convert.ToHexString(SHA256.HashData(saved)).ToLowerInvariant());
        }
        var routeConfig = new SurveyorNativeConfig(Saved("route/config.chump"));
        var profileConfig = new SurveyorNativeConfig(Saved("session/config.chump"));
        var routeKey = routeConfig.ReadKuid("kuid");
        var profileKey = profileConfig.ReadKuid("kuid");
        check("F2 envelope keeps its native map and profile link",
            routeKey != profileKey && profileConfig.ReadKuid("map-kuid") == routeKey,
            $"{routeKey}, {profileKey}");
        if (wagonTrain is { } placedWagon)
        {
            var bank = new NativeTrainAuthoringBank93(Saved(placedWagon.Session ? "session/profile.dat" : "route/mapfile.trc"), placedWagon.Session);
            var savedWagon = bank.Read().Single(train => train.Key == placedWagon);
            check("Surveyor saves the wagon's exact original KUID in its coupled native consist",
                savedWagon.Vehicles.Count == 2 && savedWagon.Vehicles.Count(vehicle => vehicle.Resource == FreshWagon) == 1,
                placedWagon);
        }
        Until(() => State() is "Driver" or "Paused" || State() == "Surveyor" && Get(window, "_svDriverPending96") is false);
        check("F2 opens the saved route in Driver", State() is "Driver" or "Paused", Message());
        if (checkWorldOrigin)
        {
            byte[] published = Saved(originConfigMember);
            check("F2 reopens the edited physical World Origin in Driver",
                editedOriginConfig is not null && published.AsSpan().SequenceEqual(editedOriginConfig) &&
                DriverHasEditedOrigin(), Convert.ToHexString(SHA256.HashData(published)));
        }
        if (checkMapRetirement)
            check("F2 retires the Surveyor Mini Map, cached tiles and desktop binding", Get(window, "_svDialog96") is null &&
                Get(window, "_svBound96") is null && Get(window, "_svMinimapTiles96") is IDictionary { Count: 0 }, null);
        var driver = (Scene)Get(window, "_scene")!;
        if (wagonTrain is not null)
        {
            string kuid = $"{FreshWagon.User}:{FreshWagon.Content}";
            var sim = (TrainSim)Get(window, "_sim")!;
            var train = sim.Trains.Single(row => row.Vehicles.Any(vehicle => vehicle.Spec.Traincar == kuid));
            var coilWagon = train.Vehicles.Single(vehicle => vehicle.Spec.Traincar == kuid);
            var animation = sim.VehicleAnimation(coilWagon);
            check("Driver loads the exact wagon mass, body and both bogeys",
                coilWagon.Spec.MassKg == 26800 && coilWagon.SourceParts.Count == 12 && coilWagon.SourceParts.Count(part => part.IsBogey) == 8 &&
                animation?.Bogies.Count == 2, new { coilWagon.Spec.MassKg, meshes = coilWagon.SourceParts.Count });
            if (State() == "Paused") Call(window, "ResumeShell", "Donor-free wagon driving check");
            double origin = train.Distance;
            bool applied = train.TryManualCommand(.4f, false, out string refusal);
            for (int i = 0; applied && i < 300 && Math.Abs(train.Distance - origin) < .5; i++) Pump(1, pollHost: false);
            check("The donor-free wagon travels in the live powered consist after F2",
                applied && Math.Abs(train.Distance - origin) >= .5 && Math.Abs(train.Speed) > .05f,
                new { travelled = train.Distance - origin, train.Speed, refusal });
            train.TryManualCommand(0, false, out _);
        }
        var ground = driver.Assets.Ground!;
        check("Driver draws the imported Paint texture",
            ground.Palette.Contains(paintTexture) &&
            ground.PaletteMaterials.Any(id => driver.Assets.Materials[id].Texture == paintTexture) &&
            driver.GroundArray is not null, paintTexture);
        var scenery = driver.Assets.NativeRemainingPlan93?.Scenery;
        check("Driver projects the exact imported scenery actor and mesh",
            scenery is not null && scenery.Actors.Values.Any(actor => actor.Actor.Resource == Object) &&
            scenery.Placements.Any(piece => driver.Assets.Meshes[piece.MeshId].Name.Contains("Local Fixture Violet Marker", StringComparison.Ordinal)),
            scenery?.Placements.Count);
        string roadWire = $"{Packed}:{Road.Content}";
        var roadMaterial = driver.Assets.SplineAssets[roadWire].Meshes
            .Select(piece => driver.Materials[driver.Assets.Meshes[piece.MeshId].MaterialId]).ToHashSet();
        var roadGeometry = driver.SplineStructureMeshes.Where(piece => roadMaterial.Contains(piece.Material)).ToArray();
        check("Driver builds the imported road",
            driver.Assets.SplineAssets[roadWire].Class == "road" &&
            driver.Assets.AuthoredRoute?.Links.Values.Any(link => link.Kuid == roadWire) == true &&
            roadGeometry.Any(piece => piece.Mesh.IndexCount > 0),
            $"{roadGeometry.Length} bent road draw meshes, {roadGeometry.Sum(piece => piece.Mesh.IndexCount)} indices");

        if (checkWorldOrigin)
        {
            for (int step = 0; step < 4 && Get(window, "_quickDriveTipOpen") is true; step++)
            { Call(window, "AcceptQuickDriveTip"); Pump(2); }
            if (Get(window, "_quickDriveOpen") is true && Get(window, "_quickDriveMinimized") is not true)
                Call(window, "CloseQuickDrive");
            if (Call(window, "SaveShellSession") is not true)
                throw new InvalidOperationException("Driver World Origin save refused: " + Message());
            Call(window, "PauseShell", "World Origin cold resume check");
            Call(window, "LoadShellSession");
            Until(() => Get(window, "_userResumeRowTask93") is null && Get(window, "_shellLoad") is null);
            check("Cold Driver resume rebinds the edited World Origin to a replacement scene",
                Get(window, "_lastShellRestoreSucceeded83") is true && !ReferenceEquals(driver, Get(window, "_scene")) &&
                DriverHasEditedOrigin(), Message());
        }

        Console.WriteLine($"Local add-on Surveyor, Save and Driver checks finished in {timer.Elapsed.TotalSeconds:F1}s.");
        if (Environment.GetEnvironmentVariable("B98_LOCAL_ADDON_ROUNDTRIP_ONLY") == "1") return;
        // The next scenario loads a different route. Give it its own bounded time budget.
        timer.Restart();
        Call(window, "ReturnToMenu");
        Until(() => State() == "MainMenu");
        var menu = Get(window, "_shellMenu")!;
        var routes = ((IEnumerable)Get(menu, "Routes")!).Cast<object>();
        var route = routes.Single(row => Equals(Get(row, "Id"), "british-midlands"));
        Call(window, "SelectBrowserRoute", route);
        var profiles = (IList)Get(window, "_shellSessions")!;
        var passenger = profiles.Cast<object>().Single(row => Equals(Get(row, "Name"), "Local Passenger Service"));
        Set(window, "_browserSession", passenger);
        var shellState = window.GetType().GetField("_shellState", Members)!.FieldType;
        Call(window, "SetShellState", Enum.Parse(shellState,"Sessions"), "Local Passenger Service review");
        Pump(4);
        Call(window, "LayoutShellControls");
        Call(window, "ShellSyntheticClick", "browser-edit");
        Until(() => State() == "Surveyor");
        Pump(8);
        var passengerEditor = Get(window, "_surveyorEditor90")!;
        var passengerDesktop = Get(window, "_surveyorDesktop90")!;
        Call(window, "OpenSurveyorFind96", passengerDesktop, passengerEditor);
        var dialog = Get(window, "_svDialog96")!;
        var lists = (IDictionary)Get(dialog, "Options")!;
        var current = (IDictionary)Get(dialog, "Choice")!;
        var commands = (IDictionary)Get(dialog, "Commands")!;
        current["TYPE"] = 4;
        ((Action)commands["TYPE:select"]!)();
        string[] vehicles = (string[])lists["LIST"]!;
        int car = Array.IndexOf(vehicles, "BR MK2 BFK 1");
        bool focused = false;
        if (car >= 0)
        {
            current["LIST"] = car;
            ((Action)commands["LIST:select"]!)();
            var expected = ((IEnumerable)Call(passengerEditor, "FindVehicleRows98")!).Cast<(string Name, Vector3 World)>()
                .First(row => row.Name == "BR MK2 BFK 1").World;
            var target = (Vector3)Get(Get(window,"_svRoam96")!, "DesiredGroundPivot")!;
            focused = Vector2.Distance(new(expected.X,expected.Z),new(target.X,target.Z)) < .02f;
        }
        check("Surveyor Find Vehicles targets the named trailing passenger coach", car >= 0 && focused, vehicles.Length);
        Call(window, "CloseSurveyorDialog96", false);
        Call(window, "StartDriverFromSurveyor96");
        Until(() => State() is "Driver" or "Paused" || State() == "Surveyor" && Get(window,"_svDriverPending96") is false);
        if (State() is not ("Driver" or "Paused")) throw new InvalidOperationException("Passenger Surveyor F2: " + Message());
        Pump(5);
        for (int step = 0; step < 4 && Get(window,"_quickDriveTipOpen") is true; step++)
        { Call(window,"AcceptQuickDriveTip"); Pump(2); }
        if (Get(window,"_quickDriveOpen") is true && Get(window,"_quickDriveMinimized") is not true)
            Call(window,"CloseQuickDrive");

        if (legacyImportBatch)
        {
            // Finish the authored Passenger Service introduction through its visible button.
            for (int page = 0; page < 4; page++)
            {
                Call(window, "LayoutShellControls");
                var accept = ((IEnumerable)Get(window, "_shellControls")!).Cast<object>().LastOrDefault(control =>
                    Get(control, "Id") is string id && id.StartsWith("session-browser83-", StringComparison.Ordinal) &&
                    id.Contains("-footer-", StringComparison.Ordinal) && Equals(Get(control, "Text"), "ok") &&
                    Get(control, "Enabled") is true);
                if (accept is null) break;
                TapHost((string)Get(accept, "Id")!);
            }
            Call(window, "SelectDriverCamera", "Chase view");
            var orbit = Get(window, "_orbitYaw");
            CompiledSessionEffectResult83 Map(bool show) => (CompiledSessionEffectResult83)Call(window,
                "ApplyCompiledPresentation83", new CompiledSessionEffectRequest83("ui-batch", 0, "ShowHideMinimap",
                    "ShowHideMinimap", JsonSerializer.SerializeToElement(new Dictionary<string, int[]>
                    { ["genericboolhandler.boolvalue"] = [show ? 1 : 0] }), CompiledSessionEffectKind83.Map))!;
            var opened = Map(true);
            bool visible = Get(window, "DriverMapVisible") is true && HostControl("map-options") is not null;
            var closed = Map(false);
            check("Authored map rule shows the live map and returns to the retained Chase camera",
                opened.Applied && visible && closed.Applied && Get(window, "DriverMapVisible") is false &&
                Equals(Get(window, "_driverCameraMode"), "Chase view") && Equals(Get(window, "_orbitYaw"), orbit), null);

            Call(window, "OpenQuickDriveOptions");
            Set(window, "_quickDriveTab", 5);
            var draft = (EnvironmentDraft92)Get(window, "_environmentDraft92")!;
            int original = draft.Minutes;
            string step = original % 60 < 59 ? "env-picker-more-1" : "env-picker-less-1";
            TapHost("env-time");
            Call(window, "CaptureUiReference74", "quickdrive-time-popup");
            TapHost(step);
            int provisional = draft.Minutes;
            TapHost("env-picker-close");
            check("Cancelling the new QuickDrive time popup discards the time without dirtying the calendar",
                provisional != original && draft.Minutes == original && !draft.CalendarChanged, new { original, provisional });
            TapHost("env-time");
            TapHost(step);
            TapHost("env-picker-ok");
            check("Accepting the new QuickDrive popup keeps the staged time",
                draft.Minutes == provisional && draft.CalendarChanged, draft.Minutes);
            Call(window, "CloseQuickDrive");
        }

        (bool Bar, bool Telemetry) ReadDriverPanels()
        {
            Call(window,"LayoutShellControls");
            var ids = ((IEnumerable)Get(window,"_shellControls")!).Cast<object>()
                .Select(control => (string)Get(control,"Id")!).ToHashSet(StringComparer.Ordinal);
            return (new[] { "hud-menu", "driver-pause", "hud-camera", "hud-quickdrive", "hud-tools", "hud-help" }.All(ids.Contains),
                Get(window,"DriverHudVisible") is true && Get(window,"DriverTelemetryDrawn") is not null);
        }
        var beforeRestore = ReadDriverPanels();
        var priorScene = Get(window,"_scene");
        if (Call(window,"SaveShellSession") is not true) throw new InvalidOperationException("Passenger Driver save: " + Message());
        Call(window,"PauseShell", "Default toolbar restore replay");
        Call(window,"LoadShellSession");
        Until(() => Get(window,"_userResumeRowTask93") is null && Get(window,"_shellLoad") is null);
        var firstRestore = ReadDriverPanels();
        Pump(12);
        var settledRestore = ReadDriverPanels();
        check("Ordinary F2 session restore keeps the toolbar and top-right telemetry on its first and settled frames",
            Get(window,"_lastShellRestoreSucceeded83") is true && !ReferenceEquals(priorScene,Get(window,"_scene")) &&
            beforeRestore == (true,true) && firstRestore == beforeRestore && settledRestore == beforeRestore,
            new { beforeRestore, firstRestore, settledRestore, state = State(), message = Message() });
    }

    static void CopyFixture(string source, string target)
    {
        foreach (string file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
        {
            if (Path.GetFileName(file) == "import.lock") continue;
            string path = Path.Combine(target, Path.GetRelativePath(source, file));
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.Copy(file, path);
        }
    }

    static void RenderOlderHighlandPreview(string assets, string output, Action<string, bool, object?> check,
        ref TrainzLabWindow? owned)
    {
        const string mapId = "highland-valley-industries-legacy";
        string directory = Path.Combine(assets, "maps", mapId);
        var terrain = NativeMapTerrainSource.Load(directory);
        check("Older Highland loads all pinned source Map tiles",
            terrain.Boards.Count == 18 && terrain.Boards.All(board => board.Rgb.Length == 64 * 64 * 3) &&
            terrain.SourceGndSha256 == "a8d5ab843e0ed5c62f9781334625b93b7be18fcad3cf6c260a78db72ddd7db71",
            new { boards = terrain.Boards.Count, terrain.ManifestSha256 });
        var keysMethod = typeof(NativeWorldEnvironment111).GetMethod("CloneAuthoredKeys97f11",
            BindingFlags.Static | BindingFlags.NonPublic)!;
        var keys = (float[][])keysMethod.Invoke(null, [mapId])!;
        byte[] sourceGround = File.ReadAllBytes(Path.Combine(directory, "native-source", "route", "mapfile.gnd"));
        byte[] keyWords = keys.SelectMany(row => row).SelectMany(value => BitConverter.GetBytes(value)).ToArray();
        check("Older Highland uses the seven original lighting rows",
            keys.Length == 7 && keyWords.AsSpan().SequenceEqual(sourceGround.AsSpan(396, 728)), keys.Length);
        var names = NativeMapNameSource.Load(directory);
        var camera = ((IEnumerable)Get(names, "LinesideCameras98")!).Cast<object>()
            .Single(value => Get(value, "Id") is uint id && id == 144);
        var eye = (Vector3)Get(camera, "RenderEye")!;
        var target = (Vector3)Get(camera, "RenderTarget")!;
        string view = FormattableString.Invariant($"{eye.X:R},{eye.Y:R},{eye.Z:R},{target.X:R},{target.Y:R},{target.Z:R}");
        string screenshot = Path.Combine(output, "older-highland-private-preview.png");
        var window = owned = new TrainzLabWindow(new EngineOptions
        {
            AssetsDir = assets, MapId = mapId, StateDir = Path.Combine(output, "older-highland-preview-state"),
            LogDir = Path.Combine(output, "older-highland-preview-logs"), ShellMode = false, Vm = false,
            ShellWidth = 1500, ShellHeight = 740, SmokeFrames = 12, CamSpec = view, ShotPath = screenshot
        });
        window.Title = "Older Highland private scene validation";
        window.Context.MakeCurrent();
        Call(window, "OnLoad");
        var scene = (Scene)Get(window, "_scene")!;
        int expectedPlacements = int.TryParse(Environment.GetEnvironmentVariable("B98_OLDER_HIGHLAND_EXPECTED_PLACEMENTS"),
            out int cataloguePlacements) ? cataloguePlacements : 1572;
        check("Older Highland's private scene loads the projected scenery and junction visuals",
            scene.Assets.MapId == mapId && scene.Assets.Placements.Count == expectedPlacements &&
            scene.JunctionVisualCount89 == 71 && scene.Consists.Count == 0,
            new { placements = scene.Assets.Placements.Count, junctions = scene.JunctionVisualCount89, trains = scene.Consists.Count });
        string installedTrackside = Path.Combine(directory, "catalogues", "installed-trackside-placements.json");
        if (Environment.GetEnvironmentVariable("B98_CHECK_IMPORTED_LIGHTS") == "1")
        {
            var lights = SceneLightingSystem.For(scene);
            using var inputs = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(directory, "catalogues", "signal-admission.json")));
            using var optical = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(assets, "lighting", "catalog.json")));
            var joins = inputs.RootElement.GetProperty("lightingJoins").EnumerateObject().ToArray();
            var definitions = optical.RootElement.GetProperty("signals");
            int actors = 0, emitted = 0, mistakes = 0;
            foreach (var join in joins.Where(j => j.Value.GetProperty("kuid").GetString() is "-12:24004" or "-12:24005"))
            {
                string kuid = join.Value.GetProperty("kuid").GetString()!;
                var definition = definitions.GetProperty(kuid);
                var info = new GslSignalInfo { Index=0, Kuid=kuid, Name="", Position=Vector3.Zero,
                    Edge=0, T=0, Facing=1, RecordIds=new[]{join.Name} };
                var placement = scene.Assets.Placements[join.Value.GetProperty("primary").GetInt32()];
                var model = Matrix4.CreateRotationY(MathHelper.DegreesToRadians(placement.YawDeg)) *
                    Matrix4.CreateTranslation(placement.Position);
                var draws = new List<SignalLampDraw>();
                foreach (var aspect in definition.GetProperty("aspects").EnumerateObject())
                {
                    var state = new GslSignalState { Index=0, Decided=true, Lit=true, State=int.Parse(aspect.Name) };
                    lights.Build(null, new[]{info}, new[]{state}, 0, draws);
                    var indices = aspect.Value.EnumerateArray().Select(v => v.GetInt32()).ToArray();
                    if (draws.Count != indices.Length) { mistakes++; continue; }
                    for (int i=0; i<indices.Length; i++)
                    {
                        var point = definition.GetProperty("lights").EnumerateArray()
                            .Single(v => v.GetProperty("index").GetInt32()==indices[i]);
                        var p = point.GetProperty("position");
                        var center = Vector3.TransformPosition(new Vector3(p[0].GetSingle(),p[1].GetSingle(),p[2].GetSingle()),model);
                        if ((draws[i].Center-center).Length > .001f ||
                            Path.GetFileName(draws[i].TexturePath) != Path.GetFileName(point.GetProperty("texture").GetString())) mistakes++;
                        emitted++;
                    }
                }
                lights.Build(null, new[]{info}, new[]{new GslSignalState { Index=0, Decided=true, Lit=false }}, 0, draws);
                if (draws.Count != 0) mistakes++;
                actors++;
            }
            check("Highland signal lights match their placed aspect textures, positions and dark state",
                actors == 185 && emitted > 0 && mistakes == 0, new {actors, emitted, mistakes});
        }
        if (File.Exists(installedTrackside))
        {
            using var source = JsonDocument.Parse(File.ReadAllBytes(installedTrackside));
            var rows = source.RootElement.GetProperty("placements").EnumerateArray().ToArray();
            var buffers = rows.Where(row => row.GetProperty("kuid").GetString() == "-1:110007:127").ToArray();
            check("Older Highland mounts every original rail-end buffer through the installed mesh pack",
                buffers.Length == 11 && buffers.All(row =>
                {
                    var placement = scene.Assets.Placements[row.GetProperty("index").GetInt32()];
                    var position = row.GetProperty("position");
                    return placement.SourceAttached && placement.Name == row.GetProperty("assetName").GetString() &&
                        placement.Position == new Vector3(position[0].GetSingle(), position[1].GetSingle(), position[2].GetSingle()) &&
                        BitConverter.SingleToUInt32Bits(placement.YawDeg) == BitConverter.SingleToUInt32Bits(row.GetProperty("yaw").GetSingle());
                }), new { buffers = buffers.Length, supplemental = rows.Length });
        }
        if (Environment.GetEnvironmentVariable("B98_SIGNAL_PROJECTION_DIR") is { } projectionDir)
        {
            using var source = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(directory, "source_scenery.json")));
            var owners = source.RootElement.GetProperty("records").EnumerateArray()
                .ToDictionary(row => row.GetProperty("recordId").GetInt32());
            foreach (string file in Directory.GetFiles(projectionDir, "mosignal-*.json").Order())
            {
                using var document = JsonDocument.Parse(File.ReadAllBytes(file));
                foreach (var pose in document.RootElement.GetProperty("mounts").EnumerateArray())
                {
                    int id = pose.GetProperty("actor").GetInt32();
                    var owner = owners[id];
                    var indices = owner.GetProperty("placementIndices").EnumerateArray().Select(i => i.GetInt32()).ToArray();
                    var p = pose.GetProperty("position");
                    var targetPosition = new Vector3(p[0].GetSingle(), p[1].GetSingle(), p[2].GetSingle());
                    check($"Highland signal actor {id} uses its source projection in the loaded scene",
                        owner.GetProperty("sourceKuid").GetString() == document.RootElement.GetProperty("kuid").GetString() &&
                        indices.Length > 0 && indices.All(i => scene.Assets.Placements[i].Position == targetPosition &&
                            BitConverter.SingleToUInt32Bits(scene.Assets.Placements[i].YawDeg) ==
                            BitConverter.SingleToUInt32Bits(pose.GetProperty("yaw").GetSingle())), indices.Length);
                }
            }
        }
        if (Environment.GetEnvironmentVariable("B98_CHECK_HIGHLAND_INDUSTRIES") == "1")
        {
            var loader = typeof(AssetLoader).Assembly.GetType("TrainzLab.Engine.NativeIndustrySource83", true)!;
            var catalogue = loader.GetMethod("Load", BindingFlags.NonPublic | BindingFlags.Static, [typeof(string)])!
                .Invoke(null, [directory])!;
            var loaded = ((IEnumerable)Get(catalogue, "Industries")!).Cast<object>().ToDictionary(row => (int)Get(row, "RecordId")!);
            foreach (var (id, kuid, trackCount, triggerCount) in new[] {
                (40, "316:27007", 2, 5), (135, "-3:10027", 4, 3), (136, "-3:10052", 1, 1) })
            {
                var industry = loaded[id];
                int tracks = ((IEnumerable)Get(industry, "AllTracks922")!).Cast<object>().Count();
                int triggers = ((IEnumerable)Get(industry, "Triggers")!).Cast<object>().Count();
                check($"Highland industry {id} loads its fixed tracks and triggers",
                    Equals(Get(industry, "Kuid"), kuid) && tracks == trackCount && triggers == triggerCount &&
                    Get(industry, "RuntimeUnavailable98") == null, new { tracks, triggers });
            }
        }
        var tables = scene.Turntables.Tables.Select(table => table.Record.Kuid).Order().ToArray();
        check("Older Highland's ordinary scene attaches both exact turntable decks",
            tables.SequenceEqual(new[] { "-1:100506", "-1:100568" }), tables);
        var frame = new FrameEventArgs(1d / 30d);
        for (int index = 0; index < 12; index++)
        {
            GLFW.PollEvents();
            Call(window, "OnUpdateFrame", frame);
            Call(window, "OnRenderFrame", frame);
        }
        check("Older Highland renders a frame from original lineside camera 144",
            File.Exists(screenshot) && new FileInfo(screenshot).Length > 4096, new { eye, target });
        window.Close();
        window.Dispose();
        owned = null;
    }

    static int Main(string[] args)
    {
        string output = args[1];
        string payload = Environment.GetEnvironmentVariable("BUILD93_PAYLOAD")
            ?? throw new InvalidOperationException("An explicit staged candidate is required.");
        string fixture = Environment.GetEnvironmentVariable("B98_LOCAL_ADDON_FIXTURE")
            ?? Path.GetFullPath("build98-delivery-20261124/r490-local-kuid-fixtures");
        string state = Path.Combine(output, "state");
        Directory.CreateDirectory(output);
        AppContext.SetData("APP_CONTEXT_BASE_DIRECTORY", payload + Path.DirectorySeparatorChar);
        TrainzLabWindow? window = null;
        Exception? failure = null;
        var checks = new List<(string Label, bool Ok, string? Detail)>();
        try
        {
            string inbox = Path.Combine(state, "UserData", "editing", "kuid-inbox");
            Directory.CreateDirectory(inbox);
            foreach (string name in new[] { "valid.tlkuid", "checksum.tlkuid" })
                File.Copy(Path.Combine(fixture, name), Path.Combine(inbox, name));
            if (Environment.GetEnvironmentVariable("B98_LEGACY_MAP_INBOX_FIXTURE") is { } legacy)
            {
                const string nativeMapInbox = "native-map-inbox";
                const string profileInbox = "partitioned-profile-inbox";
                var mapSource = Path.Combine(legacy, nativeMapInbox);
                if (Environment.GetEnvironmentVariable("B98_PREPARED_MAP_DROP_TEST") == "1")
                    CopyFixture(Directory.EnumerateDirectories(mapSource).Single(), Path.Combine(inbox, "prepared-map"));
                else
                    CopyFixture(mapSource, Path.Combine(state, "UserData", "editing", nativeMapInbox));
                CopyFixture(Path.Combine(legacy, profileInbox), Path.Combine(state, "UserData", "editing", profileInbox));
                if (Environment.GetEnvironmentVariable("B98_PREPARED_MAP_DROP_TEST") == "1")
                {
                    // The fixture instantiates the window directly, so run the normal pre-window startup admission here.
                    typeof(AssetLoader).GetMethod("ApplyDesktopLocalContentAtStartup98",
                        BindingFlags.NonPublic | BindingFlags.Static)!.Invoke(null,
                        [Path.Combine(payload, "TrainzResources"), state]);
                }
            }
            const string vehicle = "494602-100632-0";
            string prepared = Path.GetFullPath("build98-delivery-20261124/temporary-electric-test-r493/powered-state/UserData/local/vehicles/" + vehicle);
            CopyFixture(prepared, Path.Combine(state, "UserData", "local", "vehicles", vehicle));
            if (Environment.GetEnvironmentVariable("B98_PREPARED_VEHICLE_FIXTURE") is { Length: > 0 } freshWagon)
            {
                using var descriptor = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(freshWagon, "vehicle.json")));
                if (descriptor.RootElement.GetProperty("nativePlacement").GetString() != "queue-free/1" ||
                    descriptor.RootElement.TryGetProperty("donor", out _) || File.Exists(Path.Combine(freshWagon, "donor.trc")))
                    throw new InvalidDataException("The wagon fixture is not the donor-free vehicle package.");
                CopyFixture(freshWagon, Path.Combine(state, "UserData", "local", "vehicles", $"{FreshWagon.User}-{FreshWagon.Content}-1"));
            }
            DebugLog.Install();
            DebugLog.StartFile(Path.Combine(output, "logs"));
            if (Environment.GetEnvironmentVariable("B98_PRIVATE_ROUTES_ONLY") != "1")
                MainLoop(payload, state, output, (label, ok, detail) =>
            {
                checks.Add((label, ok, detail?.ToString()));
                Console.WriteLine($"{(ok ? "PASS" : "FAIL")} {label} {detail}");
            }, ref window);
            window?.Close();
            window?.Dispose();
            window = null;
            if (Environment.GetEnvironmentVariable("B98_OLDER_HIGHLAND_RENDER_FIXTURE") is { } olderHighland)
                RenderOlderHighlandPreview(olderHighland, output, (label, ok, detail) =>
                {
                    checks.Add((label, ok, detail?.ToString()));
                    Console.WriteLine($"{(ok ? "PASS" : "FAIL")} {label} {detail}");
                }, ref window);
            string northbay = Environment.GetEnvironmentVariable("B98_NORTHBAY_DRIVER_FIXTURE") ??
                Path.GetFullPath(Path.Combine(Path.GetDirectoryName(output)!, "..", "TrainsLabZ", "artifacts",
                    "build93-validation-20261109", "r532-northbay-private-targets"));
            string garratt = Environment.GetEnvironmentVariable("B98_GARRATT_PACKAGE") ??
                Path.Combine(Path.GetDirectoryName(output)!, "trainz22-route-dependencies-live98", "northbay-garratt-private",
                    "state", "UserData", "local", "vehicles", "44700-8442-7");
            Exception? northbayFailure = null;
            try
            {
                if (Environment.GetEnvironmentVariable("B98_STOCK_ONLY") != "1" &&
                    Environment.GetEnvironmentVariable("B98_HIGHLAND_ONLY") != "1")
                    Build98NorthbayDriverWindowProbe.Run(northbay, output, garratt);
            }
            catch (Exception error) { northbayFailure = error; }
            if (Environment.GetEnvironmentVariable("B98_STOCK_ONLY") != "1" &&
                Environment.GetEnvironmentVariable("B98_NORTHBAY_ONLY") != "1")
                Build98HighlandDriverWindowProbe.Run(Path.Combine(northbay, "TrainzResources"), output);
            if (northbayFailure is not null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(northbayFailure).Throw();
        }
        catch (Exception error)
        {
            failure = error;
            Console.WriteLine(error);
        }
        bool passed = failure is null && checks.All(check => check.Ok);
        File.WriteAllText(Path.Combine(output, "result.json"), JsonSerializer.Serialize(new
        {
            passed, checks = checks.Select(c => new { label = c.Label, ok = c.Ok, detail = c.Detail }),
            error = failure?.ToString()
        }, new JsonSerializerOptions { WriteIndented = true }));
        try { window?.Close(); } catch { }
        return passed ? 0 : 1;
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

    internal static void Run(string fixture, string output, string originalGarratt)
    {
        string assets = Path.Combine(fixture, "TrainzResources");
        string state = Path.Combine(output, "northbay-driver-state");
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
            Require(!Directory.Exists(state) && Hash(Path.Combine(originalGarratt, "vehicle.json")) == GarrattManifest,
                "Use a fresh isolated window state and the exact prepared original Garratt package.");
            string installed = Path.Combine(state, "UserData", "local", "vehicles", "44700-8442-7");
            string? package = Environment.GetEnvironmentVariable("B98_INSTALL_GARRATT_FROM_TLKUID");
            if (package is not null)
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
            window = new TrainzLabWindow(new EngineOptions
            {
                AssetsDir = assets, StateDir = state, LogDir = Path.Combine(output, "northbay-driver-logs"),
                ShellMode = true, ShellWidth = 1500, ShellHeight = 740, Vm = true, Hidden = FunctionalWindowLayout98.Enabled,
            });
            FunctionalWindowLayout98.Show(window);
            window.Context.MakeCurrent();
            Call(window, "OnLoad");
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

            Until("Main Menu Routes control", () => State() == "MainMenu" && Control("main-routes") is not null);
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

internal static class Build98HighlandDriverWindowProbe
{
    internal static void Run(string assets, string output)
    {
        const string Map = "highland-valley-industries-trs22";
        const string Route = "852338:100184:0";
        const BindingFlags Members = BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.Instance;
        string state = Path.Combine(output, "highland-driver-state");
        string map = Path.Combine(assets, "maps", Map, "manifest.json");
        string phase = "Verify isolated Highland fixture";
        var checks = new List<object>();
        TrainzLabWindow? window = null;
        try
        {
            using var declaration = JsonDocument.Parse(File.ReadAllBytes(map));
            Require(declaration.RootElement.GetProperty("routePreparationOnly98").GetBoolean() &&
                declaration.RootElement.GetProperty("sourceRoute").GetProperty("kuid").GetString() == Route &&
                declaration.RootElement.GetProperty("externalHighlandProceduralTrack98").GetProperty("nativeLayoutSha256").GetString() ==
                    "045479f397457f71789c42089d2d7fe35ba9d6d2a10c3dd0c3f830536ab75879" && !Directory.Exists(state),
                "Expected the exact private source route in a fresh test state.");

            phase = "Launch ordinary Main Menu";
            window = new TrainzLabWindow(new EngineOptions
            {
                AssetsDir = assets, StateDir = state, LogDir = Path.Combine(output, "highland-driver-logs"),
                ShellMode = true, ShellWidth = 1500, ShellHeight = 740, Vm = true, Hidden = FunctionalWindowLayout98.Enabled,
            });
            FunctionalWindowLayout98.Show(window);
            window.Context.MakeCurrent();
            Call(window, "OnLoad");
            if (FunctionalWindowLayout98.Enabled) Call(window, "ShellFocusChanged", true, false);
            Set(Get(window, "_shellSettings")!, "AutoPauseOnFocusLoss", false);
            var clock = Stopwatch.StartNew();
            var frame = new FrameEventArgs(1d / 30d);
            string State() => Get(window, "_shellState")?.ToString() ?? "";
            string Message() => Get(window, "_shellMessage")?.ToString() ?? "";
            void Pump()
            {
                if (clock.Elapsed.TotalSeconds > 220) throw new TimeoutException(phase + " timed out in " + State() + ". " + Message());
                GLFW.PollEvents();
                if (!FunctionalWindowLayout98.Enabled && !window.IsFocused) window.Focus();
                if (FunctionalWindowLayout98.Enabled && Get(window, "_shellFocus") is false)
                    Call(window, "ShellFocusChanged", true, false);
                Set(window, "_shellFocus", true);
                Call(window, "OnUpdateFrame", frame);
                Call(window, "OnRenderFrame", frame);
                if (State() == "Error" || Message().StartsWith("Load refused:", StringComparison.Ordinal))
                    throw new InvalidOperationException(phase + " refused. " + Message());
                if (State() == "Loading") Thread.Sleep(1);
            }
            void Until(string next, Func<bool> ready)
            {
                phase = next;
                while (!ready()) Pump();
            }
            object? Control(string id)
            {
                Call(window, "LayoutShellControls");
                return ((IEnumerable)Get(window, "_shellControls")!).Cast<object>().SingleOrDefault(row => Equals(Get(row, "Id"), id));
            }
            void Click(string id)
            {
                Require(Control(id) is { } control && Get(control, "Enabled") is true, "No enabled ordinary control " + id);
                Call(window, "ShellSyntheticClick", id);
            }
            void Check(string name, object detail)
            {
                checks.Add(new { name, detail });
                Console.WriteLine("PASS " + name);
            }
            (TrainSim World, Scene Scene, NativeNormalSession Native) Owners()
                => ((TrainSim)Get(window, "_sim")!, (Scene)Get(window, "_scene")!, (NativeNormalSession)Get(window, "_nativeSession")!);

            Until("Main Menu Routes control", () => State() == "MainMenu" && Control("main-routes") is not null);
            Click("main-routes");
            Until("Highland card in private Routes menu", () => State() == "Routes" && Control("route-" + Map) is not null);
            Click("route-" + Map);
            bool fromSessions = Environment.GetEnvironmentVariable("B98_IMPORT_FROM_SESSIONS") == "1";
            if (fromSessions)
            {
                Click("routes-sessions");
                Until("Highland Free Drive row in Sessions", () => State() == "Sessions" && Control("sessions-drive") is not null);
                Require(Get(window, "_browserSession") is ShellSession { Name: "Free Drive", RouteQuickDrive115: true, SourceIdentity: Route },
                    "Highland Sessions did not choose the playable route-only entry.");
                Click("sessions-drive");
            }
            else Click("routes-quick");
            Until("Ordinary Highland route-only Driver", () => State() is "Driver" or "Paused");
            if (State() == "Paused") Call(window, "ResumeShell", "Highland fixture DriverSetup");
            var (world, scene, session) = Owners();
            var route = scene.Assets.RouteQuickDrive115 ?? throw new InvalidDataException("Highland Quick Drive has no route-only context.");
            var host = (GslHost)Get(window, "_gslHost")!;
            Require(route.MapId == Map && route.RouteKuid == Route && scene.Assets.AuthoredSession is null &&
                Get(host, "CurrentSession") is null && Get(host, "Available") is true && Get(host, "IsInProcess83") is true &&
                world.NativeWorld is not null && ReferenceEquals(world, session.World), "Routes Quick Drive did not create the native Highland world.");
            Check(fromSessions ? "Highland launches from Sessions → Free Drive" : "Highland launches through Routes Quick Drive",
                new { route.MapId, route.RouteKuid, route.Hash });

            if (Environment.GetEnvironmentVariable("B98_HIGHLAND_SUPPORT_TOWERS") == "1")
            {
                string proof = Path.Combine(Path.GetDirectoryName(map)!, "external-highland-support-towers", "packed-owners.json");
                Require(Hash(proof) == "3e6f2d745d65560384fe91f62951b400c12b5b2767fb8f20cc2cb0acfac0b6f2",
                    "The verified original support tower poses changed.");
                using var source = JsonDocument.Parse(File.ReadAllBytes(proof));
                var towerRows = source.RootElement.EnumerateArray().ToArray();
                Require(scene.Assets.Placements.Count == 1161 && towerRows.Length == 6,
                    "Highland did not load all six towers after its original placement prefix.");
                for (int i = 0; i < towerRows.Length; i++)
                {
                    var words = towerRows[i].GetProperty("poseWords");
                    var position = new Vector3((short)words[0].GetUInt32() * 720f + BitConverter.UInt32BitsToSingle(words[1].GetUInt32()),
                        BitConverter.UInt32BitsToSingle(words[3].GetUInt32()),
                        -((short)(words[0].GetUInt32() >> 16) * 720f + BitConverter.UInt32BitsToSingle(words[2].GetUInt32())));
                    var first = scene.Assets.Placements[1149 + 2 * i];
                    var second = scene.Assets.Placements[1150 + 2 * i];
                    Require(first.Position == position && second.Position == position && first.MeshId != second.MeshId,
                        "The original support tower pose or part ownership differs.");
                }
                Check("Highland draws both material parts of all six towers at their saved positions", new { actors = towerRows.Length });
            }

            if (Environment.GetEnvironmentVariable("B98_HIGHLAND_LINKED_CARS") == "1")
            {
                phase = "Highland parked scenery day and night geometry";
                var parts = scene.Assets.Placements.Where(part =>
                    scene.Assets.Meshes[part.MeshId].Name.StartsWith("highland-linked-cars/", StringComparison.Ordinal)).ToArray();
                var meshes = parts.Select(part => part.MeshId).ToHashSet();
                var expansion = Get(scene.Assets, "HighlandStaticExpansion98") ?? throw new InvalidDataException("Highland scenery owner missing.");
                var night = ((IEnumerable<int>)Get(expansion, "NightMeshes")!).Count(meshes.Contains);
                Require(parts.Length == 60 && meshes.Count == 15 && night == 7,
                    "The ordinary Highland load did not admit the retained parked models and night variants.");
                Check("Highland loads the ordinary parked scenery and authored night variants", new { placements = parts.Length, meshes = meshes.Count, night });
            }

            var runtime = (CompiledSessionRuntime83?)Get(host, "DirectSessionRuntime83") ?? throw new InvalidDataException("Highland gameplay runtime is absent.");
            var setup = runtime.Sessions[route.RuntimeId].Rules.Values.Single(rule => rule.ClassName == "DriverSetupRule");
            Until("DriverSetup and exact C-41 pair", () =>
            {
                if (setup.State is CompiledSessionRuleState83.Refused or CompiledSessionRuleState83.Faulted)
                    throw new InvalidDataException("Highland DriverSetup refused. " + setup.LastError);
                return setup.State == CompiledSessionRuleState83.Ended && world.Trains.Count > 0;
            });
            var train = world.Trains.Single();
            var cars = train.Vehicles.ToArray();
            Require(cars.Select(car => car.Spec.Traincar).SequenceEqual(["43955:10150", "43955:10151"]) &&
                train.Driver?.VehicleKey == cars[0].SourceKey && Get(window, "_highlandStarterWorld98") is null,
                "DriverSetup did not admit the original C-41 and tender with its driver.");
            Check("DriverSetup places the exact C-41 and tender", new { vehicles = cars.Select(car => car.SourceKey).ToArray(),
                driver = train.Driver!.IdentityKey });
            for (int page = 0; page < 2 && Control("quick-tip-close") is not null; page++) Click("quick-tip-close");

            if (Environment.GetEnvironmentVariable("B98_IMPORTED_TRACKSIDE") == "1")
            {
                phase = "Highland authored trackside models and names";
                var overlay = (JunctionOverlay)Get(window, "_junctionOverlay")!;
                var network = (TrackNetwork)Get(window, "_network")!;
                overlay.MapNames(network);
                var names = NativeMapNameSource.Load(Path.GetDirectoryName(map)!);
                var mapped = overlay.Named.Where(lever => lever.MappedVertex >= 0).ToArray();
                Require(mapped.Length == 70 && mapped.All(lever => lever.SourceRecordId89 is uint identity &&
                    names.TryActor("route:native:route:" + identity, out var source) &&
                    overlay.NameAt(lever.MappedVertex) == (source.AuthoredName.Length == 0 ? "Unnamed junction" : source.AuthoredName)),
                    "The live Highland junction display did not bind all exact source names.");
                Check("Highland maps 50 saved junction names and 20 Unnamed junction captions",
                    new { total = mapped.Length, unnamed = mapped.Count(lever => lever.Name == "Unnamed junction") });
                int placements = scene.Assets.Placements.Count(part => part.SourceAttached &&
                    scene.Assets.Meshes[part.MeshId].Name.StartsWith("highland-trackside/", StringComparison.Ordinal));
                Require(placements == 764, "Highland trackside visual placements were not installed: " + placements);
                Pump();
                if (Environment.GetEnvironmentVariable("B98_EXPECT_HIGHLAND_LAMPS") == "1")
                {
                    for (int i = 0; i < 60 && SceneLightingSystem.For(scene).SignalLightsLastFrame == 0; i++) Pump();
                    Require(SceneLightingSystem.For(scene).SignalLightsLastFrame > 0, "The Highland searchlight renderer emitted no active lamp.");
                }
                Check("Highland draws the original bank for 202 signals and 88 trackside objects",
                    new { placements, signalLights = SceneLightingSystem.For(scene).SignalLightsLastFrame });

                phase = "C-41 headlight HUD cycle";
                var levels = new List<(bool Power, int Draws)>();
                for (int i = 0; i < 3; i++)
                {
                    Click("hud-lights");
                    Pump();
                    levels.Add((cars[0].HeadlightPower, SceneLightingSystem.For(scene).HeadlightsLastFrame));
                }
                Require(levels.Count(level => level == (false, 0)) == 1 && levels.Count(level => level == (true, 1)) == 2,
                    "The C-41 drawn headlight did not follow Off/Low/High: " + string.Join(", ", levels));
                Check("C-41 HUD cycles its authored lamp Off, Low and High", levels.Select(level => new { level.Power, level.Draws }));
            }

            void Move(TrainVehicle lead, string label)
            {
                Until("Enable manual Driver controls " + label, () => Get(window, "PlayerDrivingInputAllowed93") is true &&
                    Control("hud-dcc") is { } dcc && Get(dcc, "Enabled") is true);
                var before = lead.SourceGeometry?.Coordinate ?? throw new InvalidDataException("C-41 has no saved track coordinate.");
                Call(window, "SetDriverDcc", .4f);
                Require(Get(window, "_driverDcc") is float command && command == .4f, "Driver refused the C-41 DCC command.");
                bool Moved() => lead.SourceGeometry?.Coordinate is { } active &&
                    (active.Edge != before.Edge || MathF.Abs(active.Distance - before.Distance) >= .25f);
                for (int i = 0; i < 300 && !Moved(); i++) Pump();
                Require(Moved(), "The C-41 did not move at least 0.25 m via normal DCC within ten simulated seconds.");
                Call(window, "SetDriverDcc", 0f);
                Check("Normal Driver DCC moves the C-41 " + label, new { before, after = lead.SourceGeometry!.Coordinate });
            }
            Move(cars[0], "before Save Game");

            if (Environment.GetEnvironmentVariable("B98_IMPORTED_TRACKSIDE") == "1")
            {
                var audio = (AudioEngine)Get(window, "_audio")!;
                Require(audio.ResolveEngineTagForTraincar("43955:10150") == "highland_c41" &&
                    audio.ResolveEngineTagForTraincar("523:10070") == "pb15" &&
                    audio.ResolveBellForTraincar83("43955:10150") == "local_bell_43955_10150",
                    "C-41 or Big Boy did not resolve its intended audio bank.");
                bool BellVoice() => audio.LiveVoices().Any(voice => voice.Looping && voice.Gain > 0 &&
                    voice.Tag?.StartsWith("native-bell:car:", StringComparison.Ordinal) == true);
                bool WhistleVoice() => audio.LiveVoices().Any(voice => voice.Looping && voice.Gain > 0 &&
                    voice.Tag?.Contains("horn", StringComparison.OrdinalIgnoreCase) == true && voice.Tag.EndsWith(":loop", StringComparison.Ordinal));
                Require(audio.Enabled, "The assembled audio check requires an active OpenAL device.");
                Click("hud-bell");
                Until("C-41 bell is audible from the Driver button", BellVoice);
                Click("hud-bell");
                Until("C-41 bell fades on release", () => !BellVoice());
                if (Call(window, "HornDownSelectedNativeRoute") is not true) Call(window, "HornDown", train);
                Until("C-41 whistle transitions from the attack into the sustain", WhistleVoice);
                for (int i = 0; i < 45; i++) Pump();
                Require(WhistleVoice(), "C-41 sustain stopped while the whistle remained held.");
                Call(window, "HornUp", false);
                Until("C-41 held whistle fades after key release", () => !WhistleVoice());
                Check("C-41 plays its original bell and keeps the whistle audible while held", new { audio.Enabled, heldSustainFrames = 45 });
            }

            bool checkCab = Environment.GetEnvironmentVariable("B98_IMPORTED_STEAM_CAB") == "1";
            if (Environment.GetEnvironmentVariable("B98_CAPTURE_ROUTE_FRAMES") == "1")
                Call(window, "SaveScreenshot", Path.Combine(output, "highland-driver.png"));
            const string interior = "523:55901";
            bool CabDrawn(Scene currentScene, TrainVehicle owner) => window.InteriorCameraActive &&
                window.InteriorCameraKuid == interior && currentScene.CabFor(interior)?.Visible == true &&
                ReferenceEquals(currentScene.CurrentCabView?.Controls?.Vehicle, owner);
            if (checkCab)
            {
                Click("hud-camera");
                Until("Highland Driver Camera views menu", () => Control("hud-view-0") is not null);
                Click("hud-view-0");
                Until("C-41 interior draws with its bound controls", () => CabDrawn(scene, cars[0]));
                Check("Camera views opens the C-41's source interior", new { interior, vehicle = cars[0].SourceKey });
            }

            phase = "Save through ordinary Driver Save Game";
            Call(window, "PauseShell", "Highland native checkpoint");
            Click("hud-menu");
            Until("Ordinary Driver dropdown", () => Control("hud-menu-save") is not null);
            Click("hud-menu-save");
            Until("Driver save-name dialog", () => Control("save-name-accept") is not null);
            string save = (string)Get(window, "ShellSavePath")!;
            Require(!Path.GetRelativePath(state, save).StartsWith("..", StringComparison.Ordinal) && !File.Exists(save),
                "The Save Game path leaves the isolated test state or already exists.");
            var poses = cars.Select(car => car.Pose).ToArray();
            var coordinates = cars.Select(car => car.SourceGeometry?.Coordinate).ToArray();
            var keys = cars.Select(car => car.SourceKey).ToArray();
            string driver = train.Driver!.IdentityKey;
            Click("save-name-accept");
            Until("Native Save Game published", () => File.Exists(save) && Message() == "Session saved.");
            var saved = SnapshotStore.Load(save, out string error) ?? throw new InvalidDataException(error);
            Require(saved.Identity.RouteQuickDrive115?.Hash == route.Hash && saved.Identity.SessionKuid is null &&
                saved.VmStatics is not null && saved.Native?.World.TrackGraph is not null, "Save Game lost the Highland native continuation.");
            string hash = Hash(save);
            Check("Save Game writes the Highland route and native continuation", new { sha256 = hash });

            Call(window, "ReturnToMenu");
            Until("Main Menu Saved Sessions control", () => State() == "MainMenu" && Control("main-saved") is not null);
            Click("main-saved");
            Until("Isolated saved session row", () => Control("saved-row-0") is not null);
            Click("saved-row-0");
            Click("saved-resume");
            Until("Cold Saved Sessions restore in a replacement world", () => State() == "Paused" && Get(window, "_lastShellRestoreSucceeded83") is true &&
                Get(window, "_sim") is TrainSim next && !ReferenceEquals(next, world));
            Require(Get(window, "_nativeSession") is NativeNormalSession, "The restored window refused its native session. " + Message());
            var (restored, restoredScene, restoredSession) = Owners();
            var restoredTrain = restored.Trains.Single();
            var restoredCars = restoredTrain.Vehicles.ToArray();
            Require(restoredSession.Origin == NativeNormalSessionOrigin.Restored && restoredScene.Assets.RouteQuickDrive115?.Hash == route.Hash &&
                restoredCars.Select(car => car.SourceKey).SequenceEqual(keys) && restoredCars.Select(car => car.Pose).SequenceEqual(poses) &&
                restoredCars.Select(car => car.SourceGeometry?.Coordinate).SequenceEqual(coordinates) && restoredTrain.Driver?.IdentityKey == driver &&
                Get(window, "_highlandStarterWorld98") is null && Hash(save) == hash,
                "Saved Sessions changed the pair, saved rail pose, crew, or saved bytes.");
            Check("Saved Sessions restores the C-41 and tender", new { vehicles = keys, driver, sha256 = hash });
            Call(window, "ResumeShell", "Highland resumed driving check");
            if (checkCab)
            {
                Until("Resumed C-41 interior draws with its restored controls", () => CabDrawn(restoredScene, restoredCars[0]));
                Check("C-41 interior and controls survive cold Resume", new { interior, vehicle = restoredCars[0].SourceKey });
                Click("hud-camera");
                Until("Highland Camera views after Resume", () => Control("hud-view-1") is not null);
                Click("hud-view-1");
            }
            Move(restoredCars[0], "after Resume");
            if (Environment.GetEnvironmentVariable("B98_HIGHLAND_REVIEW_EDITOR") == "1")
            {
                Call(window, "ReturnToMenu");
                Until("Main Menu before Highland editor intake", () => State() == "MainMenu" && Control("main-routes") is not null);
                Click("main-routes");
                Until("Highland browser for the exact authored editor profile", () => State() == "Routes" &&
                    Control("route-" + Map) is not null);
                Click("route-" + Map);
                bool normalEditorMenu = Environment.GetEnvironmentVariable("B98_HIGHLAND_REVIEW_MENU") == "1";
                phase = "Normal Surveyor intake with the reviewed Highland descriptor";
                if (normalEditorMenu)
                {
                    Click("browser-edit");
                    Until("Highland Edit Route begins the source load", () => State() is "Loading" or "Surveyor" ||
                        Message().StartsWith("Editor entry refused:", StringComparison.Ordinal));
                }
                else
                {
                    var authoredEditorProfile = new ShellSession
                    {
                        Id = "852338-100185", RouteId = Map, Name = "Steaming Chips",
                        SourceIdentity = "852338:100185:0", AuthoredProfileId = "852338-100185", Kind = "authored-profile",
                    };
                    Call(window, "BeginSurveyorSource98", true, authoredEditorProfile);
                }
                Require(State() is "Loading" or "Surveyor", "Highland editor intake stopped. " + Message());
                Until("Highland Surveyor renders its original route", () => State() == "Surveyor");
                Pump();
                var editor = (SurveyorEditorSession)Get(window, "_surveyorEditor90")!;
                var savePlan = editor.PrepareSave();
                Require(savePlan.RouteId == new SurveyorNativeKuid(100184, 852338) &&
                    savePlan.SessionId == new SurveyorNativeKuid(100185, 852338),
                    "The normal Surveyor owner lost the authored Highland IDs.");
                if (Environment.GetEnvironmentVariable("B98_HIGHLAND_REVIEW_SOUND") == "1")
                {
                    var environment = Get(window, "_surveyorEnvironment28") ??
                        throw new InvalidOperationException("Highland editor environment missing.");
                    var status = Get(environment, "Status28") ?? throw new InvalidOperationException("Highland editor sound status missing.");
                    Require(Get(status, "SoundOwners") is int soundOwners && soundOwners == 49,
                        "The normal Highland editor did not bind all 49 original scenery sound owners.");
                    Check("Highland Surveyor binds all 49 original scenery sound owners", new { owners = Get(status, "SoundOwners") });
                }
                if (Environment.GetEnvironmentVariable("B98_HIGHLAND_REVIEW_ROSTER") == "1")
                {
                    var preview = (NativeVehicleSceneProjection93)Get(editor, "SurveyorTrainProjection98")!;
                    var actualEditorScene = (Scene)Get(window, "_scene")!;
                    Require(preview.Members.Count == 45 && preview.Consists.Count == 5 &&
                        actualEditorScene.Consists.Count == 5 && actualEditorScene.ViewerSim?.Trains.Sum(t => t.Vehicles.Count) == 45,
                        "The live Highland editor did not publish all 45 authored train previews.");
                    Check("Highland Surveyor publishes the actual five-consist roster", new { vehicles = preview.Members.Count });
                }
                GL.ReadBuffer(ReadBufferMode.Front);
                try { Call(window, "SaveScreenshot", Path.Combine(output, "highland-surveyor.png")); }
                finally { GL.ReadBuffer(ReadBufferMode.Back); }
                Check("Normal Surveyor draws the Highland route and prepares its original save", new { savePlan.RouteId, savePlan.SessionId });
                if (Environment.GetEnvironmentVariable("B98_HIGHLAND_REVIEW_SAVE") == "1")
                {
                    phase = "Highland edits the original route layer and junction, then saves";
                    var originalBundle = editor.SnapshotBundle();
                    var originalTrack = originalBundle.OriginalFile("route/mapfile.trk");
                    var originalProfile = originalBundle.OriginalFile("session/profile.dat");
                    using var endpointSource = ReadHighlandEndpointSource98(output);
                    if (endpointSource is not null)
                    {
                        phase = "Highland holds, cancels, commits and replays spline endpoint edits";
                        var source = endpointSource.RootElement;
                        var isolated = source.GetProperty("proposedGeometry")[0];
                        var connected = source.GetProperty("proposedGeometry")[1];
                        var overlap = source.GetProperty("overlappingMoves");
                        var original = editor.CurrentSource20;
                        if (Environment.GetEnvironmentVariable("B98_HIGHLAND_POINTER_MOVE") == "1")
                        {
                            var desktop = Get(window, "_surveyorDesktop90")!;
                            var router = Get(window, "_pointerRouter")!;
                            var queue = (QueuedPointerInput)Get(router, "PlatformInput")!;
                            Set(router, "FixtureMode", false);
                            float Scale() => (float)Get(Get(window, "_ui")!, "Scale")!;
                            int contact = 1;
                            double pointerTime = 0;
                            void Touch(PlatformPointerPhase action, Vector2 pixel)
                            {
                                queue.Enqueue(new PlatformPointerSample(action, pixel.X, pixel.Y, contact,
                                    PlatformPointerKind.Touch, PlatformPointerButton.Primary, 1f, pointerTime += .016));
                                Pump();
                                Pump();
                            }
                            void SelectTool(string prefix)
                            {
                                Call(window, "LayoutShellControls");
                                var controls = ((IEnumerable)Get(desktop, "_controls")!).Cast<object>();
                                var control = controls.LastOrDefault(item => ((string)Get(item, "Id")!).StartsWith(prefix, StringComparison.Ordinal)) ??
                                    throw new InvalidOperationException("Missing ordinary Highland Surveyor tool " + prefix);
                                if (Get(control, "Selected") is true) return;
                                Vector2 pixel = Scale() * new Vector2((float)Get(control, "X")! + (float)Get(control, "Width")! / 2,
                                    (float)Get(control, "Y")! + (float)Get(control, "Height")! / 2);
                                contact++;
                                Touch(PlatformPointerPhase.Down, pixel);
                                Touch(PlatformPointerPhase.Up, pixel);
                            }
                            SelectTool("sv93-tab:M_TK");
                            Until("Highland track drawer settles", () => Get(desktop, "DrawerSettled98") is true);
                            SelectTool("sv93:TSPL:");
                            SelectTool("sv93:TMOV:");
                            var eligible = source.GetProperty("eligibleKnots").EnumerateObject().Select(row => uint.Parse(row.Name)).ToHashSet();
                            var ring = editor.CaptureSplineControls93().Where(row => row.Rail && eligible.Contains(row.Id) &&
                                    original.Points[row.Id].X is > 10f and < 710f && original.Points[row.Id].Y is > 10f and < 710f &&
                                    original.Links.Values.Count(link => link.Start == row.Id || link.End == row.Id) == 2 &&
                                    Call(editor, "SplineKnotMatchesScope98", row.Id, true) is true)
                                .OrderBy(row => row.Id).First();
                            uint point = ring.Id;
                            var oldPoint = original.Points[point];
                            var center = new Vector3((float)ring.X, (float)Get(ring, "RingHeight98")!, (float)ring.Z);
                            Call(window, "TeleportCamera", center, new Vector3(0, 18f, 13f));
                            for (int sample = 0; sample < 5; sample++) Pump();
                            Vector2 Pixel(Vector3 world) => ((Vector2?)Call(window, "ProjectSurveyorUi96", world) ??
                                throw new InvalidOperationException("The original Highland endpoint is outside the viewport.")) * Scale();
                            Vector2 start = Pixel(center), target = Pixel(center + new Vector3(2.5f, 0, 1.5f));
                            contact++;
                            Touch(PlatformPointerPhase.Down, start);
                            Touch(PlatformPointerPhase.Move, target);
                            var held = editor.CurrentSource20;
                            Require(editor.InStroke && held.Points[point] != oldPoint && held.Points[point].ZBits == oldPoint.ZBits &&
                                held.Points.All(row => row.Key == point || row.Value == original.Points[row.Key]),
                                "The real Highland gesture did not move just the picked endpoint. " + Get(desktop, "Status"));
                            GL.ReadBuffer(ReadBufferMode.Front);
                            try { Call(window, "SaveScreenshot", Path.Combine(output, "highland-surveyor-held-endpoint.png")); }
                            finally { GL.ReadBuffer(ReadBufferMode.Back); }
                            Touch(PlatformPointerPhase.Up, target + new Vector2(3, 3));
                            Require(!editor.InStroke && editor.CurrentSource20.Points[point] == held.Points[point],
                                "The release coordinate replaced the accepted held position.");
                            editor.Undo();
                            Require(editor.CurrentSource20.Points[point] == oldPoint, "Undo did not restore the selected knot.");
                            Check("Highland touch moves the selected knot with the normal Move tool before release", new { point, oldPoint, moved = held.Points[point] });
                        }
                        void Hold(JsonElement row)
                        {
                            uint point = row.GetProperty("point").GetUInt32();
                            uint sector = row.GetProperty("sector").GetUInt32();
                            byte[] xyz = Convert.FromHexString(row.GetProperty("proposedCoordinate").GetString()!);
                            var target = SurveyorNativeCoordinate.FromLocal((short)sector, (short)(sector >> 16),
                                BitConverter.ToSingle(xyz, 0), BitConverter.ToSingle(xyz, 4), BitConverter.ToSingle(xyz, 8));
                            Require(Call(editor, "TryBeginHighlandEndpointStroke98", point, (byte)0) is true,
                                "The original Highland Move stroke was not admitted.");
                            Call(editor, "MovePointInStroke96", point, target);
                            Call(editor, "FlushSplineMovePublication98", false);
                            Pump();
                            Require(editor.CurrentSource20.Points[point] == target,
                                "The actual held editor world did not publish the chosen endpoint.");
                        }
                        Hold(isolated);
                        CompareHighlandEndpointCurves98(editor, isolated, "proposed");
                        uint far = isolated.GetProperty("unchangedFarKnots")[0].GetUInt32();
                        Require(editor.CurrentSource20.Points[far] == original.Points[far], "The held point moved its opposite knot.");
                        editor.CancelStroke();
                        CompareHighlandEndpointCurves98(editor, isolated, "before");
                        Check("Highland held Move refits one endpoint and Cancel restores the exact original curve", new { far });

                        Hold(connected);
                        CompareHighlandEndpointCurves98(editor, connected, "proposed");
                        editor.EndStroke();
                        Hold(overlap.GetProperty("moves")[1]);
                        CompareHighlandEndpointCurves98(editor, overlap, "proposed");
                        editor.EndStroke();
                        editor.Undo();
                        CompareHighlandEndpointCurves98(editor, connected, "proposed");
                        editor.Redo();
                        CompareHighlandEndpointCurves98(editor, overlap, "proposed");
                        Check("Two overlapping Highland endpoint edits refit the five exact connected curves through Undo and Redo",
                            new { handles = overlap.GetProperty("affected").EnumerateArray().Select(row => row.GetUInt32()).ToArray() });
                    }
                    phase = "Highland writes and reads the source-backed authoring save";
                    editor.RenameLayer(0, System.Text.Encoding.UTF8.GetBytes("Highland review\0"));
                    Require(Call(editor, "CycleJunctionBranch28", new SurveyorActorKey(false, 2)) is true &&
                        editor.HasUnsavedChanges, "The original layer rename or junction edit did not enter the live journal.");
                    bool moveRoster = Environment.GetEnvironmentVariable("B98_HIGHLAND_REVIEW_ROSTER") == "1";
                    if (moveRoster)
                        Require(Call(editor, "MoveHighlandTrainAlongSource98", new NativeEditorTrainKey93(true, 5), 1f) is true,
                            "Highland’s live roster did not accept the verified one-metre shift.");
                    string folder = Path.Combine(output, "highland-surveyor-saved-review");
                    _ = editor.SaveNewDirectory(folder);
                    var opened = SurveyorAuthoringStore93.Open(folder);
                    var document = new SurveyorNativeLayers(File.ReadAllBytes(Path.Combine(folder, "native", "route", "mapfile.lyr")), 1);
                    Require(opened.HighlandJunctions98?.Route.SingleOrDefault()?.Actor == 2 &&
                        (!moveRoster || opened.HighlandRoster98?.Moves.SingleOrDefault()?.Manager == 5) &&
                        document.Layers.Single().NameBytes.AsSpan().SequenceEqual(System.Text.Encoding.UTF8.GetBytes("Highland review\0")) &&
                        File.ReadAllBytes(Path.Combine(folder, "native", "route", "mapfile.trk")).AsSpan().SequenceEqual(originalTrack) &&
                        File.ReadAllBytes(Path.Combine(folder, "native", "session", "profile.dat")).AsSpan().SequenceEqual(originalProfile),
                        "Highland's live Save did not reopen with its original banks and edits.");
                    Check("Highland saves a live layer rename and original junction change", new { folder });
                    if (normalEditorMenu)
                    {
                        phase = "Highland reopens the exact saved editor through a replacement scene";
                        string reopen = Environment.GetEnvironmentVariable("B98_HIGHLAND_PRIOR_SAVE") ?? folder;
                        Call(window, "ReopenSurveyorBundle90", reopen);
                        Until(phase, () => State() == "Surveyor" &&
                            Get(window, "_surveyorEditor90") is SurveyorEditorSession openedEditor &&
                            !ReferenceEquals(openedEditor, editor));
                        var cold = (SurveyorEditorSession)Get(window, "_surveyorEditor90")!;
                        var coldSnapshot = cold.Authoring93.Snapshot();
                        Require(coldSnapshot.HighlandJunctions98?.Route.SingleOrDefault()?.Actor == 2 &&
                            (!moveRoster || coldSnapshot.HighlandRoster98?.Moves.SingleOrDefault()?.Manager == 5) &&
                            cold.SnapshotBundle().RouteLayers.Layers.Single().NameBytes.AsSpan()
                                .SequenceEqual(System.Text.Encoding.UTF8.GetBytes("Highland review\0")),
                            "Cold Surveyor reopen lost a saved Highland edit.");
                        if (endpointSource is not null)
                        {
                            CompareHighlandEndpointCurves98(cold, endpointSource.RootElement.GetProperty("overlappingMoves"), "proposed");
                            Check("Highland reopens both edited endpoints and their five exact curves from Save", new { reopen });
                        }
                        Check("Highland cold Surveyor reopen retains the real layer, junction and roster edits", new { folder, reopen });
                        if (Environment.GetEnvironmentVariable("B98_HIGHLAND_REVIEW_F2") == "1")
                        {
                            phase = "Open the saved Highland edit in Driver via Surveyor F2";
                            Click("editor-host:sv93-driver");
                            Until(phase, () => State() is "Driver" or "Paused" ||
                                State() == "Surveyor" && Get(window, "_svDriverPending96") is false);
                            Require(State() is "Driver" or "Paused", State() + ": " + Message());
                            var (savedWorld, savedScene, _) = Owners();
                            Require(savedWorld.Trains.Sum(train => train.Vehicles.Count) == 45,
                                "Driver did not reopen the edited Highland route and its complete authored roster.");
                            Check("Highland F2 opens the edited route and its 45 vehicles in Driver", new { savedScene.Assets.MapId });
                        }
                    }
                }
            }
            Write(true, null);
        }
        catch (Exception error)
        {
            Write(false, error.ToString());
            if (window is not null)
            {
                try
                {
                    GL.ReadBuffer(ReadBufferMode.Front);
                    Call(window, "SaveScreenshot", Path.Combine(output, "highland-driver-failure.png"));
                }
                catch (Exception capture) { Console.Error.WriteLine("Highland failure screenshot unavailable. " + capture.Message); }
                finally { GL.ReadBuffer(ReadBufferMode.Back); }
            }
            throw;
        }
        finally
        {
            window?.Close();
            window?.Dispose();
        }

        void Write(bool passed, string? error) => File.WriteAllText(Path.Combine(output, "highland-driver.json"),
            JsonSerializer.Serialize(new { passed, phase, error, assets, fixtureSha256 = Hash(map),
                assemblySha256 = Hash(typeof(TrainzLabWindow).Assembly.Location), checks }, new JsonSerializerOptions { WriteIndented = true }));
        static object? Get(object owner, string name) => owner.GetType().GetField(name, Members)?.GetValue(owner)
            ?? owner.GetType().GetProperty(name, Members)?.GetValue(owner);
        static void Set(object owner, string name, object value)
        {
            if (owner.GetType().GetField(name, Members) is { } field) field.SetValue(owner, value);
            else owner.GetType().GetProperty(name, Members)!.SetValue(owner, value);
        }
        static object? Call(object owner, string name, params object?[] args)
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
        static string Hash(string file) => Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(file))).ToLowerInvariant();
        static void Require(bool value, string message) { if (!value) throw new InvalidDataException(message); }
    }

    private static JsonDocument? ReadHighlandEndpointSource98(string output)
    {
        if (Environment.GetEnvironmentVariable("B98_HIGHLAND_ENDPOINTS") != "1") return null;
        byte[] source = File.ReadAllBytes(Path.Combine(Path.GetDirectoryName(output)!, "r574-highland-endpoint-refit-source-r3.json"));
        if (Convert.ToHexString(SHA256.HashData(source)).ToLowerInvariant() != "e7a8dff0ba2adef37f84ed8fbca08db7f25c1f115ec09bbd0f969ade3770062f")
            throw new InvalidDataException("The original Highland endpoint source receipt changed.");
        return JsonDocument.Parse(source);
    }

    private static void CompareHighlandEndpointCurves98(SurveyorEditorSession editor, JsonElement proof, string stage)
    {
        static string Words(IEnumerable<float> values) => Convert.ToHexString(values.SelectMany(value => BitConverter.GetBytes(value)).ToArray());
        foreach (var edit in proof.GetProperty("edits").EnumerateArray())
        {
            uint span = edit.GetProperty("span").GetUInt32();
            var state = editor.CurrentSource20.NativeCurves[span];
            var curve = state.Curve ?? throw new InvalidOperationException("A verified refitted curve is missing.");
            var a = state.StartDirection;
            var b = state.EndDirection;
            var words = new[] { Words([a.X, a.Y, a.Z, b.X, b.Y, b.Z]), Words(curve.Coefficients), Words([curve.Length]) };
            var expected = edit.GetProperty(stage).EnumerateArray().Select(value => value.GetString());
            if (!words.SequenceEqual(expected, StringComparer.OrdinalIgnoreCase))
                throw new InvalidDataException("Live Highland cubic/directions/length differ on source span " + span);
        }
    }
}
