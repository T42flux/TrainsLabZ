using OpenTK.Windowing.Common;
using OpenTK.Windowing.Desktop;

namespace TrainzLab.Platform.Desktop;

/// <summary>Non-owning wrapper of the game's actual OpenTK window/context.
/// The window retains construction, GL binding loading and destruction.</summary>
public sealed class OpenTkGraphicsSurface : IGraphicsSurface
{
    private readonly NativeWindow _window;
    private readonly int _threadId = Environment.CurrentManagedThreadId;
    public OpenTkGraphicsSurface(NativeWindow window)
    {
        _window = window ?? throw new ArgumentNullException(nameof(window));
        if (window.API != ContextAPI.OpenGL)
            throw new ArgumentException("Desktop surface requires an OpenGL context.", nameof(window));
        Capabilities = new(GraphicsApi.OpenGl, window.APIVersion.Major,
            window.APIVersion.Minor, ContextLossPossible: false);
    }
    public PixelSize DrawableSize
    { get { CheckThread(); var size = _window.FramebufferSize; return new(size.X, size.Y); } }
    public GraphicsCapabilities Capabilities { get; }
    public bool IsCurrent { get { CheckThread(); return _window.Context.IsCurrent; } }
    public void MakeCurrent() { CheckThread(); _window.Context.MakeCurrent(); }
    public void SwapBuffers()
    {
        CheckThread();
        if (!_window.Context.IsCurrent) throw new InvalidOperationException("Graphics context is not current.");
        _window.Context.SwapBuffers();
    }
    private void CheckThread()
    {
        if (Environment.CurrentManagedThreadId != _threadId)
            throw new InvalidOperationException("Graphics surface used outside its owner thread.");
    }
}
