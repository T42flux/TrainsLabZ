"""Create and publish a player's Classic session on the verified DAT-free map source."""

add("ClassicLocalSessions98.cs")
add("TrainzLabWindow.ClassicLocalSessions98.cs")

edit("SurveyorAuthoring93.cs", "    bool? HighlandEditorSessionScope98=null);",
    """    bool? HighlandEditorSessionScope98=null,
    [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    string? ClassicLocalSessionId98=null);""")
edit("SurveyorEditorSession.cs", "string? routeOnlySourceSha98=null)",
    "string? routeOnlySourceSha98=null,string? classicLocalSessionId98=null)")
edit("SurveyorEditorSession.cs", """        if (_baseline.RouteOnly98 && (!_allowRoute || _allowSession || _routeOnlySourceSha98 is null ||
            actualScene.Assets.AuthoredSession is not null))
            throw new InvalidDataException("Map-only editing requires a verified route and no active authored session.");""",
    """        _classicLocalSessionId98 = classicLocalSessionId98;
        if (_classicLocalSessionId98 is not null) ClassicLocalSession98.RequireId(_classicLocalSessionId98);
        bool localSession = _classicLocalSessionId98 is not null;
        if ((_baseline.RouteOnly98 && (_allowRoute == localSession || _allowSession != localSession ||
                _routeOnlySourceSha98 is null || actualScene.Assets.AuthoredSession is not null)) ||
            (localSession && !_baseline.RouteOnly98))
            throw new InvalidDataException("Classic editing requires the verified map and matching editing scope.");""")
edit("SurveyorEditorSession.Authoring93.cs", "    private bool _highlandCheckpointPublicationPending98;",
    """    private readonly string? _classicLocalSessionId98;
    private bool _checkpointPublicationPending98;""")
edit("SurveyorEditorSession.Authoring93.cs", "SetHighlandCheckpointPublicationPending98", "SetCheckpointPublicationPending98")
edit("SurveyorEditorSession.Authoring93.cs", "_highlandCheckpointPublicationPending98 = pending", "_checkpointPublicationPending98 = pending")
edit("SurveyorEditorSession.Authoring93.cs", "||_highlandCheckpointPublicationPending98||", "||_checkpointPublicationPending98||")
edit("SurveyorEditorSession.cs", "_highlandCheckpointPublicationPending98", "_checkpointPublicationPending98")
edit("TrainzLabWindow.SurveyorEditor90.cs", "SetHighlandCheckpointPublicationPending98(false)", "SetCheckpointPublicationPending98(false)")
edit("TrainzLabWindow.SurveyorEditor90.cs", "SetHighlandCheckpointPublicationPending98(true)", "SetCheckpointPublicationPending98(true)")
edit("SurveyorEditorSession.Authoring93.cs", """                new(_baseline.SessionConfig.ReadText("username"), ""), null, null, [], []);
            if (saved is not null)
            {
                if (!ClassicRouteEditorSource98.Matches(saved, origin.RouteId, origin.SessionId, origin.SourceSha256))
                    throw new InvalidDataException("A route-only save cannot introduce profile rule or junction ownership.");""",
    """                new(_classicLocalSessionId98 is null ? _baseline.SessionConfig.ReadText("username") : "New Session", ""),
                null, null, [], [], ClassicLocalSessionId98: _classicLocalSessionId98);
            if (saved is not null)
            {
                if (!ClassicRouteEditorSource98.Matches(saved, origin.RouteId, origin.SessionId, origin.SourceSha256) ||
                    saved.ClassicLocalSessionId98 != _classicLocalSessionId98)
                    throw new InvalidDataException("The saved local ownership differs from the open Classic source.");""")
edit("SurveyorEditorSession.Authoring93.cs", "new(saved ?? origin, allowRoute: true, allowSession: false)",
    "new(saved ?? origin, allowRoute: _allowRoute, allowSession: _allowSession)")

# The admitted packaged working layer must be empty. The same native codec also
# reads the player's saved session members after the application checks ownership.
edit("SurveyorNativeRoute.cs",
    """                _files.ContainsKey("session/profile.dat") || SessionObjects.Records.Count != 0 || SessionTrack.RawLinks.Count != 0)
                throw new InvalidDataException("Map-only source requires its own empty working profile and no profile DAT.");""",
    """                _files.ContainsKey("session/profile.dat"))
                throw new InvalidDataException("The Classic working profile requires the exact map and no profile DAT.");""")
edit("TrainzLabWindow.SurveyorEditor90.cs", """                decoded.SessionId.ToString() != classic.WorkingIdentity + ":0"))
                throw new InvalidDataException("The native map-only bundle belongs to a different Classic route.");""",
    """                decoded.SessionId.ToString() != classic.WorkingIdentity + ":0" ||
                decoded.SessionObjects.Records.Count != 0 || decoded.SessionTrack.RawLinks.Count != 0 ||
                decoded.SessionTrack.RawKnots.Count != 0))
                throw new InvalidDataException("The packaged Classic source differs from its empty working profile.");""")
