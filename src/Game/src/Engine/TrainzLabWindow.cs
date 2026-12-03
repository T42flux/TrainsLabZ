using OpenTK.Graphics.OpenGL4;
using OpenTK.Mathematics;
using OpenTK.Windowing.Common;
using OpenTK.Windowing.Desktop;
using OpenTK.Windowing.GraphicsLibraryFramework;
using StbImageWriteSharp;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

/// <summary>
/// Native OpenTK/GLFW window: OpenGL 4.3 core, 4x MSAA, vsync at 1440p, free-fly
/// camera. Controls: WASD move, Q/E down/up, Shift boost, mouse look, R reset,
/// T cycle to the next consist (teleports there), F wireframe, B no-texture
/// debug view, left click grab mouse, Escape release. Poses for screenshots:
/// top (default), map, overview (wide ground-textured rake shot), train,
/// train_top, yard, scenery, ground_field / ground_platform / ground_trackbed
/// (fixed ground-texture closeups).
///
/// Sim mode (report 21, G toggles; viewer by default): T cycles the active
/// train, W/Up throttle, S/Down brake, V reverse direction, J toggles the next
/// junction the active train will reach, R still resets the camera. A/D/Q/E
/// keep flying the camera; the mouse is untouched.
/// </summary>
public sealed partial class TrainzLabWindow : GameWindow
{
    public int ExitCode { get; private set; }
    private readonly EngineOptions _options;
    private Scene? _scene;
    private Renderer? _renderer;
    private readonly SceneResolutionTarget _sceneResolution = new();
    private readonly RenderFrameLimiter _renderFrameLimiter = new();
    private Camera? _camera;
    private readonly InputState _input = new();
    private bool _wireframe;
    private bool _debugFlat;
    private int _consistIndex;
    private int _frame;
    private double _fpsTime;
    private int _fpsFrames;
    private double _fps;
    private TrackNetwork? _network;
    private TrainSim? _sim;
    /// <summary>The one normal-session native composition installed for <see cref="_sim"/>.
    /// Owned by the session: disposed when the scene/sim is unloaded or replaced.</summary>
    private NativeNormalSession? _nativeSession;
    /// <summary>The last named refusal from the normal native composition (null when the
    /// current session's world installed). Kept for the acceptance and the driver notice.</summary>
    private string? _nativeRefusal;
    private GslHost? _gslHost;
    private readonly SimGslState _gslState = new();
    private readonly List<SignalLampDraw> _lampDraws = new();
    private AudioEngine? _audio;
    /// <summary>Report 76 S02: load-driven original train audio.</summary>
    private TrainAudioSystem? _trainAudio;
    private readonly Dictionary<string, bool> _lastCrossing = new();
    private readonly HashSet<string> _crossingLoops = new();
    /// <summary>P0-audio: crossing bells are Critical loops, so an unusual route with many
    /// closed crossings would otherwise own the whole voice pool. Keep the audible set
    /// bounded; the bell request ledger still records every closed crossing.</summary>
    private const int MaxCrossingBellLoops = 8;
    private readonly Dictionary<int, int> _lastSignalState = new();
    private int _lastCrossingGeneration;
    private int _lastLeverGeneration;
    private bool _bellOn;
    private string? _vmStaticsPath;
    private double _clock;
    /// <summary>Report 72 E01: shared environment clock + sampled lighting.</summary>
    private readonly EnvironmentClock _environment = new();
    private EnvironmentState _environmentState = EnvironmentPalette.Sample(12.0);
    /// <summary>TRACKTRUTH2: batch captures (pose table + style gallery).</summary>
    private readonly List<(string Path, string Spec)> _shotList = new();
    private int _shotIndex;
    /// <summary>Round 55: crossing barrier bell events (kuid, sim time), read
    /// by the crossing acceptance run.</summary>
    private readonly List<(string Kuid, string Key, double Time, bool Closed)>
        _crossingBells = new();
    /// <summary>Round 55: deterministic live crossing acceptance run.</summary>
    private CrossingRun? _crossingRun;
    /// <summary>Report 58: one-shot mid-run map switch for the smoke hook.</summary>
    private bool _smokeSwitched;

    public Scene Scene => _scene ?? throw new InvalidOperationException("scene not loaded");
    public string CurrentConsist => ActiveShellTrain()?.Name??
        (_scene?.Consists.ElementAtOrDefault(_consistIndex)?.Name??"-");

    public TrainzLabWindow(EngineOptions options)
#if TRAINZLAB_ANDROID
        : base(options.ShellWidth, options.ShellHeight)
#else
        : base(
            new GameWindowSettings { UpdateFrequency = WindowUpdateFrequency83(options) },
            new NativeWindowSettings
            {
                ClientSize = new Vector2i(options.ShellWidth, options.ShellHeight),
            Title = GameBuild.Title,
                APIVersion = new Version(4, 3),
                Profile = ContextProfile.Core,
                Flags = ContextFlags.ForwardCompatible,
                NumberOfSamples = 4,
                StartVisible = !options.Hidden,
            })
#endif
    {
        _options = options;
        DebugLog.Map=options.MapId??"startup";
        VSync = VSyncMode.On;
    }

