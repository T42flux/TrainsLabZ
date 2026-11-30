namespace TrainzLab.Engine;

public sealed partial class GslHost
{
    private UserSessionLaunchContext93? userSessionLaunch93;
    private TrainSim? userSessionWorld93;
    private object? userSessionNativeWorld93;
    private bool userSessionRetired93;
    private bool userSessionNativeComplete93;
    public bool UserSessionAwaitingNative93=>userSessionLaunch93 is not null&&!userSessionNativeComplete93;
    public string? UserAchievementNamespace93=>userSessionLaunch93?.ProgressScope93?.Namespace;

    /// <summary>Phase3: recover REAL source signals/route registry using the original
    /// bootstrap with the isolated ledger from its first eager owner construction.
    /// Reserve TrainSim identity only; NativeWorld need not exist yet.</summary>
    public static GslHost BeginUserSessionInProcess93(string mapDir,string bridgeDir,float frameRate,
        string logPath,UserSessionLaunchContext93 context,TrainSim world,SourceDriverUiContext83? driverUi83=null)
    {
        ArgumentNullException.ThrowIfNull(context);ArgumentNullException.ThrowIfNull(world);
        context.RequireFreshLease93();context.VerifyCurrentInputs();
        var progress=context.ProgressScope93??throw new InvalidOperationException("User launch requires registry-owned progress isolation.");
        context.RequireProgressIsolation93(progress.StockLedgerPath);
        var currentRegistration53=context.CreateRegistrationInput53(world);
        var host=currentRegistration53 is null
            ?StartInProcess83(mapDir,bridgeDir,frameRate,logPath,progress.LedgerPath,driverUi83)
            :StartInProcess83(mapDir,bridgeDir,frameRate,logPath,progress.LedgerPath,driverUi83,currentRegistration53);
        try
        {
            host.ReserveUserSessionLaunchCore93(context,world,true);
            return host;
        }
        catch { host.Dispose();throw; }
    }

    /// <summary>Convenience for an ALREADY composed world, not startup phase3.</summary>
    public static GslHost StartUserSessionInProcess93(string mapDir,string bridgeDir,float frameRate,
        string logPath,UserSessionLaunchContext93 context,TrainSim world,SourceDriverUiContext83? driverUi83=null)
    {
        if(world.NativeWorld is null)throw new InvalidOperationException("Use BeginUserSessionInProcess93 before native composition.");
        var host=BeginUserSessionInProcess93(mapDir,bridgeDir,frameRate,logPath,context,world,driverUi83);
        try { host.BindNativeWorld(world);host.CompleteUserSessionNative93(world);return host; }
        catch { host.Dispose();throw; }
    }

