using TrainzLab.Platform;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private bool _androidHostAudioPaused;
    public IGraphicsSurface PlatformSurface => Services.Graphics;
    public IPlatformClock PlatformClock => Services.Clock;
    public PlatformLifecycle PlatformLifetime { get; } = new();
    public QueuedPointerInput PlatformPointerInput => _pointerRouter.PlatformInput;
    public IContentStorage PlatformContent => RuntimePaths.ContentStorage(_options.AssetsDir);
    public IUserStorage PlatformUserData => RuntimePaths.UserStorage(_options.StateDir);
    private void InitializePlatform121()
    {
        _pointerRouter.PollDesktopMouse=false;
        // Bind the real Android queue at the existing pointer-router seam. The
        // host copies into this queue; the router retains touch identity/repeats.
        PlatformLifetime.Transition(IsFocused?PlatformLifecycleState.Resumed:PlatformLifecycleState.Paused,"android-load");
    }
    private void SetPlatformFocus121(bool focused)
    {
        if(PlatformLifetime.State==PlatformLifecycleState.Stopped)return;
        PlatformLifetime.Transition(focused?PlatformLifecycleState.Resumed:PlatformLifecycleState.Paused,
            focused?"android-focus-gain":"android-focus-loss");
        if(!focused)PlatformPointerInput.Clear();
        if(!focused){_audio?.PauseAll();_androidHostAudioPaused=true;}
        else if(_androidHostAudioPaused&&_shellState!=ShellStateKind.Paused)
        {_audio?.ResumeAll();_androidHostAudioPaused=false;}
        if(PlatformLifetime.LastNotificationError is {} error)throw new InvalidOperationException("Android game lifecycle notification failed.",error);
    }
    // Called by the host on the graphics thread, not a parallel gameplay input path.
    protected override void OnPlatformPointer(in PlatformPointerSample sample)=>PlatformPointerInput.Enqueue(sample);
    protected override bool WantsTextInput=>
#if TRAINZLAB_SURVEYOR_90S1
        SurveyorTextOwnsInput90||
#endif
        _driverSaveNameOpen||FindOwnsTextInput98||QuickDriveDateOwnsText98||SettingsEditorOwnsInput||GlobalConsistNameOwnsText98||UserConsistNameOwnsText98||ImportedContentOwnsText98||DebugTyping||SourceHelpOwnsInput78;
    protected override void ValidateHostGameState()
    {
        if(_audio is{Enabled:false})throw new InvalidOperationException("The actual Android OpenAL device failed to initialize; no silent no-audio playable result is accepted.");
    }
    protected override void OnHostContextLost()
    {
        // Terminal DRIVER loss is separate from ordinary pause/surface lifetime,
        // which retains EGL. Stop real CPU/audio owners without deleting stale GL
        // names in the lost context. Never claim a successful GPU rebuild or save.
        PlatformLifetime.Dispose();PlatformPointerInput.Clear();
        _shellLoad?.Cancel.Cancel();
        try{_audio?.Dispose();_audio=null;}
        finally
        {
            try{_nativeSession?.Dispose();_nativeSession=null;}
            finally{_gslHost?.Dispose();_gslHost=null;}
        }
    }
}
