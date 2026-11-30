using global::Android.Content;
using global::Android.Graphics;
using global::Android.Views;
using System.Text;

namespace TrainzLab.Platform.Android;

/// <summary>Real Android SurfaceView integration. An Activity forwards OnResume,
/// OnPause and OnDestroy to the named methods below. No game Activity/APK is claimed.</summary>
public sealed class AndroidGameSurfaceView : SurfaceView, ISurfaceHolderCallback
{
    private AndroidRenderThread? _renderThread;
    private AndroidRenderThread _render=>_renderThread??throw new InvalidOperationException("SurfaceView must be configured by its managed factory before host use.");
    private readonly AndroidPointerInput _pointer;
    private bool _closed, _surfaceAttached, _graphicsFailed98;
    private readonly global::Android.OS.Handler _ui98 = new(global::Android.OS.Looper.MainLooper!);
    private long _surfaceEpoch;
    private long _lostSurfaceEpoch98 = -1;
    private bool _surfaceRetryUsed98;
    private bool _activityResumed98;
    private PixelSize _drawable;
    public AndroidClock Clock { get; } = new();
    public QueuedPointerInput PointerQueue { get; } = new();
    public AndroidLifecycle HostLifecycle { get; }
    public bool AcceptsKeyboardInput98 => !_closed && !_graphicsFailed98 && HostLifecycle.Lifetime.State == PlatformLifecycleState.Resumed;
    public event Action<Exception>? GraphicsFailed;
    public event Action<float,float>? RelativePointerMoved;
    public event Action<int>? TextCommitted;
    public event Action<bool>? DeleteTextRequested;
    public event Action? TextDoneRequested;
    private bool _textInput;
    private int _textInputEpoch98;

