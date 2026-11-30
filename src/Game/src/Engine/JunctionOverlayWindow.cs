using OpenTK.Mathematics;
using StbImageSharp;

namespace TrainzLab.Engine;

/// <summary>
/// J01 window wiring for <see cref="JunctionOverlay"/>. Everything the Driver
/// window needs lives in this file (plus one-line hooks in the existing
/// partials) so the integrator can merge it without disturbing other UI work.
/// </summary>
public sealed partial class TrainzLabWindow
{
    private JunctionOverlay? _junctionOverlay;
    private TurntableOverlay? _turntableOverlay;
    private bool _junctionOverlayVisible = true;
    /// <summary>Measured feathered-art values, read back by the acceptance
    /// check so the console/JSON records the same numbers as the assertion.</summary>
    private string _arrowArtMeasure = "feathered arrow art not measured";
    /// <summary>Last measured turntable arc band width (world metres), used by
    /// the scenario detail string.</summary>
    private float _turntableArcBand;

    /// <summary>Turntable name glyph scale. WORLD-FIX-1: the reference
    /// "Turntable 150" label is 119x14 px at 3200 (0.97 % of viewport
    /// height), i.e. a ~9 px bbox at 1600x900; the old 1.0 scale (24 px cell)
    /// rendered a 110x16 px bbox (1.78 %H). 0.5625 gives a 13.5 px cell.</summary>
    internal const float TurntableLabelTextScale = 0.5625f;

    /// <summary>Called whenever a live scene becomes available.</summary>
    private void InitJunctionOverlay()
    {
        if (_scene is null)
            return;
        _junctionOverlay?.Dispose();
        _junctionOverlay = _scene.TakePreparedJunctionOverlay97f11() ?? new JunctionOverlay(_scene.Assets);
        _turntableOverlay?.Dispose();
        _turntableOverlay = new TurntableOverlay();
    }

    // ---- TOOLBAR-TT-2 turntable presentation state (assertions/read-only) ----
    internal bool TurntablePresentationVisible =>
        _turntableOverlay is { Visible: true };
    internal int TurntablePresentationIndex =>
        _turntableOverlay?.TableIndex ?? -1;
    /// <summary>-1 anticlockwise, +1 clockwise, 0 idle, from the live deck.</summary>
    internal int TurntablePresentationTurning =>
        _turntableOverlay?.Turning ?? 0;
    internal float TurntablePresentationRing =>
        _turntableOverlay?.RingRadius ?? 0f;
    internal int TurntablePresentationTriangles =>
        _turntableOverlay?.TriangleCount ?? 0;
    internal const string TurntableName = "Turntable 150";

    /// <summary>Build + draw the world arrows after the scene pass. Safe in
    /// shell and viewer modes; the original textures are tinted per branch.</summary>
    private void DrawJunctionOverlayWorld()
    {
        if (_junctionOverlay is null || _camera is null)
            return;
        if ((_shellReferenceSize?.X??ClientSize.X) <= 0 || (_shellReferenceSize?.Y??ClientSize.Y) <= 0)
            return;
        // build97-fix2: arrows show as far as the world is drawn (original 0x3660dc), not only within 300 m.
        JunctionOverlay.ShowDistance97f2 = _shellSettings.RenderChunkDistanceMetres <= 0f ? 4000f
            : MathF.Max(JunctionOverlay.MaxDrawDistance, _shellSettings.RenderChunkDistanceMetres);
        // build97-fix9: built while hidden too (a held finger / the mouse shows a hidden junction), drawn with its fade.
#if TRAINZLAB_SURVEYOR_90S1
        if (_shellState == ShellStateKind.Surveyor && _surveyorEditor90 is { HasFault: false } editor)
            _junctionOverlay.BuildSurveyorBranches98(editor, _camera,
                (_shellReferenceSize?.X ?? ClientSize.X), (_shellReferenceSize?.Y ?? ClientSize.Y));
        else
#endif
            _junctionOverlay.Build(_network, _sim, ActiveShellTrain(), _camera,
                (_shellReferenceSize?.X??ClientSize.X), (_shellReferenceSize?.Y??ClientSize.Y), true);
        AdvanceJunctionFade97f9();
        if (_junctionOverlay.AnyVisible97f9)
        _junctionOverlay.Draw(_camera, (_shellReferenceSize?.X??ClientSize.X), (_shellReferenceSize?.Y??ClientSize.Y),_cameraService.MapObjectTarget89,(float)_environment.TotalSimSeconds);
        DrawTurntableOverlayWorld();
    }

    /// <summary>TOOLBAR-TT-2: the in-world turntable ring and the two curved
    /// live arrows. Built from the selected deck; hidden when none is selected
    /// or while a modal owns the screen.</summary>
    private void DrawTurntableOverlayWorld()
    {
        if (_turntableOverlay is null || _scene is null || _camera is null)
            return;
        int index = _turntableIndex >= 0 && _turntableIndex < _scene.Turntables.Tables.Count
            ? _turntableIndex : -1;
        // fix4: the original MOTurntable draws its arrows and name with the turntable itself (render
        // method 0x375004), so they are there whenever it is on screen. The phone has no U key, so with no
        // explicit selection show the nearest turntable in view from an outside camera.
        if (index < 0)
            index = NearestTurntableInView();
        TurntableNetwork.Table? table = index >= 0 ? _scene.Turntables.Tables[index] : null;
        bool visible = table is not null && _shellState == ShellStateKind.Driver &&
            !_quickDriveOpen && _driverAuxWindow is null && !_shellSettingsOpen &&
            !DriverFindVisible98;
        _turntableOverlay.Build(table, index, visible, _camera);
        if (visible)
            _turntableOverlay.Draw(_camera, (_shellReferenceSize?.X??ClientSize.X), (_shellReferenceSize?.Y??ClientSize.Y));
    }

    /// <summary>fix4: how far away a turntable may be for its arrows to show without selecting it.
    /// A port choice; the original fades the name label out with distance.</summary>
    internal const float TurntableAutoShowDistance = 200f;
    private int NearestTurntableInView()
    {
        if (_scene is null || _camera is null || (_shellReferenceSize?.X??ClientSize.X) <= 0 || (_shellReferenceSize?.Y??ClientSize.Y) <= 0)
            return -1;
        // Outside views only: the overlay draws without depth testing, so never over a cab interior.
        if (_driverCameraMode is not ("Free roaming view" or "Chase view" or "Lineside view"))
            return -1;
        Matrix4 viewProj = _camera.ViewMatrix * _camera.ProjectionMatrix((_shellReferenceSize?.X??ClientSize.X) / (float)(_shellReferenceSize?.Y??ClientSize.Y));
        var tables = _scene.Turntables.Tables;
        int best = -1;
        float bestDistance = TurntableAutoShowDistance;
        for (int i = 0; i < tables.Count; i++)
        {
            Vector3 pivot = tables[i].Record.Pivot;
            float distance = (pivot - _camera.Position).Length;
            if (distance >= bestDistance)
                continue;
            if (!JunctionOverlay.TryProject(viewProj, pivot, (_shellReferenceSize?.X??ClientSize.X), (_shellReferenceSize?.Y??ClientSize.Y), out Vector2 pixel, out _))
                continue;
            if (pixel.X < -0.25f * (_shellReferenceSize?.X??ClientSize.X) || pixel.X > 1.25f * (_shellReferenceSize?.X??ClientSize.X) ||
                pixel.Y < -0.25f * (_shellReferenceSize?.Y??ClientSize.Y) || pixel.Y > 1.25f * (_shellReferenceSize?.Y??ClientSize.Y))
                continue;
            best = i;
            bestDistance = distance;
        }
        return best;
    }

