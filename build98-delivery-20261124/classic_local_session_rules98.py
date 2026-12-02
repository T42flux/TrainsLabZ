"""Bind Classic player-owned rules to the installed stock editor and Driver owners."""

add("ClassicLocalRules98.cs")

edit("ClassicRouteEditorSource98.cs",
     "document.SourceSha256 == evidence && document.RuleGraph is null && document.Rules.Length == 0 &&",
     "document.SourceSha256 == evidence && ClassicLocalRules98.Matches(document) &&")

edit("SurveyorEditorSession.Authoring93.cs",
     """    {Ready();Authoring93.BindCompiledRuleMetadata93(_ruleCatalogueBytes93??throw new InvalidOperationException(RuleMetadataStatus93),_ruleSourceBytes93!,_ruleRuntimeSession93);}""",
     """    {
        Ready();
        if (_classicLocalSessionId98 is not null)
            Authoring93.BindClassicLocalRules98(_actualScene18.Assets);
        else
            Authoring93.BindCompiledRuleMetadata93(_ruleCatalogueBytes93??throw new InvalidOperationException(RuleMetadataStatus93),_ruleSourceBytes93!,_ruleRuntimeSession93);
    }""")
edit("SurveyorEditorSession.Authoring93.cs",
     """            Authoring93 = new(saved ?? origin, allowRoute: _allowRoute, allowSession: _allowSession) { GlobalHistoryAttached = true };
            BindAuthoringWorld93(scene, origin.SourceSha256);""",
     """            Authoring93 = new(saved ?? origin, allowRoute: _allowRoute, allowSession: _allowSession) { GlobalHistoryAttached = true };
            if (_classicLocalSessionId98 is not null && saved?.RuleGraph is not null)
                Authoring93.BindClassicLocalRules98(scene.Assets);
            BindAuthoringWorld93(scene, origin.SourceSha256);""")

edit("SurveyorRuleStructure93.cs", """        var draft=new SurveyorAuthoring93(Snapshot(), false, true){_globalRulePrograms98=_globalRulePrograms98};
        if(_document.RuleGraph is not null)
            draft.ObserveRuleAdmission93(RequireRuleAdmission93());""",
     """        var document = Snapshot();
        var graph = document.RuleGraph is null ? _emptyClassicLocalGraph98 : RequireRuleAdmission93();
        var draft = new SurveyorAuthoring93(document with { RuleGraph = graph }, false, true)
            { _globalRulePrograms98 = _globalRulePrograms98 };
        if (graph is not null) draft.ObserveRuleAdmission93(graph);""")
edit("SurveyorRuleStructure93.cs", """        var next = draft.Snapshot();
        if (HighlandRetainedSessionRules98.Applies(_document))""",
     """        var next = draft.Snapshot();
        if (_document.ClassicLocalSessionId98 is not null && next.Rules.Length == 0)
            next = next with { RuleGraph = null, MessagePopupText98 = null };
        if (HighlandRetainedSessionRules98.Applies(_document))""")

edit("GslHost.RouteQuickDrive115.cs", """    public NativeRouteQuickDriveIdentity115? RouteQuickDrive115 {get;private set;}""",
     """    public NativeRouteQuickDriveIdentity115? RouteQuickDrive115 {get;private set;}
#if TRAINZLAB_SURVEYOR_90S1
    private (Surveyor.EditorIntegration.SurveyorAuthoringDocument93 Document, string Map,
        RouteOnlyPlaytestSave98 Save)? classicLocalRules98;
#endif""")
edit("GslHost.RouteQuickDrive115.cs", """        RouteQuickDrive115=identity;
        // Native route signal""",
     """        RouteQuickDrive115=identity;
#if TRAINZLAB_SURVEYOR_90S1
        classicLocalRules98 = null;
        if (assets.ClassicLocalAuthoring98 is { Rules.Length: > 0 } authoring)
            classicLocalRules98 = (authoring, assets.MapId, assets.RoutePlaytest98
                ?? throw new InvalidDataException("Local rules require their saved editor envelope."));
#endif
        // Native route signal""")
edit("GslHost.RouteQuickDrive115.cs", """        if(!restoring){runtime.Activate(identity.RuntimeId);runtime.Step(clock);}""",
     """#if TRAINZLAB_SURVEYOR_90S1
        string? localRuntime = null;
        if (classicLocalRules98 is { } local)
        {
            localRuntime = Surveyor.EditorIntegration.ClassicLocalRules98.RuntimeId(local.Document.ClassicLocalSessionId98!);
            if (runtime.PrepareDirectSession83(localRuntime) != local.Document.Rules.Length)
                throw new InvalidDataException("The local session rule definitions are incomplete.");
        }
#endif
        if (!restoring)
        {
            runtime.Activate(identity.RuntimeId);
#if TRAINZLAB_SURVEYOR_90S1
            if (localRuntime is not null) runtime.Activate(localRuntime);
#endif
            runtime.Step(clock);
        }""")
edit("GslHost.CompiledSessions83.cs",
     """            if(RouteQuickDrive115 is{}routeDefaults115)catalog=NativeRouteQuickDriveDefaults115.Attach(catalog,routeDefaults115);""",
     """            if(RouteQuickDrive115 is{}routeDefaults115)catalog=NativeRouteQuickDriveDefaults115.Attach(catalog,routeDefaults115);
#if TRAINZLAB_SURVEYOR_90S1
            if (classicLocalRules98 is { } local)
                catalog = Surveyor.EditorIntegration.ClassicLocalRules98.Attach(catalog, local.Document, local.Map, local.Save);
#endif""")
