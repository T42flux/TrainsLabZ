using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using OpenTK.Windowing.Common;
using OpenTK.Windowing.GraphicsLibraryFramework;
using TrainzLab.Platform;
using TrainzLab.Platform.Android;

namespace TrainzLab.Engine.Android;

/// <summary>Runs the actual TrainzLabWindow OnLoad/update/render/unload orchestration
/// through its Android base. The existing menus, native/session, UI, source effects
/// and full normal save code are reused; no separate Scene or minimal-game presenter.</summary>
public sealed class AndroidShellFrameConsumer : IAndroidFrameConsumer,IAndroidActiveFrameConsumer,
    IAndroidFramePresentationOwner,IAndroidFrameConsumerShutdown,IDisposable
{
    private readonly Func<AndroidWindowServices> _services;
    private readonly EngineOptions _options;
    private sealed record HostEvent(bool Edge,Action<AndroidEngineWindow> Apply);
    private readonly ConcurrentQueue<HostEvent> _events=new();
    private AndroidEngineWindow? _window;
    private QueuedPointerInput? _input;
    private bool _active,_lost,_disposed;
    private double? _previous;
    public bool PresentsFrames=>true;
    public AndroidShellFrameConsumer(EngineOptions options,Func<AndroidWindowServices> services)
    { _options=options;_services=services; }
    public void BindInput(QueuedPointerInput input)
    {if(_input is not null)throw new InvalidOperationException("Input already bound.");_input=input;}
    public void QueueKey(Keys key,int scanCode,KeyModifiers modifiers,bool down,bool repeat)
        =>_events.Enqueue(new(true,window=>window.HostKey(key,scanCode,modifiers,down,repeat)));
    public void QueueText(int unicodeScalar)=>_events.Enqueue(new(false,window=>window.HostText(unicodeScalar)));
    public void QueueRelativeMouse(float dx,float dy)=>_events.Enqueue(new(false,window=>window.HostRelativeMouse(dx,dy)));
    public void ContextCreated(AndroidGraphicsSurface surface)
    {
        ObjectDisposedException.ThrowIf(_disposed,this);
        if(_lost||_window is not null)throw new NotSupportedException("Actual driver context loss requires the full GPU recipe rebuild path; the existing game is never reset/reconstructed silently.");
        if(_input is null)throw new InvalidOperationException("Bind Android input before attaching the view.");
        Type game=typeof(EngineOptions).Assembly.GetType("TrainzLab.Engine.TrainzLabWindow",true)!;
        // Test BEFORE invoking a constructor. The immutable desktop candidate
        // fails here; it is never instantiated as an uninitialized desktop window.
        if(!typeof(AndroidEngineWindow).IsAssignableFrom(game))
            throw new InvalidOperationException("The actual engine must be source-built with TRAINZLAB_ANDROID and AndroidEngineWindow; a desktop GameWindow binary is not a port.");
        NativeOpenAlAndroid.RequireActualLibrary();
        GlesGateway.Attach(surface);
        using(AndroidEngineWindow.ConstructionScope(_services()))
            _window=(AndroidEngineWindow)(Activator.CreateInstance(game,_options)??throw new InvalidOperationException("Game constructor returned no window."));
        _window.HostResize(surface.DrawableSize);
        _window.HostLoad();
    }
    public void SurfaceResized(PixelSize size)=>_window?.HostResize(size);
    public void ActiveChanged(bool active)
    {
        _previous=null;_active=active;
        try { _window?.HostActive(active); }
        finally
        {
            if(!active)
            {
                _input?.Clear();
                while(_events.TryDequeue(out _)) { }
            }
        }
    }
    public void Frame(double monotonicSeconds)
    {
        if(!_active||_lost)return;
        var window=_window??throw new InvalidOperationException("No real game shell.");
        GlesGateway.BeginFrameValidation(); // fix2: one full EGL check per frame
        if(!double.IsFinite(monotonicSeconds)||(_previous is {} previous&&monotonicSeconds<previous))
            throw new InvalidOperationException("Host clock must be finite and monotonic.");
        double elapsed=_previous is {} last?monotonicSeconds-last:0;
        _previous=monotonicSeconds;
        int count=_input!.Count;
        for(int i=0;i<count&&_input.TryDequeue(out var sample);i++)window.HostPointer(sample);
        int eventCount=_events.Count;
        for(int i=0;i<eventCount&&_events.TryDequeue(out var action);i++)
        {action.Apply(window);if(action.Edge)break;} // Keep fast Down/Up and IME deletion edges in separate source polls.
        window.HostFrame(elapsed); // Actual shell presents exactly once itself.
    }
    public void ContextLost()
    {
        _lost=true;_active=false;_previous=null;
        _window?.HostContextLost();
    }
    public void StopWhileContextCurrent()
    {
        if(_window is null)return;
        var window = _window;
        _window = null;
        try { window.HostActive(false); }
        finally { window.Dispose(); }
    }
    public void Dispose()
    {
        if(_disposed)return;_disposed=true;
        if(_window is not null&&!_lost)
            throw new InvalidOperationException("Android render owner must call StopWhileContextCurrent before destroying EGL.");
        _window=null;
    }
}

/// <summary>Preserves the actual authored AudioEngine/OpenAL orchestration.
/// Requires a real packaged ARM64 Android OpenAL implementation; no fake ALC
/// device/context/source handles or silent no-audio success path.</summary>
public static class NativeOpenAlAndroid
{
    private static nint _library;
    public static void RequireActualLibrary()
    {
        if(_library!=0)return;
        nint actual=NativeLibrary.Load("libopenal.so");
        foreach(string entry in new[]{"alcOpenDevice","alcCreateContext","alcMakeContextCurrent","alGenSources","alBufferData","alSourcePlay"})
            if(!NativeLibrary.TryGetExport(actual,entry,out _))
            {NativeLibrary.Free(actual);throw new EntryPointNotFoundException("Packaged OpenAL lacks actual "+entry);}
        try
        {
            // OpenTK4.9.4 owns one assembly-wide resolver in ALLoader.
            // Installing another here poisons AL/ALC static initialization.
            OpenTK.Audio.OpenAL.OpenALLibraryNameContainer.OverridePath="libopenal.so";
            OpenTK.Audio.OpenAL.ALBase.RegisterOpenALResolver();
            _library=actual;
        }
        catch {NativeLibrary.Free(actual);throw;}
    }
}
