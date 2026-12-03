using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>R10-HUD-1 / PAUSE-HUD-2: the original driver telemetry block and the HUD
/// visibility gate.
///
/// The original driver view carries two bordered boxes. The first is
/// <c>SPEED / LIMIT / TIME</c>; the second is <c>Next Limit: / Distance: / Next Signal: /
/// Distance: / Gradient:</c>. The labels and the unknown convention (<c>--</c>) come from the
/// recovered original Custom HUD library (kuid -18:1200, <c>html_scripthud_*</c> and
/// <c>signal-state-0/1/2</c>), not invented English.
///
/// Historical PAUSE-HUD-2 measured bright interior bounds on the3020x1440 game viewport.
/// The live outer rectangles/skin now use the actual original style3 contract in
/// DriverHudSkin111; the historical approximation below stays for other DriverPanel users.
/// The3200x1440 screenshot's x3020-3199 band is Android navigation, not game content:
/// box 1 x2580-3019 / y90-222 (440x133); box 2 x2580-3019 / bottom y502, growing upward to
/// y228 when the Next-Limit pair exists and y331 when it does not. HTML ink is
/// literal#00FF00/#FFFFFF; the antialiased capture pixels include the plate underneath.
/// The plate is an opaque baked vertical gradient
/// (#335666 at 0%, #2A4A58 at 45%, #244150 at 80%, #264452 at 100%) inside the measured
/// four-band bevel (#8FA0AA / #C8D0D3 / #9CA9AF / #526C79 dark groove), 8 px left/right and
/// 12 px top/bottom of the 3020x1440 viewport. HUD-FIX-2 replaced the old flat #325364 fill
/// and the 2 px single ridge with those measured values.
/// The observed cap height is26 native px. N3vFont.java fixes Android
/// SANS_SERIF at14px and ignores requested family/style. UiBatch selects the
/// retained original Skia14px native glyph atlas and integer advances.
///
/// HUD visibility follows an <b>active train/session</b>, never the camera mode. The original
/// free-roam frame with a live train (Cameras/Free-Roaming-and-Compass/17-27-24-549) shows the
/// full telemetry/portrait/panel; the free-roam frames without an active train (11-04/11-05)
/// show none. R10-HUD-1's blanket free-roam hide was wrong and is removed here.</summary>
///
/// Producers used here are the real owners, never a second truth:
/// <list type="bullet">
/// <item><c>SPEED</c> - <see cref="Train.SpeedKmh"/>;</item>
/// <item><c>LIMIT</c> - the selected native manager's current restriction (original
/// Train.GetSpeedLimit); legacy unbound worlds fall back to the last passed authored
/// speedboard, with <c>--</c> when neither source exists;</item>
/// <item><c>TIME</c> - the shared environment clock;</item>
/// <item><c>Next Limit</c>/<c>Distance</c> - the nearest authored speedboard ahead, 3-D
/// object distance (the decoded manager object-distance convention), <c>--</c> when none;</item>
/// <item><c>Next Signal</c>/<c>Distance</c> - the nearest authored signal ahead from the VM
/// host's own route-signal list, with the aspect mapped through
/// <see cref="NativeSignalPolicy"/> to the original Red/Yellow/Green words; <c>--</c> until
/// the script has decided an aspect (the original template's unknown value);</item>
/// <item><c>Gradient</c> - current selected running-line tangent, oriented for travel;
/// percent is rise/horizontal run, not a stale legacy force accumulator.</item>
/// </list>
/// No value is estimated or defaulted to a plausible number.</summary>
public sealed partial class TrainzLabWindow
{
    /// <summary>One read of every telemetry text plus the raw producer values, so the shell
    /// acceptance can assert the real data and the original format without reading pixels.</summary>
    internal sealed record DriverTelemetrySnapshot(
        string Speed,
        string Limit,
        string Time,
        string NextLimit,
        string NextLimitDistance,
        string NextSignal,
        string NextSignalDistance,
        string Gradient,
        float? LimitKmh,
        float? NextLimitKmh,
        float? NextLimitMetres,
        string? NextSignalName,
        int? NextSignalState,
        float? NextSignalMetres,
        int NextSignalIndex,
        float? GradientPercent,
        bool NextSignalDecided,
        int SpeedboardCount,
        string ProducerGap)
    {
        internal float? NextLimitMps98 { get; init; }
    }

    private IReadOnlyList<NativeSpeedboard> _driverSpeedboards = Array.Empty<NativeSpeedboard>();
    private string _driverSpeedboardMap = "";
    private string _driverSpeedboardGap = "";
    private bool _driverSpeedboardAttempted;
    private readonly List<(NativeSpeedboard Board, TrackPose Pose)> _driverSpeedboardTargets = new();
    private readonly List<(int Index, TrackPose Pose)> _driverSignalTargets = new();
    private readonly Dictionary<int,List<DriverTelemetryData93.Target>> _signalEdgeTargets93=new();
    private readonly Dictionary<int,int> _resolvedHudFacing97f11 = new();
    private IReadOnlyDictionary<string,Vector3>? _hudFacingPeers97f11;
    private bool _deferHudFacing97f11;
    private string _driverTargetKey = "";
    private TrackNetwork? _driverTargetNetwork93;
    private object? _driverTargetHost93;
    private DriverTelemetrySnapshot? _driverTelemetryCache;
    private Train? _driverTelemetryCacheTrain;
    private bool _driverTelemetryCacheMetric;
    private int _driverTelemetryCacheTravelSign;
    /// <summary>The original ScriptHUD timer refreshes the browser values every 0.5 s; the
    /// port samples the track-search telemetry on the same cadence instead of walking the
    /// network for every rendered frame.</summary>
    private const double DriverTelemetryRefreshSeconds = .5;
    private double _driverTelemetrySampleTime98 = double.NegativeInfinity;
    private object? _driverTelemetrySelection98;

    // Original3020x1440 coordinates. The entire HUD uses one uniform native
    // scale, right anchored with its top below the toolbar. Scaling only panel
    // widths while keeping height-derived text density overran narrow windows.
    internal const float DriverReferenceW = 3020f;
    internal const float DriverReferenceH = 1440f;
    private const float DriverHudLeftNative = 2580f;
    private const float DriverHudWidthNative = 440f;
    private const float DriverHudBox1TopNative = 90f;
    private const float DriverHudBox1BottomNative = 223f;
    private const float DriverHudBox2BottomNative = 503f;
    private const float DriverHudBox2FullTopNative = 228f;
    private const float DriverHudBox2ShortTopNative = 331f;
    private const float DriverHudCapNative = 26f;
    // Historical desktop-atlas probe scalars, retained for old receipt readers.
    // Live telemetry uses DriverHudFontDensity and the native Android atlas.
    // The port atlas' capital ink is 13 px tall at pixel=1 and its advance run is wider than
    // the original condensed face. Draw at 1.25 px at 1600x900 (26 native cap scaled to the
    // 900-line window) and condense the run to the measured widths. HUD-FIX-2: the single
    // least-squares condensation of the seven measured label runs is 1.028 x the old 0.76,
    // i.e. 0.781 (per-string fits span 0.70-0.83, so this is the least-squares compromise).
    private const float DriverHudFontPixelAt900 = 1.25f;
    private const float DriverHudFontXScaleAt900 = 0.781f;
    // HUD-FIX-2: the three-pass faux bold offset was 0.35*px (0.44 px at 900), which closed
    // the 1.9 px atlas inter-letter gaps: 'SPEED' merged into one 57 px ink run and the label
    // ink density read 0.640 vs the reference 0.606. 0.15*px (0.19 px at 900) keeps the
    // measured stroke weight without bridging the gaps.
    private const float DriverHudFontBoldScale = 0.15f;
    private static readonly float[] DriverHudBox2RowTopNative = { 244f, 292f, 339f, 388f, 435f };

