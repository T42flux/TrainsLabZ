using System.Diagnostics;
using System.Text.Json;
using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using OpenTK.Windowing.Common;
using OpenTK.Windowing.GraphicsLibraryFramework;
using StbImageSharp;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

/// <summary>
/// Main menu, staged loading and driver session controls.
/// Explicit application states with transition ownership, the original widget
/// model (&lt;trainz-object&gt; + live:// actions), the route/session browser,
/// staged responsive loading with cancellation, pause/resume and persistent
/// settings, plus scripted bounded scenarios with captures.
/// </summary>
public sealed partial class TrainzLabWindow
{
    public enum ShellStateKind
    {
        Boot, MainMenu, Routes, Sessions, Loading, Driver, Paused, Surveyor, Error, Railyard
    }

    private sealed class ShellLoad
    {
        public string MapId = "";
        public ShellSession? Session;
        public CancellationTokenSource Cancel = new();
        public Task<Scene?>? Task;
        private Task<AudioEngine>? PreparedAudio97f11;

        internal void PrepareAudioOnWorker98(string assetsRoot)
        {
            PreparedAudio97f11 = System.Threading.Tasks.Task.Run(() => AudioEngine.PrepareAudio97f11(assetsRoot), Cancel.Token);
        }
        private Renderer? _preparedRenderer97f11;
        private Task? _preparedFirstWorld97f11;
        private static readonly Lazy<bool> FirstWorldMethods97f11 = new(() =>
        {
            try
            {
                using var timing = new LoadTiming("prepared first world code");
                static void Prepare(Type type, string name, System.Reflection.BindingFlags binding)
                {
                    var method = type.GetMethods(binding).Single(row => row.Name == name);
                    System.Runtime.CompilerServices.RuntimeHelpers.PrepareMethod(method.MethodHandle);
                }
                const System.Reflection.BindingFlags owner = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
                Prepare(typeof(Renderer), nameof(Renderer.Draw), System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance);
                Prepare(typeof(TrainzLabWindow), nameof(OnRenderFrame), owner);
                Prepare(typeof(TrainzLabWindow), nameof(RunPendingWorldStepOverlapped929), owner);
                Prepare(typeof(TrainzLabWindow), nameof(EnsureDriverTargets), owner);
                Prepare(typeof(TrainzLabWindow), nameof(SeedRosworthFreeDrive922), owner);
                return true;
            }
            catch (Exception error) when (error is NotSupportedException or InvalidOperationException or ArgumentException)
            {
                Console.WriteLine("loading: first world code preparation deferred: " + error.Message);
                return false;
            }
        });

        public void PrepareFirstWorld97f11()
        {
            if (Environment.GetEnvironmentVariable("TRAINZLAB_PREPARE_FIRST_WORLD97F11") == "0" || FirstWorldMethods97f11.IsValueCreated) return;
            _preparedFirstWorld97f11 = System.Threading.Tasks.Task.Run(() => { _ = FirstWorldMethods97f11.Value; }, Cancel.Token);
            _ = _preparedFirstWorld97f11.ContinueWith(static failed => { _ = failed.Exception; }, CancellationToken.None,
                TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
        }

        public void CompleteFirstWorld97f11()
        {
            _preparedFirstWorld97f11?.GetAwaiter().GetResult();
            _preparedFirstWorld97f11 = null;
        }

        public void PrepareRenderer97f11(bool structuresOnly, string assetsDir)
        {
            using var timing = new LoadTiming("prepared world renderer");
            var renderer = new Renderer { StructuresOnly = structuresOnly };
            try
            {
                renderer.LoadOriginalStars(assetsDir);
                _preparedRenderer97f11 = renderer;
            }
            catch
            {
                renderer.Dispose();
                throw;
            }
        }

        public Renderer? TakePreparedRenderer97f11()
        {
            var renderer = _preparedRenderer97f11;
            _preparedRenderer97f11 = null;
            return renderer;
        }

        public void ReleasePreparedRenderer97f11() => TakePreparedRenderer97f11()?.Dispose();
        private Task? _preparedLighting97f11;

        public void PrepareLighting97f11(Scene scene)
        {
            if (System.Environment.GetEnvironmentVariable("TRAINZLAB_PREPARE_LIGHTING97F11") == "0") return;
            // Construction reads only the immutable source catalogues. The
            // owner thread still evaluates live signal states and draws lamps.
            _preparedLighting97f11 = System.Threading.Tasks.Task.Run(() =>
            {
                using var timer = new LoadTiming("initial source lighting");
                _ = SceneLightingSystem.For(scene);
            }, Cancel.Token);
            _ = _preparedLighting97f11.ContinueWith(static failed => { _ = failed.Exception; },
                CancellationToken.None, TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously,
                TaskScheduler.Default);
        }

        public void CompleteLighting97f11()
        {
            _preparedLighting97f11?.GetAwaiter().GetResult();
            _preparedLighting97f11 = null;
        }

        public AudioEngine? TakePreparedAudio97f11()
        {
            var task = PreparedAudio97f11;
            PreparedAudio97f11 = null;
            return task?.GetAwaiter().GetResult();
        }

        public void ReleasePreparedAudio97f11()
        {
            var task = PreparedAudio97f11;
            PreparedAudio97f11 = null;
            if (task is null) return;
            // A cancelled startup may still have a blocking device-open
            // in progress. This instance has never been made current.
            _ = task.ContinueWith(static done =>
            {
                if (done.IsCompletedSuccessfully) done.Result.Dispose();
                else _ = done.Exception;
            }, CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
        }
        public GpuUploadQueue Uploads = new();
        public double DecodeMs, CpuMs;
        public bool Cancelled;
        public string? Error;
        public int SnapshotCount;
        public string Stage = "starting";
        public double StartMs;
        /// <summary>LOADING-MSG-1: the original loading screen's only action is the
        /// title-bar "Main menu" button; it cancels and returns to the menu rather
        /// than the session list the old debug Cancel control used.</summary>
        public bool ReturnToMenu;
        public string? BrowserRestorePath;
        public BrowserRestorePage98? BrowserRestorePage;
        public int StartupPhase926;
        public Camera? RoamingApproach97f11;
        public Camera? FleetApproach98;
        public double RendererMs926;
        public Scene? UserFailedScene93;
    }

    private sealed class UiControl
    {
        public float FontScale=1;
        public string Id = "";
        public string Text = "";
        public string Sub = "";
        public float X, Y, W, H;
        public bool Enabled = true;
        public bool Selected, SpriteStates = true;
        public string? DisabledReason;
        public UiImage? Icon;
        public Vector4 Accent = new(0.13f, 0.28f, 0.4f, 1);
        public Action? OnClick;
        /// <summary>Hit-test only: the control pixel-plate is not painted. Used
        /// for overlay rows whose content is drawn by the owning surface (the
        /// Select-driver roster), so a generic plate cannot repaint over it.</summary>
        public bool HitOnly;
    }

    private sealed class ShellStep
    {
        public string Name = "";
        public Action? Run;
        public Func<bool>? Done;
        public int MaxFrames = 900;
    }

    /// <summary>A fixture prerequisite (normally a documented predecessor save)
    /// is absent and could not be seeded. The scenario must still write its
    /// acceptance report and exit 3 with the missing input named.</summary>
    private sealed class ShellPrerequisiteException : Exception
    {
        public ShellPrerequisiteException(string message) : base(message) { }
    }

    private static readonly Vector4 ShellInk = new(0.87f, 0.91f, 0.96f, 1);
    private static readonly Vector4 ShellCyan = new(0.4f, 0.85f, 1, 1);
    private static readonly Vector4 ShellAmber = new(1, 0.76f, 0.27f, 1);
    private static readonly Vector4 ShellRed = new(1, 0.37f, 0.38f, 1);
    private static readonly Vector4 ShellGreen = new(0.45f, 0.95f, 0.55f, 1);
    private static readonly Vector4 ShellPanel = new(0.035f, 0.06f, 0.1f, 0.97f);
    private static readonly Vector4 ShellRow = new(0.075f, 0.115f, 0.17f, 0.97f);

    private UiBatch? _ui;
    private ShellMenuModel? _shellMenu;
    private ShellSettings _shellSettings = new();
    private ShellStateKind _shellState = ShellStateKind.Boot;
    private readonly Stopwatch _shellWall = new();
    private readonly List<UiControl> _shellControls = new();
    private readonly List<(float X, float Y, float W, float H, Vector4 C)> _shellPanels = new();
    private readonly List<object> _shellTransitions = new();
    private readonly List<string> _shellConsumerLog = new();
    private readonly List<object> _shellCaptures = new();
    private readonly List<object> _shellChecks = new();
    private readonly List<string> _shellFailures = new();
    private ShellLoad? _shellLoad;
    private ShellRoute? _shellRoute;
    private List<ShellSession> _shellSessions = new();
    private ShellSession? _shellSession;
    private string? _shellPendingCapture;
    private string _shellMessage = "";
    private bool _shellFocus = true;
    private bool _surveyorFocusCancellationPending90;
    private float _shellDpi = 1f;
    /// <summary>Scenario pins set the UI scale explicitly (dpi fixtures); once pinned
    /// the live monitor content scale must not move the pinned value.</summary>
    private bool _shellDpiPinned;
    /// <summary>AVD-5: the single pointer-event path shared by the desktop mouse and
    /// the mobile touch backend stub (Engine/Input/*).</summary>
    private readonly PointerRouter _pointerRouter = new();
    private int _shellFrame;
    private bool _shellClickConsumed;
    private Vector2 _shellActionPointer;
    private double _shellPausedWallStart;
    private double _shellPausedSimClock;
    private double _shellSimClock;
    private double _shellRuleTimer;
    private double _shellRuleTimerAtPause;
    private double _shellSceneMs;
    private double _shellMenuReadyMs;
    private readonly List<ShellWidget> _shellLabWidgets = new();
    private readonly List<string> _shellLabFooter = new();
    private bool _shellLabMode;
    private ShellWidget? _shellLabDial;
    private readonly Queue<ShellStep> _shellSteps = new();
    private ShellStep? _shellStep;
    private int _shellStepFrames;
    private double _shellScenarioStart;
    private string? _shellScenario;
    private bool _shellExitArmed;
    private int _shellExitDelay;
    private int _shellExitCode;
    private readonly Dictionary<string, UiImage> _shellArt = new();
    private bool _shellInjectThrottle;
    private bool _shellSettingsOpen;
    private readonly List<string> _shellResizes = new();

    // ------------------------------------------------------------- public API
    public bool ShellActive => _ui is not null;
    public bool GameInputActive => _shellState == ShellStateKind.Driver &&
        _shellFocus;
    public bool ConsumedClickThisFrame => _shellClickConsumed;
    public bool ShellInjectThrottle => _shellInjectThrottle;

    public void ShellTick(FrameEventArgs args)
    {
        AdvanceCompiledPresentation83();
        ShellUpdate(args);
        UpdateDirectBellEmitters83();
        CheckGeometryCacheIfRequested83();
    }
    public void ShellPreDraw() { }
    public void ShellDrawHud() => ShellDrawHud(null);

    private void ShellDrawHud(ColdDriverUiSample97f11? sample)
    {
#if TRAINZLAB_SURVEYOR_90S1
        if (_shellState == ShellStateKind.Surveyor) _surveyorDesktop90?.BeginSurveyorDialPaint365();
#endif
        LayoutShellControls();
        sample?.Part("Driver controls layout");
        _coldDriverUiDetails97f11 = sample;
        try { ShellDrawFrame(false); }
        finally { _coldDriverUiDetails97f11 = null; }
        sample?.Part("Driver paint completion");
    }
    private sealed record BrowserSurveyorEntry98(ShellStateKind Origin, string Id, Action Begin, long AcceptedAt)
    {
        public bool FramePresented { get; set; }
    }

    private static readonly bool TraceBrowserSurveyorEntry98 =
        Environment.GetEnvironmentVariable("TRAINZLAB_TRACE_BROWSER_SURVEYOR_ENTRY98") == "1";
    private BrowserSurveyorEntry98? _browserSurveyorEntry98;

    // Surveyor retains the native scene until its save is published. The
    // loading surface hides that scene and takes input during the handoff.
    private bool SurveyorDriverLoading98 =>
#if TRAINZLAB_SURVEYOR_90S1
        _shellState == ShellStateKind.Surveyor && _svDriverPending96;
#else
        false;
#endif

    private void QueueBrowserSurveyorEntry98(string id, Action begin)
    {
        if (_browserSurveyorEntry98 is not null || _shellLoad is not null ||
            _shellState is not (ShellStateKind.Routes or ShellStateKind.Sessions))
            return;
        var entry = new BrowserSurveyorEntry98(_shellState, id, begin, Stopwatch.GetTimestamp());
        _browserSurveyorEntry98 = entry;
        _uiPressedControl = _uiPressActivatedControl = null;
        ResetSteamLoading93();
        TraceBrowserSurveyorPhase98(entry, "accepted");
    }

    private static void TraceBrowserSurveyorPhase98(BrowserSurveyorEntry98 entry, string phase)
    {
        if (TraceBrowserSurveyorEntry98)
            Console.WriteLine($"[browser-surveyor-entry98] {entry.Id} {phase} elapsed_ms={Stopwatch.GetElapsedTime(entry.AcceptedAt).TotalMilliseconds:F3}");
    }

    private bool AwaitBrowserSurveyorFrame98()
    {
        if (_browserSurveyorEntry98 is not { } entry) return false;
        if (!entry.FramePresented) return true;
        // The existing admission handlers own the original browser page and selection.
        _browserSurveyorEntry98 = null;
        TraceBrowserSurveyorPhase98(entry, "admission begin");
        try { entry.Begin(); }
        finally { TraceBrowserSurveyorPhase98(entry, "admission returned"); }
        return false;
    }

    public void ShellDrawUiOnly()
    {
        if(_ui is null||ClientSize.X<=0||ClientSize.Y<=0)return;
        var browserEntry = _browserSurveyorEntry98;
        bool driverHandoff = SurveyorDriverLoading98;
        BeginShellSurface(ClientSize.X,ClientSize.Y,"menu");
        GL.ClearColor(0.015f, 0.02f, 0.035f, 1f);
        GL.Clear(ClearBufferMask.ColorBufferBit | ClearBufferMask.DepthBufferBit);
        PresentWorldForUi97f2(); // build97-fix2: menus are all UI, drawn at full resolution
        LayoutShellControls();
        ShellDrawFrame(true);
        CompleteShellSurface();
        if(_debug is {Visible:true}) _debug.Draw(ClientSize.X,ClientSize.Y,DebugLines(_debug.Tab));
        ShellPostDraw();
        PlatformSurface.SwapBuffers();
#if TRAINZLAB_SURVEYOR_90S1
        if (driverHandoff && SurveyorDriverLoading98) AcknowledgeSurveyorDriverLoading98();
#endif
        if (browserEntry is { FramePresented: false } && ReferenceEquals(browserEntry, _browserSurveyorEntry98))
        {
            browserEntry.FramePresented = true;
            TraceBrowserSurveyorPhase98(browserEntry, "loading frame submitted");
        }
    }
    public void ShellPostDraw() => FlushShellCapture();
    public void ShellResize(int width, int height)
    {
        _shellResizes.Add($"{width}x{height}@{_shellWall.Elapsed.TotalMilliseconds:F0}ms");
        // AVD-5: the live content scale can change when the window moves to another
        // monitor or is resized; scenario dpi pins stay authoritative.
        ApplyLiveMonitorDpi();
    }

    public bool ShellHandleEscape()
    {
        if (SurveyorDriverLoading98) return true;
        // UI-CONTROLS-1: the quit/save confirmation owns Escape and can only choose
        // Cancel, so an accidental key press can never discard session progress.
        if(DriverConfirmOpen){CancelDriverConfirm();return true;}
        if(_driverSaveNameOpen){CancelDriverSaveName();return true;}
        if(GameplayAwardOwnsInput83)return true; // Original award has SetCloseEnabled(false).
        if(HandleBuild93UiBack())return true;
        if (_browserSurveyorEntry98 is { } entry)
        {
            _browserSurveyorEntry98 = null;
            TraceBrowserSurveyorPhase98(entry, "cancelled");
            return true;
        }
        if(_shellState==ShellStateKind.Loading&&(_driverHelpOpen||_browserPopup))
        {_driverHelpOpen=false;_browserPopup=false;return true;}
        if(HandleSettingsBack136())return true;
        if(DismissScriptExceptions98())return true;
        if(_commandDragDriver78 is not null){CancelSourceCommandDrag78();return true;}
        if(_driverCommandMenuOpen){CloseDriverCommandMenu();return true;}
        if(DismissSourceCommandMove98())return true;
        if(SessionBrowserOwnsInput83&&!_shellSettingsOpen&&!_sourceHelpOpen78){CloseSourceSessionBrowser83();return true;}
        if((_shellState is ShellStateKind.Driver or ShellStateKind.Paused)&&CloseDriverWaybillOnBack98())return true;
        if(_vehicleDetails78 is not null){CloseSourceVehicleDetails78();return true;}
        if(AchievementsOwnsInput98&&!(_shellState==ShellStateKind.Surveyor&&_shellSettingsOpen))
        {CloseSourceAchievements78();return true;}
        if(_driverRosterOpen){_driverRosterOpen=false;return true;}
        if(_shellSettingsOpen){CloseNativeSettings(false);return true;}
        if(_sourceHelpOpen78){SetSourceHelpMode78(false);return true;}
        if(_simulatorMenuActivate83 is not null){CancelSimulatorMenuTransition83();return true;}
        if (ImportedContentOwnsText98) { _importedSearchFocus98 = false; return true; }
        if(_browserExtraContent78){CloseExtraContent78();return true;}
        if(_quickDriveTipOpen){CloseQuickDriveHelp111();return true;}
        if(QuickDriveNestedOpen111){CloseQuickDriveNested111();return true;}
        if(SelectDriverModalOpen){CloseSelectDriverModal();return true;}
        if(QuickDriveDeleteConfirmationOpen){CloseQuickDriveRouteDelete();return true;}
        if(QuickDrivePlacementOpen){CloseQuickDrivePlacement();return true;}
        if(QuickDriveWindowPointerCaptured83){CancelQuickDriveWindowGesture83();return true;}
        if(DismissQuickDriveEnvironmentEditor98()||DismissQuickDriveDate98())return true;
        if(_quickDriveOpen&&!_quickDriveMinimized){CloseQuickDriveFromUser111();return true;}
        if(_quickDriveMenuOpen){_quickDriveMenuOpen=false;return true;}
        if(_driverAuxWindow is not null){_driverAuxWindow=null;return true;}
        if(DriverFindVisible98){_driverFindOpen=false;return true;}
        if(_driverMenuOpen||_driverCameraOpen||_driverToolsOpen||_driverHelpOpen)
        {_driverMenuOpen=_driverCameraOpen=_driverToolsOpen=_driverHelpOpen=false;return true;}
        if(_cabAccessOpen89){CloseCabAccessPanel89();return true;}
        if((_shellState is ShellStateKind.Driver or ShellStateKind.Paused)&&_commodityPickerOpen78)
        {CloseCommodityPicker98();return true;}
        if((_shellState is ShellStateKind.Driver or ShellStateKind.Paused)&&DismissDriverMapOptions98())return true;
        if(_achievementsMinimized97&&_achievements78 is { MainVisible:true }){CloseSourceAchievements78();return true;}
        if(_quickDriveMinimized){CloseQuickDriveFromUser111();return true;}
        switch (_shellState)
        {
            case ShellStateKind.Railyard:
                CloseRailyard(); return true;
            case ShellStateKind.Driver:
                PauseShell("escape"); return true;
            case ShellStateKind.Paused:
                ResumeShell("escape"); return true;
            case ShellStateKind.Routes:
                SetShellState(ShellStateKind.MainMenu, "escape-back"); return true;
            case ShellStateKind.Sessions:
                BackFromBrowserSessions121(); return true;
            case ShellStateKind.Error:
                ShellErrorBack(); return true;
            case ShellStateKind.Surveyor:
#if TRAINZLAB_SURVEYOR_90S1
                if(_surveyorEditor90 is not null){HandleSurveyorBack98();return true;}
#endif
                SetShellState(ShellStateKind.MainMenu, "escape-back"); return true;
            case ShellStateKind.Loading:
                CancelShellLoad(); return true;
            default:
                return false;
        }
    }

    // ------------------------------------------------------------------ setup
    private void InitShell()
    {
        _shellWall.Start();
        _ui = new UiBatch(_options.AssetsDir);
        _shellMenu = new ShellMenuModel(_options.AssetsDir, UserSessionSourceCoordinator93.StateRoot(_options.StateDir));
        _shellSettings = ShellSettings.Load(_options.StateDir);
        // Apply an explicitly requested owned-cache reset before any route
        // preparation job/resource owner can open those files this process.
        InitBuild93Maintenance93();
        InitializeSurfaceRaster();
        _shellDpi = 1f;
        ApplyLiveMonitorDpi();
        ApplyShellSettings();
        LoadShellArt();
        LoadBrowserMetadata();
        string trainIconIndex=Path.Combine(_options.AssetsDir,"ui","hud_train_icons.json");
        if(File.Exists(trainIconIndex))_driverTrainIcons=JsonSerializer.Deserialize<Dictionary<string,string>>(File.ReadAllText(trainIconIndex))??new();
        LoadShellLab();
        _shellMenuReadyMs = _shellWall.Elapsed.TotalMilliseconds;
        SetShellState(ShellStateKind.MainMenu, "shell-boot");
        if (_options.ShellScenario is not null)
        {
            _shellScenario = _options.ShellScenario;
            BuildShellScenario(_shellScenario);
            _shellScenarioStart = _shellWall.Elapsed.TotalSeconds;
        }
        Console.WriteLine($"shell: menu ready in {_shellMenuReadyMs:F0} ms; " +
            $"{_shellMenu!.Routes.Count} registered routes; scenario=" +
            $"{_options.ShellScenario ?? "(interactive)"}");
    }

    protected override void OnFocusedChanged(FocusedChangedEventArgs e)
    {
        base.OnFocusedChanged(e);
        if (_ui is null)
        {
            if (_options is not null && _options.ShellScenario is null) SetPlatformFocus121(e.IsFocused);
            return;
        }
        ShellFocusChanged(e.IsFocused, fromHost: true);
    }

    /// <summary>Apply a focus change. <paramref name="fromHost"/> marks the real OS event:
    /// a hidden scripted scenario owns its focus fixture explicitly (each native/audio
    /// scenario calls the fixture once after launch), so a late host focus-loss must not
    /// suspend the frame path or release a horn the scenario is holding mid-assertion.
    /// Scenario fixture calls (fromHost false) still take effect, and interactive play keeps
    /// the real focus-loss horn cleanup and auto-pause behaviour.</summary>
    private void ShellFocusChanged(bool focused, bool fromHost = false)
    {
        if (fromHost && _shellScenario is not null)
        {
            Console.WriteLine($"shell-focus: host {(focused ? "gain" : "loss")} " +
                "ignored while the scenario owns the focus fixture");
            return;
        }
        SetPlatformFocus121(focused);
        if(!focused)ReleaseCabControlPointer89();
        if(!focused)CancelUiPointerCaptures98();
        if(!focused)
        {
            if (_shellState == ShellStateKind.Surveyor) _surveyorFocusCancellationPending90 = true;
            _hornHeldActive=false;HornUp(immediate:true);
            _railyardPreview?.StopHorn(true);
        }
        // AVD-5: an OS focus loss cancels the pointer gesture through the one router
        // so no camera/compass hold can survive the lost window (and the touch
        // backend's queued samples cannot replay on regain).
        if(!focused){_pointerRouter.Cancel("focus-loss");_mobileTouch136.Cancel();CancelMobileTouchCapture136();CancelFreeCameraGesture();}
        if(!focused && _shellSettings.AutoPauseOnFocusLoss)_settingsResumeDriver88=false;
        _shellFocus = focused;
        if (!focused && _shellSettings.AutoPauseOnFocusLoss &&
            _shellState == ShellStateKind.Driver)
            PauseShell("focus-loss");
        Console.WriteLine($"shell-focus: {(focused ? "gained" : "lost")}; " +
            $"controls {(GameInputActive ? "active" : "suspended")}");
    }

    private void LoadShellArt()
    {
        string dir = Path.Combine(AppContext.BaseDirectory, "ui");
        if(Directory.Exists(dir)) foreach(string path in Directory.EnumerateFiles(dir,"browser_*"))
            if(path.EndsWith(".png") || path.EndsWith(".jpg"))_shellArt[Path.GetFileName(path)]=_ui!.Load(path);
        if(Directory.Exists(dir)) foreach(string path in Directory.EnumerateFiles(dir,"hud_*.png"))
            if(!path.EndsWith("hud_font.png")) _shellArt[Path.GetFileName(path)]=_ui!.Load(path);
        foreach (string file in new[]
        {
            "menu_routes.png", "menu_tutorials.png", "menu_content.png",
            "badge_complete.png", "badge_locked.png", "route_thumb0.png",
            "route_thumb1.png", "route_thumb2.png", "route_thumb3.png",
            "btn_play.png", "btn_play_over.png", "btn_exit.png", "btn_edit.png",
            "dcc_background.png", "dcc_stop_off.png", "dcc_stop_on.png",
            "dcc_decouple_off.png", "dcc_lights_off.png", "dcc_horn_off.png",
            "dcc_slider.png",
            // AVD-4: the loading art plate is a generated clean asset (game-area
            // background + wordmark + faded driver only). The title bar, "Main menu"
            // plate/label, help "?" and the "Loading Driver..." band are drawn live by
            // DrawLoading. Provenance: assets/ui/loading_plate.provenance.json.
            "loading_plate.png",
        })
        {
            string path = Path.Combine(dir, file);
            if (File.Exists(path))
                _shellArt[file] = _ui!.Load(path);
        }
    }

    private void LoadShellLab()
    {
        string dir = Path.Combine(AppContext.BaseDirectory, "ui");
        string dcc = Path.Combine(dir, "widgetlab_dcc.html");
        string mixed = Path.Combine(dir, "widgetlab_mixed.html");
        if (File.Exists(dcc))
            _shellLabWidgets.AddRange(ShellWidgetMarkup.Parse(
                File.ReadAllText(dcc)));
        if (File.Exists(mixed))
            _shellLabWidgets.AddRange(ShellWidgetMarkup.Parse(
                File.ReadAllText(mixed)));
        _shellLabDial = _shellLabWidgets.FirstOrDefault(w => w.Style == "dial");
    }

    private void ApplyShellSettings()
    {
        AssertSettingsOwner136();
        _audio?.SetMasterVolume(_shellSettings.SoundVolume);
        _audio?.SetSpatialSound(_shellSettings.Sound3D);
        ApplySettingsCamera136();
        VSync = _shellSettings.VSync ? VSyncMode.On : VSyncMode.Off;
#if TRAINZLAB_ANDROID
        if (Context is TrainzLab.Platform.Android.AndroidGraphicsSurface surface)
            surface.SetFrameRateTarget98(_shellSettings.MobileFrameTarget98);
#endif
        if (_ui is not null)
            _ui.Scale = EffectiveShellUiScale;
        ApplyAdvancedRenderSettings136();
    }

    // ------------------------------------------------------- state + ownership
    private string ShellOwnership() => _shellState switch
    {
        ShellStateKind.Boot or ShellStateKind.MainMenu or ShellStateKind.Routes
            or ShellStateKind.Sessions or ShellStateKind.Error =>
            "scene:none gpu:ui audio:off vm:off cursor:shell controls:shell",
        ShellStateKind.Loading =>
            "scene:decoding(background) gpu:ui(owning-thread) audio:off " +
            "vm:off cursor:shell controls:shell",
        ShellStateKind.Railyard =>
            "scene:original-model-preview gpu:catalog+ui audio:off vm:off cursor:shell controls:preview",
        ShellStateKind.Driver => _sim is null
            ? "scene:live-viewer gpu:scene+ui audio:live vm:" +
              (_gslHost is null ? "off" : "live") + " cursor:visible (right-drag camera) controls:viewer"
            : "scene:live gpu:scene+ui audio:live vm:" +
              (_gslHost is null ? "off" : "live") + " cursor:visible (right-drag camera) controls:train",
        ShellStateKind.Paused =>
            "scene:frozen gpu:scene+ui audio:paused vm:frozen cursor:shell controls:shell",
#if TRAINZLAB_SURVEYOR_90S1
        ShellStateKind.Surveyor when _surveyorEditor90 is not null=>SurveyorEnvironmentOwnership28,
#endif
        ShellStateKind.Surveyor =>
            "scene:" + (_scene is null ? "none" : "frozen-stub") +
            " gpu:scene+ui audio:off vm:frozen cursor:shell controls:edit-scaffold",
        _ => "unknown",
    };

    private bool ShellInvariant(out string violation)
    {
        violation = "";
        bool sceneAlive = _scene is not null && _renderer is not null &&
            _camera is not null;
        switch (_shellState)
        {
#if TRAINZLAB_SURVEYOR_90S1
            case ShellStateKind.Surveyor when _surveyorEditor90 is not null:
                if(!sceneAlive||_sim is not null||_gslHost is not null)violation="editor without exclusive Scene ownership";
                break;
#endif
            case ShellStateKind.Railyard:
                if (_scene is not null || _sim is not null || _gslHost is not null || !RailyardOwnsPreview)
                    violation = "Railyard without preview ownership or with a running route";
                break;
            case ShellStateKind.Driver:
            case ShellStateKind.Paused:
                if (!sceneAlive) violation = "driver/pause without live scene/gpu";
                break;
            case ShellStateKind.MainMenu:
            case ShellStateKind.Routes:
            case ShellStateKind.Sessions:
            case ShellStateKind.Error:
            case ShellStateKind.Loading:
            case ShellStateKind.Boot:
                if (_scene is not null && !(_shellState == ShellStateKind.Loading &&
                    _userLoadTicket93 is { } ticket && ReferenceEquals(ticket.Load, _shellLoad) &&
                    !ticket.Barrier.Committed && ReferenceEquals(ticket.PreviousScene, _scene)))
                    violation = "browser state with live scene";
                break;
        }
        return violation.Length == 0;
    }

    private void SetShellState(ShellStateKind next, string reason)
    {
        ShellStateKind prev = _shellState;
        if (_browserSurveyorEntry98 is { } entry && next != entry.Origin)
            _browserSurveyorEntry98 = null;
        ShellStateChanged94(next);
        void Release(string name,Action action)=>SessionCleanup93.Run(name,action,ReportSessionCleanup93);
        if(next is not(ShellStateKind.Driver or ShellStateKind.Paused))Release("cab pointer release",()=>ReleaseCabControlPointer89());
        if(prev!=next)Release("source Help close",()=>SetSourceHelpMode78(false));
        if(prev!=next)Release("achievements close",ResetSourceAchievements78);
        if(next is not(ShellStateKind.Driver or ShellStateKind.Paused))Release("vehicle details close",ResetSourceVehicleDetails78);
        if(next is not(ShellStateKind.Driver or ShellStateKind.Paused))Release("QuickDrive close",ResetQuickDriveWindow83);
        if (prev == ShellStateKind.Railyard && next != ShellStateKind.Railyard)
            DisposeRailyard();
        // EXACT-1: "Session restored. Resume when ready." belongs to the paused restored
        // session. Resuming it or moving into any browser state retires it, so leaving and
        // re-entering the browser cannot redraw a stale restore notice. Driver->Paused is
        // the restore path itself (LoadShellSession runs before PauseShell), so Paused is
        // deliberately not in this set.
        if (next is ShellStateKind.Driver or ShellStateKind.MainMenu or ShellStateKind.Routes
            or ShellStateKind.Sessions or ShellStateKind.Error or ShellStateKind.Boot
            or ShellStateKind.Loading)
            ExpireRestoredSessionNotice(leavingRestoredSession: true);
        if(next!=ShellStateKind.Driver){CancelFreeCameraGesture();_junctionTap.Cancel();}
        if(next is not (ShellStateKind.Driver or ShellStateKind.Paused))_driverRosterOpen=false;
        if (next is ShellStateKind.MainMenu or ShellStateKind.Routes
            or ShellStateKind.Sessions or ShellStateKind.Error
            or ShellStateKind.Boot or ShellStateKind.Railyard)
            ShellUnloadWorld();
        if(next is not (ShellStateKind.Driver or ShellStateKind.Paused))
            ClearDriverConfirm();
        if(next!=ShellStateKind.MainMenu)_browserSaved=false;
        if (next != ShellStateKind.MainMenu)
        {
            _browserExtraContent78 = false;
            _importedSearchFocus98 = false;
            ReleaseImportedPreview98();
        }
        _browserPopup=false;
        if (next == ShellStateKind.Error && reason.Length > 0)
            _shellMessage = reason;
        if (next != ShellStateKind.Paused)
        {
            _shellSettingsOpen = false;
            _driverSettingsOpen = false;
        }
        if ((prev is ShellStateKind.Driver or ShellStateKind.Paused) &&
            next is not (ShellStateKind.Driver or ShellStateKind.Paused) ||
            prev == ShellStateKind.Surveyor && next != ShellStateKind.Surveyor)
            ResetScriptExceptionReports98();
        _shellState = next;
        if(next!=ShellStateKind.Driver){ExitDecoupleMode();CloseDriverCommandMenu();}
        if(next is ShellStateKind.Loading or ShellStateKind.MainMenu or ShellStateKind.Routes or ShellStateKind.Sessions or ShellStateKind.Error)
        {
            _driverMenuOpen=_driverCameraOpen=_driverFindOpen=_driverToolsOpen=_quickDriveOpen=_quickDriveMinimized=_driverHelpOpen=false;
            _driverAuxWindow=null;
        }
        if(next==ShellStateKind.Loading)
        {
            ResetSteamLoading93();
            _driverMenuOpen=_driverCameraOpen=_driverFindOpen=false;
            _driverDcc=0;_driverLastDccSign=1;_driverNotice="";
            _driverCameraMode="Chase view";_driverCameraOffset=new Vector3(-18,10,-18);
        }
        CursorState = CursorState.Normal;
        _driverDccDragging = false;
        string ownership = ShellOwnership();
        bool ok = ShellInvariant(out string violation);
        if (!ok)
            _shellFailures.Add($"invariant {prev}->{next}: {violation}");
        _shellTransitions.Add(new
        {
            frame = _shellFrame,
            wallMs = Math.Round(_shellWall.Elapsed.TotalMilliseconds, 1),
            from = prev.ToString(),
            to = next.ToString(),
            reason,
            ownership,
            invariantPass = ok,
            violation = violation.Length == 0 ? null : violation,
            focus = _shellFocus,
            dpi = _shellDpi,
        });
        Console.WriteLine($"shell-state: {prev} -> {next} ({reason}); {ownership}" +
            (ok ? "" : $" VIOLATION: {violation}"));
    }

    // ------------------------------------------------------------------ update
    private void ShellUpdate(FrameEventArgs args)
    {
        if (AwaitBrowserSurveyorFrame98()) return;
        PumpUserSessionCoordinator93();
#if TRAINZLAB_SURVEYOR_90S1
        if (SurveyorDriverLoading98)
        {
            PumpSurveyorDriver96();
            return;
        }
#endif
        PumpInstalledBrowserIndex93();
        CommitSourceScenarioClose83();
        _shellFrame++;
        _shellClickConsumed = false;
        CommitSimulatorMenuTransition83();
        // EXACT-1: a restore notice dies with the save it names. This covers deletion from
        // the browser (BrowserUi is the delete site) without that file adding a second
        // message owner; a no-op unless a notice is pending.
        ExpireRestoredSessionNotice();
        if (_shellState == ShellStateKind.Driver && _shellFocus)
        {
            // The fixed world cadence advances these clocks alongside native
            // physics, independently of this high-frequency UI/input loop.
            // UI-CONTROLS-1: advancing a live session (time, controls, physics) is
            // unsaved progress; a paused just-restored session stays clean.
            _sessionDirty = true;
        }
        if (_shellState == ShellStateKind.Loading)
            UpdateShellLoad();
        AdvanceAuthoredDriverMenu98((float)args.Time);
        LayoutShellControls();
        ProcessShellUiInput();
#if TRAINZLAB_SURVEYOR_90S1
        UpdateSurveyorOrderMotion98((float)args.Time);
        UpdateSurveyorCamera90((float)args.Time);
        UpdateSurveyorEnvironment28((float)args.Time);
#endif
        UpdateImportedContent98();
        UpdateRailyard(args.Time);
        if (_shellScenario is not null)
            ShellScenarioTick();
        // A successful load exposes its entire adopted checkpoint atomically.
        // Fence ONLY this commit frame; real clock advancement is never fenced.
        // The next paused frame still services new UI/posted work at the same clock.
        if((_shellRestoreCommitFrame89!=_shellFrame||_shellRestoreCommitClock89!=_clock)&&
            _shellState==ShellStateKind.Paused&&_gslHost is{Available:true}pausedHost)
        {
            pausedHost.Poll();
            PrepareSourceDriverTicker83();PrepareSourceMiscTools83();
            ProcessWorldDriverMessages();_sim?.AdvanceSourcePostedRouter(0f);
            pausedHost.ServicePausedContext78(_shellWall.Elapsed.TotalSeconds);
            pausedHost.Poll();
            if(_sim is{}pausedWorld&&pausedHost.ApplyDriverCommandAssetRequests(pausedWorld))_sessionDirty=true;
            ProcessGsl();ProcessWorldDriverMessages();
        }
        if (_shellExitArmed && --_shellExitDelay <= 0)
        {
            FinishShellScenario(_shellExitCode == 0 ? "complete" : "failed",
                _shellExitCode);
            if (_shellExitCode == 0 && Environment.GetEnvironmentVariable("TRAINZLAB_KEEP_TEST_OPEN") == "1")
            {
                _shellScenario=null;_shellExitArmed=false;
                if(_shellState==ShellStateKind.Paused)ResumeShell("interactive-test");
            }
            else Close();
        }
    }

    private void ProcessShellUiInput()
    {
        if (_ui is null || _uiFixturePointer is not null)
            return;
        if (ProcessScriptExceptionInput98()) return;
#if TRAINZLAB_SURVEYOR_90S1
        if(ProcessUiThumbsticks93())return;
        if(ProcessSurveyorPointer90())return;
#endif
        if(ProcessMobileTouch136())return;
        // AVD-5: the one pointer path. UiPointer/UiPointerDown already resolve the
        // fixture overrides first, then the router's primary pointer (desktop mouse
        // or the mobile touch backend stub).
        bool pressed = _pointerRouter.Pressed;
        UpdateSourceResourceHover83(UiPointer);
        UpdateSourceSessionBrowserWheel83(UiPointer,MouseState.ScrollDelta.Y);
        if(!_shellClickConsumed)
        {
        UpdateBrowserDescriptionWheel78(UiPointer,MouseState.ScrollDelta.Y);
        if(UpdateBrowserListWheel78(UiPointer,MouseState.ScrollDelta.Y))LayoutShellControls();
        ImportedContentWheel98(UiPointer, MouseState.ScrollDelta.Y);
        UpdateSourceVehicleDetailsWheel78(UiPointer,MouseState.ScrollDelta.Y);
        UpdateSourceAchievementsWheel78(UiPointer,MouseState.ScrollDelta.Y);
        UpdateSourceMessagesWheel78(UiPointer,MouseState.ScrollDelta.Y);
        }
        var samples=_pointerRouter.PrimaryFrame87;
        Vector2 finalPixel=_pointerRouter.Pixel;bool finalDown=_pointerRouter.Down;
        ShellStateKind inputState=_shellState;
        bool dispatched=false;
        try
        {
            if(!_pointerRouter.Cancelled)
                for (int index = 0; index < samples.Count; index++)
                {
                    var sample = samples[index];
                    if(sample.Button!=PointerButton.Primary||sample.Phase==PointerPhase.Cancel)continue;
                    bool down=sample.Phase==PointerPhase.Down?true:sample.Phase==PointerPhase.Up?false:
                        dispatched?_pointerRouter.Down:_pointerRouter.PrimaryDownAtFrameStart87;
                    bool settingsBefore=_shellSettingsOpen||_driverSettingsOpen;
                    _pointerRouter.ReplayUiPrimary87(sample.Pixel,down,sample.PointerId);
                    HandleUiPointer(UiPointer,sample.Phase==PointerPhase.Down,down);
                    dispatched=true;
                    if(_shellState!=inputState||_browserSurveyorEntry98 is not null)
                    {
                        _uiPressedControl=_uiPressActivatedControl=null;
                        break;
                    }
                    // A release can replace controls without changing the shell state.
                    if (sample.Phase==PointerPhase.Up&&index+1<samples.Count&&
                        (BrowserPage||inputState is ShellStateKind.Railyard or ShellStateKind.Loading||
                         settingsBefore||_shellSettingsOpen||_driverSettingsOpen))
                        LayoutShellControls();
                }
            if(!dispatched)HandleUiPointer(UiPointer,false,finalDown);
        }
        finally{_pointerRouter.ReplayUiPrimary87(finalPixel,!_pointerRouter.Cancelled&&finalDown);}
        if(_primaryInputTracePath98 is not null&&(pressed||_pointerRouter.Released))TracePrimaryInput98("consumed",_pointerRouter.Pixel);
        if (_shellState == ShellStateKind.Error && pressed)
            _shellClickConsumed = true;
    }

    /// <summary>AVD-5: copy the desktop mouse state into the platform-neutral pointer
    /// snapshot and apply this frame's samples. Primary GLFW callbacks retain
    /// every event position; the source separates edges and drains motion runs
    /// so UI captures see Down, held motion, then Up. Right-camera polling
    /// and the touch/fixture source contracts retain their existing paths.</summary>
    private void UpdatePointerRouter()
    {
        if (!ShellActive)
            return;
        double now = _shellWall.IsRunning ? _shellWall.Elapsed.TotalSeconds : 0;
        _pointerRouter.Update(new PointerSnapshot(
            MouseState.Position,
            MouseState.IsButtonDown(MouseButton.Left),
            MouseState.IsButtonPressed(MouseButton.Left),
            MouseState.IsButtonReleased(MouseButton.Left),
            MouseState.IsButtonDown(MouseButton.Right),
            MouseState.IsButtonPressed(MouseButton.Right),
            MouseState.IsButtonReleased(MouseButton.Right),
            IsFocused));
        _pointerRouter.Poll(now);
        if (_surveyorFocusCancellationPending90)
        {
            _surveyorFocusCancellationPending90 = false;
            // Poll resets frame flags. Preserve a host focus loss until Surveyor's
            // input owners can cancel any stroke, even if focus returned first.
            if (_shellState == ShellStateKind.Surveyor) _pointerRouter.Cancel("focus-loss");
        }
    }

    // --------------------------------------------------------------- loading
    private void BeginShellLoad(ShellSession session) => BeginShellLoad98(session, null);

    private void BeginShellLoad98(ShellSession session, UserSessionSaveIdentity93? publishedIdentity,
        BrowserRestorePage98? browserRestorePage = null)
        => BeginShellLoadWithReview98(session,publishedIdentity,browserRestorePage,null);

    private void BeginShellLoadWithReview98(ShellSession session,UserSessionSaveIdentity93? publishedIdentity,
        BrowserRestorePage98? browserRestorePage,UserNativeEnvelopeResult93? f2Review,
        Func<SceneAssets, SceneAssets>? routePlaytest98 = null)
    {
#if TRAINZLAB_SURVEYOR_90S1
        bool editorLoad94=_surveyorPending90 is not null;
#else
        bool editorLoad94=false;
#endif
        bool northbayFirstSave94 = NorthbayFirstSaveEditor98.Matches(session);
        if ((northbayFirstSave94 && !editorLoad94) ||
            (!northbayFirstSave94 && session.Kind == PartitionedNativeProfileImports98.SessionKind && session.State == "unavailable"))
        {
            _shellMessage = northbayFirstSave94 ? NorthbayFirstSaveEditor98.LaunchRefusal : session.Reason;
            return;
        }
        if (_shellLoad is not null)
            return;
        RequireUserSessionBackend93(session);
        bool userLoad93=UserSessionSourceCoordinator93.IsUser(session);
        if (userLoad93 && _scene is null && session.RouteId == NativeRouteContent111.Rosworth)
            GpuUploadQueue.CollectCompletedBuildPhase();
        if(!userLoad93)
        {
            if(_scene is not null) ShellUnloadWorld();
            _clock=0;_shellSimClock=0;_shellRuleTimer=0;
            _simulationCadence.Reset();
            _shellSession = session;
            _shellMessage="";
            _messageWindowVisible=false;
            _playerMessages.Clear();
            ResetDriverMessageIndicator();
        }
        var load = new ShellLoad
        {
            MapId = session.RouteId,
            Session = session,
            StartMs = _shellWall.Elapsed.TotalMilliseconds,
            BrowserRestorePath = _browserPendingRestore,
            BrowserRestorePage = browserRestorePage,
        };
        var userTicket93=BeginUserLoadTicket93(load,session,publishedIdentity,f2Review);
        string loggedStage="";
        int loggedAt=0;
        ShellLoadHooks.Progress = (stage, value) =>
        {
            load.Stage = stage;
            load.SnapshotCount++;
            // LOADING-MSG-1: stage/snapshot measurements are diagnostics. They go
            // to the persistent log (and Shift+C) only; the player band keeps the
            // original convention because no percentage producer exists.
            if(stage!=loggedStage || load.SnapshotCount-loggedAt>=10)
            {
                loggedStage=stage;
                loggedAt=load.SnapshotCount;
                DebugLog.Add(DebugSeverity.Info,"shell-load",
                    $"{session.SourceIdentity}: {stage} (snapshot " +
                    $"{load.SnapshotCount}, value {value})");
            }
        };
        ShellLoadHooks.Token = load.Cancel.Token;
        load.Uploads.Token=load.Cancel.Token;
        string sourceAssets90=_options.AssetsDir;
        bool allowPreparedCache93=true;
#if TRAINZLAB_SURVEYOR_90S1
        // Capture once before background decode. Normal Driver keeps its exact
        // original assets/save lineage; only a real editor request selects the
        // explicitly pinned original-context projection.
        if(_surveyorPending90 is{}editorContent90)
        {sourceAssets90=editorContent90.SceneAssetsRoot;allowPreparedCache93=false;}
#endif
        if (!editorLoad94 && !userLoad93 && RoutePreparation926.Workers > 1)
            load.PrepareAudioOnWorker98(_options.AssetsDir);
        var closedGeometry = userLoad93 && session.RouteId == NativeRouteContent111.Rosworth
            ? _closedRosworthGeometry97f11 : null;
        _closedRosworthGeometry97f11 = null;
        load.Task = Task.Run(() =>
        {
            Scene? candidate93=null;
            try
            {
                var userPlan93=PrepareUserLoadOnWorker93(userTicket93,load.Cancel.Token);
                string actualAssets93=userPlan93?.SourceAssetsRoot??sourceAssets90;
                // A rule-only Rosworth save has the exact original native
                // route members. The pack reader still verifies every source
                // pin against the resolved asset root before use.
                bool originalRosworth = session.RouteId == NativeRouteContent111.Rosworth &&
                    userPlan93?.Native.CanUseOriginalPhysicalPopulation == true;
                using var cache926=RoutePreparation926.Scope(_options.StateDir,
                    allowPreparedCache93 && (userPlan93 is null || originalRosworth));
                var timer=Stopwatch.StartNew();
                string stateRoot93 = UserSessionSourceCoordinator93.StateRoot(_options.StateDir);
                var assets=AssetLoader.Load(actualAssets93,session.RouteId,session.RouteQuickDrive115 || northbayFirstSave94,
                    stateRoot93);
                if (session.ClassicFreeDriveSha98 is { } localSha && assets.ClassicFreeDrive98?.Sha256 != localSha)
                    throw new InvalidDataException("The selected Local Free Drive preparation has changed.");
                string? actualProfile93=userPlan93?.Row.Base.RuntimeSessionId??session.AuthoredProfileId;
                if (northbayFirstSave94)
                    assets=NorthbayFirstSaveEditor98.Bind(assets,stateRoot93);
                else if(actualProfile93 is{}profileId)
                {
                    if(OperatingSystem.IsAndroid())Console.WriteLine("shell-load: applying authored profile.");
                    assets=AuthoredSessionPopulation.Apply(assets,profileId);
                }
                // build97-fix1: a route made from the blank template owns all of its ground (boards, heights, paint, water).
                if(userPlan93 is not null&&session.RouteId==NativeRouteContent111.NewRoute97f1&&Path.Combine(userPlan93.Native.UserNativeDirectory,"route","mapfile.gnd") is{}gnd97f1&&File.Exists(gnd97f1))
                    assets=assets.WithBlankRouteGround97f1(File.ReadAllBytes(gnd97f1));
                if(userPlan93 is not null)assets=userPlan93.PrepareTopologySource93(assets, closedGeometry);
                if (routePlaytest98 is not null) assets = routePlaytest98(assets);
                if(userPlan93?.Native.Track93 is{}track93)assets=track93.PrepareColdSource(assets);
                if(userPlan93?.Native.TerrainHeight93 is{}height93)assets=height93.PrepareColdSource(assets);
                var userScenery93=userPlan93?.PrepareSceneryForActualScene(assets);
                load.DecodeMs=timer.Elapsed.TotalMilliseconds;
                load.Stage="Building route geometry";
                using var recording=load.Uploads.Record();
                Scene.EditorLoad94=editorLoad94;
                if(OperatingSystem.IsAndroid())Console.WriteLine("shell-load: constructing decoded route scene.");
                var scene=new Scene(assets,_options.LegacyBridges,_options.Fix22,_options.Fix23,_options.Fix24,
                    surveyorScenery:userScenery93?.Consumer,
                    surveyorLayerFlags:userScenery93?.OriginalLayerFlags);
                candidate93=scene;
                FinishUserSceneOnWorker93(userTicket93,scene,load.Cancel.Token);
                load.CpuMs=timer.Elapsed.TotalMilliseconds-load.DecodeMs;
                return scene;
            }
            catch (OperationCanceledException)
            { load.UserFailedScene93=candidate93;load.Cancelled = true; return null; }
            catch (Exception e)
            {
                load.UserFailedScene93=candidate93;
                load.Error = e.Message;
                try{ShellLoadDiagnostics.Report(session.RouteId, session.SourceIdentity, load.Stage, e);}
                catch(Exception diagnosticError)
                {try{Console.Error.WriteLine("shell-load diagnostics failed: "+diagnosticError.Message);}catch(Exception){}}
                return null;
            }
        });
        _shellLoad = load;
        SetShellState(ShellStateKind.Loading, $"launch {session.SourceIdentity}");
        if (!editorLoad94 && !userLoad93 && session.RouteId == NativeRouteContent111.Rosworth &&
            OperatingSystem.IsWindows() && Environment.GetEnvironmentVariable("TRAINZLAB_PREPARE_DESKTOP_RENDERER97F11") != "0")
        {
            // GL stays on its owner thread. The route worker is already
            // reading CPU inputs; this renderer is private to the load.
            try
            {
                load.PrepareFirstWorld97f11();
                load.PrepareRenderer97f11(_options.StructuresOnly, _options.AssetsDir);
            }
            catch (Exception error) when (error is IOException or InvalidOperationException or NotSupportedException)
            { Console.WriteLine("loading: renderer preparation deferred: " + error.Message); }
        }
    }

    private void ReleaseBrowserRestore98(ShellLoad load)
    {
        if (load.BrowserRestorePath is { } path &&
            string.Equals(path, _browserPendingRestore, StringComparison.Ordinal))
            _browserPendingRestore = null;
    }

    private bool TryReturnToSavedBrowser98(ShellLoad load, string reason)
    {
        if (load.ReturnToMenu || load.BrowserRestorePage is not { } origin) return false;
        _browserSaved = origin.State == ShellStateKind.MainMenu;
        _browserRouteSaves93 = origin.RouteSaved;
        _shellRoute = origin.Route;
        _browserSave = File.Exists(origin.Selected.Path) ? origin.Selected : null;
        if (_browserSave is null)
        {
            _browserSaves.Remove(origin.Selected);
            _routeSaves93.Remove(origin.Selected);
        }
        SetShellState(origin.State, reason);
        return true;
    }

    private void UpdateShellLoad()
    {
        ShellLoad? load = _shellLoad;
        PumpUserLoadBoundary93();
        if (load?.Task is null || !load.Task.IsCompleted)
            return;
        ShellLoadHooks.Progress = null;
        ShellLoadHooks.Token = default;
        double decodeMs = _shellWall.Elapsed.TotalMilliseconds - load.StartMs;
        var candidate = load.Task.IsCompletedSuccessfully ? load.Task.Result : null;
        if (load.Task.Exception is { } failure) load.Error ??= failure.GetBaseException().Message;
        if (load.Cancelled || load.Cancel.IsCancellationRequested || load.Task.IsCanceled)
        {
            ReleaseBrowserRestore98(load);
            SessionCleanup93.Run("cancelled load uploads",load.Uploads.Dispose,ReportSessionCleanup93);
            load.ReleasePreparedAudio97f11();
            SessionCleanup93.Run("prepared renderer", load.ReleasePreparedRenderer97f11, ReportSessionCleanup93);
            DisposeFailedUserScene93(load);
            if (_scene is not null && ReferenceEquals(_scene, candidate)) ShellUnloadWorld();
            else if (candidate is not null)
                SessionCleanup93.Run("cancelled candidate Scene", candidate.Dispose, ReportSessionCleanup93);
            load.Cancel.Dispose();
            _shellLoad = null;
            if(ReturnFromUncommittedUserLoad93(load.Error??"User load cancelled/refused",load))return;
            _shellMessage = $"cancelled after {decodeMs:F0} ms; no scene entered";
            if (TryReturnToSavedBrowser98(load, "saved-session-load-cancelled")) return;
            DebugLog.Add(DebugSeverity.Info,"shell-load",
                $"cancelled after {decodeMs:F0} ms; return " +
                (load.ReturnToMenu ? "main menu" : "session list"));
            Console.WriteLine("shell-load: cancelled before scene construction; " +
                "no half-loaded world and no VM started");
            SetShellState(load.ReturnToMenu ? ShellStateKind.MainMenu
                : ShellStateKind.Sessions,
                load.ReturnToMenu ? "load-cancelled-main-menu" : "load-cancelled");
            return;
        }
        if (load.Error is not null || candidate is null)
        {
            ReleaseBrowserRestore98(load);
            SessionCleanup93.Run("failed load uploads",load.Uploads.Dispose,ReportSessionCleanup93);
            load.ReleasePreparedAudio97f11();
            SessionCleanup93.Run("prepared renderer", load.ReleasePreparedRenderer97f11, ReportSessionCleanup93);
            DisposeFailedUserScene93(load);
            if (candidate is not null && !ReferenceEquals(_scene, candidate))
                SessionCleanup93.Run("failed candidate Scene", candidate.Dispose, ReportSessionCleanup93);
            load.Cancel.Dispose();
            _shellLoad = null;
            if(ReturnFromUncommittedUserLoad93(load.Error??"User load cancelled/refused",load))return;
            if (load.Error is null) DebugLog.Add(DebugSeverity.Error,"shell-load","The route loader returned no scene.");
            SetShellState(ShellStateKind.Error,
                "load failed: " + (load.Error ?? "unknown error"));
            return;
        }
        Scene prepared = candidate;
        SceneAssets assets = prepared.Assets;
        try
        {
            AdoptPreparedUserScene93(load,prepared);
            double t0 = _shellWall.Elapsed.TotalMilliseconds;
            load.Stage=$"Uploading graphics {load.Uploads.Completed}/{load.Uploads.Total}";
            if (load.Uploads.Completed == 0 && assets.MapId == NativeRouteContent111.Rosworth)
            {
#if TRAINZLAB_SURVEYOR_90S1
                load.Uploads.TraceLegacyEditor97f11 = _surveyorPending90 is not null &&
                    System.Environment.GetEnvironmentVariable("TRAINZLAB_ROSWORTH_EDITOR_GPU_TRACE") == "1";
#endif
                Console.WriteLine($"loading: Rosworth GPU queue beginning ({load.Uploads.Total} entries)");
            }
            if (load.Uploads.Completed == 0)
                PrewarmLoadingRosworthFleet98(load,prepared,allowUpload:false);
            // build94-fix1: the loading screen is up, so upload in 40 ms slices (8 ms slices spread ~0.7 s of uploads over
            // ~2 s of frames).
            load.Uploads.Drain(40, boundedPrepared97f11: OperatingSystem.IsWindows() &&
                assets.MapId == NativeRouteContent111.Rosworth && PreparedGeometry97f11.IsImmutableDriver(assets));
            if (!load.Uploads.Done) return;
            if (load.StartupPhase926 == 0 && assets.MapId == NativeRouteContent111.Rosworth)
                Console.WriteLine("loading: Rosworth GPU queue ready");
            if(!AdvanceStartup926(load,prepared))return;
            double sceneMs=load.CpuMs;decodeMs=load.DecodeMs;
            double rendererMs=load.RendererMs926;
            _shellSceneMs = _shellWall.Elapsed.TotalMilliseconds - load.StartMs;
            DebugLog.Add(DebugSeverity.Info,"shell-load",
                $"ready {assets.MapId}: decode {load.DecodeMs:F0} ms, scene " +
                $"{sceneMs:F0} ms, renderer {rendererMs:F0} ms, uploads " +
                $"{load.Uploads.Completed}/{load.Uploads.Total}, snapshots " +
                $"{load.SnapshotCount}, total {_shellSceneMs:F0} ms; actual uploads {load.Uploads.UploadMilliseconds926:F1} ms, collection {load.Uploads.CollectionMilliseconds926:F1} ms ({load.Uploads.Collections926}, redundant avoided {load.Uploads.RedundantCollectionsAvoided926})");
            _shellSimClock = 0;
            _shellRuleTimer = 0;
            load.Uploads.Dispose();load.Cancel.Dispose();
            _shellLoad = null;
            _shellConsumerLog.Add(
                $"load: GL scene+renderer built on owning thread; decode=" +
                $"{decodeMs:F0}ms scene={sceneMs:F0}ms renderer={rendererMs:F0}ms");
            SetShellState(ShellStateKind.Driver,
                $"ready {assets.MapName} ({load.Session?.Name})");
            if(load.BrowserRestorePath is {} restore)
            {
                ReleaseBrowserRestore98(load);
                string? previousOverride = _browserSaveOverride;
                _browserSaveOverride = restore;
                try { LoadShellSession(); }
                finally { _browserSaveOverride = previousOverride; }
                if(_lastShellRestoreSucceeded83)PauseShell("saved-session-browser");
                else
                {
                    // A cold-load failure has no older live world to retain.
                    // Release its constructor baseline and show the refusal in
                    // the existing save browser, never as a resumed fresh game.
                    string refusal = _shellMessage;
                    if (!TryReturnToSavedBrowser98(load, "saved-session-restore-refused"))
                    {
                        ReturnToMenu();
                        OpenBrowserSaves();
                    }
                    _shellMessage = refusal;
                }
            }
        }
        catch (Exception e)
        {
            ReleaseBrowserRestore98(load);
            AbandonUserLoad93(load);
            SessionCleanup93.Run("failed startup uploads",load.Uploads.Dispose,ReportSessionCleanup93);
            load.ReleasePreparedAudio97f11();
            SessionCleanup93.Run("prepared renderer", load.ReleasePreparedRenderer97f11, ReportSessionCleanup93);
            if (_scene is null) prepared.Dispose();else ShellUnloadWorld();
            load.Cancel.Dispose();
            _shellLoad = null;
            DebugLog.Add(DebugSeverity.Error,"scene-startup",e.ToString());
            Console.Error.WriteLine("shell-load exception: " + e);
            SetShellState(ShellStateKind.Error,
                "scene construction failed: " + e.Message);
        }
    }

    private void CancelShellLoad(bool toMenu = false)
    {
        if (_shellLoad is null)
            return;
        if (toMenu)
            _shellLoad.ReturnToMenu = true;
        _shellLoad.Cancel.Cancel();
        _shellMessage = "cancelling decode at the next asset checkpoint...";
        _shellConsumerLog.Add(toMenu ? "cancel requested (Main menu)" : "cancel requested");
    }

    private void ShellUnloadWorld()
    {
#if TRAINZLAB_SURVEYOR_90S1
        // Preserve the editor's own save/close refusal semantics. Do not force
        // discard an editor transaction under a best-effort Driver cleanup.
        CloseSurveyorEditor90();
#endif
        void Release(string name,Action action)=>SessionCleanup93.Run(name,action,ReportSessionCleanup93);
        // This flush is synchronous (worker is joined before its render caller
        // returns); it does not dispose owners under a still-running worker.
        Release("flush pending world frame",FlushPendingWorldStep929);
        ResetGameplayPresentation93();
        ResetDistantViewAdmission93();
        ResetPrewarm97f13(); // build97-fix13
        _playerInputLease93.Reset();
        Release("coupling mode close",()=>ExitDecoupleMode());
        Release("coupler presentation release",ResetCouplerPresentation93);
        Release("telemetry target release",ResetDriverTelemetryTargets93);
        // The junction overlay's visibility cache owns the last rail network.
        // Release it before preparing a second route, not when its replacement
        // first enters the window.
        var junctionOverlay = _junctionOverlay;
        var turntableOverlay = _turntableOverlay;
        _junctionOverlay = null;
        _turntableOverlay = null;
        Release("junction overlay release", () => junctionOverlay?.Dispose());
        Release("turntable overlay release", () => turntableOverlay?.Dispose());
        Release("engine smoke owner release",ResetEngineSmokeOwners93);
        Release("Map resource release",DisposeDriverMap);
        Release("scenario lifecycle",ResetSourceScenarioLifecycle83);
        Release("QuickDrive close",ResetQuickDriveWindow83);
        Release("session browser",ResetSourceSessionBrowser83);
        Release("driver ticker",ResetSourceDriverTicker83);
        Release("cab sounds",StopOriginalCabSounds);
        if(_scene is not null)Release("turntable save",SaveTurntables);
        _portalDepth.Clear(); _portalEntered.Clear();
        _crossingRun=null; _crossingBells.Clear(); _crossingLoops.Clear();
        _lampDraws.Clear(); _lastCrossing.Clear(); _lastSignalState.Clear();
        _lastLeverGeneration=-1; _lastCrossingGeneration=-1;
        _gslState.Sim=null; _bellOn=false;
        _trainHorns=Array.Empty<string?>(); _gslState.TrainHorns=_trainHorns;
        _hornHeldActive=false;
        Release("train audio reset",()=>_trainAudio?.Reset());
        Release("train audio dispose",()=>_trainAudio?.Dispose());
        _trainAudio = null;
        Release("scenery sounds",StopScenerySounds);
        Release("audio stop",()=>_audio?.StopAll());
        Release("audio dispose",()=>_audio?.Dispose());
        _audio = null;
        Release("script host dispose",()=>_gslHost?.Dispose());
        _gslHost = null;
        Release("animation unbind",()=>_scene?.UnbindVehicleAnimations());
        Release("native session dispose",()=>_nativeSession?.Dispose());
        _nativeSession = null;
        _nativeRefusal = null;
        Release("camera state",ResetFreeCameraState);
        _sim = null;
        _network = null;
        Release("scene dispose",()=>_scene?.Dispose());
        _scene = null;
        Release("renderer dispose",()=>_renderer?.Dispose());
        _renderer = null;
        _camera = null;
        RetireActiveUserSession93();
        _shellConsumerLog.Add("unload: scene/renderer/audio owners cleared; release warnings logged separately");
    }

    private void DisposeFailedUserScene93(ShellLoad load)
    {
        var failed=load.UserFailedScene93;load.UserFailedScene93=null;
        if(failed is not null)
            SessionCleanup93.Run("failed user Scene release",failed.Dispose,ReportSessionCleanup93);
    }

    private void ReportSessionCleanup93(string name,Exception error)
    {
        string message=name+": "+error.Message;
        _shellMessage="Previous session cleanup warning: "+message;
        // A failed/closed diagnostic sink must not turn a handled release
        // failure back into a lost menu transition.
        try{_shellConsumerLog.Add("session cleanup failure: "+message);}catch(Exception){}
        try{DebugLog.Add(DebugSeverity.Error,"session-cleanup",message);}
        catch(Exception){try{Console.Error.WriteLine("session-cleanup: "+message);}catch(Exception){}}
    }

    // ------------------------------------------------------------- pause etc.
    /// <summary>VM clock field of a statics document, or null when unreadable.</summary>
    private static double? StaticsClock(string statics)
    {
        try
        {
            using JsonDocument doc=JsonDocument.Parse(statics);
            return doc.RootElement.TryGetProperty("clock",out JsonElement clock)&&
                clock.ValueKind==JsonValueKind.Number?clock.GetDouble():null;
        }
        catch(JsonException){return null;}
    }

    /// <summary>First differing path between two statics documents, for the failure
    /// detail. Compares the top-level scalars, then each library's statics and the
    /// host object table by their serialized text; scheduler-internal object fields
    /// are reported as object-table differences.</summary>
    private static string FirstStaticsDifference(string before,string after)
    {
        try
        {
            using JsonDocument left=JsonDocument.Parse(before);
            using JsonDocument right=JsonDocument.Parse(after);
            foreach(string key in new[]{"clock","identity","libraries","objects"})
            {
                bool hasLeft=left.RootElement.TryGetProperty(key,out JsonElement a);
                bool hasRight=right.RootElement.TryGetProperty(key,out JsonElement b);
                if(!hasLeft||!hasRight)return key;
                if(a.GetRawText()!=b.GetRawText())return key;
            }
            return "other";
        }
        catch(JsonException){return "unparseable";}
    }

    private void PauseShell(string reason)
    {
        // A later user/focus/confirmation pause supersedes the settings lease, even if already paused.
        if(_shellSettingsOpen)_settingsResumeDriver88=false;
        if (_shellState != ShellStateKind.Driver)
            return;
        _hornHeldActive=false;HornUp(immediate:true);
        _shellPausedWallStart = _shellWall.Elapsed.TotalMilliseconds;
        _pauseGlowStarted = _shellWall.Elapsed.TotalSeconds;
        _shellPausedSimClock = _clock;
        _shellRuleTimerAtPause = _shellRuleTimer;
        _audio?.PauseAll();
        SetShellState(ShellStateKind.Paused, reason);
    }

    private void ResumeShell(string reason)
    {
        if(_shellSettingsOpen)return; // No caller may resume behind an open Options dialog.
        if (_shellState != ShellStateKind.Paused)
            return;
        double pauseWall = _shellWall.Elapsed.TotalMilliseconds -
            _shellPausedWallStart;
        double simDrift = _clock - _shellPausedSimClock;
        double ruleDrift = _shellRuleTimer - _shellRuleTimerAtPause;
        bool ok = Math.Abs(simDrift) < 0.001 && Math.Abs(ruleDrift) < 0.001;
        RecordShellCheck("pause-freeze", ok,
            $"frozen {pauseWall:F0}ms wall: simClock drift {simDrift:F4}s, " +
            $"ruleTimer drift {ruleDrift:F4}s");
        _audio?.ResumeAll();
        SetShellState(ShellStateKind.Driver, reason);
    }

    private float ShellTurntableAngle()
    {
        if (_scene?.Turntables?.Tables is null)
            return 0f;
        float sum = 0f;
        foreach (var table in _scene.Turntables.Tables)
            sum += table.YawDeg;
        return sum;
    }

    private void ShellInjectThrottleOff()
    {
        _shellInjectThrottle = false;
        if (_sim is not null && _consistIndex < _sim.Trains.Count)
            _sim.Trains[_consistIndex].Throttle = false;
    }

    private void ReturnToMenu()
    {
        // Driver messages belong to the departing world. Cleanup runs below
        // and can still publish a fresh warning on the browser surface.
        if (_shellState is ShellStateKind.Driver or ShellStateKind.Paused)
            _shellMessage="";
        if (_scene is not null)
        {
            _shellSettings.LastRouteId = _shellSession?.RouteId;
            _shellSettings.LastSessionId = _shellSession?.Id;
            SessionCleanup93.Run("settings save on menu return",()=>_shellSettings.Save(_options.StateDir),ReportSessionCleanup93);
        }
        ShellInjectThrottleOff();
        SetShellState(ShellStateKind.MainMenu, "return-to-menu");
    }

    private void ExitShellApp()
    {
        try
        {
            _shellSettings.Save(_options.StateDir);
            _shellMessage = "exit requested; settings saved";
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            _shellMessage = "exit requested; settings could not be saved";
            DebugLog.Add(DebugSeverity.Warning, "settings", error.ToString());
        }
        if (_shellScenario is not null)
        {
            _shellExitArmed = true;
            _shellExitDelay = 3;
            _shellExitCode = 0;
        }
        else
        {
            Close();
        }
    }

    // -------------------------------------------------------------- settings
    private void ToggleShellSettingsPanel()
    { if(_shellSettingsOpen)CloseNativeSettings(true);else OpenNativeSettings(); }

    private void ToggleShellSetting(string id)
    {
        switch (id)
        {
            case "metric":
                _shellSettings.CycleUnitMode();
                break;
            case "fov":
                _shellSettings.FieldOfView = _shellSettings.FieldOfView switch
                {
                    60f => 70f, 70f => 75f, 75f => 55f, _ => 60f,
                };
                break;
            case "autopause":
                _shellSettings.AutoPauseOnFocusLoss =
                    !_shellSettings.AutoPauseOnFocusLoss;
                break;
            case "vsync":
                _shellSettings.VSync = !_shellSettings.VSync;
                break;
            case "volume":
                _shellSettings.SoundVolume=Math.Clamp(_shellSettings.SoundVolume,0,1);
                break;
             case "freemouse":
                 _shellSettings.SwapFreeCameraMouseButtons=!_shellSettings.SwapFreeCameraMouseButtons;
                 break;
             case "freefly":
                 _shellSettings.FreeCameraKeyboardFly=!_shellSettings.FreeCameraKeyboardFly;
                 CancelFreeCameraGesture();
                 break;
        }
        ApplyShellSettings();
        _shellSettings.Save(_options.StateDir);
        _shellConsumerLog.Add($"setting {id} -> {ShellSettingsSummary()}");
    }

    private string ShellSettingsSummary() =>
        $"{_shellSettings.EffectiveUnitMode} units " +
        $"({(_shellSettings.MetricUnits ? "km/h" : "mph")}) | " +
        $"de-rail {_shellSettings.DerailMode} | " +
        $"{_shellSettings.FieldOfView:F0} degree view | resolution {_shellSettings.ResolutionScalingLabel}";

    // ------------------------------------------------------ widget consumers
    private void ShellLabConsume(ShellWidget w)
    {
        Train? train = ActiveShellTrain();
        switch (w.Id)
        {
            case "stop":
                if (train is null)
                    ShellConsumer(w, "no active train");
                else
                {
                    bool applied = train.TryManualCommand(0f, false,
                        out string stopReason);
                    if (applied)
                        _gslHost?.SendControl(_consistIndex, dcc: 0f,
                            autopilotMode:NativeTrainControl.Manual,clearTarget: true);
                    ShellConsumer(w, applied
                        ? "TryManualCommand(0) applied (manual stop)"
                        : $"REFUSED: {stopReason}");
                }
                break;
            case "horn":
                if (train is not null)
                    HornBlast(train, 1.8f);
                ShellConsumer(w, train is null ? "no active train"
                    : "TrainzLabWindow.HornBlast -> original per-loco horn");
                break;
            case "lights":
                if (train is not null)
                    ToggleHeadlightCommand();
                ShellConsumer(w, train is null ? "no active train"
                    : $"Train.Headlight={train?.Headlight}");
                break;
            case "decouple":
                if (_shellState != ShellStateKind.Driver || train is null ||
                    train.Consumed || train.Vehicles.Count < 2)
                {
                    _shellMessage = "Select a coupled train in Driver before uncoupling.";
                    ShellConsumer(w, "REFUSED: " + _shellMessage);
                }
                else
                {
                    // Use the HUD's real coupling picker. Its selected cut
                    // enters TrainMembership.TrySplit, including live speed
                    // and control-owner validation at the time of the cut.
                    _uncouplePage = 0;
                    _driverAuxWindow = "Uncouple";
                    ShellConsumer(w, "Uncouple picker opened; select a coupling.");
                }
                break;
            case "dcc":
                if (train is null)
                    ShellConsumer(w, "no active train");
                else
                {
                    w.Value = w.Value <= 0f ? 1f : 0f;
                    bool dccApplied = train.TryManualCommand(w.Value, false,
                        out string dccReason);
                    if (dccApplied)
                        _gslHost?.SendControl(_consistIndex, dcc: w.Value,
                            autopilotMode:NativeTrainControl.Manual, clearTarget: true);
                    ShellConsumer(w, dccApplied
                        ? $"DCC {w.Value:F1} applied; Throttle={train.Throttle} Brake={train.Brake}"
                        : $"REFUSED: {dccReason}");
                }
                break;
            case "playsession":
            case "viewsessions":
                ShellConsumer(w, _shellSession is null
                    ? "REFUSED: no session selected in the widget lab"
                    : $"live://button/{w.Id} maps to the session launch path " +
                      $"({_shellSession.SourceIdentity})");
                break;
            default:
                ShellConsumer(w, w.Style is "browser" or "edit-box" or
                    "text-line"
                    ? "REFUSED: embedded browser/edit-box/text-line requires " +
                      "the native browser layer (not implemented here)"
                    : "REFUSED: no consumer mapped for this element");
                break;
        }
    }

    private string? _activeSelectedVehicleKey;
    private TrainSim? _activeSelectionSim;
    private Train? ActiveShellTrain()
    {
        if(HasSelectedNativeRouteManager)return null;
        // SourceKey is a content-local identity, reused in another route/save.
        // Only follow a moved physical car within its original live simulation.
        if(!ReferenceEquals(_activeSelectionSim,_sim))
        {
            _activeSelectionSim=_sim;
            _activeSelectedVehicleKey=null;
        }
        if(_sim is null || _sim.Trains.Count==0 || _consistIndex<0)return null;
        Train? train=_sim.Trains.ElementAtOrDefault(_consistIndex);
        // Splitting can move the selected physical car while its old manager
        // remains alive. Resolve ownership before replacing that car's identity.
        if(_activeSelectedVehicleKey is {} selected &&
            (train is null || train.Consumed || !train.Vehicles.Any(v=>v.SourceKey==selected)))
        {
            Train? owner=_sim.Trains.FirstOrDefault(t=>!t.Consumed&&t.Vehicles.Any(v=>v.SourceKey==selected));
            if(owner is not null){_consistIndex=_sim.Trains.IndexOf(owner);return owner;}
            if(_sim.ActiveCloneManagers.Count!=0&&
                _sim.TryCurrentQuickDriveVehicle(selected,out _,out var nativeOwner)&&nativeOwner is NativeManagerClone clone)
            {
                _quickDriveNativeSelection=new(_sim,clone,clone.ManagerIdentity);
                return null;
            }
        }
        if(train is {Consumed:false,Vehicles.Count:>0})
        {
            if(_activeSelectedVehicleKey is null||!train.Vehicles.Any(v=>v.SourceKey==_activeSelectedVehicleKey))
                _activeSelectedVehicleKey=train.Vehicles[0].SourceKey;
            return train;
        }
        // A contact merge can retire the selected manager. Keep selection on
        // the same physical car in its new manager, never on an arbitrary train.
        if(train is {Consumed:true} && _activeSelectedVehicleKey is {} key)
        {
            Train? owner=_sim.Trains.FirstOrDefault(t=>!t.Consumed&&t.Vehicles.Any(v=>v.SourceKey==key));
            if(owner is not null){_consistIndex=_sim.Trains.IndexOf(owner);return owner;}
        }
        return null;
    }

    private void ShellConsumer(ShellWidget w, string detail)
    {
        _shellLabFooter.Insert(0, $"{w.Id} [{w.State}] -> {detail}");
        while (_shellLabFooter.Count > 7)
            _shellLabFooter.RemoveAt(_shellLabFooter.Count - 1);
        _shellConsumerLog.Add($"widget {w.Id} [{w.State}] -> {detail}");
        Console.WriteLine($"shell-widget: {w.Id} -> {detail}");
    }

    // -------------------------------------------------------------- scenario
    private void BuildShellScenario(string name)
    {
        Title="TrainzLab — automated check: "+name+" (please leave controls untouched)";
        void Step(string label, Action? run = null, Func<bool>? done = null,
            int max = 900)
            => _shellSteps.Enqueue(new ShellStep
            { Name = label, Run = run, Done = done, MaxFrames = max });
        void Click(string id)
        {
            Step($"click {id}",() => ShellSyntheticClick(id), () => true);
            if(id=="hud-quickdrive")
                Step("choose QuickDrive from book dropdown",()=>ShellSyntheticClick("quickdrive-menu-entry"),()=>true);
        }
        void Capture(string capture)
            => Step($"capture {capture}", () => _shellPendingCapture = capture,
                () => _shellPendingCapture is null);
        void Assert(string label, Func<bool> ok, Func<string>? detail = null)
            => Step($"assert {label}",
                () => RecordShellCheck(label, ok(), detail?.Invoke()), () => true);
        void WaitFrames(int frames, string what)
        {
            int start = -1;
            Step($"wait {frames}f {what}", () => start = _shellFrame,
                () => start >= 0 && _shellFrame - start >= frames);
        }
        void WaitState(ShellStateKind state, string what, int max = 2400)
            => Step($"wait-state {state} ({what})", null,
                () => _shellState == state, max);
        UiControl? Ctl(string id) => _shellControls.FirstOrDefault(c => c.Id == id);

        // ---- AVD-5: pointer fixtures ----------------------------------------
        // The three AVD-5 scenarios inject samples into the one PointerRouter so the
        // real press/release consumer runs (HandleUiPointer hit test, camera gesture,
        // compass placement). They never call ShellSyntheticClick.
        void PointerFixture(bool on) => Step($"pointer fixture {(on ? "on" : "off")}",
            () => { _pointerRouter.FixtureMode = on; if (!on) _pointerRouter.Clear(); });
        Vector2 PixelOf(string id)
        {
            UiControl c = Ctl(id) ?? throw new InvalidOperationException(
                $"control '{id}' is not laid out");
            float scale = MathF.Max(.1f, _ui!.Scale);
            return new Vector2((c.X + c.W / 2f) * scale, (c.Y + c.H / 2f) * scale);
        }
        Vector2 GroundPixel(float x = .5f, float y = .72f)
            => new(ClientSize.X * x, ClientSize.Y * y);
        void PointerDown(string id, PointerSource source = PointerSource.Mouse)
            => Step($"pointer down {id}",
                () => _pointerRouter.EnqueueFixture(PointerPhase.Down, PixelOf(id), source));
        void PointerUp(string id, PointerSource source = PointerSource.Mouse)
            => Step($"pointer up {id}",
                () => _pointerRouter.EnqueueFixture(PointerPhase.Up, PixelOf(id), source));
        void PointerTap(string id, PointerSource source = PointerSource.Mouse)
        {
            PointerDown(id, source);
            WaitFrames(1, $"pointer down {id}");
            PointerUp(id, source);
            WaitFrames(1, $"pointer up {id}");
        }
        void PointerDownAt(Func<Vector2> pixel, PointerSource source = PointerSource.Mouse,
            PointerButton button = PointerButton.Primary, int pointerId = 0)
            => Step("pointer down on the ground", () => _pointerRouter.EnqueueFixture(
                PointerPhase.Down, pixel(), source, pointerId, button));
        void PointerUpAt(Func<Vector2> pixel, PointerSource source = PointerSource.Mouse,
            PointerButton button = PointerButton.Primary, int pointerId = 0)
            => Step("pointer up on the ground", () => _pointerRouter.EnqueueFixture(
                PointerPhase.Up, pixel(), source, pointerId, button));
        void PointerCancelAt(Func<Vector2> pixel, PointerSource source = PointerSource.Mouse,
            int pointerId = 0)
            => Step("pointer cancel", () => _pointerRouter.EnqueueFixture(
                PointerPhase.Cancel, pixel(), source, pointerId));
        void EnterFreeRoamByPointer(PointerSource source = PointerSource.Mouse)
        {
            PointerTap("hud-camera", source);
            WaitFrames(2, "camera menu");
            PointerTap("hud-view-3", source);
            WaitFrames(2, "free roaming view");
        }
        void LeaveFreeRoamForAcceptance()
        {
            Step("cleanup: leave free roam", () => SelectDriverCamera("Lineside view"));
            Step("cleanup: reset free camera state", () => ResetFreeCameraState());
            WaitFrames(2, "cleanup");
        }
        void AssertReferenceSize()
            => Assert("capture size is the reference aspect (1600x763 or 1600x900)",
                () => ClientSize.X == 1600 && ClientSize.Y is 763 or 900,
                () => $"{ClientSize.X}x{ClientSize.Y}");

        // Native free-roam contract, executed against original ARM helpers in
        // artifacts/bugfix-20261022/freecamera-native-review: an orbit about an
        // eased ground pivot, not a locked eye, and dolly instead of FOV zoom.
        // Height clearance may keep easing after a gesture stops; compare the
        // pivot and horizontal orbit rather than requiring a frozen Eye.Y.
        bool NativeOrbitOwned()
        {
            if(_camera is null || !_nativeRoamingCamera.IsAdopted ||
                _cameraService.Mode!=NativeCameraService.CAMERA_ROAMING ||
                _cameraService.PositionLocked)return false;
            Vector3 raw=_nativeRoamingCamera.CurrentGroundPivot-
                _camera.Forward*_nativeRoamingCamera.CurrentDollyDistance;
            return (_camera.Position-_cameraService.Position).Length<.0001f&&
                (_camera.Position-_nativeRoamingCamera.Eye).Length<.0001f&&
                MathF.Abs(raw.X-_camera.Position.X)<.001f&&
                MathF.Abs(raw.Z-_camera.Position.Z)<.001f&&
                _camera.Yaw==_nativeRoamingCamera.Yaw&&_camera.Pitch==_nativeRoamingCamera.Pitch&&
                float.IsFinite(_camera.Position.Y);
        }
        bool SameNativePivot(Vector3 pivot) =>
            (_nativeRoamingCamera.CurrentGroundPivot-pivot).Length<.0001f;
        void FrameNativeOrbit(Vector3 ground,Vector3 offset)
        {
            if(TerrainHeightAt(ground.X,ground.Z) is float floor)ground.Y=floor;
            // Original normal dolly minimum is10m. These deterministic fixture
            // poses must obey it rather than fighting the live owner each frame.
            if(offset.Length<12f)offset=Vector3.Normalize(offset)*12f;
            _camera!.Position=ground+offset;_camera.LookAt(ground);
            _cameraService.Adopt(_camera);AdoptNativeRoamingPose(ground);
            _nativeRoamingCamera.StopTravel();PublishNativeRoamingCamera(0);
        }
        void TurnNativeOrbitTo(float yaw,float pitch)
        {
            float delta=MathF.Atan2(MathF.Sin(yaw-_nativeRoamingCamera.Yaw),
                MathF.Cos(yaw-_nativeRoamingCamera.Yaw));
            _nativeRoamingCamera.Turn(delta,pitch-_nativeRoamingCamera.Pitch);
            PublishNativeRoamingCamera(0);
        }

        switch (name)
        {
            case "source-help78":
                BuildSourceHelp78Scenario();
                break;
            case "browser-text78":
                BuildBrowserText78Scenario();
                break;
            case "commodity78":
            case "commodity78-cold":
                BuildCommodity78Scenario(name=="commodity78-cold");
                break;
            case "commodity-industry78":
            case "commodity-industry78-cold":
                BuildCommodityIndustry78Scenario(name=="commodity-industry78-cold");
                break;
            case "extra-content78":
                BuildExtraContent78Scenario();
                break;
            case "railyard74":
                BuildRailyard74Scenario();
                break;
            case "railyard-vehicle-controls78":
                BuildRailyardVehicleControls78Scenario();
                break;
            case "source-commands78":
                BuildSourceCommands78Scenario(false);
                break;
            case "source-commands78-bm":
                BuildSourceCommands78Scenario(false,"british-midlands");
                break;
            case "source-commands78-cold":
                BuildSourceCommands78Scenario(true);
                break;
            case "ui-camera-feedback85":
                BuildUiCameraFeedback85Scenario();break;
            case "ui-radio-feedback76":
                BuildUiRadioFeedback76Scenario();
                break;
            case "ui-shared-feedback77":
                BuildUiSharedFeedback77Scenario();
                break;
            case "driver-order-motion77":
                BuildDriverOrderMotion77Scenario();
                break;
            case "hst-cab-reference122":
                BuildHstCabReference122Scenario();
                break;
            case "ui-reference74":
                BuildUiReference74Scenario();
                break;
            case "session-previews83":
                BuildSessionPreviews83Scenario();
                break;
            case "map-options-indicator81":
                BuildMapOptionsIndicator81Scenario();
                break;
            case "driver-roster-animation76":
                BuildDriverRosterAnimation76Scenario();
                break;
            case "driver-roster-icons83":
                BuildDriverRosterIcons83Scenario();
                break;
            case "natural-runaround83":
                BuildNaturalRunaround83Scenario();
                break;
            case "runaround-resume83":
                BuildRunaroundResume83Scenario();
                break;
            case "runaround-resume83-cold":
                BuildRunaroundResume83Scenario(cold:true);
                break;
            case "full-window-cold111-write":
                if(Environment.GetEnvironmentVariable("TRAINZLAB_SESSION_MILESTONE132")=="1")BuildSessionMilestone132Scenario(cold:false);
                else BuildFullWindowCold111Scenario();
                break;
            case "full-window-cold111-read":
                if(Environment.GetEnvironmentVariable("TRAINZLAB_SESSION_MILESTONE132")=="1")BuildSessionMilestone132Scenario(cold:true);
                else BuildFullWindowCold111Scenario(cold:true);
                break;
            case "tutorial-entry121-intro":
                BuildTutorialEntry121Scenario("447264-100024");break;
            case "tutorial-entry121-dcc":
                BuildTutorialEntry121Scenario("61119-100002");break;
            case "tutorial-entry121-cab":
                BuildTutorialEntry121Scenario("61119-100008");break;
            case "tutorial-flash111":
                BuildTutorialFlash111Scenario();break;
            case "focused115":
                // One visible process, one loaded world at a time. Each source
                // scenario retains its real route/profile and own observations.
                BuildBlackForestAcceptance111(Capture);
                Step("finish Black Forest and release its world",()=>
                {
                    _runaroundRestoreAdopted93=null;_browserSaveOverride=null;
                    _uiFixturePointer=null;_uiFixtureDown=false;ReturnToMenu();
                });
                BuildQuickDrivePopups111Scenario();
                Step("finish QuickDrive and release its world",()=>
                {
                    _runaroundRestoreAdopted93=null;_browserSaveOverride=null;
                    _uiFixturePointer=null;_uiFixtureDown=false;ReturnToMenu();
                });
                BuildSteamChuff113Scenario();
                break;
            case "black-forest111":
                BuildBlackForestAcceptance111(Capture);break;
            case "mission-industry84":
                BuildIndustryNatural84Scenario();
                break;
            case "steam-smoke":
                BuildSteamSmokeScenario();
                break;
            case "steam-smoke-cold-restore":
                BuildSteamColdRestoreScenario();
                break;
            case "final-review121":
                BuildFinalReview121Scenario();break;
            case "coupler-global120":
                BuildCouplerGlobal120Scenario(false);
                break;
            case "coupler-global120-cold":
                BuildCouplerGlobal120Scenario(true);
                break;
            case "native-sparks118":
                BuildNativeSparks118Scenario();
                break;
            case "native-derail-warning":
                BuildNativeDerailWarningScenario();
                break;
            case "native-derail-warning-cold-restore":
                BuildNativeDerailWarningColdRestoreScenario();
                break;
            case "authored-triggers":
                BuildAuthoredTriggerScenario();
                break;
            case "authored-triggers-cold-restore":
                BuildAuthoredTriggerColdRestoreScenario();
                break;
            case "realistic-motor":
                BuildRealisticMotorScenario();
                break;
            case "realistic-motor-cold-restore":
                BuildRealisticMotorColdRestoreScenario();
                break;
            // M6 in-world save/restore matrix (task-80): gated by TRAINZLAB_M6_MATRIX=1 and only
            // reachable from the window runner; interactive/default behavior is unchanged.
            case "m6-save2-matrix":
                BuildM6MatrixScenario(false);
                break;
            case "m6-save2-load":
                BuildM6MatrixScenario(true);
                break;
            case "authored-lifecycle":
                BuildAuthoredLifecycleScenario();
                break;
            case "authored-lifecycle-cold-restore":
                BuildAuthoredLifecycleColdRestoreScenario();
                break;
            case "authored-driver-ownership":
                BuildDriverOwnershipScenario();
                break;
            case "authored-driver-ownership-cold":
                BuildDriverOwnershipColdScenario();
                break;
            case "driver-catalogue78":
                BuildDriverCatalogue78Scenario(false);
                break;
            case "driver-catalogue78-cold":
                BuildDriverCatalogue78Scenario(true);
                break;
            case "map-lifecycle74":
                BuildMapLifecycle74Scenario();return;
            case "map-source-names74":
                BuildMapSourceNames74Scenario();
                break;
            case "vehicle-animation":
                BuildVehicleAnimationScenario();break;
            case "source-session-browser83":
                BuildSourceSessionBrowser83Scenario(false);break;
            case "source-session-browser83-cold":
                BuildSourceSessionBrowser83Scenario(true);break;
            case "source-driver-ticker83":
                BuildSourceDriverTicker83Scenario(false);break;
            case "source-driver-ticker83-cold":
                BuildSourceDriverTicker83Scenario(true);break;
            case "route-quickdrive118":
                BuildRouteQuickDrive118Scenario("writer");break;
            case "route-quickdrive118-reader":
                BuildRouteQuickDrive118Scenario("reader");break;
            case "quickdrive-popups111":
                BuildQuickDrivePopups111Scenario();break;
            case "quickdrive-window83":
                BuildQuickDriveWindow83Scenario(false);break;
            case "quickdrive-window83-cold":
                BuildQuickDriveWindow83Scenario(true);break;
            case "ui-motion83":
                BuildUiMotion83Scenario();break;
            case "window-lifecycle83":
                BuildWindowLifecycle83Scenario();break;
            case "window-lifecycle-driver83":
                BuildWindowLifecycle83Scenario(true);break;
            case "steam-chuff83":
                BuildSteamChuff83Scenario();break;
            case "steam-chuff113":
                BuildSteamChuff113Scenario();break;
            case "messages-overflow83":
                BuildSourceMessagesOverflow83Scenario();break;
            case "vehicle-animation-routes":
                BuildVehicleAnimationRoutesScenario();break;
            case "vehicle-animation-cold-restore":
                BuildVehicleAnimationColdScenario();break;
            case "vehicle-visibility83":
                BuildVehicleVisibility83Scenario();break;
            case "vehicle-mesh-slots":
                BuildVehicleMeshSlotsScenario();break;
            case "vehicle-mesh-slots-cold-restore":
                BuildVehicleMeshSlotsColdScenario();break;
            case "vehicle-mesh-pending":
                BuildVehicleMeshPendingScenario();break;
            case "vehicle-mesh-pending-cold-restore":
                BuildVehicleMeshPendingColdScenario();break;
            case "vehicle-cargo":
                BuildVehicleCargoScenario();break;
            case "vehicle-cargo-cold-restore":
                BuildVehicleCargoColdScenario();break;
            case "vehicle-sound-scripts":
                BuildVehicleSoundScriptsScenario(false);break;
            case "world-raw-sounds":
                BuildWorldRawSoundScenario();break;
            case "world-raw-compiled78":
                BuildWorldRawCompiledScenario();break;
            case "messages-source78":
                BuildSourceMessages78Scenario(false);break;
            case "messages-source78-cold":
                BuildSourceMessages78Scenario(true);break;
            case "source-achievements78":
                BuildSourceAchievements78Scenario();break;
            case "source-achievements-award78":
                BuildSourceAchievementAward78Scenario();break;
            case "queue-gestures78":
                BuildQueueGestures78Scenario(false);break;
            case "queue-gestures78-cold":
                BuildQueueGestures78Scenario(true);break;
            case "settings-controls18":
                BuildSettingsControls18Scenario();break;
            case "settings-editor18":
                BuildSettingsEditor18Scenario();break;
            case "loading-source74":
                BuildLoadingSource74Scenario();break;
            case "vehicle-sound-scripts-cold":
                BuildVehicleSoundScriptsScenario(true);break;
            case "cab-fixed118":
                BuildCabFixed118Scenario(false);break;
            case "cab-fixed118-cold":
                BuildCabFixed118Scenario(true);break;
            case "cab-firebox":
                BuildCabFireBoxScenario(false);break;
            case "cab-firebox-cold":
                BuildCabFireBoxScenario(true);break;
            case "steam-safety":
                BuildSteamSafetyScenario();
                break;
            case "steam-safety-cold-restore":
                BuildSteamSafetyColdScenario();
                break;
            case "scenery-audio-save":
                BuildSceneryAudioSaveScenario(false);
                break;
            case "scenery-audio-cold-restore":
                BuildSceneryAudioSaveScenario(true);
                break;
            case "video-resolution74":
                BuildVideoResolution74Scenario();
                break;
            case "surface-raster78":
                BuildSurfaceRaster78Scenario(false);break;
            case "ui-precision83":
                BuildUiPrecision83Scenario();break;
            case "ui-temporal83":
                BuildUiTemporal83Scenario();break;
            case "mission-passenger83":
                BuildMissionPassenger83Scenario();break;
            case "mission-navigation83":
                BuildMissionNavigation83Scenario();break;
            case "mission-navigation83-cold":
                BuildMissionNavigation83Scenario(true);break;
            case "mission-pilot83-cold":
                BuildMissionPilot83Scenario(true);
                break;
            case "mission-pilot83":
                BuildMissionPilot83Scenario();break;
            case "surface-raster78-restart":
                BuildSurfaceRaster78Scenario(true);break;
            case "paused-source78":
                BuildPausedSource78Scenario();break;
            case "current-route-actions":
                BuildQuickDriveRouteActionsScenario(false);break;
            case "current-route-actions-cold":
                BuildQuickDriveRouteActionsScenario(true);break;
            case "spawned-bogies":
                BuildSpawnedBogieScenario();
                break;
            case "full-ui74":
                BuildFullUi74Scenario(Step,Click,Capture,Assert,WaitFrames,WaitState);
                break;
            case "quickdrive-placement":
                BuildQuickDrivePlacementScenario();
                break;
            case "quickdrive-placement-restore":
                BuildQuickDrivePlacementRestoreScenario();
                break;
            case "gameplay":
            {
                Capture("main-menu");
                Step("load gameplay route",()=>BeginShellLoad(_shellMenu!.Sessions("outback-australia").First()));
                WaitState(ShellStateKind.Driver,"gameplay driver",4800);
                Capture("driver-hud");
                Camera.Pose cameraEnvelope=default;bool envelopeValid=false;
                Step("record the pre-free camera pose",()=>{cameraEnvelope=_camera!.CapturePose();envelopeValid=true;});
                Step("free camera",()=>SelectDriverCamera("Free roaming view"));
                WaitFrames(3,"free mode layout");
                Assert("free roaming enters a live pose",()=>FreeCameraRoaming&&_camera!.Position==_cameraService.Position&&_camera.Yaw==_cameraService.Yaw&&_camera.Pitch==_cameraService.Pitch&&float.IsFinite(_camera.Position.X)&&float.IsFinite(_camera.Position.Y)&&float.IsFinite(_camera.Position.Z));
                Assert("roaming shows both original camera buttons with move selected",()=>_shellControls.Any(c=>c.Id=="hud-free-look")&&_shellControls.Any(c=>c.Id=="hud-free-move")&&DriverButtonSelected("hud-free-move")&&!DriverButtonSelected("hud-free-look"));
                Vector3 camPosition=default,orbitPivot=default;float heading=0,tilt=0;
                Step("optional keyboard fly enabled",()=>_shellSettings.FreeCameraKeyboardFly=true);
                Step("roaming arrow look",()=>{camPosition=_camera!.Position;orbitPivot=_nativeRoamingCamera.CurrentGroundPivot;heading=_camera.Yaw;tilt=_camera.Pitch;ApplyFreeCameraMovement(new FreeCameraAxes(true,false,false,false,false,false,false),.1f);});
                Assert("roaming arrow look turns around its stationary ground pivot",()=>SameNativePivot(orbitPivot)&&_camera!.Yaw==heading&&_camera.Pitch!=tilt&&_cameraService.Position==_camera.Position&&!_nativeRoamingCamera.TravelEnabled);
                Step("return to native terrain orbit",()=>_shellSettings.FreeCameraKeyboardFly=false);
                Step("roaming pointer orbit",()=>{camPosition=_camera!.Position;orbitPivot=_nativeRoamingCamera.CurrentGroundPivot;heading=_camera.Yaw;tilt=_camera.Pitch;RotateFreeCamera(80,20);});
                Assert("roaming turn orbits a fixed ground pivot through the native owner",()=>
                    _camera!.Yaw!=heading&&_camera.Pitch!=tilt&&(_camera.Position-camPosition).Length>.01f&&
                    SameNativePivot(orbitPivot)&&NativeOrbitOwned());
                float fovBefore=0,zoomBefore=0,dollyBefore=0,requestedBefore=0;
                Step("roaming dolly",()=>{fovBefore=_camera!.EffectiveFovDegrees;zoomBefore=_camera.Zoom;dollyBefore=_nativeRoamingCamera.CurrentDollyDistance;requestedBefore=_nativeRoamingCamera.DesiredDollyDistance;ZoomFreeCamera(3);});
                Assert("roaming wheel follows native dolly law and leaves FOV unchanged",()=>
                    MathF.Abs(_nativeRoamingCamera.DesiredDollyDistance-Math.Clamp(requestedBefore-3f*Math.Clamp(MathF.Abs(requestedBefore*3f*.1f),5f,2500f),10f,350f))<.0001f&&
                    _nativeRoamingCamera.CurrentDollyDistance<dollyBefore&&_camera!.Zoom==zoomBefore&&
                    _camera.EffectiveFovDegrees==fovBefore&&_camera.FovDegrees==_shellSettings.FieldOfView&&NativeOrbitOwned());
                Capture("free-move");
                Click("hud-free-look");
                WaitFrames(2,"locked look layout");
                Assert("locked look control switches modes and keeps both buttons",()=>FreeCameraLockedLook&&_shellControls.Any(c=>c.Id=="hud-free-move")&&_shellControls.Any(c=>c.Id=="hud-free-look")&&DriverButtonSelected("hud-free-look")&&!DriverButtonSelected("hud-free-move"));
                Step("rotate-mode drag",()=>{camPosition=_camera!.Position;orbitPivot=_nativeRoamingCamera.CurrentGroundPivot;heading=_camera.Yaw;tilt=_camera.Pitch;RotateFreeCamera(-70,30);});
                Assert("rotate-mode drag orbits its fixed pivot",()=>(_camera!.Position-camPosition).Length>.01f&&_camera.Yaw!=heading&&_camera.Pitch!=tilt&&SameNativePivot(orbitPivot)&&NativeOrbitOwned());
                Step("rotate-mode keyboard adaptation",()=>{camPosition=_camera!.Position;orbitPivot=_nativeRoamingCamera.CurrentGroundPivot;heading=_camera.Yaw;ApplyFreeCameraMovement(new FreeCameraAxes(false,false,false,true,false,false,false),.1f);});
                Assert("rotate-mode keyboard adaptation keeps the pivot while changing orbit yaw",()=>SameNativePivot(orbitPivot)&&_camera!.Yaw>heading&&(_camera.Position-camPosition).Length>.01f&&NativeOrbitOwned());
                WaitFrames(2,"world compass");
                Assert("the world-space compass is on the ground in the free view",()=>
                    FreeRoamCompassVisible&&FreeRoamCompassPlaced&&FreeRoamCompassDrawn&&
                    FreeRoamCompassTerrainHeight(FreeRoamCompassPosition.X,FreeRoamCompassPosition.Z) is float ground&&
                    Math.Abs(FreeRoamCompassPosition.Y-(ground+FreeRoamCompassLift))<.01f&&
                    FreeRoamCompassGroundError<.02f&&
                    _freeCameraButton is null&&!_freeCameraGestureActive);
                Capture("free-camera-compass");
                Vector3 gameplayCompass=default;int gameplayRoseHash=0;
                Step("turn the camera away from north",()=>
                {
                    gameplayCompass=FreeRoamCompassPosition;
                    gameplayRoseHash=FreeRoamCompassRoseVertexHash;
                    RotateFreeCamera(90,0);
                });
                WaitFrames(2,"world compass after a drag");
                Assert("the compass keeps world north through a camera drag",()=>
                    FreeRoamCompassDrawn&&FreeRoamCompassPosition==gameplayCompass&&
                    FreeRoamCompassRoseVertexHash==gameplayRoseHash&&
                    FreeRoamCompassRoseNorthZ<FreeRoamCompassPosition.Z);
                Step("leave the free camera",()=>SelectDriverCamera("Lineside view"));
                Assert("free-camera exit restores the previous pose",()=>envelopeValid&&!FreeCameraActive&&_camera!.Position==cameraEnvelope.Position&&_camera.Zoom==cameraEnvelope.Zoom&&_camera.FovDegrees==cameraEnvelope.FovDegrees);
                Step("camera modes after free roam",()=>{SelectDriverCamera("Map view");SelectDriverCamera("Chase view");SelectDriverCamera("Lineside view");});
                Assert("external/tracking/map modes keep a finite camera and owner",()=>_camera is not null&&float.IsFinite(_camera.Position.X)&&float.IsFinite(_camera.Position.Y)&&float.IsFinite(_camera.Position.Z)&&_cameraService.Mode==NativeCameraService.CAMERA_TRACKING&&NativeDriverCameraOwner() is { } owner&&owner.Zoom==_camera.Zoom);
                JunctionOverlay.Arrow? arrow=null;Vector2 hitPoint=default;int direction=0;
                Step("frame an unlocked junction",()=>
                {
                    // The junction overlay is framed through the same free-roam camera owner.
                    SelectDriverCamera("Free roaming view");
                    int v=Enumerable.Range(0,_network!.VertexCount).First(v=>_network.IsSwitch(v)&&!_network.IsVertexAlias(v)&&!_sim!.IsVertexLockedByAnyTrain(v));
                    TeleportCamera(_network.Vertex(v),new Vector3(30,30,30));
                });
                WaitFrames(3,"junction draw");
                Step("press junction without switching",()=>
                {
                    arrow=_junctionOverlay!.Arrows.First(a=>!a.Selected && !_sim!.IsVertexLockedByAnyTrain(a.Vertex) && UiControlAt(a.HitPoint/_ui!.Scale) is null);
                    hitPoint=arrow.HitPoint/_ui!.Scale;direction=_network!.GetSwitchDirection(arrow.Vertex,arrow.Incoming);
                    _uiFixturePointer=hitPoint;_uiFixtureDown=true;HandleUiPointer(hitPoint,true,true);
                    RecordShellCheck("arrow press does not actuate",_network.GetSwitchDirection(arrow.Vertex,arrow.Incoming)==direction,null);
                    HandleUiPointer(hitPoint+new Vector2(20,0),false,true);
                    HandleUiPointer(hitPoint,false,false);_uiFixtureDown=false;
                    RecordShellCheck("drag across arrow does not actuate",_network.GetSwitchDirection(arrow.Vertex,arrow.Incoming)==direction,null);
                    HandleUiPointer(hitPoint,true,true);HandleUiPointer(hitPoint,false,false);
                    RecordShellCheck("completed tap changes junction",_network.GetSwitchDirection(arrow.Vertex,arrow.Incoming)==arrow.BranchIndex,null);
                    _uiFixturePointer=null;_uiFixtureDown=null;
                });
                Capture("junction-camera");
                Click("driver-pause");Capture("pause-glow");
                Click("hud-menu");Click("hud-options");Step("video settings",()=>_settingsTab=3);WaitFrames(2,"settings layout");
                // SETTINGS-REF-2: the Video page is the original Resolution
                // Scaling page again; the six port display rows are gone.
                Assert("video page is the original Resolution Scaling page",()=>_settingsTab==3&&
                    SettingsTextDrawn.Contains("Resolution Scaling:")&&
                    SettingsTextDrawn.Contains("Faster")&&
                    _shellControls.All(c=>c.Id is not ("set-freemouse" or "set-fov")));
                Capture("camera-settings");
                Step("click the resolution slider",()=>ShellSyntheticClick("set-res-scaling"));
                Assert("resolution slider click persists a restart preference",()=>{
                    string path=ShellSettings.PathFor(_options.StateDir);
                    if(!File.Exists(path))return false;
                    using var document=System.Text.Json.JsonDocument.Parse(File.ReadAllText(path));
                    return document.RootElement.TryGetProperty("ResolutionScaling",out var value)&&
                        value.ValueKind==System.Text.Json.JsonValueKind.Number&&value.GetDouble()<1;
                });
                Click("settings-cancel");
                break;
            }
            case "hud-scale":
                QueueHudScaleAcceptance(Step,Capture,Assert);
                break;
            case "free-roam":
            {
                // I3b/I3d: the two original free-camera controls and the original
                // world-space 3-D compass tool, driven through the same live
                // consumers the window uses.
                Capture("main-menu");
                Step("load free-roam route",()=>BeginShellLoad(_shellMenu!.Sessions("outback-australia").First()));
                WaitState(ShellStateKind.Driver,"free-roam driver",4800);
                Step("restore scenario focus",()=>ShellFocusChanged(true));
                WaitFrames(6,"free-roam driver frames");
                Camera.Pose envelope=default;bool envelopeValid=false;
                Step("record the previous camera pose",()=>{envelope=_camera!.CapturePose();envelopeValid=true;});
                // Enter through the real camera menu widget, not a test-only setter.
                Click("hud-camera");WaitFrames(1,"camera menu");
                Click("hud-view-3");WaitFrames(2,"roaming mode");
                Assert("camera menu enters ROAMING with an initialised pose",()=>
                    FreeCameraRoaming&&_driverCameraMode=="Free roaming view"&&
                    _camera!.Position==_cameraService.Position&&
                    _cameraService.Mode==NativeCameraService.CAMERA_ROAMING&&
                    float.IsFinite(_camera.Position.X)&&float.IsFinite(_camera.Position.Y)&&
                    float.IsFinite(_camera.Position.Z));
                Assert("entry pose is sane (native downward orbit, above the local terrain)",()=>
                    _camera!.Pitch>=-MathF.PI*.5f&&_camera.Pitch<=0f&&NativeOrbitOwned()&&
                    (_scene!.Assets.Terrain.SampleSurfaceHeight(_camera.Position.X,_camera.Position.Z) is not float floor||
                     _camera.Position.Y>=floor+1f));
                WaitFrames(1,"camera owner publication");
                Assert("world+0x20 camera owner is the one camera service",()=>
                {
                    if(NativeDriverCameraOwner() is not { } owner)return false;
                    float sectorX=owner.DriverSectorX*720f,sectorY=owner.DriverSectorY*720f;
                    return Math.Abs(owner.Position.X+sectorX-_camera!.Position.X)<.01f&&
                        Math.Abs(owner.Position.Y+sectorY+_camera.Position.Z)<.01f&&
                        Math.Abs(owner.Position.Z-_camera.Position.Y)<.01f&&
                        owner.Yaw==_cameraService.Yaw&&owner.Pitch==_cameraService.Pitch&&
                        owner.Zoom==_cameraService.Zoom;
                });
                Vector3 position=default,pivot=default;float yaw=0,pitch=0;
                Step("default held terrain and touch controls",CheckFreeCameraTerrainGestures);
                Step("optional keyboard fly enabled",()=>_shellSettings.FreeCameraKeyboardFly=true);
                Step("roaming up-arrow look",()=>{position=_camera!.Position;pivot=_nativeRoamingCamera.CurrentGroundPivot;yaw=_camera.Yaw;pitch=_camera.Pitch;ApplyFreeCameraMovement(new FreeCameraAxes(true,false,false,false,false,false,false),.2f);});
                Assert("roaming up-arrow turns without translating its compass",()=>
                    SameNativePivot(pivot)&&_camera!.Yaw==yaw&&_camera.Pitch!=pitch&&
                    _cameraService.Position==_camera.Position&&_freeCameraButton is null&&!_nativeRoamingCamera.TravelEnabled);
                Step("roaming right-arrow look",()=>{pivot=_nativeRoamingCamera.CurrentGroundPivot;yaw=_camera!.Yaw;ApplyFreeCameraMovement(new FreeCameraAxes(false,false,false,true,false,false,false),.2f);});
                Assert("roaming right-arrow changes heading about a fixed compass",()=>SameNativePivot(pivot)&&_camera!.Yaw!=yaw&&!_nativeRoamingCamera.TravelEnabled);
                Step("roaming native orbit turn",()=>{position=_camera!.Position;pivot=_nativeRoamingCamera.CurrentGroundPivot;yaw=_camera.Yaw;pitch=_camera.Pitch;RotateFreeCamera(120,-40);});
                Assert("native orbit turn changes yaw and pitch about the fixed compass",()=>
                    _camera!.Yaw!=yaw&&_camera.Pitch!=pitch&&SameNativePivot(pivot)&&NativeOrbitOwned());
                float clampedPitch=0;
                Step("clamp pitch",()=>{RotateFreeCamera(0,10000);clampedPitch=_camera!.Pitch;RotateFreeCamera(0,-20000);});
                Assert("pitch stays clamped in both free modes",()=>
                    Math.Abs(clampedPitch+MathF.PI*.5f)<1e-4f&&
                    Math.Abs(_camera!.Pitch)<1e-4f,
                    ()=>$"native roaming elevation bounds [-pi/2,0]: down={clampedPitch}, level={_camera!.Pitch}");
                Step("restore native terrain orbit after optional keyboard adaptation",()=>{
                    _shellSettings.FreeCameraKeyboardFly=false;
                    FrameNativeOrbit(_nativeRoamingCamera.CurrentGroundPivot,new Vector3(0,24,36));
                });
                float fov=0,zoom=0,distance=0,request=0;
                Step("roaming dolly in",()=>{fov=_camera!.EffectiveFovDegrees;zoom=_camera.Zoom;distance=_nativeRoamingCamera.CurrentDollyDistance;request=_nativeRoamingCamera.DesiredDollyDistance;ZoomFreeCamera(2);});
                Assert("wheel changes native dolly distance without narrowing FOV",()=>
                    MathF.Abs(_nativeRoamingCamera.DesiredDollyDistance-Math.Clamp(request-2f*Math.Clamp(MathF.Abs(request*2f*.1f),5f,2500f),10f,350f))<.0001f&&
                    _nativeRoamingCamera.CurrentDollyDistance<distance&&_camera!.Zoom==zoom&&
                    _camera.EffectiveFovDegrees==fov&&_camera.FovDegrees==_shellSettings.FieldOfView&&NativeOrbitOwned());
                Step("roaming dolly out",()=>{request=_nativeRoamingCamera.DesiredDollyDistance;ZoomFreeCamera(-2);});
                Assert("dolly out follows the native nonlinear request law and keeps FOV",()=>
                    MathF.Abs(_nativeRoamingCamera.DesiredDollyDistance-Math.Clamp(request+2f*Math.Clamp(MathF.Abs(request*-2f*.1f),5f,2500f),10f,350f))<.0001f&&
                    _camera!.Zoom==zoom&&_camera.EffectiveFovDegrees==fov&&NativeOrbitOwned());
                Capture("free-roam");
                Click("hud-free-look");WaitFrames(2,"locked look");
                Assert("locked look is a distinct mode with both original camera buttons",()=>
                    FreeCameraLockedLook&&!_cameraService.PositionLocked&&NativeOrbitOwned()&&
                    _shellControls.Any(c=>c.Id=="hud-free-move")&&
                    _shellControls.Any(c=>c.Id=="hud-free-look")&&
                    DriverButtonSelected("hud-free-look")&&
                    !DriverButtonSelected("hud-free-move"));
                Step("rotate-mode drag",()=>{position=_camera!.Position;pivot=_nativeRoamingCamera.CurrentGroundPivot;yaw=_camera.Yaw;pitch=_camera.Pitch;RotateFreeCamera(-90,35);});
                Assert("rotate-mode drag changes yaw/pitch around its fixed ground pivot",()=>
                    (_camera!.Position-position).Length>.01f&&_camera.Yaw!=yaw&&_camera.Pitch!=pitch&&SameNativePivot(pivot)&&NativeOrbitOwned());
                Step("rotate-mode keyboard adaptation",()=>{position=_camera!.Position;pivot=_nativeRoamingCamera.CurrentGroundPivot;yaw=_camera.Yaw;pitch=_camera.Pitch;ApplyFreeCameraMovement(new FreeCameraAxes(true,false,false,false,false,false,false),.2f);});
                Assert("rotate-mode keyboard adaptation changes orbit pitch around its fixed pivot",()=>
                    SameNativePivot(pivot)&&_camera!.Pitch!=pitch&&_camera.Yaw==yaw&&NativeOrbitOwned());
                Step("rotate-mode dolly",()=>{position=_camera!.Position;pivot=_nativeRoamingCamera.CurrentGroundPivot;distance=_nativeRoamingCamera.CurrentDollyDistance;ZoomFreeCamera(2);});
                Assert("rotate-mode dolly moves the eye while preserving its pivot and FOV",()=>
                    (_camera!.Position-position).Length>.01f&&_nativeRoamingCamera.CurrentDollyDistance<distance&&
                    SameNativePivot(pivot)&&_camera.Zoom==zoom&&_camera.EffectiveFovDegrees==fov&&NativeOrbitOwned());
                WaitFrames(2,"world compass");
                Assert("free roam shows the original world-space compass on the ground",()=>
                    FreeRoamCompassVisible&&FreeRoamCompassPlaced&&FreeRoamCompassDrawn&&
                    FreeRoamCompassTriangleCount>250&&
                    FreeRoamCompassTerrainHeight(FreeRoamCompassPosition.X,FreeRoamCompassPosition.Z) is float ground&&
                    Math.Abs(FreeRoamCompassPosition.Y-(ground+FreeRoamCompassLift))<.01f&&
                    FreeRoamCompassGroundError<.02f&&
                    _freeCameraButton is null&&!_freeCameraGestureActive,
                    ()=>$"visible={FreeRoamCompassVisible} drawn={FreeRoamCompassDrawn} error={FreeRoamCompassGroundError:F4}");
                Step("frame the world compass for the capture",()=>
                {
                    // Three-quarter close view of the tool the free view starts with.
                    FrameNativeOrbit(FreeRoamCompassPosition,new Vector3(4.2f,3.2f,6.4f));
                });
                WaitFrames(2,"compass framed");
                Capture("free-roam-compass");
                Vector3 compassBeforeDrag=default;int compassRoseHash=0;
                Step("record the compass and drag the camera",()=>
                {
                    compassBeforeDrag=FreeRoamCompassPosition;
                    compassRoseHash=FreeRoamCompassRoseVertexHash;
                    RotateFreeCamera(150,0);
                });
                WaitFrames(2,"compass after drag");
                Assert("the world compass keeps its rose and position through a drag",()=>
                    FreeRoamCompassDrawn&&FreeRoamCompassPosition==compassBeforeDrag&&
                    FreeRoamCompassRoseVertexHash==compassRoseHash&&
                    MathF.Abs((FreeRoamCompassArrowTop-FreeRoamCompassArrowBase).Y-FreeRoamCompass.DefaultArrowHeight)<.01f,
                    ()=>$"hash={FreeRoamCompassRoseVertexHash} expected={compassRoseHash} moved={(FreeRoamCompassPosition-compassBeforeDrag).Length:F3}");
                Vector2 compassClick=new(520,700);
                Step("right-click moves the world compass",()=>
                {
                    FreeRoamCompassPointer(true,true,compassClick);
                    FreeRoamCompassPointer(false,false,compassClick);
                });
                WaitFrames(2,"world compass moved");
                Assert("right-click moves the world compass on the terrain",()=>
                    (FreeRoamCompassPosition-compassBeforeDrag).Length>1f&&
                    FreeRoamCompassDrawn&&FreeRoamCompassGroundError<.02f,
                    ()=>$"from={compassBeforeDrag} to={FreeRoamCompassPosition}");
                Step("leave free roam",()=>SelectDriverCamera("Lineside view"));
                Assert("free-camera exit restores the previous pose and input",()=>
                    envelopeValid&&!FreeCameraActive&&_camera!.Position==envelope.Position&&
                    _camera.Zoom==envelope.Zoom&&_camera.FovDegrees==envelope.FovDegrees&&
                    CursorState==CursorState.Normal&&_freeCameraButton is null&&
                    !_freeCameraGestureActive);
                Camera.Pose reentry=default;NativeRoamingCamera.Snapshot? reentryOrbit=null;
                Step("re-enter free roam",()=>{
                    reentry=_camera!.CapturePose();SelectDriverCamera("Free roaming view");
                    reentryOrbit=_nativeRoamingCamera.Capture();
                    // Check entry itself before the next simulation frame applies
                    // native radius limits, trigonometric orbit reconstruction and
                    // terrain height smoothing. Keep a full numeric no-jump guard.
                    float eyeDelta=(_camera.Position-reentry.Position).Length;
                    float yawDelta=MathF.Abs(MathF.Atan2(MathF.Sin(_camera.Yaw-reentry.Yaw),MathF.Cos(_camera.Yaw-reentry.Yaw)));
                    float pitchDelta=MathF.Abs(_camera.Pitch-reentry.Pitch);
                    RecordShellCheck("re-entry preserves the entering eye, heading and projection immediately",
                        (FreeCameraRoaming||FreeCameraLockedLook)&&eyeDelta<.0001f&&yawDelta<.00001f&&pitchDelta<.00001f&&
                        _camera.Zoom==reentry.Zoom&&_camera.FovDegrees==reentry.FovDegrees&&
                        (_cameraService.Position-_camera.Position).Length<.0001f,
                        $"eyeDelta={eyeDelta:R}m yawDelta={yawDelta:R}rad pitchDelta={pitchDelta:R}rad zoom={reentry.Zoom}->{_camera.Zoom} fov={reentry.FovDegrees}->{_camera.FovDegrees}");
                });
                Assert("re-entry publishes the adopted native orbit on the following frame",()=>
                {
                    if(reentryOrbit is not {} saved)return false;
                    Vector3 pivot=new(saved.CurrentGroundPivot[0],saved.CurrentGroundPivot[1],saved.CurrentGroundPivot[2]);
                    Vector3 desired=new(saved.DesiredGroundPivot[0],saved.DesiredGroundPivot[1],saved.DesiredGroundPivot[2]);
                    float cap=saved.AllowLargeDollyRange?NativeRoamingCamera.LargeMaximumDollyDistance:NativeRoamingCamera.NormalMaximumDollyDistance;
                    float request=Math.Clamp(saved.DesiredDollyDistance,NativeRoamingCamera.MinimumDollyDistance,cap);
                    return (FreeCameraRoaming||FreeCameraLockedLook)&&SameNativePivot(pivot)&&
                        (_nativeRoamingCamera.DesiredGroundPivot-desired).Length<.0001f&&
                        MathF.Abs(_nativeRoamingCamera.DesiredDollyDistance-request)<.0001f&&
                        _nativeRoamingCamera.CurrentDollyDistance>=MathF.Min(saved.CurrentDollyDistance,request)-.0001f&&
                        _nativeRoamingCamera.CurrentDollyDistance<=MathF.Max(saved.CurrentDollyDistance,request)+.0001f&&
                        MathF.Abs(_nativeRoamingCamera.Yaw-saved.Yaw)<.00001f&&
                        MathF.Abs(_nativeRoamingCamera.Pitch-Math.Clamp(saved.Pitch,-MathF.PI*.5f,0f))<.00001f&&
                        !_nativeRoamingCamera.TravelEnabled&&NativeOrbitOwned()&&
                        _camera!.Zoom==reentry.Zoom&&_camera.FovDegrees==reentry.FovDegrees;
                },()=>reentryOrbit is {} saved
                    ?$"entryRadius={saved.CurrentDollyDistance:R} currentRadius={_nativeRoamingCamera.CurrentDollyDistance:R} requested={_nativeRoamingCamera.DesiredDollyDistance:R} eyeDeltaAfterTick={(_camera!.Position-reentry.Position).Length:R}m yawEntry={saved.Yaw:R} yawNow={_nativeRoamingCamera.Yaw:R} orbitOwned={NativeOrbitOwned()}"
                    :"no adopted orbit");
                Step("leave again to chase",()=>SelectDriverCamera("Chase view"));
                Step("map and tracking views still work",()=>{SelectDriverCamera("Map view");SelectDriverCamera("Lineside view");});
                Assert("external/tracking/map views keep one finite owned camera",()=>
                    !FreeCameraActive&&_cameraService.Mode==NativeCameraService.CAMERA_TRACKING&&
                    float.IsFinite(_camera!.Position.Y)&&
                    NativeDriverCameraOwner() is { } snap&&
                    snap.Zoom==_cameraService.Zoom&&snap.Yaw==_cameraService.Yaw);
                Capture("free-roam-exit");
                break;
            }
            case "free-roam-ui":
            {
                // I3c: the original free-camera buttons and compass. The buttons are the
                // I3c/I3d: the original free-camera buttons and the world-space compass.
                // The buttons are the shipped touch-interface-2 atlas cells (kuid 30501
                // 12021); the compass is the recovered Surveyor 3-D view pair
                // Surveyor/GUI/3dcompass_icon.tga (rose) + 3dcompass_z_icon.tga (green Z
                // north arrow), laid on the terrain and moved with a right-click. Both are
                // asserted by asset id/bytes, per-mode button visibility/selection, ground
                // conformity, world-north bearing and 1600x900 captures. It fails on the
                // r7 procedural UI and on the r8 HUD rose.
                UiControl? FreeButton(string id)=>_shellControls.FirstOrDefault(c=>c.Id==id);
                string IconFile(string id)=>
                    FreeButton(id)?.Icon is UiImage im?Path.GetFileName(im.Path):"";
                string Sha256(string file)
                {
                    string path=Path.Combine(AppContext.BaseDirectory,"ui",file);
                    return File.Exists(path)
                        ?Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(
                            File.ReadAllBytes(path))).ToLowerInvariant()
                        :"";
                }
                (int W,int H) PngSize(string file)
                {
                    string path=Path.Combine(AppContext.BaseDirectory,"ui",file);
                    if(!File.Exists(path))return (0,0);
                    using FileStream fs=File.OpenRead(path);
                    ImageResult img=ImageResult.FromStream(fs,ColorComponents.RedGreenBlueAlpha);
                    return (img.Width,img.Height);
                }
                Capture("main-menu");
                Step("load free-roam-ui route",()=>BeginShellLoad(_shellMenu!.Sessions("outback-australia").First()));
                WaitState(ShellStateKind.Driver,"free-roam-ui driver",4800);
                Step("restore scenario focus",()=>ShellFocusChanged(true));
                WaitFrames(6,"free-roam-ui driver frames");
                // AVD-5: the reference aspect is 1600x763 (gap-register B17); the
                // earlier hard 1600x900 pin failed every reference-aspect battery.
                Assert("capture size is the reference aspect (1600x763 or 1600x900)",
                    ()=>ClientSize.X==1600&&ClientSize.Y is 763 or 900,
                    ()=>$"{ClientSize.X}x{ClientSize.Y}");
                Click("hud-camera");WaitFrames(1,"camera menu");
                Click("hud-view-3");WaitFrames(2,"roaming mode");
                Assert("both original free-camera buttons bound to the shipped touch atlas",()=>
                {
                    UiControl? move=FreeButton("hud-free-move"),look=FreeButton("hud-free-look");
                    return move?.Icon is {} mi&&look?.Icon is {} li&&
                        ReferenceEquals(mi,li)&&
                        Path.GetFileName(mi.Path)==FreeCameraButtonAtlasAsset&&
                        Path.GetFileName(li.Path)==FreeCameraButtonAtlasAsset&&
                        mi.Width==128&&mi.Height==128;
                },()=>$"move={IconFile("hud-free-move")} look={IconFile("hud-free-look")}");
                Assert("button atlas cells are the original move/rotate/ring cells",()=>
                    FreeCameraButtonAtlasRegion("hud-free-move")==(0,0)&&
                    FreeCameraButtonAtlasRegion("hud-free-look")==(64,0)&&
                    FreeCameraButtonAtlasCell==64&&FreeCameraButtonRingY==64);
                Assert("no wrong desktop camera icon is bound",()=>
                    IconFile("hud-free-move")!="hud_camturn_but_off.png"&&
                    IconFile("hud-free-look")!="hud_camturn_but_off.png"&&
                    IconFile("hud-free-move")!="hud_move_but_off.png"&&
                    IconFile("hud-free-look")!="hud_rotate_but_off.png");
                Assert("button geometry follows the independently fitted original atlas bounds",()=>
                {
                    UiControl? move=FreeButton("hud-free-move"),look=FreeButton("hud-free-look");
                    if(move is null||look is null)return false;
                    // All five original stills independently fit the atlas cell to
                    // x61, y163/285, 81x81 at matched 1600x763 (template-fit.json).
                    float density=ClientSize.Y/763f;
                    return Math.Abs(move.X/density-61f)<.01f&&Math.Abs(move.Y/density-163f)<.01f&&
                        Math.Abs(move.W/density-81f)<.01f&&Math.Abs(move.H/density-81f)<.01f&&
                        Math.Abs(look.X/density-61f)<.01f&&Math.Abs(look.Y/density-285f)<.01f&&
                        Math.Abs(look.W/density-81f)<.01f&&Math.Abs(look.H/density-81f)<.01f;
                });
                Assert("roaming shows both buttons with the move ring selected",()=>
                    FreeCameraRoaming&&FreeButton("hud-free-move") is not null&&
                    FreeButton("hud-free-look") is not null&&
                    DriverButtonSelected("hud-free-move")&&
                    !DriverButtonSelected("hud-free-look"));
                Assert("free-roam binds the recovered 3-D rose and green Z arrow",()=>
                    FreeRoamCompassAssetsBound&&FreeRoamCompassDrawn&&
                    PngSize(FreeRoamCompassRingAsset)==(128,128)&&
                    PngSize(FreeRoamCompassNorthArrowAsset)==(32,128),
                    ()=>$"bound={FreeRoamCompassAssetsBound} drawn={FreeRoamCompassDrawn} rose={PngSize(FreeRoamCompassRingAsset)} arrow={PngSize(FreeRoamCompassNorthArrowAsset)}");
                Assert("compass asset bytes are the recovered originals",()=>
                    Sha256(FreeRoamCompassRingAsset)=="324669997a17c1ffc0b56d40a54bdfcce46ba64aa977987e4a734b7a0a6ca385"&&
                    Sha256(FreeRoamCompassNorthArrowAsset)=="970b385d3835ae9fc4034bed620b4065baf1e6d2bf9e84fd6063c1ecbcbf0f65",
                    ()=>$"rose={Sha256(FreeRoamCompassRingAsset)} arrow={Sha256(FreeRoamCompassNorthArrowAsset)}");
                Assert("the compass lies on the sampled terrain at its world point",()=>
                    FreeRoamCompassPlaced&&
                    FreeRoamCompassTerrainHeight(FreeRoamCompassPosition.X,FreeRoamCompassPosition.Z) is float ground&&
                    Math.Abs(FreeRoamCompassPosition.Y-(ground+FreeRoamCompassLift))<.01f&&
                    FreeRoamCompassGroundError<.02f,
                    ()=>$"y={FreeRoamCompassPosition.Y:F3} error={FreeRoamCompassGroundError:F4}");
                Assert("the flat rose's N is world north and the green Z marker stands upright",()=>
                    FreeRoamCompassRoseNorthZ<FreeRoamCompassPosition.Z-FreeRoamCompassDiameter*.4f&&
                    FreeRoamCompassRoseSouthZ>FreeRoamCompassPosition.Z+FreeRoamCompassDiameter*.4f&&
                    FreeRoamCompassRoseEastX>FreeRoamCompassPosition.X+FreeRoamCompassDiameter*.4f&&
                    FreeRoamCompassRoseWestX<FreeRoamCompassPosition.X-FreeRoamCompassDiameter*.4f&&
                    (FreeRoamCompassArrowBase-FreeRoamCompassPosition).Length<.01f&&
                    Math.Abs((FreeRoamCompassArrowTop-FreeRoamCompassArrowBase).Y-
                        FreeRoamCompass.DefaultArrowHeight)<.01f&&
                    Math.Abs(FreeRoamCompassArrowTop.X-FreeRoamCompassArrowBase.X)<.01f&&
                    Math.Abs(FreeRoamCompassArrowTop.Z-FreeRoamCompassArrowBase.Z)<.01f,
                    ()=>$"north={FreeRoamCompassRoseNorthZ:F3} south={FreeRoamCompassRoseSouthZ:F3} base={FreeRoamCompassArrowBase} top={FreeRoamCompassArrowTop} d={FreeRoamCompassDiameter}");
                Vector3 compassWorldPoint=default;int compassRoseAtEntry=0;
                Step("record the compass world point",()=>
                {
                    compassWorldPoint=FreeRoamCompassPosition;
                    compassRoseAtEntry=FreeRoamCompassRoseVertexHash;
                });
                Step("orbit to face east (+X)",()=>TurnNativeOrbitTo(0f,-.4f));
                WaitFrames(2,"east camera");
                Assert("the flat rose keeps world north when the camera turns",()=>
                    FreeRoamCompassDrawn&&FreeRoamCompassPosition==compassWorldPoint&&
                    FreeRoamCompassRoseVertexHash==compassRoseAtEntry,
                    ()=>$"hash={FreeRoamCompassRoseVertexHash} expected={compassRoseAtEntry}");
                Assert("the compass depth-tests against the scene",()=>
                    FreeRoamCompassDepthTest&&!FreeRoamCompassDepthWrite&&
                    FreeRoamCompassTriangleCount>250);
                Vector2 secondClick=new(1120,690);
                Step("right-click a second ground point",()=>
                {
                    FreeRoamCompassPointer(true,true,secondClick);
                    FreeRoamCompassPointer(false,false,secondClick);
                });
                WaitFrames(2,"compass repositioned");
                Assert("right-click repositions the compass on the ground",()=>
                    (FreeRoamCompassPosition-compassWorldPoint).Length>1f&&
                    FreeRoamCompassDrawn&&FreeRoamCompassGroundError<.02f&&
                    FreeRoamCompassTerrainHeight(FreeRoamCompassPosition.X,FreeRoamCompassPosition.Z) is float);
                Step("frame the compass from a three-quarter view",()=>
                {
                    FrameNativeOrbit(FreeRoamCompassPosition,new Vector3(3.6f,2.6f,5.2f));
                });
                WaitFrames(2,"compass framed");
                Capture("free-roam-ui-ground-compass");
                Step("restore an oblique orbit",()=>TurnNativeOrbitTo(1.2f,-.4f));
                WaitFrames(2,"oblique compass");
                Capture("free-roam-ui-move");
                Step("optional keyboard fly enabled",()=>_shellSettings.FreeCameraKeyboardFly=true);
                Step("roaming arrow look retains the compass",()=>
                {
                    Vector3 before=_nativeRoamingCamera.CurrentGroundPivot;float pitch=_camera!.Pitch;
                    ApplyFreeCameraMovement(new FreeCameraAxes(true,false,false,false,false,false,false),.2f);
                    RecordShellCheck("roaming arrow look changes pitch without moving its compass",
                        SameNativePivot(before)&&_camera.Pitch!=pitch&&_cameraService.Position==_camera.Position&&!_nativeRoamingCamera.TravelEnabled,null);
                });
                Vector3 lockedPivot=default;
                Step("record the rotate ground pivot",()=>lockedPivot=_nativeRoamingCamera.CurrentGroundPivot);
                Click("hud-free-look");WaitFrames(2,"locked look");
                Assert("locked look keeps both buttons with the rotate ring selected",()=>
                    FreeCameraLockedLook&&!_cameraService.PositionLocked&&NativeOrbitOwned()&&
                    FreeButton("hud-free-move") is not null&&
                    FreeButton("hud-free-look") is not null&&
                    DriverButtonSelected("hud-free-look")&&
                    !DriverButtonSelected("hud-free-move"));
                Step("locked look drag and zoom",()=>
                {
                    Vector3 before=_camera!.Position;float yaw=_camera.Yaw;
                    float dolly=_nativeRoamingCamera.CurrentDollyDistance,fov=_camera.EffectiveFovDegrees,zoom=_camera.Zoom;
                    RotateFreeCamera(-90,35);
                    ZoomFreeCamera(1);
                    RecordShellCheck("rotate orbits and dollies about a fixed pivot without changing FOV",
                        (_camera.Position-before).Length>.01f&&_camera.Yaw!=yaw&&
                        _nativeRoamingCamera.CurrentDollyDistance<dolly&&SameNativePivot(lockedPivot)&&
                        _camera.Zoom==zoom&&_camera.EffectiveFovDegrees==fov&&NativeOrbitOwned(),null);
                });
                WaitFrames(2,"locked look compass");
                Assert("compass still draws in locked look at its world position",()=>
                    FreeRoamCompassDrawn&&FreeRoamCompassVisible&&
                    FreeRoamCompassPlaced&&
                    SameNativePivot(lockedPivot)&&NativeOrbitOwned(),
                    ()=>$"drawn={FreeRoamCompassDrawn} visible={FreeRoamCompassVisible}");
                Capture("free-roam-ui-rotate");
                Step("frame the compass for the east compass capture",()=>
                {
                    FrameNativeOrbit(FreeRoamCompassPosition,new Vector3(5.6f,2.4f,1.2f));
                });
                WaitFrames(2,"east compass capture");
                Capture("free-roam-ui-compass");
                Step("leave free roam",()=>SelectDriverCamera("Lineside view"));
                WaitFrames(2,"no free buttons");
                // UI-CONTROLS-1 supersedes the old gating assumption: the original
                // driver/paused frames keep both round camera controls in every 3-D
                // view; only the free-roam compass is exclusive to free roam.
                Assert("compass is absent outside free roam and both camera controls remain",()=>
                    !FreeCameraActive&&!FreeRoamCompassDrawn&&!FreeRoamCompassVisible&&
                    FreeButton("hud-free-move") is not null&&FreeButton("hud-free-look") is not null);
                Step("re-enter through the original camera menu",()=>SelectDriverCamera("Free roaming view"));
                WaitFrames(2,"camera menu re-entry");
                // AVD-5: the camera menu restores the mode last used in this session
                // (the old always-MOVE reset was the "only one mode" symptom), so both
                // original buttons must be present and the remembered mode's ring drawn.
                Assert("camera-menu re-entry restores both original buttons",()=>
                    FreeButton("hud-free-move") is not null&&
                    FreeButton("hud-free-look") is not null&&
                    ((FreeCameraRoaming&&DriverButtonSelected("hud-free-move")&&
                      !DriverButtonSelected("hud-free-look"))||
                     (FreeCameraLockedLook&&DriverButtonSelected("hud-free-look")&&
                      !DriverButtonSelected("hud-free-move"))));
                Capture("free-roam-ui-reentry");
                break;
            }
            case "free-roam-compass":
            {
                // I3d: the original free-roam compass is the world-space 3-D tool
                // recovered from Surveyor/GUI/3dcompass_icon.tga (translucent yellow rose
                // with crosshair and N/E/S/W) and Surveyor/GUI/3dcompass_z_icon.tga (the
                // green "Z" north arrow). It lies on the terrain, keeps world north
                // whatever the camera does, depth-tests against the scene and moves to the
                // ground point under a right-click. It is not the Surveyor minimap rose
                // the r8 HUD drew at the top of the screen.
                string Sha(string file)
                {
                    string path=Path.Combine(AppContext.BaseDirectory,"ui",file);
                    return File.Exists(path)
                        ?Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(
                            File.ReadAllBytes(path))).ToLowerInvariant()
                        :"";
                }
                (int W,int H) PngSize(string file)
                {
                    string path=Path.Combine(AppContext.BaseDirectory,"ui",file);
                    if(!File.Exists(path))return (0,0);
                    using FileStream fs=File.OpenRead(path);
                    ImageResult img=ImageResult.FromStream(fs,ColorComponents.RedGreenBlueAlpha);
                    return (img.Width,img.Height);
                }
                Capture("main-menu");
                Step("load free-roam-compass route",()=>BeginShellLoad(_shellMenu!.Sessions("outback-australia").First()));
                WaitState(ShellStateKind.Driver,"free-roam-compass driver",4800);
                Step("restore scenario focus",()=>ShellFocusChanged(true));
                WaitFrames(6,"free-roam-compass driver frames");
                // AVD-5: the reference aspect is 1600x763 (gap-register B17).
                Assert("capture size is the reference aspect (1600x763 or 1600x900)",
                    ()=>ClientSize.X==1600&&ClientSize.Y is 763 or 900,
                    ()=>$"{ClientSize.X}x{ClientSize.Y}");
                Click("hud-camera");WaitFrames(1,"camera menu");
                Click("hud-view-3");WaitFrames(3,"roaming mode");
                Assert("the world-space compass appears with the free-camera view",()=>
                    FreeCameraRoaming&&FreeRoamCompassVisible&&FreeRoamCompassPlaced&&
                    FreeRoamCompassDrawn&&FreeRoamCompassTriangleCount>250&&
                    FreeRoamCompassTerrainHeight(FreeRoamCompassPosition.X,FreeRoamCompassPosition.Z) is float,
                    ()=>$"visible={FreeRoamCompassVisible} placed={FreeRoamCompassPlaced} drawn={FreeRoamCompassDrawn} tris={FreeRoamCompassTriangleCount}");
                Assert("the compass binds the recovered 3-D rose and green Z arrow",()=>
                    FreeRoamCompassAssetsBound&&
                    PngSize(FreeRoamCompassRingAsset)==(128,128)&&
                    PngSize(FreeRoamCompassNorthArrowAsset)==(32,128),
                    ()=>$"bound={FreeRoamCompassAssetsBound} rose={PngSize(FreeRoamCompassRingAsset)} arrow={PngSize(FreeRoamCompassNorthArrowAsset)}");
                Assert("compass asset bytes are the recovered originals",()=>
                    Sha(FreeRoamCompassRingAsset)=="324669997a17c1ffc0b56d40a54bdfcce46ba64aa977987e4a734b7a0a6ca385"&&
                    Sha(FreeRoamCompassNorthArrowAsset)=="970b385d3835ae9fc4034bed620b4065baf1e6d2bf9e84fd6063c1ecbcbf0f65",
                    ()=>$"rose={Sha(FreeRoamCompassRingAsset)} arrow={Sha(FreeRoamCompassNorthArrowAsset)}");
                Vector2 firstClick=new(520,700),secondClick=new(1120,690);
                Vector3 picked=default;bool pickedOk=false;
                Step("pick the ground under the first right-click",()=>pickedOk=TryPickCompassGround(firstClick,out picked));
                Vector3 startPosition=default;int startPlaces=0;
                Step("record the compass before the right-click",()=>
                {
                    startPosition=FreeRoamCompassPosition;
                    startPlaces=FreeRoamCompassPlaceCount;
                });
                Step("right-click the ground",()=>
                {
                    FreeRoamCompassPointer(true,true,firstClick);
                    FreeRoamCompassPointer(false,false,firstClick);
                });
                WaitFrames(2,"compass placed");
                Assert("right-click places the compass at the picked terrain point",()=>
                    pickedOk&&FreeRoamCompassPlaced&&FreeRoamCompassPlaceCount==startPlaces+1&&
                    MathF.Abs(FreeRoamCompassPosition.X-picked.X)<.5f&&
                    MathF.Abs(FreeRoamCompassPosition.Z-picked.Z)<.5f&&
                    (FreeRoamCompassPosition-startPosition).Length>1f,
                    ()=>$"picked={picked} compass={FreeRoamCompassPosition} before={startPosition}");
                Assert("the compass anchor sits on the sampled terrain",()=>
                    FreeRoamCompassTerrainHeight(FreeRoamCompassPosition.X,FreeRoamCompassPosition.Z) is float ground&&
                    MathF.Abs(FreeRoamCompassPosition.Y-(ground+FreeRoamCompassLift))<.01f&&
                    FreeRoamCompassGroundError<.02f,
                    ()=>$"y={FreeRoamCompassPosition.Y:F3} lift={FreeRoamCompassLift} error={FreeRoamCompassGroundError:F4}");
                bool slopeOk=false;
                Step("find sloped ground and place the compass there",()=>
                {
                    Vector3 eye=_camera!.Position;
                    for(float dist=30;dist<=360&&!slopeOk;dist+=15f)
                    for(int a=0;a<24&&!slopeOk;a++)
                    {
                        float ang=a*MathF.PI/12f;
                        float x=eye.X+MathF.Cos(ang)*dist,z=eye.Z+MathF.Sin(ang)*dist;
                        if(FreeRoamCompassTerrainHeight(x,z) is not float h)continue;
                        float min=h,max=h;
                        for(int k=0;k<8;k++)
                        {
                            float dx=MathF.Cos(k*MathF.PI/4f)*3.5f,dz=MathF.Sin(k*MathF.PI/4f)*3.5f;
                            if(FreeRoamCompassTerrainHeight(x+dx,z+dz) is float s){min=MathF.Min(min,s);max=MathF.Max(max,s);}
                        }
                        if(max-min<.5f)continue;
                        if(!PlaceFreeRoamCompassAt(new Vector3(x,h,z)))continue;
                        slopeOk=true;
                    }
                });
                WaitFrames(2,"sloped compass");
                Assert("the compass bends with the terrain instead of one flat quad",()=>
                    slopeOk&&FreeRoamCompassTerrainHeightRange>.3f&&
                    FreeRoamCompassVertexHeightRange>=FreeRoamCompassTerrainHeightRange-.05f&&
                    FreeRoamCompassGroundError<.02f,
                    ()=>$"sloped={slopeOk} terrain={FreeRoamCompassTerrainHeightRange:F3} vertices={FreeRoamCompassVertexHeightRange:F3} error={FreeRoamCompassGroundError:F4}");
                Assert("the green Z marker stands upright on the rose centre",()=>
                    (FreeRoamCompassArrowBase-FreeRoamCompassPosition).Length<.01f&&
                    MathF.Abs((FreeRoamCompassArrowTop-FreeRoamCompassArrowBase).Y-
                        FreeRoamCompass.DefaultArrowHeight)<.01f&&
                    Math.Abs(FreeRoamCompassArrowTop.X-FreeRoamCompassArrowBase.X)<.01f&&
                    Math.Abs(FreeRoamCompassArrowTop.Z-FreeRoamCompassArrowBase.Z)<.01f,
                    ()=>$"base={FreeRoamCompassArrowBase} top={FreeRoamCompassArrowTop} d={FreeRoamCompassDiameter}");
                Assert("the flat rose's N points to world north (-Z)",()=>
                    FreeRoamCompassRoseNorthZ<FreeRoamCompassPosition.Z-FreeRoamCompassDiameter*.4f&&
                    FreeRoamCompassRoseSouthZ>FreeRoamCompassPosition.Z+FreeRoamCompassDiameter*.4f&&
                    FreeRoamCompassRoseEastX>FreeRoamCompassPosition.X+FreeRoamCompassDiameter*.4f&&
                    FreeRoamCompassRoseWestX<FreeRoamCompassPosition.X-FreeRoamCompassDiameter*.4f,
                    ()=>$"north={FreeRoamCompassRoseNorthZ:F3} south={FreeRoamCompassRoseSouthZ:F3} anchor={FreeRoamCompassPosition}");
                Vector3 northCompass=default;int northRoseHash=0;
                Step("record the compass and turn the camera east",()=>
                {
                    northCompass=FreeRoamCompassPosition;
                    northRoseHash=FreeRoamCompassRoseVertexHash;
                    TurnNativeOrbitTo(0f,-.4f);
                });
                WaitFrames(2,"camera east");
                Assert("the flat rose keeps world north when the camera turns",()=>
                    FreeRoamCompassDrawn&&FreeRoamCompassPosition==northCompass&&
                    FreeRoamCompassRoseVertexHash==northRoseHash&&
                    MathF.Abs((FreeRoamCompassArrowTop-FreeRoamCompassArrowBase).Y-FreeRoamCompass.DefaultArrowHeight)<.01f,
                    ()=>$"hash={FreeRoamCompassRoseVertexHash} expected={northRoseHash}");
                Assert("the compass depth-tests against the scene",()=>
                    FreeRoamCompassDepthTest&&!FreeRoamCompassDepthWrite&&FreeRoamCompassDrawn);
                Step("right-click a second ground point",()=>
                {
                    FreeRoamCompassPointer(true,true,secondClick);
                    FreeRoamCompassPointer(false,false,secondClick);
                });
                WaitFrames(2,"compass moved");
                Assert("right-click repositions the compass",()=>
                    (FreeRoamCompassPosition-northCompass).Length>1f&&
                    FreeRoamCompassDrawn&&FreeRoamCompassGroundError<.02f,
                    ()=>$"from={northCompass} to={FreeRoamCompassPosition}");
                Vector3 clearPoint=default;
                Step("record the clear compass point",()=>clearPoint=FreeRoamCompassPosition);
                Vector3 occludedPoint=default;bool occludedOk=false;
                Step("find a ground point hidden behind terrain",()=>
                {
                    Vector3 eye=_camera!.Position;
                    for(float dist=60;dist<=900&&!occludedOk;dist+=30f)
                    for(int a=0;a<36&&!occludedOk;a++)
                    {
                        float ang=a*MathF.PI/18f;
                        float x=eye.X+MathF.Cos(ang)*dist,z=eye.Z+MathF.Sin(ang)*dist;
                        if(FreeRoamCompassTerrainHeight(x,z) is not float h)continue;
                        Vector3 p=new(x,h,z);
                        if(!FreeRoamCompassSightBlocked(eye,p))continue;
                        if(!PlaceFreeRoamCompassAt(p))continue;
                        occludedPoint=p;occludedOk=true;
                    }
                });
                WaitFrames(2,"occluded compass");
                Assert("terrain occlusion hides the compass",()=>
                    occludedOk&&FreeRoamCompassOccluded&&!FreeRoamCompassDrawn,
                    ()=>$"found={occludedOk} point={occludedPoint} occluded={FreeRoamCompassOccluded} drawn={FreeRoamCompassDrawn}");
                Capture("free-roam-compass-occluded");
                Step("place the compass in the open again",()=>{PlaceFreeRoamCompassAt(clearPoint);});
                WaitFrames(2,"clear compass");
                Assert("a clear sightline draws the compass again",()=>
                    !FreeRoamCompassOccluded&&FreeRoamCompassDrawn&&
                    FreeRoamCompassTriangleCount>250,
                    ()=>$"occluded={FreeRoamCompassOccluded} drawn={FreeRoamCompassDrawn}");
                Step("frame the compass from the south",()=>
                {
                    FrameNativeOrbit(FreeRoamCompassPosition,new Vector3(0,2.6f,5.2f));
                });
                WaitFrames(2,"south view");
                Capture("free-roam-compass-ground-a");
                Step("frame the compass from the east",()=>
                {
                    FrameNativeOrbit(FreeRoamCompassPosition,new Vector3(5.2f,2.6f,0));
                });
                WaitFrames(2,"east view");
                Capture("free-roam-compass-ground-b");
                Step("leave free roam",()=>SelectDriverCamera("Lineside view"));
                WaitFrames(2,"lineside");
                Assert("the compass is absent outside free roam",()=>
                    !FreeRoamCompassVisible&&!FreeRoamCompassDrawn);
                Vector3 lastPosition=default;
                Step("record the last compass position",()=>lastPosition=FreeRoamCompassPosition);
                Step("re-enter free roam and select locked look",()=>
                {
                    SelectDriverCamera("Free roaming view");
                    EnterFreeCameraLockedLook();
                });
                Step("frame the compass in locked look",()=>
                {
                    // Deterministic geometry fixture at the previously measured
                    // ground point. Re-adopt the orbit so a legacy direct eye write
                    // cannot be silently replaced by the persistent owner next tick.
                    FrameNativeOrbit(lastPosition,new Vector3(0,2.6f,5.2f));
                });
                WaitFrames(3,"locked look compass");
                Assert("locked look shows the world compass at its world position",()=>
                    FreeCameraLockedLook&&FreeRoamCompassVisible&&FreeRoamCompassDrawn&&
                    (FreeRoamCompassPosition-lastPosition).Length<.01f,
                    ()=>$"drawn={FreeRoamCompassDrawn} occluded={FreeRoamCompassOccluded} at={FreeRoamCompassPosition} expected={lastPosition}");
                Capture("free-roam-compass-locked");
                break;
            }
            case "free-roam-mode-2":
            {
                // AVD-5: exactly the two original free-camera modes (MOVE / ROTATE) with
                // a measurably distinct selected ring; no new camera-menu rows. Every
                // click is injected through the pointer router and consumed by the real
                // hit test (never ShellSyntheticClick).
                Capture("main-menu");
                Step("load free-roam-mode-2 route",()=>BeginShellLoad(_shellMenu!.Sessions("outback-australia").First()));
                WaitState(ShellStateKind.Driver,"free-roam-mode-2 driver",4800);
                Step("restore scenario focus",()=>ShellFocusChanged(true));
                WaitFrames(6,"free-roam-mode-2 driver frames");
                AssertReferenceSize();
                PointerFixture(true);
                PointerTap("hud-camera");
                WaitFrames(2,"camera menu");
                Assert("the camera menu keeps exactly the five original rows",()=>
                    _shellControls.Count(c=>c.Id.StartsWith("hud-view-"))==5,
                    ()=>$"rows={_shellControls.Count(c=>c.Id.StartsWith("hud-view-"))}");
                PointerTap("hud-view-3");
                WaitFrames(2,"free roaming view");
                Assert("camera-menu entry selects a free-camera mode",()=>
                    FreeCameraActive&&(FreeCameraRoaming||FreeCameraLockedLook));
                Assert("the first free-roam entry is MOVE with its ring selected",()=>
                    FreeCameraRoaming&&DriverButtonSelected("hud-free-move")&&
                    !DriverButtonSelected("hud-free-look"));
                Assert("the selected ring is the measured full-opacity band",()=>
                    FreeCameraSelectedRingAlpha>=.99f&&FreeCameraSelectedRingInset>0f&&
                    FreeCameraHoverRingAlpha<.5f,
                    ()=>$"alpha={FreeCameraSelectedRingAlpha} inset={FreeCameraSelectedRingInset} hover={FreeCameraHoverRingAlpha}");
                Assert("initial compass is fully inside the view rather than just submitted to GL",()=>
                    TryFreeRoamCompassBounds(FreeRoamCompassPosition,out var b)&&
                    b.X>=ClientSize.X*.10f&&b.X+b.W<=ClientSize.X*.90f&&
                    b.Y>=ClientSize.Y*.10f&&b.Y+b.H<=ClientSize.Y*.82f&&
                    b.W>=ClientSize.X*.005f&&b.H>=ClientSize.Y*.01f,
                    ()=>TryFreeRoamCompassBounds(FreeRoamCompassPosition,out var b)
                        ?$"bounds={b} viewport={ClientSize}":"tool is behind the camera");
                Assert("entry preserves the configured FOV and finite effective projection",()=>
                    _camera!.FovDegrees==_shellSettings.FieldOfView&&
                    Math.Abs(_camera.EffectiveFovDegrees-2f*MathHelper.RadiansToDegrees(
                        MathF.Atan(MathF.Tan(MathHelper.DegreesToRadians(_camera.FovDegrees)*.5f)/_camera.Zoom)))<.001f);
                Capture("mode-move-selected");
                NativeRoamingCamera.Snapshot? beforeRotate=null;float modeFov=0,modeZoom=0;
                Step("record the MOVE orbit",()=>{beforeRotate=_nativeRoamingCamera.Capture();modeFov=_camera!.EffectiveFovDegrees;modeZoom=_camera.Zoom;});
                PointerTap("hud-free-look",PointerSource.Touch);
                WaitFrames(2,"rotate selected");
                Assert("mode switch retains the native pivot and orbit request while cancelling travel",()=>
                    beforeRotate is {} saved&&
                    SameNativePivot(new Vector3(saved.CurrentGroundPivot[0],saved.CurrentGroundPivot[1],saved.CurrentGroundPivot[2]))&&
                    (_nativeRoamingCamera.DesiredGroundPivot-new Vector3(saved.DesiredGroundPivot[0],saved.DesiredGroundPivot[1],saved.DesiredGroundPivot[2])).Length<.0001f&&
                    _nativeRoamingCamera.DesiredDollyDistance==saved.DesiredDollyDistance&&
                    MathF.Abs(_nativeRoamingCamera.CurrentDollyDistance-saved.DesiredDollyDistance)<=MathF.Abs(saved.CurrentDollyDistance-saved.DesiredDollyDistance)+.0001f&&
                    MathF.Abs(_nativeRoamingCamera.Yaw-saved.Yaw)<.00001f&&MathF.Abs(_nativeRoamingCamera.Pitch-saved.Pitch)<.00001f&&
                    _camera!.Zoom==modeZoom&&_camera.EffectiveFovDegrees==modeFov&&NativeOrbitOwned()&&
                    !_nativeRoamingCamera.TravelEnabled&&!_nativeRoamingCamera.AutoSteer&&_freeCameraDestination is null&&
                    _freeCameraButton is null&&!_freeCameraGestureActive,
                    ()=>beforeRotate is {} saved?$"pivotDelta={(_nativeRoamingCamera.CurrentGroundPivot-new Vector3(saved.CurrentGroundPivot[0],saved.CurrentGroundPivot[1],saved.CurrentGroundPivot[2])).Length} dolly={saved.CurrentDollyDistance}->{_nativeRoamingCamera.CurrentDollyDistance} requested={saved.DesiredDollyDistance}->{_nativeRoamingCamera.DesiredDollyDistance} yaw={saved.Yaw}->{_nativeRoamingCamera.Yaw} pitch={saved.Pitch}->{_nativeRoamingCamera.Pitch} orbitOwned={NativeOrbitOwned()}":"no saved orbit");
                Assert("a touch tap on the rotate control selects ROTATE",()=>
                    FreeCameraLockedLook&&DriverButtonSelected("hud-free-look")&&
                    !DriverButtonSelected("hud-free-move"));
                Assert("the mode notice names the rotate control",()=>
                    _driverNotice.Contains("Rotate",StringComparison.OrdinalIgnoreCase),
                    ()=>_driverNotice);
                Capture("mode-rotate-selected");
                PointerTap("hud-free-move",PointerSource.Touch);
                WaitFrames(2,"move selected again");
                Assert("a touch tap on the move control selects MOVE",()=>
                    FreeCameraRoaming&&DriverButtonSelected("hud-free-move"));
                Step("leave free roam for lineside",()=>SelectDriverCamera("Lineside view"));
                WaitFrames(2,"lineside view");
                Assert("the session remembers MOVE after leaving free roam",()=>
                    FreeCameraRememberedMode==FreeCameraMode.Roaming);
                Step("re-enter free roam through the camera menu",
                    ()=>SelectDriverCamera("Free roaming view"));
                WaitFrames(2,"free roam re-entry");
                Assert("camera-menu re-entry restores the remembered MOVE mode",()=>
                    FreeCameraRoaming&&DriverButtonSelected("hud-free-move"));
                PointerTap("hud-free-look",PointerSource.Touch);
                WaitFrames(2,"rotate remembered");
                Step("leave and re-enter with ROTATE remembered",()=>
                {
                    SelectDriverCamera("Lineside view");
                    SelectDriverCamera("Free roaming view");
                });
                WaitFrames(2,"rotate re-entry");
                Assert("camera-menu re-entry restores the remembered ROTATE mode",()=>
                    FreeCameraLockedLook&&DriverButtonSelected("hud-free-look")&&
                    !DriverButtonSelected("hud-free-move"));
                Capture("mode-reentry-rotate");
                PointerFixture(false);
                LeaveFreeRoamForAcceptance();
                break;
            }
            case "free-roam-input":
            {
                // AVD-5: the desktop click path proven end to end: pointer router ->
                // real UI hit test / camera gesture. Short tap, long hold, right-button
                // drag, focus loss, menu takeover and dpi alignment.
                Capture("main-menu");
                Step("load free-roam-input route",()=>BeginShellLoad(_shellMenu!.Sessions("outback-australia").First()));
                WaitState(ShellStateKind.Driver,"free-roam-input driver",4800);
                Step("restore scenario focus",()=>ShellFocusChanged(true));
                WaitFrames(6,"free-roam-input driver frames");
                AssertReferenceSize();
                PointerFixture(true);
                EnterFreeRoamByPointer();
                Assert("the pointer fixture enters free roam through the real hit test",()=>
                    FreeCameraRoaming&&_uiFixturePointer is null);
                Step("look down at the ground",()=>
                {
                    TurnNativeOrbitTo(_nativeRoamingCamera.Yaw,-.35f);
                });
                WaitFrames(2,"ground view");
                PointerTap("hud-free-look");
                WaitFrames(2,"real press/release on the rotate control");
                Assert("a real press/release on the rotate control enters ROTATE",()=>
                    FreeCameraLockedLook&&DriverButtonSelected("hud-free-look"), 
                    ()=>"mode="+_freeCameraMode);
                PointerTap("hud-free-move");
                WaitFrames(2,"real press/release on the move control");
                Assert("a real press/release on the move control enters MOVE",()=>
                    FreeCameraRoaming&&DriverButtonSelected("hud-free-move"));
                Vector3 before=default;
                Step("record the pre-tap camera position",()=>before=_nativeRoamingCamera.CurrentGroundPivot);
                PointerDownAt(()=>GroundPixel());
                WaitFrames(1,"quick tap down");
                PointerUpAt(()=>GroundPixel());
                WaitFrames(3,"quick tap up");
                Assert("a quick primary tap on the ground does not travel",()=>
                    _nativeRoamingCamera.CurrentGroundPivot==before&&!_freeCameraGestureActive);
                Step("record the pre-hold camera position",()=>before=_nativeRoamingCamera.CurrentGroundPivot);
                PointerDownAt(()=>GroundPixel());
                WaitFrames(24,"primary hold beyond 300 ms");
                Assert("desktop primary hold never impersonates a delayed touch travel",()=>
                    SameNativePivot(before)&&!_pointerRouter.IsTouch&&!_nativeRoamingCamera.TravelEnabled&&
                    !_freeCameraGestureActive&&_freeCameraDestination is null&&NativeOrbitOwned(),
                    ()=>$"pivotMoved={(_nativeRoamingCamera.CurrentGroundPivot-before).Length:F2}m source={_pointerRouter.Source} destination={_freeCameraDestination}");
                PointerUpAt(()=>GroundPixel());
                WaitFrames(2,"release the hold");
                Vector3 stopped=default;
                Step("record the released camera position",()=>stopped=_nativeRoamingCamera.CurrentGroundPivot);
                WaitFrames(3,"hold released");
                Assert("primary release leaves the native pivot stationary",()=>SameNativePivot(stopped)&&!_nativeRoamingCamera.TravelEnabled);
                Step("record the pre-drag camera position",()=>before=_nativeRoamingCamera.CurrentGroundPivot);
                PointerDownAt(()=>GroundPixel(),PointerSource.Mouse,PointerButton.Secondary);
                WaitFrames(2,"right button drag");
                Assert("a right-button press travels immediately (no 300 ms rule)",()=>
                    _nativeRoamingCamera.CurrentGroundPivot!=before&&_nativeRoamingCamera.TravelEnabled&&NativeOrbitOwned());
                PointerUpAt(()=>GroundPixel(),PointerSource.Mouse,PointerButton.Secondary);
                WaitFrames(2,"right button released");
                Vector3 rightStopped=default,rightDesired=default;
                Vector3? rightDestination=null,rightCached=null;
                Step("record the right-released camera target",()=>
                {
                    rightStopped=_nativeRoamingCamera.CurrentGroundPivot;
                    rightDesired=_nativeRoamingCamera.DesiredGroundPivot;
                    rightDestination=_freeCameraDestination;rightCached=_freeCameraCachedDestination;
                });
                WaitFrames(3,"right released");
                Assert("right-button release retains the clicked target and travel without repicking",()=>
                    !_pointerRouter.SecondaryDown&&_freeCameraButton is null&&!_freeCameraGestureActive&&
                    _freeCameraDestination==rightDestination&&_freeCameraCachedDestination==rightCached&&
                    _nativeRoamingCamera.DesiredGroundPivot==rightDesired&&!SameNativePivot(rightStopped)&&
                    _nativeRoamingCamera.TravelEnabled&&NativeOrbitOwned(),
                    ()=>$"pivot={rightStopped}->{_nativeRoamingCamera.CurrentGroundPivot} desired={rightDesired}->{_nativeRoamingCamera.DesiredGroundPivot} travel={_nativeRoamingCamera.TravelEnabled} held={_pointerRouter.SecondaryDown} orbit={NativeOrbitOwned()}");
                Step("explicitly cancel retained right-click travel",CancelFreeCameraGesture);
                Step("record the cancelled camera pivot",()=>rightStopped=_nativeRoamingCamera.CurrentGroundPivot);
                WaitFrames(3,"explicit cancel settled");
                Assert("explicit cancellation stops pivot travel and clears the destination",()=>
                    SameNativePivot(rightStopped)&&!_nativeRoamingCamera.TravelEnabled&&
                    _freeCameraDestination is null&&_freeCameraButton is null&&!_freeCameraGestureActive&&NativeOrbitOwned());
                Step("start a primary hold then lose focus",()=>
                {
                    _pointerRouter.EnqueueFixture(PointerPhase.Down,GroundPixel(),
                        PointerSource.Mouse);
                });
                WaitFrames(3,"primary hold running");
                Step("host focus loss",()=>ShellFocusChanged(false));
                WaitFrames(2,"focus lost");
                Assert("focus loss cancels the pointer gesture and its destination",()=>
                    !_freeCameraGestureActive&&_freeCameraButton is null&&
                    _freeCameraDestination is null&&!_pointerRouter.Down);
                Step("regain scenario focus",()=>ShellFocusChanged(true));
                WaitFrames(1,"focus regained");
                PointerTap("hud-camera");
                WaitFrames(2,"camera menu open");
                Step("record the camera position with the menu open",()=>before=_nativeRoamingCamera.CurrentGroundPivot);
                PointerDownAt(()=>GroundPixel());
                WaitFrames(4,"ground hold behind the open menu");
                Assert("a held ground pointer behind the camera menu does not move the camera",()=>
                    _nativeRoamingCamera.CurrentGroundPivot==before);
                PointerUpAt(()=>GroundPixel());
                PointerTap("hud-camera");
                WaitFrames(1,"camera menu closed");
                Step("set dpi 150",()=>SetShellDpi(1.5f));
                WaitFrames(2,"dpi 150 layout");
                PointerTap("hud-free-look");
                WaitFrames(2,"dpi 150 rotate click");
                Assert("pointer hit testing stays aligned at dpi 150",()=>
                    FreeCameraLockedLook&&DriverButtonSelected("hud-free-look"),
                    ()=>"mode="+_freeCameraMode+" dpiScale="+_ui!.Scale);
                Step("set dpi 100",()=>SetShellDpi(1f));
                WaitFrames(2,"dpi 100 layout");
                Capture("free-roam-input-after");
                PointerFixture(false);
                LeaveFreeRoamForAcceptance();
                break;
            }
            case "free-roam-touch":
            {
                // AVD-5: the mobile backend stub. TouchPointerSource samples drive the
                // same router/consumers as the desktop mouse: down/move/up, tap vs hold,
                // second-pointer rejection, cancel, dpi alignment.
                Capture("main-menu");
                Step("load free-roam-touch route",()=>BeginShellLoad(_shellMenu!.Sessions("outback-australia").First()));
                WaitState(ShellStateKind.Driver,"free-roam-touch driver",4800);
                Step("restore scenario focus",()=>ShellFocusChanged(true));
                WaitFrames(6,"free-roam-touch driver frames");
                AssertReferenceSize();
                PointerFixture(true);
                PointerTap("hud-camera",PointerSource.Touch);
                WaitFrames(2,"touch camera menu");
                PointerTap("hud-view-3",PointerSource.Touch);
                WaitFrames(2,"touch free roaming view");
                Assert("the touch backend enters free roam",()=>
                    FreeCameraRoaming&&_pointerRouter.IsTouch&&
                    _pointerRouter.Touch.Name=="touch",
                    ()=>"touch source="+_pointerRouter.Source);
                Step("look down at the ground",()=>
                {
                    TurnNativeOrbitTo(_nativeRoamingCamera.Yaw,-.35f);
                });
                WaitFrames(2,"touch ground view");
                Vector3 before=default;
                Step("record the touch camera position",()=>before=_nativeRoamingCamera.CurrentGroundPivot);
                // AVD-5: the mobile backend stub itself (TouchPointerSource.Enqueue) is
                // the event source for this gesture - not a fixture shortcut.
                Step("touch down through the mobile backend",()=>
                    _pointerRouter.Touch.Enqueue(PointerPhase.Down,GroundPixel(),11));
                WaitFrames(24,"touch hold beyond 300 ms");
                Assert("touch down + hold drives the roaming gesture",()=>
                    _pointerRouter.IsTouch&&_freeCameraGestureActive&&
                    _nativeRoamingCamera.CurrentGroundPivot!=before,
                    ()=>"moved="+(_nativeRoamingCamera.CurrentGroundPivot-before).Length.ToString("F2")+"m");
                Assert("the mobile touch backend stub supplies the gesture",()=>
                    _pointerRouter.Touch.DownCount>=1&&_pointerRouter.PrimaryPointerId>=0,
                    ()=>"touch downs="+_pointerRouter.Touch.DownCount+
                        " primary="+_pointerRouter.PrimaryPointerId);
                Step("touch move through the mobile backend",()=>
                    _pointerRouter.Touch.Enqueue(PointerPhase.Move,GroundPixel(.62f,.7f),11));
                WaitFrames(2,"touch move retarget");
                Assert("a touch move retargets the held destination",()=>
                    _nativeRoamingCamera.CurrentGroundPivot!=before&&_freeCameraDestination is not null);
                Step("touch up through the mobile backend",()=>
                    _pointerRouter.Touch.Enqueue(PointerPhase.Up,GroundPixel(),11));
                WaitFrames(2,"touch up");
                Assert("touch up releases the gesture",()=>!_pointerRouter.Down&&!_freeCameraGestureActive);
                Vector3 afterRelease=default,touchDesired=default;
                Vector3? touchDestination=null,touchCached=null;
                Step("record the touch-released camera target",()=>
                {
                    afterRelease=_nativeRoamingCamera.CurrentGroundPivot;
                    touchDesired=_nativeRoamingCamera.DesiredGroundPivot;
                    touchDestination=_freeCameraDestination;touchCached=_freeCameraCachedDestination;
                });
                WaitFrames(3,"touch released");
                Assert("touch release retains the clicked target and travel without repicking",()=>
                    !_pointerRouter.Down&&_freeCameraButton is null&&!_freeCameraGestureActive&&
                    _freeCameraDestination==touchDestination&&_freeCameraCachedDestination==touchCached&&
                    _nativeRoamingCamera.DesiredGroundPivot==touchDesired&&!SameNativePivot(afterRelease)&&
                    _nativeRoamingCamera.TravelEnabled&&NativeOrbitOwned());
                Step("cancel earlier touch travel before testing a new short tap",CancelFreeCameraGesture);
                Step("record the short-tap position",()=>before=_nativeRoamingCamera.CurrentGroundPivot);
                Step("short touch tap down through the mobile backend",()=>
                    _pointerRouter.Touch.Enqueue(PointerPhase.Down,GroundPixel(),12));
                WaitFrames(1,"short touch tap down");
                Step("short touch tap up through the mobile backend",()=>
                    _pointerRouter.Touch.Enqueue(PointerPhase.Up,GroundPixel(),12));
                WaitFrames(3,"short touch tap up");
                Assert("a short touch tap retains its selected ground target and travel",()=>
                    !SameNativePivot(before)&&!_pointerRouter.Down&&_freeCameraButton is null&&!_freeCameraGestureActive&&
                    _freeCameraDestination is{}tapTarget&&_nativeRoamingCamera.DesiredGroundPivot==tapTarget&&
                    _nativeRoamingCamera.TravelEnabled&&NativeOrbitOwned());
                Step("primary touch down for the second-pointer check",()=>
                    _pointerRouter.Touch.Enqueue(PointerPhase.Down,GroundPixel(.4f,.7f),13));
                WaitFrames(2,"primary touch");
                Vector2 primaryPixel=default;
                Step("record the primary pointer pixel",()=>primaryPixel=_pointerRouter.Pixel);
                Step("second finger down",()=>
                    _pointerRouter.Touch.Enqueue(PointerPhase.Down,GroundPixel(.8f,.4f),14));
                WaitFrames(2,"second finger");
                Assert("a second pointer cannot retarget the primary",()=>
                    _pointerRouter.Pixel==primaryPixel&&_pointerRouter.Touch.IgnoredPointers>0,
                    ()=>"ignored="+_pointerRouter.Touch.IgnoredPointers);
                Step("primary touch up",()=>
                    _pointerRouter.Touch.Enqueue(PointerPhase.Up,GroundPixel(.4f,.7f),13));
                WaitFrames(1,"primary up");
                Step("touch down then cancel",()=>
                    _pointerRouter.Touch.Enqueue(PointerPhase.Down,GroundPixel(),15));
                WaitFrames(2,"cancel down");
                PointerCancelAt(()=>GroundPixel(),PointerSource.Touch,15);
                WaitFrames(2,"touch cancelled");
                Assert("a touch cancel releases the gesture",()=>
                    !_pointerRouter.Down&&!_freeCameraGestureActive);
                PointerTap("hud-free-look",PointerSource.Touch);
                WaitFrames(2,"touch rotate tap");
                Assert("a touch tap switches to ROTATE",()=>
                    FreeCameraLockedLook&&DriverButtonSelected("hud-free-look"));
                Step("set dpi 150",()=>SetShellDpi(1.5f));
                WaitFrames(2,"touch dpi 150 layout");
                PointerTap("hud-free-move",PointerSource.Touch);
                WaitFrames(2,"touch dpi 150 move tap");
                Assert("touch hit testing stays aligned at dpi 150",()=>
                    FreeCameraRoaming&&DriverButtonSelected("hud-free-move"));
                Step("set dpi 100",()=>SetShellDpi(1f));
                WaitFrames(2,"touch dpi 100 layout");
                Capture("free-roam-touch-after");
                PointerFixture(false);
                LeaveFreeRoamForAcceptance();
                break;
            }
            case "native-browser":
                string saveName = "";
                // The host cursor can be left anywhere by a previous process;
                // park the fixture pointer so the menu captures are deterministic
                // and do not show an accidental hover highlight.
                Step("park the acceptance pointer",()=>{_uiFixturePointer=new Vector2(1,1);_uiFixtureDown=null;});
                Capture("main-menu");
                Assert("five original menu tiles have real entry actions",()=>_shellControls.Count(c=>c.Id is "main-tutorials" or "main-routes" or "main-saved" or "main-railyard" or "main-content")==5 && _shellControls.Single(c=>c.Id=="main-tutorials").Enabled);
                Assert("main menu version line uses the port build number",
                    ()=>BrowserVersionDrawn==GameBuild.MenuVersionLine &&
                        GameBuild.MenuVersionLine=="TrainsLabZ 1.0 (build "+GameBuild.BuildNumber+")" &&
                        !GameBuild.MenuVersionLine.Contains("Trainz version",StringComparison.Ordinal) &&
                        BrowserVersionRight>ShellUiW*.93f && BrowserVersionTop>ShellUiH*.95f,
                    ()=>$"line='{BrowserVersionDrawn}' right={BrowserVersionRight:F0} top={BrowserVersionTop:F0} ui={ShellUiW:F0}x{ShellUiH:F0}");
                Assert("main menu tiles: all five installed entry actions live",
                    ()=>{
                        var drawn=BrowserTileDraws;
                        return drawn.Count==5 &&
                            drawn.Where(t=>t.Enabled).Select(t=>t.Id).SequenceEqual(new[]{"main-tutorials","main-routes","main-saved","main-railyard","main-content"}) &&
                            drawn.All(t=>t.Enabled) &&
                            drawn.Where(t=>t.Enabled).All(t=>t.Luma>.99f) &&
                            _shellControls.Single(c=>c.Id=="main-routes").Enabled &&
                            _shellControls.Single(c=>c.Id=="main-saved").Enabled &&
                            _shellControls.Single(c=>c.Id=="main-tutorials").Enabled &&
                            _shellControls.Single(c=>c.Id=="main-railyard").Enabled &&
                            _shellControls.Single(c=>c.Id=="main-content").Enabled;
                    },
                    ()=>string.Join(", ",BrowserTileDraws.Select(t=>$"{t.Id}:{(t.Enabled?"on":"dim")}:{t.Luma:F2}")));
                Click("main-tutorials");
                WaitState(ShellStateKind.Sessions,"tutorials browser");
                Assert("Tutorials tile opens three actual source profiles",
                    ()=>_shellState==ShellStateKind.Sessions && _browserTutorials121 &&
                        _shellSessions.Count==3 && _shellSessions.All(s=>s.IsTutorial121));
                Click("sessions-back");WaitState(ShellStateKind.MainMenu,"tutorials back");
                Click("browser-menu");Click("main-settings");Capture("main-menu-settings");Click("settings-cancel");
                Click("main-routes");Click("route-outback-australia");
                Assert("route selection does not start a session",()=>_shellState==ShellStateKind.Routes && _shellRoute?.Id=="outback-australia");
                Capture("routes");
                Assert("version line is absent outside the main menu",()=>BrowserVersionDrawn is null);
                Click("routes-sessions");Capture("sessions");Click("sessions-drive");
                WaitState(ShellStateKind.Driver,"Outback browser launch",4800);
                // Hidden acceptance windows may start unfocused; the focused update path is
                // what advances the sim/audio. The scenario owns this fixture.
                Step("restore scenario focus", () => ShellFocusChanged(true));
                WaitFrames(180,"parked station consists");
                Assert("all initially parked Outback consists remain still",()=>_sim!.Trains.All(t=>t.Speed<.001f && Math.Abs(t.Distance)<.001));
                Step("drive selected train",()=>SetDriverDcc(.4f));
                // Hidden acceptance windows can run at a much higher frame rate than the
                // simulation's real dt suggests; wait for the command's actual motion with a
                // bounded frame budget instead of a fixed frame count (the assertion below
                // still requires real speed and a released startup parking brake).
                Step("wait for parking brake release and motion",null,
                    ()=>ActiveShellTrain() is {Speed:>.01f},1800);
                Assert("command releases startup parking and drives",()=>ActiveShellTrain()!.Speed>.01f && !ActiveShellTrain()!.Physics.StartupParkingBrake);
                Step("pause for the save flow",()=>PauseShell("browser-check"));
                Click("hud-menu");WaitFrames(1,"driver menu for save");
                Click("hud-menu-save");WaitFrames(2,"save naming dialog");
                Assert("first save opens the Save Driver Session naming dialog",
                    ()=>DriverSaveNameOpenForAcceptance &&
                        _shellControls.Any(c=>c.Id=="save-name-field") &&
                        _shellControls.Any(c=>c.Id=="save-name-accept") &&
                        _shellControls.Any(c=>c.Id=="save-name-cancel") &&
                        _shellControls.Any(c=>c.Id=="save-name-close"),
                    ()=>$"open={DriverSaveNameOpenForAcceptance} name='{DriverSaveNameForAcceptance}' controls="+string.Join(",",_shellControls.Select(c=>c.Id)));
                Assert("save name is prefilled with the original '<session> - dd-MM-yyyy, HH.mm' template",
                    ()=>System.Text.RegularExpressions.Regex.IsMatch(DriverSaveNameForAcceptance,
                        @"^Free Drive - \d{2}-\d{2}-\d{4}, \d{2}\.\d{2}$"),
                    ()=>$"name='{DriverSaveNameForAcceptance}'");
                Capture("save-session-dialog");
                Step("type into the editable save name",()=>ShellSyntheticText(" x"));
                Assert("the Save Driver Session field accepts typed text",
                    ()=>DriverSaveNameForAcceptance.EndsWith(" x",StringComparison.Ordinal),
                    ()=>$"name='{DriverSaveNameForAcceptance}'");
                Step("remove the typed suffix",()=>{ShellSyntheticBackspace();ShellSyntheticBackspace();});
                Assert("the prefilled name survives edit and backspace",
                    ()=>System.Text.RegularExpressions.Regex.IsMatch(DriverSaveNameForAcceptance,
                        @"^Free Drive - \d{2}-\d{2}-\d{4}, \d{2}\.\d{2}$"),
                    ()=>$"name='{DriverSaveNameForAcceptance}'");
                Step("record the named save",()=>saveName=DriverSaveNameForAcceptance);
                Click("save-name-accept");WaitFrames(2,"named save written");
                Assert("confirming the name writes the save",
                    ()=>!DriverSaveNameOpenForAcceptance && _shellMessage=="Session saved." &&
                        File.Exists(ShellSavePath),
                    ()=>$"open={DriverSaveNameOpenForAcceptance} message='{_shellMessage}' exists={File.Exists(ShellSavePath)} name='{saveName}'");
                Step("return to main menu",ReturnToMenu);Click("main-saved");Capture("saved-sessions");
                Assert("saved sessions uses the reference labels Back to Menu / Resume Session / Delete Session",
                    ()=>_shellControls.Single(c=>c.Id=="saved-back").Text=="Back to Menu" &&
                        _shellControls.Single(c=>c.Id=="saved-resume").Text=="Resume Session" &&
                        _shellControls.Single(c=>c.Id=="saved-delete").Text=="Delete Session" &&
                        !_shellControls.Single(c=>c.Id=="saved-delete").Enabled);
                Assert("saved sessions has no column headers",
                    ()=>BrowserHeaderDraws.Count==0,
                    ()=>string.Join(", ",BrowserHeaderDraws.Select(h=>$"{h.Text}@{h.X:F0}")));
                Click("saved-row-0");Capture("saved-sessions-selected");
                Assert("saved row shows the name entered in the Save Driver Session dialog",
                    ()=>_browserSave is not null && _browserSave.Name==saveName &&
                        _shellControls.Single(c=>c.Id=="saved-row-0").Text==saveName,
                    ()=>$"entered='{saveName}' row='{_browserSave?.Name}' control='{_shellControls.FirstOrDefault(c=>c.Id=="saved-row-0")?.Text}'");
                Assert("saved date/played are the reference stacked 'HH:mm, dd/MM/yyyy' + 'HH:mm:ss'",
                    ()=>{
                        var date=_browserSave!.Date;
                        string expected=BrowserSessionsText.FormatSavedTime(date);
                        return expected==date.ToLocalTime().ToString("HH:mm, dd/MM/yyyy",System.Globalization.CultureInfo.InvariantCulture) &&
                            System.Text.RegularExpressions.Regex.IsMatch(expected,@"^\d{2}:\d{2}, \d{2}/\d{2}/\d{4}$") &&
                            BrowserSavedTimeDrawn==expected &&
                            BrowserSavedPlayedDrawn is not null &&
                            System.Text.RegularExpressions.Regex.IsMatch(BrowserSavedPlayedDrawn,@"^\d{2}:\d{2}:\d{2}$");
                    },
                    ()=>$"time='{BrowserSavedTimeDrawn}' played='{BrowserSavedPlayedDrawn}'");
                Assert("reference time format decodes to 15:54, 20/10/2026",
                    ()=>BrowserSessionsText.FormatSavedTime(new DateTime(2026,10,20,15,54,0))=="15:54, 20/10/2026");
                Click("saved-resume");WaitState(ShellStateKind.Paused,"browser fresh world restore",4800);
                Assert("saved moving and parked stock restore",()=>_shellMessage.StartsWith("Session restored") && ActiveShellTrain()!.Speed>.01f && !ActiveShellTrain()!.Physics.StartupParkingBrake && _sim!.Trains.Where(t=>t!=ActiveShellTrain()).All(t=>t.Physics.StartupParkingBrake && t.Speed<.001f));
                Capture("restored-session");Step("return after restore",ReturnToMenu);Click("main-saved");Click("saved-row-0");
                Assert("saved session remains until the named confirmation",
                    ()=>_browserSave is not null && File.Exists(_browserSave.Path));
                Click("saved-delete");Capture("delete-confirmation");
                Assert("delete dialog uses the reference one-line prompt, no-entry icon and round check/X",
                    ()=>_browserDeleteConfirm &&
                        BrowserDeleteTitleDrawn=="" &&
                        BrowserDeletePromptDrawn==BrowserSessionsText.DeletePrompt(_browserSave!.Name) &&
                        BrowserDeletePromptDrawn=="Delete saved session '"+saveName+"'?" &&
                        BrowserDeleteConfirmDrawn is null &&
                        _shellControls.Any(c=>c.Id=="saved-delete-close") &&
                        _shellControls.FirstOrDefault(c=>c.Id=="saved-delete-cancel") is {} cancel &&
                        cancel.Text.Length==0 && cancel.Icon is not null &&
                        System.IO.Path.GetFileName(cancel.Icon.Path)=="hud_cancel_but_off.png" && cancel.W<=40 &&
                        _shellControls.FirstOrDefault(c=>c.Id=="saved-delete-confirm") is {} confirm &&
                        confirm.Text.Length==0 && confirm.Icon is not null &&
                        System.IO.Path.GetFileName(confirm.Icon.Path)=="hud_ok_but_off.png" && confirm.W<=40 &&
                        File.Exists(_browserSave.Path),
                    ()=>$"title='{BrowserDeleteTitleDrawn}' prompt='{BrowserDeletePromptDrawn}' confirm='{BrowserDeleteConfirmDrawn}' controls="+string.Join(",",_shellControls.Select(c=>$"{c.Id}:{c.Text}:{System.IO.Path.GetFileName(c.Icon?.Path??"")}")));
                Click("saved-delete-cancel");
                Assert("cancel preserves the save",()=>_browserSave is not null && File.Exists(_browserSave.Path));
                Click("saved-delete");
                Assert("cancelled dialog leaves the save pending confirmation",
                    ()=>_browserDeleteConfirm && _browserSave is not null && File.Exists(_browserSave.Path));
                Click("saved-delete-confirm");
                Assert("confirmed deletion removes only selected test save",()=>_browserSave is null);
                Click("saved-back");Capture("main-menu-return");
                break;
            case "native-world":
            {
                // I2 normal-path proof: an ordinary Outback session composed through the one
                // production entry point, advancing real frames with the decoded order, and
                // torn down with the session.
                TrainSim? installed = null;
                Capture("main-menu");
                Step("load outback session", () => BeginShellLoad(
                    _shellMenu!.Sessions("outback-australia").First()));
                WaitState(ShellStateKind.Driver, "native world launch", 4800);
                // A hidden acceptance window may start unfocused; the ordinary update path
                // (and therefore the native frame and the audio tick) runs only while the
                // shell reports focus. This is the scenario's own focus fixture, not a
                // weakened assertion: every following check still reads real sim state.
                Step("restore scenario focus", () => ShellFocusChanged(true));
                Step("trace manager steps", () => installed = _sim);
                Step("enable manager trace", () => installed!.NativeWorld!.TraceManagerSteps = true);
                WaitFrames(12, "native world frames");
                Assert("native world installed through the ordinary session path", () =>
                    _sim?.NativeWorld is not null && _nativeSession is not null, null);
                Assert("one composition owns the session", () =>
                    installed is not null && ReferenceEquals(_sim, installed) &&
                    ReferenceEquals(_nativeSession!.World, installed) &&
                    ReferenceEquals(installed.NativeWorld, _nativeSession.NativeWorld), null);
                Assert("authored geometry bound once and object services assembled", () =>
                    installed!.AuthoredGeometry is not null &&
                    installed.AuthoredInitialInputs is not null &&
                    _nativeSession!.PlacedObjects > 0 &&
                    _nativeSession.ObjectIdentities.Count ==
                        _nativeSession.PlacedObjects + _nativeSession.SpeedboardSigns &&
                    // Trackmark/trigger identities are not contact registry actors.
                    // Compare the actual assembled typed population, not the old
                    // invalid formula over every placed-object identity.
                    _nativeSession.RegistryTrackObjects == _nativeSession.TrackObjectPlacements.Count &&
                    _nativeSession.TrackObjectPlacements.SequenceEqual(
                        NativeNormalSession.LoadContactRegistryPlacements(_scene!.Assets,
                            LegacyAuthoredProfilePolicy.UseAuthoredProfileObjects(_scene.Assets,null))) &&
                    _nativeSession.VehicleCount == installed.Trains.SelectMany(t => t.Vehicles).Count(),
                    () => $"placed={_nativeSession?.PlacedObjects} " +
                        $"identities={_nativeSession?.ObjectIdentities.Count} " +
                        $"registry={_nativeSession?.RegistryTrackObjects} " +
                        $"speedboards={_nativeSession?.SpeedboardSigns} " +
                        $"unplaced={_nativeSession?.UnplacedTrackObjects} " +
                        $"vehicles={_nativeSession?.VehicleCount}");
                Assert("manager order covers every live manager", () =>
                    installed!.NativeWorld!.LastManagerOrder.Count ==
                    installed.Trains.Count(t => !t.Consumed) &&
                    installed.NativeWorld.Managers.Count == installed.Trains.Count(t => !t.Consumed),
                    () => $"order={installed?.NativeWorld?.LastManagerOrder.Count}");
                Assert("main then post ran over the real member sets", () =>
                    installed!.NativeWorld!.LastSteps.Count == installed.Trains.Count(t => !t.Consumed) &&
                    installed.NativeWorld.LastSteps.All(step => step.MainMembers.Count > 0 &&
                        step.PostMembers.Count > 0) &&
                    installed.SecondPostInvoked > 0,
                    () => $"steps={installed?.NativeWorld?.LastSteps.Count} secondPost={installed?.SecondPostInvoked}");
                Assert("publication order executed in the decoded frame-driver order", () =>
                {
                    var trace = installed!.PublicationBatch.Trace;
                    string[] head = ["session", "modifier-flush", "deferred-split-flush",
                        "deferred-split-sample", "scene", "modifier-clear", "retire-events",
                        "signal-schedule"];
                    if (trace.Count < head.Length) return false;
                    for (int i = 0; i < head.Length; i++)
                        if (trace[i] != head[i]) return false;
                    return trace.Skip(head.Length).All(t => t.StartsWith("signal:", StringComparison.Ordinal)) &&
                        installed.PublicationBatch.Ticks.SignalSchedule > 0;
                }, () => string.Join(",", installed!.PublicationBatch.Trace.Take(10)));
                Assert("signal schedule owners come from the real VM route signals", () =>
                    _nativeSession!.SignalScheduleCount > 0 &&
                    _nativeSession.SignalScheduleCount + _nativeSession.UnboundSignalRecords >=
                    _nativeSession.SignalScheduleCount &&
                    installed!.PublicationBatch.Ticks.SignalSchedule >=
                    installed.NativeWorld!.CompletedFrames,
                    () => $"schedules={_nativeSession?.SignalScheduleCount} unbound={_nativeSession?.UnboundSignalRecords}");
                Assert("absent publication producers are named and those lists stay real-empty", () =>
                    _nativeSession!.NamedUnsupportedProducers.Any(p => p.Contains("0x131980", StringComparison.Ordinal)) &&
                    _nativeSession.NamedUnsupportedProducers.Any(p => p.Contains("0x36193c", StringComparison.Ordinal)) &&
                    _nativeSession.NamedUnsupportedProducers.Any(p => p.Contains("0x15610c", StringComparison.Ordinal)) &&
                    installed!.PublicationBatch.SceneObjects.Count == 0 &&
                    installed.PublicationBatch.EventPublishers.Count == 0 &&
                    installed.PublicationBatch.SessionActors.Count == 0,
                    () => $"named={_nativeSession?.NamedUnsupportedProducers.Count} scene={installed?.PublicationBatch.SceneObjects.Count}");
                (string Id, uint Identity)? target = null;
                Step("bind a real script target identity", () =>
                {
                    string id = _nativeSession!.ObjectIdentities.Identities.Keys.First();
                    installed!.SetTargetIdentity(installed.Trains[0], id);
                    target = (id, _nativeSession.ObjectIdentities.For(id));
                });
                Assert("script target identity resolves through the object-services map", () =>
                    target is { } bound &&
                    installed!.Trains[0].Physics.EngineControls.Graph.State.TargetObject == bound.Identity,
                    () => target is { } t ? $"{t.Id}={t.Identity}" : "(none)");
                Step("clear script target", () => installed!.ClearTargetReference(installed.Trains[0]));
                Assert("frames advanced through the native world, never the legacy mover", () =>
                    installed!.NativeAdvanceCalls >= 12 && installed.LegacyAdvanceCalls == 0 &&
                    installed.NativeWorld!.CompletedFrames >= 12,
                    () => $"native={installed?.NativeAdvanceCalls} legacy={installed?.LegacyAdvanceCalls} completed={installed?.NativeWorld?.CompletedFrames}");
                Assert("frame count and host stamp advanced once per frame", () =>
                    installed!.FrameCountOwner is not null && installed.FrameStampOwner is not null &&
                    installed.FrameCountOwner.Value == installed.NativeAdvanceCalls &&
                    installed.FrameStampOwner.Current == installed.NativeAdvanceCalls,
                    () => $"frames={installed?.FrameCountOwner?.Value} stamps={installed?.FrameStampOwner?.Current}");
                // Pause and resume keep the session frozen at the window boundary.
                int beforePause = -1;
                Click("driver-pause");
                // Record after the pause click so the recorded frame is the last unpaused one.
                Step("record paused frame count", () =>
                    beforePause = (int)installed!.NativeWorld!.CompletedFrames);
                WaitState(ShellStateKind.Paused, "native pause", 600);
                WaitFrames(30, "paused native session");
                Assert("pause stops the native frames", () =>
                    installed!.NativeWorld!.CompletedFrames == beforePause,
                    () => $"before={beforePause} after={installed?.NativeWorld?.CompletedFrames}");
                Click("pause-resume");
                WaitState(ShellStateKind.Driver, "native resume", 600);
                WaitFrames(10, "resumed native session");
                Assert("resume continues the same installed world", () =>
                    ReferenceEquals(_sim!.NativeWorld, installed!.NativeWorld) &&
                    installed.NativeWorld!.CompletedFrames > beforePause,
                    () => $"completed={installed?.NativeWorld?.CompletedFrames}");
                bool secondRefused = false;
                string secondMessage = "";
                Step("second composition is refused", () =>
                {
                    try
                    {
                        _ = NativeNormalSession.Start(new NativeNormalSessionRequest
                        {
                            World = _sim!,
                            Assets = _scene!.Assets,
                            Host = new NativeNormalSessionHost { Paused = () => true },
                        });
                    }
                    catch (InvalidOperationException e) { secondRefused = true; secondMessage = e.Message; }
                });
                Assert("a second composition of the same session is refused", () =>
                    secondRefused && secondMessage.Contains("already installed", StringComparison.Ordinal),
                    () => secondMessage);
                Step("return to menu", ReturnToMenu);
                Assert("teardown removes the installed world and the session owner", () =>
                    _sim is null && _nativeSession is null && installed!.NativeWorld is null &&
                    installed.LegacyAdvanceCalls == 0,
                    () => $"sim={(_sim is null ? "none" : "live")} world={(installed?.NativeWorld is null ? "uninstalled" : "installed")}");
                break;
            }
            case "native-world-usa":
            case "native-world-british":
            {
                // Both maps now ship the native session identity ceiling (and British its
                // authored speedboards), so the same production entry point installs the
                // native world here instead of refusing on the identity floor.
                string mapId = name.EndsWith("usa", StringComparison.Ordinal)
                    ? "usa-city-and-country" : "british-midlands";
                Step("load " + mapId, () => BeginShellLoad(_shellMenu!.Sessions(mapId).First()));
                WaitState(ShellStateKind.Driver, "native install launch " + mapId, 4800);
                Step("restore scenario focus", () => ShellFocusChanged(true));
                WaitFrames(12, "native frames " + mapId);
                Assert("the native world is installed on this route", () =>
                    _sim is not null && _sim.NativeWorld is not null &&
                    _nativeSession is { Suspended: false } && _nativeRefusal is null &&
                    ReferenceEquals(_sim.NativeWorld, _nativeSession.NativeWorld),
                    () => _nativeRefusal ?? "(no refusal)");
                Assert("every native manager owns current authored geometry and advances", () =>
                    _sim!.NativeAdvanceCalls > 0 && _sim.LegacyAdvanceCalls == 0 &&
                    _sim.NativeWorld!.Managers.Count >= _sim.Trains.Count &&
                    _sim.Trains.SelectMany(t => t.Vehicles).All(v =>
                        v.NativeIdentity != 0 && v.SourceGeometry is not null),
                    () => $"legacy={_sim?.LegacyAdvanceCalls} native={_sim?.NativeAdvanceCalls} " +
                        $"managers={_sim?.NativeWorld?.Managers.Count} trains={_sim?.Trains.Count} " +
                        $"cars={_sim?.Trains.SelectMany(t => t.Vehicles).Count()}");
                break;
            }
            case "native-world-restore":
            {
                // I4: a restored session goes through the same entry point and installs the
                // native world from the SAVED current state. The authored initial seeds are not
                // reapplied; the restored native owners advance from the save.
                TrackPose? savedPose = null;
                SnapshotNativeContinuation? savedNative = null;
                uint savedFrameCount = 0;
                List<SnapshotNativeSignal> savedSignals = new();
                Step("load native restore route", () => BeginShellLoad(
                    _shellMenu!.Sessions(_options.MapId??"outback-australia").First()));
                WaitState(ShellStateKind.Driver, "native restore launch", 4800);
                Step("restore scenario focus", () => ShellFocusChanged(true));
                WaitFrames(8, "native frames before save");
                Step("capture saved car state", () =>
                    savedPose = _sim!.Trains[0].Vehicles[0].Pose);
                Assert("native world installed before the save", () =>
                    _sim?.NativeWorld is not null && _nativeSession is { Suspended: false }, null);
                Step("pause and save", () => { PauseShell("native-restore-check"); SaveShellSession(); });
                Assert("save commits", () => _shellMessage == "Session saved.", () => _shellMessage);
                Step("capture the saved native continuation", () =>
                {
                    savedNative = _nativeSession?.CaptureContinuation("");
                    savedFrameCount = _sim?.FrameCountOwner?.Value ?? 0;
                    savedSignals = savedNative?.Signals.ToList() ?? new List<SnapshotNativeSignal>();
                });
                Step("return to menu", ReturnToMenu);
                Click("main-saved");
                Click("saved-row-0");
                Click("saved-resume");
                WaitState(ShellStateKind.Paused, "native restored session", 4800);
                Assert("restored session installs the native world from the saved state", () =>
                    _sim is not null && _sim.NativeWorld is not null && _nativeSession is
                    { Suspended: false, Origin: NativeNormalSessionOrigin.Restored } &&
                    ReferenceEquals(_sim.NativeWorld, _nativeSession.NativeWorld) &&
                    _nativeRefusal is null,
                    () => _nativeRefusal ?? "(no refusal)");
                Assert("the restored native world binds the save's authored geometry", () =>
                    _sim!.AuthoredGeometry is not null && _sim.AuthoredInitialInputs is not null,
                    null);
                Step("compare the restored native state with the save", () => { });
                Assert("restored cars carry the saved current coordinate, not the seed", () =>
                {
                    if (savedNative is null || _sim?.AuthoredGeometry is null) return false;
                    var cars = _sim.Trains.SelectMany(t => t.Vehicles)
                        .ToDictionary(v => v.SourceKey, StringComparer.Ordinal);
                    foreach (SnapshotNativeVehicle row in savedNative.Vehicles)
                    {
                        if (!cars.TryGetValue(row.Id, out var car) ||
                            car.SourceGeometry is not { } geometry) return false;
                        if (geometry.Coordinate.Edge != row.Coordinate.Edge ||
                            BitConverter.SingleToUInt32Bits(geometry.Coordinate.Distance) !=
                                BitConverter.SingleToUInt32Bits(row.Coordinate.Distance) ||
                            geometry.Coordinate.Flipped != row.Coordinate.Flipped) return false;
                    }
                    return true;
                }, () => $"{savedNative?.Vehicles.Count ?? 0} saved car rows");
                Assert("restored manager membership and committed speeds are the saved rows", () =>
                {
                    if (savedNative is null) return false;
                    var rows = savedNative.Managers.ToDictionary(m => m.ConsistIndex);
                    foreach (Train train in _sim!.Trains)
                    {
                        if (!rows.TryGetValue(train.ConsistIndex, out var row) ||
                            train.Physics.EngineControls.Graph is not { } graph ||
                            graph.State.MembershipSerial != row.MembershipSerial ||
                            MathF.Abs(graph.State.SignedSpeed - row.SignedSpeed) > 1e-6f)
                            return false;
                    }
                    return true;
                }, () => $"{savedNative?.Managers.Count ?? 0} saved manager rows");
                Assert("restored frame word and signal schedulers continue the save", () =>
                {
                    if (_sim?.FrameCountOwner?.Value != savedFrameCount) return false;
                    var live = _nativeSession?.SignalSchedules.ToDictionary(s => s.Identity) ??
                        new Dictionary<uint, NativeSignalScheduleOwner>();
                    foreach (SnapshotNativeSignal row in savedSignals)
                    {
                        if (!live.TryGetValue(row.Identity, out var schedule) ||
                            MathF.Abs(schedule.State.Elapsed - row.Elapsed) > 1e-6f ||
                            schedule.State.Flags != row.Flags ||
                            schedule.Ticks != row.Ticks) return false;
                    }
                    return true;
                }, () => $"frame={_sim?.FrameCountOwner?.Value}/{savedFrameCount} " +
                    $"signals={savedSignals.Count}");
                Assert("restored car keeps its saved pose", () =>
                    savedPose is { } saved && _sim!.Trains[0].Vehicles[0].Pose.Edge == saved.Edge &&
                    _sim.Trains[0].Vehicles[0].Pose.Dir == saved.Dir &&
                    MathF.Abs(_sim.Trains[0].Vehicles[0].Pose.S - saved.S) < .001f,
                    () => $"saved={savedPose?.Edge}:{savedPose?.S} live={_sim?.Trains[0].Vehicles[0].Pose.Edge}:{_sim?.Trains[0].Vehicles[0].Pose.S}");
                long nativeBefore = -1;
                long legacyBefore = -1;
                Step("record restored advance counts", () =>
                {
                    nativeBefore = _sim!.NativeAdvanceCalls;
                    legacyBefore = _sim.LegacyAdvanceCalls;
                });
                Click("pause-resume");
                WaitState(ShellStateKind.Driver, "restored native resume", 600);
                WaitFrames(12, "restored native frames");
                Assert("restored session continues the installed native world", () =>
                    _sim!.NativeAdvanceCalls > nativeBefore &&
                    _sim.LegacyAdvanceCalls == legacyBefore &&
                    _nativeSession is { Suspended: false } &&
                    _sim.NativeWorld!.CompletedFrames >= 10,
                    () => $"native={_sim?.NativeAdvanceCalls} (was {nativeBefore}) " +
                        $"legacy={_sim?.LegacyAdvanceCalls} (was {legacyBefore}) " +
                        $"completed={_sim?.NativeWorld?.CompletedFrames}");
                break;
            }
            case "native-coordinate-probe":
            {
                // Read-only diagnostic (I3-actor): measure how far the installed native
                // authored coordinate domain sits from the application's tessellated rail
                // network for the session's seeded cars. The readback renders the native
                // point; this records the domain delta rather than snapping it away.
                Step("load outback session", () => BeginShellLoad(
                    _shellMenu!.Sessions("outback-australia").First()));
                WaitState(ShellStateKind.Driver, "coordinate probe", 4800);
                WaitFrames(6, "coordinate probe frames");
                Step("measure native coordinate vs application rail", () =>
                {
                    var route = _sim!.AuthoredGeometry!.Route.Route;
                    int count = 0, over = 0;
                    float max = 0f;
                    foreach (var t in _sim.Trains)
                        foreach (var v in t.Vehicles)
                        {
                            var seed = v.AuthoredSeed;
                            if (seed is null) continue;
                            var raw = new NativeTrackCoordinate((int)seed.Handle,
                                BitConverter.UInt32BitsToSingle(seed.DistanceBits), seed.Forward);
                            Vector3 position = route.Position(raw);
                            float error = _sim.Network.Project(position, railOnly: true).Distance;
                            count++;
                            max = MathF.Max(max, error);
                            if (error > .5f)
                            {
                                over++;
                                Console.WriteLine("probe-car " + v.SourceKey + " " + v.Name +
                                    ": coordinate=" + raw.Edge + ":" +
                                    raw.Distance.ToString("F3") + " error=" +
                                    error.ToString("F3"));
                            }
                        }
                    Console.WriteLine("probe-summary: " + count + " cars, " + over +
                        " over 0.5 m, max " + max.ToString("F3") + " m");
                });
                break;
            }            case "native-actor":
            {
                // I3-actor: the installed native world's current results must reach the
                // rendered actor, the HUD and the normal save, and no fitted writer may
                // overwrite them. The drive uses the ordinary SetDriverDcc command path.
                Train? driven = null;
                NativeNormalReadback.Car? lead = null;
                (int Edge, float Distance) coordinateBefore = default;
                Vector3 nativeBefore = default;
                Vector3 actorBefore = default;
                Vector3 publishedBefore = default;
                float speedBefore = 0;
                int parkedBefore = 0;
                Vector3 RenderBodyPosition(Train train)
                {
                    TrainVehicle vehicle = train.Vehicles[0];
                    ConsistInstance consist = _scene!.Consists[vehicle.SourceConsistIndex];
                    int start = consist.VehiclePartStarts[vehicle.SourceVehicleIndex];
                    int count = consist.VehiclePartCounts[vehicle.SourceVehicleIndex];
                    for (int i = start; i < start + count; i++)
                        if (!consist.Parts[i].IsBogey)
                        {
                            ConsistDraw part = consist.Parts[i];
                            return (part.LocalModel.Inverted() * part.Model).Row3.Xyz;
                        }
                    throw new InvalidOperationException("The rendered vehicle has no body part.");
                }
                Step("load outback session", () => BeginShellLoad(
                    _shellMenu!.Sessions("outback-australia").First()));
                WaitState(ShellStateKind.Driver, "native actor launch", 4800);
                Step("restore scenario focus", () => ShellFocusChanged(true));
                WaitFrames(8, "native actor frames");
                Assert("native readback bridge is installed and publishing", () =>
                    _sim?.NativeWorld is not null && _nativeSession is not null &&
                    _nativeSession.Readback.PublishedFrames > 0 &&
                    _nativeSession.Readback.ControlFrames > 0 &&
                    _nativeSession.Readback.CarsPublished > 0 &&
                    _nativeSession.Readback.LastMemberCount > 0,
                    () => $"frames={_nativeSession?.Readback.PublishedFrames} " +
                        $"control={_nativeSession?.Readback.ControlFrames} " +
                        $"cars={_nativeSession?.Readback.CarsPublished}");
                Step("capture the seed native readback", () =>
                {
                    driven = ActiveShellTrain()!;
                    lead = _nativeSession!.Readback.CarOf(driven.Vehicles[0])!;
                    coordinateBefore = (lead.Coordinate.Edge, lead.Coordinate.Distance);
                    nativeBefore = lead.NativePosition;
                    publishedBefore = lead.PublishedPosition;
                    actorBefore = RenderBodyPosition(driven);
                    speedBefore = driven.Speed;
                    parkedBefore = _sim!.Trains.Count(t => t.Speed < .001f &&
                        t.Physics.StartupParkingBrake);
                });
                Assert("every parked car publishes speed zero and its native body", () =>
                {
                    var readback = _nativeSession!.Readback;
                    return driven!.Speed < .001f && parkedBefore == _sim!.Trains.Count(t =>
                        readback.ManagerOf(t) is { Speed: < .001f }) &&
                        _sim.Trains.All(t => readback.ManagerOf(t) is { Cars.Count: > 0 });
                }, () => $"parked={parkedBefore} speed={driven?.Speed:F4}");
                Assert("rendered seed actor is the native along-track result on the drawn rail", () =>
                {
                    var published = _scene!.NativePublishedPose(
                        lead!.Vehicle.SourceConsistIndex, lead.Vehicle.SourceVehicleIndex);
                    if (published is not { } p) return false;
                    TrackPose pose = lead.Vehicle.Pose;
                    Vector3 railCentre = _network!.PositionAt(pose);
                    Vector3 tangent = Vector3.Normalize(_network.DirectionAt(pose));
                    Vector3 nose = Vector3.Normalize(Vector3.TransformVector(Vector3.UnitZ,
                        NativeVehicleRenderPlacement.Rotation(p.Orientation)));
                    float adapterHeight = lead.PublishedPosition.Y - lead.NativePosition.Y;
                    return (p.Position - lead.PublishedPosition).Length < 1e-4f &&
                        (actorBefore - lead.PublishedPosition).Length < 1e-4f &&
                        new Vector2(p.Position.X - railCentre.X,
                            p.Position.Z - railCentre.Z).Length <= .25f &&
                        MathF.Abs(Vector3.Dot(nose, tangent)) >= .9995f &&
                        adapterHeight > .2f && adapterHeight < 1f;
                }, () => $"actorToPublished={(RenderBodyPosition(driven!) - lead!.PublishedPosition).Length:F4} " +
                    $"railLateral={new Vector2(lead.PublishedPosition.X - _network!.PositionAt(lead.Vehicle.Pose).X, lead.PublishedPosition.Z - _network.PositionAt(lead.Vehicle.Pose).Z).Length:F3} " +
                    $"adapterHeight={lead.PublishedPosition.Y - lead.NativePosition.Y:F3}");
                Step("drive selected train", () => SetDriverDcc(.6f));
                // The drive assertion needs real travel (the facing check compares the
                // rendered nose with the motion vector), so wait for the native manager to
                // reach 1 m/s with a bounded frame budget rather than a fixed frame count.
                Step("wait for the native drive", null,
                    () => driven is not null && driven.Speed > 1f, 1800);
                Assert("the command drives through the native manager and advances the current coordinate", () =>
                {
                    var readback = _nativeSession!.Readback;
                    var state = readback.ManagerOf(driven!)!;
                    return (lead!.Coordinate.Edge != coordinateBefore.Edge ||
                            MathF.Abs(lead.Coordinate.Distance - coordinateBefore.Distance) > .05f) &&
                        state.Speed > .05f && driven!.Speed == state.Speed &&
                        state.SignedSpeed != 0f;
                }, () => $"before={coordinateBefore.Edge}:{coordinateBefore.Distance:F3} " +
                    $"after={lead?.Coordinate.Edge}:{lead?.Coordinate.Distance:F3} " +
                    $"manager={_nativeSession?.Readback.ManagerOf(driven!)?.Speed:F3} " +
                    $"signed={_nativeSession?.Readback.ManagerOf(driven!)?.SignedSpeed:F3} " +
                    $"train={driven?.Speed:F3}");
                Assert("the HUD reads the native manager speed and the native distance", () =>
                {
                    var state = _nativeSession!.Readback.ManagerOf(driven!)!;
                    return driven!.Speed == state.Speed &&
                        MathF.Abs(driven.SpeedKmh - state.Speed * 3.6f) < 1e-3f &&
                        SimHud().Contains($"{driven.SpeedKmh:F1} km/h") &&
                        driven.Physics.StartupParkingBrake == false &&
                        Math.Abs(state.Distance) > .01;
                }, () => $"hud='{SimHud()}' distance={_nativeSession?.Readback.ManagerOf(driven!)?.Distance:F3}");
                Assert("the rendered actor follows the native along-track progress on the rails", () =>
                {
                    var published = _scene!.NativePublishedPose(
                        lead!.Vehicle.SourceConsistIndex, lead.Vehicle.SourceVehicleIndex);
                    if (published is not { } p) return false;
                    float nativeMoved = (lead.NativePosition - nativeBefore).Length;
                    float actorMoved = (lead.PublishedPosition - publishedBefore).Length;
                    TrackPose pose = lead.Vehicle.Pose;
                    Vector3 tangent = Vector3.Normalize(_network!.DirectionAt(pose));
                    Vector3 nose = Vector3.Normalize(Vector3.TransformVector(Vector3.UnitZ,
                        NativeVehicleRenderPlacement.Rotation(p.Orientation)));
                    return (p.Position - lead.PublishedPosition).Length < 1e-4f &&
                        (RenderBodyPosition(driven!) - lead.PublishedPosition).Length < 1e-4f &&
                        nativeMoved > .05f && actorMoved > .05f &&
                        actorMoved >= nativeMoved * .5f && actorMoved <= nativeMoved * 2f &&
                        MathF.Abs(Vector3.Dot(nose, tangent)) >= .9995f;
                }, () => $"nativeMoved={(lead!.NativePosition - nativeBefore).Length:F3} " +
                    $"actorMoved={(lead.PublishedPosition - publishedBefore).Length:F3}");
                Assert("the rendered native body faces its direction of travel", () =>
                {
                    var published = _scene!.NativePublishedPose(
                        lead!.Vehicle.SourceConsistIndex, lead.Vehicle.SourceVehicleIndex);
                    if (published is not { } p) return false;
                    Vector3 nose = Vector3.Normalize(Vector3.TransformVector(Vector3.UnitZ,
                        NativeVehicleRenderPlacement.Rotation(p.Orientation)));
                    Vector3 travel = lead.PublishedPosition - publishedBefore;
                    return travel.Length > .5f &&
                        Vector3.Dot(nose, Vector3.Normalize(travel)) > .9f;
                }, () =>
                {
                    var published = _scene!.NativePublishedPose(
                        lead!.Vehicle.SourceConsistIndex, lead.Vehicle.SourceVehicleIndex);
                    Vector3 nose = published is { } p ? Vector3.Normalize(
                        Vector3.TransformVector(Vector3.UnitZ,
                            NativeVehicleRenderPlacement.Rotation(p.Orientation))) : Vector3.Zero;
                    Vector3 travel = lead.PublishedPosition - publishedBefore;
                    return $"dot={(travel.Length > .001f ? Vector3.Dot(nose, Vector3.Normalize(travel)) : 0f):F4} " +
                        $"nose={nose} travelLen={travel.Length:F3}";
                });                Assert("the native readback stays close to the application rail domain", () =>
                    _nativeSession!.Readback.LastMaxProjectionError <= 3f &&
                    _nativeSession.Readback.MaxProjectionError <= 3f,
                    () => $"maxProjection={_nativeSession?.Readback.MaxProjectionError:F3} " +
                        $"worst={_nativeSession?.Readback.LastWorstProjectionCar?.Vehicle.SourceKey}" +
                        $"@edge{_nativeSession?.Readback.LastWorstProjectionCar?.Pose.Edge} " +
                        $"worstError={_nativeSession?.Readback.LastWorstProjectionCar?.ProjectionError:F3} " +
                        $"offset={(_nativeSession?.Readback.LastWorstProjectionCar is { } wc ? (wc.NativePosition - _sim!.Network.PositionAt(wc.Pose)).ToString() : "")} " +
                        $"global={_nativeSession?.Readback.GlobalProjections}");
                long blockedBefore = 0;
                Assert("ApplyTrainPoses cannot overwrite the native actor", () =>
                {
                    blockedBefore = NativePoseWritesBlocked;
                    Vector3 before = RenderBodyPosition(driven!);
                    ApplyTrainPoses(driven!);
                    return NativeReadbackOwnsPoses &&
                        NativePoseWritesBlocked == blockedBefore + 1 &&
                        (RenderBodyPosition(driven!) - before).Length < 1e-5f;
                }, () => $"blocked={NativePoseWritesBlocked} owned={NativeReadbackOwnsPoses}");
                Assert("parked stock stays parked while the driven train moves", () =>
                    _sim!.Trains.Where(t => t != driven).All(t =>
                        t.Speed < .001f && t.Physics.StartupParkingBrake &&
                        _nativeSession!.Readback.ManagerOf(t) is { Speed: < .001f }),
                    () => $"driven={driven?.Speed:F3} parkedSpeeds=" +
                        string.Join(',', _sim!.Trains.Where(t => t != driven)
                            .Select(t => t.Speed.ToString("F3"))));
                Step("pause and save", () =>
                { PauseShell("native-actor-check"); SaveShellSession(); });
                Assert("the normal save captures the readback fields consistently", () =>
                {
                    using var doc = JsonDocument.Parse(File.ReadAllText(ShellSavePath));
                    var rows = doc.RootElement.GetProperty("trains").EnumerateArray().ToArray();
                    var row = rows.Single(t =>
                        t.GetProperty("consistIndex").GetInt32() == driven!.ConsistIndex);
                    var parked = rows.Where(t =>
                        t.GetProperty("consistIndex").GetInt32() != driven!.ConsistIndex).ToArray();
                    return row.GetProperty("speed").GetSingle() > .05f &&
                        !row.GetProperty("startupParkingBrake").GetBoolean() &&
                        MathF.Abs(row.GetProperty("distance").GetSingle() -
                            (float)_nativeSession!.Readback.ManagerOf(driven!)!.Distance) < .01f &&
                        row.GetProperty("vehicles").EnumerateArray().Any(v =>
                            v.TryGetProperty("source", out _)) &&
                        parked.All(t => t.GetProperty("speed").GetSingle() < .001f &&
                            t.GetProperty("startupParkingBrake").GetBoolean());
                }, () => _shellMessage);
                Step("return to menu", ReturnToMenu);
                Assert("native teardown returns pose ownership to the application", () =>
                    _sim is null && _nativeSession is null && _nativeRefusal is null, null);
                break;
            }
            case "native-audio":
            {
                // I5 normal-path proof: ONE production audio seam over the window's real
                // AudioEngine, the D4 owner table (legacy engine transitions; native
                // horn/slack/track), the unsupported engine_loop.wav branch (0 voices, one
                // report per powered car), horn/slack events through the real AudioEngine,
                // and no event class scheduled twice.
                Train? active = null;
                NativeProductionAudio? audio = null;
                int powered = 0;
                int trackRequestsBefore = 0;
                string hornId = "";
                // Exact coupler-sound acceptance (I5b): a real split/rejoin command on a
                // multi-car train must drive the decoded SecondPost step-16 gap-sign event,
                // which must select fx_slack0..2 through the engine RNG (never the legacy
                // 0,1,2 rotation) with the decoded ref/max/pitch and the 0.2 s cooldown.
                Train? couplerTrain = null;
                Train? couplerDetached = null;
                int slackBeforeSplit = 0, slackAfterSplit = 0, slackAfterCouple = 0;
                int commandSignsBeforeSplit = 0, commandSignsAfterSplit = 0,
                    commandSignsAfterCouple = 0;
                int clipCountBeforeSplit = 0, clipCountAfterSplit = 0,
                    clipCountAfterCouple = 0;
                int legacyCouplingBefore = 0;
                string splitReason = "", coupleReason = "";
                bool SlackRequestsAccountedFor(NativeProductionAudio source)
                {
                    var requests = _nativeSession!.SlackEventLog;
                    var results = source.Reports.Where(report => report.Kind is
                        "slack" or "slack-headroom" or "slack-budget" or "slack-missing").ToArray();
                    if (results.Length != requests.Count || source.SlackMissingClips != 0 ||
                        source.SlackClipOrder.Count != source.SlackPlays ||
                        source.SlackVariants.Count != source.SlackPlays) return false;
                    int played = 0;
                    for (int index = 0; index < results.Length; index++)
                    {
                        var (car, variant) = requests[index];
                        var result = results[index];
                        if (result.Car != car || variant is < 0 or >= 3) return false;
                        if (result.Kind is "slack-headroom" or "slack-budget") continue;
                        string clip = "fx_slack" + variant;
                        if (result.Kind != "slack" || played >= source.SlackPlays ||
                            source.SlackClipOrder[played] != clip || source.SlackVariants[played] != variant ||
                            !result.Detail.StartsWith("id=" + clip + " ", StringComparison.Ordinal)) return false;
                        played++;
                    }
                    return played == source.SlackPlays;
                }
                Step("load outback session", () => BeginShellLoad(
                    _shellMenu!.Sessions("outback-australia").First()));
                WaitState(ShellStateKind.Driver, "native audio launch", 4800);
                Step("restore scenario focus", () => ShellFocusChanged(true));
                WaitFrames(8, "native audio frames");
                Step("capture the audio owner", () =>
                {
                    active = ActiveShellTrain()!;
                    audio = _nativeSession?.Audio;
                    powered = _sim!.Trains.SelectMany(t => t.Vehicles)
                        .Count(c => c.Spec.Engine is { FuelMassKg: > 0f });
                    trackRequestsBefore = _sim.TrackAudioRequests(active).Count;
                });
                Assert("one native audio seam is bound over the window AudioEngine", () =>
                    _sim?.NativeWorld is not null && _nativeSession is not null &&
                    audio is { IsBound: true } && ReferenceEquals(audio.World, _sim),
                    () => $"session={(_nativeSession is null ? "none" : "live")} " +
                        $"owner={(audio is null ? "unbound" : "bound")} " +
                        $"named={(audio is null ? _nativeSession?.NamedUnsupportedProducers.FirstOrDefault(p => p.StartsWith("native audio seam", StringComparison.Ordinal)) : "seam")}");
                Assert("audio owner table keeps legacy engine transitions and native horn/slack/track/points", () =>
                {
                    if (audio is not { IsBound: true } a) return false;
                    return a.Ownership.Table.Count >= 11 &&
                        a.Ownership.EngineTransitions.Contains("legacy", StringComparison.Ordinal) &&
                        a.Ownership.EngineNativeLoop.Contains("engine_loop.wav", StringComparison.Ordinal) &&
                        a.Ownership.HornInputIsNative &&
                        (a.Ownership.LegacySuppressed & NativeAudioClasses.EngineTransitions) == 0 &&
                        (a.Ownership.LegacySuppressed & NativeAudioClasses.CouplingSlack) != 0 &&
                        (a.Ownership.LegacySuppressed & NativeAudioClasses.Joints) != 0 &&
                        (a.Ownership.LegacySuppressed & NativeAudioClasses.Points) != 0;
                }, () => "suppressed=" + audio?.Ownership.LegacySuppressed);
                Assert("zero native engine voices exist on base content", () =>
                {
                    if (audio is not { IsBound: true } a) return false;
                    return a.EngineVoices == 0 && a.HornStarts == 0 &&
                        !_audio!.HornEvents.Any(e => e.Id == NativeProductionAudio.EngineLoopKey);
                }, () => "engine-voices=" + audio?.EngineVoices);
                Assert("one engine-loop-missing report per powered car names the absent clip", () =>
                {
                    if (audio is not { IsBound: true } a) return false;
                    return powered > 0 && a.PoweredCars == powered &&
                        a.EngineLoopReports.Count == powered &&
                        a.EngineLoopReports.All(r => r.Kind == "engine-loop-missing" &&
                            r.Detail.Contains(NativeProductionAudio.EngineLoopKey,
                                StringComparison.Ordinal));
                }, () => "reports=" + audio?.EngineLoopReports.Count + " powered=" + powered);
                Assert("unsupported audio content is reported by name", () =>
                {
                    if (audio is not { IsBound: true } a) return false;
                    return a.Reports.Any(r => r.Kind == "announcement-unsupported") &&
                        a.Reports.Any(r => r.Kind == "steam-med-missing") &&
                        a.Reports.Any(r => r.Kind == "track-joint-content") &&
                        a.Reports.Any(r => r.Kind == "crossing-bell-missing") &&
                        a.Reports.Any(r => r.Kind == "horn-retrigger-dormant");
                }, () => string.Join(",", audio?.Reports
                    .Select(r => r.Kind).Where(k => k is "announcement-unsupported" or
                        "steam-med-missing" or "track-joint-content" or
                        "crossing-bell-missing" or "horn-retrigger-dormant") ?? []));
                Step("drive the active train", () => SetDriverDcc(.6f));
                Step("wait for legacy engine transitions", null,
                    () => _trainAudio!.Events.Any(e => e.Kind is "engine-step" or "engine-loop"),
                    1800);
                Assert("legacy engine transition/idle audio still plays under native ownership", () =>
                {
                    var events = _trainAudio!.Events
                        .Where(e => e.Kind is "engine-step" or "engine-loop").ToArray();
                    return events.Length > 0 &&
                        events.All(e => e.Clip.StartsWith("eng_", StringComparison.Ordinal)) &&
                        _trainAudio.ActiveEngineLoops > 0 &&
                        _trainAudio.ActiveEngineLoops <= Math.Min(powered, AudioEngine.MaxChannels);
                }, () =>
                {
                    int events = _trainAudio!.Events
                        .Count(e => e.Kind is "engine-step" or "engine-loop");
                    return $"engine events={events} active={_trainAudio.ActiveEngineLoops}";
                });
                Step("clear horn events and press H", () =>
                {
                    _audio!.ClearHornEvents();
                    hornId = ActiveHornId(active!)!;
                    HornDown(active!);
                });
                WaitFrames(6, "native horn start");
                Assert("H starts exactly one mapped horn through the seam", () =>
                {
                    if (audio is not { IsBound: true } a) return false;
                    int downs = _audio!.HornEvents
                        .Count(e => e.Action is "down" or "down-headless");
                    return a.HornStarts == 1 && a.HornStops == 0 && downs == 1 &&
                        _audio.HornEvents.Any(e => e.Id == hornId &&
                            e.InstanceKey == NativeProductionAudio.HornInstance);
                }, () =>
                {
                    int downs = _audio!.HornEvents
                        .Count(e => e.Action is "down" or "down-headless");
                    return $"id={hornId} starts={audio?.HornStarts} downs={downs}";
                });
                Step("press H again while sounding", () => HornDown(active!));
                WaitFrames(8, "horn hold");
                Assert("holding H does not create a second horn start", () =>
                {
                    if (audio is not { IsBound: true } a) return false;
                    int downs = _audio!.HornEvents
                        .Count(e => e.Action is "down" or "down-headless");
                    return a.HornStarts == 1 && downs == 1 &&
                        _audio.ActiveHornVoices == 1;
                }, () =>
                {
                    int downs = _audio!.HornEvents
                        .Count(e => e.Action is "down" or "down-headless");
                    return $"starts={audio?.HornStarts} downs={downs} " +
                        $"active={_audio.ActiveHornVoices}";
                });
                Step("release H", () => HornUp());
                Step("wait for the 700 ms release to finish", null,
                    () => _audio!.ActiveHornVoices == 0, 900);
                Assert("release stops that instance with the decoded 700 ms release", () =>
                {
                    if (audio is not { IsBound: true } a) return false;
                    return a.HornStops == 1 && !a.HornSounding && !_nativeHornRequested &&
                        _audio!.HornEvents.Any(e => e.Action is "release" or "release-headless") &&
                        _audio.ActiveHornVoices == 0;
                },
                    () => "stops=" + audio?.HornStops + " active=" + _audio?.ActiveHornVoices +
                        " events=" + string.Join(",", _audio?.HornEvents.Select(e => e.Action) ?? []));
                Step("request the horn only through the native step-11 input", () =>
                {
                    _nativeHornRequested=true;
                    _nativeHeldHornCar=PlayerHornVehicle(active!);
                    if(_nativeHeldHornCar is {} car)car.NativeHornDemand=1f;
                });
                WaitFrames(6, "native horn request");
                Assert("the native step-11 request starts the same AudioEngine instance", () =>
                {
                    if (audio is not { IsBound: true } a) return false;
                    return a.HornStarts == 2 && a.HornSounding &&
                        _audio!.HornEvents.Any(e => e.Action is "down" or "down-headless");
                }, () => "starts=" + audio?.HornStarts + " sounding=" + audio?.HornSounding);
                Step("clear the native horn request", () =>
                {
                    _nativeHornRequested=false;
                    if(_nativeHeldHornCar is {} car)car.NativeHornDemand=0f;
                    _nativeHeldHornCar=null;
                });
                Step("wait for the native horn stop", null,
                    () => _audio!.ActiveHornVoices == 0, 900);
                Assert("the native leave path stops the horn", () =>
                {
                    if (audio is not { IsBound: true } a) return false;
                    return a.HornStops == 2 && !a.HornSounding &&
                        _audio!.ActiveHornVoices == 0;
                }, () => "stops=" + audio?.HornStops + " active=" + _audio?.ActiveHornVoices);
                // ---- horn release contract (0x5297e8 release(700) + 0x18e784 telescope) ----
                // QR 2100 (-1:42003101) is the reported cut: semantics start-loop-end carried
                // an end clip and ReleaseCrossfadeSeconds=0, so FinishHorn hard-stopped the
                // start+loop voices and swapped to the 1.26 s tail. The decoded release is a
                // 700 ms linear amplitude fade on the sustaining voice, with no stop and no
                // end clip. Drive the real AudioEngine with a deterministic tick fixture:
                // gain 1.0 at release, ~50% at +350 ms, ~14.3% at +600 ms, gone at +710 ms.
                const string qrHorn = "horn_hs_n1_42003101";
                const string fadeProbe = "horn:fade-probe";
                float fadeGain0 = -1f, fadeGain350 = -1f, fadeGain600 = -1f;
                int fadeActive350 = -1, fadeActive710 = -1;
                bool fadeReleasedVoice = false, fadeLoopAt710 = false;
                Step("run the QR 2100 horn release fixture", () =>
                {
                    _audio!.StartHorn(qrHorn, null, 1f, fadeProbe);
                    _audio.Tick(1f); // 0.755 s source attack completes -> held loop
                    fadeGain0 = _audio.ReadVoice(fadeProbe + ":loop")?.Gain ?? -1f;
                    _audio.ReleaseHorn(fadeProbe); // non-immediate: the decoded release(700)
                    fadeReleasedVoice = _audio.ReadVoice(fadeProbe + ":loop") is not null;
                    _audio.Tick(.35f);
                    fadeGain350 = _audio.ReadVoice(fadeProbe + ":loop")?.Gain ?? -1f;
                    fadeActive350 = _audio.ActiveHornVoices;
                    _audio.Tick(.25f);
                    fadeGain600 = _audio.ReadVoice(fadeProbe + ":loop")?.Gain ?? -1f;
                    _audio.Tick(.11f); // total 0.71 s > the decoded 700 ms
                    fadeLoopAt710 = _audio.ReadVoice(fadeProbe + ":loop") is not null;
                    fadeActive710 = _audio.ActiveHornVoices;
                    Console.WriteLine($"horn-fade: id={qrHorn} gain0={fadeGain0:F4} " +
                        $"+350ms={fadeGain350:F4} +600ms={fadeGain600:F4} " +
                        $"active+350={fadeActive350} active+710={fadeActive710} " +
                        $"loopAfter={fadeLoopAt710} noStopAtRelease={fadeReleasedVoice}");
                });
                Assert("the QR 2100 start-loop-end horn is bound to the 700 ms fade with no end clip", () =>
                    _audio!.HornSpecFor(qrHorn) is { Loop: not null, End: null,
                        Semantics: "start-loop-end" } spec &&
                    Math.Abs(spec.ReleaseCrossfadeSeconds - .7f) < 1e-6f,
                    () => "spec=" + (_audio?.HornSpecFor(qrHorn) is { } s
                        ? $"loop={s.Loop is not null} end={s.End ?? "none"} " +
                          $"semantics={s.Semantics} release={s.ReleaseCrossfadeSeconds:F3}s"
                        : "(unmapped)"));
                Assert("the horn release is a 700 ms linear fade, not a hard cut", () =>
                    fadeReleasedVoice && fadeGain0 > 0f &&
                    Math.Abs(fadeGain350 / fadeGain0 - .5f) <= .01f &&
                    fadeActive350 >= 1 &&
                    Math.Abs(fadeGain600 / fadeGain0 - (1f - 600f / 700f)) <= .02f &&
                    fadeActive710 == 0 && !fadeLoopAt710,
                    () => $"gain 0ms={fadeGain0:F4} 350ms={fadeGain350:F4} " +
                        $"({(fadeGain0 > 0f ? fadeGain350 / fadeGain0 * 100f : -1f):F1}%) " +
                        $"600ms={fadeGain600:F4} active@350ms={fadeActive350} " +
                        $"active@710ms={fadeActive710} loop@710ms={fadeLoopAt710} " +
                        $"noStopAtRelease={fadeReleasedVoice}");
                Assert("every source slack event reaches its extracted clip or has a mixer refusal", () =>
                    audio is { IsBound: true } a && a.SlackPlays > 0 && SlackRequestsAccountedFor(a),
                    () => "native=" + _nativeSession?.SlackEvents + " plays=" + audio?.SlackPlays +
                        " refusals=" + audio?.Reports.Count(r => r.Kind is "slack-headroom" or "slack-budget") +
                        " missing=" + audio?.SlackMissingClips + " clips=" +
                        string.Join(",", audio?.SlackClipOrder ?? []));
                Assert("the legacy coupling scheduler does not double-run native slack", () =>
                    _trainAudio!.Events.All(e => e.Kind != "coupling"),
                    () => _trainAudio!.Events.Count(e => e.Kind == "coupling") +
                        " legacy coupling events");
                WaitFrames(30, "native track row");
                Assert("the native manager row reaches the production consumer with correct speed gates", () =>
                {
                    if (audio is not { IsBound: true } a) return false;
                    int requests = _sim!.TrackAudioRequests(active!).Count;
                    // Band 3 is the decoded 15 m accumulator wrap = rail-joint one-shot.
                    int topBand = _sim.TrackAudioRequests(active!).Count(r => r.Band == 3);
                    return requests > trackRequestsBefore && a.TrackRequests > 0 &&
                        (MathF.Abs(active!.Speed)*3.6f<20
                            ? (_audio!.ReadVoice("native:"+active.ConsistIndex+":track")?.Gain??0)<.001f
                            : a.TrackRollingStarts>0);
                }, () =>
                {
                    int requests = _sim!.TrackAudioRequests(active!).Count;
                    return "requests=" + requests + " before=" + trackRequestsBefore +
                        " consumed=" + audio?.TrackRequests +
                        " rolling=" + audio?.TrackRollingStarts +
                        " joints=" + audio?.TrackJointPlays;
                });
                // ---- single-joint impact clip (decoded 0x54d8c4/0x54e7f4) ----------------
                // Band 3 is the manager row's derived joint impact. The bound clip must be the
                // junction bump (sounds/junction/bump.wav) - the only track/junction one-shot
                // with a decoded native consumer - never the rotated fx_wheel_clang1..4 family
                // (measured muffled clunk, no native consumer), a points passage or a lever.
                Step("drive one decoded band-3 joint impact through the seam", () =>
                {
                    TrainVehicle car = active!.Vehicles[0];
                    audio!.ConsumeTrackRequest(active,
                        new NativeTrackAudioRequest(car.NativeIdentity, 3, 15d, 8f));
                });
                Assert("rail joint impacts use the original wheel-clang family", () =>
                {
                    if (audio is not { IsBound: true } a) return false;
                    var joints = a.Reports.Where(r => r.Kind == "track-joint").ToArray();
                    return a.TrackJointPlays >= 1 &&
                        a.TrackJointBumpPlays == 0 &&
                        a.JointClipId.StartsWith("fx_wheel_clang",StringComparison.Ordinal) &&
                        joints.Length > 0 && joints.All(r =>
                            r.Detail.Contains("clip=fx_wheel_clang",
                                StringComparison.Ordinal));
                }, () => "clip=" + audio?.JointClipId +
                    " joints=" + audio?.TrackJointPlays +
                    " bump=" + audio?.TrackJointBumpPlays + " reports=" +
                    string.Join(" | ", audio?.Reports.Where(r => r.Kind == "track-joint")
                        .Select(r => r.Detail) ?? []));
                Assert("rail joints never substitute the junction bump", () =>
                {
                    if (audio is not { IsBound: true } a) return false;
                    return a.TrackJointBumpPlays == 0 &&
                        a.Reports.Where(r => r.Kind == "track-joint").All(r =>
                            !r.Detail.Contains("fx_junction_bump", StringComparison.Ordinal));
                }, () => "joint reports=" + string.Join(" | ", audio?.Reports
                    .Where(r => r.Kind == "track-joint").Select(r => r.Detail) ?? []));
                Assert("legacy rolling/joint schedulers stay off while the native row owns them", () =>
                    _trainAudio!.Events.All(e => e.Kind is not
                        ("rolling" or "joint" or "clatter-loop")),
                    () => string.Join(",", _trainAudio!.Events
                        .Where(e => e.Kind is "rolling" or "joint" or "clatter-loop")
                        .Select(e => e.Kind).Distinct()));
                Assert("native points ownership is reported and the legacy heuristic is suppressed", () =>
                {
                    if (audio is not { IsBound: true } a) return false;
                    return a.Ownership.Points.Contains("wheels_over_points", StringComparison.Ordinal) &&
                        a.Ownership.Points.Contains("suppressed", StringComparison.Ordinal) &&
                        (a.Ownership.LegacySuppressed & NativeAudioClasses.Points) != 0 &&
                        a.Reports.Any(r => r.Kind == "points-owner") &&
                        a.Reports.Any(r => r.Kind == "track-joint-content");
                },
                    () => audio?.Ownership.Points ?? "(unbound)");
                // ---- exact coupler sounds: real couple/uncouple commands drive step 16 ----
                // The user report is "still not using exact coupler sounds". The decoded
                // event is SecondPost step 16 (0x53e10c) on a front/rear gap-sign change.
                // These steps run the real HUD commands (TrySplit/TryCouple) and require:
                //  * the command publishes the native gap-sign transitions (the physical
                //    receiver retains pointers/gaps and does not reposition the contact),
                //  * the event selects one of the three exact extracted clips fx_slack0..2,
                //  * the variant comes from the engine RNG rather than the legacy 0,1,2
                //    rotation,
                //  * the voice keeps ref 25 / max 200 / pitch 0.3 and the 0.2 s cooldown.
                Step("select a stopped multi-car train for the coupler event", () =>
                {
                    var sim = _sim!;
                    couplerTrain = sim.Trains.FirstOrDefault(t => !t.Consumed &&
                            t.Vehicles.Count >= 2 && t.ControlOwner == TrainControlOwner.Manual &&
                            MathF.Abs(t.Speed) <= .01f)
                        ?? sim.Trains.FirstOrDefault(t => !t.Consumed && t.Vehicles.Count >= 2);
                    if (couplerTrain is null) return;
                    SelectActiveTrain(sim.Trains.IndexOf(couplerTrain));
                    SetDriverDcc(0f);
                    Console.WriteLine("coupler-audio: train='" + couplerTrain.Name + "' cars=" +
                        couplerTrain.Vehicles.Count + " speed=" +
                        couplerTrain.Speed.ToString("F3") + " owner=" +
                        couplerTrain.ControlOwner);
                });
                Assert("a stopped multi-car train is available for the coupler event", () =>
                    couplerTrain is { Consumed: false } && couplerTrain.Vehicles.Count >= 2 &&
                    MathF.Abs(couplerTrain.Speed) <= .01f,
                    () => couplerTrain is null ? "no multi-car train"
                        : "cars=" + couplerTrain.Vehicles.Count + " speed=" +
                          couplerTrain.Speed.ToString("F3"));
                Step("record the pre-command slack baseline", () =>
                {
                    slackBeforeSplit = _nativeSession!.SlackEvents;
                    commandSignsBeforeSplit = _sim!.CouplerCommandGapSignChanges;
                    clipCountBeforeSplit = audio!.SlackClipOrder.Count;
                    legacyCouplingBefore = _trainAudio!.CouplingStarts;
                    Console.WriteLine($"coupler-audio: baseline slack={slackBeforeSplit} " +
                        $"commandSigns={commandSignsBeforeSplit} clips={clipCountBeforeSplit} " +
                        $"legacy={legacyCouplingBefore}");
                });
                Step("uncouple an interior coupling through the real command", () =>
                {
                    if (couplerTrain is null) return;
                    bool ok = _sim!.TrySplit(couplerTrain, 1, out couplerDetached,
                        out splitReason);
                    Console.WriteLine($"coupler-audio: split ok={ok} reason='{splitReason}' " +
                        $"detached='{couplerDetached?.Name}' cars=" +
                        (couplerDetached?.Vehicles.Count ?? -1) + " managers=" +
                        (_sim.NativeWorld?.Managers.Count ?? -1) + " suspended=" +
                        (_nativeSession?.Suspended ?? false));
                });
                WaitFrames(4, "uncouple native frames");
                Step("capture the uncouple slack event", () =>
                {
                    slackAfterSplit = _nativeSession!.SlackEvents;
                    commandSignsAfterSplit = _sim!.CouplerCommandGapSignChanges;
                    clipCountAfterSplit = audio!.SlackClipOrder.Count;
                    Console.WriteLine($"coupler-audio: after uncouple slack={slackAfterSplit} " +
                        $"(+{slackAfterSplit - slackBeforeSplit}) commandSigns=" +
                        $"{commandSignsAfterSplit} " +
                        $"(+{commandSignsAfterSplit - commandSignsBeforeSplit}) clips=" +
                        $"{clipCountAfterSplit} (+{clipCountAfterSplit - clipCountBeforeSplit}) " +
                        $"requests={_sim.CouplerSlackRequests} " +
                        $"gates={_sim.CouplerSlackGateRefusals} legacy=" +
                        $"{_trainAudio!.CouplingStarts}");
                });
                Assert("uncoupling drives the decoded step-16 event and the exact fx_slack clips", () =>
                {
                    if (audio is not { IsBound: true } a) return false;
                    var events = _nativeSession!.SlackEventLog.Skip(slackBeforeSplit).ToArray();
                    var clips = a.SlackClipOrder.Skip(clipCountBeforeSplit).ToArray();
                    return couplerDetached is { Consumed: false } &&
                        _nativeSession is { Suspended: false } &&
                        _sim!.CouplerCommandGapSignChanges > commandSignsBeforeSplit &&
                        events.Length >= 1 && clips.Length == events.Length &&
                        clips.SequenceEqual(events.Select(e => "fx_slack" + e.Variant)) &&
                        clips.All(id => NativeProductionAudio.SlackClipIds
                            .Contains(id, StringComparer.Ordinal));
                }, () => "detached=" + (couplerDetached is null ? "none" :
                        couplerDetached.Vehicles.Count + " cars") +
                    " events=" + (slackAfterSplit - slackBeforeSplit) +
                    " commandSigns=" + (commandSignsAfterSplit - commandSignsBeforeSplit) +
                    " clips=" + string.Join(",", audio?.SlackClipOrder
                        .Skip(clipCountBeforeSplit) ?? []));
                // The decoded 0.2 s per-member cooldown is real: an immediate re-couple of the
                // same two boundary members is gated (correctly). Wait out the cooldown so the
                // couple command exercises the event rather than the gate.
                WaitFrames(20, "coupler cooldown before recoupling");
                Step("couple the detached consist back through the real command", () =>
                {
                    if (couplerTrain is null || couplerDetached is null) return;
                    bool ok = _sim!.TryCouple(couplerTrain, couplerDetached, out coupleReason);
                    Console.WriteLine($"coupler-audio: couple ok={ok} reason='{coupleReason}' " +
                        $"cars={couplerTrain.Vehicles.Count} consumed=" +
                        couplerDetached.Consumed + " suspended=" +
                        (_nativeSession?.Suspended ?? false));
                });
                WaitFrames(4, "couple native frames");
                Step("capture the couple slack event", () =>
                {
                    slackAfterCouple = _nativeSession!.SlackEvents;
                    commandSignsAfterCouple = _sim!.CouplerCommandGapSignChanges;
                    clipCountAfterCouple = audio!.SlackClipOrder.Count;
                    Console.WriteLine($"coupler-audio: after couple slack={slackAfterCouple} " +
                        $"(+{slackAfterCouple - slackAfterSplit}) commandSigns=" +
                        $"{commandSignsAfterCouple} " +
                        $"(+{commandSignsAfterCouple - commandSignsAfterSplit}) clips=" +
                        $"{clipCountAfterCouple} (+{clipCountAfterCouple - clipCountAfterSplit}) " +
                        $"requests={_sim.CouplerSlackRequests} " +
                        $"gates={_sim.CouplerSlackGateRefusals} legacy=" +
                        $"{_trainAudio!.CouplingStarts}");
                });
                Assert("coupling drives the decoded step-16 event and the exact fx_slack clips", () =>
                {
                    if (audio is not { IsBound: true } a) return false;
                    var events = _nativeSession!.SlackEventLog.Skip(slackAfterSplit).ToArray();
                    var clips = a.SlackClipOrder.Skip(clipCountAfterSplit).ToArray();
                    return couplerDetached is { Consumed: true } &&
                        _nativeSession is { Suspended: false } &&
                        _sim!.CouplerCommandGapSignChanges > commandSignsAfterSplit &&
                        events.Length >= 1 && clips.Length == events.Length &&
                        clips.SequenceEqual(events.Select(e => "fx_slack" + e.Variant)) &&
                        clips.All(id => NativeProductionAudio.SlackClipIds
                            .Contains(id, StringComparer.Ordinal));
                }, () => "consumed=" + (couplerDetached?.Consumed) +
                    " events=" + (slackAfterCouple - slackAfterSplit) +
                    " commandSigns=" + (commandSignsAfterCouple - commandSignsAfterSplit) +
                    " clips=" + string.Join(",", audio?.SlackClipOrder
                        .Skip(clipCountAfterSplit) ?? []));
                Assert("coupler level 0.3 reaches gain and preserves natural sample pitch", () =>
                {
                    if (couplerTrain is null) return false;
                    var voice = _audio!.ReadVoice(audio!.LastSlackVoiceTag(couplerTrain)??"");
                    return voice is { } v &&
                        Math.Abs(v.Pitch - NativeProductionAudio.SlackPitch) < 1e-3f &&
                        Math.Abs(v.Gain - NativeProductionAudio.SlackGain) < 1e-3f &&
                        Math.Abs(v.ReferenceDistance -
                            NativeProductionAudio.SlackReferenceDistance) < 1e-3f &&
                        Math.Abs(v.MaxDistance -
                            NativeProductionAudio.SlackMaximumDistance) < 1e-2f;
                }, () => "voice=" + (_audio?.ReadVoice(couplerTrain is null?"":audio!.LastSlackVoiceTag(couplerTrain)??"") is { } v
                    ? $"pitch={v.Pitch:F3} ref={v.ReferenceDistance:F1} max={v.MaxDistance:F1}"
                    : "(none)"));
                Step("attempt the hopper coupling_1.wav soundscript binding", () =>
                {
                    TrainVehicle car = _sim!.Trains.SelectMany(t => t.Vehicles).First();
                    bool played = audio!.PlayAssetSoundScript(car,
                        NativeProductionAudio.HopperCouplingTrigger);
                    if (played)
                        throw new InvalidOperationException(
                            "coupling_1.wav soundscript played without an owner");
                });
                Assert("unsupported coupler content is named by asset/event, never substituted", () =>
                {
                    if (audio is not { IsBound: true } a) return false;
                    return !a.HasAssetCouplingSound &&
                        a.Reports.Any(r => r.Kind == "soundscript-unsupported" &&
                            r.Detail.Contains(NativeProductionAudio.HopperCouplingClip,
                                StringComparison.Ordinal) &&
                            r.Detail.Contains(NativeProductionAudio.HopperCouplingTrigger,
                                StringComparison.Ordinal)) &&
                        a.Reports.Any(r => r.Kind == "soundscript-unsupported" &&
                            r.Car.Contains("-1:101254", StringComparison.Ordinal)) &&
                        a.Reports.Any(r => r.Kind == "soundscript-unsupported" &&
                            r.Car.Contains("-1:101032", StringComparison.Ordinal)) &&
                        a.Reports.Any(r => r.Kind == "coupler-air-hose-unsupported") &&
                        a.Reports.Any(r => r.Kind == "coupler-buffer-hit-unsupported") &&
                        a.Reports.Any(r => r.Kind == "coupler-breakage-repair-unsupported") &&
                        a.Reports.Any(r => r.Kind == "coupler-clank-unsupported") &&
                        a.Reports.Where(r => r.Kind == "slack").All(r =>
                            !r.Detail.Contains(NativeProductionAudio.HopperCouplingClip,
                                StringComparison.Ordinal));
                }, () => "reports=" + string.Join(",", audio?.Reports
                    .Where(r => r.Kind.StartsWith("coupler-", StringComparison.Ordinal) ||
                        r.Kind == "soundscript-unsupported")
                    .Select(r => r.Kind + "@" + r.Car).Distinct() ?? []));
                Assert("the decoded slack gate keeps the global gate and the 0.2 s cooldown", () =>
                {
                    if (_sim?.NativeWorld is null || couplerTrain is null) return false;
                    TrainVehicle? probe = _sim.Trains.SelectMany(t => t.Vehicles)
                        .FirstOrDefault(c => !couplerTrain.Vehicles.Contains(c));
                    if (probe is null) return false;
                    var owner = _sim.CouplerSlack(probe);
                    // Start from the owner's own last stamp: the first request is outside its
                    // cooldown regardless of how far the session clock has advanced.
                    double clock = owner.LastEventSeconds + 1d;
                    var global = owner.TriggerDetailed(clock, 1, () => 0, _ => { });
                    var first = owner.TriggerDetailed(clock, 0, () => 2, _ => { });
                    var cooldown = owner.TriggerDetailed(clock, 0, () => 1, _ => { });
                    var again = owner.TriggerDetailed(
                        clock + NativeCouplerSlackSound.CooldownSeconds + .001d, 0, () => 1,
                        _ => { });
                    Console.WriteLine($"coupler-audio: gate global={global.Gate} " +
                        $"first={first.Gate}/{first.Variant} cooldown={cooldown.Gate} " +
                        $"again={again.Gate}/{again.Variant}");
                    return global.Gate == NativeCouplerSlackGate.GlobalGate &&
                        first.Gate == NativeCouplerSlackGate.Played && first.Variant == 2 &&
                        cooldown.Gate == NativeCouplerSlackGate.Cooldown &&
                        again.Gate == NativeCouplerSlackGate.Played && again.Variant == 1;
                }, () => "owner=" + (couplerTrain is null ? "none" : "composed"));
                Assert("the legacy 0,1,2 coupling rotation never sounds in the native session", () =>
                    _trainAudio!.CouplingStarts == legacyCouplingBefore &&
                    _trainAudio.CouplingSuppressedByNative > 0 &&
                    _trainAudio.Events.All(e => e.Kind != "coupling") &&
                    (_trainAudio.Suppressed & NativeAudioClasses.CouplingSlack) != 0,
                    () => "legacy=" + _trainAudio?.CouplingStarts + " suppressedByNative=" +
                        _trainAudio?.CouplingSuppressedByNative + " events=" +
                        _trainAudio?.Events.Count(e => e.Kind == "coupling"));
                Assert("slack variants come from the engine RNG, not the legacy 0,1,2 rotation", () =>
                {
                    var variants = _nativeSession!.SlackEventLog.Select(e => e.Variant)
                        .ToArray();
                    // The legacy fallback rotates 1,2,0,1,... from its zero counter; a
                    // sequence that matches that exactly would not be the engine RNG.
                    bool rotation = variants.Length > 0 &&
                        variants.Select((v, i) => v == (i + 1) % 3).All(ok => ok);
                    return variants.Length >= 4 && variants.All(v => v is >= 0 and < 3) &&
                        variants.Distinct().Count() >= 2 && !rotation;
                }, () => "variants=" + string.Join(",",
                    _nativeSession?.SlackEventLog.Select(e => e.Variant) ?? []));
                Assert("no event class is scheduled by both owners", () =>
                {
                    if (audio is not { IsBound: true } a) return false;
                    return a.EngineVoices == 0 && a.HornStarts == 2 && a.HornStops == 2 &&
                        SlackRequestsAccountedFor(a) &&
                        _trainAudio!.Events.All(e => e.Kind is not
                            ("coupling" or "rolling" or "joint" or "clatter-loop"));
                },
                    () => "horn=" + audio?.HornStarts + "/" + audio?.HornStops +
                        " slack=" + audio?.SlackPlays + "/" + _nativeSession?.SlackEvents);
                Step("suspend the native world for the audio detach check",
                    () => _nativeSession!.Suspend(new NotSupportedException(
                        "scenario: I5 native audio detach check")));
                WaitFrames(4, "native audio detach");
                Assert("native audio detach gives every class back to the legacy scheduler", () =>
                    audio is { IsBound: false } && !audio.HornSounding &&
                    audio.Reports.Any(r => r.Kind == "detach") &&
                    _trainAudio!.Suppressed == NativeAudioClasses.None,
                    () => "bound=" + audio?.IsBound + " suppressed=" + _trainAudio?.Suppressed);
                Step("clear horn events and press H after detach", () =>
                {
                    _audio!.ClearHornEvents();
                    HornDown(active!);
                });
                Assert("the legacy horn path resumes after detach", () =>
                    _audio!.HornEvents.Any(e => e.Id == hornId &&
                        e.Action is "down" or "down-headless" or "oneshot"),
                    () => "events=" + string.Join(",", _audio?.HornEvents.Select(e => e.Action) ?? []));
                Step("release the legacy horn", () => HornUp(immediate: true));
                Assert("the detach leaves no native voice playing", () =>
                    _audio!.ActiveHornVoices == 0, () => "active=" + _audio?.ActiveHornVoices);
                Step("return to menu", ReturnToMenu);
                Assert("teardown disposes the one native audio owner", () =>
                    _sim is null && _nativeSession is null && audio is { IsBound: false },
                    () => "sim=" + (_sim is null ? "none" : "live") +
                        " owner=" + (audio is null ? "none" : audio.IsBound ? "live" : "released"));
                break;
            }
            case "native-audio-device":
            {
                // P0-audio: the normal-play audio route must reach real OpenAL voices, not
                // just the planners/reports. Every event class the normal session can hear is
                // asserted on the window's one AudioEngine: engine idle/transition, native
                // rolling, horn, slack and the band-3 joint impact. The ownership mask must
                // suppress only the classes the native seam genuinely owns, and no class may
                // be globally muted. The native coupling-settle burst (one slack trigger per
                // car) must stay bounded: it used to fill all 32 Critical voices and refuse
                // every other class with "voice headless/silent".
                // Routes: USA City and Country is the map that now installs the native world
                // (I4 session ids); r4 refused it there, which is why normal play used to be
                // fully legacy-owned on this route.
                Train? active = null;
                NativeProductionAudio? owner = null;
                AudioEngine? engine = null;
                string jointTag = "";
                string? selectedHorn = null;
                TrainVehicle? emitter = null;
                AudioEngine.HornEvent? hornStart = null;
                int slackPlays = 0, slackFree = -1, slackVoices = -1;
                int slackExpected = -1, slackRefusals = 0;
                const int BurstRequests = 48;
                bool HornVoicePlaying()
                {
                    hornStart = null;
                    if (engine is null || emitter is null || selectedHorn is null) return false;
                    string nativeTag = "horn:native:" + emitter.SourceKey;
                    foreach (var started in engine.HornEvents.Where(row => row.Action == "down" && row.Id == selectedHorn &&
                        (row.InstanceKey == "horn:player" || row.InstanceKey == nativeTag)))
                    {
                        if (!engine.LiveVoices().Any(voice => voice.Class == AudioEngine.VoiceClass.Critical &&
                            voice.IsPlaying && voice.Gain > .01f &&
                            (voice.Tag == started.InstanceKey ||
                             voice.Tag?.StartsWith(started.InstanceKey + ":", StringComparison.Ordinal) == true))) continue;
                        hornStart = started;
                        return true;
                    }
                    return false;
                }
                string HornResult() => $"vehicle={emitter?.SourceKey}:{emitter?.Spec.Traincar} clip={selectedHorn} " +
                    $"event={hornStart?.Action} instance={hornStart?.InstanceKey}";
                Step("load USA City and Country normal session", () =>
                    BeginShellLoad(_shellMenu!.Sessions("usa-city-and-country").First()));
                WaitState(ShellStateKind.Driver, "audio device launch", 4800);
                Step("restore scenario focus", () => ShellFocusChanged(true));
                WaitFrames(20, "audio device settle");
                Step("select a consist with an original horn", () =>
                {
                    var trains = _sim!.Trains;
                    int index = trains.FindIndex(train => !train.Consumed && PlayerHornVehicle(train) is { } car &&
                        car.Spec.Traincar == "-1:100871" && ActiveHornId(train) is not null);
                    if (index >= 0) SelectActiveTrain(index);
                });
                WaitFrames(10, "selected horn consist");
                Step("capture the live audio route", () =>
                {
                    active = ActiveShellTrain()!;
                    owner = _nativeSession?.Audio;
                    engine = _audio;
                    emitter = active is null ? null : PlayerHornVehicle(active);
                    selectedHorn = active is null ? null : ActiveHornId(active);
                });
                Assert("the selected physical locomotive has its authored horn", () =>
                    emitter?.Spec.Traincar == "-1:100871" && selectedHorn == "horn_hs_523_54610", HornResult);
                Assert("the normal session has one live OpenAL engine and native audio owner", () =>
                    engine is { Enabled: true } && owner is { IsBound: true } &&
                    _sim?.NativeWorld is not null && _nativeSession is { Suspended: false },
                    () => $"enabled={engine?.Enabled} owner={owner?.IsBound} " +
                        $"native={_sim?.NativeWorld is not null} " +
                        $"suspended={_nativeSession?.Suspended}");
                Assert("the master gain and listener are not globally muted", () =>
                    engine!.ReadMasterVolume() > .5f && engine.MasterVolume > .5f,
                    () => $"listener={engine?.ReadMasterVolume():F3} " +
                        $"master={engine?.MasterVolume:F3}");
                Assert("native ownership suppresses only the native-owned event classes", () =>
                {
                    NativeAudioClasses mask = _trainAudio!.Suppressed;
                    return mask == (NativeAudioClasses.Rolling | NativeAudioClasses.Clatter |
                            NativeAudioClasses.Joints | NativeAudioClasses.Points |
                            NativeAudioClasses.CouplingSlack) &&
                        (mask & NativeAudioClasses.EngineTransitions) == 0 &&
                        (mask & NativeAudioClasses.Points) != 0 &&
                        (mask & NativeAudioClasses.BrakeSlip) == 0 &&
                        (mask & NativeAudioClasses.Flange) == 0;
                }, () => "suppressed=" + _trainAudio?.Suppressed);
                Step("drive the consist", () => SetDriverDcc(.5f));
                WaitFrames(60, "engine transition");
                Assert("the legacy engine bed plays on an audible engine voice", () =>
                    engine!.LiveVoices().Any(v =>
                        v.Class == AudioEngine.VoiceClass.Engine && v.IsPlaying &&
                        v.Gain > .01f && v.Tag is string tag &&
                        tag.StartsWith("drive:", StringComparison.Ordinal)),
                    () => "engine voices=" + string.Join(",", engine!.LiveVoices()
                        .Where(v => v.Class == AudioEngine.VoiceClass.Engine)
                        .Select(v => $"{v.Tag}:g{v.Gain:F2}:s{v.State}")));
                Step("probe the recovered wheel band through the production consumer", () =>
                {
                    var car=active!.Vehicles[0];
                    owner!.ConsumeTrackRequest(active,new(car.NativeIdentity,0,0,8f));
                    engine!.Tick(.5f);
                    var wheel=engine.ReadVoice("native:"+active.ConsistIndex+":track");
                    RecordShellCheck("the native rolling seam plays at its recovered speed threshold",
                        wheel is {} w&&w.Gain>.01f&&Math.Abs(w.Pitch-1)<.001f,
                        "wheel at 28.8 km/h="+(wheel?.Gain.ToString()??"missing"));
                });
                Step("clear horn events and press H", () =>
                {
                    engine!.ClearHornEvents();
                    HornDown(active!);
                });
                WaitFrames(10, "horn attack");
                Assert("the selected horn reaches its audible Critical voice", HornVoicePlaying, HornResult);
                Step("release H", () => HornUp());
                WaitFrames(60, "horn release fade");
                Step("play one decoded band-3 joint impact", () =>
                {
                    TrainVehicle car = active!.Vehicles[0];
                    owner!.ConsumeTrackRequest(active,
                        new NativeTrackAudioRequest(car.NativeIdentity, 3, 15d, 8f));
                    jointTag = owner.LastJointVoiceTag??"";
                });
                WaitFrames(3, "joint voice");
                Assert("the joint impact reaches an audible Event voice", () =>
                    engine!.LiveVoices().Any(v =>
                        v.Class == AudioEngine.VoiceClass.Event && v.IsPlaying &&
                        v.Gain > .01f && v.Tag == jointTag),
                    () => "joint=" + (engine!.ReadVoice(jointTag) is { } voice
                        ? $"g{voice.Gain:F2}:s{voice.State}" : "missing"));
                WaitFrames(100, "one-shot reclaim window");
                Assert("a finished one-shot voice is reclaimed instead of holding its slot", () =>
                    engine!.LiveVoices().All(v => v.Tag != jointTag),
                    () => "joint still live=" + (engine!.ReadVoice(jointTag) is { } voice
                        ? $"g{voice.Gain:F2}:s{voice.State}" : "retired"));
                // The native gap trigger fires per car; a coupling settle at load raises it
                // for every car at once. Drive the same shape deterministically.
                Step("fire a coupling-settle slack burst", () =>
                {
                    int before = owner!.SlackPlays;
                    int reportStart = owner.Reports.Count;
                    int liveSlack = engine!.LiveVoices().Count(v => v.IsPlaying &&
                        v.Tag?.Contains(":slack:", StringComparison.Ordinal) == true);
                    slackExpected = Math.Min(Math.Max(0, engine.FreeVoices() - NativeProductionAudio.SlackHeadroomReserve),
                        Math.Max(0, NativeProductionAudio.MaxSlackVoices - liveSlack));
                    TrainVehicle[] cars = _sim!.Trains.SelectMany(t => t.Vehicles).ToArray();
                    for (int i = 0; i < BurstRequests; i++)
                        owner.PlaySlack(cars[i % cars.Length], i % 3);
                    slackPlays = owner.SlackPlays - before;
                    slackRefusals = owner.Reports.Skip(reportStart)
                        .Count(report => report.Kind is "slack-headroom" or "slack-budget");
                    slackFree = engine.FreeVoices();
                    slackVoices = engine.LiveVoices().Count(v =>
                        v.Tag is string tag &&
                        tag.Contains(":slack:", StringComparison.Ordinal));
                });
                Assert("a slack burst stays bounded and leaves the voice pool with headroom", () =>
                    slackPlays == slackExpected && slackPlays + slackRefusals == BurstRequests &&
                    slackFree >= NativeProductionAudio.SlackHeadroomReserve &&
                    slackVoices <= NativeProductionAudio.MaxSlackVoices,
                    () => $"plays={slackPlays} expected={slackExpected} refusals={slackRefusals} free={slackFree} " +
                        $"slackVoices={slackVoices} cap=" + NativeProductionAudio.MaxSlackVoices);
                Step("press H after the slack burst", () =>
                {
                    engine!.ClearHornEvents();
                    HornDown(active!);
                });
                WaitFrames(10, "post-burst horn");
                Assert("the selected horn still reaches the device after a slack burst", HornVoicePlaying, HornResult);
                Step("probe simultaneous native event and rolling voices",()=>
                {
                    // Keep this readback in the controlled consumer step. The
                    // next live frame correctly gates wheels off again while
                    // the starting train is still below 20 km/h.
                    owner!.ConsumeTrackRequest(active!,new(active!.Vehicles[0].NativeIdentity,2,8,8f));
                    engine!.Tick(.5f);
                    var live = engine!.LiveVoices()
                        .Where(v => v.IsPlaying && v.Gain > .01f).ToArray();
                    bool audible=live.Any(v => v.Class == AudioEngine.VoiceClass.Driving) &&
                        live.Any(v => v.Class == AudioEngine.VoiceClass.Engine) &&
                        live.Any(v => v.Class == AudioEngine.VoiceClass.Event) &&
                        live.Any(v => v.Class == AudioEngine.VoiceClass.Critical);
                    RecordShellCheck("no audio class is globally muted in the normal session",audible,
                        "controlled 28.8 km/h production consumer; live classes="+string.Join(",",live
                            .Select(v=>$"{v.Class}:{v.Tag}:g{v.Gain:F2}")));
                });
                Step("release H after the burst", () => HornUp());
                Step("return to menu", ReturnToMenu);
                break;
            }
            case "followup":
            case "followup-restore":
                Step("load explicit exported USA compatibility population",()=>BeginShellLoad(LegacyFollowupFixture78("usa-city-and-country")));
                WaitState(ShellStateKind.Driver,"USA queue",4800);
                WaitFrames(30,"initial VM membership feed");
                Step("select authored Harry queue",()=>SelectActiveTrain(_sim!.Trains.FindIndex(t=>t.Driver?.Name=="Harry")));
                Assert("exported compatibility queue decoded with properties",()=>ActiveShellTrain()?.Driver?.Commands.Count>20&&DriverOrderItems()[0]=="Navigate to Furnace1");
                Assert("original driver face selected",()=>ActiveDriverPortrait()=="hud_driver_harry.png");
                Assert("original active-view glyph",()=>_shellControls.Single(c=>c.Id=="hud-camera").Icon==Art(DriverCameraSprite()));
                Capture("original-USA-driver-queue");
                Step("scroll actual authored queue",()=>ScrollDriverOrders(1));
                Assert("content shifts inside fixed strip",()=>_driverOrdersScroll>0&&ActiveShellTrain()!.Driver!.Index==0);
                Capture("original-USA-queue-scrolled");
                Step("load explicit exported Outback split save fixture",()=>BeginShellLoad(LegacyFollowupFixture78("outback-australia")));
                WaitState(ShellStateKind.Driver,"membership",4800);
                WaitFrames(30,"membership VM feed");
                Step("stop original train",()=>{SetDriverDcc(0);ActiveShellTrain()!.RestoreSnapshot(ActiveShellTrain()!.Direction,0,0,false,true,false);});
                bool restoreNeedsSeed=false;
                if(name=="followup")
                {
                    Step("assign original driver",()=>AssignDriver(_driverCatalog.Single(d=>d.Name=="Andrew")));
                    Step("legacy picker on moving train",()=>
                    {
                        var t=ActiveShellTrain()!;
                        t.RestoreSnapshot(t.Direction,2,t.Distance,false,false,false);
                        ShellLabConsume(new ShellWidget {Id="decouple"});
                    });
                    Step("select moving coupling",()=>
                    {
                        // The native readback owns Train.Speed every frame, so the legacy
                        // moving-train fixture (RestoreSnapshot speed) and the command must
                        // share one frame: the refusal is decided at the click.
                        var t=ActiveShellTrain()!;
                        t.RestoreSnapshot(t.Direction,2,t.Distance,false,false,false);
                        ShellSyntheticClick("uncouple-1");
                    });
                    Assert("legacy picker refuses moving uncouple",()=>
                        ActiveShellTrain()!.Vehicles.Count>1&&_driverNotice.Contains("Stop the train"));
                    Step("legacy picker on script-owned train",()=>
                    {
                        var t=ActiveShellTrain()!;
                        t.RestoreSnapshot(t.Direction,0,t.Distance,false,true,false);
                        t.RestoreControlOwner("Script",null);
                        ShellLabConsume(new ShellWidget {Id="decouple"});
                    });
                    Step("select coupling under script ownership",()=>
                    {
                        var t=ActiveShellTrain()!;
                        int count=t.Vehicles.Count;
                        ShellSyntheticClick("uncouple-1");
                        // Inspect the transaction result immediately: a later
                        // VM owner-notice refresh may replace the HUD notice.
                        RecordShellCheck("legacy picker refuses script-owned uncouple",
                            t.ControlOwner==TrainControlOwner.Script&&t.Vehicles.Count==count&&
                            _driverNotice.Contains("release script/AI control"),_driverNotice);
                    });
                    Step("legacy picker opens without changing membership",()=>
                    {
                        var t=ActiveShellTrain()!;
                        SetDriverDcc(0);
                        t.RestoreSnapshot(t.Direction,0,t.Distance,false,true,false);
                        int count=t.Vehicles.Count;
                        _shellConsumerLog.Add("before split: "+string.Join(',',t.Vehicles.Select(v=>v.SourceKey)));
                        ShellLabConsume(new ShellWidget {Id="decouple"});
                        if(_driverAuxWindow!="Uncouple"||t.Vehicles.Count!=count)
                            throw new InvalidOperationException("Legacy picker changed membership before a coupling was selected");
                    });
                    Click("uncouple-1");
                    Assert("detached source identities retained",()=>ActiveShellTrain()!.Vehicles.Count==1&&_sim!.Trains[^1].Vehicles.Count>0&&_sim.Trains.SelectMany(t=>t.Vehicles).Select(v=>v.SourceKey).Distinct().Count()==_sim.Trains.Sum(t=>t.Vehicles.Count));
                    Step("save a pending driver wait",()=>
                    {
                        var d=ActiveShellTrain()!.Driver!;d.Commands.Add(new DriverCommandState {Kuid="-3:10090",Label="Wait 5 seconds",Properties=JsonSerializer.SerializeToElement(new {timetowait=new[]{5.0}})});
                        d.WaitUntil=_clock+5;d.Running=false;
                    });
                    Step("unassign and reassign without losing the queue",()=>
                    {
                        UnassignDriver();
                        AssignDriver(_driverCatalog.Single(d=>d.Name=="Harry"));
                        var reassignedHarry=ActiveShellTrain()!.Driver
                            ??throw new InvalidOperationException("Harry was not assigned through the actual owner");
                        AssignDriver(_driverCatalog.Single(d=>d.Name=="Andrew"));
                        if(ActiveShellTrain()!.Driver!.Commands.Count!=1||
                           !_driverPool.TryGetValue(reassignedHarry.IdentityKey,out var idleHarry)||
                           !ReferenceEquals(idleHarry,reassignedHarry)||idleHarry.VehicleKey is not null)
                            throw new InvalidOperationException("Driver queue or unassigned state lost");
                    });
                    WaitFrames(30,"VM split membership settled");
                    Click("driver-pause");
                    Step("save dynamic train membership",()=>SaveShellSession());
                    Assert("dynamic save commits",()=>_shellMessage=="Session saved.");
                    Capture("split-save-with-driver");
                    Step("couple unchanged matching ends",()=>
                    {
                        var tail=_sim!.Trains[^1];
                        tail.Driver=new DriverAssignment {Name="Harry",Kuid="-16:10127",VehicleKey=tail.Vehicles[0].SourceKey};
                        if(_sim.TryCouple(ActiveShellTrain()!,tail,out _))throw new InvalidOperationException("Two-driver merge accepted");
                        tail.Driver=null;
                        if(_sim.NativeWorld is not null)
                        {
                            // The installed native manager graph owns the physical graph of
                            // the detached consist: an app-list reversal is not a native
                            // operation (the old fixture only reached the legacy mover
                            // because a legacy uncouple had suspended the native world).
                            // Couple the real split boundary back through the same command.
                            if(!_sim.TryCouple(ActiveShellTrain()!,tail,out string nativeReason))
                                throw new InvalidOperationException(nativeReason);
                            _shellMessage=nativeReason;
                            return;
                        }
                        // Reverse the detached rake without moving it: this
                        // exercises same-end coupling and keeps rendered yaw.
                        tail.Vehicles.Reverse();
                        foreach(var v in tail.Vehicles){v.Pose.Dir=(sbyte)-v.Pose.Dir;v.Reversed=!v.Reversed;}
                        tail.RestoreSnapshot(tail.Direction,0,tail.Distance,false,true,false);
                        if(!_sim!.TryCouple(ActiveShellTrain()!,_sim.Trains[^1],out string reason))throw new InvalidOperationException(reason);
                        _shellMessage=reason;
                    });
                    Assert("merge retains driver and source vehicles",()=>ActiveShellTrain()!.Vehicles.Count>1&&_sim!.Trains[^1].Consumed&&_sim.Trains[^1].Vehicles.Count==0&&ActiveShellTrain()!.Driver?.Name=="Andrew");
                }
                else
                {
                    // followup-restore is documented as the second process of
                    // the followup pair: the usual acceptance run reuses the
                    // same state dir so this scenario restores the save written
                    // by followup. A fresh isolated state dir has no save, so
                    // seed the same split/driver/wait document in-process and
                    // keep every restore assertion unchanged.
                    Step("probe documented followup save",()=>
                    {
                        restoreNeedsSeed=!File.Exists(ShellSavePath);
                        Console.WriteLine("followup-restore: "+(restoreNeedsSeed
                            ? "no prior followup save in this state dir; seeding the split save in-process (isolated mode)"
                            : "using the prior followup save in this state dir (shared fresh-process restore mode)"));
                    });
                    Step("seed split state",()=>
                    {
                        if(!restoreNeedsSeed)return;
                        Train t=ActiveShellTrain()!;
                        SetDriverDcc(0);
                        t.RestoreSnapshot(t.Direction,0,t.Distance,false,true,false);
                        AssignDriver(_driverCatalog.Single(d=>d.Name=="Andrew"));
                        int count=t.Vehicles.Count;
                        ShellLabConsume(new ShellWidget {Id="decouple"});
                        if(_driverAuxWindow!="Uncouple"||t.Vehicles.Count!=count)
                            throw new InvalidOperationException("isolated restore seed changed membership before a coupling was selected");
                    });
                    Step("seed split commit",()=>
                    {
                        if(!restoreNeedsSeed)return;
                        Train t=ActiveShellTrain()!;
                        int before=t.Vehicles.Count;
                        ShellSyntheticClick("uncouple-1");
                        if(t.Vehicles.Count!=1||_sim!.Trains[^1].Vehicles.Count!=before-1)
                            throw new InvalidOperationException("isolated restore seed did not split the rake");
                        DriverAssignment d=t.Driver!;
                        d.Commands.Clear();d.Index=0;d.WaitUntil=null;
                        d.Commands.Add(new DriverCommandState {Kuid="-3:10090",Label="Wait 5 seconds",Properties=JsonSerializer.SerializeToElement(new {timetowait=new[]{5.0}})});
                        d.WaitUntil=_clock+5;d.Running=false;
                        UnassignDriver();
                        AssignDriver(_driverCatalog.Single(d=>d.Name=="Harry"));
                        AssignDriver(_driverCatalog.Single(d=>d.Name=="Andrew"));
                        if(t.Driver is not {Name:"Andrew"}||t.Driver.Commands.Count!=1)
                            throw new InvalidOperationException("isolated restore seed driver state is incomplete");
                    });
                    WaitFrames(30,"seed membership settled");
                    Step("save seeded split state",()=>
                    {
                        if(!restoreNeedsSeed)return;
                        SaveShellSession();
                        if(_shellMessage!="Session saved.")
                            throw new ShellPrerequisiteException(
                                "followup-restore: no preceding followup save and the "+
                                "documented split seed failed ("+_shellMessage+"); run "+
                                "followup in shared mode or provide "+ShellSavePath);
                    });
                }
                Step("restore saved split state",LoadShellSession);
                Assert("membership driver and wait restore",()=>_shellMessage.StartsWith("Session restored")&&ActiveShellTrain()!.Vehicles.Count==1&&_sim!.Trains[^1].Vehicles.Count>0&&ActiveShellTrain()!.Driver is {Name:"Andrew",Commands.Count:1,WaitUntil:not null},
                    ()=>$"message='{_shellMessage}' active={_consistIndex} cars={ActiveShellTrain()?.Vehicles.Count} tail={_sim?.Trains[^1].Vehicles.Count} driver={ActiveShellTrain()?.Driver?.Name} commands={ActiveShellTrain()?.Driver?.Commands.Count} wait={ActiveShellTrain()?.Driver?.WaitUntil} state={_shellState}");
                Assert("unassigned driver survives restore",()=>_driverPool.Values.Any(d=>d.Name=="Harry"&&d.VehicleKey is null));
                Capture("restored-dynamic-membership");
                Step("all exact native time rates",()=>
                {
                    for(int i=0;i<15;i++){_environment.SetAuthoredRateIndex(i+1);if(_environment.Rate!=EnvironmentClock.NativeRate(i))throw new InvalidOperationException("Native time rate mismatch");}
                    _environment.SetAuthoredRateIndex(0);
                });
                Assert("native star textures loaded",()=>_renderer!.OriginalStarsLoaded);
                Step("night with original stars",()=>
                {
                    SetEnvironmentTimeOfDay(0,"record73 star verification");
                    _driverCameraMode="Free roaming view";_camera!.Pitch=.45f;AdoptFreeCameraPose();
                });
                WaitFrames(3,"star sky");Capture("original-star-textures-night");
                break;
            case "hud-repair-review":
            case "hud-repair-restore":
            case "dialog-chrome-review":
                BuildHudRepairReviewScenario(Step,Click,Capture,Assert,WaitFrames,WaitState);
                break;
            case "scenario-lifecycle83":
                BuildScenarioLifecycleAcceptance83("warm",Capture);
                break;
            case "scenario-lifecycle83-cold":
                BuildScenarioLifecycleAcceptance83("cold",Capture);
                break;
            case "legacy-dwarf83":
                BuildLegacySignalAcceptance83("warm",Capture);
                break;
            case "legacy-dwarf83-cold":
                BuildLegacySignalAcceptance83("cold",Capture);
                break;
            case "legacy-dwarf83-historical":
                BuildLegacySignalAcceptance83("historical",Capture);
                break;
            case "lighting-repair-review":
                BuildLightingRepairReview(Step,Capture,Assert,WaitFrames,WaitState);
                break;
            case "evening-ui-repair":
            case "evening-camera-repair":
                BuildEveningRepairReview(Step,Capture,Assert,WaitFrames,WaitState);
                break;
            case "quickdrive-chrome-review":
                BuildQuickDriveChromeReviewScenario(Step,Click,Capture,Assert,WaitFrames,WaitState);
                break;
            case "button-states":
                UiControl Button(string id)=>_shellControls.Single(c=>c.Id==id);
                void PointAt(string id)
                {
                    var c=Button(id);_uiFixturePointer=new Vector2(c.X+c.W/2,c.Y+c.H/2);_uiFixtureDown=false;
                }
                void PressButton(string id)
                {PointAt(id);_uiFixtureDown=true;HandleUiPointer(_uiFixturePointer!.Value,true,true);}
                void ReleaseButton()
                {_uiFixtureDown=false;HandleUiPointer(_uiFixturePointer!.Value,false,false);}
                Step("main menu hover",()=>PointAt("main-routes"));
                // Current original-menu layout: Options/Settings live in the
                // menu popup, so the exclusive-hover assertion uses two real
                // base-menu tiles that are both laid out in MainMenu.
                Assert("main menu has exclusive hover feedback",()=>UiHover(Button("main-routes"))&&!UiHover(Button("main-saved")));
                Capture("main-menu-hover");
                Step("load original button controls",()=>{_uiFixturePointer=null;BeginShellLoad(_shellMenu!.Sessions("outback-australia").First());});
                WaitState(ShellStateKind.Driver,"button states",4800);
                // Driverless selection now correctly hides this panel. Exercise
                // its existing geometry/state assertions with a real driver.
                Step("assign a driver for the DCC panel exercise",()=>AssignDriver(_driverCatalog.Single(d=>d.Name=="Andrew")));
                Assert("dial and exact original play asset recovered",()=>Art("hud_dcc_controller.png") is {Width:128,Height:128}&&Art("hud_pause_on.png") is not null);
                Assert("DCC aspect and buttons follow original panel",()=>
                {
                    var(x,y,s)=DriverDccBounds(ShellUiW,ShellUiH);
                    return MathF.Abs((ShellUiW-x)/(ShellUiH-y)-183f/130)<.0001f &&
                        Button("hud-dcc").W==90*s && Button("hud-stop").W==32*s &&
                        _shellControls.Where(c=>c.Id is "hud-stop" or "hud-decouple" or "hud-pantographs" or "hud-reverse" or "hud-bell" or "hud-ditchlights" or "hud-lights" or "hud-horn").All(c=>c.X>=x&&c.Y>=y&&c.X+c.W<=ShellUiW&&c.Y+c.H<=ShellUiH);
                });
                Step("normal panel",()=>_uiFixturePointer=new Vector2(500,350));Capture("original-dcc-panel");
                Assert("dial visual and input share corrected center",()=>
                {
                    var dial=DriverDialBounds(ShellUiW,ShellUiH);var c=Button("hud-dcc");
                    return c.X==dial.X && c.Y==dial.Y && c.W==dial.Size;
                });
                Assert("original portrait and AI strip assets loaded",()=>Art("hud_driver_andrew.png") is not null&&Art("hud_ai_driver_bg_bottom.png") is not null&&Art("hud_ai_icons.png") is {Width:64,Height:128});
                Step("AI strip reference",()=>Console.WriteLine("portrait vehicle: "+_scene!.Assets.Consists[_consistIndex].Vehicles[0].Name));
                Capture("blank-ai-strip");
                Click("hud-orders-right");
                Assert("U02 arrows do not collapse the AI strip",()=>
                    _shellControls.Any(c=>c.Id=="hud-orders")&&
                    _shellControls.Any(c=>c.Id=="hud-orders-right")&&
                    _driverOrdersScroll==0);
                Click("hud-orders");
                Assert("U02 empty queue arrow clicks are harmless",()=>
                    _driverOrdersScroll==0&&_shellControls.Any(c=>c.Id=="hud-orders"));
                Step("hover lights",()=>PointAt("hud-lights"));
                Assert("light hover uses original over texture",()=>UiSpriteFile(Button("hud-lights"))=="hud_btn_lights_over.png");Capture("lights-hover");
                bool lightBefore=false;
                Step("press lights",()=>{lightBefore=ActiveShellTrain()!.Headlight;PressButton("hud-lights");});
                Assert("press visual before command release",()=>UiDown(Button("hud-lights"))&&ActiveShellTrain()!.Headlight==lightBefore&&UiSpriteFile(Button("hud-lights"))=="hud_btn_lights_on.png");Capture("lights-pressed");
                Step("release lights",ReleaseButton);WaitFrames(2,"selected lights layout");
                Step("leave light hover",()=>_uiFixturePointer=new Vector2(500,350));
                Assert("selected texture follows actual headlights",()=>ActiveShellTrain()!.Headlight!=lightBefore&&UiSpriteFile(Button("hud-lights"))=="hud_btn_lights_on.png");Capture("lights-selected");
                Step("disabled button hover",()=>PointAt("hud-pantographs"));
                Assert("disabled controls do not highlight",()=>!UiHover(Button("hud-pantographs"))&&UiSpriteFile(Button("hud-pantographs"))=="hud_btn_pantographs_off.png");
                Step("press pause then leave",()=>{PressButton("driver-pause");_uiFixturePointer=new Vector2(500,350);ReleaseButton();});
                Assert("drag away cancels pause",()=>_shellState==ShellStateKind.Driver);
                Step("press pause",()=>PressButton("driver-pause"));
                Assert("pause waits for release",()=>_shellState==ShellStateKind.Driver);Capture("pause-pressed");
                Step("release pause",ReleaseButton);WaitFrames(2,"paused layout");
                Assert("paused glyph is original play not atlas arrow",()=>_shellState==ShellStateKind.Paused&&UiSpriteFile(Button("driver-pause"))=="hud_pause_on.png");Capture("paused-original-play");
                Step("release play",()=>{PressButton("driver-pause");ReleaseButton();});
                Assert("play resumes session",()=>_shellState==ShellStateKind.Driver);
                Click("hud-camera");Step("camera selected row",()=>PointAt("hud-view-1"));
                Assert("camera menu highlights actual selection",()=>Button("hud-view-1").Selected&&UiHover(Button("hud-view-1")));Capture("camera-menu-highlight");
                Click("hud-view-2");
                Assert("lineside toolbar follows selected view",()=>Button("hud-camera").Icon==Art("hud_source_kuid_447264_1117_icon.png"));
                Click("hud-camera");Click("hud-view-3");
                Assert("free roaming toolbar follows selected view",()=>Button("hud-camera").Icon==Art("hud_source_kuid_447264_1118_icon.png"));
                Click("hud-camera");Click("hud-view-1");
                Assert("chase toolbar returns to original glyph",()=>Button("hud-camera").Icon==Art("hud_source_kuid_447264_1116_icon.png"));
                Click("hud-menu");Step("menu option hover",()=>PointAt("hud-options"));Capture("menu-options-hover");
                Click("hud-options");Step("settings row hover",()=>PointAt("settings-tab-2"));Capture("settings-tab-hover");
                Step("press settings row",()=>PressButton("settings-tab-2"));Capture("settings-tab-pressed");
                Step("release settings row",ReleaseButton);WaitFrames(2,"settings selection");
                Assert("settings selects on release",()=>_settingsTab==2);Capture("settings-selected");
                Step("settings accept hover",()=>PointAt("settings-close"));Capture("settings-ok-hover");
                Step("settings accept held",()=>PressButton("settings-close"));Capture("settings-ok-pressed");
                Step("cancel held action",()=>{_uiFixturePointer=new Vector2(1,1);ReleaseButton();});
                Assert("dialog remains after release outside",()=>_shellSettingsOpen);
                Step("small settings window",()=>{ClientSize=new Vector2i(960,540);ShellResize(960,540);});WaitFrames(3,"small UI");Capture("settings-small");
                Assert("small UI controls fit",()=>_shellControls.All(c=>c.X>=0&&c.Y>=0&&c.X+c.W<=ShellUiW&&c.Y+c.H<=ShellUiH));
                Click("settings-cancel");Click("driver-pause");Click("hud-quickdrive");Capture("quickdrive-button-states");
                Step("restore pointer",()=>{_uiFixturePointer=null;_uiFixtureDown=null;_uiPressedControl=null;});
                break;
            case "horn":
                UiControl HornButton(string id)=>_shellControls.Single(c=>c.Id==id);
                void HornPointAt(string id)
                {
                    var c=HornButton(id);_uiFixturePointer=new Vector2(c.X+c.W/2,c.Y+c.H/2);_uiFixtureDown=false;
                }
                void HornPress(string id)
                {HornPointAt(id);_uiFixtureDown=true;HandleUiPointer(_uiFixturePointer!.Value,true,true);}
                void HornRelease()
                {_uiFixtureDown=false;HandleUiPointer(_uiFixturePointer!.Value,false,false);}
                Step("load Outback horns",()=>BeginShellLoad(_shellMenu!.Sessions("outback-australia").First()));
                WaitState(ShellStateKind.Driver,"horn route",4800);
                // Headless test windows do not own the OS focus; the driver
                // input path only runs while the shell reports focus.
                Step("focus window",()=>ShellFocusChanged(true));
                WaitFrames(20,"horn feed + audio");
                Assert("a horn mapping exists for the consist",()=>_audio is {HornMappingLoaded:true}&&_trainHorns.Length==_scene!.Consists.Count);
                Assert("SAR 930 and VR S use different original horns",()=>_trainHorns[0]=="horn_hs_n1_42003103"&&_trainHorns[1]=="horn_hs_n1_42003101");
                Step("zero-frame horn tap",()=>{_audio!.ClearHornEvents();HornDown(ActiveShellTrain()!);HornUp();});
                Assert("quick release uses native sustain fade",()=>!_audio!.Enabled || _audio.HornEvents.Any(e=>e.Action=="release"));
                WaitFrames(240,"zero-frame tap completes attack and natural tail");
                Assert("quick tap cleans up its voice",()=>_audio!.ActiveHornVoices==0);
                Step("clear horn events",()=>_audio!.ClearHornEvents());
                Step("hold HUD horn",()=>HornPress("hud-horn"));
                WaitFrames(4,"horn held");
                Assert("HUD press starts the original horn",()=>_hornHeldActive&&_audio!.HornEvents.Any(e=>e.Id==_trainHorns[0]&&e.Action is "down" or "down-headless" or "oneshot"));
                Capture("horn-held-sar930");
                Step("release HUD horn",HornRelease);
                WaitFrames(20,"native sustain release still playing");
                Assert("SAR930 releases its actual sustain without a substitute end",()=>!_audio!.Enabled ||
                    (_audio.IsPlaying("horn:player:loop")&&!_audio.IsPlaying("horn:player:end")&&
                     _audio.HornSpecFor(_trainHorns[0]) is {NativeQueued:true,ReleaseCrossfadeSeconds:.7f}));
                WaitFrames(180,"quick tap completes source attack and natural release");
                Assert("HUD release ends the horn and frees the voice",()=>!_hornHeldActive&&_audio!.ActiveHornVoices==0&&_audio.HornEvents.Any(e=>e.Action is "release" or "release-headless" or "oneshot"));
                Capture("horn-released-sar930");
                Step("hold SAR930 past attack",()=>HornDown(ActiveShellTrain()!));
                WaitFrames(90,"held SAR930 loop");
                Assert("long hold sustains the SAR930 loop",()=>!_audio!.Enabled || _audio.IsPlaying("horn:player:loop"));
                Step("release held SAR930",()=>HornUp());
                WaitFrames(12,"native sustain fade");
                Assert("held release fades the original sustain",()=>!_audio!.Enabled ||
                    (!_audio.IsPlaying("horn:player:end")&&_audio.IsPlaying("horn:player:loop")));
                Step("press again during release",()=>HornDown(ActiveShellTrain()!));
                Assert("retrigger starts one original queue and preserves its prior release",()=>!_audio!.Enabled ||
                    (!_audio.IsPlaying("horn:player:start")&&_audio.IsPlaying("horn:player:loop")&&
                     _audio.ActiveHornVoices>=2&&!_audio.IsPlaying("horn:player:end")));
                Step("force horn cleanup",()=>HornUp(immediate:true));
                Assert("focus cleanup stops the recovered tail immediately",()=>_audio!.ActiveHornVoices==0&&!_audio.IsPlaying("horn:player:end"));
                Step("select VR S for horn ownership",()=>SelectActiveTrain(1));WaitFrames(3,"next train");
                Assert("train switch selected VR S",()=>_consistIndex==1&&_trainHorns[1]=="horn_hs_n1_42003101");
                Step("clear horn events for the switch",()=>_audio!.ClearHornEvents());
                Step("hold VR S horn",()=>HornPress("hud-horn"));
                WaitFrames(4,"VR S horn held");
                Assert("the horn follows the active locomotive",()=>_hornHeldActive&&_audio!.HornEvents.Any(e=>e.Id==_trainHorns[1]&&e.Action is "down" or "down-headless" or "oneshot"));
                Capture("horn-held-vrs");
                Step("release VR S horn",HornRelease);
                WaitFrames(180,"VR S tap completes source attack");
                Assert("pause-safe cleanup after switch",()=>!_hornHeldActive&&_audio!.ActiveHornVoices==0);
                Step("restore horn pointer",()=>{_uiFixturePointer=null;_uiFixtureDown=null;_uiPressedControl=null;});
                break;
            case "horn-redhen":
                Step("load original Red Hen",()=>BeginShellLoad(_shellMenu!.Sessions("outback-australia").First()));
                WaitState(ShellStateKind.Driver,"Red Hen",4800);
                Step("select Red Hen",()=>
                {
                    ShellFocusChanged(true);
                    SelectActiveTrain(_sim!.Trains.FindIndex(t=>t.Name.StartsWith("SA-STA Red Hen")));
                    _driverCameraMode="Chase view";ResetDriverChase();
                });
                WaitFrames(3,"original horn lookup");
                Assert("Red Hen uses original 523:100433",()=>ActiveHornId(ActiveShellTrain()!)=="horn_hs_523_100433");
                Assert("original two-part horn releases its own loop",()=>_audio!.HornSpecFor(ActiveHornId(ActiveShellTrain()!)) is { End:null, ReleaseCrossfadeSeconds: > 0 });
                Step("Red Hen zero-frame tap",()=>{_audio!.ClearHornEvents();HornDown(ActiveShellTrain()!);HornUp();});
                Assert("press submits one native queue without simultaneous sources",()=>!_audio!.Enabled||
                    (!_audio.IsPlaying("horn:player:start")&&_audio.IsPlaying("horn:player:loop")&&
                     _audio.HornSpecFor(ActiveHornId(ActiveShellTrain()!)) is {NativeQueued:true,End:null}));
                Assert("tap releases sustain without delaying",()=>_audio!.HornEvents.Any(e=>e.Action=="release"));
                WaitFrames(180,"attack and release finish");
                Assert("Red Hen tap frees voice",()=>_audio!.ActiveHornVoices==0);
                Step("hold original Red Hen",()=>HornDown(ActiveShellTrain()!));
                WaitFrames(12,"original finite Red Hen queue");
                Assert("held horn uses its finite native queue before natural completion",()=>!_audio!.Enabled||_audio.IsPlaying("horn:player:loop"));
                Capture("redhen-original-sustain");
                Step("release Red Hen",()=>HornUp());
                Assert("release retains loop for fade",()=>!_audio!.Enabled||_audio.ActiveHornVoices==1);
                WaitFrames(50,"native 700 ms release envelope");
                Assert("released loop finishes and cleans up",()=>_audio!.ActiveHornVoices==0&&!_audio.IsPlaying("horn:player:loop"));
                Step("forced horn cleanup",()=>{HornDown(ActiveShellTrain()!);HornUp(immediate:true);});
                Assert("forced cleanup is immediate",()=>_audio!.ActiveHornVoices==0);
                break;
            case "horn-santa-fe":
                Step("load USA Santa Fe horn",()=>BeginShellLoad(_shellMenu!.Sessions("usa-city-and-country").First()));
                WaitState(ShellStateKind.Driver,"Santa Fe horn route",4800);
                Step("select yellow Santa Fe SD40-2",()=>
                {
                    ShellFocusChanged(true);
                    SelectActiveTrain(_sim!.Trains.FindIndex(t=>t.Name.StartsWith("ATSF SD40-2",StringComparison.OrdinalIgnoreCase)));
                    _driverCameraMode="Chase view";ResetDriverChase();
                });
                WaitFrames(3,"selected horn readback");
                Assert("yellow Santa Fe resolves original SD40-2 horn",()=>ActiveShellTrain()!.Name.StartsWith("ATSF SD40-2")&&ActiveHornId(ActiveShellTrain()!)=="horn_hs_523_54610");
                Step("Santa Fe immediate tap",()=>{_audio!.ClearHornEvents();HornDown(ActiveShellTrain()!);HornUp();});
                Assert("Santa Fe tap immediately releases the original queue",()=>!_audio!.Enabled||_audio.HornEvents.Any(e=>e.Action=="release"));
                Assert("Santa Fe ending is the source queue under native fade",()=>!_audio!.Enabled||
                    (_audio.IsPlaying("horn:player:loop")&&!_audio.IsPlaying("horn:player:end")&&
                     _audio.HornSpecFor(ActiveHornId(ActiveShellTrain()!)) is {NativeQueued:true,End:null,ReleaseCrossfadeSeconds:.7f}));
                WaitFrames(90,"Santa Fe tail finishes");
                Assert("Santa Fe tap cleans up",()=>_audio!.ActiveHornVoices==0);
                Step("hold Santa Fe HUD horn",()=>
                {
                    var c=_shellControls.Single(c=>c.Id=="hud-horn");
                    _uiFixturePointer=new Vector2(c.X+c.W/2,c.Y+c.H/2);_uiFixtureDown=true;
                    HandleUiPointer(_uiFixturePointer.Value,true,true);
                });
                WaitFrames(90,"Santa Fe held loop");
                Assert("Santa Fe HUD sustains correct loop",()=>_hornHeldActive&&(!_audio!.Enabled||_audio.IsPlaying("horn:player:loop")));
                Capture("santa-fe-horn-held");
                Step("release Santa Fe HUD horn",()=>{_uiFixtureDown=false;HandleUiPointer(_uiFixturePointer!.Value,false,false);});
                WaitFrames(8,"Santa Fe release crossfade");
                Assert("Santa Fe release keeps its source queue under the700ms fade",()=>!_hornHeldActive&&(!_audio!.Enabled||(!_audio.IsPlaying("horn:player:end")&&_audio.IsPlaying("horn:player:loop"))));
                Assert("Santa Fe has no substitute ending clip",()=>_audio!.HornSpecFor(ActiveHornId(ActiveShellTrain()!)) is {End:null});
                Step("Santa Fe retrigger during tail",()=>HornDown(ActiveShellTrain()!));
                Assert("Santa Fe retrigger starts fresh attack",()=>!_audio!.Enabled||
                    (_audio.ActiveHornVoices>=2&&_audio.IsPlaying("horn:player:loop")&&!_audio.IsPlaying("horn:player:start")&&!_audio.IsPlaying("horn:player:end")));
                Step("Santa Fe forced cleanup",()=>HornUp(immediate:true));
                Assert("Santa Fe forced cleanup stops voices",()=>_audio!.ActiveHornVoices==0&&!_audio.IsPlaying("horn:player:start")&&!_audio.IsPlaying("horn:player:end"));
                Step("restore Santa Fe pointer",()=>{_uiFixturePointer=null;_uiFixtureDown=null;_uiPressedControl=null;});
                break;
            case "quickdrive-ui":
                Step("load QuickDrive route",()=>BeginShellLoad(_shellMenu!.Sessions("outback-australia").First()));
                WaitState(ShellStateKind.Driver,"QuickDrive",4800);
                Click("hud-quickdrive");
                Assert("book opens QuickDrive",()=>_quickDriveOpen && !_driverMenuOpen && _shellControls.All(c=>c.Id.StartsWith("quick-")));
                Assert("five QuickDrive tabs",()=>Enumerable.Range(0,5).All(i=>_shellControls.Any(c=>c.Id=="quick-tab-"+i)));
                Assert("modal blocks keyboard without pausing simulation",()=>DriverKeyboardBlocked&&GameInputActive);
                // TOOLBAR-TT-2: the Control Type page is the exact original
                // copy with two unboxed illustrations and no selected-card state.
                Assert("Control Type page has two unboxed illustrated columns",
                    ()=>Ctl("quick-dcc") is not null && Ctl("quick-cab") is not null &&
                        Art("hud_quickdrive_dcc.png") is not null &&
                        Art("hud_quickdrive_cab.png") is not null,
                    ()=>$"dcc={Ctl("quick-dcc") is not null} "+
                        $"cab={Ctl("quick-cab") is not null} "+
                        $"dccArt={Art("hud_quickdrive_dcc.png") is not null} "+
                        $"cabArt={Art("hud_quickdrive_cab.png") is not null}");
                Assert("Control Type starts on DCC with no chosen-card state",
                    ()=>QuickDriveControlMode==0&&Ctl("quick-ok") is not null);
                Capture("quickdrive-control-type");
                // Tips window: the toggle is live orange/near-black and accept
                // is the round dark button with the white play triangle.
                Step("open the original QuickDrive tip",()=>_quickDriveTipOpen=true);
                WaitFrames(2,"tip layout");
                Assert("tip opens with the original toggle and accept",
                    ()=>QuickDriveTipOpen&&Ctl("quick-tip-toggle") is not null&&
                        Ctl("quick-tip-accept") is not null&&
                        QuickDriveTipsEnabled,
                    ()=>$"open={QuickDriveTipOpen} toggle={Ctl("quick-tip-toggle") is not null} "+
                        $"accept={Ctl("quick-tip-accept") is not null} "+
                        $"enabled={QuickDriveTipsEnabled}");
                Capture("quickdrive-tips-on");
                Click("quick-tip-toggle");WaitFrames(2,"tips off");
                Assert("tips toggle turns off",()=>!QuickDriveTipsEnabled,
                    ()=>$"enabled={QuickDriveTipsEnabled}");
                Capture("quickdrive-tips-off");
                Click("quick-tip-toggle");WaitFrames(2,"tips on again");
                Assert("tips toggle turns on again",()=>QuickDriveTipsEnabled);
                Click("quick-tip-accept");WaitFrames(2,"tips accepted");
                Assert("tips accept closes and dismisses the guide",
                    ()=>!QuickDriveTipOpen&&QuickDriveTipsDismissed,
                    ()=>$"open={QuickDriveTipOpen} dismissed={QuickDriveTipsDismissed}");
                Step("choose DCC Mode",()=>{_quickDriveTipOpen=false;});
                Click("quick-dcc");Click("quick-ok");
                Assert("accept applies the chosen control type",
                    ()=>!_quickDriveOpen&&QuickDriveControlMode==0,
                    ()=>$"open={_quickDriveOpen} mode={QuickDriveControlMode}");
                Click("hud-quickdrive");
                WaitFrames(2,"quickdrive reopened");
                Click("quick-tab-2");Assert("new train refuses unsupported membership",()=>_shellControls.Any(c=>c.Id=="quick-add"&&!c.Enabled&&c.DisabledReason is not null));
                Capture("quickdrive-new-train");Click("quick-tab-3");Capture("quickdrive-drivers");
                Assert("drivers page heading is the original Available Drivers",()=>QuickDriveDriversHeading=="Available Drivers");
                Assert("drivers page roster is alphabetical",()=>{var names=QuickDriveDriverRows.Select(r=>r.Driver.Name).ToList();return names.Count>1&&names.SequenceEqual(names.OrderBy(n=>n,StringComparer.OrdinalIgnoreCase));});
                Assert("drivers page rows carry checkbox/portrait/three-line anatomy",()=>{var rows=QuickDriveDriverRows;return rows.Count>=10&&rows.All(r=>r.H==QdDrvRowNameOnly||r.H==QdDrvRowAssigned)&&rows.All(r=>r.Driver.Portrait.StartsWith("hud_driver_")&&Art(r.Driver.Portrait) is not null);},
                    ()=>$"rows={QuickDriveDriverRows.Count} heights={string.Join(",",QuickDriveDriverRows.Select(r=>r.H).Distinct())}");
                // AVD-7f: the original list paints a portrait for every driver,
                // assigned or not; only the tick is assignment state.
                Assert("drivers page paints a portrait for every listed row",()=>DriverPageRowsDrawn>0&&DriverPagePortraitsDrawn==DriverPageRowsDrawn,
                    ()=>$"rowsDrawn={DriverPageRowsDrawn} portraitsDrawn={DriverPagePortraitsDrawn}");
                Assert("drivers list is clipped to the page well",()=>DriverListClipActive);
                Assert("drivers page has no paging or unassign controls",()=>! _shellControls.Any(c=>c.Id is "quick-driver-prev" or "quick-driver-next" or "quick-driver-clear"));
                Assert("assigned driver line uses the route consist number",()=>_sim is not null&&_sim.Trains.Count>0&&RouteConsistNumber(_sim.Trains[0])>=1);
                Click("quick-tab-4");WaitFrames(2,"commands checklist layout");
                Assert("commands page is the original Available Driver Commands checklist",
                    ()=>QuickDriveCommandsHeading=="Available Driver Commands"&&QuickDriveCommandRows.Count>=14,
                    ()=>$"heading={QuickDriveCommandsHeading} rows={QuickDriveCommandRows.Count}");
                Assert("commands checklist surfaces Couple/Decouple/Run Around",()=>{var names=QuickDriveCommandNames;return names.Contains("Couple")&&names.Contains("Decouple")&&names.Contains("Run Around");},
                    ()=>string.Join("|",QuickDriveCommandNames.Take(4)));
                Assert("commands page no longer invents driver actions",()=>!_shellControls.Any(c=>c.Id is "quick-stop" or "quick-light" or "quick-junction" or "quick-couple" or "quick-rate"));
                Assert("command labels match the decoded catalog",()=>{var p=System.Text.Json.JsonSerializer.SerializeToElement(new{});return DriverAssignment.Label("-3:10081",p)=="Couple"&&DriverAssignment.Label("-3:10082",p)=="Decouple"&&DriverAssignment.Label("-3:10083",p)=="Run Around";});
                Capture("quickdrive-commands");Click("quick-tab-1");
                Click("quick-consist-1");Assert("consist selection uses live train index",()=>_consistIndex==1&&!_quickDriveOpen&&_driverCameraMode=="Chase view");
                Click("hud-quickdrive");Click("quick-minimize");Capture("quickdrive-minimized");
                Assert("minimized controls own only title buttons",()=>_shellControls.Count==2);
                Click("quick-minimize");Click("quick-close");
                Click("hud-tools");Capture("original-driver-options");
                Assert("options menu has six actions",()=>Enumerable.Range(0,6).All(i=>_shellControls.Any(c=>c.Id=="tools-"+i)));
                string quickUnits=_shellSettings.EffectiveUnitMode;
                Click("tools-4");Assert("options units changes real state",()=>quickUnits!=_shellSettings.EffectiveUnitMode);
                Click("hud-tools");Click("tools-0");Capture("session-instructions");
                Assert("instructions modal owns controls",()=>_driverAuxWindow=="Session instructions"&&_shellControls.All(c=>c.Id.StartsWith("aux-")));
                Click("aux-close");
                // Manual action notices belong to player history. Original
                // Phone/MessageTicker warnings are a separate source consumer,
                // positively exercised by source-driver-ticker83.
                Click("hud-lights");WaitFrames(2,"headlight player message");
                Assert("MSG-02 manual headlight notice reaches player history",
                    ()=>_playerMessages.Count>0&&_playerMessages[^1].Text.Contains("Headlights"),
                    ()=>string.Join(" | ",_playerMessages.Select(m=>m.Text)));
                Capture("status-message-banner");
                Click("hud-tools");Click("tools-2");WaitFrames(2,"message window");
                Assert("MSG-01 message window is a player message surface",
                    ()=>_messageWindowVisible&&_driverAuxWindow is null&&
                        !_shellControls.Any(c=>c.Id.StartsWith("aux-"))&&
                        _playerMessages.Count>0,
                    ()=>$"visible={_messageWindowVisible} aux={_driverAuxWindow??"(null)"} "+
                        $"messages={_playerMessages.Count}");
                Assert("MSG-01 message window lists genuine player messages only",
                    ()=>_playerMessages.All(m=>!PlayerDiagnosticText(m.Text))&&
                        _shellControls.All(c=>!PlayerDiagnosticText(c.Text)),
                    ()=>string.Join(" | ",_playerMessages.Select(m=>m.Text)));
                Assert("MSG-01 diagnostics remain available in the debug log",
                    ()=>DebugLog.Snapshot().Any(e=>e.Source is "native-audio" or
                        "shell-check" or "rail-coverage" or "shell-load"),
                    ()=>$"entries={DebugLog.Snapshot().Length}");
                Assert("MSG-01 window uses the original outer rectangle",
                    ()=>{
                        var (mx,my,mw,mh)=MessageWindowBounds(ShellUiW,ShellUiH);
                        // Native442ea8 overrides the prefab width: the old
                        // screenshot fit described visible ink, not its owner.
                        return Math.Abs(mx-69*DriverDp)<.0001f&&
                            Math.Abs(my-(ShellUiH-148*DriverDp))<.0001f&&
                            Math.Abs(mw-496*DriverDp)<.0001f&&
                            Math.Abs(mh-64*DriverDp)<.0001f;
                    },
                    ()=>$"{MessageWindowBounds(ShellUiW,ShellUiH)} ui={ShellUiW}x{ShellUiH}");
                Capture("message-window");
                Click("hud-tools");Click("tools-2");WaitFrames(1,"hide message window");
                Assert("MSG-01 toolbar entry hides the message window",
                    ()=>!_messageWindowVisible);
                Click("hud-tools");Click("tools-2");WaitFrames(1,"show message window again");
                Assert("MSG-01 toolbar entry shows the message window again",
                    ()=>_messageWindowVisible);
                Click("hud-tools");Click("tools-2");
                Step("select world deck through the existing desktop U command owner",()=>
                {
                    RecordShellCheck("desktop turntable selection reaches the world producer",
                        TrySelectTurntablePresentation(),"tables="+_scene?.Turntables.Tables.Count);
                });
                // TOOLBAR-TT-2: the original turntable is an in-world top-down
                // pit, not the old modal text dialog. No aux window opens.
                Assert("turntable opens in world with no modal text dialog",
                    ()=>!_quickDriveOpen&&_driverAuxWindow is null&&
                        TurntablePresentationVisible&&
                        !_shellControls.Any(c=>c.Id.StartsWith("aux-turn"))&&
                        !_shellControls.Any(c=>c.Id=="aux-close"),
                    ()=>$"quick={_quickDriveOpen} aux={_driverAuxWindow??"(null)"} "+
                        $"visible={TurntablePresentationVisible} "+
                        $"index={_turntableIndex} "+
                        $"controls={string.Join(",",_shellControls.Select(c=>c.Id))}");
                Assert("turntable camera is top-down over the selected deck",()=>
                {
                    if(_scene is null||_turntableIndex<0||_camera is null)return false;
                    Vector3 pivot=_scene.Turntables.Tables[_turntableIndex].Record.Pivot;
                    Vector3 offset=_camera.Position-pivot;
                    return offset.Y>30f&&new Vector2(offset.X,offset.Z).Length<12f&&
                        _driverCameraMode=="Free roaming view";
                });
                Assert("turntable draws the pit ring and both arrows",
                    ()=>TurntablePresentationTriangles>100&&TurntablePresentationRing>4f);
                Capture("turntable-topdown-idle");
                Step("unlock selected turntable deck",()=>
                {
                    if(_scene is null||_turntableIndex<0)return;
                    var table=_scene.Turntables.Tables[_turntableIndex];
                    if(table.Locked)
                    {
                        var unlocked=_scene.Turntables.SetLocked(table,false);
                        RecordShellCheck("turntable deck unlocked",unlocked.Accepted,unlocked.Reason);
                    }
                });
                Step("rotate the deck clockwise",()=>
                {
                    if(_scene is null||_turntableIndex<0)return;
                    var table=_scene.Turntables.Tables[_turntableIndex];
                    var result=_scene.Turntables.MoveToAdjacentAlignment(table,true,
                        (IEnumerable<Train>?)_sim?.Trains??Enumerable.Empty<Train>());
                    RecordShellCheck("clockwise turntable command accepted",result.Accepted,result.Reason);
                });
                WaitFrames(30,"clockwise turntable motion");
                Assert("clockwise turntable paints the live green arrow",
                    ()=>TurntablePresentationTurning==1,
                    ()=>$"turning={TurntablePresentationTurning} "+
                        $"v={_scene?.Turntables.Tables[_turntableIndex].SignedVelocityDegPerSec:F2}");
                Capture("turntable-clockwise-green");
                Step("rotate the deck anticlockwise",()=>
                {
                    if(_scene is null||_turntableIndex<0)return;
                    var table=_scene.Turntables.Tables[_turntableIndex];
                    var result=_scene.Turntables.MoveToAdjacentAlignment(table,false,
                        (IEnumerable<Train>?)_sim?.Trains??Enumerable.Empty<Train>());
                    RecordShellCheck("anticlockwise turntable command accepted",result.Accepted,result.Reason);
                });
                WaitFrames(70,"anticlockwise turntable motion");
                Assert("anticlockwise turntable paints the live green arrow",
                    ()=>TurntablePresentationTurning==-1,
                    ()=>$"turning={TurntablePresentationTurning} "+
                        $"v={_scene?.Turntables.Tables[_turntableIndex].SignedVelocityDegPerSec:F2}");
                Capture("turntable-anticlockwise-green");
                Step("wait for turntable stop",null,
                    ()=>_scene is null||_turntableIndex<0||
                        !_scene.Turntables.Tables[_turntableIndex].Moving,2400);
                WaitFrames(3,"idle turntable");
                Assert("idle turntable returns both arrows to red",
                    ()=>TurntablePresentationTurning==0,
                    ()=>$"turning={TurntablePresentationTurning}");
                Click("driver-pause");Click("hud-quickdrive");Capture("quickdrive-while-paused");
                WaitFrames(30,"paused QuickDrive");Assert("QuickDrive preserves pause freeze",()=>_clock==_shellPausedSimClock);
                Step("small QuickDrive window",()=>{ClientSize=new Vector2i(960,540);ShellResize(960,540);});WaitFrames(3,"resize");
                Assert("QuickDrive fits small window",()=>_shellControls.All(c=>c.X>=0&&c.Y>=0&&c.X+c.W<=ShellUiW&&c.Y+c.H<=ShellUiH));Capture("quickdrive-small");
                Click("quick-close");Click("hud-menu");Click("hud-options");Capture("original-settings-buttons");
                Assert("settings excludes driver windows",()=>_shellSettingsOpen&&!_quickDriveOpen&&_shellControls.All(c=>c.Id.StartsWith("settings-")||c.Id.StartsWith("set-")));
                Click("settings-cancel");Click("driver-pause");
                Step("return clears windows",()=>{_quickDriveOpen=true;_driverAuxWindow="Session instructions";_messageWindowVisible=true;ReturnToMenu();});
                Assert("route exit releases all modal state",()=>!DriverUiOwnsInput&&!_quickDriveOpen&&_driverAuxWindow is null);
                // ---- AVD-1: original "Available Drivers" page on British
                // Midlands free drive (reference 19-38-17-310: Andrew/Damon/
                // Dave/David/Eric assigned to route consists 50/51/52/55/56).
                // The extracted free-drive session authors no driver setup, so
                // the reference state is reproduced through the assignment
                // path first - exactly what the original page is for.
                Step("restore the matched-aspect window",
                    ()=>{ClientSize=new Vector2i(1600,763);ShellResize(1600,763);});
                WaitFrames(3,"matched aspect for the reference capture");
                Step("load British Midlands for the drivers page",
                    ()=>BeginShellLoad(_shellMenu!.Sessions("british-midlands").First()));
                WaitState(ShellStateKind.Driver,"british drivers route",4800);
                Step("assign the reference drivers to their consists",()=>{
                    (string Driver,int Consist)[] reference={
                        ("Andrew",0),("Damon",1),("Dave",2),("David",5),("Eric",6)};
                    foreach(var (driverName,consist) in reference)
                    {
                        SelectActiveTrain(consist);
                        AssignDriver(_driverCatalog.Single(d=>d.Name==driverName));
                    }
                    SelectActiveTrain(0);
                });
                Click("hud-quickdrive");Click("quick-tab-3");WaitFrames(3,"british drivers page");
                Capture("quickdrive-drivers-british");
                Assert("british drivers page shows the five assigned consist rows",()=>{
                    var assigned=QuickDriveDriverRows.Where(r=>r.AssignedTrain is not null).ToList();
                    return assigned.Count==5&&assigned.Select(r=>r.Driver.Name)
                        .SequenceEqual(new[]{"Andrew","Damon","Dave","David","Eric"});},
                    ()=>string.Join(",",QuickDriveDriverRows.Where(r=>r.AssignedTrain is not null).Select(r=>r.Driver.Name)));
                Assert("british assigned rows carry reference train lines",()=>{
                    var rows=QuickDriveDriverRows.Where(r=>r.AssignedTrain is not null).ToList();
                    return rows.Count>0&&rows.All(r=>r.AssignedTrain!.Name.Length>0&&RouteConsistNumber(r.AssignedTrain!)>=50);},
                    ()=>string.Join(" | ",QuickDriveDriverRows.Where(r=>r.AssignedTrain is not null).Select(r=>$"Train {RouteConsistNumber(r.AssignedTrain!)} - {r.AssignedTrain!.Name}")));
                Assert("british assigned rows match the reference labels",()=>{
                    string[] expected={
                        "Train 50 - BR HST Class 43 3","Train 51 - BR Deltic blue 1",
                        "Train 52 - BR Class 37 yellow 1","Train 55 - BR Deltic green 1",
                        "Train 56 - BR Class 37 blue 2"};
                    return QuickDriveDriverRows.Where(r=>r.AssignedTrain is not null)
                        .Select(r=>$"Train {RouteConsistNumber(r.AssignedTrain!)} - {r.AssignedTrain!.Name}")
                        .SequenceEqual(expected);},
                    ()=>string.Join(" | ",QuickDriveDriverRows.Where(r=>r.AssignedTrain is not null).Select(r=>$"Train {RouteConsistNumber(r.AssignedTrain!)} - {r.AssignedTrain!.Name}")));
                Assert("british assigned row heights are one line multiple",()=>{
                    var assigned=QuickDriveDriverRows.Where(r=>r.AssignedTrain is not null).ToList();
                    return assigned.Count>0&&assigned.All(r=>r.H>=QdDrvRowAssigned&&
                        Math.Abs((r.H-QdDrvRowAssigned)%QdDrvLinePitch)<.01f);},
                    ()=>{var widths=string.Join(" | ",QuickDriveDriverRows.Where(r=>r.AssignedTrain is not null).Select(r=>$"{r.Driver.Name}:{r.H:F0}/{DriverLabelPixelWidth($"Train {RouteConsistNumber(r.AssignedTrain!)} - {r.AssignedTrain!.Name}"):F0}px"));return $"avail={DriverLabelAvailableWidth:F0}px {widths}";});
                // ---- AVD-7 P2: reference Consists page + Select-driver dialog ----
                Click("quick-tab-1");WaitFrames(3,"consists page");
                Assert("consists page is the original Current consists on the route page",
                    ()=>QuickDriveConsistsHeading=="Current consists on the route");
                Assert("consist rows carry the reference route-consist titles",()=>{
                    var rows=ConsistRows;return rows.Count==_sim!.Trains.Count&&
                        rows.All(r=>r.Title.StartsWith("Route consist "))&&
                        rows.All(r=>r.Title.EndsWith(" - "+r.Train.Name));
                },()=>string.Join(" | ",ConsistRows.Select(r=>r.Title)));
                Assert("consist rows wrap long titles like the reference",()=>{
                    var rows=ConsistRows;return rows.Any(r=>r.TitleLines>1)&&
                        rows.All(r=>r.H>=QdCsLinePitch+r.TitleLines);
                },()=>string.Join(",",ConsistRows.Select(r=>r.TitleLines+"/"+r.H.ToString("F0"))));
                Assert("consist rows carry per-row Clone/Delete/Driver actions",()=>{
                    return Enumerable.Range(0,ConsistRows.Count).All(i=>
                        _shellControls.Any(c=>c.Id=="quick-consist-"+i+"-clone")&&
                        _shellControls.Any(c=>c.Id=="quick-consist-"+i+"-delete")&&
                        _shellControls.Any(c=>c.Id=="quick-consist-"+i+"-driver"));
                });
                // AVD-7e: the reference strip carries four miniatures per row and
                // ends left of the action column; six icons used to run under
                // Delete and across the scrollbar.
                Assert("consists thumbnails are four per row and stop before the action column",()=>{
                    float actionX=_shellControls.Where(c=>c.Id.EndsWith("-clone")).Select(c=>c.X).DefaultIfEmpty(float.MaxValue).Min();
                    return ConsistThumbnailRowCounts.Count>0&&
                        ConsistThumbnailRowCounts.All(n=>n<=4)&&
                        ConsistThumbnailRects.All(r=>r.Right<=actionX+0.5f);
                },()=>{
                    float ax=_shellControls.Where(c=>c.Id.EndsWith("-clone")).Select(c=>c.X).DefaultIfEmpty(0f).Min();
                    int maxRow=ConsistThumbnailRowCounts.Count==0?0:ConsistThumbnailRowCounts.Max();
                    return $"rows={ConsistThumbnailRowCounts.Count} maxPerRow={maxRow} rects={ConsistThumbnailRects.Count} actionX={ax:F1}";
                });
                Assert("consists list is clipped to the page well",()=>ConsistListClipActive);
                Assert("consist clone/delete refuse honestly (native membership owners missing)",()=>{
                    var buttons=_shellControls.Where(c=>c.Id.EndsWith("-clone")||c.Id.EndsWith("-delete")).ToList();
                    return buttons.Count>=4&&buttons.All(c=>!c.Enabled&&c.DisabledReason is not null);
                },()=>string.Join(" | ",_shellControls.Where(c=>c.Id.EndsWith("-clone")).Take(1).Select(c=>c.DisabledReason)));
                Capture("quickdrive-consists");
                int avd7ModalTarget=4;
                Step("open Select driver on route consist 54",()=>ShellSyntheticClick("quick-consist-"+avd7ModalTarget+"-driver"));
                WaitFrames(3,"select driver dialog");
                Assert("select-driver dialog is the original dialog",()=>SelectDriverModalOpen&&SelectDriverTitle=="Select driver"&&SelectDriverBody=="Select a driver from the following list:",
                    ()=>$"open={SelectDriverModalOpen} title={SelectDriverTitle} body={SelectDriverBody}");
                Assert("select-driver rows carry the driver-row anatomy",()=>{
                    var rows=SelectDriverModalRows;return rows.Count>=10&&
                        rows.Select(r=>r.Driver.Name).SequenceEqual(rows.Select(r=>r.Driver.Name).OrderBy(n=>n,StringComparer.OrdinalIgnoreCase))&&
                        rows.All(r=>Art(r.Driver.Portrait) is not null);
                },()=>string.Join(",",SelectDriverModalNames.Take(4)));
                // AVD-7c: the roster content must actually be emitted into the UI
                // batch AND the row hit controls must not paint a generic plate
                // over it (that defect left the list blank in the original fix).
                Assert("select-driver roster is painted and rows are hit-only",()=>{
                    var rowCtrls=_shellControls.Where(c=>c.Id.StartsWith("select-driver-row-")).ToList();
                    return SelectDriverRenderedRows>=4&&SelectDriverRenderedTexts>=8&&
                        rowCtrls.Count>0&&rowCtrls.All(c=>c.HitOnly);
                },()=>{
                    int hits=0,plates=0;
                    foreach(var c in _shellControls){
                        if(!c.Id.StartsWith("select-driver-row-"))continue;
                        hits++;
                        if(!c.HitOnly)plates++;
                    }
                    return $"rows={SelectDriverRenderedRows} texts={SelectDriverRenderedTexts} controls={hits} plates={plates}";
                });
                Capture("quickdrive-select-driver");
                Step("choose Andrew in the Select-driver dialog",()=>ActivateSelectDriverRow("Andrew"));
                WaitFrames(3,"select driver assignment");
                Assert("select-driver assigns to that row's consist, not the active train",()=>{
                    var target=_sim!.Trains[avd7ModalTarget];var prior=_sim.Trains[0];
                    return target.Driver?.Name=="Andrew"&&prior.Driver is null&&!SelectDriverModalOpen;
                },()=>$"target={_sim!.Trains[avd7ModalTarget].Driver?.Name} prior50={_sim.Trains[0].Driver?.Name} open={SelectDriverModalOpen}");
                Capture("quickdrive-select-driver-assigned");
                Click("quick-close");
                break;
            case "original-review":
            case "original-review-restore":
                BuildOriginalReviewScenario(name.EndsWith("-restore",StringComparison.Ordinal));
                break;
            case "toolbar-menu":
            case "turntable-ui":
                BuildToolbarTt2Scenario(name, Step, Click, Capture, Assert,
                    WaitFrames, WaitState);
                break;
            case "material-visibility":
                Step("load native material route",()=>BeginShellLoad(_shellMenu!.Sessions("usa-city-and-country").First()));
                WaitState(ShellStateKind.Driver,"material visibility",4800);
                Assert("gloss walls are opaque despite texture mask",()=>_scene!.Materials.Where(m=>m.Name.EndsWith("m.gloss",StringComparison.OrdinalIgnoreCase)).All(m=>!m.TextureAlphaIsOpacity&&!m.AlphaCut));
                Assert("night meshes retained but hidden in daylight",()=>_scene!.Assets.Meshes.Any(m=>m.Name.Contains("nightlight",StringComparison.OrdinalIgnoreCase))&&!_scene.SceneryBatches.Any(b=>b.MeshName.StartsWith("Building_Tower_",StringComparison.Ordinal)&&b.MeshName.Contains("nightlight",StringComparison.OrdinalIgnoreCase)));
                Step("user tower camera",()=>{_driverCameraMode="Free roaming view";TeleportCamera(new Vector3(-165,45,-299),new Vector3(-43,-6,38));});
                Capture("usa-tower-restored-daylight");
                break;
            case "native-settings-camera":
                Step("load native UI scene",()=>BeginShellLoad(_shellMenu!.Sessions("usa-city-and-country").First()));
                WaitState(ShellStateKind.Driver,"native UI",4800);
                Step("select chase",()=>SelectDriverCamera("Chase view"));
                Assert("chase centers the leading vehicle",()=>
                {
                    var t=ActiveShellTrain()!;var v=t.Vehicles[t.FrontVehicleIndex];
                    var target=_network!.PositionAt(v.Pose)+Vector3.UnitY*1.8f;
                    return Vector3.Dot(Vector3.Normalize(target-_camera!.Position),_camera.Forward)>.9999f;
                });
                Capture("centered-chase");
                Step("notice under dropdown",()=>{_driverNotice="Turntable: U selects; [ / ] rotate; K locks.";_driverMenuOpen=true;});
                Capture("dropdown-no-overlap");Click("hud-options");
                Assert("settings modal owns all click targets",()=>_shellSettingsOpen && _shellControls.All(c=>c.Id.StartsWith("settings-")||c.Id.StartsWith("set-")));
                Assert("driver Options opens the frame-faithful General page",()=>_shellSettingsOpen&&_settingsTab==0&&
                    SettingsTextDrawn.Contains("Planet Auran login details")&&
                    SettingsTextDrawn.Contains("No Planet Auran login details set."));
                Assert("four original category icons loaded",()=>new[]{"general","surveyor","sound","video"}.All(n=>Art("hud_"+n+"settings.png") is not null));
                Capture("original-general-settings");
                bool originalUnits=_shellSettings.MetricUnits;
                Click("settings-tab-1");Capture("original-surveyor-settings");
                Click("settings-tab-2");Click("set-volume");
                Assert("sound volume real OpenAL consumer",()=>_audio is not null && Math.Abs(_audio.ReadMasterVolume()-.5f)<.02f);
                Assert("sound page keeps the frame's slider and 3-D check",()=>SettingsTextDrawn.Contains("Sound Volume:")&&SettingsTextDrawn.Contains("max")&&SettingsTextDrawn.Contains("Enable 3D sound effects:"));
                Capture("original-sound-settings");
                Click("settings-tab-3");
                Assert("video page is the frame's Resolution Scaling page",()=>SettingsTextDrawn.Contains("Resolution Scaling:")&&SettingsTextDrawn.Contains("Faster")&&
                    _shellControls.All(c=>c.Id is not ("set-fov" or "set-vsync" or "set-freemouse" or "set-freefly" or "set-autopause" or "set-hudscale")));
                Capture("original-video-settings");
                Click("settings-cancel");Assert("cancel restores settings and audio",()=>!_shellSettingsOpen&&_shellSettings.MetricUnits==originalUnits&&_audio!.MasterVolume==_shellSettings.SoundVolume);
                Click("pause-settings");WaitFrames(1,"settings reopened");Click("settings-tab-3");WaitFrames(2,"settings layout");
                Step("small window",()=>{ClientSize=new Vector2i(960,540);ShellResize(960,540);});WaitFrames(3,"small settings");
                Assert("small settings has no offscreen click targets",()=>_shellControls.All(c=>c.X>=0&&c.Y>=0&&c.X+c.W<=ShellUiW&&c.Y+c.H<=ShellUiH));
                Capture("settings-small-window");Click("settings-close");
                Assert("apply closes modal",()=>!_shellSettingsOpen);
                Step("restore window",()=>{ClientSize=new Vector2i(1600,900);ShellResize(1600,900);});WaitFrames(3,"restored window");
                Capture("native-pause");Click("pause-resume");
                Assert("resume keeps cursor visible",()=>CursorState==CursorState.Normal);
                break;
            case "session-motion":
            case "scene-batch83":
                BuildSceneBatch83Scenario();break;
            case "direct-cold-refusal83":
                BuildDirectColdRefusalChecks83();break;
            case "direct-controls-save83":
                BuildDirectControlsSaveChecks83();break;
            case "retention88":
                BuildRetention88Scenario();break;
            case "normal-play83":
                if(name=="normal-play83"){BuildNormalPlay83Scenario();break;}
                Step("load moving session",()=>BeginShellLoad(_shellMenu!.Sessions(_options.MapId??"usa-city-and-country").First()));
                WaitState(ShellStateKind.Driver,"moving session",4800);
                Assert("native VM present",()=>_gslHost is {Available:true});
                Step("select actual powered consist for DCC measurement",()=>
                {
                    var powered=_sim!.Trains.First(t=>!t.Consumed&&t.Vehicles.Any(v=>v.Spec.Powered));
                    SelectActiveTrain(_sim.Trains.IndexOf(powered),powered.Vehicles.First(v=>v.Spec.Powered).SourceKey);
                });
                Step("DCC starts moving",()=>SetDriverDcc(.7f));
                Step("40 seconds actual DCC driving",null,()=>_performanceWall.Elapsed.TotalSeconds>=40,20000);
                Assert("native VM remains live while moving",()=>_gslHost is {Available:true,FramesAcknowledged:>20,Stalls:0} && _gslHost.PendingWrites<3);
                Assert("DCC actually moves the selected train",()=>ActiveShellTrain() is {Speed:>0,Distance: not 0});
                Capture("moving-session");
                Step("pause moving session",()=>PauseShell("motion-check"));
                WaitFrames(120,"paused baseline");
                Capture("paused-session");
                break;
            case "ui-controls":
                BuildUiControlsScenario(Step,Click,Capture,Assert,WaitFrames,WaitState);
                break;
            // CAB-CATALOGUE: the imported original interiors, bound per leading
            // vehicle kuid, drawn in Internal View with geometry + 1600x900 capture
            // acceptance. One route per scenario because the lead locomotive -- and
            // therefore the bound interior -- differs.
            case "cab-engine":
                BuildCabEngineScenario();break;
            case "cab-engine-cold-restore":
                BuildCabEngineColdRestoreScenario();break;
            case "cab-catalogue":
            case "cab-hst":
            case "cab-sd40":
            case "cab-freight":
                BuildCabCatalogueScenario(name, Step, Click, Capture, Assert,
                    WaitFrames, WaitState);
                break;
            case "driver-ui":
                Step("load original HUD",()=>BeginShellLoad(_shellMenu!.Sessions("outback-australia").First()));
                WaitState(ShellStateKind.Driver,"HUD",4800);
                Assert("native VM present",()=>_gslHost is {Available:true});
                Capture("original-driver-hud");
                // ---- AVD-7 P4: HUD driver/consist panel logic ----
                int avd7Driven=-1,avd7Other=-1,avd7OriginalActive=-1;string avd7Mode="";Vector3 avd7Pos=default;string avd7Before="";
                Step("assign two drivers for the HUD panel",()=>{
                    var cands=_sim!.Trains.Where(t=>!t.Consumed&&t.Vehicles.Count>0).ToList();
                    if(cands.Count<2)throw new ShellPrerequisiteException("driver-ui: needs two live consists for the HUD panel checks");
                    avd7OriginalActive=_consistIndex;
                    avd7Driven=_sim.Trains.IndexOf(cands[0]);avd7Other=_sim.Trains.IndexOf(cands[1]);
                    foreach(var pair in new[]{(avd7Driven,"Andrew"),(avd7Other,"Damon")}){
                        SelectActiveTrain(pair.Item1);
                        var tr=_sim.Trains[pair.Item1];
                        AssignDriver(tr,_driverCatalog.Single(d=>d.Name==pair.Item2));
                    }
                    for(int q=0;q<_sim.Trains.Count;q++)
                    SelectActiveTrain(avd7Driven);
                });
                WaitFrames(8,"HUD driven panel");
                Assert("HUD panel shows the active train's assigned driver",()=>{
                    var t=ActiveShellTrain();return t?.Driver is { } d&&ActiveDriverPortrait()==d.Portrait;
                },()=>$"driver={ActiveShellTrain()?.Driver?.Name} portrait={ActiveDriverPortrait()??"(none)"}");
                Capture("hud-panel-driver");
                // The original21October recording positively shows queue icons.
                // The newly assigned fixture driver has an empty real queue;
                // full-ui74 separately seeds and verifies a nonempty queue.
                Assert("newly assigned empty driver queue draws no invented commands",
                    ()=>DriverStripShowsQueueChips&&ActiveShellTrain()?.Driver is {} d&&
                        d.Commands.Count==0&&DriverChipsDrawnLastFrame==0,
                    ()=>$"chips={DriverChipsDrawnLastFrame} actual={ActiveShellTrain()?.Driver?.Commands.Count}");
                Step("enter free roam before cycling",()=>SelectDriverCamera("Free roaming view"));
                WaitFrames(4,"free roam for cycling");
                Step("open HUD roster for the next assigned driver",()=>{
                    avd7Mode=_driverCameraMode;avd7Pos=_camera!.Position;
                    avd7Before=ActiveShellTrain()?.Driver?.Name??"";
                    ToggleDriverRoster();LayoutShellControls();
                });
                Step("wait for the source roster transition",done:()=>
                    _driverRosterVisibleRows>=2&&_driverRosterMotion is {} motion&&
                    motion.Position==_driverRosterOpenTarget,max:900);
                Step("select the next assigned driver from the HUD roster",()=>{
                    var row=_shellControls.First(c=>c.Id.StartsWith("driver-roster-select-")&&
                        c.Id!="driver-roster-select-"+_consistIndex);
                    ShellSyntheticClick(row.Id);
                });
                WaitFrames(4,"HUD cycling");
                Assert("HUD roster selects driver-bearing trains without forcing a view",()=>{
                    return _driverCameraMode==avd7Mode&&(_camera!.Position-avd7Pos).Length<.01f&&
                        ActiveShellTrain()?.Driver is not null&&ActiveShellTrain()!.Driver!.Name!=avd7Before;
                },()=>$"mode={avd7Mode}->{_driverCameraMode} posDelta={(_camera!.Position-avd7Pos).Length:F3} driver={avd7Before}->{ActiveShellTrain()?.Driver?.Name??"(none)"}");
                Capture("hud-panel-cycled");
                Step("make a driverless consist for the panel",()=>{
                    SelectActiveTrain(avd7Other);
                    if(ActiveShellTrain()?.Driver is not null)UnassignDriver();
                });
                WaitFrames(6,"HUD driverless panel");
                Assert("HUD panel shows original unknown silhouette for a driverless train",()=>ActiveShellTrain()?.Driver is null&&ActiveDriverPortrait()=="hud_ai_null_driver.png",
                    ()=>$"driver={ActiveShellTrain()?.Driver?.Name??"(none)"} portrait={ActiveDriverPortrait()??"(none)"}");
                Capture("hud-panel-driverless");
                Step("restore the driven consist",()=>{
                    var tr=_sim!.Trains[avd7Other];
                    if(tr.Driver is null)AssignDriver(tr,_driverCatalog.Single(d=>d.Name=="Damon"));
                    // AVD-7b: restore the train that was active when the scenario
                    // entered, not just the first driven consist - the telemetry
                    // assertions below must see the same authored route context
                    // (speedboards/signals ahead) on every run.
                    SelectActiveTrain(avd7OriginalActive>=0?avd7OriginalActive:avd7Driven);
                });
                WaitFrames(4,"panel restored");
                // R10-HUD-1: HUD visibility per mode, the two-box telemetry block,
                // the debug-only notice gate and 1600x900 before/after captures.
                QueueR10HudAcceptance(Step,Capture,Assert);
                Step("DCC forward command",()=>SetDriverDcc(.2f));
                WaitFrames(100,"DCC readback");
                Assert("DCC reaches selected train and VM",()=>ActiveShellTrain()!.VmDccThrottle==.2f && _gslHost!.Controls.Any(c=>c.Index==_consistIndex&&c.Dcc==.2f));
                Assert("DCC moves train",()=>ActiveShellTrain()!.Speed>0);
                Click("hud-stop");
                Step("wait stopped",null,()=>ActiveShellTrain()!.Speed<.01f,1200);
                int originalDirection=0;
                Step("DCC reverse through neutral",()=>{originalDirection=ActiveShellTrain()!.Direction;SetDriverDcc(-.2f);});
                WaitFrames(100,"reverse readback");
                Assert("signed DCC changes demand without changing conceptual facing",()=>ActiveShellTrain()!.Direction==originalDirection&&ActiveShellTrain()!.VmDccThrottle==-.2f);
                Click("hud-stop");
                Step("wait stopped before reverse button",null,()=>ActiveShellTrain()!.Speed<.01f,1200);
                Step("remember direction",()=>originalDirection=ActiveShellTrain()!.Direction);
                Click("hud-reverse");
                Assert("facing button retains signed dial history through neutral",()=>ActiveShellTrain()!.Direction==-originalDirection && _driverLastDccSign==-1 && _driverDcc==0);
                Step("forward after reverse button",()=>SetDriverDcc(.2f));
                Assert("DCC retains button direction",()=>ActiveShellTrain()!.Direction==-originalDirection && ActiveShellTrain()!.VmDccThrottle==.2f);
                WaitFrames(100,"latest reversal command acknowledgement");
                Assert("delayed VM replies preserve latest reversal command",()=>ActiveShellTrain()!.Direction==-originalDirection && ActiveShellTrain()!.VmDccThrottle==.2f && _gslHost!.Controls.Any(c=>c.Index==_consistIndex&&c.Dcc==.2f));
                Click("hud-stop");
                Click("hud-lights");WaitFrames(90,"headlight readback");
                Assert("headlight state consumed",()=>ActiveShellTrain()!.Headlight);
                Click("hud-camera");Capture("original-camera-menu");
                Click("hud-view-3");Assert("free camera consumer",()=>_driverCameraMode=="Free roaming view");
                Click("hud-menu");Capture("original-main-menu-dropdown");
                Click("hud-find");Assert("real object browser",()=>_driverFindOpen&&_shellControls.Count>0);
                Capture("find-objects");Click("hud-find-close");
                Step("captured mouse before pause",()=>CursorState=CursorState.Grabbed);
                Click("driver-pause");
                Assert("pause releases captured cursor",()=>CursorState==CursorState.Normal&&!GameInputActive);
                Capture("pause-visible-cursor");
                Click("pause-resume");Assert("HUD cursor remains visible",()=>CursorState==CursorState.Normal);
                Capture("final-driver-hud");
                break;
            case "junction-ui":
                int jVertex = -1, jIncoming = -1, jBranch = -1, jEdge = -1;
                int jDirection = 0;
                int jDriveFrames = 0;
                float jSpeed = 0f;
                int jPublications = -1, jRefusals = -1;
                Step("load junction route", () => BeginShellLoad(
                    _shellMenu!.Sessions(_options.MapId ?? "british-midlands")
                        .First()));
                WaitState(ShellStateKind.Driver, "junction UI", 4800);
                WaitFrames(30, "native pose settled");
                Assert("junction overlay consumer present",
                    () => _junctionOverlay is not null);
                Step("place the train before the next junction", () =>
                {
                    // Integrator (record72): a hidden scenario can lose focus to
                    // the console and the auto-pause froze the drive-through
                    // frame budget. The overlay checks do not test auto-pause, so
                    // keep the scenario deterministic (same as train-ownership).
                    _shellSettings.AutoPauseOnFocusLoss = false;
                    Train? train = ActiveShellTrain();
                    if (train is null || _network is null) return;
                    Dictionary<int, int> arrivals =
                        JunctionOverlay.ArrivalEdges(_network, train);
                    float best = float.MaxValue;
                    foreach (KeyValuePair<int, int> pair in arrivals)
                    {
                        float d = (_network.Vertex(pair.Key) -
                            _network.PositionAt(train.FrontPose)).Length;
                        if (d < best)
                        {
                            best = d;
                            jVertex = pair.Key;
                            jIncoming = pair.Value;
                        }
                    }
                    if (jVertex < 0)
                    {
                        // No switch on the current route (end of line or a
                        // consumed train): fall back to the nearest switch and
                        // its canonical approach.
                        Vector3 front = _network.PositionAt(train.FrontPose);
                        for (int v = 0; v < _network.VertexCount; v++)
                        {
                            if (!_network.IsSwitch(v))
                                continue;
                            float d = (_network.Vertex(v) - front).Length;
                            if (d < best)
                            {
                                best = d;
                                jVertex = v;
                            }
                        }
                        if (jVertex >= 0)
                            jIncoming = JunctionOverlay.CanonicalIncoming(
                                _network, jVertex);
                    }
                    Console.WriteLine($"junction-ui: v{jVertex} incoming " +
                        $"{jIncoming} arrivals {arrivals.Count} " +
                        $"name {_junctionOverlay?.NameAt(jVertex) ?? "(none)"} " +
                        $"front {train.FrontPose.Edge} distance " +
                        $"{(_network.Vertex(jVertex)-_network.PositionAt(train.FrontPose)).Length:0.0} m");
                    if (jVertex < 0 || jIncoming < 0) return;
                    // The installed native world owns the train's pose: an
                    // application-level PlaceApproach teleport is overwritten by
                    // the readback on the next frame and only the direction flip
                    // survives, which made the fixture drive away from the
                    // clicked junction. Keep the native pose/direction and frame
                    // the junction for the overlay capture instead.
                    _driverCameraMode = "Free roaming view";
                    TeleportCamera(_network.Vertex(jVertex) +
                        Vector3.UnitY, new Vector3(-24f, 16f, -24f));
                });
                WaitFrames(6, "overlay build");
                Assert("arrows drawn for the next real junction",
                    () => jVertex >= 0 && _junctionOverlay!.Arrows.Any(a =>
                        a.Vertex == jVertex));
                Assert("arrow branches match the network branch list",
                    () => jVertex >= 0 && _junctionOverlay!.Arrows.Where(a =>
                            a.Vertex == jVertex)
                        .All(a => _network!.Branches(a.Vertex, a.Incoming)
                            .Contains(a.Edge)));
                Capture("junction-overlays");
                Step("record state before overlay click", () =>
                {
                    jDirection = ActiveShellTrain()!.Direction;
                    jSpeed = ActiveShellTrain()!.Speed;
                });
                Step("click an overlay branch", () =>
                {
                    if (jVertex < 0 || _network is null || _sim is null) return;
                    Train active = ActiveShellTrain()!;
                    List<JunctionOverlay.Arrow> red = _junctionOverlay!.Arrows
                        .Where(a => a.Vertex == jVertex && !a.Selected)
                        .OrderBy(a => _sim.Trains
                            .Where(t => !ReferenceEquals(t, active))
                            .Any(t => t.OccupiesEdge(a.Edge)) ? 1 : 0)
                        .ToList();
                    // AVD-2: the branch arrows are upright camera-facing
                    // billboards. The red arrow of the pair points back along its
                    // branch and the two quads can still touch at the shared
                    // frog base, so tap where the clicked red arrow is
                    // unambiguously on top: walk its projected centreline from
                    // the head back and take the first pixel whose real hit test
                    // resolves to that same branch.
                    JunctionOverlay.Arrow? arrow = null;
                    Vector2 clickPoint = default;
                    float scale = MathF.Max(.1f, _ui!.Scale);
                    foreach (JunctionOverlay.Arrow candidate in red)
                    {
                        for (int i = candidate.ScreenCenters.Length - 1;
                             i >= 0; i--)
                        {
                            Vector2 p = candidate.ScreenCenters[i];
                            if (UiControlAt(p / scale) is not null)
                                continue;
                            if (_junctionOverlay.TryHit(p,
                                    out JunctionOverlay.Arrow? resolved) &&
                                resolved.Vertex == jVertex &&
                                resolved.Incoming == candidate.Incoming &&
                                resolved.BranchIndex == candidate.BranchIndex &&
                                resolved.Edge == candidate.Edge)
                            {
                                arrow = candidate;
                                clickPoint = p;
                                break;
                            }
                        }
                        if (arrow is not null)
                            break;
                    }
                    if (arrow is null)
                    {
                        Console.WriteLine("junction-ui: no unselected arrow " +
                            "resolves its own hit lane; no click issued");
                        return;
                    }
                    jIncoming = arrow.Incoming;
                    jPublications = _nativeSession?.Junctions?.BranchPublications ?? -1;
                    jRefusals = _nativeSession?.Junctions?.Refusals ?? -1;
                    jBranch = arrow.BranchIndex;
                    jEdge = arrow.Edge;
                    _uiFixturePointer = clickPoint / scale;
                    _uiFixtureDown = true;
                    HandleUiPointer(_uiFixturePointer.Value, true, true);
                    _uiFixtureDown = false;
                    HandleUiPointer(_uiFixturePointer.Value, false, false);
                    _uiFixturePointer = null;
                });
                Assert("click sets the clicked branch through the shared consumer",
                    () => jIncoming < 0 ||
                          _network!.GetSwitchDirection(jVertex, jIncoming) ==
                          jBranch,
                    () => $"v{jVertex} in{jIncoming} clicked branch {jBranch} " +
                          $"edge {jEdge}; readback " +
                          $"{(_network is null ? "no network" : _network.GetSwitchDirection(jVertex, jIncoming).ToString())}");
                Assert("click does not change train direction or speed",
                    () => jIncoming < 0 ||
                          (ActiveShellTrain()!.Direction == jDirection &&
                           ActiveShellTrain()!.Speed == jSpeed));
                Assert("overlay click publishes an authored branch without refusal",
                    () => jIncoming >= 0 && jPublications >= 0 &&
                        _nativeSession?.Junctions is { } owner &&
                        owner.BranchPublications > jPublications && owner.Refusals == jRefusals,
                    () => $"publications {jPublications}->{_nativeSession?.Junctions?.BranchPublications}, refusals {jRefusals}->{_nativeSession?.Junctions?.Refusals}; " +
                        string.Join("; ", _nativeSession?.Junctions?.RefusalReasons.TakeLast(1) ?? Enumerable.Empty<string>()));
                Assert("real switch reason surfaced to the HUD",
                    () => jIncoming < 0 || _driverNotice.Length > 0);
                // AVD-2: upright billboard geometry, multi-junction selection,
                // one label per junction and the reference-matched comparison
                // capture (see QueueJunctionOverlayAcceptance).
                QueueJunctionOverlayAcceptance(() => jVertex, Step, Assert,
                    Capture);
                Capture("junction-switched");
                Step("isolate the active train for the passage check", () =>
                {
                    if (_sim is null) return;
                    Train active = ActiveShellTrain()!;
                    foreach (Train other in _sim.Trains)
                        if (!ReferenceEquals(other, active))
                            other.Consumed = true;
                });
                Step("drive through the clicked branch", () =>
                {
                    if (jEdge < 0) return;
                    // build-59 installs the native world, whose readback owns
                    // speed/pose; the legacy _shellInjectThrottle bool no longer
                    // moves the fitted mover. Drive through the real manual DCC
                    // command path (the same path the HUD dial uses) so the
                    // native manager receives an actual demand.
                    _shellInjectThrottle = false;
                    SetDriverDcc(0.5f);
                    Train driven = ActiveShellTrain()!;
                    Console.WriteLine($"junction-ui: drive branch {jBranch} edge {jEdge}; " +
                        $"owner {driven.ControlOwner}, dcc {driven.VmDccThrottle:0.00}, " +
                        $"speed {driven.Speed:0.000}, front edge {driven.FrontPose.Edge}, " +
                        $"junction distance {(_network!.Vertex(jVertex)-_network.PositionAt(driven.FrontPose)).Length:0.0} m");
                }, () =>
                {
                    if (jEdge < 0) return true;
                    Train driven = ActiveShellTrain()!;
                    if (jDriveFrames++ % 300 == 0)
                        Console.WriteLine($"junction-ui: drive {jDriveFrames}f front " +
                            $"{driven.FrontPose.Edge} edge {driven.FrontPose.Edge == jEdge} " +
                            $"speed {driven.Speed:0.000} distance {driven.Distance:0.0} " +
                            $"dcc {driven.VmDccThrottle:0.00} brake {driven.Brake} " +
                            $"trainBrake {driven.Physics.TrainBrake} owner {driven.ControlOwner}");
                    return driven.FrontPose.Edge == jEdge;
                }, 3000);
                Assert("train takes the displayed branch",
                    () => jEdge < 0 ||
                          ActiveShellTrain()!.FrontPose.Edge == jEdge);
                Capture("junction-passage");
                Step("restore the other consists", () =>
                {
                    SetDriverDcc(0f);
                    if (_sim is null) return;
                    foreach (Train other in _sim.Trains)
                        other.Consumed = false;
                });
                Step("hide overlays from Driver options", () =>
                {
                    _shellInjectThrottle = false;
                    _driverCameraMode = "Chase view";
                });
                Click("hud-tools");
                WaitFrames(2, "junction toolbar layout");
                Step("hide overlays through the labelled toolbar entry", () =>
                    RecordShellCheck("junction overlay entry activated",
                        ActivateToolbarEntry("Hide junction overlays"), null));
                Assert("Driver options hides junction overlays",
                    () => !_junctionOverlayVisible);
                Capture("junction-hidden");
                Click("hud-tools");
                WaitFrames(2, "junction toolbar layout 2");
                Step("show overlays through the labelled toolbar entry", () =>
                    RecordShellCheck("junction overlay entry activated again",
                        ActivateToolbarEntry("Show junction overlays"), null));
                Assert("Driver options restores junction overlays",
                    () => _junctionOverlayVisible);
                Capture("junction-shown");
                break;
            case "signal-closeup":
                // WORLD-FIX-1: frames the HUD's next signal head at ~6 m so
                // the 3-aspect housing, its single lit aspect and the HUD aspect
                // word are measurable (reference signals were UNVERIFIED in
                // build-63, which had no close-up capture).
                BuildSignalCloseupScenario(Step, Capture, Assert, WaitFrames,
                    WaitState);
                break;
            case "driver-soak":
                Step("load soak route", () => BeginShellLoad(_shellMenu!.Sessions(_options.MapId ?? "outback-australia").First()));
                WaitState(ShellStateKind.Driver,"soak",4800);
                Assert("soak native VM available",()=>_gslHost is { Available:true });
                Step("drive soak",()=>_shellInjectThrottle=true);
                Step("95 seconds real gameplay",null,()=>_performanceWall.Elapsed.TotalSeconds >= 95,20000);
                Capture("driver-after-95s");
                Step("pause soak",()=>{CursorState=CursorState.Grabbed;PauseShell("soak");});
                Assert("pause cursor visible",()=>CursorState == CursorState.Normal);
                Capture("pause-cursor");
                break;
            case "native-control":
            {
                Step("load native control session",()=>BeginShellLoad(_shellMenu!.Sessions("outback-australia").First()));
                WaitState(ShellStateKind.Driver,"native controls",4800);
                Step("keep native control fixture running",()=>_shellSettings.AutoPauseOnFocusLoss=false);
                Assert("native control VM available",()=>_gslHost is {Available:true});
                double waitStart=0;
                void WaitControl(string label,Func<bool> ready)
                {
                    Step(label,()=>waitStart=_shellWall.Elapsed.TotalSeconds,
                        ()=>ready() || _shellWall.Elapsed.TotalSeconds-waitStart>20,200000);
                    Assert(label+" acknowledged",ready);
                }
                WaitControl("source train feed",()=>_gslHost is {FramesAcknowledged:>3,Stalls:0});
                Step("source SetAutopilotMode SCRIPT",()=>_gslHost!.SendControl(_consistIndex,dcc:0,autopilotMode:4));
                WaitControl("script mode selects real unbounded controller",()=>ActiveShellTrain() is
                    {NativeAutopilotMode:4,UsesNativeBoundedDcc:false,ControlOwner:TrainControlOwner.Script});
                WaitControl("unbounded callback reaches pneumatic controls",()=>ActiveShellTrain()!.Physics.DccAutomaticBrake==TrainBrakeLevel.Full);
                Step("source SetAutopilotMode AUTOPILOT",()=>_gslHost!.SendControl(_consistIndex,dcc:.6f,autopilotMode:2));
                WaitControl("autopilot mode retains control ownership",()=>ActiveShellTrain() is
                    {NativeAutopilotMode:2,UsesNativeBoundedDcc:false,ControlOwner:TrainControlOwner.Autopilot});
                WaitControl("automatic brake releases for sufficient target",()=>ActiveShellTrain()!.Physics.DccAutomaticBrake==TrainBrakeLevel.Release);
                Step("source SetAutopilotMode AUTOMANUAL",()=>_gslHost!.SendControl(_consistIndex,autopilotMode:3));
                WaitControl("constructor-zero automatic flag permits bounded automanual",()=>ActiveShellTrain() is
                    {NativeAutopilotMode:3,UsesNativeBoundedDcc:true,ControlOwner:TrainControlOwner.Manual});
                Step("save actual source script mode",()=>_gslHost!.SendControl(_consistIndex,dcc:0,autopilotMode:4));
                WaitControl("script mode ready for save",()=>ActiveShellTrain()!.NativeAutopilotMode==4 &&
                    ActiveShellTrain()!.Physics.DccAutomaticBrake==TrainBrakeLevel.Full);
                Step("pause native script mode",()=>PauseShell("native-control-save"));
                Step("save native script mode",()=>SaveShellSession());
                Assert("native mode snapshot saved",()=>_shellMessage=="Session saved.");
                Step("restore native script mode",LoadShellSession);
                Assert("window save restores mode and pending brake",()=>_shellMessage.StartsWith("Session restored.") &&
                    ActiveShellTrain()!.NativeAutopilotMode==4 && ActiveShellTrain()!.Physics.DccAutomaticBrake==TrainBrakeLevel.Full);
                Step("resume native script mode",()=>ResumeShell("native-control"));
                Step("manual HUD stop releases native script mode",()=>SetDriverDcc(0));
                WaitControl("manual mode 1 restored through real VM",()=>ActiveShellTrain() is
                    {NativeAutopilotMode:1,UsesNativeBoundedDcc:true,ControlOwner:TrainControlOwner.Manual} &&
                    _gslHost!.Controls.Any(c=>c.Index==_consistIndex && c.AutopilotMode==1));
                Capture("native-control-restored");
                break;
            }
            case "train-ownership":
            {
                Step("load ownership session",()=>BeginShellLoad(
                    _shellMenu!.Sessions("outback-australia").First()));
                WaitState(ShellStateKind.Driver,"ownership session",4800);
                Step("keep the ownership fixture running",()=>
                {
                    _shellSettings.AutoPauseOnFocusLoss=false;
                    if(_shellState==ShellStateKind.Paused)ResumeShell("t01");
                });
                Assert("ownership: native VM present",()=>_gslHost is {Available:true});
                double feedWaitStart=0,scriptWaitStart=0,apWaitStart=0;
                Step("wait for the native train feed",
                    ()=>feedWaitStart=_shellWall.Elapsed.TotalSeconds,
                    ()=>_gslHost is {Available:true,FramesAcknowledged:>3}||
                        _shellWall.Elapsed.TotalSeconds-feedWaitStart>20,200000);
                Step("report vm feed state",()=>Console.WriteLine(
                    $"T01-vmfeed: sent {_gslHost?.FramesSent} ack " +
                    $"{_gslHost?.FramesAcknowledged} replies {_gslHost?.Replies} " +
                    $"stalls {_gslHost?.Stalls} status '{_gslHost?.Status}'"));
                Assert("native train feed acknowledged",()=>
                    _gslHost is {FramesAcknowledged:>3,Stalls:0});
                Step("script issues SetDCCThrottle",()=>
                    _gslHost!.SendControl(_consistIndex,dcc:0.6f));
                Step("wait script control readback",
                    ()=>scriptWaitStart=_shellWall.Elapsed.TotalSeconds,
                    ()=>ActiveShellTrain()!.ControlOwner==TrainControlOwner.Script||
                        _shellWall.Elapsed.TotalSeconds-scriptWaitStart>15,200000);
                Assert("script DCC claims ownership",()=>
                    ActiveShellTrain()!.ControlOwner==TrainControlOwner.Script&&
                    ActiveShellTrain()!.VmDccThrottle==0.6f);
                Assert("HUD dial reads back the applied script DCC",()=>
                    MathF.Abs(_driverDcc-0.6f)<1e-3f);
                Step("manual DCC while script owns",()=>SetDriverDcc(0.3f));
                Assert("manual DCC refused under script owner",()=>
                    ActiveShellTrain()!.VmDccThrottle==0.6f&&
                    _driverNotice.Contains("script control",StringComparison.OrdinalIgnoreCase));
                Capture("T01_ownership_script_refused");
                Click("hud-stop");
                WaitFrames(3,"stop takeover");
                Assert("stop takes manual control from the script",()=>
                    ActiveShellTrain()!.ControlOwner==TrainControlOwner.Manual&&
                    ActiveShellTrain()!.VmDccThrottle==0f);
                // The VM's own SetAutopilotTarget resolve is proven by
                // --vm-tests on the British route; here the resolved frame
                // control is injected so the live HUD refusal/readback path is
                // exercised without depending on cross-graph target identity.
                Step("inject resolved autopilot frame control",()=>
                {
                    Train t=ActiveShellTrain()!;
                    TrackPose beyond=_network!.Advance(t.FrontPose,150f);
                    float len=_network.Edge(beyond.Edge).Length;
                    t.ApplyVmControl(new GslTrainControl
                    {
                        Index=_consistIndex,
                        Target=new GslTrainTarget
                        {
                            Edge=beyond.Edge,
                            T=len>1e-3f?beyond.S/len:0.5f,
                            Ok=true,
                            Label="t01",
                        },
                    },_network);
                });
                Step("wait autopilot readback",
                    ()=>apWaitStart=_shellWall.Elapsed.TotalSeconds,
                    ()=>ActiveShellTrain()!.ControlOwner==TrainControlOwner.Autopilot||
                        _shellWall.Elapsed.TotalSeconds-apWaitStart>15,200000);
                Step("report autopilot state",()=>
                {
                    Train t=ActiveShellTrain()!;
                    GslTrainControl? c=_gslHost?.Controls.FirstOrDefault(
                        x=>x.Index==_consistIndex);
                    Console.WriteLine($"T01-ap: owner {t.ControlOwner} " +
                        $"reason '{t.ControlOwnerReason}' vmDcc {t.VmDccThrottle} " +
                        $"target {(t.VmAutopilotTarget is null?"null":"set")} " +
                        $"stop {t.VmAutopilotStop} frameTarget " +
                        $"{(c?.Target is null?"null":$"ok={c.Target.Ok} err='{c.Target.Error}'")} " +
                        $"frameStop {c?.StopTrain} frameDcc {c?.Dcc}");
                });
                Assert("autopilot target claims ownership",()=>
                    ActiveShellTrain()!.ControlOwner==TrainControlOwner.Autopilot);
                Step("manual DCC while autopilot owns",()=>SetDriverDcc(0.3f));
                Assert("manual DCC refused under autopilot owner",()=>
                    (ActiveShellTrain()!.VmDccThrottle is null or 0f)&&
                    _driverNotice.Contains("autopilot",StringComparison.OrdinalIgnoreCase));
                Capture("T01_ownership_autopilot_refused");
                Step("stop releases autopilot",()=>SetDriverDcc(0f));
                WaitFrames(3,"autopilot release");
                Assert("stop restores manual ownership",()=>
                    ActiveShellTrain()!.ControlOwner==TrainControlOwner.Manual&&
                    ActiveShellTrain()!.VmAutopilotTarget is null);
                Step("pause for owner save",()=>PauseShell("t01-save"));
                Step("save owner state",()=>SaveShellSession());
                Assert("owner state saved",()=>_shellMessage=="Session saved.");
                Step("restore owner state",LoadShellSession);
                Assert("fresh restore keeps the manual owner",()=>
                    _shellMessage.StartsWith("Session restored.")&&
                    ActiveShellTrain()!.ControlOwner==TrainControlOwner.Manual);
                Step("resume ownership session",()=>ResumeShell("t01"));
                WaitFrames(5,"resumed");
                Capture("T01_ownership_restored");
                break;
            }
            case "menu-restore":
                foreach(var route in _shellMenu!.Routes)
                {
                    string id=route.Id;
                    Click("main-routes"); WaitState(ShellStateKind.Routes,"menu restore routes "+id);
                    Click("browser-open-route-"+id);
                    WaitState(ShellStateKind.Sessions,"menu restore sessions "+id);
                    Capture(id+"-sessions");
                    Step("load "+id,()=>BeginShellLoad(_shellMenu.Sessions(id).First()));
                    WaitState(ShellStateKind.Driver,id,4800);
                    Step("pause "+id,()=>PauseShell("fresh-restore"));
                    bool hasSave=false, seeded=false;
                    // Shared-state acceptance uses menu-live's documented save.
                    // An isolated state dir has no predecessor, so write the
                    // same documented paused save in-process and restore it
                    // through the unchanged LoadShellSession path. If even that
                    // seed cannot commit, name the missing prerequisite and
                    // let the scenario report exit 3 instead of dereferencing
                    // the absent save.
                    Step("require documented "+id+" save",()=>
                    {
                        hasSave=File.Exists(ShellSavePath);
                        if(hasSave)
                        {
                            Console.WriteLine("menu-restore: using the preceding menu-live save for "+id);
                            return;
                        }
                        SaveShellSession();
                        seeded=_shellMessage=="Session saved.";
                        if(!seeded)
                            throw new ShellPrerequisiteException(
                                "menu-restore "+id+": no preceding menu-live save and "+
                                "the documented seed save failed ("+_shellMessage+"); "+
                                "run menu-live in shared mode or provide "+
                                ShellSavePath);
                        Console.WriteLine("menu-restore: no preceding save for "+id+
                            "; seeded the documented paused save in-process (isolated mode)");
                    });
                    Step("restore "+id,LoadShellSession);
                    Assert(id+" fresh process restore",
                        ()=>_shellMessage.StartsWith("Session restored.",
                            StringComparison.Ordinal)&&File.Exists(ShellSavePath));
                    Assert(id+" exact saved engine state",()=>
                    {
                        var saved=SnapshotStore.Load(ShellSavePath,out _);
                        var sim=_sim;
                        if(saved is null||sim is null)return false;
                        return _clock==saved.SimClock&&saved.Trains.All(t=>
                        {
                            var live=sim.Trains.FirstOrDefault(
                                x=>x.ConsistIndex==t.ConsistIndex);
                            return live is not null&&live.Speed==t.Speed&&
                                live.Direction==t.Direction&&live.Distance==t.Distance&&
                                live.Consumed==t.Consumed;
                        });
                    },
                    ()=>
                    {
                        var saved=SnapshotStore.Load(ShellSavePath,out string error);
                        if(saved is null)
                            return "missing prerequisite: unreadable save at "+
                                ShellSavePath+" ("+error+"); "+_shellMessage;
                        var sim=_sim;
                        if(sim is null)return "no live simulation after restore; "+_shellMessage;
                        return $"clock {_clock:F6}/{saved.SimClock:F6}; "+
                            $"trains {sim.Trains.Count}/{saved.Trains.Count}; "+
                            $"message '{_shellMessage}'";
                    });
                    Capture(id+"-fresh-restored");
                    foreach(string fault in new[]{"truncated","wrong-map","revision","vehicle","vm-pc"})
                    Step("reject "+fault+" save atomically",()=>
                    {
                        string original=File.ReadAllText(ShellSavePath);
                        var oldSim=_sim;double oldClock=_clock;
                        string before=_gslHost?.SaveStatics()??"";
                        try
                        {
                            var broken=SnapshotStore.Load(ShellSavePath,out string loadError);
                            if(broken is null)
                                throw new ShellPrerequisiteException(
                                    "menu-restore "+id+": seed save became unreadable ("+
                                    loadError+")");
                            if(fault=="wrong-map")broken.Identity.MapId="invalid-map";
                            if(fault=="revision")broken.Identity.RouteRevision++;
                            if(fault=="vehicle")broken.Trains[0].Vehicles[0].Name="invalid-vehicle";
                            if(fault=="vm-pc")
                            {
                                if(broken.VmStatics is null)
                                    throw new InvalidOperationException(
                                        "the documented save carries no VM statics");
                                var vm=System.Text.Json.Nodes.JsonNode.Parse(broken.VmStatics)!;
                                var frame=vm["nodes"]!.AsArray().FirstOrDefault(n=>n!["type"]!.GetValue<string>()=="Frame");
                                if(frame is not null)frame["fields"]!["pc"]=-1;
                                else vm["clock"]=-1;
                                broken.VmStatics=vm.ToJsonString();
                            }
                            File.WriteAllText(ShellSavePath,fault=="truncated"?"{truncated":JsonSerializer.Serialize(broken,SessionSnapshotDoc.Json));LoadShellSession();
                            bool refused=_shellMessage.StartsWith("Load refused:");
                            RecordShellCheck(id+" "+fault+" save rejected atomically",refused&&ReferenceEquals(oldSim,_sim)&&oldClock==_clock&&before==(_gslHost?.SaveStatics()??""),_shellMessage);
                        }
                        finally {File.WriteAllText(ShellSavePath,original);}
                    });
                    Step("resume",()=>ResumeShell("test"));WaitFrames(15,"resume");
                    Step("return",ReturnToMenu);
                }
                break;
            case "menu-live":
                Step("park the live-menu pointer",()=>{_uiFixturePointer=new Vector2(1,1);_uiFixtureDown=null;});
                Capture("main-menu");
                Assert("menu-live main menu shows the port version/build line",
                    ()=>BrowserVersionDrawn==GameBuild.MenuVersionLine &&
                        GameBuild.MenuVersionLine=="TrainsLabZ 1.0 (build "+GameBuild.BuildNumber+")" &&
                        BrowserVersionRight>ShellUiW*.93f && BrowserVersionTop>ShellUiH*.95f,
                    ()=>$"line='{BrowserVersionDrawn}'");
                Assert("menu-live tiles keep all four available pages live and only Tutorials dimmed",
                    ()=>BrowserTileDraws.Count==5 &&
                        BrowserTileDraws.Count(t=>t.Enabled)==4 &&
                        BrowserTileDraws.Count(t=>!t.Enabled)==1 &&
                        BrowserTileDraws.Where(t=>!t.Enabled).All(t=>t.Luma<.7f),
                    ()=>string.Join(", ",BrowserTileDraws.Select(t=>$"{t.Id}:{(t.Enabled?"on":"dim")}")));
                Click("main-routes"); WaitState(ShellStateKind.Routes,"browser");
                Capture("three-routes");
                Assert("version line is confined to the main menu",()=>BrowserVersionDrawn is null);
                Assert("All registered routes appear",()=>_shellMenu!.Routes.Count==AssetLoader.ListMaps(_options.AssetsDir).Count);
                Step("menu back",()=>SetShellState(ShellStateKind.MainMenu,"test"));
                foreach(var route in _shellMenu!.Routes)
                {
                    string id=route.Id;
                    Click("main-routes");Click("route-"+id);Capture(id+"-sessions");
                    Step("load "+id,()=>BeginShellLoad(_shellMenu.Sessions(id).First()));
                    Capture(id+"-loading");WaitState(ShellStateKind.Driver,id,4800);
                    WaitFrames(45,"native VM feed");Capture(id+"-driver");
                    Assert(id+" correct population",()=>_scene!.Assets.MapId==id&&_sim!.Trains.Count==_scene.Consists.Count);
                    Assert(id+" VM available",()=>!_options.Vm||_gslHost is {Available:true,Stalls:0});
                    Step("drive "+id,()=>_shellInjectThrottle=true);
                    WaitFrames(90,"driving before save");
                    Step("pause "+id,()=>PauseShell("test"));
                    Step("release drive",()=>_shellInjectThrottle=false);
                    double clock=0;float angle=0;string? vmAtPause=null;string? vmNow=null;
                    string pauseVmStatus="";double? pauseVmClockA=null,pauseVmClockB=null;
                    string pauseVmFirstDiff="";
                    Step("record pause",()=>{clock=_clock;angle=ShellTurntableAngle();vmAtPause=_gslHost?.SaveStatics();});
                    WaitFrames(30,"pause");
                    Assert(id+" pause freezes simulation and deck",()=>clock==_clock&&angle==ShellTurntableAngle());
                    Assert(id+" pause freezes VM frames and timers",()=>{
                        vmNow=_gslHost?.SaveStatics();
                        pauseVmStatus=_gslHost?.Status??"";
                        if(Environment.GetEnvironmentVariable("TRAINZLAB_DIAG_PAUSE_SAVE")=="1")
                        {
                            string dir=_options.StateDir??".";Directory.CreateDirectory(dir);
                            File.WriteAllText(Path.Combine(dir,"pause-"+id+"-a.txt"),vmAtPause??"<null>");
                            File.WriteAllText(Path.Combine(dir,"pause-"+id+"-b.txt"),vmNow??"<null>");
                        }
                        if(!_options.Vm)return true;
                        if(vmAtPause is null||vmNow is null)return false;
                        pauseVmClockA=StaticsClock(vmAtPause);pauseVmClockB=StaticsClock(vmNow);
                        pauseVmFirstDiff=FirstStaticsDifference(vmAtPause,vmNow);
                        return pauseVmClockA is double left&&pauseVmClockB is double right&&
                            left==right;
                    },
                    ()=>"vmAtPause="+(vmAtPause is null?"<null>":"len="+vmAtPause.Length)+
                        " vmNow="+(vmNow is null?"<null>":"len="+vmNow.Length)+
                        " equal="+(vmAtPause==vmNow)+
                        " vmClock="+(pauseVmClockA?.ToString("F6")??"?")+"/"+
                            (pauseVmClockB?.ToString("F6")??"?")+
                        (pauseVmFirstDiff.Length==0?"":" firstDiff='"+pauseVmFirstDiff+"'")+
                        " status='"+pauseVmStatus+"'");
                    Step("save "+id,()=>SaveShellSession());
                    Assert(id+" actual save",()=>_shellMessage=="Session saved."&&File.Exists(ShellSavePath));
                    Step("load "+id,LoadShellSession);
                    Assert(id+" actual restore",()=>_shellMessage.StartsWith("Session restored."));
                    Capture(id+"-paused");Step("resume "+id,()=>ResumeShell("test"));
                    WaitFrames(10,"resumed");Step("return "+id,ReturnToMenu);
                    Assert(id+" no stale world",()=>_scene is null&&_gslHost is null&&_renderer is null&&_sim is null);
                }
                break;
            case "menu-cancel":
                Click("main-routes");
                Step("select",()=>{_shellRoute=_shellMenu!.Routes.First();_shellSessions=_shellMenu.Sessions(_shellRoute.Id);SetShellState(ShellStateKind.Sessions,"test");});
                Step("load",()=>BeginShellLoad(_shellSessions.First()));
                WaitFrames(5,"decoding");Step("cancel",()=>CancelShellLoad());
                WaitState(ShellStateKind.Sessions,"cancelled",1200);
                Assert("Cancelled load owns no world or VM",()=>_scene is null&&_gslHost is null);
                Capture("cancelled");break;
            // M5 in-world activation matrix (task-78): the scenarios are gated by
            // TRAINZLAB_M5_MATRIX=1 and never run interactively (default OFF).
            case "m5-matrix":
                BuildM5MatrixScenario(false);
                break;
            case "m5-matrix-restore":
                BuildM5MatrixScenario(true);
                break;
            // M7 stage-4 diagnostic (task-81): compiled portal/turntable owner proof. The
            // scenario is only reachable when invoked explicitly; default OFF fails it by
            // name and no other scenario or reference path is touched.
            case "compiled-portal-turntable":
                BuildCompiledPortalTurntableScenario();
                break;
            // Coupling D1/D2 negative diagnostic (task-83): only reachable when invoked
            // explicitly; default OFF behaviour of every other scenario is unchanged.
            case "coupling-d1-negative":
                BuildCouplingD1NegativeScenario();
                break;
            case "ui01":
                Capture("UI01_main_menu");
                // Current browser menu (BrowserUi.LayoutBrowser): five original
                // tiles with installed Tutorials, Routes, Saves, Railyard and Extra Content.
                // The historical fixture expected two routes and no Railyard.
                Assert("UI01 main menu shows the current five-tile browser and three registered routes",
                    () => _shellState == ShellStateKind.MainMenu &&
                          _shellMenu!.Routes.Count == 3 &&
                          new[]{"main-tutorials","main-routes","main-saved",
                                "main-railyard","main-content"}
                              .All(id => Ctl(id) is not null) &&
                          Ctl("main-routes") is {Enabled:true} &&
                          Ctl("main-saved") is {Enabled:true});
                Assert("UI01 installed Tutorials, Railyard and Extra Content are enabled",
                    () => new[]{"main-tutorials","main-railyard","main-content"}.All(id =>
                        Ctl(id) is {Enabled:true,OnClick:not null}));
                Click("main-routes"); WaitState(ShellStateKind.Routes, "routes");
                Capture("UI01_routes");
                // The current route row selects; the row's open control enters
                // Sessions. Clicking the row alone no longer changes state.
                Click("browser-open-route-outback-australia");
                WaitState(ShellStateKind.Sessions, "sessions");
                Capture("UI01_sessions");
                Assert("UI01 route row opens the real session browser",
                    () => _shellSessions.Count > 0 &&
                          _shellSessions[0].State is "playable" or "preview" &&
                          Ctl("browser-open-session-"+_shellSessions[0].Id) is {Enabled:true});
                Step("escape sessions", () => ShellHandleEscape());
                WaitState(ShellStateKind.Routes, "back routes");
                Step("escape routes", () => ShellHandleEscape());
                WaitState(ShellStateKind.MainMenu, "back menu");
                Click("main-tutorials");
                WaitState(ShellStateKind.Sessions,"UI01 tutorials browser");
                Assert("UI01 Tutorials opens actual tutorial profiles",
                    () => _shellState == ShellStateKind.Sessions && _browserTutorials121 &&
                          _shellSessions.Count==3 && _shellSessions.All(s=>s.IsTutorial121));
                Click("sessions-back");WaitState(ShellStateKind.MainMenu,"UI01 tutorials back");
                Step("dpi 150", () => SetShellDpi(1.5f));
                Capture("UI01_dpi150");
                Step("dpi 100", () => SetShellDpi(1f));
                Step("resize", () => ClientSize = new Vector2i(1024, 600));
                WaitFrames(3, "resize settle");
                Capture("UI01_resize_1024x600");
                Step("resize back", () => ClientSize = new Vector2i(
                    _options.ShellWidth, _options.ShellHeight));
                WaitFrames(3, "resize settle");
                Step("focus-lost", () => ShellFocusChanged(false));
                Capture("UI01_focus_lost");
                Step("focus-gained", () => ShellFocusChanged(true));
                Step("shift+c", () => _debug!.Toggle());
                WaitFrames(2, "debug visible");
                Capture("UI01_diagnostics_shiftc");
                Step("shift+c close", () => _debug!.Toggle());
                Assert("UI01 final state MainMenu",
                    () => _shellState == ShellStateKind.MainMenu);
                break;

            case "failure-exit":
                Assert("intentional failure for exit-code acceptance",()=>false);
                break;

            case "ui02":
                // This historical widget fixture has no public menu tile.
                // Enter the isolated lab without enabling deferred Surveyor.
                Step("enter isolated widget lab fixture",()=>
                {
                    _shellLabMode=true;
                    SetShellState(ShellStateKind.Surveyor,"widget-lab-fixture");
                });
                WaitState(ShellStateKind.Surveyor, "widget lab");
                Capture("UI02_widgets_original");
                Assert("UI02 parsed original DCC buttons and dial",
                    () => _shellLabWidgets.Any(w => w.Id == "dcc") &&
                          _shellLabWidgets.Any(w => w.Id == "stop") &&
                          _shellLabWidgets.Any(w => w.Id == "horn") &&
                          _shellLabWidgets.Any(w => w.Id == "lights") &&
                          _shellLabWidgets.Any(w => w.Id == "decouple"));
                Assert("UI02 buttons carry original TGA art identities",
                    () => _shellLabWidgets.Any(w => w.Id == "stop" &&
                        w.Props.ContainsKey("off")) &&
                        _shellLabWidgets.Any(w => w.Id == "horn" &&
                        w.Props.ContainsKey("off-over")));
                Click("lab-stop");
                Click("lab-horn");
                Click("lab-lights");
                Click("lab-decouple");
                Click("lab-dcc");
                Click("lab-playsession");
                Click("lab-listpane");
                Capture("UI02_consumers");
                Assert("UI02 each actionable widget reached a consumer",
                    () => _shellConsumerLog.Any(l => l.StartsWith("widget stop")) &&
                          _shellConsumerLog.Any(l => l.StartsWith("widget horn")) &&
                          _shellConsumerLog.Any(l => l.StartsWith("widget lights")) &&
                          _shellConsumerLog.Any(l => l.StartsWith("widget dcc")));
                Assert("UI02 decouple requires a coupled train in Driver",
                    () => _shellConsumerLog.Any(l => l.StartsWith("widget decouple") &&
                        l.Contains("Select a coupled train in Driver")));
                Assert("UI02 browser pane refusal is explicit",
                    () => _shellConsumerLog.Any(l =>
                        l.Contains("native browser layer")));
                Step("escape lab", () => ShellHandleEscape());
                WaitState(ShellStateKind.MainMenu, "lab back");
                break;

            case "ui03":
                Click("main-routes"); WaitState(ShellStateKind.Routes, "routes");
                Click("browser-open-route-outback-australia");
                WaitState(ShellStateKind.Sessions, "au sessions");
                Capture("UI03_sessions_australia");
                Assert("UI03 Free Drive metadata is from source_session.json",
                    () => _shellSessions.Count == 1 &&
                          _shellSessions[0].Id == "outback-australia-sandbox" &&
                          _shellSessions[0].State == "playable" &&
                          _shellSessions[0].TrainCount == 14 &&
                          _shellSessions[0].VehicleCount == 81);
                // The current menu model exports one playable local sandbox per
                // route. Exercise the unavailable-row protection with a named
                // fixture because no shipped session is currently unavailable.
                Step("inject a named unavailable session row", () =>
                {
                    _shellSessions.Add(new ShellSession
                    {
                        Id = "ui03-unavailable", RouteId = "outback-australia",
                        Name = "Unavailable fixture", SourceIdentity = "ui03 fixture",
                        State = "unavailable",
                        Reason = "missing authored route dependency (ui03 fixture)",
                    });
                    SetShellState(ShellStateKind.Sessions, "ui03 unavailable fixture");
                });
                WaitFrames(2, "unavailable row layout");
                Assert("UI03 unavailable session keeps its named reason and cannot launch",
                    () =>
                    {
                        var fixture = _shellSessions.SingleOrDefault(
                            s => s.Id == "ui03-unavailable");
                        var open = Ctl("browser-open-session-ui03-unavailable");
                        return fixture is {State:"unavailable"} &&
                            !string.IsNullOrWhiteSpace(fixture.Reason) &&
                            fixture.Reason.Contains("missing authored",
                                StringComparison.Ordinal) &&
                            open is {Enabled:false};
                    });
                Capture("UI03_unavailable_session");
                Step("remove the unavailable fixture", () =>
                {
                    _shellSessions.RemoveAll(s => s.Id == "ui03-unavailable");
                    SetShellState(ShellStateKind.Sessions, "ui03 fixture removed");
                });
                WaitFrames(2, "fixture removal layout");
                Click("browser-open-session-outback-australia-sandbox");
                WaitState(ShellStateKind.Driver, "free drive driver", 4800);
                Capture("UI03_driver_real_session");
                Assert("UI03 launched the actual 14-train population",
                    () => _scene is {Consists.Count:14} && _sim is not null);
                Assert("UI03 driver HUD names the source session",
                    () => _shellSession?.SourceIdentity == "447264:100021");
                Step("pause", () => PauseShell("scenario"));
                WaitState(ShellStateKind.Paused, "paused");
                Step("return menu", () => ReturnToMenu());
                WaitState(ShellStateKind.MainMenu, "menu");
                Click("main-routes"); WaitState(ShellStateKind.Routes, "sandbox routes");
                foreach (var expected in new[]
                {
                    ("british-midlands", 7, 42),
                    ("usa-city-and-country", 21, 71),
                })
                {
                    string routeId = expected.Item1;
                    int trains = expected.Item2, vehicles = expected.Item3;
                    Click("browser-open-route-" + routeId);
                    WaitState(ShellStateKind.Sessions, "sessions " + routeId);
                    Capture("UI03_" + routeId + "_sessions");
                    Assert("UI03 " + routeId +
                           " exposes its exported playable sandbox, not a preview claim",
                        () => _shellSessions.Count == 1 &&
                              _shellSessions[0].State == "playable" &&
                              _shellSessions[0].Kind == "local-sandbox" &&
                              _shellSessions[0].TrainCount == trains &&
                              _shellSessions[0].VehicleCount == vehicles &&
                              !string.IsNullOrWhiteSpace(_shellSessions[0].SourceIdentity) &&
                              _shellSessions[0].Description.Contains(
                                  "Authored objectives are not running",
                                  StringComparison.Ordinal));
                    Step("escape sessions " + routeId, () => ShellHandleEscape());
                    WaitState(ShellStateKind.Routes, "back routes " + routeId);
                }
                Step("escape routes", () => ShellHandleEscape());
                WaitState(ShellStateKind.MainMenu, "back menu");
                break;

            case "ui04":
                Click("main-routes"); WaitState(ShellStateKind.Routes, "routes");
                Click("browser-open-route-outback-australia");
                WaitState(ShellStateKind.Sessions, "sessions");
                Click("browser-open-session-outback-australia-sandbox");
                WaitState(ShellStateKind.Loading, "loading");
                WaitFrames(2, "first progress");
                // LOADING-MSG-1: the original loading frame has a wordmark, a
                // faded driver plate and a "Loading Driver..." band. It has no
                // progress readout and no Cancel control; the measured decode
                // stage is a diagnostic (DebugLog + Shift+C), not player text.
                Assert("LOAD-01 loading is the original plate, not a debug panel",
                    () => Ctl("loading-progress") is null &&
                          Ctl("loading-cancel") is null &&
                          Ctl("loading-menu") is {Enabled:true});
                Assert("LOAD-02 band keeps the original 'Loading Driver...' convention",
                    () => LoadingBandText == "Loading Driver..." &&
                          _shellControls.All(c=>!c.Text.Contains('%')));
                Assert("LOAD-03 route id/stage/percent are not player-visible",
                    () => _shellControls.All(c => !c.Text.Contains('%') &&
                        !c.Text.Contains(_shellLoad?.MapId ?? "outback-australia") &&
                        !c.Text.Contains(_shellLoad?.Stage ?? "contract scenery")));
                Step("wait for the first measured checkpoint", null,
                    () => (_shellLoad?.SnapshotCount ?? 0) > 0, 600);
                Assert("LOAD-04 load stage is recorded in the debug log",
                    () => DebugLog.Snapshot().Any(e => e.Source == "shell-load" &&
                        e.Severity == DebugSeverity.Info),
                    () => string.Join(" | ", DebugLog.Snapshot()
                        .Where(e=>e.Source=="shell-load").TakeLast(3)
                        .Select(e=>$"{e.Severity}:{e.Message}")));
                Capture("UI04_loading_early");
                Step("wait decode progress", null,
                    () => (_shellLoad?.SnapshotCount ?? 0) > 8, 2400);
                Capture("UI04_loading_decode_progress");
                WaitState(ShellStateKind.Driver, "loaded", 4800);
                Capture("UI04_ready_driver");
                Assert("UI04 measured time-to-menu under 2s",
                    () => _shellMenuReadyMs < 2000);
                Assert("UI04 measured to-scene time recorded",
                    () => _shellSceneMs > 100 && _shellSceneMs < 60000);
                Assert("UI04 measured stage log recorded",
                    () => _shellConsumerLog.Any(l => l.Contains("decode=")));
                Step("pause", () => PauseShell("scenario"));
                Step("return menu", () => ReturnToMenu());
                WaitState(ShellStateKind.MainMenu, "menu");
                break;

            case "ui04cancel":
                Click("main-routes"); WaitState(ShellStateKind.Routes, "routes");
                Click("browser-open-route-outback-australia");
                WaitState(ShellStateKind.Sessions, "sessions");
                Click("browser-open-session-outback-australia-sandbox");
                WaitState(ShellStateKind.Loading, "loading");
                Step("wait decode", null,
                    () => (_shellLoad?.SnapshotCount ?? 0) > 4, 2400);
                // The reference's only loading action is the title-bar Main menu
                // button. It must cancel the decode and land on the main menu.
                Click("loading-menu");
                WaitState(ShellStateKind.MainMenu, "cancelled to menu", 2400);
                Capture("UI04_cancelled_back_to_menu");
                Assert("UI04 cancel left no scene/VM",
                    () => _scene is null && _renderer is null && _gslHost is null);
                Click("main-routes"); WaitState(ShellStateKind.Routes, "routes again");
                Click("browser-open-route-outback-australia");
                WaitState(ShellStateKind.Sessions, "sessions again");
                Click("browser-open-session-outback-australia-sandbox");
                WaitState(ShellStateKind.Driver, "recovered", 4800);
                Capture("UI04_recovered_fresh_load");
                Assert("UI04 recovery built a fresh complete scene",
                    () => _scene is not null && _sim is not null);
                Step("pause", () => PauseShell("scenario"));
                Step("return menu", () => ReturnToMenu());
                break;

            case "ui04error":
                Click("main-routes"); WaitState(ShellStateKind.Routes, "routes");
                Click("browser-open-route-british-midlands");
                WaitState(ShellStateKind.Sessions, "sessions");
                Capture("UI04_sessions_current");
                Assert("UI04 current British session is an explicit exported sandbox",
                    () => _shellSessions.Count == 1 &&
                          _shellSessions[0].State == "playable" &&
                          _shellSessions[0].Kind == "local-sandbox" &&
                          !string.IsNullOrWhiteSpace(_shellSessions[0].SourceIdentity));
                // No shipped session advertises a missing dependency in the
                // current menu model, so drive the production loader with a
                // named missing route instead of editing assets or faking the
                // Error state directly.
                Step("launch a session whose route assets are absent", () =>
                    BeginShellLoad(new ShellSession
                    {
                        Id = "ui04-missing-session",
                        RouteId = "missing-dependency-ui04",
                        Name = "Missing dependency fixture",
                        SourceIdentity = "ui04 fixture",
                        State = "unavailable",
                    }));
                WaitState(ShellStateKind.Error, "load error", 4800);
                Capture("UI04_error_missing_file");
                Assert("UI04 missing dependency reported specifically",
                    () => _shellMessage.StartsWith("load failed:",
                              StringComparison.Ordinal) &&
                          _shellMessage.Contains("missing-dependency-ui04",
                              StringComparison.Ordinal) &&
                          _shellMessage.Contains("no entry in root manifest",
                              StringComparison.Ordinal) &&
                          _scene is null && _sim is null && _gslHost is null);
                Step("escape error", () => ShellHandleEscape());
                WaitState(ShellStateKind.Sessions, "back sessions");
                break;

            case "loading-msg":
            {
                // LOADING-MSG-1: the original loading composition and the
                // player-message surfaces, checked at the 1600x900 comparison
                // size. Reference frames are the supplied 3200x1440 captures
                // (see the constants in DrawLoading / MessageWindowBounds).
                Assert("LM runs at the 1600x900 comparison size",
                    () => ClientSize.X == 1600 && ClientSize.Y == 900,
                    () => $"{ClientSize.X}x{ClientSize.Y}");
                Click("main-routes"); WaitState(ShellStateKind.Routes, "routes");
                Click("browser-open-route-outback-australia");
                WaitState(ShellStateKind.Sessions, "sessions");
                WaitFrames(2, "sessions layout");
                // AVD-5: the authored-session inventory supersedes the exported
                // "outback-australia-sandbox" row. Click the live playable row's
                // own open control (Free Drive = authored id 447264-100021) so the
                // real UI path is still exercised without pinning a content id.
                string? loadingSessionId = null;
                Assert("LOAD-00 session browser exposes the playable authored session",
                    () => _shellSessions.Any(s => s.State == "playable") &&
                          _shellSessions.Any(s => s.State == "playable" &&
                              Ctl("browser-open-session-" + s.Id) is { Enabled: true }),
                    () => string.Join(",", _shellSessions.Select(s => $"{s.Id}:{s.State}")) +
                          " controls=" + string.Join(",", _shellControls.Select(c => c.Id)));
                Step("open the playable authored session", () =>
                {
                    ShellSession? session = _shellSessions.FirstOrDefault(s =>
                        s.State == "playable" &&
                        Ctl("browser-open-session-" + s.Id) is { Enabled: true });
                    if (session is null) return;
                    loadingSessionId = session.Id;
                    ShellSyntheticClick("browser-open-session-" + session.Id);
                });
                WaitState(ShellStateKind.Loading, "loading");
                Assert("LOAD-07 the loading session is the row that was clicked",
                    () => loadingSessionId is not null && _shellLoad?.Session?.Id == loadingSessionId,
                    () => $"clicked={loadingSessionId ?? "(none)"} " +
                          $"loading={_shellLoad?.Session?.Id ?? "(none)"}");
                WaitFrames(2, "loading layout");
                Assert("LOAD-01 loading is the original composition",
                    () => Ctl("loading-progress") is null &&
                          Ctl("loading-cancel") is null &&
                          Ctl("loading-menu") is {Enabled:true},
                    () => string.Join(",", _shellControls.Select(c=>c.Id)));
                Assert("LOAD-02 band text is the original convention",
                    () => LoadingBandText == "Loading Driver..." &&
                          _shellControls.All(c=>!c.Text.Contains('%')));
                Assert("LOAD-03 no route id/phase/percent on the player surface",
                    () => _shellControls.All(c =>
                        !c.Text.Contains('%') &&
                        !c.Text.Contains(_shellLoad?.MapId ?? "outback-australia")));
                // Original Data.ja HTML component, source artwork and logical
                // button bounds supersede the historical screenshot plate.
                Assert("LOAD-06 loading consumes original separate art and source controls",
                    () => _loadingSourceBackground74 is {Width:256,Height:256} &&
                          _loadingSourceLogo74 is {Width:512,Height:128} &&
                          Ctl("loading-menu") is { Enabled: true } menu &&
                          MathF.Abs(menu.X-10*ShellUiH/600) < .01f &&
                          MathF.Abs(menu.W-118*ShellUiH/600) < .01f &&
                          Ctl("loading-help") is not null,
                    () => $"sourceBackground={_loadingSourceBackground74 is not null} " +
                          $"sourceLogo={_loadingSourceLogo74 is not null} " +
                          $"menu={Ctl("loading-menu")} help={Ctl("loading-help") is not null}");
                Step("wait for the first measured checkpoint", null,
                    () => (_shellLoad?.SnapshotCount ?? 0) > 0, 600);
                Assert("LOAD-04 measured load stage is logged for diagnostics",
                    () => DebugLog.Snapshot().Any(e => e.Source == "shell-load" &&
                        e.Severity == DebugSeverity.Info),
                    () => string.Join(" | ", DebugLog.Snapshot()
                        .Where(e=>e.Source=="shell-load").TakeLast(4)
                        .Select(e=>e.Message)));
                Capture("LM_loading_early_1600x900");
                Step("wait decode progress", null,
                    () => (_shellLoad?.SnapshotCount ?? 0) > 8, 2400);
                Capture("LM_loading_decode_1600x900");
                Step("open Shift+C", () => { _debug!.Visible = true; _debug.Tab = 0; });
                WaitFrames(2, "loading diagnostics");
                Assert("LOAD-05 Shift+C exposes the measured stage",
                    () => DebugLines(0).Any(l => l.Contains("stage:")),
                    () => string.Join(" | ", DebugLines(0).Take(4)));
                Capture("LM_loading_shift_c_1600x900");
                Step("close Shift+C", () => _debug!.Visible = false);
                WaitState(ShellStateKind.Driver, "loaded", 4800);
                WaitFrames(3, "driver hud layout");
                Click("hud-lights"); WaitFrames(2, "player message");
                // Authored Free Drive owns the headlight through its native route
                // manager; that path posts no synthetic player notice by design.
                // The history must never substitute an engine diagnostic instead.
                Assert("MSG-02 genuine headlight action remains in player history",
                    () => _playerMessages.Count > 0
                        ? _playerMessages[^1].Text.Contains("Headlights")
                        : HasSelectedNativeRouteManager,
                    () => string.Join(" | ", _playerMessages.Select(m => m.Text)) +
                          $" native={HasSelectedNativeRouteManager}");
                Assert("MSG-02 manual history notice never substitutes the original Phone warning",
                    () => _gslHost?.DriverTicker83 is not{}ticker||!ticker.Text.Contains("Headlights",StringComparison.Ordinal),
                    () => _gslHost?.DriverTicker83?.Text??"No source warning");
                Capture("LM_status_banner_1600x900");
                // The source-managed tools menu opens asynchronously through the
                // native GS round-trip, so its rows are not laid out after a fixed
                // frame count. Drive the same live toggle consumer the row invokes.
                Step("open the message window", () => SetDriverMessageWindowVisible(true));
                WaitFrames(1, "message window");
                Assert("MSG-01 message window is not a modal engine log",
                    () => _messageWindowVisible &&
                          _driverAuxWindow is null &&
                          !_shellControls.Any(c => c.Id.StartsWith("aux-")),
                    () => $"visible={_messageWindowVisible} aux=" +
                        $"{_driverAuxWindow ?? "(null)"} messages={_playerMessages.Count}");
                Assert("MSG-01 player window contains no engine diagnostics",
                    () => _playerMessages.All(m => !PlayerDiagnosticText(m.Text)) &&
                          _shellControls.All(c => !PlayerDiagnosticText(c.Text)) &&
                          !PlayerDiagnosticText(_shellMessage),
                    () => string.Join(" | ", _playerMessages.Select(m=>m.Text)));
                Assert("MSG-01 diagnostics still reach the debug log",
                    () => DebugLog.Snapshot().Length > 0 &&
                          DebugLog.Snapshot().Any(e => e.Source is "shell-load" or
                              "native-audio" or "shell-check" or "rail-coverage"),
                    () => $"entries={DebugLog.Snapshot().Length}");
                Assert("MSG-01 message window uses the original outer rectangle",
                    () =>
                    {
                        var (x, y, bw, bh) = MessageWindowBounds(ShellUiW, ShellUiH);
                        return Math.Abs(x-69*DriverDp)<.0001f&&
                            Math.Abs(y-(ShellUiH-148*DriverDp))<.0001f&&
                            Math.Abs(bw-496*DriverDp)<.0001f&&
                            Math.Abs(bh-64*DriverDp)<.0001f;
                    },
                    () => $"{MessageWindowBounds(ShellUiW, ShellUiH)} ui={ShellUiW}x{ShellUiH}");
                Capture("LM_message_window_1600x900");
                Step("close the message window", () => SetDriverMessageWindowVisible(false));
                WaitFrames(1, "hide message window");
                Assert("MSG-01 live toggle hides the message window",
                    () => !_messageWindowVisible);
                Step("pause", () => PauseShell("scenario"));
                Step("return menu", () => ReturnToMenu());
                WaitState(ShellStateKind.MainMenu, "menu");
                break;
            }

            case "ui05":
                Click("main-routes"); WaitState(ShellStateKind.Routes, "routes");
                Click("browser-open-route-outback-australia");
                WaitState(ShellStateKind.Sessions, "sessions");
                Click("browser-open-session-outback-australia-sandbox");
                WaitState(ShellStateKind.Driver, "driver", 4800);
                Step("throttle on", () => _shellInjectThrottle = true);
                WaitFrames(90, "accelerate");
                Capture("UI05_driver_running");
                Assert("UI05 train moving under injected W input path",
                    () => ActiveShellTrain() is { SpeedKmh: > 1f });
                Step("pause", () => PauseShell("scenario"));
                WaitState(ShellStateKind.Paused, "paused");
                double pauseClock = 0, pauseRule = 0;
                float pauseTt = 0;
                Step("record frozen clocks", () =>
                {
                    pauseClock = _shellSimClock;
                    pauseRule = _shellRuleTimer;
                    pauseTt = ShellTurntableAngle();
                });
                WaitFrames(120, "paused wall time");
                Assert("UI05 paused sim clock frozen",
                    () => Math.Abs(_shellSimClock - pauseClock) < 0.0001);
                Assert("UI05 paused rule timer frozen",
                    () => Math.Abs(_shellRuleTimer - pauseRule) < 0.0001);
                Assert("UI05 paused turntable/moving infrastructure frozen",
                    () => MathF.Abs(ShellTurntableAngle() - pauseTt) < 0.0001f);
                Capture("UI05_paused_frozen");
                Click("pause-settings");
                Step("toggle units", () => ToggleShellSetting("metric"));
                Step("toggle fov", () => ToggleShellSetting("fov"));
                Step("toggle hud", () => ToggleShellSetting("hudscale"));
                WaitFrames(2, "settings apply");
                Capture("UI05_settings_real_state");
                Assert("UI05 FOV consumer applied to the live camera",
                    () => _camera is not null &&
                          Math.Abs(_camera.FovDegrees -
                              _shellSettings.FieldOfView) < 0.01);
                Click("settings-close");
                Step("resume", () => ShellHandleEscape());
                WaitState(ShellStateKind.Driver, "resumed");
                // Each resumed frame adds at most the 0.1 s per-frame cap, so
                // five frames bound the expected sim advance at 0.5 s. The
                // previous 30-frame window let slow acceptance hosts exceed
                // 1.0 s of legitimate resumed time and look like a pause jump.
                WaitFrames(5, "post-resume");
                Assert("UI05 resume without wall-time jump",
                    () => _shellSimClock - pauseClock < 0.75);
                Capture("UI05_resumed_no_jump");
                Step("pause2", () => PauseShell("scenario"));
                Click("pause-return");
                WaitFrames(2, "exit-driver confirmation");
                Assert("UI05 exit driver requires confirmation",
                    () => DriverConfirmOpen && Ctl("confirm-accept") is not null);
                Click("confirm-accept");
                WaitFrames(2, "first-save naming dialog");
                Assert("UI05 saving from Exit Driver opens the reference Save Driver Session dialog",
                    () => DriverSaveNameOpenForAcceptance && Ctl("save-name-accept") is not null);
                Click("save-name-accept");
                WaitState(ShellStateKind.MainMenu, "menu");
                Step("reload settings",
                    () => _shellSettings = ShellSettings.Load(_options.StateDir));
                Assert("UI05 settings persisted across menu return",
                    () => _shellSettings.Schema ==
                          "record70-w1-shell-settings/1" &&
                          _shellSettings.FieldOfView != 60f);
                break;

            case "ui06":
            {
                Step("load strip route",()=>BeginShellLoad(_shellMenu!.Sessions("outback-australia").First()));
                WaitState(ShellStateKind.Driver,"strip driver",4800);
                Step("assign actual source driver for command-strip fixture",()=>{
                    // A driverless train correctly has no driver/command HUD.
                    // Exercise this strip through its real assignment owner;
                    // this is a UI fixture, not an authored-session assertion.
                    _shellFocus=true;_shellSettings.AutoPauseOnFocusLoss=false;
                    PauseShell("ui06 command-strip fixture");
                    if(ActiveShellTrain()!.Driver is null)
                        AssignDriver(_driverCatalog.First(d=>!_sim!.Trains.Any(t=>t.Driver?.Kuid==d.Kuid)));
                });
                WaitFrames(2,"assigned command-strip owner");
                Assert("U02 strip handles present in driver",()=>
                    _shellControls.Any(c=>c.Id=="hud-orders")&&
                    _shellControls.Any(c=>c.Id=="hud-orders-right"));
                Capture("U02_strip_empty");
                int trainBefore=_consistIndex;
                Click("hud-orders-right");
                Assert("U02 empty queue arrow is harmless",()=>
                    _driverOrdersScroll==0&&_consistIndex==trainBefore&&
                    DriverOrderItems().Count==0);
                Capture("U02_strip_empty_after_arrow");
                Step("seed isolated overflow fixture",()=>{
                    // The old fixed seven labels fit inside the current full
                    // strip. Derive an actual overflow at the test viewport;
                    // neither shrink the strip nor bypass its real bounds.
                    int count=Math.Max(7,(int)MathF.Ceiling((
                        DriverOrdersViewportWidth(ShellUiW,ShellUiH)/DriverDp+
                        DriverOrderStep-55f)/DriverOrderStep));
                    SetDriverOrdersFixture(Enumerable.Range(1,count)
                        .Select(i=>$"Fixture command {i:D2}"));
                });
                WaitFrames(3,"fixture layout");
                Assert("U02 fixture overflows the actual strip by at least one step",()=>
                    DriverOrdersMaxScroll(DriverOrdersViewportWidth(
                        ShellUiW,ShellUiH))>=DriverOrderStep*DriverDp);
                Capture("U02_strip_overflow");
                Step("scroll one step",()=>ScrollDriverOrders(1));
                Step("wait for source one-step motion",done:()=>
                    _driverOrderMotion.Residual==0);
                Assert("U02 arrow scrolls content one step",()=>
                    Math.Abs(_driverOrdersScroll-DriverOrderStep*DriverDp)<.001f,()=>
                    $"Native offset={_driverOrderMotion.Offset:R}, residual={_driverOrderMotion.Residual:R}, pixel={_driverOrdersScroll:R}");
                Assert("U02 scroll keeps strip visible and train selection",()=>
                    _shellControls.Any(c=>c.Id=="hud-orders-right")&&
                    _consistIndex==trainBefore);
                Capture("U02_strip_scrolled");
                float maxScroll=0,endScroll=0;
                Step("scroll to end",()=>maxScroll=DriverOrdersMaxScroll(
                    DriverOrdersViewportWidth(ShellUiW,ShellUiH))/DriverDp,done:()=>{
                    // Source requests accumulate only while the residual is
                    // below64. Let actual paint frames drain the request;
                    // ten requests in one frame cannot imply ten full steps.
                    if(_driverOrderMotion.Offset==maxScroll&&
                        _driverOrderMotion.Residual==0)
                    {endScroll=_driverOrderMotion.Offset;return true;}
                    ScrollDriverOrders(1);return false;
                },max:6000);
                Assert("U02 right bound clamps at content end",()=>
                    maxScroll>0&&endScroll==maxScroll,()=>
                    $"Native units: offset={endScroll:R}, bound={maxScroll:R}");
                // The source owner stores native units. An exact float pixel
                // ->native->pixel round trip need not reproduce the old pixel
                // bound bit-for-bit. Check the exact source bound AND its
                // actual published pixel conversion as separate contracts.
                Assert("U02 settled native bound publishes its exact pixel pose",()=>
                    _driverOrdersScroll==endScroll*DriverDp);
                Step("extra right click",()=>ScrollDriverOrders(1));
                Step("wait for right-bound residual",done:()=>
                    _driverOrderMotion.Residual==0);
                Assert("U02 bounded scroll after extra click",()=>
                    _driverOrderMotion.Offset==endScroll&&
                    _driverOrdersScroll==endScroll*DriverDp);
                Capture("U02_strip_end");
                Step("scroll home",done:()=>{
                    if(_driverOrderMotion.Offset==0&&
                        _driverOrderMotion.Residual==0)return true;
                    ScrollDriverOrders(-1);return false;
                },max:6000);
                Assert("U02 left bound clamps at start",()=>_driverOrdersScroll==0);
                Capture("U02_strip_home");
                Step("small window",()=>{ClientSize=new Vector2i(960,540);ShellResize(960,540);
                    if(_shellState==ShellStateKind.Paused)ResumeShell("ui06-resize");});
                WaitFrames(3,"small strip");
                Assert("U02 handles fit 960x540",()=>
                    _shellControls.Where(c=>c.Id is "hud-orders" or "hud-orders-right")
                        .All(c=>c.X>=0&&c.X+c.W<=ShellUiW&&c.Y>=0&&c.Y+c.H<=ShellUiH));
                Capture("U02_strip_small");
                Step("switch train",SelectDriverTrain);
                Assert("U02 train switch resets strip scroll",()=>_driverOrdersScroll==0);
                Capture("U02_strip_switch_small");
                Step("restore window",()=>{ClientSize=new Vector2i(
                    _options.ShellWidth,_options.ShellHeight);
                    ShellResize(_options.ShellWidth,_options.ShellHeight);
                    if(_shellState==ShellStateKind.Paused)ResumeShell("ui06-restore");});
                WaitFrames(3,"restore");
                Step("clear fixture",()=>SetDriverOrdersFixture(Array.Empty<string>()));
                Assert("U02 emptied queue leaves blank strip",()=>
                    _driverOrdersScroll==0&&DriverOrderItems().Count==0);
                Capture("U02_strip_empty_final");
                Step("cleanup pointer",()=>{_uiFixturePointer=null;_uiFixtureDown=null;_uiPressedControl=null;});
                break;
            }
            case "ui07":
            {
                Capture("U01_main_menu_1600x900");
                Step("load ui route",()=>BeginShellLoad(_shellMenu!.Sessions("outback-australia").First()));
                WaitState(ShellStateKind.Driver,"ui driver",4800);
                Capture("U01_driver_1600x900");
                // The Uncouple control is enabled only for a multi-car train.
                // Select a real single-car consist so the disabled-hover
                // assertion still tests a disabled control rather than
                // depending on which authored consist was active.
                Step("select a single-car train for the disabled control",()=>
                {
                    int index=_sim!.Trains.FindIndex(t=>!t.Consumed&&t.Vehicles.Count==1);
                    if(index<0)
                        throw new InvalidOperationException(
                            "no single-car train in the current population; "+
                            "cannot prove disabled decouple hover");
                    SelectActiveTrain(index);
                });
                WaitFrames(2,"single-car layout");
                Step("hover lights",()=>{
                    var c=_shellControls.Single(x=>x.Id=="hud-lights");
                    _uiFixturePointer=new Vector2(c.X+c.W/2,c.Y+c.H/2);_uiFixtureDown=false;});
                Capture("U01_lights_hover");
                Step("press lights",()=>{
                    _uiFixtureDown=true;HandleUiPointer(_uiFixturePointer!.Value,true,true);});
                Capture("U01_lights_pressed");
                Step("release lights",()=>{
                    _uiFixtureDown=false;HandleUiPointer(_uiFixturePointer!.Value,false,false);
                    _uiFixturePointer=new Vector2(500,350);});
                Capture("U01_lights_selected");
                Step("hover disabled decouple",()=>{
                    var c=_shellControls.Single(x=>x.Id=="hud-decouple");
                    _uiFixturePointer=new Vector2(c.X+c.W/2,c.Y+c.H/2);});
                Assert("U01 disabled decouple is inert and does not highlight",()=>
                {
                    var control=_shellControls.Single(c=>c.Id=="hud-decouple");
                    return !control.Enabled&&!UiHover(control);
                });
                Click("hud-camera");Capture("U01_camera_menu");
                Click("hud-camera");Click("hud-tools");Capture("U01_tools_menu");
                Click("hud-tools");
                Click("hud-quickdrive");Capture("U01_quickdrive");Click("quick-close");
                Click("driver-pause");Capture("U01_pause");Click("driver-pause");
                Click("hud-menu");Click("hud-options");Capture("U01_settings");
                Click("settings-cancel");
                Step("reference rig size",()=>{ClientSize=new Vector2i(1573,750);ShellResize(1573,750);});
                WaitFrames(3,"1573x750");
                Capture("U01_driver_1573x750");
                Step("small size",()=>{ClientSize=new Vector2i(960,540);ShellResize(960,540);});
                WaitFrames(3,"960x540");
                Assert("U01 960x540 controls fit",()=>
                    _shellControls.All(c=>c.X>=0&&c.Y>=0&&c.X+c.W<=ShellUiW&&c.Y+c.H<=ShellUiH));
                Capture("U01_driver_960x540");
                Step("restore size",()=>{ClientSize=new Vector2i(
                    _options.ShellWidth,_options.ShellHeight);
                    ShellResize(_options.ShellWidth,_options.ShellHeight);});
                WaitFrames(3,"restore");
                Step("cleanup pointer",()=>{_uiFixturePointer=null;_uiFixtureDown=null;_uiPressedControl=null;});
                break;
            }
            case "surveyor":
                // Surveyor remains deferred at the user's request (AGENTS.md).
                // The current browser menu has no main-surveyor control, so the
                // Railyard is a separately authorized preview, not the editor.
                Assert("surveyor deferred by name: no main-surveyor control",
                    () => _shellState == ShellStateKind.MainMenu &&
                          Ctl("main-surveyor") is null,
                    () => "deferred-by-name: Surveyor editing; menu state " +
                        $"{_shellState}; " +
                        "no main-surveyor control exists in the current menu");
                Capture("UI01_surveyor_deferred");
                break;

            case "environment":
                Step("load Free Drive",()=>BeginShellLoad(
                    _shellMenu!.Sessions("outback-australia").First()));
                WaitState(ShellStateKind.Driver,"environment",4800);
                Assert("E01 start time decoded from the session Time and Rate rule",
                    ()=>_environment.Source.Contains("TimeRateRule",StringComparison.Ordinal)&&
                        _environment.TimeOfDayHours>=10.0&&_environment.TimeOfDayHours<10.1,
                    ()=>$"{_environment.Source}; clock {EnvironmentClock.Format(_environment.TimeOfDayHours)}");
                Assert("E01 source night meshes retained for the night schedule",
                    ()=>{
                        var night=_scene!.NightSceneryBatches.Select(b=>b.MeshName)
                            .ToHashSet(StringComparer.Ordinal);
                        return _scene.NightSceneryBatches.Count>0&&
                            _scene.NightSceneryPlacementCount>0&&night.Count>0&&
                            night.Any(n=>n.Contains("nightwindow",StringComparison.OrdinalIgnoreCase)||
                                n.Contains("nightlight",StringComparison.OrdinalIgnoreCase))&&
                            !_scene.SceneryBatches.Any(b=>night.Contains(b.MeshName));
                    },
                    ()=>$"{_scene!.NightSceneryPlacementCount} night placements / "+
                        $"{_scene.NightSceneryBatches.Count} night batches; day batches exclude all night mesh names");
                Capture("E01_start_1000");
                Step("dawn 06:15",()=>SetEnvironmentTimeOfDay(6.25,"E01 dawn"));
                WaitFrames(4,"dawn lighting apply");
                Assert("E01 dawn is a warm transition and not noon",
                    ()=>_environmentState.NightFactor is >0.1f and <0.9f&&
                        _environmentState.SkyHorizon.X>_environmentState.SkyHorizon.Z);
                Capture("E01_dawn");
                Step("noon 12:00",()=>SetEnvironmentTimeOfDay(12.0,"E01 noon"));
                WaitFrames(4,"noon apply");
                Assert("E01 noon matches the v41 daylight baseline",
                    ()=>Vector3.Dot(_environmentState.SunDirection,
                            Vector3.Normalize(new Vector3(.45f,.62f,.52f)))>.9999f&&
                        EnvironmentPalette.Luminance(_environmentState.SunColor)>.6f&&
                        _environmentState.NightFactor==0);
                Capture("E01_noon");
                Step("dusk 18:30",()=>SetEnvironmentTimeOfDay(18.5,"E01 dusk"));
                WaitFrames(4,"dusk apply");
                Capture("E01_dusk");
                Step("night 23:30",()=>SetEnvironmentTimeOfDay(23.5,"E01 night"));
                WaitFrames(4,"night apply");
                Assert("E01 midnight-side lighting is dark",
                    ()=>_environmentState.NightFactor==1&&
                        EnvironmentPalette.Luminance(_environmentState.SunColor)<.12f&&
                        EnvironmentPalette.Luminance(_environmentState.SkyZenith)<.15f,
                    ()=>$"night {_environmentState.NightFactor:F2}, sun luma "+
                        $"{EnvironmentPalette.Luminance(_environmentState.SunColor):F3}, "+
                        $"zenith luma {EnvironmentPalette.Luminance(_environmentState.SkyZenith):F3}");
                Assert("E01 source night meshes draw on the night schedule",
                    ()=>_renderer!.NightVisible&&_renderer.NightInstancesDrawn>0,
                    ()=>$"drawn {_renderer!.NightVisible}, "+
                        $"{_renderer.NightInstancesDrawn} night instances");
                Capture("E01_night");
                Step("midnight approach",()=>{_environment.Rate=3600.0;
                    SetEnvironmentTimeOfDay(23.9997,"E01 midnight wrap");});
                WaitFrames(4,"midnight wrap");
                Assert("E01 midnight wraps to a new day without bright daylight",
                    ()=>_environment.TimeOfDayHours is >0 and <1.0&&
                        _environmentState.NightFactor>.9f&&
                        EnvironmentPalette.Luminance(_environmentState.SunColor)<.12f,
                    ()=>$"wrapped time {EnvironmentClock.Format(_environment.TimeOfDayHours)} "+
                        $"({_environment.TimeOfDayHours:F5} h), night {_environmentState.NightFactor:F2}, "+
                        $"sun luma {EnvironmentPalette.Luminance(_environmentState.SunColor):F3}");
                Capture("E01_midnight_wrap");
                Step("restore rate",()=>{_environment.Rate=1.0;
                    _environmentState=EnvironmentPalette.Sample(_environment.TimeOfDayHours);
                    _renderer!.ApplyEnvironment(_environmentState);});
                double frozen=0;
                Step("pause environment",()=>{SetEnvironmentTimeOfDay(9.0,"E01 pause freeze");
                    frozen=_environment.TimeOfDayHours;PauseShell("E01 pause freeze");});
                WaitFrames(90,"paused environment");
                Assert("E01 pause freezes the environment clock",
                    ()=>_environment.TimeOfDayHours==frozen&&_clock==_shellPausedSimClock,
                    ()=>$"frozen at {EnvironmentClock.Format(frozen)} for the paused "+
                        $"wall interval; sim clock {_clock:F3}=paused {_shellPausedSimClock:F3}");
                Capture("E01_pause_frozen");
                Step("resume environment",()=>ResumeShell("E01"));
                Step("restore scenario focus",()=>ShellFocusChanged(true));
                WaitFrames(60,"resumed environment");
                Assert("E01 environment advances after resume",
                    ()=>_environment.TimeOfDayHours>frozen,
                    ()=>$"{EnvironmentClock.Format(frozen)} -> "+
                        $"{EnvironmentClock.Format(_environment.TimeOfDayHours)} "+
                        $"(+{(_environment.TimeOfDayHours-frozen)*3600:F2} s)");
                Step("pause to save",()=>PauseShell("E01 save"));
                Step("save environment",()=>SaveShellSession());
                Assert("E01 save carries the environment clock",
                    ()=>{
                        var saved=SnapshotStore.Load(ShellSavePath,out _)!;
                        return _shellMessage=="Session saved."&&
                            Math.Abs(saved.EnvironmentTimeHours-_environment.TimeOfDayHours)<1e-9&&
                            Math.Abs(saved.EnvironmentRate-_environment.Rate)<1e-9;
                    },
                    ()=>{
                        var saved=SnapshotStore.Load(ShellSavePath,out _)!;
                        return $"save hours={saved.EnvironmentTimeHours:F6} "+
                            $"rate={saved.EnvironmentRate:F3}; live hours="+
                            $"{_environment.TimeOfDayHours:F6} rate={_environment.Rate:F3}";
                    });
                Step("return to menu after save",ReturnToMenu);
                Step("load USA Local Freight",()=>BeginShellLoad(
                    _shellMenu!.Sessions("usa-city-and-country").First()));
                WaitState(ShellStateKind.Driver,"E01 USA tower",4800);
                Assert("E01 USA source night meshes retained",
                    ()=>_scene!.NightSceneryBatches.Count>0&&
                        _scene.NightSceneryPlacementCount>0);
                Step("tower day camera",()=>{_driverCameraMode="Free roaming view";
                    SetEnvironmentTimeOfDay(12.0,"E01 tower day");
                    TeleportCamera(new Vector3(-165,45,-299),new Vector3(-43,-6,38));});
                WaitFrames(3,"tower day frame");
                Capture("E01_usa_tower_day");
                Step("tower night camera",()=>SetEnvironmentTimeOfDay(23.5,"E01 tower night"));
                WaitFrames(3,"tower night frame");
                Assert("E01 USA tower windows draw at night and stay out of daylight",
                    ()=>_renderer!.NightVisible&&_renderer.NightInstancesDrawn>0,
                    ()=>$"drawn {_renderer!.NightVisible}, "+
                        $"{_renderer.NightInstancesDrawn} night window instances at "+
                        $"{EnvironmentClock.Format(_environment.TimeOfDayHours)}");
                Capture("E01_usa_tower_night");
                Step("return menu",ReturnToMenu);
                break;
            case "environment-restore":
                Step("load Free Drive",()=>BeginShellLoad(
                    _shellMenu!.Sessions("outback-australia").First()));
                WaitState(ShellStateKind.Driver,"environment restore",4800);
                Step("pause before restore",()=>PauseShell("E01 restore"));
                // Shared mode restores the environment scenario's documented
                // 09:00 paused save. Isolated mode has no predecessor, so it
                // writes the same documented state and restores it through the
                // unchanged loader. A failed seed is a named prerequisite and
                // exits 3 with a report, never a null dereference.
                Step("require documented environment save",()=>
                {
                    if(File.Exists(ShellSavePath))
                    {
                        Console.WriteLine("environment-restore: using the preceding environment save");
                        return;
                    }
                    SetEnvironmentTimeOfDay(9.0,"environment-restore seed");
                    SaveShellSession();
                    if(_shellMessage!="Session saved.")
                        throw new ShellPrerequisiteException(
                            "environment-restore: no preceding environment save and "+
                            "the documented seed save failed ("+_shellMessage+"); "+
                            "run environment in shared mode or provide "+ShellSavePath);
                    Console.WriteLine("environment-restore: no preceding save; seeded the "+
                        "documented 09:00 paused save in-process (isolated mode)");
                });
                Step("restore save",LoadShellSession);
                Assert("E01 fresh-process restore returns the saved environment",
                    ()=>{
                        var saved=SnapshotStore.Load(ShellSavePath,out _);
                        return saved is not null&&
                            _shellMessage.StartsWith("Session restored.")&&
                            Math.Abs(_environment.TimeOfDayHours-saved.EnvironmentTimeHours)<1e-9&&
                            Math.Abs(_environment.Rate-saved.EnvironmentRate)<1e-9;
                    },
                    ()=>{
                        var saved=SnapshotStore.Load(ShellSavePath,out string error);
                        if(saved is null)
                            return "missing prerequisite: unreadable save at "+
                                ShellSavePath+" ("+error+"); "+_shellMessage;
                        return $"saved {saved.EnvironmentTimeHours:F6} h rate "+
                            $"{saved.EnvironmentRate:F3} -> restored "+
                            $"{EnvironmentClock.Format(_environment.TimeOfDayHours)} "+
                            $"(hours {_environment.TimeOfDayHours:F6}, rate {_environment.Rate:F3})";
                    });
                Capture("E01_restore_state");
                Step("resume",()=>ResumeShell("E01 restore"));
                Step("restore scenario focus",()=>ShellFocusChanged(true));
                WaitFrames(90,"restored cycle");
                Assert("E01 restored cycle continues advancing",
                    ()=>{
                        var saved=SnapshotStore.Load(ShellSavePath,out _);
                        return saved is not null&&
                            _environment.TimeOfDayHours>saved.EnvironmentTimeHours;
                    },
                    ()=>{
                        var saved=SnapshotStore.Load(ShellSavePath,out string error);
                        return saved is null
                            ? "missing prerequisite: unreadable save at "+
                              ShellSavePath+" ("+error+")"
                            : $"restored {_environment.TimeOfDayHours:F6} h vs saved "+
                              $"{saved.EnvironmentTimeHours:F6} h";
                    });
                Capture("E01_restore_continued");
                break;
            case "native-visual":
            case "native-visual-usa":
            case "native-visual-british":
                BuildNativeVisualScenario(name);
                break;
            case "native-motion":
            case "p1-motion-probe":
                BuildMotionProbeScenario();
                break;
            case "native-signals":
                BuildNativeSignalScenario();
                break;
            case "coupler-curves":
            case "coupler-curves-usa":
            case "coupler-curves-british":
                BuildCouplerCurveScenario(name);
                break;
            case "native-coupling":
            case "p1-coupling-probe":
                BuildCouplingProbeScenario();
                break;
            // AVD-6 phase 1: scripted manual stop -> decouple mode -> red markers
            // -> marker tap split -> drive away -> drive back -> auto re-couple, plus
            // the command-label and "Available Driver Commands" page checks.
            case "coupling-state-review":
                BuildCouplingStateReviewScenario();
                break;
            case "point-input-review":
                BuildPointInputReviewScenario("outback-australia");
                break;
            case "point-input-review-british":
                BuildPointInputReviewScenario("british-midlands");
                break;
            case "point-input-review-usa":
                BuildPointInputReviewScenario("usa-city-and-country");
                break;
            case "command-modal-review":
                BuildCommandModalReviewScenario();
                break;
            case "command-ownership":
                BuildCommandOwnershipScenario();
                break;
            case "native-split-transaction":
                BuildNativeSplitTransactionScenario();
                break;
            case "browser-review":
                QueueBrowserReviewAcceptance(Step,Capture,Assert);
                break;
            case "coupling-mode":
                BuildCouplingModeScenario();
                break;
            // M3.2a: live compiled command dispatch against bound effect owners. Requires the
            // TRAINZLAB_COMPILED_COMMANDS opt-in; the scenario asserts zero fallback/python.
            case "compiled-commands-live":
                BuildCompiledCommandsLiveScenario();
                break;
            // M4 stage-3: compiled AI path/block differential and world checks. Requires
            // TRAINZLAB_COMPILED_AI=own or the reference trace capture; the scenario fails
            // by name when neither owner is active.
            case "compiled-ai-path":
            case "compiled-ai-block":
                BuildCompiledAiScenario83(name);
                break;
            // SETTINGS-1: the original-equivalent pages and their persistence
            // live in TrainzLabWindow.Shell.Settings1.cs.
            case "settings":
                QueueSettingsAcceptance(Step,Capture,Assert);
                break;
            case "settings-restore":
                QueueSettingsRestoreAcceptance(Step,Capture,Assert);
                break;

            default:
                _shellMessage = $"unknown scenario '{name}'";
                _shellFailures.Add(_shellMessage);
                break;
        }
    }

    private void ShellScenarioTick()
    {
        if (_shellExitArmed || _missionScenarioPumping83)
            return;
        try
        {
            double elapsed = _shellWall.Elapsed.TotalSeconds - _shellScenarioStart;
            // These scenarios decode multiple routes or exercise354 source-model
            // admissions. Retain the150s history; the expanded coverage receives
            // a240s budget with all positive assertions unchanged.
            double budget = _shellScenario is "focused115" or "final-review121" ? 360 : _shellScenario is "natural-runaround83" or "runaround-resume83" or "runaround-resume83-cold" or "mission-industry84" ? 600 :
                _shellScenario=="mission-passenger83" ? 900 :
                _shellScenario is "m5-matrix" or "m5-matrix-restore" ? 900 :
                _shellScenario is "mission-passenger83" or "mission-pilot83" or "mission-pilot83-cold" or "mission-navigation83" or "mission-navigation83-cold" ? 300 :
                _shellScenario is "native-browser" or "menu-live" or "spawned-bogies" or
                "authored-triggers" or "authored-triggers-cold-restore" or
                "legacy-dwarf83" or "legacy-dwarf83-cold" or "legacy-dwarf83-historical" or
                "scenario-lifecycle83" or "scenario-lifecycle83-cold" ? 240 : 150;
            if (elapsed > budget)
            {
                _shellFailures.Add($"watchdog: scenario exceeded {budget:F0}s budget");
                FinishShellScenario("watchdog-stall", 3);
                Close();
                return;
            }
            if (_shellStep is null)
            {
                // A real source menu transition owns body input until its
                // rendered .3s whoosh completes. Keep current-step Done
                // observers live; delay only the next scripted action.
                if(SimulatorMenuTransitionPending83)return;
                if (_shellSteps.Count == 0)
                {
                    _shellExitArmed = true;
                    _shellExitDelay = Math.Max(2, ScenarioHoldFrames());
                    _shellExitCode = _shellFailures.Count == 0 ? 0 : 4;
                    return;
                }
                _shellStep = _shellSteps.Dequeue();
                _shellStepFrames = 0;
                _shellStep.Run?.Invoke();
            }
            bool done = _shellStep.Done?.Invoke() ?? true;
            if (done)
            {
                _shellStep = null;
                return;
            }
            if (++_shellStepFrames > _shellStep.MaxFrames)
            {
                _shellFailures.Add($"stall: {_shellStep.Name} exceeded " +
                    $"{_shellStep.MaxFrames} frames");
                _shellExitArmed = true;
                _shellExitDelay = Math.Max(2, ScenarioHoldFrames());
                _shellExitCode = 3;
            }
        }
        catch (ShellPrerequisiteException e)
        {
            // Missing documented input: name it, keep the machine-readable
            // report, and use exit 3 (incomplete prerequisite) rather than a
            // scenario exception or a silent process death.
            string step = _shellStep?.Name ?? "(scenario setup)";
            _shellFailures.Add($"missing prerequisite in '{step}': {e.Message}");
            Console.Error.WriteLine($"shell-prerequisite: {e.Message}");
            FinishShellScenario("missing-prerequisite", 3);
            Close();
        }
        catch (Exception e)
        {
            // A broken fixture must still produce the acceptance report and a
            // named failure instead of aborting the process with no JSON.
            string step = _shellStep?.Name ?? "(scenario setup)";
            _shellFailures.Add($"scenario exception in '{step}': " +
                $"{e.GetType().Name}: {e.Message}");
            Console.Error.WriteLine($"shell-scenario: exception in '{step}': {e}");
            FinishShellScenario("scenario-exception", 3);
            Close();
        }
    }

    private void ShellSyntheticClick(string id)
    {
        id=ResolveCouplerMarkerControlAlias119(id);
        if(id.StartsWith("pause-"))
        {
            id=id switch {"pause-resume"=>"driver-pause","pause-settings"=>"hud-options","pause-save"=>"hud-menu-save","pause-load"=>"hud-menu-load","pause-return"=>"hud-exit-driver","pause-exit"=>"hud-menu-exit",_=>id};
            if(id!="driver-pause" && !_driverMenuOpen){_driverMenuOpen=true;LayoutShellControls();}
        }
        UiControl? control = _shellControls.FirstOrDefault(c => c.Id == id);
        if (control is null)
        {
            _shellFailures.Add($"scenario click: control '{id}' not laid out " +
                $"in state {_shellState}");
            return;
        }
        float scale = MathF.Max(0.1f, _ui?.Scale ?? 1f);
        float cx = (control.X + control.W / 2f) * scale;
        float cy = (control.Y + control.H / 2f) * scale;
        _shellConsumerLog.Add($"scenario widget click '{id}' at window " +
            $"{cx:F0},{cy:F0} (state {_shellState})");
        ShellDispatchClick(control,new Vector2(control.X+control.W/2,control.Y+control.H/2));
    }

    private void ShellDispatchClick(UiControl control,Vector2 point)
    {
        _shellActionPointer=point;
        _shellClickConsumed = true;
        if (!control.Enabled) PostDisabledHudControlUrl98(control.Id);
        if(IsPlayerDrivingControl93(control.Id))
        {
            ReconcilePlayerInput93();
            if(!PlayerDrivingInputAllowed93)
            {
                _driverNotice=_driverViewPending93?"Preparing the selected view; driving input returns when its resources are ready.":
                    SelectedPlayerConsistHealthy93?"Release the previous input before controlling this train.":
                    "This consist is derailed or unavailable; select another train.";
                _uiPressedControl=_uiPressActivatedControl=null;
                return;
            }
        }
        if (control.Enabled && control.OnClick is not null)
        {
            _shellConsumerLog.Add($"widget {_shellState} '{control.Id}' invoked");
            control.OnClick();
            PostHudControlUrl98(control.Id);
            if(DriverOtherUiOwnsInput)
            {
                _driverRosterOpen=false;
                CancelFreeCameraGesture();
                _driverDccDragging=false;
            }
        }
        else
        {
            _shellMessage = $"{control.Text}: " +
                (control.DisabledReason ?? "unavailable");
            _shellConsumerLog.Add($"refused {_shellState} '{control.Id}': " +
                (control.DisabledReason ?? "unavailable"));
        }
    }

    private void RecordShellCheck(string label, bool ok, string? detail)
    {
        _shellChecks.Add(new
        {
            label,
            ok,
            detail,
            frame = _shellFrame,
            state = _shellState.ToString(),
        });
        if (!ok)
            _shellFailures.Add(label);
        Console.WriteLine($"shell-check: {(ok ? "PASS" : "FAIL")} {label}" +
            (detail is null ? "" : $" ({detail})"));
    }

    /// <summary>Scenario/diagnostic dpi pin. Also records that the value is pinned so
    /// the live monitor content scale can never override a fixture's measured ui
    /// coordinates (see <see cref="ApplyLiveMonitorDpi"/>).</summary>
    private void SetShellDpi(float dpi)
    {
        _shellDpiPinned = true;
        ApplyShellDpi(dpi);
    }

    private void ApplyShellDpi(float dpi)
    {
        _shellDpi = dpi;
        if (_ui is not null)
            _ui.Scale = EffectiveShellUiScale;
        _shellConsumerLog.Add(
            $"dpi -> {dpi * 100:F0}% (UiBatch scale {_ui?.Scale:F2})");
    }

    /// <summary>AVD-5: read the real monitor content scale and apply it to the UI
    /// (the live window no longer lives at a hard-coded dpi of 1). Scenario runs own
    /// their dpi fixture and are never touched; a scenario pin also survives later
    /// live resizes.</summary>
    private void ApplyLiveMonitorDpi()
    {
        if (_shellDpiPinned || _options.ShellScenario is not null)
            return;
        if (!TryGetCurrentMonitorScale(out float horizontal, out _))
            return;
        if (!float.IsFinite(horizontal) || horizontal <= .1f)
            return;
        float dpi = Math.Clamp(horizontal, .75f, 3f);
        if (MathF.Abs(dpi - _shellDpi) > .001f)
            ApplyShellDpi(dpi);
    }

    // --------------------------------------------------------------- render
    // Native driver skins are already measured in framebuffer pixels. Applying
    // the monitor content scale again enlarged fixed DCC/portrait/bar geometry
    // while viewport-fraction telemetry stayed unchanged. Keep the explicit HUD
    // size preference; use monitor DPI for the remaining shell surfaces.
    private float EffectiveShellUiScale => _shellReferenceSize.HasValue ? 1f :
        OperatingSystem.IsAndroid() ? MobileLayoutScale98 : _shellSettings.HudScale *
        (_shellState is ShellStateKind.Driver or ShellStateKind.Paused ? 1f : _shellDpi);

    private float ShellUiW => (_shellReferenceSize?.X ?? ClientSize.X) / MathF.Max(0.1f, _ui?.Scale ?? 1f);
    private float ShellUiH => (_shellReferenceSize?.Y ?? ClientSize.Y) / MathF.Max(0.1f, _ui?.Scale ?? 1f);

    private void ShellDrawFrame(bool drawBackdrop)
    {
        if (_ui is null)
            return;
        _ui.Scale = EffectiveShellUiScale;
        _ui.Begin(ClientSize.X, ClientSize.Y);
        float w = ShellUiW, h = ShellUiH;
        if(_driverSettingsOpen)
        {
            DrawSettingsBackdrop98(w,h);
            DrawDriverSettings(w,h);_ui.End();return;
        }
        if(_shellSettingsOpen)
        {
            DrawSettingsBackdrop98(w,h);
            DrawNativeSettings(w,h);_ui.End();return;
        }
        if(_shellState==ShellStateKind.Railyard){DrawRailyard(w,h);DrawScriptExceptions98(w,h);_ui.End();return;}
        if(_shellState==ShellStateKind.Loading||_browserSurveyorEntry98 is not null||SurveyorDriverLoading98)
        {
            // LOADING-MSG-1: the original loading surface owns the whole frame;
            // no shell header, panel, percentage or Cancel control is drawn.
            DrawLoading(w,h);
            _ui.End();return;
        }
        if(BrowserPage){DrawBrowser(w,h);DrawScriptExceptions98(w,h);_ui.End();return;}
        if(_shellState==ShellStateKind.Paused)
        {
            // Original44c36c keeps the frozen Driver HUD and adds source font21
            // text through its native viewport context. There is no dark veil.
            DrawNativeDriverHud(w,h);
            if(!DriverConfirmOpen && !_driverSaveNameOpen)
            {
                DrawSourcePaused78(w,h);
            }
            DrawScriptExceptions98(w,h);
            _ui.End();return;
        }
        if(_shellState == ShellStateKind.Driver)
        {
            DrawNativeDriverHud(w,h);
            DrawScriptExceptions98(w,h);
            _ui.End();
            return;
        }
        if (drawBackdrop)
            _ui.Rect(0, 0, w, h, new Vector4(0.02f, 0.03f, 0.05f, 1f));
        foreach (var p in _shellPanels)
            _ui.Rect(p.X, p.Y, p.W, p.H, p.C);
#if TRAINZLAB_SURVEYOR_90S1
        if(_shellState==ShellStateKind.Surveyor&&_surveyorEditor90 is not null)
        {
            DrawEditorWorldAndChrome98(w,h);
        }
#endif
        foreach (UiControl c in _shellControls)
        {
            if (c.HitOnly) continue;
            bool enabled = c.Enabled;
            _ui.Rect(c.X, c.Y, c.W, c.H, enabled
                ? c.Accent : new Vector4(0.08f, 0.08f, 0.1f, 0.9f));
            DrawUiRowState(c);
            if (c.Icon is not null)
                _ui.Image(c.Icon, c.X + 6, c.Y + 6, MathF.Min(c.H - 12, c.W - 12),
                    MathF.Min(c.H - 12, c.W - 12),
                    enabled ? Vector4.One : new Vector4(0.45f, 0.45f, 0.5f, 1));
            float textX = c.Icon is null ? c.X + 10 : c.X + c.H + 6;
            _ui.Text(textX, c.Y + 6,
                Fit(c.Text, (c.W - (textX - c.X) - 12) / 10f),
                enabled ? ShellInk : new Vector4(0.55f, 0.55f, 0.6f, 1));
            if (c.Sub.Length > 0)
                _ui.Text(textX, c.Y + c.H - 22,
                    Fit(c.Sub, (c.W - (textX - c.X) - 12) / 10f),
                    enabled ? ShellCyan : ShellAmber, 0.85f);
        }
        if (_shellLabMode && _shellState == ShellStateKind.Surveyor)
        {
            float ly = ShellUiH - 200;
            _ui.Text(28, ly, "Widget consumers (real state, not stored HTML):",
                ShellCyan, 0.9f);
            for (int i = 0; i < _shellLabFooter.Count; i++)
                _ui.Text(28, ly + 22 + i * 20, Fit(_shellLabFooter[i],
                    ShellUiW / 10f - 6), ShellInk, 0.8f);
        }
#if TRAINZLAB_SURVEYOR_90S1
        if(!(_shellState==ShellStateKind.Surveyor&&_surveyorEditor90 is not null))
#endif
        ShellDrawHeader(w);
#if TRAINZLAB_SURVEYOR_90S1
        if(_shellState==ShellStateKind.Surveyor&&_surveyorEditor90 is not null)
        {
            DrawUiThumbsticks93();
            DrawSurveyorNavigationHelp93(w,h);
            DrawSourceAchievements78(w,h);
            DrawMinimizedWindows98();
        }
#endif
        DrawScriptExceptions98(w,h);
        _ui.End();
    }

    private void ShellDrawHeader(float w)
    {
        string state = _shellState switch
        {
            ShellStateKind.MainMenu => "MAIN MENU",
            ShellStateKind.Routes => "ROUTE BROWSER",
            ShellStateKind.Sessions => "SESSION BROWSER",
            ShellStateKind.Loading => "LOADING",
            ShellStateKind.Driver => _sim is null ? "DRIVER (viewer preview)"
                : "DRIVER",
            ShellStateKind.Paused => "PAUSED",
#if TRAINZLAB_SURVEYOR_90S1
            ShellStateKind.Surveyor when _surveyorEditor90 is not null=>"SURVEYOR (port editor)",
#endif
            ShellStateKind.Surveyor => _shellLabMode
                ? "UI02 WIDGET LAB" : "SURVEYOR (scaffold - not an editor)",
            ShellStateKind.Error => "ERROR",
            _ => "BOOT",
        };
        _ui!.Text(16, 12,
            GameBuild.Title + " | " + state,
            ShellCyan, 0.8f);
        if (_shellMessage.Length > 0)
            _ui.Text(16, 34, Fit(_shellMessage, w / 10f - 4), ShellAmber, 0.85f);
    }

    private static string Fit(string text, float maxChars)
    {
        int max = Math.Max(8, (int)maxChars);
        return text.Length <= max ? text : text[..(max - 1)] + "~";
    }

    // --------------------------------------------------------------- layout
    private void LayoutShellControls()
    {
        if (_ui is not null) _ui.Scale = EffectiveShellUiScale;
        _shellControls.Clear();
        _shellPanels.Clear();
        float w = ShellUiW, h = ShellUiH;
        if(!float.IsFinite(w)||!float.IsFinite(h)||w<=0||h<=0)return;
        if(_driverSettingsOpen||_shellSettingsOpen)
        {
#if TRAINZLAB_SURVEYOR_90S1
            LayoutSurveyorSettingsBackdrop98(w,h);
#endif
            if(_driverSettingsOpen)LayoutDriverSettings(w,h);
            else LayoutNativeSettings(w,h);
            return;
        }
        if (SurveyorDriverLoading98) return;
        if (_browserSurveyorEntry98 is not null) { LayoutLoading(w, h); return; }
        if(BrowserPage){LayoutBrowser(w,h);return;}
        switch (_shellState)
        {
            case ShellStateKind.Railyard: LayoutRailyard(w,h); break;
            case ShellStateKind.MainMenu: LayoutMainMenu(w, h); break;
            case ShellStateKind.Routes: LayoutRoutes(w, h); break;
            case ShellStateKind.Sessions: LayoutSessions(w, h); break;
            case ShellStateKind.Loading: LayoutLoading(w, h); break;
            case ShellStateKind.Driver: LayoutDriver(w, h); break;
            case ShellStateKind.Paused: LayoutPaused(w, h); break;
            case ShellStateKind.Surveyor:
                if (_shellLabMode) LayoutWidgetLab(w, h);
#if TRAINZLAB_SURVEYOR_90S1
                else if(_surveyorEditor90 is not null)LayoutSurveyorShell98(w,h);
#endif
                else LayoutSurveyor(w, h);
                break;
            case ShellStateKind.Error: LayoutError(w, h); break;
        }
        if (_shellSettingsOpen &&
            _shellState is ShellStateKind.MainMenu or ShellStateKind.Driver
                or ShellStateKind.Paused)
            LayoutSettingsPanel(w, h);
    }

    private void LayoutMainMenu(float w, float h)
    {
        AddPanel(0, 46, w, h - 70, ShellPanel);
        float y = 64;
        AddControl(new UiControl
        {
            Id = "main-routes", Text = "Routes", Sub = "Drive a registered route",
            X = 24, Y = y, W = w - 48, H = 64, Icon = Art("menu_routes.png"),
            OnClick = () => SetShellState(ShellStateKind.Routes, "open-routes"),
        });
        y += 72;
        AddControl(new UiControl
        {
            Id = "main-tutorials", Text = "Tutorials", Enabled = false,
            DisabledReason = "Tutorial scenario execution is not available yet.",
            Sub = "Coming later",
            X = 24, Y = y, W = w - 48, H = 64, Icon = Art("menu_tutorials.png"),
        });
        y += 72;
        AddControl(new UiControl
        {
            Id = "main-content", Text = "Extra Content", Enabled = false,
            DisabledReason = "Downloads and account services are not available yet.",
            Sub = "downloads/account not available",
            X = 24, Y = y, W = w - 48, H = 64, Icon = Art("menu_content.png"),
        });
        y += 72;
        AddControl(new UiControl
        {
            Id = "main-surveyor", Text = "Surveyor",
            Sub = "Editor implementation pending", Enabled=false,
            DisabledReason="Surveyor editing is not available in this build.",
            X = 24, Y = y, W = w - 48, H = 54,
            OnClick = () =>
            {
                _shellLabMode = false;
                SetShellState(ShellStateKind.Surveyor, "surveyor-scaffold");
            },
        });
        y += 62;
        AddControl(new UiControl
        {
            Id = "main-settings", Text = "Settings",
            Sub = ShellSettingsSummary(),
            X = 24, Y = y, W = (w - 60) / 2, H = 54,
            OnClick = ToggleShellSettingsPanel,
        });
        AddControl(new UiControl
        {
            Id = "main-exit", Text = "Exit", Sub = "save settings and close",
            X = 36 + (w - 60) / 2, Y = y, W = (w - 60) / 2, H = 54,
            Icon = Art("btn_exit.png"), OnClick = ExitShellApp,
        });
    }

    private void LayoutSettingsPanel(float w,float h)=>LayoutNativeSettings(w,h);

    private void LayoutRoutes(float w, float h)
    {
        AddPanel(0, 46, w, h - 70, ShellPanel);
        float y = 64;
        foreach (ShellRoute route in _shellMenu!.Routes)
        {
            ShellRoute r = route;
            bool playable = r.State == "playable-sandbox";
            AddControl(new UiControl
            {
                Id = "route-" + r.Id, Text = r.Name,
                Sub = r.Reason ?? (playable ? "Free driving with the exported trains" : "Explore and drive the available trains"),
                X = 24, Y = y, W = w - 48, H = 76, Icon = Art(r.Thumb),
                Accent = playable ? new Vector4(0.1f, 0.3f, 0.2f, 1)
                    : new Vector4(0.25f, 0.2f, 0.1f, 1),
                OnClick = () =>
                {
                    _shellRoute = r;
                    _shellSessions = _shellMenu.Sessions(r.Id);
                    SetShellState(ShellStateKind.Sessions, "open-" + r.Id);
                },
            });
            y += 84;
        }
        AddControl(new UiControl
        {
            Id = "routes-back", Text = "Back",
            X = 24, Y = h - 56, W = 140, H = 40,
            OnClick = () => SetShellState(ShellStateKind.MainMenu, "back"),
        });
    }

    private void LayoutSessions(float w, float h)
    {
        AddPanel(0, 46, w, h - 70, ShellPanel);
        float y = 64;
        foreach (ShellSession session in _shellSessions)
        {
            ShellSession s = session;
            Vector4 accent = s.State switch
            {
                "playable" => new Vector4(0.1f, 0.32f, 0.2f, 1),
                "preview" => new Vector4(0.3f, 0.24f, 0.08f, 1),
                _ => new Vector4(0.22f, 0.1f, 0.12f, 1),
            };
            AddControl(new UiControl
            {
                Id = "session-" + s.Id,
                Text = $"{s.Name} ({s.SourceIdentity})",
                Sub = s.State == "playable"
                    ? $"{s.TrainCount} trains / {s.VehicleCount} vehicles | " +
                      $"{s.RuleCount} rules ({s.UnresolvedRules} unresolved) | " +
                      s.Description
                    : (s.Reason ?? "unavailable"),
                X = 24, Y = y, W = w - 48, H = s.State == "playable" ? 76 : 64,
                Accent = accent,
                Icon = Art(s.State == "playable" ? "badge_complete.png"
                    : s.State == "preview" ? "btn_play.png" : "badge_locked.png"),
                OnClick = () =>
                {
                    if (s.State == "unavailable")
                    {
                        _shellMessage = $"unavailable: {s.Reason}";
                        SetShellState(ShellStateKind.Error,
                            "unavailable " + s.SourceIdentity);
                    }
                    else
                    {
                        BeginShellLoad(s);
                    }
                },
            });
            y += s.State == "playable" ? 84 : 72;
        }
        AddControl(new UiControl
        {
            Id = "sessions-back", Text = "Back",
            X = 24, Y = h - 56, W = 140, H = 40,
            OnClick = () => SetShellState(ShellStateKind.Routes, "back"),
        });
    }

    // AVD-4 reference: Menus/Loading/Screenshot_2026-10-20-19-38-00-166 (3200x1440
    // capture; the game viewport is 3020x1440 before the device nav strip). Measured
    // native: title bar 85 px tall; "Main menu" plate (14,17) 292x56 with label ink
    // (85,29) 166x23; help "?" 70x70 at (2903,9); band top 1244 = 0.863889 H, fill
    // (35,54,61), "Loading Driver..." ink (1380,1323) 247x33, mean (172.6,180.3,184.2),
    // p90 (222,228,231). The art is the generated clean plate
    // assets/ui/loading_plate.png (game-area art only: no baked bar/help/band/text);
    // every piece of chrome and the caption are drawn live here and scale with the
    // window. There is no percentage, phase, map id or Cancel control in the frame,
    // and the port has no honest percentage producer, so stage/snapshot counters stay
    // diagnostics only (DebugLog + Shift+C).
    private const float LoadingNativeW = 3020f, LoadingNativeH = 1440f;
    private const float LoadingBarNativeH = 85f;
    private const float LoadingPlateNativeX = 14f, LoadingPlateNativeY = 17f;
    private const float LoadingPlateNativeW = 292f, LoadingPlateNativeH = 56f;
    private const float LoadingLabelNativeX = 85f, LoadingLabelNativeY = 29f;
    private const float LoadingLabelNativeW = 166f, LoadingLabelNativeH = 23f;
    private const float LoadingHelpNativeX = 2903f, LoadingHelpNativeY = 9f;
    private const float LoadingHelpNativeSize = 70f;
    private const float LoadingBandTop = 1244f / 1440f;
    private static readonly Vector4 LoadingBand =
        new(35f / 255f, 54f / 255f, 61f / 255f, 1);
    private static readonly Vector4 LoadingBandInk =
        new(222f / 255f, 228f / 255f, 231f / 255f, 1);
    private static readonly Vector4 LoadingMenuInk = new(.87f, .91f, .96f, 1);
    internal string LoadingBandText => LoadingBandText98; // Build 98: the original caption for this load (DriverLoading98)

    private void LayoutLoading(float w, float h)
        => LayoutSourceLoading74(w,h);

    private void DrawLoading(float w, float h)
        => DrawSourceLoading74(w,h);

    private void LayoutDriver(float w, float h)
    {LayoutNativeDriver(w,h);LayoutGameplayAward83(w,h);}

    // ------------------------------------------------------------ pause word
    /// <summary>Zero: the paused frame draws no darkening veil.</summary>
    internal const float PausedVeilAlpha = 0f;
    // Native44c36c passes four exact1.0 words to TextStyle289e28.
    internal static readonly Vector4 PausedInk = Vector4.One;
    // Top-bar media glyph colours measured on the same frames: paused play triangle
    // #F7F8ED (16x24 native) and running pause bars #B4B2B5.
    internal static readonly Vector4 PausedPlayInk = new(247f / 255f, 248f / 255f, 237f / 255f, 1f);
    internal static readonly Vector4 PausedBarsInk = new(180f / 255f, 178f / 255f, 181f / 255f, 1f);

    private void LayoutPaused(float w, float h)
    {
        LayoutNativeDriver(w,h);
    }

    private void LayoutSurveyor(float w, float h)
    {
        AddPanel(0, 46, w, h - 70, ShellPanel);
        AddControl(new UiControl
        {
            Id = "surveyor-note",
            Text = "Surveyor state scaffold only - no world editing",
            Sub = "R70-E01..E06 owns the editable model. The record-64 " +
                "191-command layout inventory is a mapping reference, not " +
                "implemented tool counts.",
            X = 24, Y = 70, W = w - 48, H = 60,
            Enabled = false, DisabledReason = "not implemented",
        });
        string[] tabs = { "Topology", "Track", "Objects", "Paint", "Layers",
            "Environment", "Tools", "Time", "Trains", "World" };
        float tw = (w - 60) / tabs.Length;
        for (int i = 0; i < tabs.Length; i++)
            AddControl(new UiControl
            {
                Id = "surveyor-tab-" + tabs[i].ToLowerInvariant(),
                Text = tabs[i], X = 24 + i * tw, Y = 150, W = tw - 4, H = 40,
                Enabled = false, DisabledReason = "editable model not built",
            });
        AddControl(new UiControl
        {
            Id = "surveyor-back", Text = "Back",
            X = 24, Y = h - 56, W = 140, H = 40,
            OnClick = () => SetShellState(ShellStateKind.MainMenu, "back"),
        });
    }

    private void LayoutError(float w, float h)
    {
        AddPanel(w / 5, h / 3, w * 3 / 5, h / 3,
            new Vector4(0.18f, 0.05f, 0.07f, 0.98f));
        AddControl(new UiControl
        {
            Id = "error-message", Text = "Action unavailable",
            Sub = _shellMessage,
            X = w / 5 + 16, Y = h / 3 + 20, W = w * 3 / 5 - 32, H = 90,
            Enabled = false, DisabledReason = "error",
        });
        AddControl(new UiControl
        {
            Id = "error-back", Text = "Back",
            X = w / 5 + 16, Y = h / 3 + 120, W = 160, H = 42,
            OnClick = ShellErrorBack,
        });
    }

    private void ShellErrorBack()
    {
        if (_shellRoute is not null || _shellSessions.Count > 0)
            SetShellState(ShellStateKind.Sessions, "error-back");
        else
            SetShellState(ShellStateKind.MainMenu, "error-back");
    }

    // ------------------------------------------------------------- widget lab
    private void LayoutWidgetLab(float w, float h)
    {
        AddPanel(0, 46, w, h - 70, ShellPanel);
        float x = 28, y = 80;
        foreach (ShellWidget widget in _shellLabWidgets)
        {
            ShellWidget wgt = widget;
            float cw = Math.Clamp(wgt.W, 56, 160);
            float ch = Math.Clamp(wgt.H, 38, 120);
            AddControl(new UiControl
            {
                Id = "lab-" + wgt.Id,
                Text = wgt.Id,
                Sub = wgt.Style + (wgt.Texture is null ? "" : " " + wgt.Texture),
                X = x, Y = y, W = cw, H = ch,
                Accent = wgt.Style == "button"
                    ? new Vector4(0.15f, 0.2f, 0.3f, 1)
                    : new Vector4(0.22f, 0.16f, 0.3f, 1),
                Icon = wgt.Style == "button" ? Art(wgt.Id switch
                {
                    "stop" => "dcc_stop_off.png",
                    "decouple" => "dcc_decouple_off.png",
                    "lights" => "dcc_lights_off.png",
                    "horn" => "dcc_horn_off.png",
                    _ => "btn_play.png",
                }) : wgt.Style == "dial" ? Art("dcc_slider.png") : null,
                OnClick = () => ShellLabConsume(wgt),
            });
            x += cw + 14;
            if (x > w - 200)
            {
                x = 28;
                y += ch + 14;
            }
        }
        AddControl(new UiControl
        {
            Id = "lab-back", Text = "Back",
            X = 24, Y = h - 56, W = 140, H = 40,
            OnClick = () => SetShellState(ShellStateKind.MainMenu, "lab-back"),
        });
    }

    private Dictionary<string, string>? _classicDriverPortraitPaths98;

    private UiImage? Art(string file)
    {
        if (_shellArt.TryGetValue(file, out UiImage? image)) return image;
        if (_ui is not { } ui ||
            !file.StartsWith(TrainzLab.Assets.ClassicSourceGroundTextures98.DriverCharacter.PortraitPrefix, StringComparison.Ordinal))
            return null;
        _classicDriverPortraitPaths98 ??= TrainzLab.Assets.ClassicSourceGroundTextures98.DriverCharacter.ReadLocal(_options.StateDir)
            .ToDictionary(row => row.Image, row => row.LocalPortrait!, StringComparer.Ordinal);
        if (!_classicDriverPortraitPaths98.TryGetValue(file, out string? path)) return null;
        image = ui.Load(path);
        _shellArt.Add(file, image);
        return image;
    }

    private void AddControl(UiControl c) => _shellControls.Add(c);
    private void AddPanel(float x, float y, float w, float h, Vector4 c)
        => _shellPanels.Add((x, y, w, h, c));

    // ------------------------------------------------------------ captures
    private void FlushShellCapture()
    {
        if (_shellPendingCapture is null)
            return;
        string capture = _shellPendingCapture;
        _shellPendingCapture = null;
        string? dir = _options.ShellCaptureDir;
        if (dir is null)
        {
            _shellCaptures.Add(new
            {
                capture,
                saved = false,
                reason = "no --shell-capture-dir",
            });
            return;
        }
        ShellSaveScreenshot(Path.Combine(dir, capture + ".png"), capture);
    }

    private void ShellSaveScreenshot(string path, string capture)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        SaveScreenshot(path);
        double variance = -1;
        long bytes = 0;
        bool expectSourceFade = (_shellScenario == "scenario-lifecycle83" && capture == "lifecycle83-warm-paused-source-fade") ||
            (_shellScenario == "scenario-lifecycle83-cold" && capture == "lifecycle83-cold-paused-source-fade");
        bool verifiedSourceFade = false;
        try
        {
            bytes = new FileInfo(path).Length;
            using FileStream fs = File.OpenRead(path);
            var img = ImageResult.FromStream(fs, ColorComponents.RedGreenBlue);
            double sum = 0, sum2 = 0;
            int n = 0;
            for (int i = 0; i + 2 < img.Data.Length; i += 4 * 97)
            {
                double l = 0.2126 * img.Data[i] + 0.7152 * img.Data[i + 1] +
                    0.0722 * img.Data[i + 2];
                sum += l;
                sum2 += l * l;
                n++;
            }
            double mean = n > 0 ? sum / n : 0;
            variance = n > 0 ? sum2 / n - mean * mean : 0;
            if (expectSourceFade)
            {
                // This diagnostic deliberately captures the original opaque
                // EndScenario overlay. Require both its actual owner and the
                // black framebuffer; the ordinary flat-image guard stays on.
                long pixels = img.Data.Length / 3, nonBlack = 0;
                bool onlyCentreInk = true;
                for (int i = 0; i + 2 < img.Data.Length; i += 3)
                {
                    if (img.Data[i] == 0 && img.Data[i + 1] == 0 && img.Data[i + 2] == 0) continue;
                    nonBlack++;
                    int pixel = i / 3, x = pixel % img.Width, y = pixel / img.Width;
                    onlyCentreInk &= Math.Abs(x - img.Width / 2f) <= img.Width * .075f &&
                        Math.Abs(y - img.Height / 2f) <= img.Height * .075f;
                }
                verifiedSourceFade = _shellState == ShellStateKind.Paused &&
                    ReferenceEquals(scenarioWorld83, _sim) && scenarioView83 is { Present: true } view &&
                    view.ScenarioLifecycle83.Overlay is { Remaining: 0f, Alpha: 1f, Red: 0f, Green: 0f, Blue: 0f, NativePaintVisible: true } &&
                    pixels > 0 && nonBlack <= pixels * .001 && onlyCentreInk;
            }
        }
        catch (Exception e)
        {
            _shellFailures.Add($"capture {capture}: unreadable ({e.Message})");
        }
        bool blank = variance >= 0 && variance < 25;
        if (expectSourceFade && !verifiedSourceFade)
            _shellFailures.Add($"capture {capture}: original opaque source fade owner/framebuffer differs");
        if (blank && !verifiedSourceFade)
            _shellFailures.Add($"capture {capture}: blank/flat (variance " +
                $"{variance:F1})");
        _shellCaptures.Add(new
        {
            capture,
            path,
            state = _shellState.ToString(),
            frame = _shellFrame,
            bytes,
            lumaVariance = Math.Round(variance, 2),
            blank,
            expectedSourceFade = expectSourceFade,
            verifiedSourceFade,
            ownership = ShellOwnership(),
            session = _shellSession?.SourceIdentity,
            buildHash = ShellBuildHash(),
        });
        Console.WriteLine($"shell-capture: {capture} ({bytes:N0} bytes, luma " +
            $"variance {variance:F1}) -> {path}");
    }

    /// <summary>Visible-window hold: keep the finished scenario on screen for the
    /// configured milliseconds so the user can watch the result before close.</summary>
    private static int ScenarioHoldFrames()
    {
        string? raw = Environment.GetEnvironmentVariable("TRAINZLAB_SCENARIO_HOLD_MS");
        return int.TryParse(raw, out int milliseconds) && milliseconds > 0
            ? Math.Clamp(milliseconds / 16, 0, 3600) : 0;
    }

    private static string ShellBuildHash()
        => Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(
            File.ReadAllBytes(typeof(TrainzLabWindow).Assembly.Location))).ToLowerInvariant();

    // ------------------------------------------------------------ reporting
    private void FinishShellScenario(string reason, int exitCode)
    {
        ExitCode = exitCode;
        try
        {
            string dir = _options.StateDir ??
                (_options.ShellCaptureDir is not null
                    ? Path.GetDirectoryName(_options.ShellCaptureDir)!
                    : ".");
            Directory.CreateDirectory(dir);
            string path = Path.Combine(dir,
                $"shell-scenario-{_shellScenario ?? "interactive"}.json");
            var report = new
            {
                schema = "trainzlab-shell-scenario/2",
                scenario = _shellScenario,
                reason,
                exitCode,
                build = GameBuild.EvidenceLabel,
                buildHash = ShellBuildHash(),
                menuReadyMs = Math.Round(_shellMenuReadyMs, 1),
                timeToSceneMs = Math.Round(_shellSceneMs, 1),
                transitions = _shellTransitions,
                checks = _shellChecks,
                failures = _shellFailures,
                captures = _shellCaptures,
                consumerLog = _shellConsumerLog,
                resizes = _shellResizes,
                settings = new
                {
                    metric = _shellSettings.MetricUnits,
                    unitMode = _shellSettings.EffectiveUnitMode,
                    derailMode = _shellSettings.DerailMode,
                    settingsLibrary = ShellSettingsLibrary.List(_options.StateDir),
                    fov = _shellSettings.FieldOfView,
                    hudScale = _shellSettings.HudScale,
                    autoPause = _shellSettings.AutoPauseOnFocusLoss,
                    vsync = _shellSettings.VSync,
                },
                environment = new
                {
                    timeOfDay = EnvironmentClock.Format(_environment.TimeOfDayHours),
                    hours = Math.Round(_environment.TimeOfDayHours, 6),
                    rate = _environment.Rate,
                    source = _environment.Source,
                    elapsedSessionSeconds = Math.Round(_clock, 3),
                    nightFactor = Math.Round(_environmentState.NightFactor, 3),
                    nightPlacements = _scene?.NightSceneryPlacementCount ?? 0,
                    nightBatches = _scene?.NightSceneryBatches.Count ?? 0,
                    nightVisible = _renderer?.NightVisible ?? false,
                    nightInstancesDrawn = _renderer?.NightInstancesDrawn ?? 0,
                },
                finalState = _shellState.ToString(),
            };
            File.WriteAllText(path, JsonSerializer.Serialize(report,
                new JsonSerializerOptions { WriteIndented = true }));
            Console.WriteLine($"shell-scenario: {reason}; exit {exitCode}; " +
                $"{_shellFailures.Count} failures -> {path}");
            foreach (string f in _shellFailures)
                Console.Error.WriteLine("shell-failure: " + f);
        }
        catch (Exception e)
        {
            if (ExitCode == 0) ExitCode = 3;
            Console.Error.WriteLine("shell-scenario: report write failed: " + e);
        }
    }
}
