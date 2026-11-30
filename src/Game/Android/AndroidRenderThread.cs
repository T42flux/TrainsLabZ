using System.Collections.Concurrent;

namespace TrainzLab.Platform.Android;

/// <summary>The GLES GameHost implements this boundary; desktop renderer calls
/// and shaders are not automatically portable to this interface.</summary>
public interface IAndroidFrameConsumer
{
    void ContextCreated(AndroidGraphicsSurface surface);
    void SurfaceResized(PixelSize size);
    void Frame(double monotonicSeconds);
    void ContextLost();
}

/// <summary>Optional graphics-thread lifetime callbacks. A pause completes before
/// the UI thread returns from its Activity/surface lifetime transition.</summary>
public interface IAndroidActiveFrameConsumer
{
    void ActiveChanged(bool active);
}

/// <summary>Serializes every EGL/renderer operation onto one thread. Surface detach
/// is synchronous so SurfaceHolder destruction cannot race a game draw.</summary>
public sealed class AndroidRenderThread : IDisposable
{
    private sealed record Command(Action Operation, TaskCompletionSource Completion);
    private readonly BlockingCollection<Command> _commands = new();
    private readonly Thread _thread;
    private readonly IAndroidFrameConsumer _consumer;
    private readonly IPlatformClock _clock;
    private readonly TaskCompletionSource _started = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private AndroidGraphicsSurface _graphics = null!;
    private bool _active;
    private volatile bool _disposed;
    private volatile Exception? _terminalFailure;
    public Exception? LastFailure { get; private set; }
    public Exception? LastNotificationError { get; private set; }
    public event Action<Exception>? Failed;
    internal event Action? WindowSurfaceLost98;
    public AndroidRenderThread(IAndroidFrameConsumer consumer, IPlatformClock clock)
    {
        _consumer = consumer; _clock = clock;
        _thread = new Thread(Run) { IsBackground = true, Name = "TrainzLab.Android.Graphics" };
        _thread.Start();
        _started.Task.GetAwaiter().GetResult();
    }
    public void Invoke(Action<AndroidGraphicsSurface> action)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_terminalFailure is { } failure) throw new InvalidOperationException("Android graphics thread failed.", failure);
        if (Thread.CurrentThread == _thread) { action(_graphics); return; }
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        try { _commands.Add(new(() => action(_graphics), completion)); }
        catch (InvalidOperationException) when (_terminalFailure is { } failed)
        {
            throw new InvalidOperationException("Android graphics thread failed.", failed);
        }
        completion.Task.GetAwaiter().GetResult();
    }
    public void SetActive(bool active) => Invoke(_ => ChangeActive(active));
    private void ChangeActive(bool active)
    {
        if (_active == active) return;
        // Stop drawing even if the game's suspend/checkpoint callback throws.
        _active = false;
        if (_consumer is IAndroidActiveFrameConsumer lifetime) lifetime.ActiveChanged(active);
        _active = active;
    }
    public PixelSize AttachWindow(global::Android.Views.Surface window)
    {
        PixelSize size=default;
        Invoke(graphics =>
        {
            graphics.Attach(window);
            size=graphics.DrawableSize;
            _consumer.SurfaceResized(size);
        });
        return size;
    }
    public PixelSize RefreshSize()
    {
        PixelSize size = default;
        Invoke(graphics =>
        {
            graphics.RefreshSize();
            size = graphics.DrawableSize;
            _consumer.SurfaceResized(size);
        });
        return size;
    }
    private static void Execute(Command command)
    {
        try { command.Operation(); command.Completion.SetResult(); }
        catch (Exception error) { command.Completion.SetException(error); }
    }
    private void Run()
    {
        // build97-fix5: the game's main (render) thread at Android's display priority (nice -4); the default left it
        // competing with every background thread of the system.
        try { global::Android.OS.Process.SetThreadPriority(global::Android.OS.ThreadPriority.Display); }
        catch (Exception) { }
        try
        {
            _graphics = new AndroidGraphicsSurface();
            _graphics.ContextCreated += _ => _consumer.ContextCreated(_graphics);
            _graphics.ContextLost += _consumer.ContextLost;
            _started.SetResult();
            while (!_commands.IsCompleted)
            {
                if (!_active || !_graphics.DrawableSize.IsDrawable)
                {
                    if (_commands.TryTake(out var command, Timeout.Infinite)) Execute(command);
                    continue;
                }
                while (_commands.TryTake(out var command)) Execute(command);
                if (!_active || !_graphics.DrawableSize.IsDrawable || _commands.IsCompleted) continue;
                try
                {
                    _consumer.Frame(_clock.Seconds);
                    if (_consumer is not IAndroidFramePresentationOwner { PresentsFrames: true })
                        _graphics.SwapBuffers();
                }
                catch (Exception error)
                {
                    if(error is AndroidWindowSurfaceLost98Exception)
                    {
                        try
                        {
                            ChangeActive(false);
                            _graphics.SuspendWindow();
                            WindowSurfaceLost98?.Invoke();
                            continue;
                        }
                        catch(Exception recovery)
                        {
                            error = new AggregateException(error,recovery);
                        }
                    }
                    // Capture original stack and EGL generation BEFORE cleanup invalidates the context.
                    string failure87=$"ANDROID87 frame-failure thread={Environment.CurrentManagedThreadId} active={_active} generation={_graphics.ContextGeneration} drawable={_graphics.DrawableSize}: {error}";
                    try
                    {
                        for(int offset87=0;offset87<failure87.Length;offset87+=900)
                            global::Android.Util.Log.Error("TrainzLab.Graphics87",$"{offset87}/"+failure87.Substring(offset87,Math.Min(900,failure87.Length-offset87)));
                    }
                    catch(Exception logging87) { error=new AggregateException(error,logging87); }
                    try { ChangeActive(false); }
                    catch (Exception suspend) { error = new AggregateException(error, suspend); }
                    try
                    {
                        // A managed frame failure may leave a usable EGL context. Dispose
                        // the real game before EGL invalidates its resources and audio.
                        if (!IncludesContextLoss98(error) && _graphics.IsCurrent &&
                            _consumer is IAndroidFrameConsumerShutdown shutdown)
                            shutdown.StopWhileContextCurrent();
                    }
                    catch (Exception shutdownError) { error = new AggregateException(error, shutdownError); }
                    try { _graphics.Detach(); }
                    catch (Exception cleanup) { error = new AggregateException(error, cleanup); }
                    System.Runtime.ExceptionServices.ExceptionDispatchInfo.Throw(error);
                }
            }
        }
        catch (Exception error)
        {
            _terminalFailure = error;
            _commands.CompleteAdding();
            while (_commands.TryTake(out var pending)) pending.Completion.TrySetException(error);
            if (!_started.TrySetException(error)) NotifyFailure(error);
        }
        finally
        {
            try { ChangeActive(false); }
            catch (Exception suspend) { NotifyFailure(suspend); }
            // EGL teardown invalidates GPU handles before ContextLost is notified.
            try { if (_consumer is IAndroidFrameConsumerShutdown shutdown && _graphics?.IsCurrent == true) shutdown.StopWhileContextCurrent(); }
            catch (Exception shutdownError) { NotifyFailure(shutdownError); }
            try { _graphics?.Dispose(); }
            catch (Exception cleanup) { NotifyFailure(cleanup); }
            try { if (_consumer is IDisposable disposable) disposable.Dispose(); }
            catch (Exception cleanup) { NotifyFailure(cleanup); }
        }
    }
    private static bool IncludesContextLoss98(Exception error) => error switch
    {
        AndroidGraphicsContextLostException => true,
        AggregateException aggregate => aggregate.InnerExceptions.Any(IncludesContextLoss98),
        { InnerException: { } inner } => IncludesContextLoss98(inner),
        _ => false
    };
    private void NotifyFailure(Exception error)
    {
        LastFailure = error;
        if (Failed is not { } notification) return;
        foreach (Action<Exception> observer in notification.GetInvocationList())
        {
            try { observer(error); }
            catch (Exception callback) { LastNotificationError = callback; }
        }
    }
    public void Dispose()
    {
        if (_disposed) return;
        if (Thread.CurrentThread == _thread)
            throw new InvalidOperationException("Dispose AndroidRenderThread from the Activity owner thread.");
        try { if (_terminalFailure is null) Invoke(_ => ChangeActive(false)); }
        finally
        {
            _disposed = true;
            _commands.CompleteAdding();
            _thread.Join();
            _commands.Dispose();
        }
    }
}