edit("TrainzLabWindow.SurveyorEditor90.cs", "ClassicRouteEditorSource98? ClassicSource98=null);",
    "ClassicRouteEditorSource98? ClassicSource98=null,string? ClassicLocalSessionId98=null);")
edit("TrainzLabWindow.SurveyorEditor90.cs",
    "ShellSession? explicitSource, bool editSession)",
    "ShellSession? explicitSource, bool editSession, string? localSessionId98 = null)")
edit("TrainzLabWindow.SurveyorEditor90.cs", "_surveyorPending90=content with{SessionScope=scope,Layer=layer,HighlandCheckpoint98=highlandEdit};",
    """            _surveyorPending90=content with{SessionScope=scope,Layer=layer,HighlandCheckpoint98=highlandEdit,
                ClassicLocalSessionId98=localSessionId98};""".lstrip())
edit("TrainzLabWindow.SurveyorEditor90.cs", "!content.SessionScope,!content.RouteOnly98,content.VerifiedPackagedOriginal22",
    "!content.SessionScope,!content.RouteOnly98 || content.ClassicLocalSessionId98 is not null,content.VerifiedPackagedOriginal22")
edit("TrainzLabWindow.SurveyorEditor90.cs", "routeOnlySourceSha98: content.ClassicSource98?.EvidenceSha);",
    """routeOnlySourceSha98: content.ClassicSource98?.EvidenceSha,
                classicLocalSessionId98: content.ClassicLocalSessionId98);""")
edit("TrainzLabWindow.SurveyorEditor90.cs", "        bool highlandCheckpoint, string? expectedClassicMap = null)",
    "        bool highlandCheckpoint, string? expectedClassicMap = null, string? expectedClassicSession = null)")
edit("TrainzLabWindow.SurveyorEditor90.cs", "sessionScope, expectedManifest, highlandCheckpoint, expectedClassicMap);",
    "sessionScope, expectedManifest, highlandCheckpoint, expectedClassicMap, expectedClassicSession);")
edit("TrainzLabWindow.SurveyorEditor90.cs", """            RefreshSurveyorMinimaps96(); // build96""",
    """            if (_surveyorCurrentContent90 is { ClassicSource98: { } localSource, ClassicLocalSessionId98: { } localId } &&
                _localSessionPublication98 is { } localSave && localSave.Save.LocalSessionId98 == localId &&
                desktop.CanReuseManualSave98(localSave.Generation))
                return PublishClassicLocalSession98(localSource, localSave);
            RefreshSurveyorMinimaps96(); // build96""")
edit("TrainzLabWindow.SurveyorEditor90.cs", """                NorthbayRouteEditorResume98.Write(parent, receipt.Destination, receipt.EnvelopeManifestSha25698!, map: classic.Map);""",
    """                if (_surveyorCurrentContent90.ClassicLocalSessionId98 is { } id)
                {
                    var save = new RouteOnlyPlaytestSave98(Path.GetFileName(receipt.Destination), receipt.EnvelopeManifestSha25698!, id);
                    var publication = new LocalSessionPublication98(receipt.Destination, save, _surveyorEditor90!.ManualSaveGeneration93);
                    _localSessionPublication98 = publication;
                    _surveyorEditor90.SetCheckpointPublicationPending98(true);
                    return PublishClassicLocalSession98(classic, publication);
                }
                NorthbayRouteEditorResume98.Write(parent, receipt.Destination, receipt.EnvelopeManifestSha25698!, map: classic.Map);""")
edit("TrainzLabWindow.SurveyorEditor90.cs", "_surveyorCurrentContent90=null;_surveyorSceneSession90",
    "_localSessionPublication98=null;_surveyorCurrentContent90=null;_surveyorSceneSession90")

edit("TrainzLabWindow.SurveyorSavedContext22.cs", "bool highlandCheckpoint, string? expectedClassicMap = null)",
    "bool highlandCheckpoint, string? expectedClassicMap = null, string? expectedClassicSession = null)")
edit("TrainzLabWindow.SurveyorSavedContext22.cs", """        if (highlandCheckpoint)
        {""",
    """        string? localSession = authoring93?.ClassicLocalSessionId98;
        if (localSession is not null) ClassicLocalSession98.RequireId(localSession);
        if (expectedClassicSession is not null && (expectedManifest is null || expectedClassicMap is null ||
                localSession != expectedClassicSession || !routeOnly98 || sessionScope != true))
            throw new InvalidDataException("The local session locator points to a different editor document.");
        if (highlandCheckpoint)
        {""")