    // fix4: a pending tap on a turntable arrow (-1 anticlockwise, +1 clockwise), like JunctionTap.
    private int _turntableTapSide;
    private Vector2 _turntableTapStart;
    private int TurntableArrowAt(Vector2 logicalPoint)
    {
        if (_turntableOverlay is not { Visible: true } overlay || _camera is null || _ui is null)
            return 0;
        if (_shellState != ShellStateKind.Driver || DriverUiOwnsInput)
            return 0;
        if (ClientSize.X <= 0 || ClientSize.Y <= 0)
            return 0;
        Vector2 pixel = logicalPoint * MathF.Max(0.1f, _ui.Scale);
        Matrix4 viewProj = _camera.ViewMatrix * _camera.ProjectionMatrix(ClientSize.X / (float)ClientSize.Y);
        return overlay.HitArrow(viewProj, ClientSize.X, ClientSize.Y, pixel);
    }
    /// <summary>fix4: the original arrow click (0x373f08) turns the deck to the next/previous stop;
    /// this is the same command as the desktop [ and ] keys.</summary>
    private void ActivateTurntableArrow(int side)
    {
        if (_scene is null || _turntableOverlay is not { Visible: true } overlay)
            return;
        int index = overlay.TableIndex;
        if (index < 0 || index >= _scene.Turntables.Tables.Count)
            return;
        TurntableNetwork.Table table = _scene.Turntables.Tables[index];
        var result = _scene.Turntables.MoveToAdjacentAlignment(table, side > 0,
            (IEnumerable<Train>?)_scene.ViewerSim?.Trains ?? Enumerable.Empty<Train>());
        table.LastReason = result.Reason;
        _turntableMessage = result.Reason;
        PlayerMessage(result.Accepted ? result.Reason : "Turntable: " + result.Reason);
        DebugLog.Add(result.Accepted ? DebugSeverity.Info : DebugSeverity.Warning, "turntable", result.Reason);
        Console.WriteLine($"turntable-arrow: side {side} -> {result.Reason}");
        SaveTurntables();
    }

    /// <summary>Screen-space junction labels drawn with the recovered source font.</summary>
    private void DrawJunctionOverlayHud()
    {
        if (_ui is null)
            return;
        DrawTurntableHud();
        if (_junctionOverlay is null || !_junctionOverlay.AnyVisible97f9) // build97-fix9: labels fade with their arrows
            return;
        float scale = MathF.Max(0.1f, _ui.Scale);
        // TOOLBAR-TT-2: labels are separate white text clipped to the viewport,
        // so an arrow at the edge never paints text outside the frame.
        _ui.BeginClip(0f, 0f, ShellUiW, ShellUiH);
        foreach (JunctionOverlay.Label label in _junctionOverlay.Labels)
        {
            if (!label.Visible)
                continue;
            float fade97f9 = label.Alpha97f2 * _junctionOverlay.VertexAlpha97f9(label.Vertex); // build97-fix9
            if (fade97f9 <= 0f)
                continue;
            float textScale921=SwitchLabelLayout921.DistanceScale921((_shellReferenceSize?.Y??ClientSize.Y),
                OperatingSystem.IsAndroid()?MobileLayoutScale98:_shellSettings.HudScale,scale,label.Distance)*_junctionOverlay.HelperIconScale98;
            float shadow921=Math.Clamp(textScale921*scale*.7f,.25f,.9f)/scale;
            Vector2 p = label.Screen / scale;
            if (p.X < -200f || p.Y < -40f || p.X > ShellUiW + 200f ||
                p.Y > ShellUiH + 40f)
                continue;
            string text = label.Text;
            float width = _ui.TextWidth(text,textScale921);
            float x=Math.Clamp(p.X-width*.5f,2/scale,MathF.Max(2/scale,ShellUiW-width-2/scale));
            float y=Math.Clamp(p.Y-(24*textScale921-label.TextHeight/scale)*.5f,
                2/scale,MathF.Max(2/scale,ShellUiH-24*textScale921-2/scale));
            var outline=new Vector4(0,0,0,.9f*fade97f9); // build97-fix2: original label fade (build97-fix9: * overlay fade)
            _ui.Text(x-shadow921,y,text,outline,textScale921);
            _ui.Text(x+shadow921,y,text,outline,textScale921);
            _ui.Text(x,y-shadow921,text,outline,textScale921);
            _ui.Text(x,y+shadow921,text,outline,textScale921);
            _ui.Text(x,y,text,new Vector4(1,1,1,fade97f9),textScale921);
        }
        _ui.EndClip();
        // The caller paints HUD/dialogs above these world-projected labels
        // and retains the toolbar's opaque surface at its established layer.
    }

    /// <summary>TOOLBAR-TT-2: the turntable name is constant screen-space white
    /// text at the pivot (never the deck angle), ~9 px bbox at 1600x900
    /// (WORLD-FIX-1, reference 0.97 %H), with a one-pixel shadow but no plate
    /// or outline.</summary>
    private void DrawTurntableHud()
    {
        if (_turntableOverlay is not { Visible: true } turntable ||
            _camera is null || (_shellReferenceSize?.X??ClientSize.X) <= 0 || (_shellReferenceSize?.Y??ClientSize.Y) <= 0)
            return;
        Matrix4 viewProj = _camera.ViewMatrix *
            _camera.ProjectionMatrix((_shellReferenceSize?.X??ClientSize.X) / (float)(_shellReferenceSize?.Y??ClientSize.Y));
        if (!JunctionOverlay.TryProject(viewProj, turntable.Pivot,
                (_shellReferenceSize?.X??ClientSize.X), (_shellReferenceSize?.Y??ClientSize.Y), out Vector2 pixel, out _))
            return;
        float scale = MathF.Max(0.1f, _ui!.Scale);
        Vector2 p = pixel / scale;
        if (p.X < -160f || p.Y < -40f || p.X > ShellUiW + 160f ||
            p.Y > ShellUiH + 40f)
            return;
        float textScale=SwitchLabelLayout921.DistanceScale921((_shellReferenceSize?.Y??ClientSize.Y),
            OperatingSystem.IsAndroid()?MobileLayoutScale98:_shellSettings.HudScale,scale,(turntable.Pivot-_camera.Position).Length);
        float width = _ui.TextWidth(TurntableName, textScale);
        float x = p.X - width * 0.5f;
        float y = p.Y + 6f;
        _ui.BeginClip(0f, 0f, ShellUiW, ShellUiH);
        _ui.Text(x + 1f, y + 1f, TurntableName, new Vector4(0f, 0f, 0f, 0.7f),
            textScale);
        _ui.Text(x, y, TurntableName, Vector4.One, textScale);
        _ui.EndClip();
    }

