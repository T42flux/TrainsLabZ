namespace TrainzLab.Engine;

public sealed partial class GslHost
{
    private bool userSessionRestorePending93;
    public bool UserSessionRestoreAwaitingNative93=>userSessionRestorePending93&&!userSessionRetired93&&userSessionLaunch93 is not null;

    /// <summary>Explicit post-checkpoint COMMIT binding. The caller validated the
    /// optional save block before drain and supplies a fresh background-verified
    /// replacement lease. This never resets or replays any restored rule state.</summary>
    public void BeginRestoredUserWorld93(OpenedUserSession93 verified,UserSessionSaveIdentity93 saved,
        UserSessionLaunchContext93 replacement,TrainSim restored)
    {
        UserSessionSaveIdentity93.RequireMatches(saved,verified.SaveIdentity);
        var prior=userSessionLaunch93??throw new InvalidOperationException("No current user host to restore.");
        if(userSessionRetired93||userSessionRestorePending93||!userSessionNativeComplete93||
            !ReferenceEquals(NativeServiceWorld,userSessionWorld93)||ReferenceEquals(restored,userSessionWorld93)||
            CurrentSession?.Id!=verified.Prepared.RuntimeSessionId||compiledSessions83 is null||
            prior.Prepared.UserId!=verified.Prepared.UserId||prior.Prepared.CatalogueSha256!=verified.Prepared.CatalogueSha256||
            prior.Prepared.Base!=verified.Prepared.Base||replacement.Prepared.Base!=verified.Prepared.Base||replacement.ProgressScope93 is null||
            !string.Equals(replacement.OriginalRoot,prior.OriginalRoot,StringComparison.OrdinalIgnoreCase)||
            !string.Equals(replacement.OriginalCataloguePath,prior.OriginalCataloguePath,StringComparison.OrdinalIgnoreCase)||
            replacement.Prepared.CatalogueSha256!=verified.Prepared.CatalogueSha256||replacement.Prepared.SourceDataSha256!=verified.Prepared.SourceDataSha256||
            replacement.ProgressScope93?.Namespace!=prior.ProgressScope93?.Namespace||
            !string.Equals(replacement.ProgressScope93?.LedgerPath,achievementStorePath83,StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("User restore does not match the active runtime, source cohort and isolated progress owner.");
        replacement.RequireFreshLease93();replacement.ReserveHost93(this,restored,restored.NativeWorld);
        prior.RetireHost93(this);
        userSessionLaunch93=replacement;userSessionWorld93=restored;userSessionNativeWorld93=null;
        userSessionNativeComplete93=false;userSessionRestorePending93=true;BindNativeWorld(restored);
    }
    // Root invokes after restored NativeNormalSession.Start succeeds, before
    // BindCompiledPresentation83, using the SAME source signal host/runtime.
    public void CompleteRestoredUserNative93(TrainSim restored)
    {
        var context=userSessionLaunch93??throw new InvalidOperationException("No pending user restore lease.");
        if(userSessionRetired93||!userSessionRestorePending93||userSessionNativeComplete93||
            !ReferenceEquals(restored,userSessionWorld93)||!ReferenceEquals(NativeServiceWorld,restored)||restored.NativeWorld is null||
            compiledSessions83 is null||CurrentSession?.Id!=context.Prepared.RuntimeSessionId||
            !string.Equals(achievementStorePath83,context.ProgressScope93?.LedgerPath,StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Restored user native completion has a stale world/runtime/progress owner.");
        context.CompleteNativeHost93(this,restored,restored.NativeWorld);
        userSessionNativeWorld93=restored.NativeWorld;userSessionNativeComplete93=true;userSessionRestorePending93=false;
    }
}