edit("TrainzLabWindow.SurveyorSavedContext22.cs", "recovery93 is not null || (sessionScope == true",
    "recovery93 is not null || (sessionScope == true && expectedClassicSession is null")
edit("TrainzLabWindow.SurveyorSavedContext22.cs", """                context[2] != classic.EvidenceSha || sessionScope == true ||
                (expectedClassicMap is not null && expectedClassicMap != classic.Map))""",
    """                context[2] != classic.EvidenceSha || (sessionScope is bool scopeRequested && scopeRequested != (localSession is not null)) ||
                (expectedClassicMap is not null && expectedClassicMap != classic.Map))""")
edit("TrainzLabWindow.SurveyorSavedContext22.cs", "bool scope=northbayFirstSave98 || (!routeOnly98",
    "bool scope=localSession is not null || northbayFirstSave98 || (!routeOnly98")
edit("TrainzLabWindow.SurveyorSavedContext22.cs", "HighlandCheckpoint98=highlandCheckpoint};",
    "HighlandCheckpoint98=highlandCheckpoint,ClassicLocalSessionId98=localSession};")

edit("TrainzLabWindow.Browser93.cs", """        }
        catch (Exception error) when (SurveyorInputFailure90(error))
        {
            _shellMessage = "Fresh Session source refused: " + error.Message;""",
    """            if (_shellRoute is { } classicRoute && BeginClassicLocalSession98(classicRoute.Id)) return;
        }
        catch (Exception error) when (SurveyorInputFailure90(error))
        {
            _shellMessage = "Fresh Session source refused: " + error.Message;""")
edit("TrainzLabWindow.Browser93.cs", """        try
        {
            if(!UserSessionSourceCoordinator93.IsUser(row))""",
    """#if TRAINZLAB_SURVEYOR_90S1
        if (ClassicLocalSession98.IsLocal(row)) return RetireClassicLocalSession98(row);
#endif
        try
        {
            if(!UserSessionSourceCoordinator93.IsUser(row))""")
edit("TrainzLabWindow.BrowserUi.cs", """        if(session is { State:not "unavailable" })BeginShellLoad(session);""",
    """        if (session is not { State: not "unavailable" }) return;
#if TRAINZLAB_SURVEYOR_90S1
        if (TryLaunchClassicLocalSession98(session)) return;
#endif
        BeginShellLoad(session);""")
edit("TrainzLabWindow.BrowserUi.cs", """            bool canEdit93 = SelectedInlineSave93 is { } saveToEdit98""",
    """            bool localSession98 = !routes && !_browserTutorials121 && ClassicLocalSession98.IsLocal(_browserSession);
            bool canEdit93 = SelectedInlineSave93 is { } saveToEdit98""")
edit("TrainzLabWindow.BrowserUi.cs", ": publishedSession98 || canOpenPackaged93 ||", ": localSession98 || publishedSession98 || canOpenPackaged93 ||")
edit("TrainzLabWindow.BrowserUi.cs", "createRoute && HasPackagedFreshSession98(createRoute.Id);",
    "createRoute &&\n                (HasPackagedFreshSession98(createRoute.Id) || ClassicSessionSourceForBrowser98(createRoute.Id) is not null);")
edit("TrainzLabWindow.BrowserUi.cs", """                if(!routes&&!_browserTutorials121&&_browserSession is { } published&&UserSessionSourceCoordinator93.IsUser(published))""",
    """                if (localSession98 && _browserSession is { } local) EditClassicLocalSession98(local);
                else if(!routes&&!_browserTutorials121&&_browserSession is { } published&&UserSessionSourceCoordinator93.IsUser(published))""")
edit("TrainzLabWindow.BrowserUi.cs", """            else if(!routes&&!_browserTutorials121&&UserSessionSourceCoordinator93.IsUser(_browserSession))""",
    """            else if(!routes&&!_browserTutorials121&&(UserSessionSourceCoordinator93.IsUser(_browserSession)
#if TRAINZLAB_SURVEYOR_90S1
                || localSession98
#endif
                ))""")

edit("TrainzLabWindow.UserSessions93.cs",
    "private Task<IReadOnlyList<UserSessionPublishedRow93>>? _userRowsTask93;",
    "private Task<(IReadOnlyList<UserSessionPublishedRow93> Published, IReadOnlyList<ShellSession> Local)>? _userRowsTask93;")
