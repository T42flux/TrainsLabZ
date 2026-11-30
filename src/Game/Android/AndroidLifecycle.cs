namespace TrainzLab.Platform.Android;

/// <summary>Activity resume, window focus and an EGL-capable surface must all be
/// present before frame work resumes. Call from the Activity/UI owner thread.</summary>
public sealed class AndroidLifecycle : IDisposable
{
    private bool _resumed, _focused, _surface;
    private bool _disposed;
    private readonly Action _cancelPointer;
    public PlatformLifecycle Lifetime { get; } = new();
    public AndroidLifecycle(Action cancelPointer) => _cancelPointer = cancelPointer;
    public void ActivityResumed() { _resumed = true; Update("activity-resume"); }
    public void ActivityPaused() { _resumed = false; Update("activity-pause"); }
    public void WindowFocusChanged(bool focused) { _focused = focused; Update("window-focus"); }
    public void SurfaceChanged(bool available) { _surface = available; Update("surface"); }
    private void Update(string reason)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_resumed && _focused && _surface)
            Lifetime.Transition(PlatformLifecycleState.Resumed, reason);
        else
        {
            _cancelPointer();
            Lifetime.Transition(PlatformLifecycleState.Paused, reason);
        }
    }
    public void Dispose()
    {
        if (_disposed) return;
        _cancelPointer();
        Lifetime.Dispose();
        _disposed = true;
    }
}