    private static readonly Vector4 DriverHudGreen = new(0f,1f,0f,1f);
    // Original DriverModule.gs / ScriptHUD.gs HTML colour parameters. The
    // native glyph bitmap already contains antialiasing; a sampled screenshot
    // pixel is a composited result and must not become a second tint.
    private static readonly Vector4 DriverHudWhite = new(1f,1f,1f,1f);
    private static readonly Vector4 DriverHudRed = new(1f,0f,0f,1f);
    private static readonly Vector4 DriverHudYellow = new(1f,1f,0f,1f);
    // HUD-FIX-2: the plate is not flat #325364. The original plate carries a baked vertical
    // gradient measured on both boxes (opaque: the fill at one y is pixel-identical across two
    // completely different scenes): 0% #335666, 45% #2A4A58, 80% #244150, 100% #264452.
    // Measured band medians on the reference: top 51,86,102 / 45% 41,73,88 / 80% 36,65,80.
    private static readonly (float T, Vector4 Colour)[] DriverPanelGradientStops =
    {
        (0f, new Vector4(51f / 255f, 86f / 255f, 102f / 255f, 1f)),
        (.45f, new Vector4(42f / 255f, 74f / 255f, 88f / 255f, 1f)),
        (.80f, new Vector4(36f / 255f, 65f / 255f, 80f / 255f, 1f)),
        (1f, new Vector4(38f / 255f, 68f / 255f, 82f / 255f, 1f)),
    };
    // The reference plate's top stop, kept for the acceptance's "measured fill" assertion.
    private static readonly Vector4 DriverHudFill = DriverPanelGradientStops[0].Colour;
    private static readonly Vector4 DriverHudRidge = new(196f / 255f, 207f / 255f, 214f / 255f, 1f);
    // HUD-FIX-2 measured bevel: 8 px left/right of the 3020 viewport width and 12 px
    // top/bottom of the 1440 viewport height (4.24 / 7.5 px at 1600x900), drawn as four
    // bands with the dark #526C79 groove against the fill. The shipped
    // ui/hud_border_*.png nine-slice carries the same 8 px profile (110,213,141,84,...).
    internal const float DriverBevelSideNative = 8f;
    internal const float DriverBevelTopNative = 12f;
    private static readonly Vector4[] DriverBevelBands =
    {
        new(143f / 255f, 160f / 255f, 170f / 255f, 1f), // outer #8FA0AA
        new(200f / 255f, 208f / 255f, 211f / 255f, 1f), // highlight #C8D0D3
        new(156f / 255f, 169f / 255f, 175f / 255f, 1f), // mid #9CA9AF
        new(82f / 255f, 108f / 255f, 121f / 255f, 1f),  // dark groove #526C79
    };
    // HUD-FIX-2 measured top-bar pause button: the reference brightens the disc face and the
    // gold ring when paused (face 71,71,60 / ring 161,160,136) and keeps the running faces
    // (41,41,41 / 128,127,107). The shipped 32x32 sprite supplies the dark rim and the
    // anti-aliased outer edge; the face/ring are painted at the measured colours on top.
    internal static readonly Vector4 PausedDiscFaceInk = new(71f / 255f, 71f / 255f, 60f / 255f, 1f);
    internal static readonly Vector4 PausedDiscRingInk = new(161f / 255f, 160f / 255f, 136f / 255f, 1f);
    internal static readonly Vector4 RunningDiscFaceInk = new(41f / 255f, 41f / 255f, 41f / 255f, 1f);
    internal static readonly Vector4 RunningDiscRingInk = new(128f / 255f, 127f / 255f, 107f / 255f, 1f);
    // Measured disc fractions of the radius: the gold ring sits at 0.56-0.72 R and the
    // 32-px sprite's dark rim occupies the rest (art profile x3-6 / x25-27 of 32).
    internal const float DriverDiscRingInnerFraction = .56f;
    internal const float DriverDiscRingOuterFraction = .72f;

    /// <summary>HUD-FIX-2: sample the baked plate gradient at <paramref name="t"/> of the
    /// panel height, linearly interpolated between the four measured stops.</summary>
    internal static Vector4 DriverPanelFillAt(float t)
    {
        float v = Math.Clamp(float.IsFinite(t) ? t : 0f, 0f, 1f);
        for (int i = 1; i < DriverPanelGradientStops.Length; i++)
        {
            (float t1, Vector4 c1) = DriverPanelGradientStops[i];
            if (v > t1) continue;
            (float t0, Vector4 c0) = DriverPanelGradientStops[i - 1];
            float span = MathF.Max(1e-6f, t1 - t0);
            return Vector4.Lerp(c0, c1, (v - t0) / span);
        }
        return DriverPanelGradientStops[^1].Colour;
    }

    internal static Vector4 DriverPanelGradientStopAt(int index) =>
        DriverPanelGradientStops[Math.Clamp(index, 0, DriverPanelGradientStops.Length - 1)].Colour;
    internal static float DriverPanelGradientStopT(int index) =>
        DriverPanelGradientStops[Math.Clamp(index, 0, DriverPanelGradientStops.Length - 1)].T;
    internal static int DriverPanelGradientStopCount => DriverPanelGradientStops.Length;
    internal static Vector4 DriverBevelBandAt(int index) =>
        DriverBevelBands[Math.Clamp(index, 0, DriverBevelBands.Length - 1)];
    internal static int DriverBevelBandCount => DriverBevelBands.Length;

    /// <summary>HUD-FIX-2 measured bevel thickness for a panel drawn in a
    /// <paramref name="screenW"/> x <paramref name="screenH"/> window, clamped so a small
    /// plate (the debug notice banner) keeps a plate instead of becoming all bevel.</summary>
    internal static (float Side, float Top) DriverPanelBevel(float screenW, float screenH,
        float panelW, float panelH) => (
        MathF.Min(screenW * (DriverBevelSideNative / DriverReferenceW),
            MathF.Min(panelW * .08f, panelH * .18f)),
        MathF.Min(screenH * (DriverBevelTopNative / DriverReferenceH),
            MathF.Min(panelH * .18f, panelW * .06f)));

    internal static Vector4 DriverHudGreenForAcceptance => DriverHudGreen;
    internal static Vector4 DriverHudWhiteForAcceptance => DriverHudWhite;
    internal static Vector4 DriverHudRedForAcceptance => DriverHudRed;
    internal static Vector4 DriverHudFillForAcceptance => DriverHudFill;
    internal static Vector4 DriverHudRidgeForAcceptance => DriverHudRidge;
    internal static float DriverHudCapNativeForAcceptance => DriverHudCapNative;

    private static Vector4 DriverPanelFill => DriverHudFill;
    private static Vector4 DriverPanelRidge => DriverHudRidge;

    internal static float DriverHudNativeScale(float w,float h)
        => MathF.Max(.01f,MathF.Min(w/DriverReferenceW,h/DriverReferenceH));

    internal static float DriverHudFontDensity(float w,float h)
        => 2.4f*DriverHudNativeScale(w,h);