    protected override void OnLoad()
    {
        using var startupTiming = new LoadTiming("window ready");
#if TRAINZLAB_SURVEYOR_90S1
        InitializeSurveyorApplicationEnvironment28();
#endif
#if TRAINZLAB_ANDROID
        GL.LoadAndroidBindings();
#else
        GL.LoadBindings(new GLFWBindingsContext());
#endif
        InitializePlatform121();
        Console.WriteLine($"GL {GL.GetString(StringName.Version)} | " +
                          $"{GL.GetString(StringName.Renderer)}");
        if (_options.ShellMode)
        {
            InitDebug();
            InitShell();
            return;
        }
        _scene = new Scene(AssetLoader.Load(_options.AssetsDir, _options.MapId, false, UserSessionSourceCoordinator93.StateRoot(_options.StateDir)),
            _options.LegacyBridges, _options.Fix22, _options.Fix23, _options.Fix24);
        InitEnvironmentFromSource();
        InitDebug();
        if (_options.Vm)
        {
            StartGslHost();
            _audio = new AudioEngine(_options.AssetsDir);
            _audio.BindPreparedVehicleAudio98(_scene.Assets.PreparedVehicles98);
            _audio.BindNorthbayJunctionAudio98(_scene.Assets);
            RefreshTrainHorns();
            if (_gslHost is not null && _options.VmObjects)
                Console.WriteLine(_gslHost.DescribeObjects());
        }
        if (_options.DumpPlacementsPath is not null)
            DumpPlacements(_scene, _options.DumpPlacementsPath);
        _renderer = new Renderer { StructuresOnly = _options.StructuresOnly };
        ApplyAdvancedRenderSettings136();
        InitJunctionOverlay();
        _camera = new Camera(_scene.TerrainCentre + new Vector3(900f, 760f, 900f),
            0f, -0.5f) { Near = _options.CameraNear, Far = _options.CameraFar };
        _camera.LookAt(_scene.TerrainCentre);
        _cameraService.Adopt(_camera);

        _consistIndex = _scene.Consists.Count > 0
            ? Math.Clamp(_options.Consist, 0, _scene.Consists.Count - 1) : 0;
        Vector3 consist = _scene.Consists.Count > 0
            ? _scene.Consists[_consistIndex].Anchor
            : _scene.TerrainCentre;
        int poseConsist = _options.Pose switch
        {
            "train_deltic" => 0,
            "train_hst" => 1,
            "train_coal37" => 2,
            _ => -1,
        };
        if (poseConsist >= 0)
        {
            _consistIndex = Math.Clamp(poseConsist, 0, _scene.Consists.Count - 1);
            TeleportToConsist();
        }
        else if (_options.Pose == "train")
            TeleportToConsist();
        else if (_options.Pose == "overview")
        {
            // Wide 3/4 rake shot from ~380 m: track, ballast and ground splat all
            // visible in one frame (used for the v3 preview).
            _camera.Position = consist + new Vector3(260f, 100f, 260f);
            _camera.LookAt(consist);
        }
        else if (_options.Pose == "map")
        {
            _camera.Position = _scene.TerrainCentre + new Vector3(0f, 3200f, 0.01f);
            _camera.Yaw = -MathF.PI / 2f;
            _camera.Pitch = -1.5f;
        }
        else if (_options.Pose == "train_top")
        {
            _camera.Position = consist + new Vector3(0.01f, 40f, 0.01f);
            _camera.Pitch = -1.5f;
            _camera.Yaw = 0f;
        }
        else if (_options.Pose == "track_closeup")
        {
            // report 27: straight-down over the double track by the station
            // (struct21 track v1832/v1844), for the mobile top-down reference.
            // z -1918: clear of the scenery tree that covers -1957.
            _camera.Position = new Vector3(684.2f, 16f, -1918f);
            _camera.Pitch = -1.5f;
            _camera.Yaw = 0f;
        }
        else if (_options.Pose == "fence_view")
        {
            // report 27: struct21 fence at the road east of the station
            // (fv3604, 0 m from a road vertex) - the road/fence look of the
            // mobile reference.
            var focus = new Vector3(820.8f, 5.1f, -2010.5f);
            _camera.Position = focus + new Vector3(16f, 7f, 16f);
            _camera.LookAt(focus);
        }
        else if (_options.Pose == "yard")
        {
            // report 27: the yard fan from the south (mobile yard reference):
            // the struct21 station loops and shed area, north of the Deltic
            // rake's stub.
            _camera.Position = new Vector3(700f, 45f, -2150f);
            _camera.LookAt(new Vector3(684f, 0f, -1950f));
        }
        else if (_options.Pose == "bridge_steel")
        {
            // report 27: 44482:22011 steel truss, struct21 span 36.9 m at the
            // double-track crossing (world -1082.2,2126.1 -> -1153.1,2083.9);
            // the mobile reference shot.
            var focus = new Vector3(-1098.3f, 0f, -2116.1f);
            _camera.Position = focus + new Vector3(70f, 60f, 70f);
            _camera.LookAt(focus);
        }
        else if (_options.Pose == "bridge_steel_top")
        {
            // report 27: straight-down over the steel truss crossing: the
            // deck must sit on the rail intersection with the road beneath.
            _camera.Position = new Vector3(-1098.3f, 80f, -2116.1f);
            _camera.Pitch = -1.5f;
            _camera.Yaw = 0f;
        }
        else if (_options.Pose == "bridge_arch")
        {
            // report 27: -1:110000 masonry arch span 703 (71.6 m, 15.5 m drop
            // over the west cutting).
            var focus = new Vector3(-989.4f, -18.2f, -1910.1f);
            _camera.Position = focus + new Vector3(85f, 10f, 25f);
            _camera.LookAt(focus);
        }
        else if (_options.Pose == "bridge_lake")
        {
            // report 27: -1:1024 stone pier span 578 (57.5 m, 45.4 m drop) on
            // the western line - the tallest kept viaduct run.
            var focus = new Vector3(-1435.5f, -19f, -1848.1f);
            _camera.Position = focus + new Vector3(85f, 8f, 30f);
            _camera.LookAt(focus);
        }
        else if (_options.Pose == "road_bridge")
        {
            // report 27: -1:1058 Road_SteelBridge now renders at its bound
            // road-over-double-track crossing (struct21 knots 490->562):
            // road 8.3 m above the rail at (1167.1, -683.4). View from the
            // north - the south/east flanks are covered by scenery trees.
            var focus = new Vector3(1167.1f, 8.3f, -683.4f);
            _camera.Position = focus + new Vector3(-25f, 12f, -50f);
            _camera.LookAt(focus);
        }
        else if (_options.Pose == "road_bridge_top")
        {
            // report 27: straight-down proof that the road deck crosses the
            // double track (road runs N-S, rail E-W beneath the deck).
            _camera.Position = new Vector3(1167.1f, 70f, -683.4f);
            _camera.Pitch = -1.5f;
            _camera.Yaw = 0f;
        }
        else if (_options.Pose == "ground_field")
        {
            // Open grass-blend field (3-layer vertex 63 at 630,-720); angled
            // closeup for tiling/texel-quality comparison.
            var focus = new Vector3(630f, 6.7f, -720f);
            _camera.Position = focus + new Vector3(34f, 11f, 30f);
            _camera.LookAt(focus);
        }
        else if (_options.Pose == "ground_platform")
        {
            // Highley station platform (Tside_Station 681,-1800) with its edge
            // markings; looks across the platform onto the ground.
            _camera.Position = new Vector3(696f, 4.6f, -1782f);
            _camera.LookAt(new Vector3(681.3f, 0.6f, -1800.1f));
        }
        else if (_options.Pose == "ground_trackbed")
        {
            // Low view over the rail line beside the Deltic rake (edge v318-v705,
            // the cars' own edge): ballast, rails, sleepers and ground.
            _camera.Position = new Vector3(703f, 3.4f, -1966f);
            _camera.LookAt(new Vector3(687.5f, 0.5f, -1986f));
        }
        else if (_options.Pose == "bridge_valley")
        {
            // report 27: -1:1024 stone pier span 572 (69.2 m, 26.6 m drop) in
            // the tall-pier viaduct group west of the station.
            var focus = new Vector3(-1355.4f, -5f, -1951f);
            _camera.Position = focus + new Vector3(58f, 36f, 58f);
            _camera.LookAt(focus);
        }
        else if (_options.Pose == "bridge_top")
        {
            // report 27: straight-down over the -1:110000 arch spans 694/703
            // on the west cutting line.
            _camera.Position = new Vector3(-979f, 90f, -1858f);
            _camera.Pitch = -1.5f;
            _camera.Yaw = 0f;
        }
        else if (_options.Pose == "bridge_arch_top")
        {
            // report 29: straight-down over the 703 arch viaduct - the curved
            // module joints must follow the deck gauge with no steps.
            _camera.Position = new Vector3(-989.4f, 55f, -1910.1f);
            _camera.Pitch = -1.5f;
            _camera.Yaw = 0f;
        }
        else if (_options.Pose == "bridge_lake_top")
        {
            // report 29: straight-down over the quiet-lake pier viaduct.
            _camera.Position = new Vector3(-1435.5f, 70f, -1848.1f);
            _camera.Pitch = -1.5f;
            _camera.Yaw = 0f;
        }
        else if (_options.Pose == "bridge_valley_top")
        {
            // report 29: straight-down over the tall-pier valley viaduct.
            _camera.Position = new Vector3(-1355.4f, 60f, -1951f);
            _camera.Pitch = -1.5f;
            _camera.Yaw = 0f;
        }
        else if (_options.Pose == "s22_wood_west")
        {
            // report 31: west line at the chain-8 wood links (struct21
            // majority 9:50003): the -1:15 runs must render the wood asset,
            // and the parallel chain-50 9:50003 link must stop rendering as
            // stone. Same pose for the v11/v12 before/after pair.
            var focus = new Vector3(-1358.3f, 0f, -1952.0f);
            _camera.Position = focus + new Vector3(34f, 22f, 44f);
            _camera.LookAt(focus);
        }
        else if (_options.Pose == "s22_west_top")
        {
            // report 31: straight-down run-continuity check over the west
            // line wood/bridge/rail run transitions (chain 8/30/50).
            _camera.Position = new Vector3(-1330f, 70f, -1930f);
            _camera.Pitch = -1.5f;
            _camera.Yaw = 0f;
        }
        else if (_options.Pose == "s22_wood_field")
        {
            // report 31: chain-5/6 -1:15 links east of the fields
            // (869.7,1085.0 / 873.6,1088.2 / 835.9,1136.4) that struct21
            // rendered as 9:50003.
            var focus = new Vector3(860.0f, 0f, -1105.0f);
            _camera.Position = focus + new Vector3(36f, 22f, 36f);
            _camera.LookAt(focus);
        }
        else if (_options.Pose == "s22_field_top")
        {
            // report 31: top-down over the -1:1028 bridge-styled links
            // (831.9,1133.5 / 801.5,1187.1; struct21 drew plain track) and
            // the wood links beside them.
            _camera.Position = new Vector3(835f, 70f, -1150f);
            _camera.Pitch = -1.5f;
            _camera.Yaw = 0f;
        }
        else if (_options.Pose == "s22_arch_line")
        {
            // report 31: chain-30 interleave: -1:15 wood at (-1012.9,1965.5)
            // between -1:110000 arch runs (semis, no style popping).
            var focus = new Vector3(-1012.0f, 0f, -1963.0f);
            _camera.Position = focus + new Vector3(44f, 24f, 44f);
            _camera.LookAt(focus);
        }
        else if (_options.Pose == "s22_gap")
        {
            // report 31: the corrupt record bind - the 4.19 m rail link at
            // (-773.7, 2396.4) that struct21 dropped to other.bin.
            var focus = new Vector3(-773.7f, 0f, -2396.4f);
            _camera.Position = focus + new Vector3(30f, 20f, 36f);
            _camera.LookAt(focus);
        }
        else if (_options.Pose == "s22_gap_top")
        {
            // report 31: straight-down over the (-773.7,2396.4) closed gap.
            _camera.Position = new Vector3(-773.7f, 60f, -2396.4f);
            _camera.Pitch = -1.5f;
            _camera.Yaw = 0f;
        }
        else if (_options.Pose == "s22_station_top")
        {
            // report 31: station/yard class map straight-down (platform line,
            // goods loops, throat) for the before/after class check.
            _camera.Position = new Vector3(684f, 60f, -1900f);
            _camera.Pitch = -1.5f;
            _camera.Yaw = 0f;
        }
        else if (_options.Pose == "s23_station_curve")
        {
            // report 32: the station curve (platform line + throat), matched
            // before/after the smooth centerline.
            var focus = new Vector3(684.0f, 0.5f, -1895f);
            _camera.Position = focus + new Vector3(40f, 14f, 32f);
            _camera.LookAt(focus);
        }
        else if (_options.Pose == "s23_station_curve_top")
        {
            _camera.Position = new Vector3(684f, 55f, -1900f);
            _camera.Pitch = -1.5f;
            _camera.Yaw = 0f;
        }
        else if (_options.Pose == "vm33_station_signal")
        {
            // report 33: the station Signal_BR_4 at (679.0, -1872.0) whose
            // block the bound Deltic occupies (script reason
            // $signal_nextblockbusy_lbl) - the VM lamp evidence pose.
            _camera.Position = new Vector3(679.0f, 12f, -1872.0f);
            _camera.Pitch = -1.5f;
            _camera.Yaw = 0f;
        }
        else if (_options.Pose == "s23_signal_north")
        {
            // report 32: the real -1:575 signal at (673.94, -1733.21): view
            // from the north down the line (the approach the junction-ahead
            // rule says it protects); the face must point at this camera.
            var focus = new Vector3(673.94f, 2.6f, -1733.21f);
            _camera.Position = focus + new Vector3(2.5f, 3.4f, 15f);
            _camera.LookAt(focus);
        }
        else if (_options.Pose == "s23_signal_south")
        {
            var focus = new Vector3(673.94f, 2.6f, -1733.21f);
            _camera.Position = focus + new Vector3(-2.5f, 3.4f, -15f);
            _camera.LookAt(focus);
        }
        else if (_options.Pose == "s23_signal_top")
        {
            _camera.Position = new Vector3(673.94f, 26f, -1733.2f);
            _camera.Pitch = -1.5f;
            _camera.Yaw = 0f;
        }
        else if (_options.Pose == "s23_cluster_top")
        {
            // report 32 (205540): top-down over the operator's flagged anchor
            // cluster (x 664-687, map y 238-523 -> GL z -238..-523).
            _camera.Position = new Vector3(675f, 55f, -380f);
            _camera.Pitch = -1.5f;
            _camera.Yaw = 0f;
        }
        else if (_options.Pose == "s23_cluster_ground")
        {
            // report 32: ground view along the Goods Loop toward the cluster.
            var focus = new Vector3(678f, 0.5f, -310f);
            _camera.Position = new Vector3(692f, 5.5f, -252f);
            _camera.LookAt(focus);
        }
        else if (_options.Pose == "s23_yard_road_top")
        {
            // report 32 (205557): the station approach road crossing the yard
            // at (681.8, -1981) - the floating road blob candidate.
            _camera.Position = new Vector3(681.8f, 45f, -1981f);
            _camera.Pitch = -1.5f;
            _camera.Yaw = 0f;
        }
        else if (_options.Pose == "s23_hedge_wedge")
        {
            // report 32 (205707): the trees chain that starts exactly at the
            // rail buffer (676.66, -1961.89) - the wedge tip on the track.
            var focus = new Vector3(677.2f, 1.0f, -1966f);
            _camera.Position = new Vector3(686f, 6.5f, -1952f);
            _camera.LookAt(focus);
        }
        else if (_options.Pose == "s23_hedge_crest")
        {
            // report 32 (205712): the trees chain crossing the rail at
            // (-1115.3, -392.8) - hedge vs line on the crest.
            var focus = new Vector3(-1115.3f, -6.5f, -392.8f);
            _camera.Position = focus + new Vector3(30f, 20f, 30f);
            _camera.LookAt(focus);
        }
        else if (_options.Pose == "f23_curve_1694")
        {
            // report 34: the smooth-path station curve / turnout at
            // (681.1, -1694) (Deltic yaw step 6.674 deg/frame here) - matched
            // ground 3/4 for the fix23 bent-track before/after.
            var focus = new Vector3(681.1f, 0.5f, -1694f);
            _camera.Position = focus + new Vector3(40f, 14f, 32f);
            _camera.LookAt(focus);
        }
        else if (_options.Pose == "f23_curve_1694_top")
        {
            _camera.Position = new Vector3(681.1f, 55f, -1694f);
            _camera.Pitch = -1.5f;
            _camera.Yaw = 0f;
        }
        else if (_options.Pose == "f23_skink")
        {
            // report 34: the largest non-fold chord kink on the route
            // (15.9 deg at 2.77 m/1.75 m) at (1041.9, -958.7) - the S-kink
            // the bent pieces must render as a curve.
            var focus = new Vector3(1041.9f, 1.0f, -958.7f);
            _camera.Position = focus + new Vector3(36f, 13f, 30f);
            _camera.LookAt(focus);
        }
        else if (_options.Pose == "f23_buffer")
        {
            // report 34: the rail buffer (676.7, -1961.9) where the trees
            // chain v0 wedge starts; ground view along the line.
            var focus = new Vector3(676.7f, 0.6f, -1961.9f);
            _camera.Position = focus + new Vector3(14f, 9f, 20f);
            _camera.LookAt(focus);
        }
        else if (_options.Pose == "f23_buffer_top")
        {
            _camera.Position = new Vector3(676.7f, 45f, -1961.9f);
            _camera.Pitch = -1.5f;
            _camera.Yaw = 0f;
        }
        else if (_options.Pose == "f23_chain34")
        {
            // report 34: the chain-34 start corner at (676.7, 0.30, -1977.1).
            var focus = new Vector3(676.7f, 0.5f, -1977.1f);
            _camera.Position = focus + new Vector3(14f, 9f, 20f);
            _camera.LookAt(focus);
        }
        else if (_options.Pose == "f23_fold")
        {
            // report 34: the station fold apex at (681.1, 0, -1880.8)
            // (duplicate-revision sliver, v2428 area).
            var focus = new Vector3(681.1f, 0.8f, -1880.8f);
            _camera.Position = focus + new Vector3(30f, 12f, 26f);
            _camera.LookAt(focus);
        }
        else if (_options.Pose == "f23_fold_top")
        {
            _camera.Position = new Vector3(681.1f, 50f, -1880.8f);
            _camera.Pitch = -1.5f;
            _camera.Yaw = 0f;
        }
        else if (_options.Pose == "f23_new3")
        {
            // report 34: a new3-matched view of the goods loop / fence-run
            // area (operator 205540 cluster) - same framing for the
            // before/after pair.
            var focus = new Vector3(673.5f, 0.8f, -345f);
            _camera.Position = new Vector3(690f, 7f, -290f);
            _camera.LookAt(focus);
        }
        else if (_options.Pose == "f23_slab")
        {
            // report 34: the floating road-paint slab at the yard crossing
            // (681.85, -1981.1) - operator 205557 angle from the north-east.
            var focus = new Vector3(681.5f, 0.2f, -1983.5f);
            _camera.Position = new Vector3(700f, 11f, -1952f);
            _camera.LookAt(focus);
        }
        else if (_options.Pose == "f23_slab2")
        {
            // report 34: operator 194244 angle over the field to the yard
            // crossing.
            var focus = new Vector3(681.5f, 0.2f, -1983.5f);
            _camera.Position = new Vector3(712f, 22f, -1948f);
            _camera.LookAt(focus);
        }
        else if (_options.Pose == "f23_wedge")
        {
            // report 34: the trees chain v0 wedge at the buffer - operator
            // 205707 angle from above the tree line.
            var focus = new Vector3(677.5f, 1.5f, -1961f);
            _camera.Position = new Vector3(696f, 16f, -1938f);
            _camera.LookAt(focus);
        }
        else if (_options.Pose == "f23_reversal_top")
        {
            // report 34: top-down over the out-and-back knot pair at
            // (-354, -2449): v2104->v2107 link (chain 14) + chain-50 strand
            // (v3677->v3680) - the Hermite overshoot-flick area.
            _camera.Position = new Vector3(-355f, 42f, -2448f);
            _camera.Pitch = -1.5f;
            _camera.Yaw = 0f;
        }
        else if (_options.Pose == "f23_chain34_top")
        {
            // report 34: top-down over the chain-34 first link
            // (676.85, -1976.1) -> (676.84, -1986.1): the 59 deg/m window.
            _camera.Position = new Vector3(677f, 42f, -1982f);
            _camera.Pitch = -1.5f;
            _camera.Yaw = 0f;
        }
        else if (_options.Pose == "fence_west")
        {
            // report 29: the rail buffer at (-75.8, -283.8) where the wood
            // fence chain runs on west - the chain the v10 Coal 37 drove up.
            var focus = new Vector3(-95f, 0f, -283.8f);
            _camera.Position = focus + new Vector3(18f, 16f, 34f);
            _camera.LookAt(focus);
        }
        else if (_options.Pose == "fence_station")
        {
            // report 29: the station fence chain north of the platform line
            // (v2364, 681.1 -1880.2) - the v10 auto through-route.
            var focus = new Vector3(681.1f, 0f, -1858f);
            _camera.Position = focus + new Vector3(-26f, 18f, 26f);
            _camera.LookAt(focus);
        }
        else if (_options.Pose == "train_deltic_side")
        {
            // report 29: consist side-on at the platform (Deltic).
            _camera.Position = new Vector3(711f, 7f, -1800f);
            _camera.LookAt(new Vector3(684.8f, 2f, -1800f));
        }
        else if (_options.Pose == "station")
        {
            // report 25: the station throat + yard from the south-east, the
            // operator screenshot angle (obs label Station_Points 681.9,1969.3).
            var focus = new Vector3(682f, 0f, -1880f);
            _camera.Position = new Vector3(618f, 58f, -2062f);
            _camera.LookAt(focus);
        }
        else if (_options.Pose == "station_lamps")
        {
            // report 25 lights: Tside_Station night-light strip (mesh
            // *station_nightlights*) along the platform at 673.8,-1800.
            var focus = new Vector3(673.8f, 2.4f, -1800f);
            _camera.Position = new Vector3(662f, 4.2f, -1790f);
            _camera.LookAt(focus);
        }
        else if (_options.Pose == "portal")
        {
            // report 16: decoded "Portal 1" frame on the stub track.
            var focus = new Vector3(-1195.6f, -12f, -1230.2f);
            _camera.Position = focus + new Vector3(38f, 22f, 38f);
            _camera.LookAt(focus);
        }
        else if (_options.Pose == "scenery" && _scene.SceneryPlacementCount > 0)
        {
            var placements = _scene.Assets.Placements;
            Vector3 centroid = Vector3.Zero;
            foreach (SceneryPlacementData p in placements)
                centroid += p.Position;
            centroid /= placements.Count;
            _camera.Position = centroid + new Vector3(220f, 180f, 220f);
            _camera.LookAt(centroid);
        }

        // TRACKTRUTH2: batch captures override the pose camera. The style
        // gallery first swaps the route's splines for the demo runs.
        if (_options.StyleGalleryDir is not null)
        {
            Directory.CreateDirectory(_options.StyleGalleryDir);
            List<SplineBuilder.StyleGalleryTile> tiles = _scene.BuildStyleGallery();
            foreach (SplineBuilder.StyleGalleryTile t in tiles)
                _shotList.Add((Path.Combine(_options.StyleGalleryDir,
                    $"tile_{t.Index:00}.png"), t.CamSpec));
            string index = System.Text.Json.JsonSerializer.Serialize(
                tiles.Select(t => new
                {
                    index = t.Index,
                    kuid = t.Kuid,
                    username = t.Username,
                    @class = t.Class,
                    cam = t.CamSpec,
                    origin = new[] { t.Origin.X, t.Origin.Y, t.Origin.Z },
                    runM = t.RunLength,
                    boxMin = new[] { t.BoxMin.X, t.BoxMin.Y, t.BoxMin.Z },
                    boxMax = new[] { t.BoxMax.X, t.BoxMax.Y, t.BoxMax.Z },
                    instances = t.Instances,
                    meshes = t.Meshes,
                }),
                new System.Text.Json.JsonSerializerOptions
                {
                    WriteIndented = true,
                });
            File.WriteAllText(Path.Combine(_options.StyleGalleryDir,
                "gallery_index.json"), index);
            Console.WriteLine($"style gallery: {tiles.Count} tiles -> " +
                              _options.StyleGalleryDir);
        }
        else if (_options.ShotsPath is not null)
        {
            foreach (string raw in File.ReadAllLines(_options.ShotsPath))
            {
                string line = raw.Trim();
                if (line.Length == 0 || line.StartsWith('#'))
                    continue;
                int bar = line.IndexOf('|');
                if (bar <= 0)
                    continue;
                _shotList.Add((line[..bar], line[(bar + 1)..]));
            }
            Console.WriteLine($"shots: {_shotList.Count} capture poses from " +
                              _options.ShotsPath);
        }
        else if (_options.CamSpec is not null)
        {
            _shotList.Add((_options.ShotPath ?? "shot.png", _options.CamSpec));
        }
        if (_shotList.Count > 0)
        {
            _shotIndex = 0;
            ApplyCam(_shotList[0].Spec);
        }
        else if (_options.ViewCameraSpec is not null)
            ApplyCam(_options.ViewCameraSpec);

        if (!_options.Hidden)
            CursorState = CursorState.Grabbed;
        if (_options.SimOnStart)
            ToggleSim();
        InitTurntableRuntime();
        if (_options.CrossingTestDir is not null)
            StartCrossingRun(_options.CrossingTestDir);
        StartPortalTest();

        SceneAssets a = _scene.Assets;
        string groundInfo = a.Ground is null
            ? "no ground splat (vertex colours)"
            : $"{a.Ground.Palette.Count} ground palette textures " +
              $"{_scene.GroundArray!.Width}x{_scene.GroundArray.Height} " +
              $"{Aniso.Max:F0}x aniso ({a.Counts.GroundVertices} vertex indices)";
        Console.WriteLine($"loaded map '{a.MapId}' ({a.MapName}): " +
                          $"{a.Terrain.Sections.Count} terrain sections, " +
                          $"{a.Terrain.VertexCount} verts, " +
                          $"{a.Terrain.Indices.Length / 3} tris, " +
                          $"{a.Meshes.Count} catalog meshes (" +
                          $"{a.Meshes.Sum(m => m.TriangleCount):N0} tris)/" +
                          $"{a.Placements.Count} placements, " +
                          $"{a.Materials.Count} materials, {a.Textures.Count} textures, " +
                          $"{a.Consists.Count} consists/" +
                          $"{a.Counts.ConsistVehicles} vehicles/" +
                          $"{_scene.ConsistPartCount} parts; {groundInfo}");
        Console.WriteLine($"splines: rail {a.Track.VertexCount} v/{a.Track.EdgeCount} e/" +
                          $"{a.Track.Junctions.Length} j ({a.Track.TotalLength:F0} m), " +
                          $"roads {a.Counts.RoadsVertices}/{a.Counts.RoadsEdges}/" +
                          $"{a.Counts.RoadsJunctions}, fences {a.Counts.FencesVertices}/" +
                          $"{a.Counts.FencesEdges}/{a.Counts.FencesJunctions}, wires " +
                          $"{a.Counts.WiresVertices}/{a.Counts.WiresEdges}/" +
                          $"{a.Counts.WiresJunctions}, trees {a.Counts.TreesVertices}/" +
                          $"{a.Counts.TreesEdges}/{a.Counts.TreesJunctions}; styles " +
                          $"{a.TrackStyles.Count}/{a.RoadStyles.Count}/{a.FenceStyles.Count}/" +
                          $"{a.WireStyles.Count}/{a.TreeStyles.Count}");
        SplineBuildStats ss = _scene.SplineStats;
        Console.WriteLine($"spline assets: {_scene.SplineInstanceCount} instances in " +
                          $"{_scene.SplineBatches.Count} draws - track {ss.TrackPieces} " +
                          $"({ss.BentTrackPieces} bent), road {ss.RoadPieces} " +
                          $"({ss.RoadConformedPieces} conformed), fence {ss.FencePieces}, " +
                          $"wire {ss.WirePieces}, trees {ss.TreePieces}");
        Console.WriteLine($"structures: bridges2 {_scene.BridgeCount} spans/" +
                          $"{ss.BridgeModules} modules " +
                          $"({ss.BridgeStoneSpans} stone/{ss.BridgeSteelSpans} steel), " +
                          $"road bridge {ss.RoadBridgeModules} modules, " +
                          $"legacy fallback {_scene.LegacyFallbackCount} spans/" +
                          $"{_scene.BridgeTriangleCount} tris, " +
                          $"portals {a.Portals.Count}/{_scene.PortalTriangleCount} tris");
        Console.WriteLine($"corridor: {ss.CorridorLegit} crossings kept, " +
                          $"{ss.CorridorEndKeep} stub/platform kept, " +
                          $"{ss.CorridorOverhead} overhead kept, " +
                          $"{ss.CorridorClipped} clipped, {ss.CorridorDropped} dropped; " +
                          $"bent-road audit {ss.CorridorBentChecked} pieces, " +
                          $"{ss.CorridorBentInside} inside the corridor");
        foreach (string note in ss.Notes)
            Console.WriteLine($"  note: {note}");
        foreach (string span in ss.SpanLog)
            Console.WriteLine($"  span: {span}");
    }

