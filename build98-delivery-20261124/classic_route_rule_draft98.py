"""Open Classic route Rules with a detached local-session draft and preserve the live route checkpoint."""

edit("TrainzLabWindow.SurveyorSession98.cs",
'''        if (retainedRules is null && !northbayFirstSave) desktop.BindAuthoringRuleMetadata93();
        var owner = editor.Authoring93;
        long revision = owner.Revision;
        var draft = owner.OpenSessionDraft98();
        var properties = draft.Snapshot().SessionProperties;
        var profile = NewSurveyorDialog96("ProfileEdit");''',
'''        var classicRoute = _surveyorCurrentContent90 is
            { RouteOnly98: true, SessionScope: false, ClassicLocalSessionId98: null, ClassicSource98: { } classic }
            ? classic : null;
        var owner = editor.Authoring93;
        long revision = owner.Revision;
        SurveyorAuthoring93 draft;
        if (classicRoute is not null)
        {
            var local = new SurveyorAuthoring93(owner.Snapshot() with
            {
                ClassicLocalSessionId98 = Guid.NewGuid().ToString("N"),
                SessionProperties = new("New Session", "")
            }, allowRoute: false, allowSession: true);
            var assets = _scene?.Assets ?? throw new InvalidOperationException("The Classic route scene is unavailable.");
            local.BindClassicLocalRules98(assets);
            draft = local.OpenSessionDraft98();
        }
        else
        {
            if (retainedRules is null && !northbayFirstSave) desktop.BindAuthoringRuleMetadata93();
            draft = owner.OpenSessionDraft98();
        }
        var properties = draft.Snapshot().SessionProperties;
        var profile = NewSurveyorDialog96("ProfileEdit", classicRoute is null ? null : "New Local Session");''')

edit("TrainzLabWindow.SurveyorSession98.cs",
'''                draft.SetProperties(SurveyorScope93.Session,new(AuthoringText98(profile,"NAME"),AuthoringText98(profile,"DESC")));
                owner.ApplySessionDraft98(draft,revision);''',
'''                draft.SetProperties(SurveyorScope93.Session,new(AuthoringText98(profile,"NAME"),AuthoringText98(profile,"DESC")));
                if (classicRoute is null)
                {
                    owner.ApplySessionDraft98(draft,revision);
                    return;
                }
                var proposed = draft.Snapshot();
                if (proposed.Rules.Length == 0 && proposed.SessionProperties == properties) return;
                if (!ReferenceEquals(_surveyorEditor90, editor) || owner.Revision != revision)
                    throw new InvalidOperationException("The route changed while its new session dialog was open.");
                if (!CommitClassicRouteSessionDraft98(classicRoute, proposed))
                    ShowSurveyorDialog96(profile);''')

edit("TrainzLabWindow.ClassicLocalSessions98.cs",
'''    private ClassicRouteEditorSource98 RequireClassicLocalSessionSource98(ShellSession row)''',
'''    private bool CommitClassicRouteSessionDraft98(ClassicRouteEditorSource98 source, SurveyorAuthoringDocument93 draft)
    {
        string? envelope = SaveSurveyorCopy98();
        if (envelope is null) return false;
        var checkpoint = NorthbayRouteEditorResume98.Read(_options.StateDir, map: source.Map);
        if (checkpoint is null || checkpoint.Path != envelope)
            throw new InvalidDataException("The route checkpoint changed before creating its local session.");
        var resolved = ResolveSurveyorSavedContextWithCheckpoint98(envelope, true, checkpoint.ManifestSha256,
            highlandCheckpoint: false, expectedClassicMap: source.Map, newClassicSession98: draft);
        EnterResolvedSurveyorCheckpoint98(resolved);
        return true;
    }

    private ClassicRouteEditorSource98 RequireClassicLocalSessionSource98(ShellSession row)''')

edit("TrainzLabWindow.SurveyorSavedContext22.cs",
'''        string? expectedManifest, bool highlandCheckpoint, string? expectedClassicMap = null, string? expectedClassicSession = null)
    {''',
'''        string? expectedManifest, bool highlandCheckpoint, string? expectedClassicMap = null, string? expectedClassicSession = null,
        SurveyorAuthoringDocument93? newClassicSession98 = null)
    {''')

