using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private readonly SourceScriptExceptions98 _surveyorExceptions98 = new();
    private SourceScriptExceptions98 ExceptionHistory98 => _gslHost?.SourceExceptions98 ?? _surveyorExceptions98;
    private TrainzLab.Assets.LocalKuidAddons98? _shownAssetErrors98;
    private long _lastGameDiagnostic98;
    private UiImage? _exceptionIdle98, _exceptionActive98;
    private int _exceptionSelected98, _exceptionOffset98, _exceptionDetailsOffset98;
    private bool _exceptionDetails98;
    private bool _exceptionDragged98;
    private float? _exceptionDragY98;
    private string? _exceptionPressed98;
    private readonly MobileTouchGesture136 _exceptionTouch98=new();
    private bool _exceptionTouchOwnsInput98;
    private bool ExceptionModal98 => ExceptionHistory98.Open;

    private readonly record struct ExceptionBox98(float X, float Y, float W, float H)
    {
        internal bool Contains(Vector2 p) => p.X >= X && p.X < X + W && p.Y >= Y && p.Y < Y + H;
    }

    private bool ExceptionWorldScreen98 => _shellState is ShellStateKind.Driver or ShellStateKind.Paused or ShellStateKind.Surveyor;
    private bool ExceptionScreen98 => ExceptionWorldScreen98 || BrowserPage ||
        _shellState is ShellStateKind.Railyard or ShellStateKind.Error;

    private bool ExceptionReportsOnScreen98 => ExceptionScreen98 && !_shellSettingsOpen && !_driverSettingsOpen;

    private void UpdateScriptExceptionReports98()
    {
        var history = ExceptionHistory98;
        double now = GslHost.MonotonicClock98();
        foreach (var error in DebugLog.ReadGameErrors98(ref _lastGameDiagnostic98))
        {
            int firstLine = error.Message.AsSpan().IndexOfAny('\r', '\n');
            string message = firstLine < 0 ? error.Message : error.Message[..firstLine];
            history.Post(error.Source, message, error.Message, now);
        }
        if (!ExceptionWorldScreen98 || _scene?.Assets.LocalAddons98 is not { } assets ||
            ReferenceEquals(assets, _shownAssetErrors98)) return;
        _shownAssetErrors98 = assets;
        foreach (var fault in assets.Failures)
            history.Post(fault.Source, fault.Message, fault.Detail, now);
    }

    private void ResetScriptExceptionReports98()
    {
        ExceptionHistory98.Clear();
        _surveyorExceptions98.Clear();
        _shownAssetErrors98 = null;
        ResetExceptionPointer98();
    }

    private ExceptionBox98 ExceptionIconBox98(float w, float h)
    {
        if (!ExceptionWorldScreen98) return new(w - 42, 46, 32, 32);
        bool driver = _shellState is ShellStateKind.Driver or ShellStateKind.Paused;
        float s = driver ? DriverBaseDp * DriverToolbarScale : 1f;
        return new(w - (driver ? 38 : 42) * s, h - (driver ? 220 : 38) * s, 32 * s, 32 * s);
    }

    // Original Data.ja Driver/exception.txt: dialogdims 500,350 with dialog-grow 500,350..1600,1200 and ismodal. Its
    // LIST droplist (pos 0,6,488 with listinfo 260,16), TEXT editbox (0,12,488,276) and BACK/MORE/CLOS buttons (x 210,
    // 300, 410; y 290; 80 x 28) are client-area positions. The measured modal Data.ja dialogs (Properties, Mini Map,
    // Delete Layer) draw the inset frame around the client: frame = client + (67, 66), client origin (36.5, 47.5), at
    // the original dialog density (2.4 per unit on the 3020-unit reference). The dialog opens at its dialogdims.
    private const float ExceptionClientW98 = 500, ExceptionClientH98 = 350, ExceptionRow98 = 16;
    private const int ExceptionVisibleRows98 = 16, ExceptionDetailRows98 = 16;
    private int _exceptionDetailsMax98;

    private (ExceptionBox98 Frame, ExceptionBox98 Client, float Scale) ExceptionDialogBox98(float w, float h)
    {
        float density = 2.4f * MobileUiMetricWidth87(w) / 3020f;
        float outerW = ExceptionClientW98 + 67, outerH = ExceptionClientH98 + 66;
        float s = MathF.Max(.5f, MathF.Min(density, MathF.Min((w - 24) / outerW, (h - 24) / outerH)));
        var frame = new ExceptionBox98((w - outerW * s) / 2, (h - outerH * s) / 2, outerW * s, outerH * s);
        return (frame, new(frame.X + 36.5f * s, frame.Y + 47.5f * s, ExceptionClientW98 * s, ExceptionClientH98 * s), s);
    }

    private static ExceptionBox98 ExceptionBody98(ExceptionBox98 client, float s, bool details)
        => new(client.X, client.Y + (details ? 12 : 6) * s, 488 * s, (details ? 276 : 260) * s);
    private static ExceptionBox98 ExceptionButton98(ExceptionBox98 client, float s, float left)
        => new(client.X + left * s, client.Y + 290 * s, 80 * s, 28 * s);
    private static ExceptionBox98 ExceptionScrollArrow98(ExceptionBox98 body, float s, bool up)
        => new(body.X + body.W - 17 * s, up ? body.Y + s : body.Y + body.H - 17 * s, 16 * s, 16 * s);
    private bool ExceptionScrollable98 => _exceptionDetails98
        ? _exceptionDetailsMax98 > 0 : ExceptionHistory98.Reports.Count > ExceptionVisibleRows98;

    private string? HitScriptExceptions98(Vector2 point)
    {
        if (!ExceptionModal98)
            return ExceptionIconBox98(ShellUiW, ShellUiH).Contains(point) ? "EXCP" : null;
        var (_, client, s) = ExceptionDialogBox98(ShellUiW, ShellUiH);
        if (ExceptionButton98(client, s, 410).Contains(point)) return "CLOS";
        var body = ExceptionBody98(client, s, _exceptionDetails98);
        if (ExceptionScrollable98)
        {
            if (ExceptionScrollArrow98(body, s, true).Contains(point)) return "LSUP";
            if (ExceptionScrollArrow98(body, s, false).Contains(point)) return "LSDN";
        }
        if (_exceptionDetails98) return ExceptionButton98(client, s, 210).Contains(point) ? "BACK" : null;
        if (ExceptionButton98(client, s, 300).Contains(point)) return "MORE";
        if (!body.Contains(point)) return null;
        int row = (int)((point.Y - body.Y) / (ExceptionRow98 * s));
        int index = _exceptionOffset98 + row;
        return row < ExceptionVisibleRows98 && index < ExceptionHistory98.Reports.Count
            ? "LIST:" + index : null;
    }

    private bool DismissScriptExceptions98()
    {
        if (!ExceptionReportsOnScreen98 || !ExceptionModal98) return false;
        _exceptionPressed98=null;
        _exceptionDragY98=null;
        ActivateScriptException98(_exceptionDetails98 ? "BACK" : "CLOS");
        return true;
    }
    private void ActivateScriptException98(string button)
    {
        switch (button)
        {
            case "EXCP":
                if (ExceptionHistory98.Show())
                {
                    _exceptionDetails98 = false;
                    _exceptionSelected98 = _exceptionOffset98 = _exceptionDetailsOffset98 = 0;
                    CancelFreeCameraGesture();
                    _junctionTap.Cancel();
                }
                break;
            case "CLOS":
                ExceptionHistory98.Close();
                break;
            case "BACK":
                _exceptionDetails98 = false;
                break;
            case "MORE":
                _exceptionDetails98 = true;
                _exceptionDetailsOffset98 = 0;
                break;
            case "LSUP":
                ScrollScriptExceptions98(-1);
                break;
            case "LSDN":
                ScrollScriptExceptions98(1);
                break;
            default:
                _exceptionSelected98 = int.Parse(button.AsSpan(5), System.Globalization.CultureInfo.InvariantCulture);
                _exceptionDetails98 = true;
                _exceptionDetailsOffset98 = 0;
                break;
        }
    }

    private void ResetExceptionPointer98()
    {
        _exceptionPressed98=null;_exceptionDragY98=null;
        _exceptionTouch98.Cancel();_exceptionTouchOwnsInput98=false;
    }
    private (bool Suppress,bool Consumed) ExceptionTouchAdmission98()
    {
        bool suppress=_exceptionTouch98.SuppressTap,consumed=_exceptionTouchOwnsInput98;
        foreach(var sample in _pointerRouter.TouchFrame136)
        {
            if(sample.Phase==TrainzLab.Platform.PlatformPointerPhase.Down)
            {
                if(_exceptionTouch98.Count==0)_exceptionTouchOwnsInput98=false;
                var point=new Vector2(sample.X,sample.Y)/MathF.Max(.1f,_ui!.Scale);
                _exceptionTouchOwnsInput98|=ExceptionModal98||HitScriptExceptions98(point) is not null;
            }
            _exceptionTouch98.Accept(sample,false);
            suppress|=_exceptionTouch98.SuppressTap;
            consumed|=_exceptionTouchOwnsInput98;
        }
        if(_exceptionTouch98.Count==0)
        {_exceptionTouch98.Cancel();_exceptionTouchOwnsInput98=false;}
        return (suppress,consumed);
    }
    private bool ProcessScriptExceptionInput98()
    {
        if (!ExceptionScreen98) {ResetExceptionPointer98();return false;}
        UpdateScriptExceptionReports98();
        if (!ExceptionReportsOnScreen98)
        {
            ResetExceptionPointer98();
            return false;
        }
        if(ExceptionHistory98.Reports.Count==0){ResetExceptionPointer98();return false;}
        bool consumed=ExceptionModal98||_exceptionPressed98 is not null;
        if(_pointerRouter.Cancelled||!_shellFocus)
            ResetExceptionPointer98();
        else if(ExceptionTouchAdmission98() is { Suppress:true } touch)
        {
            _exceptionPressed98=null;_exceptionDragY98=null;
            consumed|=touch.Consumed;
        }
        else
        {
            foreach (var sample in _pointerRouter.PrimaryFrame87)
            {
                if (sample.Button != PointerButton.Primary) continue;
                var point = sample.Pixel / _ui!.Scale;
                var target = HitScriptExceptions98(point);
                if (sample.Phase == PointerPhase.Down)
                {
                    _exceptionPressed98 = target;
                    _exceptionDragged98 = false;
                    if (ExceptionModal98 && _pointerRouter.IsTouch && target is not ("LSUP" or "LSDN"))
                    {
                        var (_, client, s) = ExceptionDialogBox98(ShellUiW, ShellUiH);
                        if (ExceptionBody98(client, s, _exceptionDetails98).Contains(point)) _exceptionDragY98 = point.Y;
                    }
                    consumed |= target is not null;
                }
                else if (sample.Phase == PointerPhase.Up)
                {
                    if (!_exceptionDragged98 && target is not null && target == _exceptionPressed98)
                    {
                        ActivateScriptException98(target);
                        consumed = true;
                    }
                    _exceptionPressed98 = null;
                    _exceptionDragY98 = null;
                }
                else if (_exceptionDragY98 is { } start)
                {
                    float line = 16 * ExceptionDialogBox98(ShellUiW, ShellUiH).Scale;
                    int rows = (int)((start - point.Y) / line);
                    if (rows != 0)
                    {
                        ScrollScriptExceptions98(rows);
                        _exceptionDragY98 = start - rows * line;
                        _exceptionDragged98 = true;
                    }
                }
            }
        }
        if (ExceptionModal98 && MouseState.ScrollDelta.Y != 0)
        {
            ScrollScriptExceptions98(-MathF.Sign(MouseState.ScrollDelta.Y) * 3);
        }
        if (consumed) _shellClickConsumed = true;
        return consumed;
    }

    private void ScrollScriptExceptions98(int rows)
    {
        if (_exceptionDetails98) _exceptionDetailsOffset98 = Math.Clamp(_exceptionDetailsOffset98 + rows, 0, _exceptionDetailsMax98);
        else _exceptionOffset98 = Math.Clamp(_exceptionOffset98 + rows, 0,
            Math.Max(0, ExceptionHistory98.Reports.Count - ExceptionVisibleRows98));
    }

    private void DrawScriptExceptions98(float w, float h)
    {
        if (!ExceptionReportsOnScreen98 || ExceptionHistory98.Reports.Count == 0) return;
        string dir = Path.Combine(_options.AssetsDir, "ui", "native-exception");
        var idle = Path.Combine(dir, "exception.tga");
        var active = Path.Combine(dir, "exception_click.tga");
        if (_exceptionIdle98 is null && File.Exists(idle) && File.Exists(active))
        {
            _exceptionIdle98 = _ui!.Load(idle);
            _exceptionActive98 = _ui.Load(active);
        }
        var icon = ExceptionIconBox98(w, h);
        bool hover = icon.Contains(UiPointer) && (!_pointerRouter.IsTouch || UiPointerDown);
        bool glow = hover || _exceptionPressed98 == "EXCP" || ExceptionHistory98.Flash(GslHost.MonotonicClock98());
        if ((glow ? _exceptionActive98 : _exceptionIdle98) is { } art)
            _ui!.Image(art, icon.X, icon.Y, icon.W, icon.H, Vector4.One);
        if (!ExceptionModal98) return;

        var (frame, client, s) = ExceptionDialogBox98(w, h);
        var body = ExceptionBody98(client, s, _exceptionDetails98);
        var ui = _ui!;
        ui.Rect(0, 0, w, h, new Vector4(0, 0, 0, .35f)); // ismodal: the port's modal Data.ja dialog tint
        NativeInsetDialogFrame(frame.X, frame.Y, frame.W, frame.H, s);
        NativeWell(body.X, body.Y, body.W, body.H, s);
        var reports = ExceptionHistory98.Reports;
        var yellow = new Vector4(.95f, .87f, .35f, 1);
        float textWidth = body.W - 20 * s; // the right column holds the scroll arrows, as on the original lists
        if (_exceptionDetails98)
        {
            int selected = Math.Clamp(_exceptionSelected98, 0, reports.Count - 1);
            var details = reports[selected].Details.Replace("\r\n", "\n", StringComparison.Ordinal);
            var lines = WrapNativeDriverDialog(details, textWidth - 6 * s, s);
            _exceptionDetailsMax98 = Math.Max(0, lines.Count - ExceptionDetailRows98);
            _exceptionDetailsOffset98 = Math.Clamp(_exceptionDetailsOffset98, 0, _exceptionDetailsMax98);
            ui.BeginClip(body.X + 2 * s, body.Y + 2 * s, textWidth, body.H - 4 * s);
            try
            {
                for (int row = 0; row < ExceptionDetailRows98 && row + _exceptionDetailsOffset98 < lines.Count; row++)
                    ui.AndroidText(body.X + 6 * s, body.Y + (4 + row * ExceptionRow98) * s,
                        lines[row + _exceptionDetailsOffset98], Vector4.One, s);
            }
            finally { ui.EndClip(); }
            if (_exceptionDetailsMax98 > 0) DrawExceptionScroll98(body, s, _exceptionDetailsOffset98, _exceptionDetailsMax98);
            DrawButton("BACK", "Back", 210);
        }
        else
        {
            int last = Math.Max(0, reports.Count - ExceptionVisibleRows98);
            _exceptionOffset98 = Math.Clamp(_exceptionOffset98, 0, last);
            for (int row = 0; row < ExceptionVisibleRows98 && row + _exceptionOffset98 < reports.Count; row++)
            {
                int index = row + _exceptionOffset98;
                float y = body.Y + row * ExceptionRow98 * s;
                bool chosen = index == _exceptionSelected98;
                if (chosen) ui.Rect(body.X + 2 * s, y, textWidth, ExceptionRow98 * s, new Vector4(.17f, .35f, .43f, 1));
                ui.BeginClip(body.X + 4 * s, y, textWidth - 2 * s, ExceptionRow98 * s);
                try
                {
                    ui.AndroidText(body.X + 6 * s, y + s, ExceptionEllipsis98(reports[index].Label, textWidth - 6 * s, s),
                        chosen ? yellow : Vector4.One, s);
                }
                finally { ui.EndClip(); }
            }
            if (last > 0) DrawExceptionScroll98(body, s, _exceptionOffset98, last);
            DrawButton("MORE", "More", 300);
        }
        DrawButton("CLOS", "Close", 410);

        void DrawButton(string id, string title, float left)
        {
            var button = ExceptionButton98(client, s, left);
            // Texture 6291 (norm_but off/on): the on art while held, or under the desktop pointer.
            bool lit = _exceptionPressed98 == id || !_pointerRouter.IsTouch && button.Contains(UiPointer);
            NativePill(button.X, button.Y, button.W, button.H, s, lit ? 2 : 1);
            float labelWidth = ui.AndroidTextWidth(title, s);
            ui.AndroidText(button.X + (button.W - labelWidth) / 2, button.Y + (button.H - 14 * s) / 2, title, Vector4.One, s);
        }
    }
}