    internal static (float X,float Y,float Scale) DriverHudTransform(float w,float h)
    {
        float scale=DriverHudNativeScale(w,h);
        return (w-DriverReferenceW*scale,
            // Claude, 2 Dec 2026: never above the toolbar's bottom (TrainzLabWindow.DriverHudBelowBar98.cs).
            MathF.Max(h*(DriverHudBox1TopNative/DriverReferenceH),s_driverHudTopFloor98)-DriverHudBox1TopNative*scale,scale);
    }

    internal (float X, float Y, float W, float H) DriverSpeedPanelBounds(float w, float h)
        => DriverHudPlateBounds111(w,h,next:false);

    /// <summary>The live five-row Browser uses the original183x116 outer rectangle
    /// after the183x58 speed Browser (native top94,bottom210). EXACT-1: the clip
    /// Driver/Driving-and-External-Camera/Screenrecorder-2026-10-03-21-20-50-12.mp4 at ~0:54
    /// shows the same five-row box with the `--` convention in the Next Limit and Distance
    /// cells when no speedboard is ahead, so the earlier three-row "short" form (Help frame)
    /// is a measurement helper only and is no longer a draw state.</summary>
    internal (float X, float Y, float W, float H) DriverNextPanelBounds(float w, float h,
        bool hasNextLimit)
    {
        if(hasNextLimit)return DriverHudPlateBounds111(w,h,next:true);
        var (x,y,scale)=DriverHudTransform(w,h);
        float top=hasNextLimit?DriverHudBox2FullTopNative:DriverHudBox2ShortTopNative;
        return (x+DriverHudLeftNative*scale,y+top*scale,DriverHudWidthNative*scale,
            (DriverHudBox2BottomNative-top)*scale);
    }

    internal static float DriverHudCapAtHeight(float h) => h * (DriverHudCapNative / DriverReferenceH);
    private static float DriverHudFontPixel(float h) => h * (DriverHudFontPixelAt900 / 900f);
    private static float DriverHudFontXScale(float w, float h) =>
        DriverHudFontXScaleAt900 * (w / 1600f) / MathF.Max(.01f, h / 900f);
    // HUD-FIX-2 acceptance: the font program the measured pixel checks sample against.
    internal static float DriverHudFontXScaleForAcceptance => DriverHudFontXScaleAt900;
    internal static float DriverHudFontPixelForAcceptance(float h) => DriverHudFontPixel(h);
    internal static float DriverHudFontBoldScaleForAcceptance => DriverHudFontBoldScale;

    /// <summary>True when the driver HUD belongs on screen. The original frames prove the rule:
    /// free roam with a live train shows the telemetry/portrait/panel (17:27), free roam without
    /// one shows only the top bar and camera buttons (11:04/11:05). Pause is independent: it
    /// draws the same HUD plus the plain word, and the HUD-off pause frame is a manual HUD
    /// toggle, not the pause state.</summary>
    private bool DriverHudVisible => DriverHudVisibleFor(_shellState,
        HasActiveUiManager,ActiveUiDriver() is not null);

    internal static bool DriverHudVisibleFor(ShellStateKind state, bool hasActiveTrain,
        bool hasDriver = true) =>
        state is ShellStateKind.Driver or ShellStateKind.Paused && hasActiveTrain && hasDriver;

    private bool _driverHudWasHidden;

    /// <summary>Drop interaction-only driver popups when the HUD loses its train, and remember
    /// the transition so leaving/entering a viewer-preview state cannot leave a stale dropdown
    /// on screen. Camera mode no longer participates in this gate.</summary>
    private void SyncDriverHudMode()
    {
        bool hidden = !DriverHudVisible;
        if (hidden && !_driverHudWasHidden)
        {
            // Top-bar menus and user-opened windows still work without a driver:
            // QuickDrive is how one can be assigned. Only HUD interactions disappear.
            _driverRosterOpen = false;
            CloseDriverCommandMenu();
            _driverDccDragging = false;
        }
        _driverHudWasHidden = hidden;
    }

    /// <summary>The port-only bottom-left notice banner is a development aid, not original
    /// HUD: it is only drawn while the Shift+C diagnostics overlay is open, never in normal
    /// play and never when the HUD has no active train.</summary>
    private bool DriverNoticeBannerAllowed =>
        DriverHudVisible && _debug is { Visible: true };

    internal bool DriverNoticeBannerAllowedForAcceptance => DriverNoticeBannerAllowed;

    /// <summary>Load the authored speedboard records for the current map once. This is the
    /// same read-only source the native restriction store binds; a missing/invalid source is
    /// named in the telemetry gap instead of producing a limit.</summary>
    private void EnsureDriverSpeedboards()
    {
        string map = _scene?.Assets.MapId ?? "";
        if (map.Length == 0 || (_driverSpeedboardAttempted && map == _driverSpeedboardMap))
            return;
        _driverSpeedboardAttempted = true;
        _driverSpeedboardMap = map;
        try
        {
            var assets = _scene?.Assets;
            var prepared = assets?.AuthoredRoute is { } route ? DriverContacts97f11.TryGet(assets, route) : null;
            _driverSpeedboards = prepared?.Speedboards ?? NativeSpeedboards.Load(
                Path.Combine(_options.AssetsDir, "maps", map));
            _driverSpeedboardGap = "";
        }
        catch (Exception error)
        {
            _driverSpeedboards = Array.Empty<NativeSpeedboard>();
            _driverSpeedboardGap = "speedboard source unavailable: " + error.Message;
            DebugLog.Add(DebugSeverity.Warning, "driver-hud", _driverSpeedboardGap);
        }
    }

