using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>build97-fix9: window side of the original junction-overlay fade (see JunctionOverlay.Fade97f9).
/// "Hide/Show junction overlays" fades every junction overlay out/in at the original rate. While hidden, a finger held on a
/// junction's arrows (or the desktop mouse over them) shows that junction's overlay; it fades back out 0.25 s after
/// release. A matching tap on the world lever can request a throw with the helpers hidden. A drag still moves the camera.</summary>
public sealed partial class TrainzLabWindow
{
    private int _junctionRevealHold97f9 = -1;
    private readonly System.Diagnostics.Stopwatch _overlayClock97f9 = System.Diagnostics.Stopwatch.StartNew();
    private double _overlayClockLast97f9 = -1;

    /// <summary>Per frame, after JunctionOverlay.Build: hover/hold reveals, then the fade step.</summary>
    private void AdvanceJunctionFade97f9()
    {
        if (_junctionOverlay is not { } overlay) return;
        double now = _overlayClock97f9.Elapsed.TotalSeconds;
        float elapsed = _overlayClockLast97f9 < 0 ? 0f : (float)(now - _overlayClockLast97f9);
        _overlayClockLast97f9 = now;
        if (!_pointerRouter.Down) _junctionRevealHold97f9 = -1; // Down = still held (Pressed is only the landing frame)
        if (!_junctionOverlayVisible && _shellState == ShellStateKind.Driver && _ui is not null && !DriverUiOwnsInput)
        {
            if (_junctionRevealHold97f9 >= 0)
                overlay.Touch97f9(_junctionRevealHold97f9, now);
            else if (!_pointerRouter.IsTouch && !OperatingSystem.IsAndroid() &&
                     RevealDriverJunctionAt98(overlay, UiPointer) is { } hovered)
                overlay.Touch97f9(hovered.Vertex, now); // original hover handler 0x4dc864 (desktop mouse)
        }
        bool shown = _junctionOverlayVisible;
#if TRAINZLAB_SURVEYOR_90S1
        if (_shellState == ShellStateKind.Surveyor && _surveyorDesktop90 is { } desktop)
            shown &= desktop.JunctionHelpersVisible98;
#endif
        overlay.AdvanceFade97f9(shown, now, elapsed);
    }

    /// <summary>Pointer hook (before the camera/train handlers): a press on a hidden junction's arrows holds it visible.
    /// It does not consume the press, so dragging from there still moves the camera.</summary>
    private void PointerRevealJunction97f9(Vector2 point, UiControl? hit, bool pressed, bool down)
    {
        if (pressed)
        {
            _junctionRevealHold97f9 = -1;
            if (!_junctionOverlayVisible && hit is null && _shellState == ShellStateKind.Driver && !DriverUiOwnsInput &&
                _junctionOverlay is { } overlay && _ui is not null &&
                RevealDriverJunctionAt98(overlay, point) is { } arrow)
            {
                _junctionRevealHold97f9 = arrow.Vertex;
                overlay.Touch97f9(arrow.Vertex, _overlayClock97f9.Elapsed.TotalSeconds);
            }
        }
        if (!down) _junctionRevealHold97f9 = -1;
    }
}