    /// <summary>Overlay click routing: only in a live Driver session with no
    /// modal owning input, and only when no UI control claimed the press. The
    /// click is consumed even on refusal so it cannot leak into camera/train
    /// actions or a neighbouring overlay.</summary>
    private readonly JunctionTap _junctionTap = new();
    private JunctionOverlay.Arrow? JunctionArrowAt(Vector2 logicalPoint)
    {
        if (_junctionOverlay is null || _network is null || _ui is null)
            return null;
        if (_shellState != ShellStateKind.Driver)
            return null;
        if (!_junctionOverlayVisible)
            return DriverHiddenJunctionLeverAt98(logicalPoint);
        if (DriverUiOwnsInput)
            return null;
        float scale = MathF.Max(0.1f, _ui.Scale);
        Vector2 pixel = logicalPoint * scale;
        if (!_junctionOverlay.TryHit(pixel, out JunctionOverlay.Arrow arrow, 7f * scale))
            return null;
        return arrow;
    }
    private void ActivateJunctionArrow(JunctionOverlay.Arrow arrow)
    {
        if(_network is null || _junctionOverlay is null)return;
        string? name = _junctionOverlay.NameAt(arrow.Vertex);
        string label = name is null
            ? _network.JunctionLabel(arrow.Vertex)
            : $"{_network.JunctionLabel(arrow.Vertex)} {name}";
        bool accepted = arrow.CycleLever98
            ? ToggleJunctionSwitch(arrow.Vertex, arrow.Incoming, out string reason)
            : JunctionOverlay.Activate(_network, _sim, arrow, out reason);
        if (accepted)
        {
            if (!arrow.CycleLever98) _gslHost?.NotePlayerJunctionChange(arrow.Vertex);
            PlayerMessage(reason);
            Console.WriteLine($"junction-overlay: {label} click -> {reason}");
        }
        else
        {
            PlayerMessage($"Cannot switch {label}: {reason}");
            DebugLog.Add(DebugSeverity.Warning, "junction-overlay",
                $"Cannot switch {label}: {reason}");
            Console.WriteLine($"junction-overlay: {label} refused: {reason}");
        }
    }

    /// <summary>WORLD-FIX-1: measure the shipped feathered arrow art. Returns
    /// the median 10-90% alpha edge ramp (px on the 32x32 grid), the mean
    /// width of rows 27..30 over the max row width (the blunt-tail ratio) and
    /// the max row width. Missing art returns zeros so the check fails loudly.</summary>
    private static (float Ramp, float Tail, float Max) MeasureArrowArt(string path)
    {
        if (!File.Exists(path))
            return (0f, 0f, 0f);
        using FileStream fs = File.OpenRead(path);
        ImageResult img = ImageResult.FromStream(fs,
            ColorComponents.RedGreenBlueAlpha);
        int w = img.Width, h = img.Height;
        byte[] data = img.Data;
        var widths = new int[h];
        int maxWidth = 0;
        for (int y = 0; y < h; y++)
        {
            int n = 0;
            for (int x = 0; x < w; x++)
                if (data[(y * w + x) * 4 + 3] > 32)
                    n++;
            widths[y] = n;
            maxWidth = Math.Max(maxWidth, n);
        }
        float tail = 0f;
        int tailRows = 0;
        for (int y = 27; y <= 30 && y < h; y++)
        {
            tail += widths[y];
            tailRows++;
        }
        if (tailRows > 0)
            tail /= tailRows;
        var ramps = new List<float>();
        var row = new float[w];
        for (int y = 16; y <= 20 && y < h; y++)
        {
            int first = -1, last = -1;
            for (int x = 0; x < w; x++)
            {
                row[x] = data[(y * w + x) * 4 + 3] / 255f;
                if (row[x] > 0.13f)
                {
                    if (first < 0)
                        first = x;
                    last = x;
                }
            }
            if (first < 0)
                continue;
            float? left = CrossLevel(row, Math.Max(0, first - 5),
                Math.Min(w, first + 5), 0.9f, 0.1f);
            float? right = CrossLevel(row, Math.Max(0, last - 4),
                Math.Min(w, last + 5), 0.9f, 0.1f);
            if (left is float l)
                ramps.Add(l);
            if (right is float r)
                ramps.Add(r);
        }
        ramps.Sort();
        float ramp = ramps.Count == 0 ? 0f : ramps[ramps.Count / 2];
        return (ramp, maxWidth > 0 ? tail / maxWidth : 0f, maxWidth);
    }

    /// <summary>Sub-pixel distance between the <paramref name="high"/> and
    /// <paramref name="low"/> alpha crossings of one edge segment.</summary>
    private static float? CrossLevel(float[] values, int from, int to,
        float high, float low)
    {
        float? hi = null, lo = null;
        for (int i = from; i + 1 < to; i++)
        {
            float a = values[i], b = values[i + 1];
            if (a == b)
                continue;
            foreach ((float level, bool isHigh) in new[] { (high, true), (low, false) })
            {
                if ((a - level) * (b - level) > 0f)
                    continue;
                float at = i + (level - a) / (b - a);
                if (isHigh)
                    hi ??= at;
                else
                    lo ??= at;
            }
        }
        return hi is float h && lo is float l ? MathF.Abs(h - l) : null;
    }

    // ------------------------------------------------ junction-ui assertions
    // Geometry checks verify the chosen camera-plane primitive. They do not
    // establish native billboard orientation, world size, colour or alpha parity.

    private static bool Near(Vector4 a, Vector4 b) =>
        MathF.Abs(a.X - b.X) < .002f && MathF.Abs(a.Y - b.Y) < .002f &&
        MathF.Abs(a.Z - b.Z) < .002f && MathF.Abs(a.W - b.W) < .002f;