edit("TrainzLabWindow.SurveyorSavedContext22.cs",
'''        bool routeOnly98=authoring93 is not null && !File.Exists(Path.Combine(nativeDirectory93,"session","profile.dat"));
        string? localSession = authoring93?.ClassicLocalSessionId98;''',
'''        bool routeOnly98=authoring93 is not null && !File.Exists(Path.Combine(nativeDirectory93,"session","profile.dat"));
        if (newClassicSession98 is { } draft)
        {
            var classic = expectedClassicMap is null ? null : TryClassicRouteEditor98(expectedClassicMap);
            if (expectedManifest is null || sessionScope != true || highlandCheckpoint || expectedClassicSession is not null ||
                recovery93 is not null || !routeOnly98 || classic is null ||
                authoring93 is not { ClassicLocalSessionId98: null } route || !classic.Matches(route) ||
                draft.ClassicLocalSessionId98 is null || !classic.Matches(draft))
                throw new InvalidDataException("A new Classic session needs its exact saved map-only checkpoint and local draft.");
            authoring93 = route with
            {
                ClassicLocalSessionId98 = draft.ClassicLocalSessionId98,
                SessionProperties = draft.SessionProperties,
                Rules = draft.Rules,
                RuleGraph = draft.Rules.Length == 0 ? null : draft.RuleGraph,
                MessagePopupText98 = draft.Rules.Length == 0 ? null : draft.MessagePopupText98
            };
        }
        string? localSession = authoring93?.ClassicLocalSessionId98;''')

edit("TrainzLabWindow.SurveyorSavedContext22.cs",
'''            (recovery93 is not null || (sessionScope == true && expectedClassicSession is null
                ? !NorthbayFirstSaveEditor98.Matches(authoring93)
                : !routeOnly98)))''',
'''            (recovery93 is not null || (sessionScope == true && expectedClassicSession is null && newClassicSession98 is null
                ? !NorthbayFirstSaveEditor98.Matches(authoring93)
                : !routeOnly98)))''')

edit("TrainzLabWindow.SurveyorSavedContext22.cs",
'''        bool sameContext=_surveyorSceneSession90 is{}active&&active.RouteId==session.RouteId&&active.SourceIdentity==session.SourceIdentity;''',
'''        if (newClassicSession98 is not null) content = content with { FreshClassicSessionDraft98 = true };
        bool sameContext=_surveyorSceneSession90 is{}active&&active.RouteId==session.RouteId&&active.SourceIdentity==session.SourceIdentity;''')

edit("TrainzLabWindow.SurveyorEditor90.cs",
'''ClassicRouteEditorSource98? ClassicSource98=null,string? ClassicLocalSessionId98=null);''',
'''ClassicRouteEditorSource98? ClassicSource98=null,string? ClassicLocalSessionId98=null,bool FreshClassicSessionDraft98=false);''')

edit("TrainzLabWindow.SurveyorEditor90.cs",
'''            InitializeSurveyorRecovery93(editor,desktop,content);
            desktop.BindLocalContent90''',
'''            InitializeSurveyorRecovery93(editor,desktop,content);
            if (content.FreshClassicSessionDraft98) editor.SetCheckpointPublicationPending98(true);
            desktop.BindLocalContent90''')

edit("TrainzLabWindow.SurveyorEditor90.cs",
'''        var resolved=ResolveSurveyorSavedContextWithCheckpoint98(directory, sessionScope, expectedManifest, highlandCheckpoint, expectedClassicMap, expectedClassicSession);
        _surveyorDiscardAuthorized90=true;''',
'''        var resolved=ResolveSurveyorSavedContextWithCheckpoint98(directory, sessionScope, expectedManifest, highlandCheckpoint, expectedClassicMap, expectedClassicSession);
        EnterResolvedSurveyorCheckpoint98(resolved);
    }

    private void EnterResolvedSurveyorCheckpoint98(SurveyorSavedContext22 resolved)
    {
        _surveyorDiscardAuthorized90=true;''')
