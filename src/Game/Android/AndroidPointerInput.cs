using global::Android.Views;

namespace TrainzLab.Platform.Android;

public sealed class AndroidPointerInput
{
    private readonly AndroidPointerState _primary;
    private readonly IPlatformClock _clock;
    public AndroidPointerInput(QueuedPointerInput queue, IPlatformClock clock)
    { _primary = new(queue); _clock = clock; }

    /// <summary>Call on the UI thread from SurfaceView.OnTouchEvent. The view domain
    /// is scaled to actual drawable pixels; no density-independent UI units are used.</summary>
    public bool Accept(MotionEvent motion, PixelSize viewSize, PixelSize drawableSize)
    {
        if (!viewSize.IsDrawable || !drawableSize.IsDrawable)
        { Cancel(); return false; }
        int index = motion.ActionIndex;
        switch (motion.ActionMasked)
        {
            case MotionEventActions.Down:
                Cancel();
                if(Sample(index) is {} first)_primary.Down(first);
                else Cancel();
                return true;
            case MotionEventActions.PointerDown:
                if(Sample(index) is {} additional)_primary.Down(additional);
                else Cancel();
                return true;
            case MotionEventActions.Move:
                // History is ordered by time, then stable Android pointer IDs.
                for (int h = 0; h < motion.HistorySize; h++)
                    for(int p=0;p<motion.PointerCount;p++)
                        if(Sample(p,h) is {} historical)_primary.Move(historical);
                for(int p=0;p<motion.PointerCount;p++)
                    if(Sample(p) is {} current)_primary.Move(current);
                return true;
            case MotionEventActions.PointerUp:
            case MotionEventActions.Up:
                if(Sample(index) is {} released)_primary.Up(released);
                else Cancel();
                return true;
            case MotionEventActions.Cancel:
            case MotionEventActions.Outside:
                Cancel();
                return true;
            default:
                return false;
        }

        PlatformPointerSample? Sample(int pointer, int history = -1)
        {
            float x = history < 0 ? motion.GetX(pointer) : motion.GetHistoricalX(pointer, history);
            float y = history < 0 ? motion.GetY(pointer) : motion.GetHistoricalY(pointer, history);
            if(!float.IsFinite(x)||!float.IsFinite(y))return null;
            float pressure = history < 0 ? motion.GetPressure(pointer) : motion.GetHistoricalPressure(pointer, history);
            if(!float.IsFinite(pressure))pressure=0;
            long time = history < 0 ? motion.EventTime : motion.GetHistoricalEventTime(history);
            var kind = motion.GetToolType(pointer) switch
            {
                MotionEventToolType.Mouse => PlatformPointerKind.Mouse,
                MotionEventToolType.Stylus or MotionEventToolType.Eraser => PlatformPointerKind.Pen,
                _ => PlatformPointerKind.Touch
            };
            var pixels = AndroidPointerState.ToDrawablePixels(x, y, viewSize, drawableSize);
            return new(PlatformPointerPhase.Move, pixels.X, pixels.Y, motion.GetPointerId(pointer), kind,
                kind == PlatformPointerKind.Mouse && (motion.ButtonState & MotionEventButtonState.Secondary) != 0
                    ? PlatformPointerButton.Secondary : PlatformPointerButton.Primary, pressure, AndroidClock.FromEventTime(time));
        }
    }
    public void Cancel() => _primary.Cancel(_clock.Seconds);
}
