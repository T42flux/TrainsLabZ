using System.Diagnostics;
using System.Text.Json;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private readonly Stopwatch _performanceWall = new();
    private double _performanceNext = 1;
    private int _performanceFrames;
    private double _performanceUpdateMs, _performanceDrawMs, _performanceUiMs;
    private double _performanceSwapMs, _performanceCabMs;
    private double _performanceSimMs, _performancePoseMs, _performanceVmMs, _performanceAnimationMs;
    private double _performanceVmFeedMs, _performanceVmPollMs, _performanceVmConsumeMs;
    private double _performanceBeforeFrame83Ms;
    private double _performanceReadback83Ms,_performanceContacts83Ms,_performancePartFlush83Ms;
    private NativeFrameTimings83 _performanceNativeStages83;
    private NativeReadbackTimings83 _performanceReadbackStages83;
    private readonly Queue<object> _performanceRecent = new();
    private double _performanceDumpNext;
    private string _performanceSummary="Timing samples start with the first rendered scene.";
    private static string? OptionalDiagnosticPath83(string name)
    {
        string? path=Environment.GetEnvironmentVariable(name);
        // A cleared launcher flag can arrive as an empty Windows environment
        // value. Both missing and blank mean diagnostics are disabled.
        return string.IsNullOrWhiteSpace(path)?null:path;
    }
    private void PerformanceFrame(double drawMs, double uiMs)
    {
        RecordFramePacing83(drawMs,uiMs);
        if (!_performanceWall.IsRunning) _performanceWall.Start();
        _performanceFrames++;
        _performanceDrawMs += drawMs;
        _performanceUiMs += uiMs;
        double now = _performanceWall.Elapsed.TotalSeconds;
        if (now < _performanceNext) return;
        var sample = new {
#if TRAINZLAB_ANDROID
            glesGuard136=TrainzLab.Engine.Android.GlesGateway.TakeGuardSample136(),
#endif
            terrainChunksCulled136=_renderer?.TerrainChunksCulled136,
            intervalFrames136=_performanceFrames,
            intervalSeconds136=now-(_performanceNext-1),
            seconds = now, fps = _performanceFrames / (now - (_performanceNext - 1)),
            normalPlayPhase83 = _normalPlayPhase83,
            retention88=CapturePerformanceRetention88(),
            beforeFrame83Ms=_performanceBeforeFrame83Ms/_performanceFrames,
            readback83Ms=_performanceReadback83Ms/_performanceFrames,
            partFlush83Ms=_performancePartFlush83Ms/_performanceFrames,
            contactPublication83Ms=_performanceContacts83Ms/_performanceFrames,
            nativeStages83=_performanceNativeStages83.PerFrame(_performanceFrames),
            readbackStages83=_performanceReadbackStages83.PerFrame(_performanceFrames),
            renderMaximumFps = EffectiveRenderMaximum83,
            nativeSimulationHz = 1 / SimulationCadence.SecondsPerStep,
            nativeSimulationSteps = _simulationCadence.Steps,
            simulatedSeconds = _simulationCadence.SimulatedSeconds, longSteps = _simulationCadence.LongSteps, // fix5
            updateMs = _performanceUpdateMs / _performanceFrames, drawMs = _performanceDrawMs / _performanceFrames,
            uiMs = _performanceUiMs / _performanceFrames, managedMb = GC.GetTotalMemory(false) / 1048576.0,
            simulationMs = _performanceSimMs / _performanceFrames, poseMs = _performancePoseMs / _performanceFrames,
            vmMs = _performanceVmMs / _performanceFrames, animationMs = _performanceAnimationMs / _performanceFrames,
            vmFeedMs=_performanceVmFeedMs/_performanceFrames, vmPollMs=_performanceVmPollMs/_performanceFrames, vmConsumeMs=_performanceVmConsumeMs/_performanceFrames,
            inlineNativeDriverReplyWrites83=_gslHost?.InlineNativeDriverReplyWrites83,
            queuedVmWrites83=_gslHost?.QueuedVmWrites83,
            lastFeedBuildMs=_gslHost?.LastFeedBuildMs,lastFeedSendMs=_gslHost?.LastFeedSendMs,
            pipeWriteMs=_gslHost?.LastPipeWriteMs,pendingVmWrites=_gslHost?.PendingWrites,vmFramesSent=_gslHost?.FramesSent,vmFramesAcknowledged=_gslHost?.FramesAcknowledged,
            cabScriptMs=_performanceCabMs/_performanceFrames, lastCabScriptMs=LastCabScriptMs,
            cabScriptUpdates=CabScriptUpdates, cabScriptError=CabScriptError,
            swapMs = _performanceSwapMs / _performanceFrames,
            audioEnabled = _audio?.Enabled,
            audioPlaying = _audio?.Played, audioFailed = _audio?.PlayFailed,
            audioVoices = _audio?.CountVoices(),
            audioDriving = _audio?.CountVoices(AudioEngine.VoiceClass.Driving),
            audioEvent = _audio?.CountVoices(AudioEngine.VoiceClass.Event),
            audioEngine = _audio?.CountVoices(AudioEngine.VoiceClass.Engine),
            audioCritical = _audio?.CountVoices(AudioEngine.VoiceClass.Critical),
            engineLoops = _trainAudio?.ActiveEngineLoops,
            rollingLoops = _trainAudio?.ActiveRollingLoops,
            workingMb = Environment.WorkingSet / 1048576.0, gen2 = GC.CollectionCount(2),
            draws = _renderer?.DrawCalls, triangles = _renderer is {VisibilityCountsExact:true} ? _renderer.TrianglesDrawn : (int?)null,
            vmReplies = _gslHost?.Replies, stalls = _gslHost?.Stalls, state = _shellState.ToString() };
        // Same real one-second producer, not a second timer or frame loop.
        // Android's existing Console -> DOTNET logcat route is app-specific.
        if(OperatingSystem.IsAndroid() || Environment.GetEnvironmentVariable("TRAINZLAB_PERF_LOGCAT")=="1")
            PerformanceLog136.Emit(sample);
        _performanceRecent.Enqueue(sample);
        _performanceSummary=$"Timing: {sample.fps:F1} FPS; update CPU {sample.updateMs:F2} ms; draw CPU {sample.drawMs:F2} ms; UI CPU {sample.uiMs:F2} ms; swap wait {sample.swapMs:F2} ms; managed {sample.managedMb:F0} MB";
        while(_performanceRecent.Count>120)_performanceRecent.Dequeue();
        string? directory = OptionalDiagnosticPath83("TRAINZLAB_PERF_DIR");
        if (directory is not null)
        {
            try
            {
                Directory.CreateDirectory(directory);
                File.AppendAllText(Path.Combine(directory, "performance.jsonl"), JsonSerializer.Serialize(sample) + "\n");
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            { DebugLog.Add(DebugSeverity.Warning,"performance",$"Cannot write timing sample: {ex.Message}"); }
        }
        _performanceNext = now + 1;
        _performanceFrames = 0;
        _performanceUpdateMs = _performanceDrawMs = _performanceUiMs = 0;
        _performanceSwapMs=_performanceCabMs=0;
        _performanceSimMs=_performancePoseMs=_performanceVmMs=_performanceAnimationMs=0;
        _performanceVmFeedMs=_performanceVmPollMs=_performanceVmConsumeMs=0;
        _performanceBeforeFrame83Ms=0;_performanceNativeStages83=default;
        _performanceReadback83Ms=_performanceContacts83Ms=_performancePartFlush83Ms=0;
        _performanceReadbackStages83=default;
        if(sample.fps<25 && _shellState==ShellStateKind.Driver && now>30 && now>=_performanceDumpNext)
        {
            _performanceDumpNext=now+60;
            string traceDirectory=Path.Combine(_options.LogDir??Path.Combine(Program.ResolveJaLabDir(_options.AssetsDir),"out","debug"),"performance");
            try
            {
                Directory.CreateDirectory(traceDirectory);
                File.WriteAllText(Path.Combine(traceDirectory,$"drop-{Environment.ProcessId}-{now:F0}.json"),
                    JsonSerializer.Serialize(new {map=_scene?.Assets.MapId,train=CurrentConsist,camera=_camera?.Position.ToString(),samples=_performanceRecent},new JsonSerializerOptions {WriteIndented=true}));
                DebugLog.Add(DebugSeverity.Warning,"performance",$"{sample.fps:F1} FPS after {now:F1}s; rolling timing trace saved in {traceDirectory}");
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            { DebugLog.Add(DebugSeverity.Warning,"performance",$"{sample.fps:F1} FPS; cannot save timing trace: {ex.Message}"); }
        }
        if (double.TryParse(Environment.GetEnvironmentVariable("TRAINZLAB_PERF_SECONDS"), out double stop) && now >= stop)
            Close();
    }
}