    private void QueueJunctionOverlayAcceptance(Func<int> vertexAt,
        Action<string, Action?, Func<bool>?, int> step,
        Action<string, Func<bool>, Func<string>?> assert,
        Action<string> capture)
    {
        int V() => vertexAt();
        Vector3 Junction() => _network!.Vertex(V());
        List<JunctionOverlay.Arrow> Arrows() => _junctionOverlay is null
            ? new List<JunctionOverlay.Arrow>()
            : _junctionOverlay.Arrows.Where(a => a.Vertex == V()).ToList();
        List<JunctionOverlay.Label> Labels() => _junctionOverlay is null
            ? new List<JunctionOverlay.Label>()
            : _junctionOverlay.Labels.ToList();

        int ExpectedRouteJunctionsInView()
        {
            if (_network is null || _camera is null || _sim is null ||
                ActiveShellTrain() is not Train train || ClientSize.X <= 0)
                return 0;
            Dictionary<int, int> arrivals = JunctionOverlay.ArrivalEdges(
                _network, train);
            Matrix4 viewProj = _camera.ViewMatrix * _camera.ProjectionMatrix(
                ClientSize.X / (float)ClientSize.Y);
            int count = 0;
            foreach (var pair in Enumerable.Range(0, _network.VertexCount).Select(v => new KeyValuePair<int,int>(v, 0)))
            {
                if (!_network.IsSwitch(pair.Key))
                    continue;
                Vector3 position = _network.Vertex(pair.Key);
                Vector3 to = position - _camera.Position;
                float distance = to.Length;
                if (distance > JunctionOverlay.MaxDrawDistance ||
                    distance <= 1e-3f)
                    continue;
                if (Vector3.Dot(to / distance, _camera.Forward) <= 0f)
                    continue;
                if (!JunctionOverlay.TryProject(viewProj, position, ClientSize.X,
                        ClientSize.Y, out Vector2 screen, out _))
                    continue;
                if (screen.X < -40f || screen.X > ClientSize.X + 40f ||
                    screen.Y < -40f || screen.Y > ClientSize.Y + 40f)
                    continue;
                count++;
            }
            return Math.Min(count, JunctionOverlay.MaxDrawnJunctions);
        }

        string billboardWhy = "";
        assert("junction quads retain the authored transverse axis", () =>
        {
            int v = V();
            if (_junctionOverlay is null || _network is null || _camera is null || v < 0)
                return false;
            var arrows = Arrows();
            if (arrows.Count < 2) return false;
            Vector3 axis = _junctionOverlay.VisualAxis(_network, v, arrows[0].Incoming);
            Vector3 origin = _junctionOverlay.VisualOrigin(_network, v);
            foreach (var arrow in arrows)
            {
                Vector3 across = arrow.Quad[3]-arrow.Quad[0];
                Vector3 upright = arrow.Quad[1]-arrow.Quad[0];
                Vector3 centre = (arrow.Quad[0]+arrow.Quad[2])*.5f;
                if (MathF.Abs(across.Length-5.25f)>.002f ||
                    MathF.Abs(upright.Length-5.25f)>.002f ||
                    MathF.Abs(Vector3.Dot(Vector3.Normalize(across),axis))<.999f ||
                    MathF.Abs(Vector3.Dot(Vector3.Normalize(upright),axis))>.001f ||
                    MathF.Abs(Vector3.Dot(Vector3.Normalize(upright),_camera.Forward))>.001f ||
                    MathF.Abs(centre.Y-origin.Y-2.10f)>.002f ||
                    (arrow.BaseAnchor-origin).Length>.002f ||
                    !_junctionOverlay.TryHit(arrow.HitPoint,out var hit) || hit.Edge!=arrow.Edge)
                { billboardWhy=$"edge{arrow.Edge}: axis/pivot/size/picking mismatch"; return false; }
            }
            return true;
        }, () => billboardWhy.Length>0 ? billboardWhy : "native default: square5.25m, centre height2.10m; source lever axis, independent pick lanes");

        assert("camera orbit preserves authored arrow sides", () =>
        {
            if (_junctionOverlay is null || _network is null || _camera is null || V()<0) return false;
            var before=Arrows(); int selected=_network.GetSwitchDirection(V(),before[0].Incoming);
            using var probe=new JunctionOverlay(_scene!.Assets);
            var other=new Camera(_camera.Position+new Vector3(40,25,40),0,0); other.LookAt(Junction());
            probe.Build(_network,_sim,ActiveShellTrain(),other,1600,900,true);
            foreach(var a in before)
            {
                var b=probe.Arrows.FirstOrDefault(x=>x.Vertex==V() && x.Edge==a.Edge);
                if(b is null || Vector3.Dot(Vector3.Normalize(a.Quad[3]-a.Quad[0]),
                    Vector3.Normalize(b.Quad[3]-b.Quad[0]))<.999f || b.Selected!=a.Selected) return false;
            }
            return _network.GetSwitchDirection(V(),before[0].Incoming)==selected;
        }, () => "world side/selection stable; camera projection may slant and foreshorten");

        assert("junction arrow art keeps the measured 10:29 shaft", () =>
        {
            List<JunctionOverlay.Arrow> arrows = Arrows();
            float shaft = JunctionOverlay.ArrowShaftWidth;
            float head = JunctionOverlay.ArrowHeadWidth;
            float visible = JunctionOverlay.VisibleArrowLength;
            bool constants = shaft is > 1.63f and < 1.65f &&
                head is > 3.93f and < 3.95f &&
                visible is > 4.75f and < 4.77f &&
                JunctionOverlay.VisibleArrowAspect is > 1.20f and < 1.22f &&
                MathF.Abs(shaft / head - 10f / 24f) < 0.01f &&
                MathF.Abs(visible / JunctionOverlay.BillboardWidth - 29f / 32f) <
                    0.01f;
            return arrows.Count > 0 && constants && arrows.All(a =>
                MathF.Abs(a.Length - JunctionOverlay.BillboardWidth) < 1e-3f &&
                MathF.Abs(a.Width - JunctionOverlay.BillboardHeight) < 1e-3f &&
                MathF.Abs(a.ShaftWidth - shaft) < 1e-3f &&
                MathF.Abs(a.HeadWidth - head) < 1e-3f);
        }, () => $"shaft {JunctionOverlay.ArrowShaftWidth:F2} m / length " +
                 $"{JunctionOverlay.VisibleArrowLength:F2} m, head " +
                 $"{JunctionOverlay.ArrowHeadWidth:F2} m, visible aspect " +
                 $"{JunctionOverlay.VisibleArrowAspect:F3}");

        assert("junction billboard follows the native default5.25m square", () =>
        {
            List<JunctionOverlay.Arrow> arrows = Arrows();
            bool size =
                MathF.Abs(JunctionOverlay.BillboardWidth - 5.25f) < .001f &&
                MathF.Abs(JunctionOverlay.BillboardHeight - 5.25f) < .001f &&
                MathF.Abs(JunctionOverlay.NativeCentreHeight - 2.10f) < .001f &&
                MathF.Abs(JunctionOverlay.BillboardAspect - 1f) < .001f;
            return arrows.Count > 0 && size && arrows.All(a =>
                MathF.Abs(a.Length - JunctionOverlay.BillboardWidth) < 1e-3f &&
                MathF.Abs(a.Width - JunctionOverlay.BillboardHeight) < 1e-3f);
        }, () => $"quad {JunctionOverlay.BillboardWidth:F2} m x " +
                 $"{JunctionOverlay.BillboardHeight:F2} m, visible " +
                 $"{JunctionOverlay.VisibleArrowLength:F2} m long, head " +
                 $"{JunctionOverlay.ArrowHeadWidth:F2} m, quad aspect " +
                 $"{JunctionOverlay.BillboardAspect:F3}");

        assert("junction touch mask retains its widened and feathered shape", () =>
        {
            string ui = Path.Combine(AppContext.BaseDirectory, "ui");
            (float Ramp, float Tail, float Max) on = MeasureArrowArt(
                Path.Combine(ui, "hud_junction_arrow_on_feathered.png"));
            (float Ramp, float Tail, float Max) off = MeasureArrowArt(
                Path.Combine(ui, "hud_junction_arrow_off_feathered.png"));
            bool ok = on.Ramp is > 2.0f and < 3.2f &&
                off.Ramp is > 2.0f and < 3.2f &&
                on.Tail >= 0.35f && off.Tail >= 0.35f && on.Max >= 22f;
            _arrowArtMeasure = $"on ramp {on.Ramp:F2} px tail {on.Tail:F2} " +
                $"max {on.Max:F0}; off ramp {off.Ramp:F2} px tail {off.Tail:F2} " +
                $"max {off.Max:F0}";
            return ok;
        }, () => _arrowArtMeasure);

        assert("ordinary junction arrows use the original green and red materials", () =>
        {
            List<JunctionOverlay.Arrow> arrows = Arrows();
            bool tints = Near(JunctionOverlay.SelectedTint, new Vector4(0f, 1f, 0f, 1f)) &&
                Near(JunctionOverlay.UnselectedTint, new Vector4(1f, 0f, 0f, 1f));
            if (_camera is null || arrows.Count == 0 || !tints) return false;
            return arrows.All(arrow =>
            {
                float depth = Vector3.Dot(arrow.BaseAnchor - _camera.Position, _camera.Forward);
                float expected = JunctionOverlay.ArrowOpacity98(depth > 0f ? 1f / depth : 0f, arrow.Selected);
                return MathF.Abs(arrow.Alpha - expected) < .001f;
            }) && JunctionOverlay.PackArrowOpacity98(JunctionOverlay.ArrowOpacity98(.01f, true)) == 76f / 255f &&
                JunctionOverlay.PackArrowOpacity98(JunctionOverlay.ArrowOpacity98(.004f, false)) == 204f / 255f;
        }, () => $"set {JunctionOverlay.SelectedTint}, reverse {JunctionOverlay.UnselectedTint}, " +
                 $"vertex alpha {string.Join(", ", Arrows().Select(a => a.Alpha.ToString("F3")))}");

        assert("junction label uses the measured 0.97 %H glyph cell", () =>
            MathF.Abs(JunctionOverlay.LabelTextScale - .5f) < .001f &&
            MathF.Abs(JunctionOverlay.LabelTextHeight - 12f) < .01f,
            () => $"labelScale={JunctionOverlay.LabelTextScale:F2} " +
                  $"labelHeight={JunctionOverlay.LabelTextHeight:F1} px " +
                  $"(cap ~{JunctionOverlay.LabelTextHeight * .72f:F1} px at 1600x900)");

        assert("junction billboards are not depth-tested and have no outline", () =>
            !JunctionOverlay.DepthTested && !JunctionOverlay.Outlined &&
            JunctionOverlay.LabelClipped, () =>
                  $"depthTested={JunctionOverlay.DepthTested} " +
                  $"outlined={JunctionOverlay.Outlined} " +
                  $"labelClipped={JunctionOverlay.LabelClipped}");

        assert("junction name sits between the arrows at measured cluster height", () =>
        {
            int v = V();
            if (_junctionOverlay is null || v < 0)
                return false;
            JunctionOverlay.Label? label = _junctionOverlay.Labels
                .FirstOrDefault(l => l.Vertex == v);
            List<JunctionOverlay.Arrow> arrows = Arrows();
            if (label is null || !label.Visible || arrows.Count == 0)
                return false;
            float top = arrows.Min(a => a.ScreenQuad.Min(p => p.Y));
            float bottom = arrows.Max(a => a.ScreenQuad.Max(p => p.Y));
            float left = arrows.Min(a => a.ScreenQuad.Min(p => p.X));
            float right = arrows.Max(a => a.ScreenQuad.Max(p => p.X));
            return MathF.Abs(label.ArrowTop - top) < 0.01f &&
                MathF.Abs(label.ArrowCenterX - (left + right) * 0.5f) < 0.01f &&
                MathF.Abs((label.Screen.Y + label.TextHeight * .5f - top) / (bottom - top) - .35f) < .02f &&
                label.Text == _junctionOverlay.NameAt(v);
        }, () =>
        {
            int v = V();
            JunctionOverlay.Label? label = _junctionOverlay?.Labels
                .FirstOrDefault(l => l.Vertex == v);
            return label is null ? "no label"
                : $"'{label.Text}' top {label.Screen.Y:F1}, arrow top " +
                  $"{label.ArrowTop:F1}, glyph height {label.TextHeight:F1}, " +
                  $"gap {label.Gap:F1} px";
        });

        Camera.Pose saved = default;
        int settleAt = -1;
        step("junction comparison camera", () =>
        {
            int v = V();
            if (_camera is null || _network is null || v < 0)
                return;
            saved = _camera.CapturePose();
            Vector3 vtx = Junction();
            Train? train = ActiveShellTrain();
            Vector3 approach = new(1f, 0f, 1f);
            if (train is not null)
                approach = _network.PositionAt(train.FrontPose) - vtx;
            approach.Y = 0f;
            if (approach.LengthSquared < 1e-6f)
                approach = new Vector3(0f, 0f, -1f);
            approach = Vector3.Normalize(approach);
            // Reproducible diagnostic view. This is NOT a pose match to an
            // original camera: the old 45 px claim measured a distant marker
            // and ignored the 338x253 / 371x301 foreground pair in that frame.
            Vector3 flatApproach = approach;
            flatApproach.Y = 0f;
            if (flatApproach.LengthSquared < 1e-6f)
                flatApproach = new Vector3(0f, 0f, -1f);
            flatApproach = Vector3.Normalize(flatApproach);
            Vector3 target = vtx + Vector3.UnitY * 3f;
            Vector3 eye = vtx + flatApproach * 140f + Vector3.UnitY * 9f;
            // AVD-6b: "Free roaming view" is only the UI camera-mode hint the
            // camera owner/free-camera integration expects; this pose is the scripted
            // 140 m out / 9 m up reference comparison view, not a user free-roam.
            _driverCameraMode = "Free roaming view";
            TeleportCamera(target, eye - target);
            // Rebuild the overlay for the new pose immediately: the scenario
            // steps that follow (multi-junction, label, framing asserts) would
            // otherwise read the last render's arrows, which were built from the
            // previous camera.
            _junctionOverlay?.Build(_network, _sim, ActiveShellTrain(), _camera,
                Math.Max(1, ClientSize.X), Math.Max(1, ClientSize.Y),
                _junctionOverlayVisible);
            settleAt = _shellFrame + 3;
        }, () => settleAt >= 0 && _shellFrame >= settleAt, 30);

        assert("nearby visible junctions include neighbouring branches", () =>
        {
            if (_junctionOverlay is null || _network is null || _camera is null ||
                _sim is null)
                return false;
            Train? train = ActiveShellTrain();
            if (train is null)
                return false;
            Dictionary<int, int> arrivals = JunctionOverlay.ArrivalEdges(
                _network, train);
            int expected = ExpectedRouteJunctionsInView();
            int drawn = _junctionOverlay.DrawnJunctionCount;
            bool validApproaches = _junctionOverlay.Arrows.All(a =>
                JunctionOverlay.ValidApproach(_network, a.Vertex, a.Incoming));
            // The measured reference draws 2-4 junctions at once, so when the
            // route-ahead set has >=2 in view the overlay must draw >=2, not the
            // single nearest junction.
            bool multi = expected < 2 || drawn >= 2;
            return expected >= 1 && drawn == expected && validApproaches && multi;
        }, () => $"drawn junctions {_junctionOverlay?.DrawnJunctionCount}, " +
                 $"route-ahead in view {ExpectedRouteJunctionsInView()}, " +
                 $"labels {Labels().Count}, arrows " +
                 $"{_junctionOverlay?.Arrows.Count}");

        assert("one label per drawn junction, no extra name tag", () =>
        {
            if (_junctionOverlay is null || _network is null)
                return false;
            List<int> vertices = _junctionOverlay.Arrows
                .Select(a => a.Vertex).Distinct().ToList();
            List<int> named = vertices.Where(x =>
            {
                string? name = _junctionOverlay.NameAt(x);
                return name is not null && name.Length > 0;
            }).ToList();
            List<JunctionOverlay.Label> labels = Labels();
            bool count = labels.Count == named.Count;
            bool unique = labels.Select(l => l.Vertex).Distinct().Count() ==
                labels.Count;
            bool drawn = labels.All(l => vertices.Contains(l.Vertex));
            bool covered = named.All(x => labels.Any(l => l.Vertex == x));
            return count && unique && drawn && covered;
        }, () => $"{Labels().Count} label record(s) for " +
                 $"{_junctionOverlay?.DrawnJunctionCount} drawn junction(s); " +
                 string.Join(",", Labels().Select(l => $"v{l.Vertex}:{l.Text}")));

        assert("junction comparison framing keeps the pair and label in frame", () =>
        {
            if (_junctionOverlay is null || _camera is null)
                return false;
            List<JunctionOverlay.Arrow> arrows = Arrows();
            if (arrows.Count < 2)
                return false;
            foreach (JunctionOverlay.Arrow arrow in arrows)
                foreach (Vector2 p in arrow.ScreenQuad)
                    if (p.X < 0f || p.X > ClientSize.X || p.Y < 48f ||
                        p.Y > ClientSize.Y - 120f)
                        return false;
            JunctionOverlay.Label? label = _junctionOverlay.Labels
                .FirstOrDefault(l => l.Vertex == V());
            return label is not null && label.Visible &&
                label.Screen.Y >= 50f &&
                label.Screen.Y + label.TextHeight <=
                    arrows.Max(a => a.ScreenQuad.Max(p => p.Y)) + 0.01f;
        }, () =>
        {
            List<JunctionOverlay.Arrow> arrows = Arrows();
            float top = arrows.Count == 0 ? 0f
                : arrows.Min(a => a.ScreenQuad.Min(p => p.Y));
            float bottom = arrows.Count == 0 ? 0f
                : arrows.Max(a => a.ScreenQuad.Max(p => p.Y));
            JunctionOverlay.Label? label = _junctionOverlay?.Labels
                .FirstOrDefault(l => l.Vertex == V());
            return $"quads y {top:F0}..{bottom:F0} of 48..{ClientSize.Y - 120}, " +
                $"label y {label?.Screen.Y:F0}+{label?.TextHeight:F0}";
        });
        string? comparisonMarkers = null;
        assert("junction comparison projection follows camera depth", () =>
        {
            List<JunctionOverlay.Arrow> arrows = Arrows();
            if (arrows.Count == 0)
                return false;
            JunctionOverlay.Arrow a = arrows[0];
            float pw = (a.ScreenQuad[3] - a.ScreenQuad[0]).Length;
            float ph = (a.ScreenQuad[1] - a.ScreenQuad[0]).Length;
            comparisonMarkers = $"quad {pw:F0}x{ph:F0} px";
            // Projection regression only; original camera distance is unknown.
            // The upright5.25m edge is perpendicular to camera forward, so its
            // two endpoints share depth. Its projected pixel length follows
            // the pinhole focal law, independent of the diagnostic site pose.
            // The former fixed24.8px expectation assumed an obsolete front end.
            if(_camera is null)return false;
            float depth=Vector3.Dot(a.Quad[0]-_camera.Position,_camera.Forward);
            float focal=ClientSize.Y*.5f/MathF.Tan(
                MathHelper.DegreesToRadians(_camera.EffectiveFovDegrees)*.5f);
            float expect=JunctionOverlay.BillboardHeight*focal/depth;
            comparisonMarkers+=$"; native upright5.25m, depth {depth:F3}m, expected {expect:F3}px";
            return depth>0&&float.IsFinite(pw)&&pw>0&&
                float.IsFinite(ph)&&MathF.Abs(ph-expect)<.5f;
        }, () => comparisonMarkers ?? "no arrows");
        capture("junction-arrow-detail");
        // Close three-quarter diagnostic of the authored lever pivot and
        // cylindrical billboard. This is not an original-camera pose match.
        int anchorAt = -1;
        step("junction close-up anchor view", () =>
        {
            int v = V();
            if (_camera is null || _network is null || v < 0)
                return;
            Vector3 vtx = Junction();
            Train? train = ActiveShellTrain();
            Vector3 approach = train is null
                ? new Vector3(0f, 0f, -1f)
                : _network.PositionAt(train.FrontPose) - vtx;
            approach.Y = 0f;
            if (approach.LengthSquared < 1e-6f)
                approach = new Vector3(0f, 0f, -1f);
            approach = Vector3.Normalize(approach);
            Vector3 side = Vector3.Normalize(
                Vector3.Cross(Vector3.UnitY, approach));
            Vector3 target = vtx + Vector3.UnitY * 1.5f;
            Vector3 eye = vtx + side * 18f - approach * 10f +
                Vector3.UnitY * 4.5f;
            _driverCameraMode = "Free roaming view";
            TeleportCamera(target, eye - target);
            _junctionOverlay?.Build(_network, _sim, ActiveShellTrain(),
                _camera, Math.Max(1, ClientSize.X), Math.Max(1, ClientSize.Y),
                _junctionOverlayVisible);
            anchorAt = _shellFrame + 3;
        }, () => anchorAt >= 0 && _shellFrame >= anchorAt, 30);
        assert("junction billboard pivot follows the authored lever", () =>
        {
            int v = V();
            if (v < 0)
                return false;
            Vector3 lever = _junctionOverlay!.VisualOrigin(_network!, v);
            List<JunctionOverlay.Arrow> arrows = Arrows();
            if (_options.ShellCaptureDir is string dir && _junctionOverlay is not null)
            {
                Directory.CreateDirectory(dir);
                File.WriteAllText(Path.Combine(dir, "junction-geometry.json"),
                    System.Text.Json.JsonSerializer.Serialize(new
                    {
                        viewport = new[] { ClientSize.X, ClientSize.Y }, focus = V(),
                        camera = _camera is null ? null : new { position = new[]{_camera.Position.X,_camera.Position.Y,_camera.Position.Z}, _camera.Yaw, _camera.Pitch, _camera.EffectiveFovDegrees },
                        arrows = _junctionOverlay.Arrows.Select(a => new
                        {
                            a.Vertex, a.Incoming, a.Edge, a.Selected,
                            origin = new[]{a.BaseAnchor.X,a.BaseAnchor.Y,a.BaseAnchor.Z},
                            world = a.Quad.Select(p=>new[]{p.X,p.Y,p.Z}), depths=a.ScreenDepths,
                            quad = a.ScreenQuad.Select(p => new[] { p.X, p.Y }),
                            hit = new[] { a.HitPoint.X, a.HitPoint.Y },
                        }),
                        labels = _junctionOverlay.Labels.Select(l => new
                        { l.Vertex, l.Text, x = l.Screen.X, y = l.Screen.Y, l.TextHeight }),
                    }, new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
            }
            return arrows.Count > 0 && arrows.All(a =>
                (a.BaseAnchor-lever).Length < .002f &&
                MathF.Abs(a.TailGroundY-lever.Y)<.002f && MathF.Abs(a.TipGroundY-lever.Y)<.002f);
        }, () => $"source lever origin {Arrows().FirstOrDefault()?.BaseAnchor}");
        capture("junction-anchor-close");
        foreach (int angle in new[] { 0, 45, 90, 135 })
        {
            int degrees = angle;
            step($"junction authored-axis orbit {degrees}", () =>
            {
                int v = V();
                if (_junctionOverlay is null || _network is null || _camera is null || v < 0) return;
                var arrow = Arrows().FirstOrDefault();
                if (arrow is null) return;
                Vector3 origin = _junctionOverlay.VisualOrigin(_network, v);
                Vector3 axis = _junctionOverlay.VisualAxis(_network, v, arrow.Incoming);
                Vector3 longitudinal = Vector3.Cross(Vector3.UnitY, axis);
                float radians = MathHelper.DegreesToRadians(degrees);
                Vector3 target = origin + Vector3.UnitY * 2.10f;
                Vector3 eye = origin + (axis*MathF.Sin(radians)+longitudinal*MathF.Cos(radians))*28f + Vector3.UnitY*12f;
                TeleportCamera(target, eye-target);
                _junctionOverlay.Build(_network, _sim, ActiveShellTrain(), _camera,
                    Math.Max(1,ClientSize.X),Math.Max(1,ClientSize.Y),true);
            }, () => true, 3);
            assert($"junction orbit {degrees} retains finite authored controls", () =>
            {
                var arrows = Arrows();
                return arrows.Count >= 2 && arrows.All(a=>a.ScreenQuad.Length==4 &&
                    a.ScreenQuad.All(p=>float.IsFinite(p.X)&&float.IsFinite(p.Y)) &&
                    (a.BaseAnchor-_junctionOverlay!.VisualOrigin(_network!,V())).Length<.002f);
            }, () => "diagnostic orbit; not an original-camera pose match");
            step($"write junction orbit {degrees} geometry", () =>
                WriteJunctionVisualGeometry($"junction-angle-{degrees:000}.json"), () => true, 1);
            capture($"junction-angle-{degrees:000}");
        }
        step("restore junction camera", () =>
        {
            if (_camera is null)
                return;
            _camera.RestorePose(saved);
            AdoptFreeCameraPose();
        }, () => true, 2);
    }

    private void WriteJunctionVisualGeometry(string name)
    {
        if (_options.ShellCaptureDir is not string dir || _camera is null || _junctionOverlay is null) return;
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir,name),System.Text.Json.JsonSerializer.Serialize(new
        {
            viewport=new[]{ClientSize.X,ClientSize.Y},
            camera=new {position=new[]{_camera.Position.X,_camera.Position.Y,_camera.Position.Z},_camera.Yaw,_camera.Pitch,_camera.EffectiveFovDegrees},
            arrows=_junctionOverlay.Arrows.Select(a=>new {a.Vertex,a.Incoming,a.Edge,a.Selected,
                origin=new[]{a.BaseAnchor.X,a.BaseAnchor.Y,a.BaseAnchor.Z},
                world=a.Quad.Select(p=>new[]{p.X,p.Y,p.Z}),quad=a.ScreenQuad.Select(p=>new[]{p.X,p.Y}),
                depths=a.ScreenDepths,hit=new[]{a.HitPoint.X,a.HitPoint.Y},a.ScreenAngle}),
            labels=_junctionOverlay.Labels.Select(l=>new {l.Vertex,l.Text,x=l.Screen.X,y=l.Screen.Y,l.TextHeight}),
        },new System.Text.Json.JsonSerializerOptions{WriteIndented=true}));
    }

