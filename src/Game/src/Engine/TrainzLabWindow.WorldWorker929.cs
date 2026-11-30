using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>fix8 (user request 7 Nov 2026: world step off the main thread). The cadenced world step
/// (<see cref="TrainSim.Advance"/>) runs on one dedicated worker thread while the main thread submits the 3D scene,
/// which reads only Scene data (poses published by the previous step's readback, lamps built before the kick).
/// Everything that reads or writes the live world keeps its original order on the main thread: input/controls,
/// deferred-split flush and BeforeFrame before the kick; readback, audio, portals, posted router, compiled rules/
/// AI/sessions/triggers, signal publication, smoke and GSL after the join; overlays and HUD after that. The world
/// sees the same operations in the same order, so results are identical; the 3D view shows the previous step's
/// poses (one frame), as a double-buffered publication would. TRAINZLAB_WORLD_WORKER=0 restores the inline step.</summary>
public sealed partial class TrainzLabWindow
{
    private static readonly bool WorldWorkerEnabled929 =
        Environment.GetEnvironmentVariable("TRAINZLAB_WORLD_WORKER") != "0";
    private WorldStepWorker929? _worldWorker929;
    private bool _worldWorkerFailed929;
    private (double FrameSeconds, int Steps)? _pendingWorldFrame929;
    internal double WorldWorkerWaitMs929 { get; private set; }
    internal double WorldWorkerStepMs929 { get; private set; }
    internal long WorldWorkerSteps929 { get; private set; }
    internal long WorldWorkerOverlappedFrames929 { get; private set; }
    internal long WorldWorkerFlushedFrames929 { get; private set; }

    private WorldStepWorker929? WorldWorker929()
    {
        if (!WorldWorkerEnabled929 || _worldWorkerFailed929) return null;
        try { return _worldWorker929 ??= new WorldStepWorker929(); }
        catch (Exception e) when (e is OutOfMemoryException or System.Threading.ThreadStartException or InvalidOperationException)
        {
            _worldWorkerFailed929 = true;
            DebugLog.Add(DebugSeverity.Error, "world-worker", "world step worker unavailable; inline step: " + e.Message);
            return null;
        }
    }

    /// <summary>Only the ordinary Driver frame is pipelined: exactly one world step this frame and a 3D scene that
    /// will be drawn. Scenario/test harness clocks, the full-screen Map and frames without a step stay inline.</summary>
    private bool WorldStepPipelined929(int worldSteps)
    {
        bool eligible = WorldWorkerEnabled929 && !_worldWorkerFailed929 && worldSteps == 1 && ShellActive &&
           _shellState == ShellStateKind.Driver && _sim is not null && _scene is not null && _renderer is not null &&
           _camera is not null && !DriverMapVisible && _crossingRun is null && _portalTestPath is null &&
           !_couplerFixedStepOwnsSim && _options.SmokeFrames <= 0 && _shotList.Count == 0 && _options.ShotPath is null;
        if (!eligible) return false;
        _eligibleSteps929++;
        // Self-check: every SampleInterval929-th step runs inline so its real cost on this device is known. Hybrid CPUs
        // may schedule the worker on a slow core; when waiting for the worker costs about as much as the inline step,
        // the pipeline is not used for a while (BackOffSteps929) and then tried again. World results are identical
        // either way; only where the step runs changes.
        if (_eligibleSteps929 < _inlineUntil929 || _eligibleSteps929 % SampleInterval929 == 0)
        {
            _sampleInline929 = true;
            return false;
        }
        return true;
    }

    private const int SampleInterval929 = 240, BackOffSteps929 = 1200;
    private long _eligibleSteps929, _inlineUntil929;
    private bool _sampleInline929;
    private double _waitEma929 = -1, _inlineStepEma929 = -1;
    internal string WorldWorkerMode929 => !WorldWorkerEnabled929 || _worldWorkerFailed929 ? "off" :
        _eligibleSteps929 < _inlineUntil929 ? "inline (worker slower here)" : "worker";
    internal double WorldWorkerWaitEma929 => _waitEma929;
    internal double WorldWorkerInlineStepEma929 => _inlineStepEma929;
    internal long WorldWorkerBackOffs929 { get; private set; }

    private static double Ema929(double previous, double sample) => previous < 0 ? sample : previous * .8 + sample * .2;