    /// <summary>Cache the static authored track poses for the current map/session. Projecting
    /// every authored board/signal onto the whole network each frame was the only expensive
    /// part of the telemetry read; the poses themselves do not move.</summary>
    private void EnsureDriverTargets()
    {
        if (_network is null) return;
        string key = _driverSpeedboardMap + "|" + _network.EdgeCount + "|" +
            (_gslHost is { Available: true } signalHost ? signalHost.Signals.Count : 0);
        if (key == _driverTargetKey && ReferenceEquals(_driverTargetNetwork93,_network)&&ReferenceEquals(_driverTargetHost93,_gslHost)&&
            _driverSpeedboardTargets.Count + _driverSignalTargets.Count > 0)
            return;
        _driverTargetKey = key;
        _driverTargetNetwork93=_network;_driverTargetHost93=_gslHost;
        _driverSpeedboardTargets.Clear();
        foreach (NativeSpeedboard board in _driverSpeedboards)
        {
            if (board.SpeedLimitKmh is not > 0f || board.Position.Count < 3) continue;
            Vector3 position = new(board.Position[0], board.Position[1], board.Position[2]);
            if (DriverTargetTrackPose(position, null, null, out TrackPose pose))
                _driverSpeedboardTargets.Add((board, pose));
        }
        _driverSignalTargets.Clear();
        _signalEdgeTargets93.Clear();
        _resolvedHudFacing97f11.Clear();
        _hudFacingPeers97f11 = null;
        _deferHudFacing97f11 = false;
        if (_gslHost is { Available: true } host)
        {
            var positions97f2=SignalPeerPositions97f2(host); // build97-fix2
            _deferHudFacing97f11 = _scene?.Assets is { MapId: "rosworth-vale-sp2" } assets &&
                PreparedGeometry97f11.IsImmutableDriver(assets) &&
                Environment.GetEnvironmentVariable("TRAINZLAB_DEFER_DRIVER_SIGNAL_FACING97F11") != "0";
            if (_deferHudFacing97f11) _hudFacingPeers97f11 = positions97f2;
            TrackPose?[]? preparedTargets = null;
            if (_deferHudFacing97f11 && host.Signals.Count >= 128 && RoutePreparation926.Workers > 1 &&
                Environment.GetEnvironmentVariable("TRAINZLAB_PARALLEL_DRIVER_TARGETS97F11") != "0")
            {
                // Publish the projection index and its live deck list once
                // before readers enter it. The owner waits before any world
                // update, and inserts results in their original source order.
                _network.PrepareDriverProjection97f11();
                var results = new TrackPose?[host.Signals.Count];
                Parallel.For(0, results.Length, new ParallelOptions { MaxDegreeOfParallelism = Math.Min(4, RoutePreparation926.Workers) }, i =>
                {
                    var signal = host.Signals[i];
                    if (DriverTargetTrackPose(signal.Position, signal.Edge, signal.T, out var target)) results[i] = target;
                });
                preparedTargets = results;
            }
            for (int i = 0; i < host.Signals.Count; i++)
            {
                GslSignalInfo info = host.Signals[i];
                TrackPose pose = default;
                bool found;
                if (preparedTargets is null) found = DriverTargetTrackPose(info.Position, info.Edge, info.T, out pose);
                else if (preparedTargets[i] is { } target) { pose = target; found = true; }
                else found = false;
                if (found)
                {
                    _driverSignalTargets.Add((i, pose));
                    int face = _deferHudFacing97f11 ? 0 :
                        NativeSignalFacing97f2(info,pose,positions97f2)??DriverSignalTargetFacing93(info,pose);
                    if(!_signalEdgeTargets93.TryGetValue(pose.Edge,out var targets))_signalEdgeTargets93[pose.Edge]=targets=new();
                    targets.Add(new(pose.Edge,pose.S,face,i));
                }
            }
        }
    }

    private int DriverSignalFacingOnRoute97f11(DriverTelemetryData93.Target target)
    {
        if (_resolvedHudFacing97f11.TryGetValue(target.Id, out int face)) return face;
        var info = _gslHost!.Signals[target.Id];
        var pose = new TrackPose { Edge = target.Edge, S = target.S, Dir = 1 };
        face = NativeSignalFacing97f2(info, pose, _hudFacingPeers97f11) ?? DriverSignalTargetFacing93(info, pose);
        _resolvedHudFacing97f11.Add(target.Id, face);
        return face;
    }

    private void ResetDriverTelemetryTargets93()
    {
        _resolvedHudFacing97f11.Clear();
        _hudFacingPeers97f11 = null;
        _deferHudFacing97f11 = false;
        _driverTargetKey="";_driverTargetNetwork93=null;_driverTargetHost93=null;
        _driverSignalTargets.Clear();_signalEdgeTargets93.Clear();_driverSpeedboardTargets.Clear();
        _driverSpeedboards=Array.Empty<NativeSpeedboard>();_driverSpeedboardMap="";
        _driverSpeedboardAttempted=false;_driverSpeedboardGap="";
        _driverHudColourScene=_driverHudColourSession=null;_driverTelemetry=null;
        _driverTelemetryCache=null;_driverTelemetrySelection98=null;
        _driverTelemetrySampleTime98=double.NegativeInfinity;
    }

    private int DriverSignalTargetFacing93(GslSignalInfo info,TrackPose target)
    {
        if(info.Facing is not(-1 or 1)||_network is null)return 0;
        if(info.Edge==target.Edge)return info.Facing;
        if(info.Edge<0||info.Edge>=_network.EdgeCount||!float.IsFinite(info.T))return 0;
        var from=new TrackPose{Edge=info.Edge,S=Math.Clamp(info.T,0,1)*_network.Edge(info.Edge).Length,Dir=1};
        var at=target with{Dir=1};
        float dot=Vector3.Dot(_network.DirectionAt(from)*info.Facing,_network.DirectionAt(at));
        return !float.IsFinite(dot)||MathF.Abs(dot)<1e-5f?0:dot>0?1:-1;
    }

    private string DriverTelemetryUnit => _shellSettings.MetricUnits ? "kph" : "mph";

    private float DriverTelemetryDisplaySpeed(float kmh) =>
        MathF.Truncate((_shellSettings.MetricUnits ? kmh : kmh * 0.621371f) + .5f);

    /// <summary>Original first box limit format: <c>65 kph</c> (a space before the unit).</summary>
    private string DriverLimitText(float? kmh) => kmh is float value && float.IsFinite(value) && value > 0f
        ? $"{DriverTelemetryDisplaySpeed(value):F0} {DriverTelemetryUnit}"
        : "--";

    /// <summary>Original second box next-limit format: <c>25kph</c> (no space, as framed).</summary>
    private string DriverNextLimitText(float? kmh) => kmh is float value && float.IsFinite(value) && value > 0f
        ? $"{DriverTelemetryDisplaySpeed(value):F0}{DriverTelemetryUnit}"
        : "--";

    /// <summary>Original distance format (recovered <c>ScriptHUD.GetDistanceUnits</c>):
    /// 4 significant figures, truncated, kilometres in metric mode and miles otherwise.</summary>
    private string DriverDistanceText(float metres)
    {
        if (!float.IsFinite(metres) || metres < 0f) return "--";
        double value = metres / 1000.0;
        string unit = "km";
        if (!_shellSettings.MetricUnits)
        {
            value /= 1.609344;
            unit = "mi.";
        }
        int integerDigits = Math.Abs((int)value)
            .ToString(System.Globalization.CultureInfo.InvariantCulture).Length;
        int decimals = Math.Max(0, 4 - integerDigits);
        double scale = Math.Pow(10, decimals);
        double truncated = Math.Truncate(value * scale) / scale;
        return truncated.ToString("F" + decimals,
            System.Globalization.CultureInfo.InvariantCulture) + unit;
    }

    /// <summary>The original Custom HUD's signal words: state 0 Red, 1 Yellow, 2 Green
    /// (<c>signal-state-0/1/2</c>), which are the decoded policy values Stop/Caution/Clear.</summary>
    private static string? DriverSignalWord(int? state)
    {
        if (state is not int value || value < 0) return null;
        return NativeSignalPolicy.FromState((uint)value) switch
        {
            NativeSignalPolicy.Stop => "Red",
            NativeSignalPolicy.Caution => "Yellow",
            NativeSignalPolicy.Clear => "Green",
            _ => "Red",
        };
    }

    /// <summary>ScriptHUD.gs UpdateHTML uses literal HTML red/yellow/green.
    /// Its close-distance flashing branch is clocked at the original0.5s tick.</summary>
    private static readonly Vector4 DriverSignalRed = DriverHudRed;
    private static readonly Vector4 DriverSignalYellow = DriverHudYellow;
    private static readonly Vector4 DriverSignalGreen = DriverHudGreen;

    private static uint DriverSignalPolicyOf(DriverTelemetrySnapshot snapshot) =>
        snapshot.NextSignalState is int state
            ? NativeSignalPolicy.FromState((uint)state)
            : NativeSignalPolicy.Stop;

