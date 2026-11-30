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

    private (ExceptionBox98 Dialog, float Scale) ExceptionDialogBox98(float w, float h)
    {
        float s = MathF.Min(1f, MathF.Min(w / 500, h / 350));
        return (new((w - 500 * s) / 2, (h - 350 * s) / 2, 500 * s, 350 * s), s);
    }

    private const int ExceptionVisibleRows98 = 16;
    private static ExceptionBox98 ExceptionBody98(ExceptionBox98 box, float s, bool details)
        => new(box.X + 6 * s, box.Y + (details ? 12 : 6) * s, 488 * s, (details ? 276 : 260) * s);

    private string? HitScriptExceptions98(Vector2 point)
    {
        if (!ExceptionModal98)
            return ExceptionIconBox98(ShellUiW, ShellUiH).Contains(point) ? "EXCP" : null;
        var (box, s) = ExceptionDialogBox98(ShellUiW, ShellUiH);
        bool Button(float x) => new ExceptionBox98(box.X + x * s, box.Y + 290 * s, 80 * s, 28 * s).Contains(point);
        if (Button(410)) return "CLOS";
        if (_exceptionDetails98) return Button(210) ? "BACK" : null;
        if (Button(300)) return "MORE";
        var body = ExceptionBody98(box, s, false);
        if (!body.Contains(point)) return null;
        int row = (int)((point.Y - body.Y) / (16 * s));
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
                    if (ExceptionModal98 && _pointerRouter.IsTouch)
                    {
                        var (box, s) = ExceptionDialogBox98(ShellUiW, ShellUiH);
                        if (ExceptionBody98(box, s, _exceptionDetails98).Contains(point)) _exceptionDragY98 = point.Y;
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
        if (_exceptionDetails98) _exceptionDetailsOffset98 = Math.Max(0, _exceptionDetailsOffset98 + rows);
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

        var (box, s) = ExceptionDialogBox98(w, h);
        var body = ExceptionBody98(box, s, _exceptionDetails98);
        NativeDialogFrame(box.X, box.Y, box.W, box.H, s);
        NativeWell(body.X, body.Y, body.W, body.H, s);
        var reports = ExceptionHistory98.Reports;
        if (_exceptionDetails98)
        {
            var details = reports[_exceptionSelected98].Details.Replace("\r\n", "\n", StringComparison.Ordinal);
            var lines = WrapNativeDriverDialog(details, body.W - 12 * s, s);
            _exceptionDetailsOffset98 = Math.Min(_exceptionDetailsOffset98, Math.Max(0, lines.Count - 17));
            for (int row = 0; row < 17 && row + _exceptionDetailsOffset98 < lines.Count; row++)
                _ui!.AndroidText(body.X + 6 * s, body.Y + (4 + row * 16) * s,
                    lines[row + _exceptionDetailsOffset98], Vector4.One, s);
            DrawButton("BACK", "Back", 210);
        }
        else
        {
            for (int row = 0; row < ExceptionVisibleRows98 && row + _exceptionOffset98 < reports.Count; row++)
            {
                int index = row + _exceptionOffset98;
                float y = body.Y + (row * 16) * s;
                if (index == _exceptionSelected98)
                    _ui!.Rect(body.X, y, body.W, 16 * s, new(.23f, .40f, .48f, 1));
                string label = reports[index].Label;
                while (label.Length > 1 && _ui!.AndroidTextWidth(label, s) > body.W - 12 * s)
                    label = label[..^1];
                _ui!.AndroidText(body.X + 6 * s, y, label, Vector4.One, s);
            }
            DrawButton("MORE", "More", 300);
        }
        DrawButton("CLOS", "Close", 410);

        void DrawButton(string id, string title, float left)
        {
            float x = box.X + left * s, y = box.Y + 290 * s;
            NativePill(x, y, 80 * s, 28 * s, s, _exceptionPressed98 == id ? 2 : 1);
            _ui!.AndroidText(x + (80 * s - _ui.AndroidTextWidth(title, s)) / 2, y + 6 * s, title, Vector4.One, s);
        }
    }
}