    /// <summary>Main-thread wait for the worker at the join of a pipelined step.</summary>
    private void RecordWorkerWait929(double waitMs) => _waitEma929 = Ema929(_waitEma929, waitMs);

    /// <summary>Duration of an inline Advance taken as a self-check sample.</summary>
    private void RecordInlineStep929(double advanceMs)
    {
        if (!_sampleInline929) return;
        _sampleInline929 = false;
        _inlineStepEma929 = Ema929(_inlineStepEma929, advanceMs);
        if (_eligibleSteps929 >= _inlineUntil929 && _waitEma929 >= 0 && _waitEma929 > _inlineStepEma929 * .9)
        {
            DebugLog.Add(DebugSeverity.Info, "world-worker", $"worker wait {_waitEma929:F2} ms vs inline step {_inlineStepEma929:F2} ms: inline for {BackOffSteps929} steps");
            _inlineUntil929 = _eligibleSteps929 + BackOffSteps929;
            _waitEma929 = -1;
            WorldWorkerBackOffs929++;
        }
    }

    /// <summary>A scheduled step whose frame did not reach the scene draw runs inline now (same order as before).</summary>
    private void FlushPendingWorldStep929()
    {
        if (_pendingWorldFrame929 is not { } pending) return;
        _pendingWorldFrame929 = null;
        WorldWorkerFlushedFrames929++;
        RunWorldFrame929(pending.FrameSeconds, pending.Steps, null);
    }

    /// <summary>The scheduled world step with the scene draw overlapped; false when nothing was scheduled.</summary>
    private bool RunPendingWorldStepOverlapped929(Action drawScene)
    {
        if (_pendingWorldFrame929 is not { } pending) return false;
        _pendingWorldFrame929 = null;
        WorldWorkerOverlappedFrames929++;
        // Presentation polls that read live world state run before the kick (Renderer.Draw skips them this frame).
        _renderer?.PrepareWorldDraw929(_scene!);
        RunWorldFrame929(pending.FrameSeconds, pending.Steps, drawScene);
        return true;
    }

