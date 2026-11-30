namespace TrainzLab.Platform.Android;

/// <summary>The production game implementation owns simulation, menus, authored
/// content, save schemas and the GLES renderer. The host never fabricates them.</summary>
public interface IAndroidGameRuntime : IDisposable
{
    void GraphicsCreated(IGraphicsSurface surface);
    void Resize(PixelSize size);
    void Resume();
    void Suspend();
    void Pointer(in PlatformPointerSample sample);
    void Update(double elapsedSeconds);
    void Render();
    void GraphicsLost();
}

/// <summary>Called only on the graphics owner thread. Suspend is synchronous:
/// release held controls/horns and commit any game-owned checkpoint there.</summary>
public sealed class AndroidFramePump : IDisposable
{
    private readonly IAndroidGameRuntime _game;
    private readonly QueuedPointerInput _input;
    private readonly int _owner = Environment.CurrentManagedThreadId;
    private bool _active, _attached, _disposed;
    private double? _previous;

    public AndroidFramePump(IAndroidGameRuntime game, QueuedPointerInput input)
    { _game = game; _input = input; }

    private void RequireOwner()
    {
        if (Environment.CurrentManagedThreadId != _owner)
            throw new InvalidOperationException("Game callbacks require the graphics owner thread.");
        ObjectDisposedException.ThrowIf(_disposed, this);
    }

    public void Attach(IGraphicsSurface surface)
    {
        RequireOwner();
        if (_attached) throw new InvalidOperationException("Graphics already attached.");
        if (surface.Capabilities.Api != GraphicsApi.OpenGles || surface.Capabilities.MajorVersion < 3 || !surface.IsCurrent)
            throw new InvalidOperationException("The game requires a current GLES3 context.");
        // Mark first so failure cleanup also releases partially-created GPU state.
        _attached = true;
        _previous = null;
        _game.GraphicsCreated(surface);
    }

    public void Resize(PixelSize size)
    {
        RequireOwner();
        if (_attached && size.IsDrawable) _game.Resize(size);
    }

    public void SetActive(bool active)
    {
        RequireOwner();
        if (active == _active) return;
        if (active && !_attached) throw new InvalidOperationException("Resume requires graphics.");
        _previous = null;
        _active = active;
        if (active) _game.Resume();
        else
        {
            _input.Clear();
            // Pointer cancellation is independent of whether the platform queued one.
            try { _game.Pointer(new(PlatformPointerPhase.Cancel, 0, 0, -1,
                PlatformPointerKind.Touch, PlatformPointerButton.Primary, 0, 0)); }
            finally { _game.Suspend(); }
        }
    }

    public void Frame(double monotonicSeconds)
    {
        RequireOwner();
        if (!double.IsFinite(monotonicSeconds) || monotonicSeconds < 0)
            throw new ArgumentOutOfRangeException(nameof(monotonicSeconds));
        if (!_active || !_attached) return;
        if (_previous is { } previous && monotonicSeconds < previous)
            throw new InvalidOperationException("Host clock moved backwards.");
        double elapsed = _previous is { } last ? monotonicSeconds - last : 0;
        _previous = monotonicSeconds;
        // Bound work to the batch present at frame entry; never chase a producer.
        int count = _input.Count;
        for (int i = 0; i < count && _input.TryDequeue(out var sample); i++) _game.Pointer(sample);
        _game.Update(elapsed);
        _game.Render();
    }

    public void Detach()
    {
        RequireOwner();
        try { SetActive(false); }
        finally
        {
            if (_attached)
            {
                _attached = false;
                _previous = null;
                _game.GraphicsLost();
            }
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        RequireOwner();
        try { Detach(); }
        finally
        {
            _disposed = true;
            _game.Dispose();
        }
    }
}