    private static Vector4 DriverSignalValueColour(DriverTelemetrySnapshot snapshot) =>
        snapshot.NextSignalState is null ? DriverHudWhite : DriverSignalPolicyOf(snapshot) switch
        {
            NativeSignalPolicy.Stop => DriverSignalRed,
            NativeSignalPolicy.Caution => DriverSignalYellow,
            _ => DriverSignalGreen,
        };

    private Vector4 DriverSignalDistanceColour(DriverTelemetrySnapshot snapshot)
    {
        if (snapshot.NextSignalMetres is not float metres) return DriverHudWhite;
        float speed = DriverHudSpeedMps98();
        uint policy = DriverSignalPolicyOf(snapshot);
        if (metres < 100f && policy == NativeSignalPolicy.Stop && speed > 0.1f)
            return _driverHudColourClock.CustomHudFlashMode ? DriverSignalRed : DriverHudWhite;
        if (metres < 300f && policy == NativeSignalPolicy.Stop)
            return DriverSignalRed;
        if (metres < 1000f && policy != NativeSignalPolicy.Clear)
            return DriverSignalYellow;
        return DriverSignalGreen;
    }

    private Vector4 DriverNextLimitDistanceColour(DriverTelemetrySnapshot snapshot)
    {
        if (snapshot.NextLimitMetres is not float metres) return DriverHudGreen;
        float speed = DriverHudSpeedMps98();
        float boardLimit = snapshot.NextLimitMps98 ?? (snapshot.NextLimitKmh ?? 0f) / 3.6f;
        float trainLimit = DriverHudManagerState98(ActiveShellTrain())?.Limit ?? (snapshot.LimitKmh ?? 0f) / 3.6f;
        if (metres < 100f && boardLimit < speed)
            return _driverHudColourClock.CustomHudFlashMode ? DriverSignalRed : DriverHudWhite;
        if (metres < 300f && boardLimit < speed) return DriverSignalRed;
        if (metres < 1000f && boardLimit < trainLimit) return DriverSignalYellow;
        return DriverSignalGreen;
    }

    private Vector3 DriverTelemetryTravel(Train? train)
    {
        if(HasSelectedNativeRouteManager)return SelectedNativeRouteTravel();
        if (train is null || _network is null) return Vector3.UnitZ;
        Vector3 travel = _network.DirectionAt(train.FrontPose) * train.FrontPoseTravelSign;
        return travel.LengthSquared > 1e-8f ? Vector3.Normalize(travel) : Vector3.UnitZ;
    }

    /// <summary>The train's front pose oriented along its direction of travel, so
    /// <see cref="TrackNetwork.Advance"/> walks towards the objects the original
    /// GSTrackSearch walk would find.</summary>
    private TrackPose? DriverTravelPose(Train? train)
    {
        if(SelectedNativeRouteCameraVehicle() is{} car&&_network is not null)
        {
            float alignment=Vector3.Dot(SelectedNativeRouteTravel(),_network.DirectionAt(car.Pose));
            return car.Pose with{Dir=(sbyte)(alignment>=0?1: -1)};
        }
        if (train is null || _network is null) return null;
        TrackPose front = train.FrontPose;
        if (front.Edge < 0 || front.Edge >= _network.EdgeCount || !float.IsFinite(front.S))
            return null;
        sbyte direction = (sbyte)(front.Dir * train.FrontPoseTravelSign);
        if (direction is not (1 or -1)) direction = 1;
        return new TrackPose { Edge = front.Edge, S = front.S, Dir = direction };
    }

    /// <summary>Resolve an authored object to a track pose. The VM host's signal records
    /// carry their own snap edge/t (normalised along the edge), which is preferred when it
    /// matches the reported world position; a board's authored position is projected onto
    /// the rail network.</summary>
    private bool DriverTargetTrackPose(Vector3 position, int? edge, float? t, out TrackPose pose)
    {
        pose = default;
        if (_network is null) return false;
        if (edge is int sourceEdge && sourceEdge >= 0 && sourceEdge < _network.EdgeCount &&
            t is float sourceT && float.IsFinite(sourceT))
        {
            float length = _network.Edge(sourceEdge).Length;
            float s = Math.Clamp(sourceT * length, 0f, length);
            if ((_network.PositionAt(sourceEdge, s) - position).Length < 30f)
            {
                pose = new TrackPose { Edge = sourceEdge, S = s, Dir = 1 };
                return true;
            }
        }
        bool bound = _scene?.Assets is { MapId: "rosworth-vale-sp2" } assets &&
            PreparedGeometry97f11.IsImmutableDriver(assets) &&
            Environment.GetEnvironmentVariable("TRAINZLAB_BOUND_HUD_PROJECTION97F11") != "0";
        (float Distance, TrackPose Pose) projection = bound
            ? _network.ProjectDriverTarget97f11(position, 80f)
            : _network.ProjectWithin930(position, 80f, railOnly: true);
        if (!float.IsFinite(projection.Distance) || projection.Distance > 80f) return false;
        pose = projection.Pose;
        return true;
    }

    /// <summary>Track-search distance to an object ahead of the travel pose, following the
    /// network's current switch state (the same walk the original GSTrackSearch performs).
    /// Null when the object is not reachable ahead inside the horizon.</summary>
    private float? DriverTrackDistanceAhead(TrackPose start, int targetEdge, float targetS,
        float horizon)
    {
        if (_network is null || targetEdge < 0 || targetEdge >= _network.EdgeCount) return null;
        TrackPose pose = start;
        float travelled = 0f;
        // The original search examines at most 100 track items; 256 edges is a generous
        // bound that keeps a wrong-branch candidate from stalling the render thread.
        for (int guard = 0; guard < 256; guard++)
        {
            if (pose.Edge == targetEdge)
            {
                float delta = pose.Dir > 0 ? targetS - pose.S : pose.S - targetS;
                if (delta >= -0.5f) return travelled + MathF.Max(0f, delta);
            }
            if (travelled > horizon) return null;
            if (!AdvanceDriverSearchPose98(_network, ref pose, ref travelled)) return null;
        }
        return null;
    }

    private static bool AdvanceDriverSearchPose98(TrackNetwork network, ref TrackPose pose, ref float travelled)
    {
        float length = network.Edge(pose.Edge).Length;
        float toEnd = pose.Dir > 0 ? length - pose.S : pose.S;
        if (!float.IsFinite(toEnd) || toEnd < 0f) return false;
        float step = toEnd + 0.1f;
        TrackPose next = network.Advance(pose, step);
        if (next.Edge == pose.Edge && MathF.Abs(next.S - pose.S) < 1e-4f) return false;
        travelled += step;
        pose = next;
        return true;
    }

    private static (NativeSpeedboard? Board, float? Metres) NextDriverSpeedboard98(TrackNetwork network,
        TrackPose pose, (float Straight, NativeSpeedboard Board, TrackPose Pose)[] candidates)
    {
        // Each shortlist entry still resolves at its first forward encounter.
        int pending = 0, found = 0;
        for (int i = 0; i < candidates.Length; i++)
            if ((uint)candidates[i].Pose.Edge < (uint)network.EdgeCount) pending |= 1 << i;
        Span<float> distances = stackalloc float[candidates.Length];
        float travelled = 0f;
        for (int guard = 0; guard < 256 && pending != 0; guard++)
        {
            for (int i = 0; i < candidates.Length; i++)
            {
                int flag = 1 << i;
                TrackPose target = candidates[i].Pose;
                if ((pending & flag) == 0 || target.Edge != pose.Edge) continue;
                float delta = pose.Dir > 0 ? target.S - pose.S : pose.S - target.S;
                if (delta >= -0.5f)
                {
                    distances[i] = travelled + MathF.Max(0f, delta);
                    pending &= ~flag;
                    found |= flag;
                }
            }
            if (pending == 0 || travelled > 3000f ||
                !AdvanceDriverSearchPose98(network, ref pose, ref travelled)) break;
        }

        // Resolve equal distances in the stable straight-line shortlist order.
        NativeSpeedboard? board = null;
        float? metres = null;
        for (int i = 0; i < candidates.Length; i++)
        {
            if ((found & (1 << i)) == 0) continue;
            if (metres is null || distances[i] < metres)
            {
                board = candidates[i].Board;
                metres = distances[i];
            }
        }
        return (board, metres);
    }

