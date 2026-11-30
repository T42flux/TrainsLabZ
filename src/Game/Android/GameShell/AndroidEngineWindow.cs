using OpenTK.Mathematics;
using OpenTK.Windowing.Common;
using OpenTK.Windowing.Desktop;
using OpenTK.Windowing.GraphicsLibraryFramework;
using TrainzLab.Platform;

namespace TrainzLab.Engine.Android;

/// <summary>Real Android host services, installed on the graphics thread BEFORE
/// constructing the existing shell. Never allocates an OpenTK desktop window.</summary>
public sealed record AndroidWindowServices(IGraphicsSurface Graphics, IPlatformClock Clock,
    Action CloseRequested, Action<CursorState> CursorChanged,
    Func<string> ReadClipboard, Action<string> WriteClipboard, Action<int> SwapInterval,
    Func<Vector2> ContentScale,Action<Vector2i> RequestDrawableSize,Action<bool> TextInputChanged);

/// <summary>OpenTK-shaped managed host boundary for the unchanged Window partials.
/// The Android source project aliases GameWindow to this type. EGL, view lifetime,
/// coordinates and input come from real Android callbacks, not desktop GLFW.</summary>
public abstract class AndroidEngineWindow : IDisposable
{
    [ThreadStatic] private static AndroidWindowServices? _construction;
    public static IDisposable ConstructionScope(AndroidWindowServices services)
    {
        if (_construction is not null) throw new InvalidOperationException("Nested Android window construction.");
        _construction = services; return new Scope();
    }
    private sealed class Scope : IDisposable { public void Dispose() => _construction = null; }
    private readonly int _owner = Environment.CurrentManagedThreadId;
    protected AndroidWindowServices Services { get; }
    private bool _loaded, _disposed;
    private CursorState _cursor;
    private VSyncMode _vsync=VSyncMode.On;
    private bool _rawMouse;
    private bool _textInput;
    private Vector2i _clientSize;
    public Vector2i ClientSize
    {
        get=>_clientSize;
        set{Owner();if(value.X<=0||value.Y<=0)throw new ArgumentOutOfRangeException(nameof(value));Services.RequestDrawableSize(value);}
    }
    public Vector2i FramebufferSize => ClientSize;
    public Vector2 MousePosition { get => MouseState.Position; set => throw new NotSupportedException("Android cannot warp the system pointer."); }
    public AndroidMouseState MouseState { get; } = new();
    public AndroidKeyboardState KeyboardState { get; } = new();
    public bool IsFocused { get; private set; }
    public bool IsExiting { get; private set; }
    public bool IsVisible { get; private set; }
    public string Title { get; set; } = "TrainsLabZ";
    public IGraphicsSurface Context=>Services.Graphics;
    public WindowState WindowState
    {
        get=>IsVisible?WindowState.Normal:WindowState.Minimized;
        set{Owner();if(value!=WindowState)throw new NotSupportedException("Android Activity owns real minimize/restore; desktop window-state fixture requests are not emulated.");}
    }
    public WindowBorder WindowBorder
    {get=>WindowBorder.Hidden;set{Owner();if(value!=WindowBorder.Hidden)throw new NotSupportedException("The Android shell uses a real borderless full-screen view.");}}
    public Vector2i Location
    {get=>Vector2i.Zero;set{Owner();if(value!=Vector2i.Zero)throw new NotSupportedException("Android shell windows cannot be moved like desktop windows.");}}
    public bool SupportsRawMouseInput=>true; // Shell app minimum API26; actual captured MotionEvents are delivered below.
    public bool RawMouseInput {get=>_rawMouse;set{Owner();_rawMouse=value;}}
    public event Action<MouseMoveEventArgs>? MouseMove;
    public CursorState CursorState
    {
        get => _cursor;
        set { Owner(); if (_cursor != value) { Services.CursorChanged(value); _cursor = value; } }
    }
    public string ClipboardString { get => Services.ReadClipboard(); set => Services.WriteClipboard(value); }
    public VSyncMode VSync
    {
        get => _vsync;
        set { Owner();Services.SwapInterval(value==VSyncMode.On?1:value==VSyncMode.Off?0:-1);_vsync=value; }
    }
    protected AndroidEngineWindow(int width, int height)
    {
        Services = _construction ?? throw new InvalidOperationException("Actual Android host construction scope is required.");
        _clientSize = new(width,height);
    }
    // Retains compile compatibility for independent desktop diagnostic windows.
    // They still require the real Android construction scope; no hidden GLFW path.
    protected AndroidEngineWindow(GameWindowSettings game, NativeWindowSettings native)
        : this(native.ClientSize.X, native.ClientSize.Y) { Title = native.Title; }
    private void Owner()
    {
        if (Environment.CurrentManagedThreadId != _owner) throw new InvalidOperationException("Android window requires its graphics owner thread.");
        ObjectDisposedException.ThrowIf(_disposed,this);
    }
    public void HostLoad()
    {
        Owner(); if (_loaded) throw new InvalidOperationException("Window already loaded.");
        if (!Services.Graphics.IsCurrent) throw new InvalidOperationException("EGL must be current before shell initialization.");
        _loaded = true; OnLoad();ValidateHostGameState();
    }
    public void HostResize(PixelSize size)
    {
        Owner(); _clientSize = new(size.Width,size.Height);
        if (_loaded && size.IsDrawable) OnResize(new(size.Width,size.Height));
    }
    public void HostActive(bool active)
    {
        Owner(); IsVisible = IsFocused = active;
        if (!active) { KeyboardState.Cancel(); MouseState.Cancel(); }
        try { if (_loaded) OnFocusedChanged(new(active)); }
        finally
        {
            if(!active&&_textInput){_textInput=false;Services.TextInputChanged(false);}
        }
    }
    public void HostPointer(in PlatformPointerSample sample)
    {
        Owner(); MouseState.Position = new(sample.X,sample.Y);
        OnPlatformPointer(sample);
        // Touch is routed ONLY through the production PlatformPointerBridge;
        // duplicating a mouse edge would dispatch the same game command twice.
    }
    public void HostKey(Keys key, int scanCode, KeyModifiers modifiers, bool down, bool repeat)
    {
        Owner(); KeyboardState.Set(key,down);
        if (down) OnKeyDown(new(key,scanCode,modifiers,repeat));
    }
    public void HostText(int unicodeScalar)
    {
        Owner();
        if(IsFocused&&WantsTextInput&&System.Text.Rune.IsValid(unicodeScalar))
            OnTextInput(new(unicodeScalar));
    }
    public void HostRelativeMouse(float x,float y)
    {
        Owner();if(!float.IsFinite(x)||!float.IsFinite(y))throw new ArgumentOutOfRangeException(nameof(x));
        OnMouseMove(new(MouseState.Position,new Vector2(x,y)));
    }
    public void HostContextLost() { Owner(); OnHostContextLost(); }
    public void HostFrame(double elapsed)
    {
        Owner(); if (!_loaded || !IsFocused || IsExiting || ClientSize.X <= 0 || ClientSize.Y <= 0) return;
        if (!double.IsFinite(elapsed) || elapsed < 0) throw new ArgumentOutOfRangeException(nameof(elapsed));
        try
        {
            OnUpdateFrame(new(elapsed));
            ValidateHostGameState();
            bool wants=IsFocused&&WantsTextInput;
            if(wants!=_textInput){_textInput=wants;Services.TextInputChanged(wants);}
            if (!IsExiting) OnRenderFrame(new(elapsed));
        }
        finally { KeyboardState.EndFrame(); MouseState.EndFrame(); }
    }
    public void SwapBuffers() { Owner(); Services.Graphics.SwapBuffers(); }
    public void MakeCurrent() { Owner(); Services.Graphics.MakeCurrent(); }
    public bool TryGetCurrentMonitorScale(out float x,out float y)
    {Owner();var scale=Services.ContentScale();x=scale.X;y=scale.Y;return float.IsFinite(x)&&float.IsFinite(y)&&x>0&&y>0;}
    public void Close()
    {
        Owner();
#if TRAINZLAB_SURVEYOR_90S1
        if(IsExiting)return;
        var closing=new System.ComponentModel.CancelEventArgs();OnClosing(closing);
        if(closing.Cancel)return;
#endif
        IsExiting=true;Services.CloseRequested();
    }
    public void Run() => throw new NotSupportedException("Android Activity owns the frame loop; call HostFrame, not desktop Run.");
    public void ProcessEvents() => throw new NotSupportedException("Android UI callbacks, not GLFW ProcessEvents, own event delivery.");
    public void Dispose()
    {
        if (_disposed) return;
        Owner();
        try
        {
            if (_loaded)
            {
                if (!Services.Graphics.IsCurrent) throw new InvalidOperationException("Shell unload needs its real live EGL context.");
                OnUnload();
            }
        }
        finally { _disposed = true; _loaded = false; }
    }
    protected virtual void OnLoad() { }
    protected virtual void OnUnload() { }
#if TRAINZLAB_SURVEYOR_90S1
    // Voluntary native-host close has the same cancellation contract as the
    // desktop window. Forced Android destruction is NOT claimed cancellable.
    protected virtual void OnClosing(System.ComponentModel.CancelEventArgs args) { }
#endif
    protected virtual void OnUpdateFrame(FrameEventArgs args) { }
    protected virtual void OnRenderFrame(FrameEventArgs args) { }
    protected virtual void OnResize(ResizeEventArgs args) { }
    protected virtual void OnFocusedChanged(FocusedChangedEventArgs args) { }
    protected virtual void OnMinimized(MinimizedEventArgs args) { }
    protected virtual void OnTextInput(TextInputEventArgs args) { }
    protected virtual void OnKeyDown(KeyboardKeyEventArgs args) { }
    protected virtual void OnMouseDown(MouseButtonEventArgs args) { }
    protected virtual void OnMouseUp(MouseButtonEventArgs args) { }
    protected virtual void OnMouseMove(MouseMoveEventArgs args) => MouseMove?.Invoke(args);
    protected virtual void OnPlatformPointer(in PlatformPointerSample sample)
        => throw new NotSupportedException("The actual game pointer-router partial must be included.");
    protected virtual void OnHostContextLost()
        => throw new NotSupportedException("The actual shell's terminal context-loss cleanup must be included.");
    protected virtual bool WantsTextInput=>false;
    protected virtual void ValidateHostGameState() { }
}

