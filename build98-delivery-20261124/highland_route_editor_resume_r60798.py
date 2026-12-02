"""Save and reopen the exact Highland route scope through the normal Routes menu."""

edit("SurveyorAuthoring93.cs",
    '''    TrainzLab.Assets.SurveyorHighlandEndpointMove98[]? HighlandEndpoints98=null);''',
    '''    TrainzLab.Assets.SurveyorHighlandEndpointMove98[]? HighlandEndpoints98=null,
    [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    bool? HighlandEditorSessionScope98=null);''')
edit("SurveyorAuthoring93.cs",
    '''        if(value.RouteProperties is null||value.SessionProperties is null||value.Rules is null||value.Markers is null)throw new InvalidDataException("Missing authoring banks.");''',
    '''        if(value.RouteProperties is null||value.SessionProperties is null||value.Rules is null||value.Markers is null)throw new InvalidDataException("Missing authoring banks.");
        if (value.HighlandEditorSessionScope98 is not null &&
            (value.RouteId != HighlandProfile4Placement98.RouteKuid || value.SessionId != HighlandProfile4Placement98.ProfileKuid ||
             value.SourceSha256 != HighlandProfile4Placement98.ProfileSha))
            throw new InvalidDataException("The Highland editor scope belongs to its exact authored route and profile.");''')
edit("SurveyorEditorSession.Authoring93.cs",
    '''        else if(saved?.RuleGraph is not null)throw new InvalidDataException("Saved structural edits need their original admitted compiled metadata; preserve the saved envelope.");
        _sourceAuthoringFingerprint93=SurveyorAuthoring93.Hash''',
    '''        else if(saved?.RuleGraph is not null)throw new InvalidDataException("Saved structural edits need their original admitted compiled metadata; preserve the saved envelope.");
        if (highlandProfile && admittedGraph is null)
        {
            original = original with { HighlandEditorSessionScope98 = _allowSession };
            if (saved is not null)
            {
                if (saved.HighlandEditorSessionScope98 is bool savedScope && savedScope != _allowSession)
                    throw new InvalidDataException("The Highland save belongs to another editor scope.");
                saved = saved with { HighlandEditorSessionScope98 = _allowSession };
            }
        }
        _sourceAuthoringFingerprint93=SurveyorAuthoring93.Hash''')

edit("HighlandEditorCheckpoint98.cs",
    '''    private const string Marker = "highland-steaming-chips-editor98";''',
    '''    private const string SessionMarker = "highland-steaming-chips-editor98";
    private const string RouteMarker = "highland-valley-industries-route-editor98";''')
edit("HighlandEditorCheckpoint98.cs",
    '''    internal static bool Matches(SurveyorAuthoringDocument93? document) =>
        document is { RouteId: HighlandProfile4Placement98.RouteKuid, SessionId: HighlandProfile4Placement98.ProfileKuid,
            SourceSha256: HighlandProfile4Placement98.ProfileSha, RuleGraph: null };''',
    '''    internal static bool Matches(SurveyorAuthoringDocument93? document) => Matches(document, true);

    internal static bool Matches(SurveyorAuthoringDocument93? document, bool sessionScope) =>
        document is { RouteId: HighlandProfile4Placement98.RouteKuid, SessionId: HighlandProfile4Placement98.ProfileKuid,
            SourceSha256: HighlandProfile4Placement98.ProfileSha, RuleGraph: null } &&
        (document.HighlandEditorSessionScope98 == sessionScope || sessionScope && document.HighlandEditorSessionScope98 is null);''')
edit("HighlandEditorCheckpoint98.cs",
    '''    internal static (string Path, string ManifestSha256)? Read(string? stateDirectory)
    {
        string root = Root(stateDirectory);
        string marker = Path.Combine(root, Marker);''',
    '''    internal static (string Path, string ManifestSha256)? Read(string? stateDirectory) => ReadScoped(stateDirectory, true);

    internal static (string Path, string ManifestSha256)? ReadScoped(string? stateDirectory, bool sessionScope)
    {
        string root = Root(stateDirectory);
        string marker = Path.Combine(root, sessionScope ? SessionMarker : RouteMarker);''')
edit("HighlandEditorCheckpoint98.cs",
    '''    internal static void Write(string? stateDirectory, string folder, string manifest, bool retry)
    {''',
    '''    internal static void Write(string? stateDirectory, string folder, string manifest, bool retry) =>
        WriteScoped(stateDirectory, folder, manifest, retry, true);

    internal static void WriteScoped(string? stateDirectory, string folder, string manifest, bool retry, bool sessionScope)
    {''')
edit("HighlandEditorCheckpoint98.cs",
    '''        string marker = Path.Combine(root, Marker);
        string temporary = marker + "." + Guid.NewGuid().ToString("N");''',
    '''        string marker = Path.Combine(root, sessionScope ? SessionMarker : RouteMarker);
        string temporary = marker + "." + Guid.NewGuid().ToString("N");''')
