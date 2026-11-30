#if TRAINZLAB_SURVEYOR_90S1
namespace TrainzLab.Engine;

/// <summary>build97-fix4 (user: "can't place, make or do anything like make splines on mobile"). The Surveyor's touch gesture
/// tracker (_svTouch96) only sees touches while no Surveyor dialog / settings window owns the screen. A finger lifted while a
/// dialog was open (e.g. the tick of a prompt, or a tap that opened a dialog) was never released in the tracker: it kept a
/// phantom contact and stayed in navigation mode, so every later one-finger tap counted as a two-finger camera gesture and
/// never reached the editing tools. The tracker is now reset whenever it cannot see the touches, and a contact left with no
/// finger down for a few frames is dropped.</summary>
public sealed partial class TrainzLabWindow
{
    private int _svTouchIdleFrames97f4;
    private void ResetSurveyorTouch97f4(bool resetMiniMap = true)
    {
        if (resetMiniMap) ResetSurveyorMiniMapTouch350();
        _svTouch96.Cancel();
        _svTouchNav96 = _svTouchSingle96 = _svTouchPanning96 = false;
        _svTouchIdleFrames97f4 = 0;
    }
    /// <summary>Called by ProcessSurveyorTouch96 each frame: true when a stale contact was dropped.</summary>
    private bool HealSurveyorTouch97f4(bool anySample)
    {
        if (anySample || _pointerRouter.Down || (_svTouch96.Count == 0 && !_svTouchNav96 && !_svTouchSingle96))
        { _svTouchIdleFrames97f4 = 0; return false; }
        if (++_svTouchIdleFrames97f4 < 6) return false;
        ResetSurveyorTouch97f4();
        return true;
    }
}
#endif