    /// <summary>Track-search distance to an object behind the travel pose (the last sign the
    /// train has passed on its running line).</summary>
    private float? DriverTrackDistanceBehind(TrackPose start, int targetEdge, float targetS,
        float horizon) => DriverTrackDistanceAhead(
            new TrackPose { Edge = start.Edge, S = start.S, Dir = (sbyte)-start.Dir },
            targetEdge, targetS, horizon);

    /// <summary>Read the telemetry block from the live owners. Distances are the track-search
    /// distance the original HUD used (four significant figures, km/mi.); the current LIMIT is
    /// the live native manager restriction, or a passed authored speedboard for legacy worlds.
    /// Missing sources retain the original <c>--</c> convention and named gap.</summary>
    /// <summary>One telemetry sample per original-HUD refresh (0.5 s): the draw pass and the
    /// shell acceptance both consume the same snapshot instead of repeating the track walks.</summary>
    internal DriverTelemetrySnapshot ReadDriverTelemetry() => ReadDriverTelemetry(false);

    /// <summary>Force: bypass the 0.5 s HUD refresh cache so an acceptance that compares
    /// the HUD word against live signal state reads both from the same moment.</summary>
    internal DriverTelemetrySnapshot ReadDriverTelemetry(bool force)
    {
        Train? train = ActiveShellTrain();
        object? selection = HasSelectedNativeRouteManager ? _quickDriveNativeSelection!.Manager : train;
        int travelSign = train?.FrontPoseTravelSign ?? 1;
        if (!force && _driverTelemetryCache is { } cached && ReferenceEquals(_driverTelemetrySelection98, selection) &&
            _clock >= _driverTelemetrySampleTime98 && _clock - _driverTelemetrySampleTime98 < DriverTelemetryRefreshSeconds &&
            ReferenceEquals(_driverTelemetryCacheTrain, train) &&
            _driverTelemetryCacheMetric == _shellSettings.MetricUnits &&
            _driverTelemetryCacheTravelSign == travelSign)
            return cached;
        DriverTelemetrySnapshot snapshot = ComputeDriverTelemetry();
        _driverTelemetryCache = snapshot;
        _driverTelemetrySelection98 = selection;
        _driverTelemetrySampleTime98 = _clock;
        _driverTelemetryCacheTrain = train;
        _driverTelemetryCacheMetric = _shellSettings.MetricUnits;
        _driverTelemetryCacheTravelSign = travelSign;
        return snapshot;
    }