edit("HighlandEditorCheckpoint98.cs",
    '''        if (Read(stateDirectory) is { } previous &&
            !Matches(SurveyorAuthoringStore93.OpenPinned98(previous.Path, previous.ManifestSha256)))
            throw new InvalidDataException("The previous Highland editor checkpoint identifies a different document.");
        if (retry && !Matches(SurveyorAuthoringStore93.OpenPinned98(folder, manifest)))''',
    '''        if (ReadScoped(stateDirectory, sessionScope) is { } previous &&
            !Matches(SurveyorAuthoringStore93.OpenPinned98(previous.Path, previous.ManifestSha256), sessionScope))
            throw new InvalidDataException("The previous Highland editor checkpoint identifies a different document.");
        if ((retry || !sessionScope) && !Matches(SurveyorAuthoringStore93.OpenPinned98(folder, manifest), sessionScope))''')

edit("TrainzLabWindow.SurveyorEditor90.cs",
    '''            bool highlandEdit = editSession && !routes && HighlandEditorCheckpoint98.Matches(session);
            if (highlandEdit && HighlandEditorCheckpoint98.Read(_options.StateDir) is { } highland)
            {
                ReopenSurveyorBundleWithCheckpoint98(highland.Path, true, highland.ManifestSha256, highlandCheckpoint: true);''',
    '''            bool highlandEdit = (routes || editSession) && HighlandEditorCheckpoint98.Matches(session);
            if (highlandEdit && HighlandEditorCheckpoint98.ReadScoped(_options.StateDir, !routes) is { } highland)
            {
                ReopenSurveyorBundleWithCheckpoint98(highland.Path, !routes, highland.ManifestSha256, highlandCheckpoint: true);''')
edit("TrainzLabWindow.SurveyorEditor90.cs",
    '''        _surveyorCurrentContent90 is { SessionScope: true, HighlandCheckpoint98: true } &&''',
    '''        _surveyorCurrentContent90 is { HighlandCheckpoint98: true } &&''')
edit("TrainzLabWindow.SurveyorEditor90.cs",
    '''    private sealed record PendingHighlandCheckpoint98(string Envelope, string Manifest, long Generation);''',
    '''    private sealed record PendingHighlandCheckpoint98(string Envelope, string Manifest, long Generation, bool SessionScope);''')
edit("TrainzLabWindow.SurveyorEditor90.cs",
    '''        HighlandEditorCheckpoint98.Write(_options.StateDir, pending.Envelope, pending.Manifest, retry);
        _surveyorEditor90!.SetHighlandCheckpointPublicationPending98(false);''',
    '''        HighlandEditorCheckpoint98.WriteScoped(_options.StateDir, pending.Envelope, pending.Manifest, retry, pending.SessionScope);
        _surveyorEditor90!.SetHighlandCheckpointPublicationPending98(false);''')
edit("TrainzLabWindow.SurveyorEditor90.cs",
    '''        _shellMessage = "Steaming Chips editor session saved.";''',
    '''        _shellMessage = pending.SessionScope ? "Steaming Chips editor session saved." : "Highland Valley Industries route saved.";''')
edit("TrainzLabWindow.SurveyorEditor90.cs",
    '''            bool highland = IsHighlandEditorCheckpoint98();
            if (highland && _pendingHighlandCheckpoint98 is { } pending && desktop.CanReuseManualSave98(pending.Generation))''',
    '''            bool highland = IsHighlandEditorCheckpoint98();
            bool sessionScope = _surveyorCurrentContent90?.SessionScope == true;
            if (highland && _pendingHighlandCheckpoint98 is { } pending && pending.SessionScope == sessionScope &&
                desktop.CanReuseManualSave98(pending.Generation))''')
edit("TrainzLabWindow.SurveyorEditor90.cs",
    '''                var checkpoint = new PendingHighlandCheckpoint98(receipt.Destination, receipt.EnvelopeManifestSha25698!,
                    _surveyorEditor90!.ManualSaveGeneration93);''',
    '''                var checkpoint = new PendingHighlandCheckpoint98(receipt.Destination, receipt.EnvelopeManifestSha25698!,
                    _surveyorEditor90!.ManualSaveGeneration93, sessionScope);''')

edit("TrainzLabWindow.SurveyorSavedContext22.cs",
    '''            if (expectedManifest is null || sessionScope != true || recovery93 is not null ||
                !HighlandEditorCheckpoint98.Matches(authoring93))''',
    '''            if (expectedManifest is null || sessionScope is not bool highlandScope || recovery93 is not null ||
                !HighlandEditorCheckpoint98.Matches(authoring93, highlandScope))''')
edit("TrainzLabWindow.Surveyor96.cs",
    '''                    _shellMessage = "Steaming Chips editor session saved. " + HighlandEditorCheckpoint98.DriverUnavailable;''',
    '''                    _shellMessage += " " + HighlandEditorCheckpoint98.DriverUnavailable;''')
