using OpenTK.Mathematics;
using TrainzLab.Platform;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    // Separate gesture owner: Driver's touch recognizer deliberately rejects
    // Railyard. Reuse its proven pair/rebase/cancel maths, not its world camera.
    private readonly MobileTouchGesture136 _railyardTouch93=new();
    private string? _railyardRepeat93;
    private double _railyardRepeatAt93;

    private void ResetRailyardInput93()
    {
        _railyardTouch93.Cancel();_railyardRepeat93=null;_railyardRepeatAt93=0;
        if(_railyardPreview is {} preview)preview.Motion.Held=RailyardCameraInput.None;
        _railyardListCapture87=_railyardThumbCapture88=false;_railyardThumbPointer88=-1;
        if(_uiPressedControl?.StartsWith("railyard-",StringComparison.Ordinal)==true)
            _uiPressedControl=_uiPressActivatedControl=null;
    }

    private void UpdateRailyardInput93(double seconds)
    {
        var touch=_railyardTouch93;
        touch.SetViewport91(ClientSize.X,ClientSize.Y);touch.BeginFrame();
        foreach(var sample in _pointerRouter.TouchFrame136)
        {
            Vector2 point=new Vector2(sample.X,sample.Y)/MathF.Max(.1f,_ui!.Scale);
            // Both contacts must start on the preview, never on a list/button.
            bool preview=UiControlAt(point)is null&&!SourceHelpOwnsInput78&&
                !RailyardWheelOverPanel98(point,ShellUiW,ShellUiH);
            touch.Accept(sample,preview);
        }
        if(touch.SuppressTap)
        {
            _uiPressedControl=_uiPressActivatedControl=null;
            _railyardListCapture87=_railyardThumbCapture88=false;
            _shellClickConsumed=true;
            if(touch.WorldGestureAllowed&&float.IsFinite(touch.PinchLogRatio)&&touch.PinchLogRatio!=0)
            {
                // Finger-span ratio changes the actual admitted train preview
                // distance. The existing motion owner enforces its 1..20 range.
                float distance=_railyardPreview!.Motion.Zoom;
                _railyardPreview.Zoom(distance*(MathF.Exp(-touch.PinchLogRatio)-1));
            }
            _railyardRepeat93=null;
            if(touch.Count==0)touch.Cancel();
            return;
        }
        var held=_shellControls.FirstOrDefault(c=>c.Id==_uiPressedControl&&UiDown(c));
        bool arrow=held?.Id is "railyard-scroll-up" or "railyard-scroll-down" or "railyard-info-up" or "railyard-info-down";
        if(!arrow){_railyardRepeat93=null;return;}
        // Source IButton repeat timing is not yet pinned. This bounded adapter
        // provides usable held arrows without presenting it as original timing.
        double now=_shellWall.Elapsed.TotalSeconds;
        if(_railyardRepeat93!=held!.Id)
        {_railyardRepeat93=held.Id;_railyardRepeatAt93=now+.35;return;}
        if(now<_railyardRepeatAt93)return;
        _railyardRepeatAt93=now+.08;_uiPressActivatedControl=held.Id;held.OnClick?.Invoke();
    }
}
