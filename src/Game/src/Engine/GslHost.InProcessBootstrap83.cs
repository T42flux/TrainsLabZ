namespace TrainzLab.Engine;

public sealed partial class GslHost
{
    private InProcessRouteRegistry83? inProcessRegistry83;
    public bool IsInProcess83 => inProcessRegistry83 is not null;
    internal InProcessRouteRegistry83? InProcessRegistry83 => inProcessRegistry83;

    /// <summary>Construct the host's real route registration tables directly from the
    /// same pinned authored data. No interpreter process, stdio transport, captured
    /// world or script opcode execution is involved. Runtime adapters bind afterwards.</summary>
    public static GslHost StartInProcess83(string mapDir, string bridgeDir,
        float frameRate, string logPath, string? achievementStore83 = null,
        SourceDriverUiContext83? driverUi83 = null)
    {
        mapDir = Path.GetFullPath(mapDir); bridgeDir = Path.GetFullPath(bridgeDir);
        var legacyRouteScope90=LegacyUpgradeBootstrap83.Current;
        if(legacyRouteScope90 is not null&&legacyRouteScope90.SignalScopeArchive88 is null)
            throw new InvalidDataException("Historical route bootstrap has no original registration authority.");
        var registry=legacyRouteScope90?.SignalScopeArchive88 is{}routeArchive90
            ?InProcessRouteRegistry83.LoadHistoricalRouteScope90(mapDir,routeArchive90.OriginalSnapshotJson,routeArchive90.RegistrationJson)
            :InProcessRouteRegistry83.Load(mapDir);
        var names = NativeMapNameSource.Load(mapDir);
        var host = new GslHost
        {
            FrameRate = frameRate,
            achievementStorePath83 = achievementStore83 is null ? null : Path.GetFullPath(achievementStore83),
            HostSerial83 = Interlocked.Increment(ref startedHosts83),
            inProcessRegistry83 = registry,
            _logPath = logPath,
            _driverLifecycleCatalog = Path.GetFullPath(Path.Combine(mapDir, "..", "..", "catalog", "quickdrive_driver_assets.json")),
            _defaultSignalBindings83 = NativeDefaultSignalBindings83.Load(mapDir),
        };
        host.BindCompiledSignalSourceDirs83(bridgeDir, mapDir);
        if (driverUi83 is { } ui)
        {
            host.SetDriverTickerSelection83(null, ui.Width, ui.Height, ui.Metric, ui.InterfaceVisible);
            if (ui.Window is { } window) host.SetDriverWindowContext83(window.Visible, window.Height);
            if (ui.MiscTools is { } misc) host.SetMiscTools83UiContext(misc);
        }
        var legacySource88=LegacyUpgradeBootstrap83.Current;
        if(legacySource88 is not null&&legacySource88.SignalScopeArchive88 is null)
            throw new InvalidDataException("Historical bootstrap has no authoritative signal registration archive.");
        string? SourceName88(string key)=>names.TryActor(key,out var record)?record.AuthoredName:null;
        host.ParseInit(legacySource88?.SignalScopeArchive88 is{}archive88
            ?registry.ToLegacyInitJson88(archive88,host._defaultSignalBindings83!,SourceName88)
            :PreparedGeometry97f11.DriverSourceInit97f11(mapDir) ?? registry.ToInitJson(SourceName88));
        host.EnsureDirectAchievements83();
        host.InProcessDriverCommandEffect83=host.ApplyInProcessDriverDomain83;
        host._available = true;
        host._lastReplySeconds = Now();
        host.Status = $"C# ready ({host.Signals.Count} signals, {host.RouteObjects.Count} route objects)";
        CompiledGameplayBackend83.VerifyNormalHost119(host.IsInProcess83);
        host.Log(logPath, $"compiled-gameplay: host #{host.HostSerial83} initialized map={registry.MapId} signals={host.Signals.Count} objects={host.RouteObjects.Count}; interpreter processes={CompiledGameplayBackend83.InterpreterProcessesStarted119}; backend={CompiledGameplayBackend83.Selection119}");
        return host;
    }
}
