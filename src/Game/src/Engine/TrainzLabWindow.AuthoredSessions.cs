namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private bool _collectColdSourceWorld922;
    private void ReclaimColdSourceWorld922()
    {
        if (!_collectColdSourceWorld922 || _shellLoad is not null) return;
#if !TRAINZLAB_ANDROID
        // Fresh Rosworth Free Drive admits its stock after DriverSetup's
        // posted timer. Let that short second phase share the cold collection
        // when the process has the same headroom required for upload staging.
        if (_scene?.Assets is { MapId: NativeRouteContent111.Rosworth, RouteQuickDrive115: not null } assets &&
            PreparedGeometry97f11.IsImmutableDriver(assets) &&
            Environment.GetEnvironmentVariable("TRAINZLAB_ROSWORTH_COLD_GC97F11") != "0")
        {
            var memory = GC.GetGCMemoryInfo();
            const long headroom = 256L * 1024 * 1024;
            if (memory.HighMemoryLoadThresholdBytes > 0 && memory.MemoryLoadBytes + headroom < memory.HighMemoryLoadThresholdBytes)
            {
                if (_seedRosworthPending922 || _renderer?.IsColdSceneryAdmission97f11 == true) return;
                _collectColdSourceWorld922 = false;
                using var background = new LoadTiming("world cold reclamation request");
                GC.Collect(GC.MaxGeneration, GCCollectionMode.Optimized, blocking: false, compacting: false);
                return;
            }
        }
#endif
        _collectColdSourceWorld922 = false;
        using var timing = new LoadTiming("world cold compaction");
        GpuUploadQueue.CollectCompletedBuildPhase();
    }
    private void RegisterSelectedAuthoredProfile()
    {
        _northbayStarterWorld98 = null;
        _highlandStarterWorld98 = null;
        if(_scene?.Assets.RouteQuickDrive115 is not null)
        {
            if(_sim is null||_gslHost is not{Available:true,IsInProcess83:true} routeHost)
                throw new InvalidOperationException("Route QuickDrive requires its actual direct service host.");
            BindCompiledPresentation83(routeHost);
            routeHost.RegisterRouteQuickDrive115(_scene.Assets,_sim,_clock,_browserPendingRestore is not null);
            if (_browserPendingRestore is null && _scene.Assets.RoutePlaytest98 is null)
            {
                if (_scene.Assets.MapId == NorthbayFreeDrive98.MapId && _sim.Trains.Count == 0)
                    _northbayStarterWorld98 = _sim;
                if (HighlandC41FreeDrive98.HasBootstrap(_scene.Assets))
                    _highlandStarterWorld98 = _sim;
            }
            if(_browserPendingRestore is null&&_shellLoad?.Session?.Id==RosworthFreeDrive922.SessionId)_seedRosworthPending922=true;
            if(_scene.Assets.MapId==NativeRouteContent111.Rosworth)_collectColdSourceWorld922=true;
            return;
        }
        if(_scene?.Assets.AuthoredSession is not {} selected||_sim is null||_gslHost is not {Available:true} host)return;
        var native=_nativeSession??throw new InvalidOperationException("Selected profile needs its actual native route before rule registration.");
        var objects=NativeProfileObjects.Feed(_scene.Assets,_sim.Network,native.Route);
        if(host.IsInProcess83)
        {
            BindCompiledPresentation83(host);
            var registered=host.RegisterCompiledSessionProfile83(selected,_sim,_clock,new(2,3,[12]),objects);
            if(!registered.Bound)throw new InvalidDataException("Direct authored profile registration failed.");
            if(_browserPendingRestore is null)host.StartCompiledSessionProfile83();
            return;
        }
        var result=host.RegisterSessionProfile(selected.Id,new SimGslState{Sim=_sim},_clock,new(2,3,[12]),objects:objects);
        DebugLog.Add(result.Success?DebugSeverity.Info:DebugSeverity.Warning,"authored-session",
            $"{selected.Kuid}: {result.Initialized}/{result.RuleCount} rules, {result.RegisteredObjects}/{result.ObjectCount} objects initialized, active={result.Active}, ready={result.ReadyToActivate}; "+
            (result.Error??string.Join(",",result.BlockingHosts)));
        if(!result.Bound||result.Kuid!=selected.Kuid||result.SourceSha256!=selected.SourceSha256)
            throw new InvalidDataException("Selected authored profile failed its original identity registration: "+result.Error);
        // The installed ordinary sessions all run their original fresh-world
        // root lifecycle. Tutorials remain deferred. A browser restore resumes
        // its checkpoint instead of rerunning source root constructors.
        bool admitted=selected.Id is "447264-100006" or "447264-100021"
            or "447264-100004" or "447264-100011" or "447264-100002"
            or "447264-100007" or "447264-100028" or "61119-100001";
        if(_browserPendingRestore is null&&admitted)
        {
            var started=host.StartRegisteredSession();
            if(!started.Success||!started.LifecycleStarted)
                throw new InvalidDataException("Original authored session startup refused: "+started.Error);
            DebugLog.Add(DebugSeverity.Info,"authored-session","Original authored session root lifecycle started: "+selected.Kuid);
        }
        // M5 stage-2: the compiled session owner activates the same selection when
        // TRAINZLAB_COMPILED_SESSIONS is ON (seam is a no-op when OFF). Independent of the
        // legacy admitted whitelist so the G2/G3 matrix can prove all 11 sessions.
        host.ActivateCompiledSession(selected.Id);
    }
}
