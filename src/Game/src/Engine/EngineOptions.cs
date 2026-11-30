namespace TrainzLab.Engine;

public sealed class EngineOptions
{
    private string assetsDir = null!;
    public required string AssetsDir { get => assetsDir; init => assetsDir = AppLinkPolicy95.FromOwnerRoot(value); }
    /// <summary>Registered map id to load; null = root manifest defaultMap
    /// (report 58 map selection).</summary>
    public string? MapId { get; init; }
    /// <summary>Report 58 smoke test hook: switch to this registered map once
    /// mid-run (same code path as the interactive M key).</summary>
    public string? SmokeSwitchMap { get; init; }
    public bool Hidden { get; init; }
    public float CameraNear { get; init; } = 0.5f;
    /// <summary>Explicit capture frustum; the normal viewer keeps its8000m default.</summary>
    public float CameraFar { get; init; } = 8000f;
    public int SmokeFrames { get; init; }
    public string? ShotPath { get; init; }
    public string Pose { get; init; } = "top";
    /// <summary>Consist index for the initial camera pose (T cycles from here).</summary>
    public int Consist { get; init; }
    /// <summary>Debug: draw only track/roads/bridges/portal (skip terrain, scenery,
    /// consists) so structure geometry can be inspected in isolation.</summary>
    public bool StructuresOnly { get; init; }
    /// <summary>Debug: write every spline/bridge instance (mesh, material, world
    /// position, yaw) to this CSV path after the scene loads.</summary>
    public string? DumpPlacementsPath { get; init; }
    /// <summary>Start with the train sim on (report 21); viewer default is off.</summary>
    public bool SimOnStart { get; init; }
    /// <summary>Debug (--sim-drive): hold full throttle on the active train, so
    /// screenshot runs capture the train actually moving.</summary>
    public bool SimAutoDrive { get; init; }
    /// <summary>Debug: restore the procedural legacy bridges.bin fallback decks
    /// (off by default since round 6; they read as bridges on level ground).</summary>
    public bool LegacyBridges { get; init; }
    /// <summary>Debug (--fix22-off): disable the report-32 fixes (smooth rail
    /// centerline + trackside orientation) for matched before/after shots.
    /// Default on; the fixes are the shipped behaviour.</summary>
    public bool Fix22 { get; init; } = true;
    /// <summary>report 34 (--fix23-off): disable the fix23 geometry fixes
    /// (continuous bent track pieces + road terrain conform) for matched
    /// before/after shots. Default on; the fixes are the shipped behaviour.</summary>
    public bool Fix23 { get; init; } = true;
    /// <summary>report 37 (--fix24-off): disable the fix24 fixes (mesh-variant
    /// + span selection, per-class chain-bound fitting, road terrain bend and
    /// the rail-corridor clearance gate) for matched before/after shots.
    /// Default on; the fixes are the shipped behaviour.</summary>
    public bool Fix24 { get; init; } = true;
    /// <summary>Enable authored gameplay/script owners (C# by default).
    /// The compatibility --vm-off/--no-vm switches disable them explicitly;
    /// Python requires the separate legacy research backend selection.</summary>
    public bool Vm { get; init; } = true;
    /// <summary>Optional explicit path to ja-lab/vm/gsl_host.py.</summary>
    public string? VmSidecarPath { get; init; }
    /// <summary>Statics persistence file (gsl-vm-statics/v1); null = default
    /// under ja-lab/out/vm_host/.</summary>
    public string? VmStaticsPath { get; init; }
    /// <summary>Engine-side host log; null = default under ja-lab/out/vm_host/.</summary>
    public string? VmLogPath { get; init; }
    /// <summary>Frame-feed rate to the sidecar (Hz); the VM itself schedules.</summary>
    public float VmFrameRate { get; init; } = 15f;
    /// <summary>report 50 (--vm-objects): print the registered route objects
    /// + latest crossing/lever states, and dump them to
    /// ja-lab/out/vm50/objects.json on exit.</summary>
    public bool VmObjects { get; init; }
    /// <summary>TRACKTRUTH2: one explicit capture camera, "px,py,pz,tx,ty,tz"
    /// or "px,py,pz,tx,ty,tz,fov" (world position + look-at target).</summary>
    public string? CamSpec { get; init; }
    /// <summary>Interactive starting camera; keeps normal movement and map switching enabled.</summary>
    public string? ViewCameraSpec { get; init; }
    /// <summary>TRACKTRUTH2: batch capture list; one "name|px,py,pz,tx,ty,tz[,fov]"
    /// per line, all rendered in one process/scene load.</summary>
    public string? ShotsPath { get; init; }
    /// <summary>Round 55: deterministic live crossing acceptance run. Drives
    /// the active train through a source crossing (forward + reverse) with the
    /// VM live, captures before/close/during/after frames and writes the
    /// measured event log to this directory, then exits.</summary>
    public string? CrossingTestDir { get; init; }
    /// <summary>Round 55 (--crossing-train): consist index the crossing run
    /// drives (default: the first consist whose route reaches the crossing).</summary>
    public int CrossingTrain { get; init; } = -1;
    public int CrossingIndex { get; init; } = -1;
    public string? TurntableDemoDir { get; init; }
    public int TurntableDemoIndex { get; init; }
    /// <summary>TRACKTRUTH2: render the style gallery (one straight demo run
    /// per catalog style, framed per tile) into this directory instead of the
    /// route view.</summary>
    public string? StyleGalleryDir { get; init; }

    // ---- application shell ----
    /// <summary>Start in the application shell (menu first, no default route
    /// load) instead of the direct viewer.</summary>
    public bool ShellMode { get; init; }
    public Action? PickLocalKuidPackage98 { get; init; }
    /// <summary>Scripted shell scenario id (ui01, ui02, ui03, ui04, ui05,
    /// ui04cancel, ui04error, surveyor). Implies ShellMode.</summary>
    public string? ShellScenario { get; init; }
    /// <summary>Directory for shell captures; null = no captures.</summary>
    public string? ShellCaptureDir { get; init; }
    /// <summary>Window client size for the shell.</summary>
    public int ShellWidth { get; init; } = 1600;
    public int ShellHeight { get; init; } = 900;
    /// <summary>Writable state dir (settings, turntable persistence). The live
    /// ja-lab/out tree must not be touched by the prototype.</summary>
    private string? stateDir = AppLinkPolicy95.DefaultStateOverride();
    public string? StateDir { get => stateDir; init => stateDir = value is null ? AppLinkPolicy95.DefaultStateOverride() : AppLinkPolicy95.FromOwnerRoot(value); }
    /// <summary>DebugLog run-file directory override.</summary>
    public string? LogDir { get; init; }
    /// <summary>Report 72 E01 debug/test: force the environment starting time
    /// (hours since midnight). Accelerated or fixed time is a test tool only.</summary>
    public double? StartTimeOfDay { get; init; }
    /// <summary>Report 72 E01 debug/test: environment hours per simulated
    /// second. The session default stays 1.0; this never applies silently.</summary>
    public double? TimeRate { get; init; }
}