edit("TrainzLabWindow.UserSessions93.cs", """        _userRowsRoute93=routeId;_userRowsTask93=Task.Run(()=>UserSessionSourceCoordinator93.Discover(state,assets,routeId));""",
    """#if TRAINZLAB_SURVEYOR_90S1
        var classic = ClassicSessionSourceForBrowser98(routeId);
#endif
        _userRowsRoute93=routeId;
        _userRowsTask93=Task.Run(() =>
        {
            IReadOnlyList<ShellSession> local = [];
#if TRAINZLAB_SURVEYOR_90S1
            if (classic is not null) local = ClassicLocalSession98.Discover(state, classic);
#endif
            return (UserSessionSourceCoordinator93.Discover(state,assets,routeId), local);
        });""")
edit("TrainzLabWindow.UserSessions93.cs", "var values=rows.GetAwaiter().GetResult();",
    "var (values, local) = rows.GetAwaiter().GetResult();")
edit("TrainzLabWindow.UserSessions93.cs", """                    var installed = _shellSessions.Where(s => !UserSessionSourceCoordinator93.IsUser(s)).ToList();""",
    """                    var installed = _shellSessions.Where(s => !UserSessionSourceCoordinator93.IsUser(s)
#if TRAINZLAB_SURVEYOR_90S1
                        && !ClassicLocalSession98.IsLocal(s)
#endif
                    ).ToList();""")
edit("TrainzLabWindow.UserSessions93.cs", "installed.Concat(values.Select(publication => publication.Session)).ToList()",
    "installed.Concat(values.Select(publication => publication.Session)).Concat(local).ToList()")

edit("SessionSnapshot.cs", "public sealed record RouteOnlyPlaytestSave98(string Folder, string ManifestSha256);",
    """public sealed record RouteOnlyPlaytestSave98(string Folder, string ManifestSha256,
    [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] string? LocalSessionId98 = null);""")
edit("TrainzLabWindow.RouteOnlyPlaytest98.cs", """        var locator = NorthbayRouteEditorResume98.Read(_options.StateDir, map: classic.Map);
        if (locator is not { } saved || !StringComparer.OrdinalIgnoreCase.Equals(saved.Path, envelope))
            throw new InvalidDataException("The map-only editor did not publish the requested save.");
        var identity = new RouteOnlyPlaytestSave98(Path.GetFileName(saved.Path), saved.ManifestSha256);""",
    """        RouteOnlyPlaytestSave98 identity;
        if (_surveyorCurrentContent90.ClassicLocalSessionId98 is { } id)
            identity = ClassicLocalSession98.Read(_options.StateDir, classic, id).Save;
        else
        {
            var saved = NorthbayRouteEditorResume98.Read(_options.StateDir, map: classic.Map) ??
                throw new InvalidDataException("The map-only editor did not publish the requested save.");
            identity = new(Path.GetFileName(saved.Path), saved.ManifestSha256);
        }
        if (!StringComparer.Ordinal.Equals(identity.Folder, Path.GetFileName(envelope)))
            throw new InvalidDataException("The editor publication differs from the requested save.");""")
edit("TrainzLabWindow.RouteOnlyPlaytest98.cs", """        if (!classic.Matches(document))
            throw new InvalidDataException("A map-only playtest cannot launch an authored session.");""",
    """        if (!classic.Matches(document) || document.ClassicLocalSessionId98 != identity.LocalSessionId98)
            throw new InvalidDataException("The Driver save belongs to a different Classic editor document.");
        if (identity.LocalSessionId98 is { } id)
        {
            ClassicLocalSession98.RequireId(id);
            source.Name = document.SessionProperties.Name;
        }""")
edit("TrainzLabWindow.RouteOnlyPlaytest98.cs", """            prepared.RoutePlaytest98 = identity;""",
    """            prepared.RoutePlaytest98 = identity;
            if (identity.LocalSessionId98 is not null) prepared.ClassicLocalAuthoring98 = document;""")
edit("SceneAssets.EditedDomains93.cs", "    internal RouteOnlyPlaytestSave98? RoutePlaytest98 {get;set;}",
    """    internal RouteOnlyPlaytestSave98? RoutePlaytest98 {get;set;}
#if TRAINZLAB_SURVEYOR_90S1
    internal TrainzLab.Engine.Surveyor.EditorIntegration.SurveyorAuthoringDocument93? ClassicLocalAuthoring98 { get; set; }
#endif""")
edit("RoutePreparation926.cs", "                ApplyUserOverlayAfterRegistration93();",
    """                ApplyUserOverlayAfterRegistration93();
#if TRAINZLAB_SURVEYOR_90S1
                ApplyClassicLocalSessionEnvironment98();
#endif""")
edit("TrainzLabWindow.Save.cs", '        _scene.Assets.RoutePlaytest98 is null ? "quick.json" : "route-playtest-quick.json");',
    '''        _scene.Assets.RoutePlaytest98 switch
        {
            { LocalSessionId98: { } id } => "local-session-" + id + "-quick.json",
            not null => "route-playtest-quick.json",
            _ => "quick.json"
        });''')