    private DriverTelemetrySnapshot ComputeDriverTelemetry()
    {
        EnsureDriverSpeedboards();
        EnsureDriverTargets();
        Train? train = ActiveShellTrain();
        var manager = DriverHudManagerState98(train);
        float? nativeLimit = manager?.Limit;
        var nativeAhead = ReadNativeDriverTrackAhead98();
        Vector3 front=SelectedNativeRouteCameraVehicle() is{} selected&&_network is not null?
            _network.PositionAt(selected.Pose):train?.FrontPosition??Vector3.Zero;
        Vector3 travel = DriverTelemetryTravel(train);
        var gaps = new List<string>();
        if (_driverSpeedboardGap.Length > 0) gaps.Add(_driverSpeedboardGap);

        // Without a native limit, find the last authored board the train passed on its
        // running line. The straight-line cone can also include boards on parallel lines.
        TrackPose? walk = DriverTravelPose(train);
        NativeSpeedboard? behind = null;
        float behindStraight = float.MaxValue;
        var aheadBoards = new List<(float Straight, NativeSpeedboard Board, TrackPose Pose)>();
        // Preserve the walk on graphs where routing can update turntable diagnostics.
        bool needsPassedBoard = nativeLimit is null ||
            _network?.Turntables is not (null or TurntableNetwork { Tables.Count: 0 });
        var behindBoards = needsPassedBoard
            ? new List<(float Straight, NativeSpeedboard Board, TrackPose Pose)>()
            : null;
        foreach ((NativeSpeedboard board, TrackPose pose) in _driverSpeedboardTargets)
        {
            Vector3 position = new(board.Position[0], board.Position[1], board.Position[2]);
            Vector3 delta = position - front;
            float distance = delta.Length;
            if (!float.IsFinite(distance)) continue;
            float dot = Vector3.Dot(delta, travel);
            if (dot > -0.2f * distance)
            {
                if (nativeAhead is null) aheadBoards.Add((distance, board, pose));
            }
            else if (behindBoards is not null)
            {
                behindBoards.Add((distance, board, pose));
                if (distance < behindStraight)
                {
                    behind = board;
                    behindStraight = distance;
                }
            }
        }
        if (behindBoards is not null && walk is TrackPose limitWalk)
        {
            NativeSpeedboard? passed = null;
            float? passedMetres = null;
            foreach ((float straight, NativeSpeedboard board, TrackPose target) in
                behindBoards.OrderBy(candidate => candidate.Straight).Take(6))
            {
                float? trackDistance = DriverTrackDistanceBehind(limitWalk, target.Edge,
                    target.S, 3000f);
                if (trackDistance is not float metres) continue;
                if (passedMetres is null || metres < passedMetres)
                {
                    passed = board;
                    passedMetres = metres;
                }
            }
            if (passed is not null)
            {
                behind = passed;
            }
        }

        // Next limit: the first authored board the train will actually reach along the
        // running line (track distance, not straight-line range).
        NativeSpeedboard? next = null;
        float? nextLimitMetres = null;
        if (nativeAhead is { } fromSource)
        {
            next = fromSource.Board;
            nextLimitMetres = fromSource.BoardMetres;
        }
        else if (walk is TrackPose sharedPose && aheadBoards.Count > 1 && _network is { } speedboardNetwork &&
            speedboardNetwork.Turntables is null or TurntableNetwork { Tables.Count: 0 })
        {
            (next, nextLimitMetres) = NextDriverSpeedboard98(speedboardNetwork, sharedPose,
                aheadBoards.OrderBy(candidate => candidate.Straight).Take(6).ToArray());
        }
        else if (walk is TrackPose travelPose)
        {
            foreach ((float straight, NativeSpeedboard board, TrackPose target) in
                aheadBoards.OrderBy(candidate => candidate.Straight).Take(6))
            {
                float? trackDistance = DriverTrackDistanceAhead(travelPose, target.Edge,
                    target.S, 3000f);
                if (trackDistance is not float metres) continue;
                if (nextLimitMetres is null || metres < nextLimitMetres)
                {
                    next = board;
                    nextLimitMetres = metres;
                }
            }
        }
        else if (aheadBoards.Count > 0)
        {
            (float straight, NativeSpeedboard board, TrackPose pose) nearest =
                aheadBoards.OrderBy(candidate => candidate.Straight).First();
            next = nearest.board;
            nextLimitMetres = nearest.straight;
        }

        float? limitKmh = nativeLimit is{} current ? current*3.6f : behind?.SpeedLimitKmh;
        float? nextLimitKmh = next?.SpeedLimitKmh;
        if (nativeLimit is null && behind is null)
            gaps.Add("LIMIT: no native manager or passed authored speedboard at this position");
        if (next is null)
            gaps.Add("Next Limit: no authored speedboard reachable ahead");

        // Next signal: the VM host's authored route signals, first reachable ahead, with the
        // live decided aspect mapped through the decoded policy to the original
        // Red/Yellow/Green words. Undecided keeps the original "--" aspect text.
        string? signalWord = null;
        int? signalState = null;
        float? signalMetres = null;
        bool signalDecided = false;
        int bestIndex = -1;
        if (_gslHost is { Available: true } host && host.Signals.Count > 0)
        {
            bestIndex = -1;
            float? bestTrack = null;
            if (nativeAhead is { } sourceSignal)
            {
                bestIndex = sourceSignal.SignalIndex;
                bestTrack = sourceSignal.SignalMetres;
            }
            else if (walk is TrackPose signalWalk&&_network is not null)
            {
                var result=DriverTelemetryData93.NextWithFacing97f11(signalWalk,3000f,_signalEdgeTargets93,
                    edge=>_network.Edge(edge).Length,(pose,distance)=>_network.Advance(pose,distance),directional:true,
                    resolveFacing: _deferHudFacing97f11 ? DriverSignalFacingOnRoute97f11 : null);
                if(result is{} found)
                {
                    bestIndex=found.Id;bestTrack=found.Metres;
                }
            }
            if (bestIndex >= 0)
            {
                GslSignalState? state = bestIndex < host.States.Count ? host.States[bestIndex] : null;
                signalDecided = state is { Decided: true };
                // The original HUD reads the object's state field directly. Before the VM has
                // decided, that field still carries its initial state 0 (the policy's Red), so
                // the row shows the original state word and the gap records that it is the
                // not-yet-decided default rather than a confirmed aspect.
                signalState = state?.State ?? 0;
                signalWord = DriverSignalWord(signalState) ?? "Red";
                signalMetres = bestTrack;
                if (!signalDecided)
                    gaps.Add("Next Signal: VM aspect not decided yet (object state 0 shown)");
            }
            else
            {
                gaps.Add("Next Signal: no authored signal reachable ahead");
            }
        }
        else
        {
            gaps.Add("Next Signal: no VM route-signal host");
        }

        // Native movement need not update the legacy force accumulator. Read
        // the live selected running-line geometry, already oriented for travel.
        // This changes display only, never grade forces or native coordinates.
        float? gradientPercent=walk is{} gradeWalk&&_network is not null&&HasActiveUiManager
            ?DriverTelemetryData93.GradientPercent(_network.DirectionAt(gradeWalk)):null;
        if (!HasActiveUiManager) gaps.Add("Gradient: no active train");

        return new DriverTelemetrySnapshot(
            Speed: $"{DriverTelemetryDisplaySpeed(DriverHudSpeedMps98()*3.6f):F0} {DriverTelemetryUnit}",
            Limit: DriverLimitText(limitKmh),
            Time: EnvironmentClock.Format(_environment.TimeOfDayHours),
            NextLimit: DriverNextLimitText(nextLimitKmh),
            NextLimitDistance: nextLimitMetres is float nextDistance
                ? DriverDistanceText(nextDistance) : "--",
            NextSignal: signalWord ?? "--",
            NextSignalDistance: signalMetres is float signalDistance
                ? DriverDistanceText(signalDistance) : "--",
            Gradient: DriverTelemetryData93.GradientText(gradientPercent),
            LimitKmh: limitKmh,
            NextLimitKmh: nextLimitKmh,
            NextLimitMetres: nextLimitMetres,
            NextSignalName: signalWord,
            NextSignalState: signalState,
            NextSignalMetres: signalMetres,
            NextSignalIndex: bestIndex,
            GradientPercent: gradientPercent,
            NextSignalDecided: signalDecided,
            SpeedboardCount: _driverSpeedboards.Count(board => board.SpeedLimitKmh is > 0f),
            ProducerGap: string.Join("; ", gaps)) { NextLimitMps98 = next?.SpeedMps };
    }

    /// <summary>DriverModule.gs IdleSpeedPanel compares the rounded displayed
    /// speed and limit in the selected unit before choosing its flash colours.</summary>
    internal static bool DriverOverspeed(float speedKmh, float? limitKmh,bool metric=true) =>
        limitKmh is float limit && float.IsFinite(limit) && limit > 0f &&
        float.IsFinite(speedKmh) &&
        MathF.Floor(MathF.Abs(speedKmh)*(metric?1f:.621371f)+.5f) >
        MathF.Floor(limit*(metric?1f:.621371f)+.5f);

    internal static Vector4 DriverSpeedRowInk(bool overspeed) =>
        overspeed ? DriverHudRed : DriverHudGreen;

    /// <summary>Default LIMIT ink, before the source's reduction notification.</summary>
    internal static Vector4 DriverLimitRowInk => DriverHudGreen;

    /// <summary>Original DriverModule.Main0.5s heartbeat: toggle flash, decrement
    /// the previous notification counter, then IdleSpeedPanel compares limits.
    /// A decrease sets10 ticks, i.e. five seconds. ScriptHUD starts its own
    /// heartbeat immediately, so its red/white phase is opposite the module's.
    /// This class is presentation state only; no simulation/save/cache owner.</summary>
    internal sealed class DriverHudColourClock
    {
        internal const double TickSeconds=.5;
        internal bool Initialized {get;private set;}
        internal bool FlashMode {get;private set;}
        internal bool CustomHudFlashMode=>!FlashMode;
        internal bool Overspeed {get;private set;}
        internal int LimitReductionTicks {get;private set;}
        internal float PreviousLimit {get;private set;}
        internal double NextTickAt {get;private set;}
        private double _lastClock;

        internal void Reset(double clock)
        {
            Initialized=true;FlashMode=Overspeed=false;
            LimitReductionTicks=0;PreviousLimit=0f;
            _lastClock=clock;NextTickAt=clock+TickSeconds;
        }

        internal void Advance(double clock,float speedKmh,float? limitKmh,bool metric)
        {
            if(!double.IsFinite(clock))return;
            if(!Initialized || clock<_lastClock)Reset(clock);
            _lastClock=clock;
            if(clock+1e-7<NextTickAt)return;
            long ticks=(long)Math.Min(int.MaxValue,
                Math.Floor((clock-NextTickAt)/TickSeconds+1e-7)+1);
            if((ticks&1)!=0)FlashMode=!FlashMode;
            Overspeed=DriverOverspeed(speedKmh,limitKmh,metric);
            bool known=limitKmh is float limit && float.IsFinite(limit) && limit>0f;
            if(known && limitKmh!.Value<PreviousLimit)
                LimitReductionTicks=Math.Max(0,10-(int)Math.Min(ticks-1,10));
            else
                LimitReductionTicks=Math.Max(0,LimitReductionTicks-(int)Math.Min(ticks,10));
            if(known)PreviousLimit=limitKmh!.Value;
            NextTickAt+=ticks*TickSeconds;
        }
    }

