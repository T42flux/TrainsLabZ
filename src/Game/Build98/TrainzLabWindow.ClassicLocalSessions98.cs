#if TRAINZLAB_SURVEYOR_90S1
using TrainzLab.Engine.Surveyor.EditorIntegration;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private sealed record LocalSessionPublication98(string Envelope, RouteOnlyPlaytestSave98 Save, long Generation);
    private LocalSessionPublication98? _localSessionPublication98;

    private ClassicRouteEditorSource98? ClassicSessionSourceForBrowser98(string map)
    {
        try { return TryClassicRouteEditor98(map); }
        catch (Exception error) when (SurveyorInputFailure90(error)) { return null; }
    }

    private bool BeginClassicLocalSession98(string map)
    {
        if (TryClassicRouteEditor98(map) is not { } source) return false;
        _surveyorCreateSession93 = false;
        BeginSurveyorSourceWithIntent98(false, source.Create(), editSession: false,
            localSessionId98: Guid.NewGuid().ToString("N"));
        return true;
    }

    private bool CommitClassicRouteSessionDraft98(ClassicRouteEditorSource98 source, SurveyorAuthoringDocument93 draft)
    {
        string? envelope = SaveSurveyorCopy98();
        if (envelope is null) return false;
        if (NorthbayRouteEditorResume98.Read(_options.StateDir, map: source.Map) is not { } checkpoint ||
            checkpoint.Path != envelope)
            throw new InvalidDataException("The route checkpoint changed before creating its local session.");
        var resolved = ResolveSurveyorSavedContextWithCheckpoint98(envelope, true, checkpoint.ManifestSha256,
            highlandCheckpoint: false, expectedClassicMap: source.Map, newClassicSession98: draft);
        EnterResolvedSurveyorCheckpoint98(resolved);
        return true;
    }

    private ClassicRouteEditorSource98 RequireClassicLocalSessionSource98(ShellSession row)
    {
        var source = TryClassicRouteEditor98(row.RouteId) ??
            throw new InvalidDataException("The source map for this local session is unavailable.");
        if (source.EvidenceSha != row.SourceIdentity)
            throw new InvalidDataException("The source map for this local session changed.");
        return source;
    }

    private void EditClassicLocalSession98(ShellSession row)
    {
        try
        {
            var source = RequireClassicLocalSessionSource98(row);
            var session = ClassicLocalSession98.Read(_options.StateDir, source, ClassicLocalSession98.Id(row));
            string envelope = NorthbayRouteEditorResume98.Resolve(_options.StateDir, session.Save);
            ReopenSurveyorBundleWithCheckpoint98(envelope, true, session.Save.ManifestSha256, false,
                source.Map, session.Save.LocalSessionId98);
        }
        catch (Exception error) when (SurveyorInputFailure90(error))
        { _shellMessage = "Editor entry refused: " + error.Message; }
    }

    private bool TryLaunchClassicLocalSession98(ShellSession row)
    {
        if (!ClassicLocalSession98.IsLocal(row)) return false;
        try
        {
            var classic = RequireClassicLocalSessionSource98(row);
            var session = ClassicLocalSession98.Read(_options.StateDir, classic, ClassicLocalSession98.Id(row));
            var source = classic.Create();
            var prepare = PrepareRouteOnlyLaunch98(source, session.Save);
            BeginShellLoadWithReview98(source, null, null, null, prepare);
        }
        catch (Exception error) when (SurveyorInputFailure90(error))
        { _shellMessage = "Local session could not be loaded: " + error.Message; }
        return true;
    }

    private bool RetireClassicLocalSession98(ShellSession row)
    {
        try
        {
            var classic = RequireClassicLocalSessionSource98(row);
            ClassicLocalSession98.Retire(_options.StateDir, classic, ClassicLocalSession98.Id(row));
            PublishRefreshedSessionRows98(_shellSessions.Where(session => session.Id != row.Id).ToList());
            if (_shellRoute is { } route) route.SessionCount = _shellSessions.Count;
            RefreshUserSessionRows93(row.RouteId);
            _shellMessage = "Local session deleted.";
            return true;
        }
        catch (Exception error) when (SurveyorInputFailure90(error))
        { _shellMessage = "Session not deleted: " + error.Message; return false; }
    }

    private string PublishClassicLocalSession98(ClassicRouteEditorSource98 source, LocalSessionPublication98 pending)
    {
        var document = SurveyorAuthoringStore93.OpenPinned98(pending.Envelope, pending.Save.ManifestSha256);
        ClassicLocalSession98.Publish(_options.StateDir, source, pending.Envelope, pending.Save, document);
        _surveyorEditor90!.SetCheckpointPublicationPending98(false);
        _localSessionPublication98 = pending;
        _svLatestManualSave98 = null;
        _shellMessage = "Local session saved.";
        return pending.Envelope;
    }

    private void ApplyClassicLocalSessionEnvironment98()
    {
        if (_browserPendingRestore is not null || _sim is null ||
            _scene?.Assets.ClassicLocalAuthoring98 is not { SessionEnvironment: not null } authoring) return;
        UserSessionSourceCoordinator93.ApplyEnvironment(authoring, _environment, _sim.WorldSettings,
            ClassicLocalSession98.Kind + ":" + authoring.ClassicLocalSessionId98);
        SetEnvironmentTimeOfDay(_environment.TimeOfDayHours, _environment.Source);
    }
}
#endif
