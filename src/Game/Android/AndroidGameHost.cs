namespace TrainzLab.Platform.Android;

public sealed record AndroidGameServices(IContentStorage Content, IUserStorage UserStorage,
    IPlatformClock Clock);

/// <summary>Constructed before the SurfaceView, bound before SetContentView, and
/// executed/disposed on its render thread. Runtime creation never opens GLFW.</summary>
public sealed class AndroidGameHost : IAndroidFrameConsumer, IAndroidActiveFrameConsumer, IDisposable
{
    private readonly Func<AndroidGameServices, IAndroidGameRuntime> _create;
    private readonly AndroidGameServices _services;
    private QueuedPointerInput? _input;
    private AndroidFramePump? _pump;
    private bool _disposed;

    public AndroidGameHost(Func<AndroidGameServices, IAndroidGameRuntime> create, AndroidGameServices services)
    { _create = create; _services = services; }

    public void BindInput(QueuedPointerInput input)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_input is not null) throw new InvalidOperationException("Input already bound.");
        _input = input;
    }

    public void ContextCreated(AndroidGraphicsSurface surface)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_input is null) throw new InvalidOperationException("Bind input before attaching the Android view.");
        _pump ??= new(_create(_services) ?? throw new InvalidOperationException("Game runtime factory returned null."), _input);
        _pump.Attach(surface);
    }
    public void SurfaceResized(PixelSize size) => _pump?.Resize(size);
    public void ActiveChanged(bool active) => _pump?.SetActive(active);
    public void Frame(double monotonicSeconds) => (_pump ?? throw new InvalidOperationException("No game runtime.")).Frame(monotonicSeconds);
    public void ContextLost() => _pump?.Detach();
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _pump?.Dispose();
    }
}