public sealed class AndroidKeyboardState
{
    private readonly HashSet<Keys> _held = new(), _pressed = new(), _released = new();
    public bool IsKeyDown(Keys key) => _held.Contains(key);
    public bool IsKeyPressed(Keys key) => _pressed.Contains(key);
    public bool IsKeyReleased(Keys key) => _released.Contains(key);
    public bool IsAnyKeyDown => _held.Count != 0;
    public void Set(Keys key,bool down)
    {
        if (down) { if (_held.Add(key)) _pressed.Add(key); }
        else if (_held.Remove(key)) _released.Add(key);
    }
    public void EndFrame() { _pressed.Clear(); _released.Clear(); }
    public void Cancel() { foreach(var key in _held) _released.Add(key); _held.Clear(); _pressed.Clear(); }
}
public sealed class AndroidMouseState
{
    private Vector2 _position;
    private readonly HashSet<MouseButton> _held = new(), _pressed = new(), _released = new();
    public Vector2 Position { get => _position; set { Delta += value-_position; _position=value; } }
    public Vector2 Delta { get; private set; }
    public Vector2 ScrollDelta { get; private set; }
    public bool IsButtonDown(MouseButton b) => _held.Contains(b);
    public bool IsButtonPressed(MouseButton b) => _pressed.Contains(b);
    public bool IsButtonReleased(MouseButton b) => _released.Contains(b);
    public void SetButton(MouseButton b,bool down)
    { if(down) {if(_held.Add(b))_pressed.Add(b);} else if(_held.Remove(b))_released.Add(b); }
    public void Wheel(float x,float y) => ScrollDelta += new Vector2(x,y);
    public void EndFrame() { Delta=ScrollDelta=Vector2.Zero;_pressed.Clear();_released.Clear(); }
    public void Cancel() { foreach(var b in _held)_released.Add(b);_held.Clear();_pressed.Clear();Delta=ScrollDelta=Vector2.Zero; }
}