    /// <summary>report 33: start the GSL VM sidecar and bind lamp anchors.
    /// On any failure the engine keeps the exact v13 signal behaviour.</summary>
    /// <summary>Report 58: switch to another registered map at runtime. The
    /// scene, consist poses and VM bindings belong to the selected map; train
    /// sim state is rebuilt on the new track network.</summary>
    private void SwitchMap(string mapId)
    {
        DebugLog.Map=mapId;
        if (_scene is null)
            return;
        _trainAudio?.Reset();
        StopOriginalCabSounds();
        _audio?.StopAll();
        SaveTurntables();
        _portalDepth.Clear();
        _portalEntered.Clear();
        _crossingRun = null;
        _crossingBells.Clear();
        _bellOn = false;
        if (_gslHost is not null)
        {
            string? saved = _gslHost.SaveStatics();
            if (saved is not null && _vmStaticsPath is not null)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(_vmStaticsPath))!);
                File.WriteAllText(_vmStaticsPath, saved);
            }
            _gslHost?.DisposeCompiledRules();
            _gslHost?.DisposeCompiledAi();
            _gslHost?.DisposeCompiledSessions();
            _gslHost?.DisposeCompiledTriggers();
            _compiledTriggerHost83 = null;
            _gslHost.Dispose();
            _gslHost = null;
        }
        StopScenerySounds();
        // The normal native world belongs to this sim; the map switch ends its lifetime.
        _scene.UnbindVehicleAnimations();
        _nativeSession?.Dispose();
        _nativeSession = null;
        _nativeRefusal = null;
        _sim = null;
        _network = null;
        _lampDraws.Clear();
        _lastCrossing.Clear();
        _crossingLoops.Clear();
        _lastSignalState.Clear();
        _gslState.Sim = null;
        _scene.Dispose();
        _scene = new Scene(AssetLoader.Load(_options.AssetsDir, mapId, false, UserSessionSourceCoordinator93.StateRoot(_options.StateDir)),
            _options.LegacyBridges, _options.Fix22, _options.Fix23,
            _options.Fix24);
        InitJunctionOverlay();
        _consistIndex = _scene.Consists.Count > 0
            ? Math.Clamp(_consistIndex, 0, _scene.Consists.Count - 1) : 0;
        _camera = new Camera(_scene.TerrainCentre + new Vector3(900f, 760f, 900f),
            0f, -0.5f) { Near = _options.CameraNear, Far = _options.CameraFar };
        _camera.LookAt(_scene.TerrainCentre);
        _cameraService.Adopt(_camera);
        ResetFreeCameraState();
        InitTurntableRuntime();
        if (_options.Vm)
            StartGslHost();
        RefreshTrainHorns();
        RefreshDebugRoute();
        Console.WriteLine($"map: switched to '{_scene.Assets.MapId}' " +
                          $"({_scene.Assets.MapName}): " +
                          $"{_scene.Assets.Counts.TrackVertices} track verts, " +
                          $"{_scene.Assets.Placements.Count} scenery placements, " +
                          $"{_scene.Assets.Consists.Count} consists");
    }

    private void StartGslHost()
    {
        if (_scene is null)
            return;
        string assetsDir = DriverSourceAssetsRoot93;
        bool direct=CompiledGameplayBackend83.Requested;
        string? sidecar=direct?null:_options.VmSidecarPath??RuntimePaths.Sidecar(assetsDir);
        string mapDir = Path.Combine(assetsDir, "maps", _scene.Assets.MapId);
        string bridge=direct?RuntimePaths.CompiledBridge83(assetsDir):RuntimePaths.Bridge(sidecar!);
        _vmStaticsPath = _options.VmStaticsPath ??
            Path.Combine(PlayerDataLayout98.Cache(_options.StateDir, "vm_host"), "states", _scene.Assets.MapId,
                Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(
                    File.ReadAllBytes(Path.Combine(mapDir, "manifest.json"))))[..16], "vm_statics.json");
        string logPath = _options.VmLogPath ??
            Path.Combine(_options.LogDir ?? PlayerDataLayout98.Logs(_options.StateDir), "engine_host.log");
        // A fresh drive starts fresh. Full checkpoints require the matching
        // engine save, restored explicitly through the session menu.
        using var legacyBootstrap83 = direct ? PrepareLegacyHostBootstrapScope83(_browserPendingRestore) : null;
        _gslHost = direct
            ? StartCoordinatedUserHost93(mapDir,bridge,_options.VmFrameRate,logPath,InitialSourceDriverUiContext83())
                ??GslHost.StartInProcess83(mapDir,bridge,_options.VmFrameRate,logPath,
                    GameplayAchievementStorePath83,InitialSourceDriverUiContext83())
            : GslHost.TryStart(sidecar!, mapDir, bridge, _options.ShellMode ? null : _vmStaticsPath,
                _options.VmFrameRate, logPath,GameplayAchievementStorePath83,InitialSourceDriverUiContext83());
        if(direct)CompiledGameplayBackend83.VerifyNormalHost119(_gslHost?.IsInProcess83==true);
        if(_gslHost is not null)_gslHost.SourceDriverContextExpected83=_sourceDriverContext83;
        if (_gslHost is null)
        {
            Console.WriteLine("gsl-vm: unavailable - v13 signal behaviour");
            return;
        }
        _gslHost.ClassicHtmlStateDirectory98 = _options.StateDir;
        _gslHost.NativeWorldService=ApplyNativeWorldService;
        // M3.2 compiled horn mapping: the window audio owner supplies the per-car horn id
        // (SND-04 resolver); the compiled owner only runs when explicitly opted in.
        _gslHost.CompiledHornResolver = car =>
            _audio?.ResolveHornForTraincar(car.Spec?.Traincar ?? "");
        // M3.2a: bind the compiled command effect owners (inert unless the opt-in is set).
        BindCompiledCommandEffects();
        int anchors = _scene.BindSignalLamps(_gslHost.Signals);
        _gslHost.Turntables = _scene.Turntables;
        int br4 = _gslHost.Signals.Count(s => s.Kuid == "-1:575");
        Console.WriteLine($"gsl-vm: {_gslHost.Signals.Count} route signals " +
                          $"bound ({br4} Signal_BR_4), " +
                          $"{_gslHost.RouteObjects.Count} route objects " +
                          $"registered, {anchors} lamp anchors; " +
                          $"{_gslHost.Stalls} stalls, {_gslHost.Status}");
    }

    private static string FindSidecarPath(string jaLab)
    {
        var candidates = new List<string>
        {
            Path.Combine(AppContext.BaseDirectory, "..", "..", "..", "..",
                "ja-lab", "vm", "gsl_host.py"),
            Path.Combine(Directory.GetCurrentDirectory(), "..", "ja-lab",
                "vm", "gsl_host.py"),
            Path.Combine(Directory.GetCurrentDirectory(), "ja-lab", "vm",
                "gsl_host.py"),
            Path.Combine(jaLab, "vm", "gsl_host.py"),
        };
        foreach (string candidate in candidates)
        {
            string full = Path.GetFullPath(candidate);
            if (File.Exists(full))
                return full;
        }
        return Path.GetFullPath(candidates[0]);
    }

    /// <summary>Debug (--dumpplacements): CSV of every spline/bridge instance,
    /// one row per batched mesh placement, for numeric cross-checks.</summary>
    private static void DumpPlacements(Scene scene, string path)
    {
        using var w = new StreamWriter(path);
        w.WriteLine("mesh,material,x,y,z,yaw_deg");
        foreach (SceneryBatch b in scene.SplineBatches)
        {
            foreach (Matrix4 m in b.Models)
            {
                float yaw = MathF.Atan2(m.M13, m.M11) * (180f / MathF.PI);
                w.WriteLine($"{b.MeshName},{b.Material.Name}," +
                            $"{m.M41:F2},{m.M42:F2},{m.M43:F2},{yaw:F1}");
            }
        }
        Console.WriteLine($"placements dumped: {path}");
    }

    private void TeleportToConsist()
    {
        if (_scene is not { Consists.Count: > 0 } || _camera is null)
            return;
        Vector3 anchor=ActiveShellTrain()?.FrontPosition??_scene.Consists[Math.Clamp(_consistIndex,0,_scene.Consists.Count-1)].Anchor;
        _camera.TeleportTo(anchor, new Vector3(-18f, 9f, -18f));
    }

    /// <summary>G: build the native network/trains (first time) or restore the
    /// exported rakes and return to the viewer.</summary>
    /// <summary>Seed the identity pool from the map's session id artifact on a first
    /// run. A map without the artifact keeps the pool unbound, so composition refuses
    /// with the floor producer named: a scene whose retained session sources are
    /// absent must not inherit a fabricated floor, because ids the pool hands out
    /// above it would be unverifiable against history. Continuation saves restore
    /// through LoadShellSession instead, which validates the saved set.</summary>
    private void SeedIdentityPoolFromArtifact()
    {
        if (_sim is null || _sim.IdentityPool is not null)
            return;
        if(_scene!.Assets.AuthoredSession is {} selected)
        {
            _sim.BindIdentityPool(new NativeObjectIdentityAllocator(checked(selected.IdentityCeiling+1)));
            return;
        }
        var routeOnly = _scene.Assets.RouteQuickDrive115;
        if (routeOnly is not null && (_scene.Assets.ClassicFreeDrive98 is not null ||
            _scene.Assets.MapId == NativeRouteContent111.Rosworth ||
            _scene.Assets.MapId == NorthbayFreeDrive98.MapId && routeOnly.RouteKuid == NorthbayFreeDrive98.MapKuid))
        {
            uint floor=NativeRouteIdentityFloor922.FromSource(_scene.Assets);
            _sim.BindIdentityPool(new NativeObjectIdentityAllocator(checked(floor+1)));
            Console.WriteLine($"identity: route-only pool seeded above verified source record ceiling {floor}; no authored profile claimed");
            return;
        }
        string mapDir = Path.Combine(_options.AssetsDir, "maps", _scene!.Assets.MapId);
        string path = Path.Combine(mapDir, "native_session_ids.json");
        if (!File.Exists(path))
        {
            Console.WriteLine($"identity: no session id artifact for '{_scene.Assets.MapId}' - " +
                              "the pool stays unbound until the floor producer exists");
            return;
        }
        try
        {
            using var doc = System.Text.Json.JsonDocument.Parse(File.ReadAllText(path));
            if (!doc.RootElement.TryGetProperty("sessionCeiling", out var ceiling) ||
                ceiling.ValueKind != System.Text.Json.JsonValueKind.Number)
                throw new InvalidDataException("identity artifact has no sessionCeiling");
            uint floor = ceiling.GetUInt32();
            if (floor == 0)
                throw new InvalidDataException("identity artifact records an empty session");
            _sim.BindIdentityPool(new NativeObjectIdentityAllocator(floor + 1));
            Console.WriteLine($"identity: pool seeded above the session ceiling {floor}");
        }
        catch (Exception e)
        {
            Console.WriteLine("identity: seed refused - " + e.Message);
            DebugLog.Add(DebugSeverity.Error, "identity-seed", e.Message);
        }
    }

    /// <summary>Start the one normal-session native composition for the current sim, through
    /// the same entry point the shell launch and the headless acceptance use. A composition
    /// that refuses by name leaves the session on the application mover and records the
    /// named reason; it never crashes the ordinary session launch.</summary>
    private void StartNativeNormalWorld(NativeNormalSessionOrigin origin,SnapshotNativeContinuation? restored=null) =>
        StartNativeNormalWorldWithSceneryProof98(origin,restored,null);

    private void StartNativeNormalWorldWithSceneryProof98(NativeNormalSessionOrigin origin,SnapshotNativeContinuation? restored,
        ClassicStaticScenerySaveCompatibility98.Proof? sceneryAppend)
    {
        if(_sim is null||_scene is null)
            return;
        if(!_sim.DriverCommandAssets.Initialized)
            _sim.DriverCommandAssets.InitializeScene115(_scene.Assets);
        if(_nativeSession is not null&&ReferenceEquals(_nativeSession.World,_sim))
        {
            // One composition per session: a viewer toggle reuses the installed world.
            return;
        }
        // Publish the camera service BEFORE the native world is composed so the
        // decoded world+0x20 owner this session binds reads the current live camera
        // from its first frame (a restored camera is written just before this call).
        if(_gslHost is{IsInProcess83:true})
            _sim.BindIndustrySource83(Path.Combine(DriverSourceAssetsRoot93,"maps",_scene.Assets.MapId));
        PublishCameraOwner();
        var host = new NativeNormalSessionHost
        {
            Paused=()=>ShellActive&&_shellState==ShellStateKind.Paused,
            // The loaded VM host's own route signals; an unavailable host publishes a real
            // empty signal list and the absent VM producer is named below.
            Signals=_gslHost is {Available:true}? _gslHost.Signals : Array.Empty<GslSignalInfo>(),
            SignalRuntime=_gslHost is {Available:true}?_gslHost:null,
            BellOn=train=>_gslHost is{IsInProcess83:true} directBell
                ?(byte)(directBell.InProcessBellState83(train.NativeIdentity)?1:0)
                :(byte)(_bellOn&&ReferenceEquals(ActiveShellTrain(),train)?1:0),
            MemberBellOn83=car=>_gslHost is{IsInProcess83:true} bellHost&&_sim is{}bellWorld
                ?(byte)(bellHost.InProcessBellState83(bellWorld.NativeManagerIdentityOf(car))?1:0):(byte)0,
            AudioEnabled=()=>_audio is {Enabled:true},
            AudioClock=()=>_clock,
            PlaySlack=PlayNativeSlackSound,
            // I5: the session binds ONE NativeAudioSeam over this real AudioEngine; the
            // window then routes H through the seam and sets the legacy suppression mask.
            Audio=BuildNativeAudioHost(),
            // member+0xb24: the held horn input for the active consist only. The native
            // step-11 gate is manager+0x193 OR this value, so one manager starts one horn.
            HornValue=NativeHornValue,
            ResetEngineSound=car=>
            {
                // Ramping playback is per Train in this desktop mixer. A
                // released/split member still names its source Train here.
                var train=_sim.Trains.FirstOrDefault(t=>t.Vehicles.Contains(car))??
                    _sim.ActiveCloneManagers.FirstOrDefault(c=>c.Members.Contains(car))?.Source;
                if(train is not null)_trainAudio?.ResetEngine(train);
            },
            DriverCamera=NativeDriverCameraOwner,
            // The loaded scene is the rendered actor sink: the readback publishes the native
            // per-car body/bogie actor transforms through it every native frame.
            ActorSink=_scene,
        };
        try
        {
            _nativeSession=NativeNormalSession.Start(new NativeNormalSessionRequest
            {
                World=_sim,Assets=_scene.Assets,Host=host,Origin=origin,Restored=restored,SceneryAppend98=sceneryAppend,
            });
            _sim.NativeCabHornQuery=car=>car.NativeHornDemand;
            _sim.NativeCabHornSetter=(car,value)=>
            {
                if(!_sim.SetNativeHornDemand(car,value))
                    throw new InvalidDataException("Cab horn has no live per-vehicle native owner.");
            };
            if(_gslHost is {} triggerHost)
            {
                triggerHost.NativeTriggerEvents=_nativeSession.TrackTriggers;
                triggerHost.NativeTriggerIdentityKey=NativeTriggerIdentityKeys();
                triggerHost.NativePostedRouter=_sim.SourcePostedRouter;
                triggerHost.NativePostedIdentityKey=NativeTriggerIdentityKeys();
            }
            if(_nativeSession.Junctions is { } audiblePoints)
                audiblePoints.PositionChanged+=PlayCommittedJunctionSound;
            _sim.BindQuickDrivePublication(plan=>_scene.PrepareQuickDriveActors(
                plan.Origin.SourceConsistIndex,plan.Train.Name,plan.Train.Vehicles));
            _sim.BindQuickDriveRetirement(_scene.PrepareQuickDriveRetireActors);
            _scene.BindVehicleAnimations(_sim);
            _nativeRefusal=null;
            _driverNotice="Native world installed: "+
                $"{_nativeSession.VehicleCount} vehicles, "+$"{_nativeSession.SignalScheduleCount} signals";
        }
        catch(Exception e) when(e is NotSupportedException or InvalidOperationException
            or InvalidDataException)
        {
            _nativeSession?.Dispose();_nativeSession=null;
            if(_gslHost is {} triggerHost)
            {
                triggerHost.NativeTriggerEvents=null;
                triggerHost.NativeTriggerIdentityKey=null;
                triggerHost.NativePostedRouter=null;
                triggerHost.NativePostedIdentityKey=null;
            }
            _nativeRefusal=e.GetType().Name+": "+e.Message;
            Console.WriteLine("native-world: REFUSED - "+_nativeRefusal);
            DebugLog.Add(DebugSeverity.Error,"native-world","refused: "+e.Message);
            _driverNotice="Native world refused: "+e.Message;
        }
        if(RequireCurrentUserPlan93()&&_nativeSession is not{Suspended:false})
            throw new InvalidOperationException("User session native world was not installed: "+
                (_nativeRefusal??"The actual source world is absent or suspended."));
        if(_nativeSession is {Suspended:false})
        {
            ConsumeUserHeightNative93(origin,restored);
            if(_gslHost is{IsInProcess83:true} directHost)
            {
                directHost.BindNativeWorld(_sim);
                if(directHost.UserSessionRestoreAwaitingNative93)
                    directHost.CompleteRestoredUserNative93(_sim);
                else if(directHost.UserSessionAwaitingNative93)
                    directHost.CompleteUserSessionNative93(_sim);
                BindCompiledPresentation83(directHost);
                _sim.BindIndustryIdentityOwner83(_nativeSession.ObjectIdentities);
                directHost.InitializeInProcessIndustries83();
                if (_scene is { } scene && _sim?.IndustrySource83?.Industries.Any(row => row.NorthbayWaterFilling98) == true)
                    scene.IndustryRuntimeProvider922 = directHost.IndustryRuntimeFor922;
            }
            InitScenerySounds();
        }
    }

    /// <summary>The decoded coupler-slack trigger's listener: the window's real AudioEngine
    /// plays the extracted fx_slack0..2 clip, and every trigger is recorded as session
    /// evidence. A missing clip is an explicit stub, not silence.</summary>
    private void PlayNativeSlackSound(TrainVehicle car,int variant)
    {
        string id="fx_slack"+variant;
        if(_audio is null)
        {
            _audioStubs.Add(id+": no audio host");
            return;
        }
        if(!_audio.HasSound(id))
        {
            _audio.Stub(id,"no extracted slack clip in the sound manifest");
            return;
        }
        _audio.Play(id,_network?.PositionAt(car.Pose),NativeProductionAudio.SlackGain,
            voiceClass:AudioEngine.VoiceClass.Event,
            referenceDistance:NativeProductionAudio.SlackReferenceDistance,
            maxDistance:NativeProductionAudio.SlackMaximumDistance,
            pitch:NativeProductionAudio.SlackPitch,absoluteGain:true);
    }

    private readonly List<string> _audioStubs = new();

    /// <summary>The window's held horn input for the native seam (member+0xb24 producer).
    /// It is only meaningful while the seam is bound; the native step-11 gate is the manager
    /// pulse OR this value, so the H key and the native scheduler share one horn voice.</summary>
    private bool _nativeHornRequested;
    private TrainVehicle? _nativeHeldHornCar;

    /// <summary>The installed session's one native audio owner, or null when the native
    /// world is absent/suspended. The window routes its H input and the legacy suppression
    /// mask through this owner; no second AudioEngine backend exists.</summary>
    private NativeProductionAudio? NativeAudioOwner =>
        _nativeSession is { Suspended: false, Audio.IsBound: true } session
            ? session.Audio : null;

    /// <summary>One HornSoundSpec kuid join for the session's seam: the car's own traincar
    /// kuid through horn_mapping (traincar_horn), then the consist's locomotive mapping
    /// (exactly the same consist join the legacy path uses; never a generic horn).</summary>
    private NativeAudioHost? BuildNativeAudioHost()
    {
        if (_audio is null) return null;
        AudioEngine audio = _audio;
        return new NativeAudioHost
        {
            Engine = audio,
            ResolveHorn = car => ResolvePhysicalHorn98(audio,car),
            CarPosition = car => _network is null
                ? Vector3.Zero : _network.PositionAt(car.Pose),
            CarBodyFrame = car => _scene is {} scene&&scene.TryVehicleBodyFrame(
                car.SourceConsistIndex,car.SourceVehicleIndex,out var frame)?frame.Model:
                throw new InvalidOperationException("Original steam sound attachment has no current vehicle body frame."),
            ClearHornPulse = train =>
                train.Physics.EngineControls.Graph.State.Pulse = 0,
        };
    }

    private static string? ResolvePhysicalHorn98(AudioEngine audio,TrainVehicle car)
        => audio.ResolveHornForTraincar(car.Spec?.Traincar ?? car.SourceTraincarKuid ?? "");

    private Train? TrainOfVehicle(TrainVehicle car)
    {
        if (_sim is null) return null;
        foreach (Train train in _sim.Trains)
            if (train.Vehicles.Contains(car)) return train;
        return null;
    }

    /// <summary>Read the actual per-vehicle store, also written by compiled cab scripts.</summary>
    private float NativeHornValue(TrainVehicle car) => car.NativeHornDemand;

    private void ToggleSim()
    {        if (_scene is null)
            return;
        _portalDepth.Clear();
        _portalEntered.Clear();

        if (_sim is not null)
        {
            _sim = null;
            _network = null;
            _trainAudio?.Reset();
            for (int i = 0; i < _scene.Consists.Count; i++)
                _scene.ResetConsistPoses(i);
            Console.WriteLine("sim: OFF - viewer poses restored");
            return;
        }
        try
        {
            List<ResolvedConsist> resolved = ConsistLayout.Resolve(
                _scene.Assets.Consists, _scene.Assets.Meshes);
            _sim = _scene.ViewerSim ?? TrainSim.Build(_scene.Network, resolved);
            SeedIdentityPoolFromArtifact();
            _network = _sim.Network;
            StartNativeNormalWorld(NativeNormalSessionOrigin.Fresh);
            Console.WriteLine($"sim: ON - {_sim.Trains.Count} trains bound to the " +
                              $"track network ({_network.VertexCount} v / " +
                              $"{_network.EdgeCount} e)");
            foreach (Train train in _sim.Trains)
                Console.WriteLine(
                    $"  {train.Name}: {train.Vehicles.Count} vehicles, " +
                    $"projection {train.BindProjectionError * 1000:F2} mm, " +
                    $"limit-to-limit reconstruction " +
                    $"{train.BindReconstructionError * 1000:F2} mm");
        }
        catch (Exception e)
        {
            Console.Error.WriteLine("sim: bind failed, staying in viewer");
            Console.Error.WriteLine(e);
            _sim = null;
            _network = null;
        }
    }

    /// <summary>
    /// The one junction-switch consumer used by keyboard J, the QuickDrive
    /// button and the junction overlay UI (J01). Refusals return the real
    /// reason and leave the switch state untouched; the same
    /// TrackNetwork.ToggleJunction store is used by the VM lever sync, so
    /// keyboard/HUD/VM read back the same switch state.
    /// </summary>
    private bool ToggleJunctionSwitch(int vertex, int incomingEdge,
        out string reason)
    {
        reason = "";
        if(ContinuousMapUsesPlanarInput93&&!DriverMapVisible)
        {reason="Planar camera transition owns this input.";return false;}
        if (_network is null || _sim is null)
        {
            reason = "no live track network";
            return false;
        }
        if (vertex < 0 || vertex >= _network.VertexCount ||
            !_network.IsSwitch(vertex))
        {
            reason = "selected vertex is not a junction";
            return false;
        }
        ReadOnlySpan<int> incident = _network.IncidentEdges(vertex);
        if (incomingEdge < 0 || !incident.Contains(incomingEdge))
        {
            reason = "incoming edge is not incident to the junction";
            return false;
        }
        if (_network.Branches(vertex, incomingEdge).Count == 0)
        {
            reason = "junction has no forward branch";
            return false;
        }
        if (_network.JunctionController is { } pointOwner)
        {
            bool accepted=pointOwner.TryCycle(vertex, _sim, out reason);
            if(accepted)_gslHost?.NotePlayerJunctionChange(vertex);
            return accepted;
        }
        if (_sim.IsVertexLockedByCurrentMembers93(vertex))
        {
            reason = $"{_network.JunctionLabel(vertex)} locked by a train " +
                     "(occupancy interlock)";
            return false;
        }
        _network.ToggleJunction(vertex, incomingEdge);
        reason = $"{_network.JunctionLabel(vertex)} -> " +
                 _network.SwitchLabel(vertex, incomingEdge);
        return true;
    }

    private bool ToggleNextJunction(Train? train, out string reason)
    {
        reason = "";
        if (_network is null || _sim is null)
        {
            reason = "no live track network";
            return false;
        }
        if (train is not { Consumed: false, Vehicles.Count: > 0 } || !_sim.Trains.Contains(train))
        {
            reason = "no live train selected";
            return false;
        }
        float distance = train.NextJunctionDistance(out int vertex,
            out int incomingEdge);
        if (vertex < 0 || float.IsInfinity(distance))
        {
            reason = "no junction ahead";
            return false;
        }
        if (!ToggleJunctionSwitch(vertex, incomingEdge, out string result))
        {
            reason = result;
            return false;
        }
        reason = $"{result} ({distance:F0} m ahead)";
        return true;
    }

    private void ToggleNextJunction(Train? train)
    {
        bool ok = ToggleNextJunction(train, out string reason);
        Console.WriteLine($"J: {(ok ? reason : "refused: " + reason)}");
        if (ShellActive)
        {
            _driverNotice = ok ? reason : "Junction refused: " + reason;
            DebugLog.Add(ok ? DebugSeverity.Info : DebugSeverity.Warning,
                "junction", reason);
        }
    }

    // ------------------------------------------------------- report 50 wiring

    /// <summary>The active sim train's feed id (index in TrainSim.Trains).</summary>
    private int ActiveTrainId => HasSelectedNativeRouteManager?SelectedNativeRouteWireId:_sim is not { Trains.Count: > 0 } ? 0 :
        Math.Clamp(_consistIndex, 0, _sim.Trains.Count - 1);

    // ------------------------------------------------ report 72 A01 horns
    /// <summary>Per-consist horn sound id resolved from horn_mapping (indexed
    /// like Scene.Consists / TrainSim.Trains).</summary>
    private string?[] _trainHorns = Array.Empty<string?>();
    private bool _hornHeldActive;

    /// <summary>Resolve every consist's original horn from the mapping: exact
    /// consist name first, then the first vehicle name that maps, else null
    /// (wagon-only rake - never a generic horn).</summary>
    private void RefreshTrainHorns()
    {
        List<ConsistInfo>? consists = _scene?.Assets.Consists;
        _trainHorns = _sim is not null?_sim.Trains.Select(t=>_audio?.ResolveHorn(t.Name,t.Vehicles.Select(v=>v.Name).ToArray())).ToArray():consists is null || consists.Count == 0
            ? Array.Empty<string?>()
            : consists.Select(c => _audio?.ResolveHorn(c.Name,
                c.Vehicles.Select(v => v.Name).ToList())).ToArray();
        _gslState.TrainHorns = _trainHorns;
        if (_audio is not null)
        {
            _trainAudio ??= new TrainAudioSystem(_audio);
            if (_sim is not null)
                _trainAudio.Prewarm(_sim);
        }
        int resolved = _trainHorns.Count(h => h is not null);
        if (_audio is { HornMappingLoaded: true })
            Console.WriteLine($"horn-map: {resolved}/{_trainHorns.Length} " +
                $"consists have an original horn, " +
                $"{_trainHorns.Where(h => h is not null).Distinct().Count()} " +
                "distinct horns");
    }

    private string? ActiveHornId(Train train)
    {
        if(_audio is null)return null;
        TrainVehicle? car=PlayerHornVehicle(train);
        return car is null?null:ResolvePhysicalHorn98(_audio,car)??
            (NativeAudioOwner is null?_audio.ResolveHorn(car.Name,new[]{car.Name}):null);
    }

    private TrainVehicle? PlayerHornVehicle(Train train)
    {
        if(_audio is null)return null;
        IEnumerable<TrainVehicle> cars=train.FrontVehicleIndex==0?train.Vehicles:train.Vehicles.AsEnumerable().Reverse();
        var car=cars.FirstOrDefault(candidate=>ResolvePhysicalHorn98(_audio,candidate) is not null);
        if (car is not null || NativeAudioOwner is not null) return car;
        return cars.FirstOrDefault(candidate=>
            _audio.ResolveHornForVehicle(candidate.Name) is not null ||
            _audio.ResolveHorn(candidate.Name,new[]{candidate.Name}) is not null);
    }

    private Vector3 HornPosition(Train train) => _network is null
        ? Vector3.Zero : PlayerHornVehicle(train) is {} car?_network.PositionAt(car.Pose):train.FrontPosition;

    /// <summary>H down / HUD horn press: one audio path for both inputs. With the native
    /// audio seam installed this is the seam's start on the one existing
    /// <c>horn:player</c> AudioEngine instance (the native 0x53f088 step sees
    /// member+0xb24=1 and its own start is the same instance, so it is a no-op); otherwise
    /// it is the unchanged legacy path. A one-shot hornsound plays once either way.</summary>
    private void HornDown(Train train)
    {
        if (_audio is null)
            return;
        if (NativeAudioOwner is { } native)
        {
            // _hornHeldActive belongs to the live keyboard/HUD poll in Update: setting it
            // from this scenario-callable path would make the poll immediately release the
            // horn. The seam request is the native-side state.
            _nativeHornRequested = true;
            TrainVehicle? car = PlayerHornVehicle(train);
            if(_nativeHeldHornCar is {} previous&&!ReferenceEquals(previous,car))
                _sim?.SetNativeHornDemand(previous,0);
            _nativeHeldHornCar=car;
            if (car is not null && !(_sim?.SetNativeHornDemand(car,1f)??false))
                Console.WriteLine($"horn: {train.Name} has no original horn (native seam)");
            return;
        }
        _nativeHornRequested = false;
        string? id = ActiveHornId(train);
        if (id is null)
        {
            _audio.Stub("horn:" + train.Name, _audio.HornMappingLoaded
                ? "no hornsound dependency for this consist's vehicles"
                : "no horn mapping and no manifest horn");
            Console.WriteLine($"horn: {train.Name} has no original horn " +
                "(wagon-only rake or unmapped locomotive)");
            return;
        }
        _audio.StartHorn(id, HornPosition(train), 1f, "horn:player", train.Name);
    }

    private void HornUp(bool immediate = false)
    {
        if (NativeAudioOwner is { } native)
        {
            _nativeHornRequested = false;
            _hornHeldActive = false;
            if(_nativeHeldHornCar is {} held)
            {
                _sim?.SetNativeHornDemand(held,0f);
                if(immediate)native.ReleaseHorn(held,immediate:true);
            }
            _nativeHeldHornCar=null;
            if(immediate)native.ReleaseHorn(immediate:true);
            return;
        }
        _nativeHornRequested = false;
        _audio?.ReleaseHorn("horn:player",immediate);
    }

    /// <summary>One-shot self-contained blast for script/AI and widget paths.</summary>
    private void HornBlast(Train train, float seconds = 2.0f)
    {
        if (_audio is null)
            return;
        string? id = ActiveHornId(train);
        if (id is null)
        {
            _audio.Stub("horn:" + train.Name,
                "no original horn for this consist");
            return;
        }
        _audio.PlayHornBlast(id, HornPosition(train), 1f, seconds,
            train.Name);
    }

    /// <summary>N: bell toggle through Train::SetBellState when the VM is
    /// live, else the looped guard-bell sample directly.</summary>
    private void ToggleBell(Train train)
    {
        if(_gslHost is{IsInProcess83:true} direct)
        {
            SetCompiledBellEffect(train,!direct.InProcessBellState83(train.NativeIdentity));
            return;
        }
        _bellOn = !_bellOn;
        Console.WriteLine($"N: {train.Name} bell {(_bellOn ? "on" : "off")}");
        if (_gslHost is { Available: true })
        {
            _gslHost.Bell(ActiveTrainId, _bellOn);
            return;
        }
        if (_audio is null)
            return;
        if (_bellOn)
        {
            Vector3 pos = _network is null
                ? Vector3.Zero : _network.PositionAt(train.Vehicles[0].Pose);
            _audio.Play("bell_guard", pos, 1f, loop: true,
                voiceClass: AudioEngine.VoiceClass.Critical);
        }
        else
        {
            _audio.Stop("bell_guard");
        }
    }

    /// <summary>After each Poll: host sounds -> OpenAL, lever/switch sync,
    /// crossing bell + barrier animation, script-issued train controls and
    /// signal-sound stubs.</summary>
    private void ProcessGsl()
    {
        PrepareSourceMiscTools83();
        if (_gslHost is null)
            return;
        ProcessSourceScenarioLifecycle83();
        if (_audio is not null)
            foreach (GslSoundEvent ev in _gslHost.DrainSounds())
            {
                if(ev.EventKind=="sound-script")
                {
                    if(_vehicleSoundScripts?.Event(ev)!=true&&_sceneryAudio?.Event(ev)!=true)
                        _audio.OriginalSampleMissing("sound-script:"+ev.AssetKuid+":"+ev.Name);
                    continue;
                }
                if (ev.Stop)
                    _audio.Stop(ev.Name);
                else if (_audio.IsHornSound(ev.Name))
                    // report 72 A01: script/AI Train::SoundHorn carries the
                    // per-train horn id; a blast is bounded so AI horns cannot
                    // leave a stuck loop.
                    _audio.PlayHornBlast(ev.Name, ev.Position, ev.Gain,
                        ev.Loop ? 3.0f : 2.0f);
                else
                    _audio.Play(ev.Name, ev.Position, ev.Gain, ev.Loop);
            }
        // Lever rows are getter telemetry. Only explicit VM setter events may write points.
        if(_gslHost.LeversGeneration!=_lastLeverGeneration)
            _lastLeverGeneration=_gslHost.LeversGeneration;
        ApplyLeverDirections();
        if (_gslHost.CrossingsGeneration != _lastCrossingGeneration)
        {
            _lastCrossingGeneration = _gslHost.CrossingsGeneration;
            ApplyCrossings();
        }
        ApplyCrossingVisuals();
        UpdateClassicRoadTraffic98();
        ApplyTrainControls();
        CheckSignalSounds();
    }

    /// <summary>Round 55: adopt the VM's script-issued train controls
    /// (SetDCCThrottle / headlight / autopilot target) onto the real trains.</summary>
    private void ApplyTrainControls()
    {
        if (_gslHost is null || _sim is null || _network is null)
            return;
        foreach (var command in _gslHost.DrainVehicleCommands())
            _sim.ApplyVehicleCommand(command);
        foreach (GslTrainControl control in _gslHost.Controls)
        {
            if(control.NativeIdentity is uint identity)
            {
                if(!_sim.TryApplyQuickDriveNativeControl(identity,control,out string reason))
                    DebugLog.Add(DebugSeverity.Warning,"native-control-identity",reason);
                continue;
            }
            if(control.Index>=_sim.Trains.Count)continue;
            if (control.Index < 0)
                continue;
            _sim.Trains[control.Index].ApplyVmControl(control, _network);
        }
    }

    /// <summary>Round 55: every frame, drive the placed crossing barriers from
    /// the VM-decided state (0 open / 1 closed) through the source KIN frames.
    /// Duplicate mesh registrations share one physical crossing: the same
    /// kuid+position is applied once.</summary>
    private void ApplyCrossingVisuals()
    {
        if (_gslHost is null || _scene is null)
            return;
        float dt = double.IsNaN(_lastCrossingVisualSeconds)
            ? 0f : (float)Math.Clamp(_clock - _lastCrossingVisualSeconds, 0.0,
                0.2);
        _lastCrossingVisualSeconds = _clock;
        foreach (var group in PhysicalCrossings())
        {
            GslRouteObject obj = group.Object;
            string? owner = obj.VmKey.StartsWith("route:compound-crossing:", StringComparison.Ordinal) ? obj.VmKey : null;
            _scene.SetCrossingVisual(obj.Kuid, obj.Position, group.Closed, dt, owner);
            if (!group.Closed && _crossingLoops.Contains(group.Key) &&
                _scene.CrossingPhase(obj.Kuid, obj.Position, owner) is { Phase: >= 15.999f } &&
                _crossingLoops.Remove(group.Key))
            {
                _audio?.Stop("crossing:" + group.Key);
                _crossingBells.Add((obj.Kuid, group.Key, _clock, false));
                Console.WriteLine($"crossing-audio: stop {group.Key} (barriers open)");
            }
        }
    }

    private IEnumerable<(string Key, GslRouteObject Object, bool Closed)> PhysicalCrossings()
    {
        if (_gslHost is null)
            yield break;
        var objects = _gslHost.RouteObjectsByIndex98;
        foreach (var group in _gslHost.Crossings.Where(c => objects.ContainsKey(c.Index))
            .GroupBy(c => CrossingKey(objects[c.Index])))
            yield return (group.Key, objects[group.First().Index],
                group.Any(c => c.Closed));
    }

    private double _lastCrossingVisualSeconds = double.NaN;

    /// <summary>Consume actual VM setter/toggle requests. Getter readback never writes
    /// the native point owner, so an asynchronous frame cannot echo over a player throw.</summary>
    private void ApplyLeverDirections()
    {
        if (_network is null || _gslHost is null)return;
        foreach(var command in _gslHost.DrainJunctionCommands())
        {
            bool accepted=VmJunctionCommandPolicy.TryApply(_network,_sim,command,
                _gslHost.IsJunctionCommandStale(command),out string reason);
            if(!accepted)DebugLog.Add(DebugSeverity.Warning,"vm-junction",reason);
            _gslHost.AcknowledgeJunctionCommand(command.Sequence,accepted,reason);
        }
    }

    /// <summary>One independent bell loop per physical crossing. Keep it
    /// running through traversal and raising; stop after the gates are open.</summary>
    private void ApplyCrossings()
    {
        if (_gslHost is null)
            return;
        foreach (var group in PhysicalCrossings())
        {
            GslRouteObject obj = group.Object;
            bool changed = !_lastCrossing.TryGetValue(group.Key, out bool was) ||
                was != group.Closed;
            var registry = _gslHost.InProcessRegistry83;
            bool hasBell = registry?.SilentCrossings98.Contains(obj.VmKey) != true;
#if TRAINZLAB_SURVEYOR_90S1
            var bell = registry?.LegacyCrossingBells98.GetValueOrDefault(obj.VmKey);
            hasBell |= bell is not null;
#endif
            if (hasBell && group.Closed && !_crossingLoops.Contains(group.Key) &&
                _crossingLoops.Count >= MaxCrossingBellLoops)
            {
                string oldest = _crossingLoops.First();
                _crossingLoops.Remove(oldest);
                _audio?.Stop("crossing:" + oldest);
                Console.WriteLine($"crossing-audio: stop {oldest} (bell voice cap)");
            }
            if (hasBell && group.Closed && _crossingLoops.Add(group.Key))
            {
#if TRAINZLAB_SURVEYOR_90S1
                if (bell is not null)
                {
                    if (_audio is { Enabled: true } &&
                        !PlayLegacyCrossingBell98(_audio, bell, obj.Position, "crossing:" + group.Key))
                        _crossingLoops.Remove(group.Key);
                }
                else
#endif
                {
                    string? id = _audio?.ResolveCrossing(obj.Kuid) ??
                        _audio?.Resolve("crossing_bell");
                    _audio?.Play(id, obj.Position, 1f, loop: true,
                        instanceKey: "crossing:" + group.Key,
                        voiceClass: AudioEngine.VoiceClass.Critical);
                }
                if (_crossingLoops.Contains(group.Key))
                {
                    _crossingBells.Add((obj.Kuid, group.Key, _clock, true));
                    Console.WriteLine($"crossing-audio: start {group.Key}");
                }
            }
            if (changed)
                Console.WriteLine($"vm-crossing: {group.Key} " +
                    (group.Closed ? "closed" : "open"));
            _lastCrossing[group.Key] = group.Closed;
        }
        if (_crossingBells.Count > 64)
            _crossingBells.RemoveRange(0, _crossingBells.Count - 64);
    }