    // Java-callable constructor exactly matches SurfaceView(Context). Real
    // gameplay dependencies are bound by the managed factory, never marshaled
    // as invented Java interface parameters in an ACW constructor.
    public AndroidGameSurfaceView(Context context) : base(context)
    {
        _pointer = new(PointerQueue, Clock);
        HostLifecycle = new(_pointer.Cancel);
    }
    public static AndroidGameSurfaceView Create(Context context,IAndroidFrameConsumer consumer,IPcmOutput? audioOutput=null)
    {
        ArgumentNullException.ThrowIfNull(consumer);
        var view=new AndroidGameSurfaceView(context);
        try{view.Bind(consumer,audioOutput);return view;}
        catch{view.ActivityDestroyed();view.Dispose();throw;}
    }
    private void Bind(IAndroidFrameConsumer consumer,IPcmOutput? audioOutput)
    {
        if(_renderThread is not null)throw new InvalidOperationException("Game surface already bound.");
        _renderThread = new(consumer, Clock);
        // A terminal failure belongs to this renderer, regardless of which
        // holder is current. A detached View.Post can wait for a future attach.
        _render.Failed += error => _ui98.Post(() => ReportGraphicsFailure98(error));
        _render.WindowSurfaceLost98 += () =>
        {
            Volatile.Write(ref _lostSurfaceEpoch98,Volatile.Read(ref _surfaceEpoch));
            Post(RecoverWindowSurface98);
        };
        HostLifecycle.Lifetime.Changed += change =>
        {
            if (_closed || _graphicsFailed98) return;
            try { _render.SetActive(change.Current == PlatformLifecycleState.Resumed); }
            catch(Exception error)
            {
                // Lifetime keeps its transition and observes other listeners. Report
                // the failed renderer separately once the UI callback has unwound.
                _ui98.Post(() => ReportGraphicsFailure98(error));
            }
        };
        if (audioOutput is not null)
            HostLifecycle.Lifetime.Changed += change =>
            {
                if (change.Current == PlatformLifecycleState.Resumed) audioOutput.Start();
                else if (change.Current == PlatformLifecycleState.Stopped) audioOutput.Stop();
                else audioOutput.Pause();
            };
        Holder!.AddCallback(this);
        Focusable = FocusableInTouchMode = true;
    }
    public void ActivityResumed()
    {
        RequireOpen();
        _activityResumed98 = true;
        _surfaceRetryUsed98 = false;
        EnsureSurface();
        if(_closed)return;
        HostLifecycle.WindowFocusChanged(HasWindowFocus);
        HostLifecycle.ActivityResumed();
    }
    public void ActivityPaused()
    {
        RequireOpen();
        _activityResumed98 = false;
        _pointer.Cancel();
        HostLifecycle.ActivityPaused();
        DetachSurface();
    }
    public override void OnWindowFocusChanged(bool hasWindowFocus)
    {
        base.OnWindowFocusChanged(hasWindowFocus);
        if(!hasWindowFocus)_pointer.Cancel();
        if (!_closed) HostLifecycle.WindowFocusChanged(hasWindowFocus);
    }
    public override bool OnTouchEvent(MotionEvent? motion)
    {
        if (_closed || motion is null) return false;
        if (HostLifecycle.Lifetime.State != PlatformLifecycleState.Resumed)
        { _pointer.Cancel(); return false; }
        return _pointer.Accept(motion, new(Width, Height), _drawable);
    }
    public override bool OnCapturedPointerEvent(MotionEvent? motion)
    {
        if(_closed||motion is null||HostLifecycle.Lifetime.State!=PlatformLifecycleState.Resumed)return false;
        // Only motion actions carry relative movement. Button events share
        // this callback and must not turn the view.
        if(motion.ActionMasked!=MotionEventActions.Move&&motion.ActionMasked!=MotionEventActions.HoverMove)return true;
        float x=motion.GetX(),y=motion.GetY();
        if(float.IsFinite(x)&&float.IsFinite(y))RelativePointerMoved?.Invoke(x,y);
        return true;
    }
    public void SetTextInputEnabled(bool enabled)
    {
        if(_closed)return;
        if(_textInput!=enabled)
        {
            _textInput=enabled;
            unchecked{_textInputEpoch98++;}
        }
        var keyboard=(global::Android.Views.InputMethods.InputMethodManager?)Context?.GetSystemService(global::Android.Content.Context.InputMethodService);
        if(keyboard is null)throw new IOException("Android input-method service is unavailable.");
        if(enabled){RequestFocus();keyboard.RestartInput(this);keyboard.ShowSoftInput(this,global::Android.Views.InputMethods.ShowFlags.Implicit);}
        else keyboard.HideSoftInputFromWindow(WindowToken,global::Android.Views.InputMethods.HideSoftInputFlags.None);
    }
    public override bool OnCheckIsTextEditor()=>_textInput;
    public override global::Android.Views.InputMethods.IInputConnection? OnCreateInputConnection(global::Android.Views.InputMethods.EditorInfo? attributes)
    {
        if(!_textInput||attributes is null)return null;
        attributes.InputType=global::Android.Text.InputTypes.ClassText|global::Android.Text.InputTypes.TextFlagNoSuggestions;
        attributes.ImeOptions=(global::Android.Views.InputMethods.ImeFlags)global::Android.Views.InputMethods.ImeAction.Done|
            global::Android.Views.InputMethods.ImeFlags.NoExtractUi;
        return new GameInputConnection(this,false);
    }
    private sealed class GameInputConnection:global::Android.Views.InputMethods.BaseInputConnection
    {
        private readonly AndroidGameSurfaceView _view;
        private readonly int _epoch;
        public GameInputConnection(global::Android.Views.View targetView,bool fullEditor):base(targetView,fullEditor)
        {
            _view=targetView as AndroidGameSurfaceView??throw new ArgumentException("Real game surface required.",nameof(targetView));
            _epoch=_view._textInputEpoch98;
        }
        private bool OwnsTextInput98 => _view.AcceptsKeyboardInput98 && _view._textInput && _epoch==_view._textInputEpoch98;
        public override bool CommitText(Java.Lang.ICharSequence? text,int newCursorPosition)
        {
            if(text is null||!OwnsTextInput98)return false;
            foreach(var rune in (text.ToString()??"").EnumerateRunes())_view.TextCommitted?.Invoke(rune.Value);
            return true;
        }
        public override bool DeleteSurroundingText(int beforeLength,int afterLength)
        {
            if(!OwnsTextInput98 || (uint)beforeLength > 4096u
                || (uint)afterLength > (uint)(4096-beforeLength)) return false;
            for(int i=0;i<beforeLength;i++)_view.DeleteTextRequested?.Invoke(true);
            for(int i=0;i<afterLength;i++)_view.DeleteTextRequested?.Invoke(false);
            return true;
        }
        public override bool PerformEditorAction(global::Android.Views.InputMethods.ImeAction action)
        {
            if(!OwnsTextInput98||action!=global::Android.Views.InputMethods.ImeAction.Done)return false;
            _view.TextDoneRequested?.Invoke();
            return true;
        }
    }
    public void SurfaceCreated(ISurfaceHolder holder)
    {
        if (_closed) return;
        _surfaceRetryUsed98 = false;
        EnsureSurface();
    }
    public void SurfaceChanged(ISurfaceHolder holder, Format format, int width, int height)
    {
        if (_closed) return;
        _surfaceRetryUsed98 = false;
        ObserveWindowSurfaceLoss98();
        if(!_surfaceAttached)
        {
            EnsureSurface();
            return;
        }
        try
        {
            PixelSize updated = _render.RefreshSize();
            if(updated!=_drawable)_pointer.Cancel();
            _drawable=updated;
            // A frame may have reported window loss while this command was queued.
            if(ObserveWindowSurfaceLoss98()) EnsureSurface();
        }
        catch(AndroidWindowSurfaceLost98Exception) { WaitForReplacementWindow98(); }
        catch(Exception error) { ReportGraphicsFailure98(error); }
    }
    public void SurfaceDestroyed(ISurfaceHolder holder)
    {
        if (_closed) return;
        DetachSurface(); // Must finish before the Android callback returns.
    }
    private void RecoverWindowSurface98()
    {
        if (!ObserveWindowSurfaceLoss98() || !_activityResumed98 || _surfaceRetryUsed98 ||
            Holder?.Surface is not { IsValid: true }) return;
        // The EGL window surface can die before Android changes its SurfaceHolder.
        // Resume once against the live holder. A second loss waits for Android.
        _surfaceRetryUsed98 = true;
        EnsureSurface();
    }
    private bool ObserveWindowSurfaceLoss98()
    {
        if(_closed || !_surfaceAttached ||
            Volatile.Read(ref _lostSurfaceEpoch98) != Volatile.Read(ref _surfaceEpoch)) return false;
        _surfaceAttached = false;
        _drawable = default;
        HostLifecycle.SurfaceChanged(false);
        return true;
    }
    private void WaitForReplacementWindow98()
    {
        _surfaceAttached=false;
        _drawable=default;
        Interlocked.Increment(ref _surfaceEpoch);
        HostLifecycle.SurfaceChanged(false);
        try { _render.Invoke(graphics => graphics.SuspendWindow()); }
        catch(Exception error) { ReportGraphicsFailure98(error); }
    }
    private void ReportGraphicsFailure98(Exception error)
    {
        if(_closed || _graphicsFailed98)return;
        _graphicsFailed98 = true;
        _surfaceAttached = false;
        _drawable = default;
        HostLifecycle.SurfaceChanged(false);
        GraphicsFailed?.Invoke(error);
    }
    private void EnsureSurface()
    {
        ObserveWindowSurfaceLoss98();
        if (_closed || _graphicsFailed98 || _surfaceAttached || Holder?.Surface is not { IsValid: true } surface) return;
        try
        {
            _drawable = _render.AttachWindow(surface);
            Interlocked.Increment(ref _surfaceEpoch);
            _surfaceAttached = true;
            HostLifecycle.SurfaceChanged(true);
        }
        catch(AndroidWindowSurfaceLost98Exception) { WaitForReplacementWindow98(); }
        catch(Exception error) { ReportGraphicsFailure98(error); }
    }
    private void DetachSurface()
    {
        _pointer.Cancel();
        HostLifecycle.SurfaceChanged(false);
        if(!_surfaceAttached)return;
        Interlocked.Increment(ref _surfaceEpoch);
        _surfaceAttached = false;
        _drawable = default;
        try { _render.Invoke(graphics => graphics.SuspendWindow()); }
        catch(Exception error) { ReportGraphicsFailure98(error); }
    }
    /// <summary>Call on the UI thread from Activity.OnDestroy before base.OnDestroy.</summary>
    public void ActivityDestroyed()
    {
        if (_closed) return;
        _pointer.Cancel();
        _closed = true;
        Interlocked.Increment(ref _surfaceEpoch);
        HostLifecycle.Dispose();
        Holder?.RemoveCallback(this);
        try { _renderThread?.Dispose(); }
        catch(Exception error)
        {
            global::Android.Util.Log.Error("TrainzLab", "Android graphics shutdown failed: " + error);
        }
        finally { _ui98.Dispose(); }
    }
    private void RequireOpen() => ObjectDisposedException.ThrowIf(_closed, this);
}