    /// <summary>After native BASE population and BindNativeWorld, before ANY compiled
    /// session attachment/registration. A launch context cannot be hot-swapped.</summary>
    public void InstallUserSessionLaunch93(UserSessionLaunchContext93 context,TrainSim world)
    {
        if(world.NativeWorld is null||!ReferenceEquals(NativeServiceWorld,world))
            throw new InvalidOperationException("Single-stage install requires an already composed and bound world.");
        ReserveUserSessionLaunchCore93(context,world,false);
        try { if(directAchievements83 is null)EnsureDirectAchievements83();CompleteUserSessionNative93(world); }
        catch { RetireUserSessionLaunch93();throw; }
    }
    private void ReserveUserSessionLaunchCore93(UserSessionLaunchContext93 context,TrainSim world,bool scopedBootstrap)
    {
        ArgumentNullException.ThrowIfNull(context);ArgumentNullException.ThrowIfNull(world);
        if(!IsInProcess83||userSessionRetired93||userSessionLaunch93 is not null||compiledSessionsInit83||
            compiledSessions83 is not null||CurrentSession is{Bound:true}||
            NativeServiceWorld is not null&&!ReferenceEquals(NativeServiceWorld,world))
            throw new InvalidOperationException("User launch requires a fresh host reserved for this TrainSim before session initialization.");
        if(legacyAchievementUpgrade83 is not null||legacyAchievementPreparing83 is not null||
            !scopedBootstrap&&(directAchievements83 is not null||achievementContext83 is not null))
            throw new InvalidOperationException("Install user progress isolation before any original achievement owner/checkpoint is created.");
        if(scopedBootstrap)
        {
            var scope=context.ProgressScope93??throw new InvalidOperationException("Scoped bootstrap has no registry progress owner.");
            if(directAchievements83 is null||!directAchievements83.Store.Deferred||
                !string.Equals(achievementStorePath83,scope.LedgerPath,StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("User bootstrap did not create the expected deferred isolated achievement owner.");
            context.RequireProgressIsolation93(scope.StockLedgerPath);
        }
        else context.RequireProgressIsolation93(achievementStorePath83);
        string? bound=BoundCompiledSessionsCatalogue83(context.Prepared.Base.RuntimeSessionId);
        if(bound is null||!string.Equals(Path.GetFullPath(bound),context.OriginalCataloguePath,StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("User launch original catalogue is not this host's selected route catalogue.");
        context.VerifyCurrentInputs();
        context.ReserveHost93(this,world,world.NativeWorld);
        // The actual existing owner accepts a store path. Keep its authentic
        // issuer tokens/key format but scope ALL variables/grants to this user
        // ledger. Never restore the stock path on a retired host.
        achievementStorePath83=context.ProgressScope93!.LedgerPath;
        userSessionLaunch93=context;userSessionWorld93=world;userSessionNativeWorld93=null;userSessionNativeComplete93=false;
    }
    /// <summary>Phase4, immediately after real native composition + BindNativeWorld,
    /// before presentation/session/industry calls that could initialize user rules.</summary>
    public void CompleteUserSessionNative93(TrainSim world)
    {
        ArgumentNullException.ThrowIfNull(world);
        var context=userSessionLaunch93??throw new InvalidOperationException("No reserved user bootstrap to complete.");
        if(userSessionRetired93||userSessionNativeComplete93||!ReferenceEquals(world,userSessionWorld93)||
            world.NativeWorld is null||!ReferenceEquals(NativeServiceWorld,world)||compiledSessionsInit83||
            compiledSessions83 is not null||CurrentSession is{Bound:true})
            throw new InvalidOperationException("User completion requires its reserved, newly composed/bound world before rule initialization.");
        var scope=context.ProgressScope93??throw new InvalidOperationException("Reserved user bootstrap lost progress scope.");
        if(directAchievements83 is null||!directAchievements83.Store.Deferred||
            !string.Equals(achievementStorePath83,scope.LedgerPath,StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("User completion has the wrong or prematurely adopted achievement ledger.");
        context.RequireProgressIsolation93(scope.StockLedgerPath);context.VerifyCurrentInputs();
        context.CompleteNativeHost93(this,world,world.NativeWorld);
        userSessionNativeWorld93=world.NativeWorld;userSessionNativeComplete93=true;
    }
    public void ClearUserSessionLaunch93()
    {
        if(compiledSessions83 is not null)throw new InvalidOperationException("Retire compiled sessions before clearing their user source owner.");
        RetireUserSessionLaunch93();
    }
    private void RetireUserSessionLaunch93()
    {
        if(userSessionLaunch93 is null)return;
        userSessionLaunch93.RetireHost93(this);
        userSessionLaunch93=null;userSessionWorld93=null;userSessionNativeWorld93=null;userSessionNativeComplete93=false;userSessionRetired93=true;
    }
    private void ValidateUserSessionWorld93(TrainSim? requested=null)
    {
        if(userSessionRetired93)throw new InvalidOperationException("A retired user-session host cannot be reused.");
        if(UserSessionAwaitingNative93)throw new InvalidOperationException("User rule initialization is forbidden until CompleteUserSessionNative93 follows real native composition.");
        userSessionLaunch93?.ValidateHost93(this,NativeServiceWorld?.NativeWorld);
        if(userSessionLaunch93 is not null&&(!ReferenceEquals(NativeServiceWorld,userSessionWorld93)||
            requested is not null&&!ReferenceEquals(requested,userSessionWorld93)||
            !ReferenceEquals(userSessionWorld93!.NativeWorld,userSessionNativeWorld93)))
            throw new InvalidOperationException("User-session context belongs to a different or replaced native world.");
    }
}