    private readonly DriverHudColourClock _driverHudColourClock=new();
    private object? _driverHudColourScene,_driverHudColourSession;

    private void UpdateDriverHudColours(Train? train,DriverTelemetrySnapshot snapshot)
    {
        if(!ReferenceEquals(_driverHudColourScene,_scene) ||
            !ReferenceEquals(_driverHudColourSession,_shellSession))
        {
            _driverHudColourClock.Reset(_clock);
            _driverHudColourScene=_scene;_driverHudColourSession=_shellSession;
        }
        float? nativeLimit = DriverHudManagerState98(train)?.Limit;
        _driverHudColourClock.Advance(_clock,DriverHudSpeedMps98()*3.6f,
            nativeLimit is float limit ? limit*3.6f : snapshot.LimitKmh,_shellSettings.MetricUnits);
    }

    private bool _driverSpeedRowRedDrawn;
    internal bool DriverSpeedRowRedDrawn => _driverSpeedRowRedDrawn;

    /// <summary>Draw both original telemetry boxes with the recovered style3 skin. The first
    /// box is fixed; the second keeps its five-row source layout. The frames,
    /// columns, rows and original Android14px font share one native scale.</summary>
    private void DrawDriverTelemetry(float w, float h, Train? train)
    {
        bool speedVisible=CompiledHudPanelVisible83("panel-speed-time-display");
        DriverTelemetrySnapshot snapshot = ReadDriverTelemetry();
        _driverTelemetry = snapshot;
        var (originX,originY,scale)=DriverHudTransform(w,h);
        float density=DriverHudFontDensity(w,h);
        float X(float native)=>originX+native*scale;
        float Y(float native)=>originY+native*scale;
        UpdateDriverHudColours(train,snapshot);
        Vector4 green = DriverHudGreen;
        Vector4 white = DriverHudWhite;

        var first = DriverSpeedPanelBounds(w, h);
        _driverSpeedRowRedDrawn=false;
        if(speedVisible)
        {
            DrawDriverHudPlate111(first,density);
            float labelX=X(2620f),valueX=X(2823f);
            _driverSpeedRowRedDrawn=_driverHudColourClock.Overspeed&&_driverHudColourClock.FlashMode;
            Vector4 speedInk=_driverHudColourClock.Overspeed
                ? (_driverHudColourClock.FlashMode?DriverHudRed:DriverHudWhite):green;
            void SpeedRow(float nativeTop, string label, string value, Vector4 ink)
            {
                float rowY=Y(nativeTop);
                DriverHudText(labelX,rowY,label,ink,density);
                DriverHudText(valueX,rowY,value,ink,density);
            }
            SpeedRow(97f, "SPEED:", snapshot.Speed, speedInk);
            SpeedRow(135f,"LIMIT:",snapshot.Limit,
                _driverHudColourClock.LimitReductionTicks>0?DriverHudYellow:DriverLimitRowInk);
            DrawDriverTimeRow(w,h,snapshot.Time);
        }
        // fix10: original DriverModule order is speed panel, then the Cab-mode data panel
        // (DriverCabinTouch / DriverCabinSteamTouch), then the custom HUDs, each placed at the
        // previous panel's bottom. The custom HUD box moves down by the cab panel's height.
        var second = DriverNextPanelBounds(w,h,hasNextLimit:true);
        float speedShift=speedVisible?0:first.Y-second.Y;
        float cabShift=speedShift+DrawCabStats20261105(w,h,speedShift)*density;

        // EXACT-1: the original box keeps all five rows and the full height even when the
        // producer has no Next Limit. The snapshot already carries the recovered `--`
        // convention for both cells (DriverNextLimitText and the distance fallback), so the
        // layout stays identical instead of collapsing to the three-row form. Reference:
        // Driver/Driving-and-External-Camera/Screenrecorder-2026-10-03-21-20-50-12.mp4 @0:54
        // (Next Limit: -- / Distance: --, box top unchanged).
        if(!_compiledCustomHud83)return;
        var variables=_gslHost is{IsInProcess83:true} variableHost
            ?variableHost.DirectDisplayedVariables83:Array.Empty<SourceDisplayedVariable83>();
        // Original ScriptHUD grows the Browser by 18 density-independent
        // pixels for each appended variable row, including duplicate labels.
        second.H+=18f*density*variables.Count;
        second.Y+=cabShift;
        DrawDriverHudPlate111(second,density);
        float labelRight=X(2779.5f),valueRight=X(3002f);
        void NextRow(int index, string label, string value, Vector4 valueColor)
        {
            float rowY=Y(DriverHudBox2RowTopNative[index])+cabShift;
            DriverHudText(labelRight,rowY,label,green,density,rightAlign:true);
            DriverHudText(valueRight,rowY,value,valueColor,density,rightAlign:true);
        }
        NextRow(0, "Next Limit:", snapshot.NextLimit, white);
        // EXACT-1 measured ink: the reference's absent Distance placeholder is the HUD green
        // (clip @0:54: median #259B4A over the thin antialiased stroke, i.e. #16D424 ink),
        // not the yellow proximity colour used for a known distance. Known distances keep
        // the ScriptHUD red/yellow/green rule.
        Vector4 nextLimitDistanceInk = snapshot.NextLimitMetres is null
            ? DriverHudGreen : DriverNextLimitDistanceColour(snapshot);
        NextRow(1, "Distance:", snapshot.NextLimitDistance, nextLimitDistanceInk);
        NextRow(2, "Next Signal:", snapshot.NextSignal, DriverSignalValueColour(snapshot));
        NextRow(3, "Distance:", snapshot.NextSignalDistance,
            DriverSignalDistanceColour(snapshot));
        NextRow(4, "Gradient:", snapshot.Gradient, white);
        if (snapshot.Gradient != "--")
        {
            // Measured solid white 66x6 px bar at the zero position (x2807-2872, y462-467).
            _ui!.Rect(X(2807f),Y(462f)+cabShift,66f*scale,6f*scale,white);
        }
        if(variables.Count>0)
        {
            float rowTop=Y(DriverHudBox2BottomNative-9f)+cabShift+4f*density;
            DrawDriverVariableRows98(variables,second.X, valueRight, rowTop, second.Y+second.H, green,density);
        }
        DrawCouplerStrain98(w,h,second.Y+second.H);
    }

    private void DrawDriverTimeRow(float w,float h,string time)
    {
        var (x,y,s)=DriverHudTransform(w,h);
        float density=DriverHudFontDensity(w,h);
        DriverHudText(x+2620f*s,y+175f*s,"TIME:",DriverHudGreen,density);
        DriverHudText(x+2823f*s,y+175f*s,time,DriverHudGreen,density);
    }

    /// <summary>Use the recovered fixed14px Android sans recipe at the source
    /// touch density. No per-string stretch or synthetic bold strokes.</summary>
    private void DriverHudText(float x,float y,string text,Vector4 ink,float density,
        bool rightAlign=false)
    {
        float width = _ui!.AndroidTextWidth(text,density);
        float drawX = rightAlign ? x - width : x;
        _ui.AndroidText(drawX,y-2*density+density/2.4f,text,ink,density);
    }

    /// <summary>Last snapshot drawn, for the shell acceptance's field/format checks.</summary>
    private DriverTelemetrySnapshot? _driverTelemetry;

    internal DriverTelemetrySnapshot? DriverTelemetryDrawn => _driverTelemetry;
}
