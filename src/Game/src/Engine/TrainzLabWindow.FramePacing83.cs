using System.Diagnostics;
using System.Text.Json;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    // Opt-in, preallocated diagnostics. No per-frame allocation or file I/O;
    // the ordinary game pays only a null check. Write after the window closes.
    private readonly string? _framePacingDirectory83=OptionalDiagnosticPath83("TRAINZLAB_FRAME_PACING83");
    private FramePacing83[]? _framePacingSamples83;
    private int _framePacingCount83;
    private long _framePacingLast83;
    private long _framePacingWorldAllocated83,_framePacingContextAllocated83;
    private long _framePacingShellAllocated83,_framePacingDrawAllocated83,_framePacingOverlayAllocated83,_framePacingHudAllocated83;
    private double _pacingUpdateMs83,_pacingShellMs83,_pacingWorldMs83,_pacingScriptMs83,_pacingSignalMs83;
    private double _pacingPreviousSwapMs83,_pacingLimiterMs83;
    private readonly struct PacingUpdateScope83(TrainzLabWindow? owner,long stamp):IDisposable
    {
        public void Dispose(){if(owner is not null)owner._pacingUpdateMs83=Stopwatch.GetElapsedTime(stamp).TotalMilliseconds;}
    }
    private PacingUpdateScope83 BeginPacingUpdate83()
    {
        if(_framePacingDirectory83 is null)return default;
        _pacingUpdateMs83=_pacingShellMs83=_pacingWorldMs83=_pacingScriptMs83=_pacingSignalMs83=0;
        return new(this,Stopwatch.GetTimestamp());
    }
    private long PacingAllocated83()=>_framePacingDirectory83 is null?0:GC.GetAllocatedBytesForCurrentThread();
    private readonly record struct FramePacing83(double Seconds,double GapMs,double DrawMs,double UiMs,
        long NativeFrames,double SimulationClock,double PendingSeconds,int Gen0,int Gen1,int Gen2,string? Phase,
        long AllocatedThreadBytes,long WorldAllocatedBytes,long ContextAllocatedBytes,long ShellAllocatedBytes,
        long DrawAllocatedBytes,long OverlayAllocatedBytes,long HudAllocatedBytes,
        double UpdateMs,double ShellMs,double WorldMs,double ScriptMs,double SignalMs,double PreviousSwapMs,double LimiterMs,
        float CameraX,float CameraY,float CameraZ,float CameraYaw,float CameraPitch,
        float PointerX,float PointerY,int PointerButtons,bool Focused,string CameraMode);

    private static double WindowUpdateFrequency83(EngineOptions options)
    {
#if !TRAINZLAB_ANDROID
        if(options.ShellScenario is null)return 0; // Interactive desktop: hardware-limited when VSync is off.
#endif
        return options.ShellScenario is null || (options.ShellScenario=="normal-play83" &&
            OptionalDiagnosticPath83("TRAINZLAB_FRAME_PACING83") is not null)
             ?SimulationCadence.MaximumFramesPerSecond:60.0;
    }

    private double EffectiveRenderMaximum83
    {
        get
        {
#if TRAINZLAB_ANDROID
            return Math.Min(SimulationCadence.MaximumFramesPerSecond, _shellSettings.MobileFrameTarget98);
#else
            return UpdateFrequency; // The same zero/positive limit controls both desktop schedulers.
#endif
        }
    }

    private void RecordFramePacing83(double drawMs,double uiMs)
    {
        if(_framePacingDirectory83 is null)return;
        // Allocate before the first scene sample; no growing collection/boxing.
        _framePacingSamples83??=new FramePacing83[65536];
        long now=Stopwatch.GetTimestamp();
        double gap=_framePacingLast83==0?0:(now-_framePacingLast83)*1000.0/Stopwatch.Frequency;
        _framePacingLast83=now;
        int slot=_framePacingCount83++%_framePacingSamples83.Length;
        _framePacingSamples83[slot]=new(_performanceWall.Elapsed.TotalSeconds,gap,drawMs,uiMs,
            _sim?.NativeWorld?.CompletedFrames??0,_clock,_simulationCadence.PendingSeconds,
            GC.CollectionCount(0),GC.CollectionCount(1),GC.CollectionCount(2),_normalPlayPhase83,
            GC.GetAllocatedBytesForCurrentThread(),_framePacingWorldAllocated83,_framePacingContextAllocated83,
            _framePacingShellAllocated83,_framePacingDrawAllocated83,_framePacingOverlayAllocated83,_framePacingHudAllocated83,
            _pacingUpdateMs83,_pacingShellMs83,_pacingWorldMs83,_pacingScriptMs83,_pacingSignalMs83,_pacingPreviousSwapMs83,_pacingLimiterMs83,
            _camera?.Position.X??0,_camera?.Position.Y??0,_camera?.Position.Z??0,_camera?.Yaw??0,_camera?.Pitch??0,
            MouseState.Position.X,MouseState.Position.Y,
            (MouseState.IsButtonDown(OpenTK.Windowing.GraphicsLibraryFramework.MouseButton.Left)?1:0)|
            (MouseState.IsButtonDown(OpenTK.Windowing.GraphicsLibraryFramework.MouseButton.Right)?2:0),_shellFocus,_driverCameraMode);
    }

    private void FlushFramePacing83()
    {
        if(_framePacingDirectory83 is null||_framePacingSamples83 is null)return;
        int count=Math.Min(_framePacingCount83,_framePacingSamples83.Length);
        var rows=new FramePacing83[count];
        int first=Math.Max(0,_framePacingCount83-count);
        for(int i=0;i<count;i++)rows[i]=_framePacingSamples83[(first+i)%_framePacingSamples83.Length];
        Directory.CreateDirectory(_framePacingDirectory83);
        File.WriteAllText(Path.Combine(_framePacingDirectory83,"frame-pacing83.json"),JsonSerializer.Serialize(new{
            qualification="Actual frame-completion intervals; preallocated ring, output only on unload. Named normal-play test uses ordinary interactive update frequency when enabled.",
            updateFrequency=WindowUpdateFrequency83(_options),vsync=_shellSettings.VSync,samples=rows}));
    }
}