    // ------------------------------------------------- signal-closeup scenario
    // WORLD-FIX-1: the reference signal head was UNVERIFIED in build-63 (no
    // close-up existed; the only signal in the comparison run was 25x62 px at
    // an oblique angle). This scenario frames the signal the HUD calls "Next
    // Signal" at ~6 m so the 3-aspect housing geometry, the single lit aspect
    // and the HUD aspect word can be measured against
    // Driver/Signals/Screenshot_2026-10-20-19-40-30-671 (housing 320x682 px,
    // aspect 0.47). The reference frame shows green AND red lit simultaneously
    // while the HUD says Green - a reference quirk; the port enforces one
    // aspect and records it here.

    private void BuildSignalCloseupScenario(
        Action<string, Action?, Func<bool>?, int> stepRaw,
        Action<string> capture,
        Action<string, Func<bool>, Func<string>?> assertRaw,
        Action<int, string> waitFrames,
        Action<ShellStateKind, string, int> waitState)
    {
        void Step(string label, Action? run = null, Func<bool>? done = null,
            int max = 900) => stepRaw(label, run, done, max);
        void Assert(string label, Func<bool> ok, Func<string>? detail = null) =>
            assertRaw(label, ok, detail);

        int signalIndex = -1;
        Vector3 head = default;
        Vector3 facing = default;
        float cameraDistance = 0f;
        float headWidthPx = 0f;
        float headHeightPx = 0f;
        float headAspect = 0f;
        int litLamps = 0;
        string litColour = "";
        string litWord = "";
        string hudWord = "";
        int hudState = -1;
        float hudMetres = 0f;
        bool hudDecided = false;
        float signalMetres = 0f;
        string geometry = "not framed";

        Step("load signal route", () => BeginShellLoad(
            _shellMenu!.Sessions(_options.MapId ?? "british-midlands").First()));
        waitState(ShellStateKind.Driver, "signal close-up", 4800);
        waitFrames(30, "native signal pose settled");
        Assert("native signal host present", () =>
            _gslHost is { Available: true } && _gslHost.Signals.Count > 0 &&
            _scene is { SignalLamps.Count: > 0 }, () =>
                $"{_gslHost?.Signals.Count ?? 0} signals, " +
                $"{_scene?.SignalLamps.Count ?? 0} lamp anchors");

        Step("frame the HUD's next signal head at 6 m", () =>
        {
            if (_scene is null || _network is null || _gslHost is null ||
                _camera is null)
                return;
            Train? train = ActiveShellTrain();
            if (train is null)
                return;
            DriverTelemetrySnapshot telemetry = ReadDriverTelemetry(force:true);
            hudWord = telemetry.NextSignal;
            hudState = telemetry.NextSignalState ?? -1;
            hudDecided = telemetry.NextSignalDecided;
            hudMetres = telemetry.NextSignalMetres ?? 0f;
            Vector3 front = _network.PositionAt(train.FrontPose);
            Vector3 travel = Vector3.Normalize(
                _network.DirectionAt(train.FrontPose) * train.FrontPoseTravelSign);
            // The HUD's word is the authority for which signal is "next": use the
            // producer's own selected index (the same list/selection the HUD word
            // comes from), falling back to the nearest ahead signal scored against
            // the HUD's distance row when the producer named none.
            if (telemetry.NextSignalIndex >= 0 &&
                telemetry.NextSignalIndex < _gslHost.Signals.Count)
            {
                signalIndex = telemetry.NextSignalIndex;
                signalMetres = (_gslHost.Signals[signalIndex].Position - front).Length;
            }
            float best = float.MaxValue;
            for (int i = 0; signalIndex < 0 && i < _gslHost.Signals.Count; i++)
            {
                GslSignalInfo info = _gslHost.Signals[i];
                Vector3 delta = info.Position - front;
                float distance = delta.Length;
                if (distance <= 0.1f || Vector3.Dot(delta, travel) <= 0f)
                    continue;
                float score = hudMetres > 0f
                    ? MathF.Abs(distance - hudMetres)
                    : distance;
                if (score < best)
                {
                    best = score;
                    signalIndex = i;
                    signalMetres = distance;
                }
            }
            if (signalIndex < 0)
            {
                geometry = "no authored signal ahead of the train";
                return;
            }
            SignalLampAnchor? anchor = _scene.SignalLamps
                .FirstOrDefault(a => a.ObjId == signalIndex);
            if (anchor is null)
            {
                geometry = $"no lamp anchor for signal {signalIndex}";
                return;
            }
            head = anchor.Position;
            facing = anchor.Facing ?? travel;
            facing.Y = 0f;
            facing = facing.LengthSquared > 1e-6f
                ? Vector3.Normalize(facing) : travel;
            // Six metres in front of the signal face, level with the housing
            // centre, looking slightly down onto it.
            _driverCameraMode = "Free roaming view";
            Vector3 eye = head + facing * 6f - Vector3.UnitY * 1.2f;
            _camera.Position = eye;
            _camera.LookAt(head - Vector3.UnitY * 1.6f);
            AdoptFreeCameraPose();
            cameraDistance = (eye - head).Length;
            MeasureSignalHead(signalIndex, head, out headWidthPx, out headHeightPx,
                out headAspect, out geometry);
            litLamps = 0;
            litColour = "";
            foreach (SignalLampDraw lamp in _lampDraws)
            {
                if ((lamp.Center - head).Length > 2.5f)
                    continue;
                litLamps++;
                litColour = $"{lamp.Color.X:F2},{lamp.Color.Y:F2},{lamp.Color.Z:F2}";
            }
            GslSignalState? state = signalIndex < _gslHost.States.Count
                ? _gslHost.States[signalIndex] : null;
            litWord = DriverSignalWord(state?.State ?? 0) ?? "Red";
            Console.WriteLine($"signal-closeup: index {signalIndex} kuid " +
                $"{_gslHost.Signals[signalIndex].Kuid} name " +
                $"'{_gslHost.Signals[signalIndex].Name}' at {head} " +
                $"dist {cameraDistance:F2} m; housing {headWidthPx:F0}x" +
                $"{headHeightPx:F0} px aspect {headAspect:F3}; state " +
                $"{state?.State} decided {state?.Decided} word {litWord}; " +
                $"lamps {litLamps} colour {litColour}; HUD '{hudWord}' " +
                $"state {hudState} index {telemetry.NextSignalIndex} " +
                $"decided {hudDecided} {hudMetres:F1} m; " +
                geometry);
        });
        waitFrames(4, "signal close-up settle");
        Assert("signal close-up frames a 3-aspect head at ~6 m", () =>
            signalIndex >= 0 && cameraDistance is > 5f and < 8f &&
            headHeightPx >= 250f && headWidthPx >= 80f,
            () => $"index {signalIndex}, camera {cameraDistance:F2} m, housing " +
                $"{headWidthPx:F0}x{headHeightPx:F0} px, {geometry}");
        Assert("signal housing matches the measured 0.47 aspect", () =>
            signalIndex >= 0 && headAspect is > 0.38f and < 0.58f,
            () => $"housing aspect {headAspect:F3} (reference 320x682 = 0.47), " +
                $"{headWidthPx:F0}x{headHeightPx:F0} px, {geometry}");
        Assert("exactly one signal aspect is lit", () =>
            signalIndex >= 0 && litLamps == 1 && litColour.Length > 0,
            () => $"{litLamps} additive lamp draw(s) within 2.5 m of the head, " +
                $"colour {litColour}; port state word '{litWord}' (reference " +
                "frame shows green+red together - recorded reference quirk)");
        capture("signal-closeup");
        Assert("HUD Next Signal names the lit aspect of the framed head", () =>
            signalIndex >= 0 && hudWord is "Red" or "Yellow" or "Green" &&
            hudWord == litWord,
            () => $"HUD '{hudWord}' (state {hudState}, decided {hudDecided}, " +
                $"{hudMetres:F1} m) vs framed signal {signalIndex} word " +
                $"'{litWord}' at {signalMetres:F1} m straight; port enforces " +
                "one aspect");
    }