    /// <summary>The frame's world block, moved unchanged from OnUpdateFrame (fix8): optional fixed steps with their
    /// clock/environment/scenery/turntable inputs, then the posted-router/script/signal/smoke/GSL/audio consumers.
    /// <paramref name="overlapped"/> (the scene draw) runs during the single step's Advance, or inline otherwise.</summary>
    private void RunWorldFrame929(double frameSeconds, int worldSteps, Action? overlapped)
    {
        Scene? partBatch83=worldSteps>1?_scene:null;
        NativeNormalSession? outerSignalOwner83=
            !_couplerFixedStepOwnsSim && _nativeSession is {Suspended:false} candidateSignalOwner83 &&
            ReferenceEquals(candidateSignalOwner83.World,_sim) && _sim?.NativeWorld is not null
                ?candidateSignalOwner83:null;
        NativeWorldPublicationBatch? outerSignals83=outerSignalOwner83?.World.PublicationBatch;
        // Original43c014 runs MOSignal publication after ALL fixed-world steps
        // and the GSContext pump. Its normal outer dt has its own0.2f bound;
        // the physical SimulationCadence0.1 bound/60Hz is unchanged.
        outerSignals83?.BeginOuterSignalPublication83((float)frameSeconds,false);
        try
        {
        partBatch83?.BeginNativePartBatch83();
        try
        {
        // fix5: the cadence returns at most one step; its length is LastStepSeconds.
        double stepSeconds5 = _simulationCadence.LastStepSeconds;
        float step5 = (float)stepSeconds5;
        for (int i = 0; i < worldSteps; i++)
        {
            _clock += stepSeconds5;
            if (ShellActive)
            {
                _shellSimClock += stepSeconds5;
                _shellRuleTimer += stepSeconds5;
            }
            _environment.Advance(stepSeconds5);
            if(_sim is{} timedWorld)_environment.PublishGameTime(timedWorld.WorldSettings);
            if(_sim is {} weatherWorld&&_nativeSession is {Suspended:false} weatherSession)
                weatherWorld.WorldSettings.AdvanceWeather(step5,weatherSession.SoundScriptRange);
            // fix2: scenery animation is a pure function of the clock and only drawing/picking read it,
            // so pose it once per frame (last step, still before the turntable pose) instead of every step.
            if (i == worldSteps - 1) _scene?.UpdateSceneryAnimation(_clock);
            UpdateTurntableRuntime(step5);
            // fix3: the readback's visual actor sink and the track-audio consumer run on the frame's last step.
            _cadenceFinalStep = i == worldSteps - 1;
            AdvanceCadencedWorld929(step5,overlapped);overlapped=null;
        }
        }
        finally
        {
            _cadenceFinalStep = true;
            if(partBatch83 is not null)
            {
                long stamp83=System.Diagnostics.Stopwatch.GetTimestamp();
                partBatch83.EndNativePartBatch83();
                double elapsed83=System.Diagnostics.Stopwatch.GetElapsedTime(stamp83).TotalMilliseconds;
                _performancePartFlush83Ms+=elapsed83;_performancePoseMs+=elapsed83;
            }
        }

        ProcessWorldDriverMessages();
        // Original43c36c pumps GSContext after the entire fixed-world loop,
        // never once per manager/substep. Use the actual outer elapsed input.
        if(_nativeSession is {Suspended:false}&&_sim is {} postedWorld)
        {
            postedWorld.AdvanceSourcePostedRouter((float)frameSeconds);
            // M2.2: the compiled rule/wait owner observes this tick's deliveries on the
            // authoritative clock before ProcessGsl acks them (default OFF: no-op).
            _gslHost?.TickCompiledRules();
            // M4 stage-2: the compiled AI owner shares the same authoritative clock and the
            // same posted-router pump block; default OFF allocates nothing (null runtime).
            _gslHost?.TickCompiledAi(_gslHost.LastAuthoritativeSubmittedClock);
            // M5 stage-2: the compiled session owner observes the same tick's deliveries and
            // clock (default OFF: no-op). Merged AFTER the M4 tick hook above, as required.
            _gslHost?.TickCompiledSessions();
            // M7 stage-2: the compiled trigger owner shares this posted-router pump and the
            // single authoritative clock, AFTER the M4/M5 hooks. Default OFF allocates
            // nothing (the static gate + the lazily constructed binder below).
            if (CompiledTriggerRuntime83.Requested || _gslHost is { IsInProcess83: true })
                _gslHost?.TickCompiledTriggers(_compiledTriggerHost83 ??=
                    new CompiledTriggerWindowHost83(this));
        }
        if(outerSignals83 is not null && ReferenceEquals(_nativeSession,outerSignalOwner83) &&
                outerSignalOwner83 is {Suspended:false})
        {
            long outerSignalStamp83=System.Diagnostics.Stopwatch.GetTimestamp();
            try{outerSignals83.CompleteOuterSignalPublication83();}
            catch(Exception e) when(ReferenceEquals(_nativeSession,outerSignalOwner83) &&
                e is NotSupportedException or InvalidOperationException or InvalidDataException)
            {
                // Preserve the original AdvanceCadencedWorld named-refusal
                // policy, tied to the same session that owns this callback.
                outerSignalOwner83.Suspend(e);
                _driverNotice="Native world suspended: "+e.Message;
            }
            finally
            {
                double outerSignalMs83=System.Diagnostics.Stopwatch.GetElapsedTime(outerSignalStamp83).TotalMilliseconds;
                _performanceSimMs+=outerSignalMs83;
                if(_sim?.NativeWorld is {MeasureFrameTimings83:true})
                    _performanceNativeStages83.Add(new NativeFrameTimings83
                    {
                        Publish=outerSignalMs83,PublicationOwners=outerSignalMs83,
                        SignalOwners=outerSignals83.LastSignalMs83,
                    });
            }
        }
        }
        finally{outerSignals83?.CancelOuterSignalPublication83();}
        UpdateEngineSmoke();
        UpdateNativeSparks();
        // report 33/50: feed the VM snapshot, then drain replies. Both are
        // non-blocking; a slow sidecar only delays aspect/lever updates.
        if (_gslHost is not null)
        {
            long contextAllocationStart83=PacingAllocated83();
            long vmStamp=System.Diagnostics.Stopwatch.GetTimestamp();
            _gslState.Sim = _sim;
            PrepareSourceDriverTicker83();PrepareSourceMiscTools83();
            _gslHost.Frame(_clock, _gslState);
            _performanceVmFeedMs+=System.Diagnostics.Stopwatch.GetElapsedTime(vmStamp).TotalMilliseconds;
            long pollStamp=System.Diagnostics.Stopwatch.GetTimestamp();
            _gslHost.Poll();
            if(_sim is { } vmWorld && _gslHost.ApplyDriverCommandAssetRequests(vmWorld))_sessionDirty=true;
            _performanceVmPollMs+=System.Diagnostics.Stopwatch.GetElapsedTime(pollStamp).TotalMilliseconds;
            long consumeStamp=System.Diagnostics.Stopwatch.GetTimestamp();
            ProcessGsl();
            _performanceVmConsumeMs+=System.Diagnostics.Stopwatch.GetElapsedTime(consumeStamp).TotalMilliseconds;
            _performanceVmMs+=System.Diagnostics.Stopwatch.GetElapsedTime(vmStamp).TotalMilliseconds;
            if(_framePacingDirectory83 is not null)_pacingScriptMs83=System.Diagnostics.Stopwatch.GetElapsedTime(vmStamp).TotalMilliseconds;
            if(_framePacingDirectory83 is not null)_framePacingContextAllocated83+=PacingAllocated83()-contextAllocationStart83;
        }
        if (_crossingRun is { Stage: not "finished" })
        {
            try
            {
                CrossingTick(frameSeconds);
            }
            catch (Exception e)
            {
                Console.Error.WriteLine("crossing-tick: " + e);
                _crossingRun?.Errors.Add("tick exception: " + e.Message);
                if (_crossingRun is { } failedRun)
                {
                    FinishCrossingRun(failedRun);
                    failedRun.Stage = "finished";
                }
            }
        }
        // Build 98: the audio tick runs after the camera update (TrainzLabWindow.FrameAudio98.cs).
        QueueFrameAudio98(frameSeconds, worldSteps);

        overlapped?.Invoke();
    }

