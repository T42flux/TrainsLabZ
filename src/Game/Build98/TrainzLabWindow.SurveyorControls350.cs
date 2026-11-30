#if TRAINZLAB_SURVEYOR_90S1
using OpenTK.Mathematics;
using TrainzLab.Platform;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private const float EnvironmentDropListHeight350 = 180, EnvironmentDropRowHeight350 = 16;
    private const string EnvironmentDropScrollHit350 = "list-scroll:environment350";

    private delegate void EnvironmentDropHit350(string id, float x, float y, float width, float height,
        Action run, bool enabled);

    private static bool EnvironmentDropField350(SvDialog96 dialog, string key) =>
        dialog.Def.Name == "EditWorld" && key is "ENVI" or "WTER";

    private static void ToggleEnvironmentDrop350(SvDialog96 dialog, string key)
    {
        if (dialog.OpenEnvironmentDrop350 == key)
        {
            dialog.OpenEnvironmentDrop350 = null;
            return;
        }
        dialog.OpenEnvironmentDrop350 = key;
        int last = EnvironmentDropLast350(dialog.Options[key].Length);
        dialog.EnvironmentDropScroll350 = Math.Clamp(dialog.Choice.GetValueOrDefault(key), 0, last);
    }

    private static int EnvironmentDropLast350(int count) =>
        Math.Max(0, count - (int)(EnvironmentDropListHeight350 / EnvironmentDropRowHeight350));

    private static void SelectSurveyorDialogChoice350(SvDialog96 dialog, string key, int choice)
    {
        dialog.Choice[key] = choice;
        if (dialog.Commands.TryGetValue(key + ":select", out var select)) select();
        if (dialog.Commands.TryGetValue(key + ":change", out var change)) change();
    }

    private static bool EnvironmentDropBounds350(SvDialog96 dialog, out Vector4 box, out string key,
        out string[] rows)
    {
        box = default;
        string field = dialog.OpenEnvironmentDrop350 ?? "";
        key = field;
        if (dialog.Pane != 2 || key.Length == 0 || !dialog.Options.TryGetValue(key, out var choices) || choices.Length == 0)
        {
            rows = Array.Empty<string>();
            return false;
        }
        rows = choices;
        var element = dialog.Def.Elements.First(e => e.Key == field);
        var pane = PaneOffset97f10(dialog.Def, element);
        var origin = SurveyorDialogOrigin97f11(dialog);
        float k = dialog.K;
        float x = origin.X + (pane.X + element.X) * k, y = origin.Y + (pane.Y + element.Y) * k;
        float height = MathF.Min(EnvironmentDropListHeight350, choices.Length * EnvironmentDropRowHeight350) * k;
        float top = y + (element.H + 2) * k;
        if (top + height > origin.Y + dialog.Def.H * k) top = y - 2 * k - height;
        box = new(x, top, element.W * k, height);
        return true;
    }

    private void LayoutEnvironmentDrop350(SvDialog96 dialog, EnvironmentDropHit350 hit)
    {
        if (!EnvironmentDropBounds350(dialog, out var box, out var key, out var rows)) return;
        float k = dialog.K, rowHeight = EnvironmentDropRowHeight350 * k;
        int last = EnvironmentDropLast350(rows.Length);
        float rowWidth = box.Z - (last > 0 ? 16 * k : 0);
        int first = dialog.EnvironmentDropScroll350;
        for (int row = 0; row < MathF.Ceiling(box.W / rowHeight) && first + row < rows.Length; row++)
        {
            int choice = first + row;
            hit("environment-choice350:" + choice, box.X, box.Y + row * rowHeight, rowWidth,
                MathF.Min(rowHeight, box.W - row * rowHeight), () =>
                {
                    dialog.OpenEnvironmentDrop350 = null;
                    SelectSurveyorDialogChoice350(dialog, key, choice);
                }, true);
        }
        if (last == 0) return;
        float x = box.X + rowWidth;
        hit("environment-up350", x, box.Y, 16 * k, 16 * k,
            () => dialog.EnvironmentDropScroll350 = Math.Max(0, first - 1), first > 0);
        hit("environment-down350", x, box.Y + box.W - 16 * k, 16 * k, 16 * k,
            () => dialog.EnvironmentDropScroll350 = Math.Min(last, first + 1), first < last);
        _svDialogScroll97f12.Add(EnvironmentDropScrollHit350,(box,last));
        hit(EnvironmentDropScrollHit350,x,box.Y+16*k,16*k,box.W-32*k,()=>{},true);
    }

    private void DrawEnvironmentDrop350(SvDialog96 dialog)
    {
        if (!EnvironmentDropBounds350(dialog, out var box, out var key, out var rows)) return;
        var ui = _ui!;
        float k = dialog.K, rowHeight = EnvironmentDropRowHeight350 * k;
        int last = EnvironmentDropLast350(rows.Length);
        float rowWidth = box.Z - (last > 0 ? 16 * k : 0);
        NativeWell(box.X, box.Y, box.Z, box.W, k);
        ui.BeginClip(box.X + 2 * k, box.Y, rowWidth - 4 * k, box.W);
        try
        {
            int first = dialog.EnvironmentDropScroll350;
            int selected = dialog.Choice.GetValueOrDefault(key);
            for (int row = 0; row < MathF.Ceiling(box.W / rowHeight) && first + row < rows.Length; row++)
            {
                int choice = first + row;
                float y = box.Y + row * rowHeight;
                ui.AndroidText(box.X + 4 * k, y + (rowHeight - 14 * k) / 2, rows[choice],
                    choice == selected ? Vector4.One : new Vector4(.6f, .65f, .7f, 1), k);
            }
        }
        finally { ui.EndClip(); }
        if (last == 0) return;
        float x = box.X + rowWidth;
        ui.Rect(x, box.Y + 4 * k, 16 * k, box.W - 8 * k, new Vector4(.2f, .2f, .2f, .65f));
        float thumbY = box.Y + (16 + (box.W / k - 48) * dialog.EnvironmentDropScroll350 / last) * k;
        DriverImage("hud_sv93_scrollbar.png", x, thumbY, 16 * k, 16 * k);
        DrawSurveyorScrollArrow350("editor-host:sv96dlg:environment-up350", x, box.Y, 16 * k, 16 * k, true);
        DrawSurveyorScrollArrow350("editor-host:sv96dlg:environment-down350", x, box.Y + box.W - 16 * k, 16 * k, 16 * k, false);
    }

    private void DrawSurveyorScrollArrow350(string id, float x, float y, float width, float height, bool up, bool covered = false)
    {
        var control = covered ? null : _shellControls.FirstOrDefault(c => c.Id == id);
        // IScrollBar::Draw selects the illuminated slot while its matching arrow is pressed.
        var state = control is null ? default : UiButtonFeedback(control);
        string art = up
            ? state.Pressed ? "hud_sv93_arrowup_on.png" : "hud_sv93_arrowup_off.png"
            : state.Pressed ? "hud_sv93_arrowdown_on.png" : "hud_sv93_arrowdown_off.png";
        DriverImage(art, x, y, width, height);
        RecordUiButtonPaint(control, state, art);
    }

    private static Vector4 SurveyorCloseButton350(SvDialog96 dialog)
    {
        bool measuredFrame = dialog.Def.Name is "EditWorld" or "MiniMap";
        float k = dialog.K;
        // The Environment and Mini Map phone captures show about 24 units of title-button art.
        float size = (measuredFrame ? 24 : 30) * k;
        return new(dialog.X + dialog.W - (measuredFrame ? 31 : 34) * k,
            dialog.Y + (measuredFrame ? 5 : 2) * k, size, size);
    }

    private const float MiniMapDefaultScale350 = 160f;
    private float _svMiniMapScale350 = MiniMapDefaultScale350;
    private float _svMiniMapInitialCameraScale350 = 1f;
    private float _svMiniMapBearingOffset350;
    private Vector2 _svMiniMapPan350;
    private const string SurveyorMiniMapBody98 = "editor-host:sv96dlg:c0";
    private const string SurveyorMiniMapMousePan98 = "minimap-pan";
    private readonly MobileTouchGesture136 _svMiniMapTouch350 = new();
    private Vector2 _svMiniMapMouseDown98, _svMiniMapMouseLast98;
    private bool _svMiniMapMouseMoved98;
    private bool _svMiniMapGestureOwned350;

    private static float ScrollSurveyorMiniMapScale350(float scale, float delta) =>
        Math.Clamp(scale + (scale / 12f + 12f) * delta, 12f, 3840f);

    // ANG1 IMiniMapSurveyor::Draw obtains the active camera's dolly distance
    // and passes it to 0x3b6f38. Keep the phone-capture calibration at open.
    private float SurveyorMiniMapCameraScale350() =>
        (630f + .22f * ClientSize.Y) * 768f / MathF.Max(1f, _svRoam96.CurrentDollyDistance);

    private void ResetSurveyorMiniMapTouch350()
    {
        _svMiniMapTouch350.Cancel();
        _svMiniMapGestureOwned350 = false;
    }

    private bool ProcessSurveyorMiniMapTouch350()
    {
        if (_svDialog96 is not { Def.Name: "MiniMap" } dialog || _ui is null)
        {
            ResetSurveyorMiniMapTouch350();
            return false;
        }
        var touch = _svMiniMapTouch350;
        touch.SetViewport91(ClientSize.X, ClientSize.Y);
        touch.BeginFrame();
        var client = SurveyorMiniMapClient98(dialog);
        var drag = Vector2.Zero;
        foreach (var sample in _pointerRouter.TouchFrame136)
        {
            int before = touch.Count;
            var old = new Vector2(touch.MidpointX, touch.MidpointY);
            var pointer = new Vector2(sample.X, sample.Y) / _ui.Scale;
            bool inside = InsideSurveyorArrow97f11(pointer, client) &&
                UiControlAt(pointer)?.Id == SurveyorMiniMapBody98;
            // Include the final sample before releasing it and rebasing the midpoint.
            if (sample.Phase == PlatformPointerPhase.Up && before > 0)
            {
                touch.Accept(sample with { Phase = PlatformPointerPhase.Move }, inside);
                drag += new Vector2(touch.MidpointX, touch.MidpointY) - old;
            }
            touch.Accept(sample, inside);
            if (sample.Phase == PlatformPointerPhase.Move && before == touch.Count && before > 0)
                drag += new Vector2(touch.MidpointX, touch.MidpointY) - old;
        }
        _svMiniMapGestureOwned350 |= touch.WorldGestureAllowed &&
            (touch.Count > 0 || touch.SingleDragged || touch.SuppressTap);
        if (!_svMiniMapGestureOwned350) return false;
        if (touch.WorldGestureAllowed)
        {
            // The native touch summary reports previous span / current span.
            // The minimap divides by that value and adds its signed twist.
            float nextScale = _svMiniMapScale350 / MathF.Exp(touch.RoamingSpanLog91);
            if (float.IsFinite(nextScale) && nextScale > 0) _svMiniMapScale350 = nextScale;
            _svMiniMapBearingOffset350 = MathF.IEEERemainder(
                _svMiniMapBearingOffset350 + touch.RoamingTwist91, MathF.Tau);
            PanSurveyorMiniMap98(dialog, drag / _ui.Scale);
        }
        _surveyorHostCapture90 = null;
        _surveyorPointer90 = false;
        ResetSurveyorTouch97f4(resetMiniMap: false);
        _shellClickConsumed = true;
        if (touch.Count == 0) ResetSurveyorMiniMapTouch350();
        return true;
    }

    private void DragSurveyorMiniMapMouse98(SvDialog96 dialog, Vector2 pointer, bool pressed)
    {
        if (_ui is null) return;
        if (pressed)
        {
            _svMiniMapMouseDown98 = _svMiniMapMouseLast98 = pointer;
            _svMiniMapMouseMoved98 = false;
            return;
        }
        if (!_svMiniMapMouseMoved98 &&
            (pointer - _svMiniMapMouseDown98).Length * _ui.Scale <= PointerRouter.CameraGestureSlopPixels)
            return;
        _svMiniMapMouseMoved98 = true;
        PanSurveyorMiniMap98(dialog, pointer - _svMiniMapMouseLast98);
        _svMiniMapMouseLast98 = pointer;
    }

    private void PanSurveyorMiniMap98(SvDialog96 dialog, Vector2 uiDelta)
    {
        var view = SurveyorMiniMapView98(dialog);
        // 0x3bf400 uses a normalized translation of 600. Pointer projection
        // at 0x3bf08c uses 640 by 480 and the matching 4:3 transform.
        _svMiniMapPan350 -= SurveyorMiniMapScreenDelta350(uiDelta * (600f / 640f), view.Bearing, view.Scale);
    }

    private static Vector2 SurveyorMiniMapScreenDelta350(Vector2 screen, float bearing, float scale)
    {
        screen /= MathF.Max(1e-4f, scale);
        float sin = MathF.Sin(bearing), cos = MathF.Cos(bearing);
        return new(cos * screen.X - sin * screen.Y, -sin * screen.X - cos * screen.Y);
    }
}
#endif