    /// <summary>Project the framed signal's housing sub-meshes and return the
    /// screen bbox. Signal assets contribute a tall post plus the 3-aspect head;
    /// the head is the union of sub-meshes shorter than 3.5 m whose top sits at
    /// the lamp anchor, so the post does not inflate the housing aspect.</summary>
    private void MeasureSignalHead(int signalIndex, Vector3 head, out float widthPx,
        out float heightPx, out float aspect, out string detail)
    {
        widthPx = 0f;
        heightPx = 0f;
        aspect = 0f;
        detail = "no scene";
        if (_scene is null || _camera is null || ClientSize.X <= 0 ||
            ClientSize.Y <= 0)
            return;
        Matrix4 viewProj = _camera.ViewMatrix *
            _camera.ProjectionMatrix(ClientSize.X / (float)ClientSize.Y);
        float minX = float.MaxValue, maxX = float.MinValue;
        float minY = float.MaxValue, maxY = float.MinValue;
        int parts = 0;
        var names = new List<string>();
        foreach (SceneryBatch batch in _scene.SceneryBatches)
        {
            if (!batch.MeshName.Contains("signal", StringComparison.OrdinalIgnoreCase))
                continue;
            for (int i = 0; i < batch.WorldMin.Length; i++)
            {
                Vector3 lo = batch.WorldMin[i], hi = batch.WorldMax[i];
                if (MathF.Abs((lo.X + hi.X) * 0.5f - head.X) > 1.5f ||
                    MathF.Abs((lo.Z + hi.Z) * 0.5f - head.Z) > 1.5f)
                    continue;
                float top = hi.Y;
                float subHeight = hi.Y - lo.Y;
                if (subHeight > 3.5f || MathF.Abs(top - (head.Y + 0.6f)) > 1.2f)
                    continue;
                names.Add($"{batch.MeshName}[{subHeight:F1}m]");
                parts++;
                for (int corner = 0; corner < 8; corner++)
                {
                    Vector3 p = new(
                        (corner & 1) == 0 ? lo.X : hi.X,
                        (corner & 2) == 0 ? lo.Y : hi.Y,
                        (corner & 4) == 0 ? lo.Z : hi.Z);
                    if (!JunctionOverlay.TryProject(viewProj, p, ClientSize.X,
                            ClientSize.Y, out Vector2 screen, out _))
                        continue;
                    minX = MathF.Min(minX, screen.X);
                    maxX = MathF.Max(maxX, screen.X);
                    minY = MathF.Min(minY, screen.Y);
                    maxY = MathF.Max(maxY, screen.Y);
                }
            }
        }
        if (parts == 0 || maxX <= minX || maxY <= minY)
        {
            detail = "no housing sub-mesh at the lamp anchor";
            return;
        }
        widthPx = maxX - minX;
        heightPx = maxY - minY;
        aspect = widthPx / MathF.Max(1f, heightPx);
        detail = $"{parts} housing part(s) {string.Join(",", names)}; screen " +
            $"{widthPx:F0}x{heightPx:F0} px";
    }
}