#if TRAINZLAB_SURVEYOR_90S1
    private static bool PlayLegacyCrossingBell98(AudioEngine audio, LegacyCrossingBell98 bell, Vector3 position, string tag)
    {
        if (audio.Resolve(bell.Id) is null)
        {
            byte[]? bytes = null;
            try
            {
                bytes = PreparedLocalVehicleStore98.Read(bell.Path, 16 * 1024 * 1024, bell.Sha256);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException)
            {
                audio.Stub(bell.Id, "imported crossing recording differs from its package: " + error.Message);
                return true;
            }
            audio.RegisterLocalScenerySample98(bell.Id, bytes);
            if (audio.Resolve(bell.Id) is null) return true;
        }
        return audio.PlayDrivingLoop(bell.Id, tag, position, 1f, referenceDistance: bell.Reference,
            maxDistance: bell.Maximum, voiceClass: AudioEngine.VoiceClass.Critical);
    }
#endif

    /// <summary>Signals ship no audio in the archives: the first decided
    /// aspect per asset registers one explicit stub (never silent).</summary>
    private void CheckSignalSounds()
    {
        if (_gslHost is null || _audio is null)
            return;
        IReadOnlyList<GslSignalState> states = _gslHost.States;
        for (int i = 0; i < states.Count && i < _gslHost.Signals.Count; i++)
        {
            int decided = states[i].Decided ? states[i].State + 1 : 0;
            if (_lastSignalState.TryGetValue(i, out int prev) && prev == decided)
                continue;
            _lastSignalState[i] = decided;
            if (decided == 0)
                continue;
            GslSignalInfo info = _gslHost.Signals[i];
            if (_audio.Resolve(info.Kuid) is null)
                _audio.Stub("signal:" + info.Kuid,
                    "no extracted audio for this signal asset");
        }
    }

    private void ApplyTrainPoses(Train train)
    {
        if (_scene is null || _network is null)
            return;
        // The installed native world's readback bridge is the pose owner while it runs: a
        // fitted TrackPose publication here would overwrite the independent native results
        // (the same guard covers the coupling/driver-assignment callers below).
        if (NativeReadbackOwnsPoses)
        {
            _nativePoseWritesBlocked++;
            return;
        }
        for (int v = 0; v < train.Vehicles.Count; v++)
            ApplyVehiclePose(train, train.Vehicles[v], !train.Consumed);
    }

    /// <summary>Pose a split clone manager's members. The clone has no Train of its own; its
    /// source Train owns the same world network and per-car authored geometry, so yaw/pitch
    /// projection is the source owner's and the visibility/identity come from the car.</summary>
    private void ApplyClonePoses(NativeManagerClone clone)
    {
        if (_scene is null || _network is null || clone.Source is null)
            return;
        if (NativeReadbackOwnsPoses)
        {
            _nativePoseWritesBlocked++;
            return;
        }
        foreach (var vehicle in clone.Members)
            ApplyVehiclePose(clone.Source, vehicle, true);
    }

    /// <summary>True while the installed native world's readback bridge owns the rendered
    /// actor transforms. The fitted pose writers refuse while this holds.</summary>
    private bool NativeReadbackOwnsPoses =>
        _nativeSession is { Suspended: false } session &&
        ReferenceEquals(session.World, _sim) && _sim?.NativeWorld is not null;

    private long _nativePoseWritesBlocked;

    /// <summary>Fitted pose publications refused because the native readback owns the
    /// actors (acceptance evidence that ApplyTrainPoses no longer overwrites them).</summary>
    internal long NativePoseWritesBlocked => _nativePoseWritesBlocked;

    private void ApplyVehiclePose(Train owner, TrainVehicle vehicle, bool visible)
    {
        _scene!.SetConsistVehicleVisible(vehicle.SourceConsistIndex,vehicle.SourceVehicleIndex,visible);
        _scene.SetConsistVehiclePose(vehicle.SourceConsistIndex, vehicle.SourceVehicleIndex,
            _network!.PositionAt(vehicle.Pose),
            ConsistLayout.RenderYawDeg(owner.WorldYawDeg(vehicle)),owner.RenderPitchDeg(vehicle),vehicle.Pose,
            vehicle.BodyInputs,vehicle.BodyDynamics.RenderSpeed,vehicle.BodyDynamics.RenderLateral);
    }

    private string VmHud()
    {
        if (!_options.Vm)
            return " | vm off";
        if (_gslHost is null)
            return " | vm unavailable";
        if (!_gslHost.Available)
            return $" | vm {_gslHost.Status}";
        return $" | vm {_gslHost.Signals.Count} sig/{_lampDraws.Count} lit, " +
               $"{_gslHost.RouteObjects.Count} obj";
    }

    private string SimHud()
    {
        if (_sim is null || _sim.Trains.Count == 0 || _network is null)
            return " | viewer";
        Train train = _sim.Trains[Math.Clamp(_consistIndex, 0, _sim.Trains.Count - 1)];
        float distance = train.NextJunctionDistance(out int vertex, out int incomingEdge);
        string next = vertex < 0 || float.IsInfinity(distance)
            ? "next junction: none"
            : $"next {_network.JunctionLabel(vertex)} {distance:F0} m " +
              _network.SwitchLabel(vertex, incomingEdge);
        return $" | sim {train.Name}: {train.SpeedKmh:F1} km/h | s {train.Distance:F1} m" +
               $" | {next} | " + (train.NextEdgeHeld(_sim) ? "gate HOLD" : "gate clear");
    }

    protected override void OnUpdateFrame(FrameEventArgs args)
    {
        uiUpdateStamp931++;
        // fix8: a world step scheduled by the previous update that no render consumed runs first (original order).
        FlushPendingWorldStep929();
        using var pacingUpdate83=BeginPacingUpdate83();
        BeginMouseLookUpdate83();
        bool shellBack = ShellActive && KeyboardState.IsKeyPressed(Keys.Escape) && !DebugTyping;
        DebugInput();
        ShellDialogKeyInput();
        // AVD-5: apply this frame's pointer samples before the shell consumes UI input;
        // every consumer below reads the same router state.
        UpdatePointerRouter();
        if (ShellActive)
        {
            long shellAllocationStart83=PacingAllocated83();
            long shellPacingStamp83=_framePacingDirectory83 is null?0:System.Diagnostics.Stopwatch.GetTimestamp();
            if (shellBack && _shellFocus && !ShellHandleEscape())
                CursorState = CursorState.Normal;
            ShellTick(args);
            AdvanceRosworthFreeDrive922();
            AdvanceNorthbayFreeDrive98();
            AdvanceHighlandC41FreeDrive98();
            // Native/source registration and new-fleet factories parse large
            // temporary catalogues after graphics draining has finished. Only
            // after ShellTick returns are their stack/JSON owners gone. Reclaim
            // that completed cold-load phase before first real scene drawing;
            // this never runs on an ordinary gameplay frame or drops resources.
            ReclaimColdSourceWorld922();
            Prewarm97f13(); // build97-fix13: terrain picker + selected cab built ahead of the first tap
            if(_framePacingDirectory83 is not null)_pacingShellMs83=System.Diagnostics.Stopwatch.GetElapsedTime(shellPacingStamp83).TotalMilliseconds;
            if(_framePacingDirectory83 is not null)_framePacingShellAllocated83+=PacingAllocated83()-shellAllocationStart83;
            if (!GameInputActive)
            {
                _simulationCadence.Reset();
                _input.Update(KeyboardState);
                if (_shellState == ShellStateKind.Paused)
                {
                    UpdateFindInput();
                    if (_shellFocus) TickDriverCommandMenuInput();
                    UpdatePausedDriverCamera98((float)args.Time);
                }
                FlushFrameAudio98();
                return;
            }
        }
        if (_camera is null)
            return;
        _input.Update(KeyboardState);
        UpdateTurntableInput();
        long updateStamp = System.Diagnostics.Stopwatch.GetTimestamp();
        AdvanceQuickDrivePlacementLifecycle();
        _performanceAnimationMs += System.Diagnostics.Stopwatch.GetElapsedTime(updateStamp).TotalMilliseconds;

        if ((!DriverKeyboardBlocked && KeyboardState.IsKeyPressed(Keys.R)))
        {
            if(ShellActive && _driverCameraMode=="Chase view")ResetDriverChase();
            else if(FreeCameraActive)
            {
                if(_freeCameraRestorePose is { } restore)_camera.RestorePose(restore);
                AdoptFreeCameraPose();
            }
            else _camera.Reset();
        }
        if ((!DriverKeyboardBlocked && KeyboardState.IsKeyPressed(Keys.F)) && !(KeyboardState.IsKeyDown(Keys.LeftControl)||KeyboardState.IsKeyDown(Keys.RightControl)))
            _wireframe = !_wireframe;
        if ((!DriverKeyboardBlocked && KeyboardState.IsKeyPressed(Keys.B)))
            _debugFlat = !_debugFlat;
        if (!ShellActive && (!DriverKeyboardBlocked && KeyboardState.IsKeyPressed(Keys.G)))
            ToggleSim();
        // report 58: M cycles the registered maps (British <-> Australia).
        if ((!DriverKeyboardBlocked && KeyboardState.IsKeyPressed(Keys.M)) && _scene is not null &&
            _options.ShotPath is null && _shotList.Count == 0 &&
            _crossingRun is null && _portalTestPath is null)
        {
            List<string> maps = AssetLoader.ListMaps(_options.AssetsDir);
            int at = maps.IndexOf(_scene.Assets.MapId);
            string nextMap=maps[(at + 1 + maps.Count) % maps.Count];
            if(ShellActive)
            {
                BeginShellLoad(_shellMenu!.Sessions(nextMap).First());
                return;
            }
            SwitchMap(nextMap);
        }
        if ((!DriverKeyboardBlocked && KeyboardState.IsKeyPressed(Keys.T)) && _scene is { Consists.Count: > 0 })        {
            if(ShellActive && _sim is { } world)
            {
                if(world.Trains.Count != 0)
                {
                    SelectActiveTrain((_consistIndex + 1) % world.Trains.Count);
                    if(ActiveShellTrain() is { } train)
                        TeleportCamera(world.Network.PositionAt(train.Vehicles[0].Pose),new Vector3(-18f, 9f, -18f));
                }
            }
            else
            {
                _consistIndex = (_consistIndex + 1) % _scene.Consists.Count;
                if(_sim?.Trains.ElementAtOrDefault(_consistIndex)?.Vehicles.FirstOrDefault() is { } car)
                    TeleportCamera(_sim.Network.PositionAt(car.Pose),new Vector3(-18f, 9f, -18f));
                else if(_sim is null)TeleportToConsist();
            }
            Console.WriteLine($"T: consist {_consistIndex + 1}/{_scene.Consists.Count} " +
                              $"- {CurrentConsist}");
        }
        if (!ShellActive && KeyboardState.IsKeyPressed(Keys.Escape))
            CursorState = CursorState.Normal;
        if (!ShellActive && MouseState.IsButtonPressed(MouseButton.Left) &&
            !(_debug?.Visible??false) &&
            (!ShellActive || !ConsumedClickThisFrame))
            CursorState = CursorState.Grabbed;
        if (ShellActive)
        {
            UpdateDriverCameraPointers98((float)args.Time);
            ReconcilePlayerInput93();
            if(PlayerDrivingInputAllowed93)UpdateNativeDriverControls();
            else
            {
                // Derail/selection input cancellation must not disable Map,
                // Find, readback or selection of a different healthy train.
                UpdateFindInput();UpdateDriverMapInput();SyncDriverReadback();
                UpdateCabReminders20261104();
            }
        }
        ApplyCameraPointerLook98();

        // HUD-FIX-2: a train-less viewer state (no active train) must not index an empty
        // train list. The update path is otherwise identical; nothing else changes.
        if (_sim is { Trains.Count: > 0 } && _scene is { Consists.Count: > 0 })
        {
            Train active = _sim.Trains[Math.Clamp(_consistIndex, 0,
                _sim.Trains.Count - 1)];
            // One motion owner: shell keyboard drives through the DCC command
            // layer (UpdateNativeDriverControls), and the legacy bools are only
            // written while the train is manual - a script/autopilot owner is
            // never silently overridden.
            bool automated = _options.SimAutoDrive || _portalTestPath is not null ||
                             ShellInjectThrottle;
            if (!HasSelectedNativeRouteManager&&active.ControlOwner == TrainControlOwner.Manual&&
                (!ShellActive||PlayerDrivingInputAllowed93))
            {
                bool keyThrottle = !ShellActive &&
                    (KeyboardState.IsKeyDown(Keys.W) ||
                     KeyboardState.IsKeyDown(Keys.Up));
                active.Throttle = !DriverKeyboardBlocked && (keyThrottle || automated);
                active.Brake = DebugTyping || (!DriverUiOwnsInput && !FreeCameraActive &&
                    (KeyboardState.IsKeyDown(Keys.S) || KeyboardState.IsKeyDown(Keys.Down)));
            }
            // Driver Controls 401543:1103 uses KP1, KP-End and End for pantograph_toggle.
            if (!DriverKeyboardBlocked && (!ShellActive || PlayerDrivingInputAllowed93) && ActiveTrainHasPantographs98() &&
                (KeyboardState.IsKeyPressed(Keys.KeyPad1) || KeyboardState.IsKeyPressed(Keys.End)))
                CyclePantographs98();
            if ((!DriverKeyboardBlocked && (!ShellActive||PlayerDrivingInputAllowed93) && KeyboardState.IsKeyPressed(Keys.V)))
                ReverseTrainCommand();
            if (!DriverKeyboardBlocked && KeyboardState.IsKeyPressed(Keys.J))
            {
                // Resolve physical ownership before choosing the next switch.
                var junctionTrain = ShellActive ? ActiveShellTrain() : active;
                if (!HasSelectedNativeRouteManager) ToggleNextJunction(junctionTrain);
            }
            // PC H remains hold/release. The original mobile HUD click calls
            // Train.SoundHorn(), owned by its native pulse receiver instead.
            bool hornKey = !DriverKeyboardBlocked && (!ShellActive||PlayerDrivingInputAllowed93) && IsFocused &&
                KeyboardState.IsKeyDown(Keys.H);
            if (hornKey && !_hornHeldActive)
            {
                _hornHeldActive = true;
                if(!HornDownSelectedNativeRoute())HornDown(active);
            }
            else if (!hornKey && _hornHeldActive)
            {
                _hornHeldActive = false;
                HornUp();
            }
            if ((!DriverKeyboardBlocked && (!ShellActive||PlayerDrivingInputAllowed93) && KeyboardState.IsKeyPressed(Keys.N)))
                if(!ToggleSelectedNativeRouteBell())ToggleBell(active);
            TickDriverQueues();
            TickAutoCouple();
        TickDriverCommandMenuInput();
        }
        int worldSteps = _couplerFixedStepOwnsSim ? 0 : _simulationCadence.Accumulate(args.Time);
        if (_couplerFixedStepOwnsSim) _simulationCadence.Reset();
        // Desktop render batching: source actor/readback/contact publications
        // remain per fixed step; attachment matrices flush before any draw.
        // fix8: when pipelined, the world step and the work that consumes it run in OnRenderFrame, the step on
        // the world worker overlapped with the 3D scene draw (TrainzLabWindow.WorldWorker929.cs).
        if (WorldStepPipelined929(worldSteps)) _pendingWorldFrame929 = (args.Time, worldSteps);
        else RunWorldFrame929(args.Time, worldSteps, null);

        float speed = _camera.MoveSpeed * (_input.Boost ? 6f : 1f) * (float)args.Time;
        Vector3 move = Vector3.Zero;
        UpdateDriverCameraDollyAndMovement98((float)args.Time);
        if(!FreeCameraActive)
        {
        if (_sim is null)
        {
            // In sim mode W/S drive the train, so the camera keeps A/D/Q/E.
            if (_input.Forward) move += _camera.Forward;
            if (_input.Backward) move -= _camera.Forward;
        }
        if (_input.Right) move += _camera.Right;
        if (_input.Left) move -= _camera.Right;
        if (_input.Up) move += Vector3.UnitY;
        if (_input.Down) move -= Vector3.UnitY;
        if (move != Vector3.Zero && !DriverKeyboardBlocked && !ShellActive)
            _camera.Move(Vector3.Normalize(move) * speed);
        }
        if(ShellActive)AdvanceDriverCamera89((float)args.Time);
        // CAB-CATALOGUE: the internal view's eye and view angles belong to the cab
        // interior the leading vehicle's own config binds (its cameradefault
        // entry), so they are applied after the camera-mode update and before the
        // projection is built. See TrainzLabWindow.CabCamera.cs.
        if(ShellActive)UpdateInteriorCamera();
        if(ShellActive)UpdateOriginalCabControls();
        if(ShellActive)PublishCameraOwner();
        FlushFrameAudio98(); // Build 98: listener sampled after the camera follows the train
        TraceCameraInput83();
        _performanceUpdateMs += System.Diagnostics.Stopwatch.GetElapsedTime(updateStamp).TotalMilliseconds;
    }

    private void UpdatePausedDriverCamera98(float seconds)
    {
        if (_scene is null || _camera is null) return;
        UpdateDriverCameraPointers98(seconds);
        ApplyCameraPointerLook98();
        if (_shellFocus && !_shellClickConsumed && !DriverWorldPointerBlocked96 && !(_debug?.Visible ?? false))
            UpdateDriverMapInput();
        UpdateDriverCameraDollyAndMovement98(seconds);
        // ANG1 0x43c014 skips fixed world time for WorldState+0x718, then
        // still dispatches DriverView's camera presentation via +0xbe8.
        AdvanceDriverCameraPresentation98(seconds);
        UpdateInteriorCamera();
        PublishCameraOwner();
        TraceCameraInput83();
    }

    private void UpdateDriverCameraPointers98(float seconds)
    {
        if (FreeCameraActive)
        {
            UpdateFreeCameraPointer(seconds);
            UpdateFreeRoamCompassPointer();
            return;
        }
        bool look = _shellFocus && !DriverMapVisible && !_chaseMapTransition98 &&
            !DriverWorldPointerBlocked96 && MouseState.IsButtonDown(MouseButton.Right) && !(_debug?.Visible ?? false);
        if (look && !_driverCameraDragging) _driverMouseCaptureWarmup83 = 2;
        if (!look) _driverMouseCaptureWarmup83 = 0;
        _driverCaptureJustStarted = look && _driverMouseCaptureWarmup83 > 0;
        if (_driverCaptureJustStarted) _driverMouseCaptureWarmup83--;
        _driverCameraDragging = look;
        SetCameraCursorState83(look ? CursorState.Grabbed : CursorState.Normal);
    }

    private void ApplyCameraPointerLook98()
    {
        if (_camera is null) return;
        // --screenshot / --shot captures must be deterministic: the window
        // grab can report a large one-off mouse delta that would rotate the
        // camera away from the fixed pose. AVD-5: a touch gesture never grabs the
        // cursor, so it takes the same look path through the pointer router.
        bool pointerLook = CursorState == CursorState.Grabbed ||
            (ShellActive && FreeCameraActive && _pointerRouter.IsTouch &&
             _freeCameraGestureActive);
        if (_shellFocus && pointerLook && !_driverCaptureJustStarted && !DriverCameraKeyboardBlocked96 && _options.ShotPath is null && _shotList.Count == 0 &&
            _crossingRun is null && _portalTestPath is null)
        {
            if(FreeCameraActive)ApplyFreeCameraDrag();
            else { if(!ApplyAttachedTrainMouseDelta83(_desktopLookDelta83.X, _desktopLookDelta83.Y) &&
                        !ApplyInteriorMouseDelta(_desktopLookDelta83.X, _desktopLookDelta83.Y))
                _camera.ApplyMouseDelta(_desktopLookDelta83.X, _desktopLookDelta83.Y);
                if(_desktopLookDelta83.Length>0)_junctionTap.Cancel(); }
        }
    }

    private void UpdateDriverCameraDollyAndMovement98(float seconds)
    {
        if(!_shellClickConsumed&&CameraWheelDelta83!=0)ZoomAttachedTrainCamera(CameraWheelDelta83);
        if(FreeCameraActive)
        {
            // Terrain travel is right-click/touch-driven. Arrow keys look
            // around the stationary compass in either mode; WASD remains
            // available in the separate Rotate mode.
            if(!DriverCameraKeyboardBlocked96 && _shellFocus && !(_debug?.Visible??false))
            {
                if(!DriverWorldPointerBlocked96&&!_shellClickConsumed&&CameraWheelDelta83!=0)ZoomFreeCameraDesktopWheel83(CameraWheelDelta83);
                if(KeyboardState.IsKeyPressed(Keys.PageUp))ZoomFreeCamera(1);
                if(KeyboardState.IsKeyPressed(Keys.PageDown))ZoomFreeCamera(-1);
                if(KeyboardState.IsKeyPressed(Keys.L))ToggleFreeCameraMode();
                ApplyFreeCameraMovement(FreeCameraAxes.From(_input,KeyboardState,FreeCameraLockedLook),seconds);
            }
            else if(_shellFocus&&_nativeRoamingCamera.CoastingToStop921)
            {
                // Only the bounded interruption tail may advance behind UI.
                // No held pointer, keyboard axes, retargeting or new gesture leaks.
                PublishNativeRoamingCamera(MathF.Min(seconds,.1f));
            }
        }
    }

    protected override void OnRenderFrame(FrameEventArgs args)
    {
        long pacingLimiter83=_framePacingDirectory83 is null?0:System.Diagnostics.Stopwatch.GetTimestamp();
        _renderFrameLimiter.Wait(EffectiveRenderMaximum83);
        if(_framePacingDirectory83 is not null)_pacingLimiterMs83=System.Diagnostics.Stopwatch.GetElapsedTime(pacingLimiter83).TotalMilliseconds;
        // The shell and Railyard use viewport-dependent geometry too. Guard
        // before any painter runs, not only before the world projection.
        if(ClientSize.X<=0||ClientSize.Y<=0){FlushPendingWorldStep929();return;}
        // Desktop UI frame delta adapts the original render-delta service;
        // it continues while train simulation is paused. Hidden Map owners
        // retain their phase because only their actual painter consumes it.
        _mapOptionsUiFrameDelta=(float)args.Time;
        AdvanceSourceScenarioGraphics83((float)args.Time);
        AdvancePresentationClock97f9(args.Time); // build97-fix9: same time as the black fade
        if (ShellActive)
            ShellPreDraw();
        if (RenderRailyard()) { FlushPendingWorldStep929(); return; }
        if (_scene is null || _renderer is null || _camera is null || _shellState==ShellStateKind.Loading || SurveyorDriverLoading98)
        {
            FlushPendingWorldStep929();
            if (ShellActive)
                ShellDrawUiOnly();
            return;
        }
        // Windows can expose a zero-sized client area while minimising.
        // Wait for a drawable frame before constructing the projection.
        if (ClientSize.X <= 0 || ClientSize.Y <= 0)
        {
            FlushPendingWorldStep929();
            return;
        }
        float aspect = ClientSize.X / (float)ClientSize.Y;
        _debugTotalFrames++;
        long drawStamp = System.Diagnostics.Stopwatch.GetTimestamp();
        long drawAllocationStart83=PacingAllocated83();
        BeginShellSurface(ClientSize.X,ClientSize.Y,"driver");
        UpdateDistantViewAdmission93(aspect);
        // The full-screen Map paints an opaque surface. Keep world/script/
        // physics updates and resource admission alive, but do not render the
        // completely covered 3D view underneath it.
        _scene.PollVehicleAnimationResources();
        if(!DriverMapVisible&&!_driverViewPending93&&!ContinuousMapCoversWorld93)
        {
        _environmentState = EnvironmentPalette.Sample(_environment.TimeOfDayHours);
        _renderer.ApplyEnvironment(_environmentState);
        _renderer.SetStarRotation(_environment.TimeOfDayHours);
        long lampsStart97f11 = System.Diagnostics.Stopwatch.GetTimestamp();
        BuildLampDraws();
        if (_scene.Assets.MapId == NativeRouteContent111.Rosworth && _debugTotalFrames <= 4 &&
            System.Environment.GetEnvironmentVariable("TRAINZLAB_TRACE_INITIAL_DRAW97F11") == "1")
            Console.WriteLine($"initial-world-draw lamps: {System.Diagnostics.Stopwatch.GetElapsedTime(lampsStart97f11).TotalMilliseconds:F1} ms");
        // Resource admission runs on the owning GL thread; clocks advance
        // only with committed native simulation frames.
        
        // fix8: the frame's world step (scheduled by OnUpdateFrame) runs on the world worker during this scene draw;
        // its readback and consumers follow on this thread before the overlays and HUD below read the world.
        Scene scene929=_scene;Camera camera929=_camera;Renderer renderer929=_renderer;
        // build97-fix7: this frame's main camera and draw distance for the readback's far-car visual refresh.
        NativeNormalReadback.SetView97f7(camera929.Position, renderer929.DrawDistance927);
        NativeNormalReadback.SetViewProjection97f10(camera929.ViewMatrix * camera929.ProjectionMatrix(aspect)); // build97-fix10: off-view cars
        // Road traffic is published on this thread after the overlapped world step.
        renderer929.PrepareClassicCarzDraws98(_nativeSession is { Suspended: false } traffic
            ? traffic.RoadTrafficFrame98 : null, _environment.TimeOfDayHours, _clock);
        void DrawScene929()
        {
#if TRAINZLAB_SURVEYOR_90S1
            try
            {
                if (_shellState == ShellStateKind.Surveyor && _surveyorDesktop90?.TrackDragging97f10 == true)
                    DrawSurveyorPlacementPiece97f11(aspect,prepareWorld:true);
                renderer929.Draw(scene929, camera929, aspect, _wireframe, _debugFlat, _lampDraws);
            }
            finally { renderer929.SurveyorPlacementWorld98 = null; }
#else
            renderer929.Draw(scene929, camera929, aspect, _wireframe, _debugFlat, _lampDraws);
#endif
        }
        if(!RunPendingWorldStepOverlapped929(DrawScene929))DrawScene929();
#if TRAINZLAB_SURVEYOR_90S1
        if (_shellState == ShellStateKind.Surveyor)
        {
            DrawSurveyorPlacementPiece97f11(aspect);
            DrawSurveyorWorldHelpers98(aspect);
            CaptureRouteThumbnail97f11();
        }
#endif
        if(_framePacingDirectory83 is not null)_framePacingDrawAllocated83+=PacingAllocated83()-drawAllocationStart83;
        long overlayAllocationStart83=PacingAllocated83();
        DrawJunctionOverlayWorld();
        DrawTrainDirectionMarkersWorld();
        // The original free-roam compass is a world-space 3-D tool: it is drawn
        // after the scene so its ground-conforming quads depth-test against
        // terrain, scenery and stock.
        DrawFreeRoamCompassWorld();
        if(_framePacingDirectory83 is not null)_framePacingOverlayAllocated83+=PacingAllocated83()-overlayAllocationStart83;
        }
        // fix8: the full-screen Map draws no scene; its frame's world step runs inline before the HUD.
        FlushPendingWorldStep929();
        double drawMs = System.Diagnostics.Stopwatch.GetElapsedTime(drawStamp).TotalMilliseconds;
        ColdDriverUiSample97f11? firstDriverUi = CaptureColdDriverUi97f11();
        long uiStamp = System.Diagnostics.Stopwatch.GetTimestamp();
        long hudAllocationStart83=PacingAllocated83();
        PollDebugRuntime();
        RefreshUserObjectiveSnapshot93();
        firstDriverUi?.Part("debug and objective snapshot");
        PresentWorldForUi97f2(); // build97-fix2: UI at full resolution
        DrawDistantViewBackdrop93();
        firstDriverUi?.Part("world surface and distant fallback");
        if (ShellActive)
            ShellDrawHud(firstDriverUi);
        CompleteShellSurface();
        firstDriverUi?.Part("final surface");
        if (_debug is { Visible:true }) _debug.Draw(ClientSize.X,ClientSize.Y,DebugLines(_debug.Tab));
        if(_framePacingDirectory83 is not null)_framePacingHudAllocated83+=PacingAllocated83()-hudAllocationStart83;
        if (_debugCapture is not null)
        {
            string capture=_debugCapture;_debugCapture=null;
            try { SaveScreenshot(capture); }
            catch(Exception e) { DebugLog.Add(DebugSeverity.Error,"debug-screenshot",e.ToString()); }
        }

        double uiMs = System.Diagnostics.Stopwatch.GetElapsedTime(uiStamp).TotalMilliseconds;
        PerformanceFrame(drawMs, uiMs);

        // report 58: smoke hook - swap to another registered map mid-run,
        // exercising the same path as the interactive M key.
        if (_options.SmokeSwitchMap is not null && !_smokeSwitched &&
            _options.SmokeFrames > 0 && _frame == _options.SmokeFrames / 2)
        {
            _smokeSwitched = true;
            SwitchMap(_options.SmokeSwitchMap);
        }

        // TRACKTRUTH2: batch captures advance one camera per SmokeFrames
        // window; the legacy single-shot path is unchanged.
        if (_options.SmokeFrames > 0 && _frame == _options.SmokeFrames - 1)
        {
            if (_shotIndex < _shotList.Count)
            {
                SaveScreenshot(_shotList[_shotIndex].Path);
                _shotIndex++;
                if (_shotIndex < _shotList.Count)
                {
                    ApplyCam(_shotList[_shotIndex].Spec);
                    _frame = 0;
                }
            }
            else if (_options.ShotPath is not null)
            {
                SaveScreenshot(_options.ShotPath);
            }
        }

        if (ShellActive)
            ShellPostDraw();
        FlushPendingWorldStep929();
        long swapStamp = System.Diagnostics.Stopwatch.GetTimestamp();
        PlatformSurface.SwapBuffers();
        _performanceSwapMs += System.Diagnostics.Stopwatch.GetElapsedTime(swapStamp).TotalMilliseconds;
        if(_framePacingDirectory83 is not null)_pacingPreviousSwapMs83=System.Diagnostics.Stopwatch.GetElapsedTime(swapStamp).TotalMilliseconds;
        RenderTurntableDemo();

        _fpsTime += args.Time;
        _fpsFrames++;
        if (_fpsTime >= 0.5)
        {
            _fps = _fpsFrames / _fpsTime;
            _fpsTime = 0;
            _fpsFrames = 0;
            Title = $"{GameBuild.Title} - {_fps:F0} fps | {_renderer.TrianglesDrawn:N0} {(_renderer.VisibilityCountsExact?"tris":"CPU-known tris; GPU total unknown")} | " +
                    $"{_renderer.DrawCalls} draws | consist: {CurrentConsist} | " +
                    $"pos {_camera.Position.X:F0},{_camera.Position.Y:F0},{_camera.Position.Z:F0}" +
                    VmHud() +
                    (_wireframe ? " | wireframe" : "") +
                    (_debugFlat ? " | debug" : "") +
                    SimHud() + TurntableHud();
        }

        if (_options.SmokeFrames > 0 && ++_frame >= _options.SmokeFrames)
        {
            Console.WriteLine($"render stats{(_renderer.VisibilityCountsExact?"":" (CPU-known counts; GPU visibility totals unknown)")}: {_renderer.DrawCalls} draws, " +
                              $"{_renderer.TrianglesDrawn:N0} tris, " +
                              $"{_renderer.InstancesDrawn:N0} instances, " +
                              $"{_renderer.PlacementsCulled:N0} placements culled, " +
                              $"{_fps:F0} fps");
            Close();
        }
    }

    /// <summary>Lamp list for the renderer: one additive glow per signal whose
    /// script decision carries an aspect (color from the asset config), plus
    /// the round-55 consist headlight for any train whose scripts enabled it
    /// (Train::SetHeadlightState).</summary>
    private void BuildLampDraws()
    {
        _lampDraws.Clear();
        if (_scene is null)
            return;
#if TRAINZLAB_SURVEYOR_90S1
        if (_shellState == ShellStateKind.Surveyor && _surveyorEditor90 is { } editor)
        {
            editor.AppendSignalLamps98(_lampDraws);
            return;
        }
#endif
        SceneLightingSystem.For(_scene).Build(_sim,
            _gslHost is {Available:true}?_gslHost.Signals:Array.Empty<GslSignalInfo>(),
            _lightingReviewStates ?? (_gslHost is {Available:true}?_gslHost.States:Array.Empty<GslSignalState>()),
            _environment.TotalSimSeconds,_lampDraws,
            environmentFactor:NativeLighting.EnvironmentNightFactor(_environment.TimeOfDayHours));
    }

    /// <summary>TRACKTRUTH2: apply one capture camera,
    /// "px,py,pz,tx,ty,tz[,fov]" (world position + look-at target).</summary>
    private void ApplyCam(string spec)
    {
        if (_camera is null)
            return;
        string[] parts = spec.Split(',',
            StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length is < 6 or > 7)
        {
            Console.Error.WriteLine(
                $"cam: bad spec '{spec}' (expected 6 or 7 comma numbers)");
            return;
        }
        var f = new float[parts.Length];
        for (int i = 0; i < parts.Length; i++)
            f[i] = float.Parse(parts[i],
                System.Globalization.CultureInfo.InvariantCulture);
        _camera.Position = new Vector3(f[0], f[1], f[2]);
        _camera.LookAt(new Vector3(f[3], f[4], f[5]));
        if (parts.Length == 7)
            _camera.FovDegrees = f[6];
    }

    private void SaveScreenshot(string path)
    {
        if (_camera is not null)
            Console.WriteLine($"camera: pos {_camera.Position.X:F1}," +
                              $"{_camera.Position.Y:F1},{_camera.Position.Z:F1} " +
                              $"yaw {_camera.Yaw:F3} pitch {_camera.Pitch:F3}");
        else
            Console.WriteLine("camera: (shell UI state, no world camera)");
        int w = ClientSize.X, h = ClientSize.Y;
        byte[] pixels = new byte[w * h * 3];
        GL.PixelStore(PixelStoreParameter.PackAlignment, 1);
        GL.ReadPixels(0, 0, w, h, PixelFormat.Rgb, PixelType.UnsignedByte, pixels);

        // GL origin is bottom-left; PNG/PPM are top-down.
        byte[] flipped = new byte[pixels.Length];
        for (int y = 0; y < h; y++)
            System.Buffer.BlockCopy(pixels, (h - 1 - y) * w * 3, flipped, y * w * 3, w * 3);

        using FileStream fs = File.Create(path);
        if (path.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
        {
            var writer = new ImageWriter();
            writer.WritePng(flipped, w, h, ColorComponents.RedGreenBlue, fs);
        }
        else
        {
            using var bw = new BinaryWriter(fs);
            bw.Write(System.Text.Encoding.ASCII.GetBytes($"P6\n{w} {h}\n255\n"));
            bw.Write(flipped);
        }
        Console.WriteLine($"screenshot: {path} ({w}x{h})");
    }

    protected override void OnResize(ResizeEventArgs e)
    {
        GL.Viewport(0, 0, e.Width, e.Height);
        if (ShellActive) ShellResize(e.Width, e.Height);
    }

    protected override void OnUnload()
    {
        ReleaseCabControlPointer89();
        CloseInstalledBrowserIndex93();
#if TRAINZLAB_SURVEYOR_90S1
        CloseSurveyorEditor90(applicationTeardown:true);
#endif
        PlatformLifetime.Dispose();
        PlatformPointerInput.Clear();
        FlushFramePacing83();
        ResetQuickDriveWindow83();
        ResetSimulatorMenuTransition83();
        ResetSourceSessionBrowser83();ResetSourceDriverTicker83();
        ResetSourceAchievements78();
        ResetSourceVehicleDetails78();
        StopOriginalCabSounds();
        ReleaseImportedPreview98();
        DisposeRailyard();
        _sceneResolution.Dispose();
        DisposeDriverMap();
        _scene?.UnbindVehicleAnimations();
        // M6 stage-3 D4 (gate ON only): capture the single exit statics read BEFORE the native
        // world is disposed; the post-teardown writer below reuses it. With the gate OFF this
        // branch is not entered and today's SaveStatics call/time is byte-identical.
        string? compiledSaveExitStatics=null;
        if(CompiledGameplaySave83.Requested&&_gslHost is not null)
            compiledSaveExitStatics=_gslHost.CaptureCompiledSaveStatics83(_clock,
                (long)(_sim?.IdentityPool?.Ceiling??0)).StaticsJson;
        _nativeSession?.Dispose();
        _nativeSession = null;
        if (_shellLoad is { } pending)
        {
            Scene? candidate = null;
            void ReleasePending(string name, Action action) => SessionCleanup93.Run(name, action, ReportSessionCleanup93);
            ReleasePending("pending load cancellation", pending.Cancel.Cancel);
            ReleasePending("pending user load barrier", () => AbandonUserLoad93(pending));
            ReleasePending("pending prepared audio", pending.ReleasePreparedAudio97f11);
            ReleasePending("pending prepared renderer", pending.ReleasePreparedRenderer97f11);
            // The CPU worker owns pending uploads until it returns. Observe its
            // terminal state before releasing those uploads on the GL owner.
            ReleasePending("pending scene worker", () =>
            {
                if (pending.Task is { } work)
                    try { candidate = work.GetAwaiter().GetResult(); }
                    catch (OperationCanceledException) when (work.IsCanceled) { }
            });
            ReleasePending("pending load uploads", pending.Uploads.Dispose);
            DisposeFailedUserScene93(pending);
            if (candidate is not null && !ReferenceEquals(_scene, candidate))
                ReleasePending("pending candidate Scene", candidate.Dispose);
            ReleasePending("pending load token", pending.Cancel.Dispose);
            ShellLoadHooks.Progress = null;
            ShellLoadHooks.Token = default;
            _shellLoad = null;
        }
        _userRoutePreview97f11?.Dispose(); _userRoutePreview97f11 = null;
        _ui?.Dispose();
        SaveTurntables();
        if (_gslHost is not null)
        {
            string? statics = !_options.ShellMode || _options.VmStaticsPath is not null
                ? (CompiledGameplaySave83.Requested ? compiledSaveExitStatics : _gslHost.SaveStatics())
                : null;
            if (statics is not null && _vmStaticsPath is not null)
            {
                try
                {
                    Directory.CreateDirectory(
                        Path.GetDirectoryName(_vmStaticsPath)!);
                    File.WriteAllText(_vmStaticsPath, statics);
                    Console.WriteLine($"gsl-vm: statics saved to " +
                                      $"{_vmStaticsPath}");
                }
                catch (Exception e)
                {
                    Console.Error.WriteLine(
                        $"gsl-vm: statics save failed: {e.Message}");
                }
            }
            foreach (string line in _gslHost.DrainStderr())
                Console.Error.WriteLine("gsl-vm[sidecar]: " + line);
            if (_options.VmObjects)
            {
                Console.WriteLine(_gslHost.DescribeObjects());
                _gslHost.DumpObjects(Path.Combine(
                    Program.ResolveJaLabDir(_options.AssetsDir),
                    "out", "vm50", "objects.json"));
            }
            _gslHost?.DisposeCompiledRules();
            _gslHost?.DisposeCompiledAi();
            _gslHost?.DisposeCompiledSessions();
            _gslHost?.DisposeCompiledTriggers();
            _compiledTriggerHost83 = null;
            _gslHost.Dispose();
            _gslHost = null;
        }
        _trainAudio?.Dispose();
        _trainAudio = null;
        StopScenerySounds();
        _audio?.Dispose();
        _audio = null;
        _debug?.Dispose();
        _junctionOverlay?.Dispose();
#if TRAINZLAB_SURVEYOR_90S1
#endif
        _junctionOverlay = null;
        _freeRoamCompass.Dispose();
        DisposeTrainDirectionMarkers();
        _scene?.Dispose();
        _renderer?.Dispose();
    }
}
