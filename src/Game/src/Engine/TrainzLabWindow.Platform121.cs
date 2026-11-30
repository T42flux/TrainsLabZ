using OpenTK.Windowing.Common;
using TrainzLab.Platform;
using TrainzLab.Platform.Desktop;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private OpenTkGraphicsSurface? _platformSurface121;
    public IGraphicsSurface PlatformSurface => _platformSurface121 ??=
        new OpenTkGraphicsSurface(this);
    public IPlatformClock PlatformClock { get; } = new MonotonicPlatformClock();
    public PlatformLifecycle PlatformLifetime { get; } = new();
    public QueuedPointerInput PlatformPointerInput => _pointerRouter.PlatformInput;
    public IContentStorage PlatformContent => RuntimePaths.ContentStorage(_options.AssetsDir);
    public IUserStorage PlatformUserData => RuntimePaths.UserStorage(_options.StateDir);

    private void InitializePlatform121()
    {
        _platformSurface121 = new OpenTkGraphicsSurface(this);
        bool available = _options.ShellScenario is not null ||
            (IsFocused && WindowState != OpenTK.Windowing.Common.WindowState.Minimized);
        PlatformLifetime.Transition(available ? PlatformLifecycleState.Resumed :
            PlatformLifecycleState.Paused, "window-load");
    }
    private void SetPlatformFocus121(bool focused)
    {
        if (PlatformLifetime.State == PlatformLifecycleState.Stopped) return;
        PlatformLifetime.Transition(focused ? PlatformLifecycleState.Resumed :
            PlatformLifecycleState.Paused, focused ? "focus-gain" : "focus-loss");
        if (PlatformLifetime.LastNotificationError is { } error)
            Console.Error.WriteLine("platform-lifecycle: " + error);
        if (!focused) PlatformPointerInput.Clear();
    }
    protected override void OnMinimized(MinimizedEventArgs e)
    {
        base.OnMinimized(e);
        // Existing focus fixture and game pause/camera policy retain ownership.
        // Only the portable host lifetime and its queued input change here.
        if (_shellScenario is not null) return;
        if (e.IsMinimized)
        {
            SetPlatformFocus121(false);
            _pointerRouter.Cancel("host-minimized");
        }
        else SetPlatformFocus121(IsFocused);
    }
}