    private sealed class WorldStepWorker929 : IDisposable
    {
        private readonly System.Threading.Thread _thread;
        private readonly System.Threading.SemaphoreSlim _start = new(0);
        private readonly System.Threading.ManualResetEventSlim _done = new(true);
        private Action? _work;
        private Exception? _error;
        private double _elapsedMs;
        private volatile bool _stop;
        public WorldStepWorker929()
        {
            // Deep native-world call chains: give the step the same generous stack on every platform.
            _thread = new System.Threading.Thread(Run, 16 * 1024 * 1024) { IsBackground = true, Name = "TrainzLab world step" };
            // Hybrid CPUs (phones and many PCs) run low-priority threads on the slow cores; the world step is on the
            // frame's critical path, so ask for the same class of core as the main thread.
            try { _thread.Priority = System.Threading.ThreadPriority.Highest; }
            catch (Exception e) when (e is System.Threading.ThreadStateException or PlatformNotSupportedException or UnauthorizedAccessException) { }
            _thread.Start();
        }
        public void Start(Action work)
        {
            if (!_done.IsSet) throw new InvalidOperationException("A world step is already running.");
            _done.Reset(); _error = null; _elapsedMs = 0; _work = work;
            _start.Release();
        }
        public Exception? Join(out double elapsedMs)
        {
            _done.Wait();
            elapsedMs = _elapsedMs;
            var error = _error; _error = null; _work = null;
            return error;
        }
        private void Run()
        {
            CoreSelection96.PreferPerformanceCores(); // build96
            ThreadPriority97f5.RaiseCurrentThreadOnAndroid(); // build97-fix5: Android ignores Thread.Priority
            DebugLog.Add(DebugSeverity.Info, "world-worker", "core selection: " + CoreSelection96.Status + "; priority: " + ThreadPriority97f5.Status);
            while (true)
            {
                _start.Wait();
                if (_stop) return;
                long stamp = System.Diagnostics.Stopwatch.GetTimestamp();
                try { _work!(); }
                catch (Exception e) { _error = e; }
                finally
                {
                    _elapsedMs = System.Diagnostics.Stopwatch.GetElapsedTime(stamp).TotalMilliseconds;
                    _done.Set();
                }
            }
        }
        public void Dispose() { _stop = true; _start.Release(); }
    }
}
