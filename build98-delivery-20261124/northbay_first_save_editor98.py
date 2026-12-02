"""Use the exact user-authored Northbay DAT4 and original point owners in Edit Session."""

add("NorthbayFirstSaveEditor98.cs")

edit("SurveyorNativeRoute.cs", """        if ((RouteLayers.Version == 4 || SessionLayers.Version == 4 || Trains.IsHighlandEmptyTrc98) &&
            (RouteId != new SurveyorNativeKuid(100184, 852338)""", """        bool firstSave98 = !routeOnly98 && RouteId == SurveyorNorthbayRouteOnly98.NativeMap &&
            SessionId == NorthbayFirstSaveEditor98.NativeProfile && RouteLayers.Version is 1 or 2 &&
            SessionLayers.Version == 4 && !Trains.IsHighlandEmptyTrc98;
        if (firstSave98) NorthbayFirstSaveEditor98.RequireDat(FileAt("session/profile.dat"));
        if (!firstSave98 && (RouteLayers.Version == 4 || SessionLayers.Version == 4 || Trains.IsHighlandEmptyTrc98) &&
            (RouteId != new SurveyorNativeKuid(100184, 852338)""")

edit("TrainzLabWindow.SurveyorEditor90.cs",
    """        string descriptor=SurveyorMember90(map,routeOnly98 ? SurveyorNorthbayRouteOnly98.Descriptor :
            NativeRouteContent111.EditorDescriptor97f11(session.RouteId,session.AuthoredProfileId));""",
    """        bool firstSave98 = NorthbayFirstSaveEditor98.Matches(session);
        string descriptor=SurveyorMember90(map,routeOnly98 ? SurveyorNorthbayRouteOnly98.Descriptor :
            firstSave98 ? NorthbayFirstSaveEditor98.Descriptor :
            NativeRouteContent111.EditorDescriptor97f11(session.RouteId,session.AuthoredProfileId));""")
edit("TrainzLabWindow.SurveyorEditor90.cs", """        string sceneAssets=assets;""", """        if (firstSave98)
        {
            string stateLedger = Required(root, "northbayFirstSaveState98");
            if (profile.GetProperty("runtimeSessionId").GetString() != NorthbayFirstSaveEditor98.Runtime ||
                profile.GetProperty("profileSha256").GetString() != NorthbayFirstSaveState98.ProfileSha ||
                pins[sceneProfile] != NorthbayFirstSaveState98.ProfileSha ||
                pins[stateLedger] != NorthbayFirstSaveState98.StateSha ||
                stateLedger != SurveyorMember90(map, NorthbayFirstSaveEditor98.Ledger))
                throw new InvalidDataException("The Northbay editor descriptor names a different first-save cohort.");
        }
        string sceneAssets=assets;""")
edit("TrainzLabWindow.SurveyorEditor90.cs",
    '            if (routes && SurveyorNorthbayRouteOnly98.Matches(session) &&',
    '''            if (NorthbayFirstSaveEditor98.Matches(session) && (routes || !editSession))
                throw new InvalidOperationException("Use Edit Session for this exact original Northbay save.");
            if (routes && SurveyorNorthbayRouteOnly98.Matches(session) &&''')
edit("TrainzLabWindow.SurveyorEditor90.cs", '''            using (new LoadTiming("Surveyor initial train preview"))
                editor.InitializeNativeTrainUi93();
            visibility=new SurveyorTrainVisibility90(_scene,editor,content.RouteOnly98
                ? Array.Empty<byte>() : File.ReadAllBytes(content.SceneProfile));''', '''            if (_scene.Assets.NorthbayFirstSave98 is null)
            {
                using (new LoadTiming("Surveyor initial train preview"))
                    editor.InitializeNativeTrainUi93();
                visibility=new SurveyorTrainVisibility90(_scene,editor,content.RouteOnly98
                    ? Array.Empty<byte>() : File.ReadAllBytes(content.SceneProfile));
            }
            else if (_scene.Consists.Count != 0)
                throw new InvalidDataException("The exact Northbay first save has no serialized train population.");''')

edit("TrainzLabWindow.BrowserUi.cs",
    '            bool canOpenPackaged93 = !userRoute97f1 && !retainedNativeProfile && CanOpenSurveyor90(routes);',
    '''            bool northbayFirstSave = !routes && NorthbayFirstSaveEditor98.Matches(_browserSession);
            bool canOpenPackaged93 = !userRoute97f1 && (!retainedNativeProfile || northbayFirstSave) && CanOpenSurveyor90(routes);''')
edit("TrainzLabWindow.BrowserUi.cs",
    '            bool canCreateSession93 = userRoute97f1 ? _shellRoute is { SessionCount:>0 } : canOpenPackaged93;',
    '            bool canCreateSession93 = userRoute97f1 ? _shellRoute is { SessionCount:>0 } : canOpenPackaged93 && !northbayFirstSave;')

edit("TrainzLabWindow.Shell.cs", '''        if (session.Kind == PartitionedNativeProfileImports98.SessionKind && session.State == "unavailable")
        {
            _shellMessage = session.Reason;
            return;
        }
        if (_shellLoad is not null)
            return;
        RequireUserSessionBackend93(session);
#if TRAINZLAB_SURVEYOR_90S1
        bool editorLoad94=_surveyorPending90 is not null;
#else
        bool editorLoad94=false;
#endif''', '''#if TRAINZLAB_SURVEYOR_90S1
        bool editorLoad94=_surveyorPending90 is not null;
#else
        bool editorLoad94=false;
#endif
        bool northbayFirstSave94 = NorthbayFirstSaveEditor98.Matches(session);
        if ((northbayFirstSave94 && !editorLoad94) ||
            (!northbayFirstSave94 && session.Kind == PartitionedNativeProfileImports98.SessionKind && session.State == "unavailable"))
        {
            _shellMessage = northbayFirstSave94 ? NorthbayFirstSaveEditor98.LaunchRefusal : session.Reason;
            return;
        }
        if (_shellLoad is not null)
            return;
        RequireUserSessionBackend93(session);''')
edit("TrainzLabWindow.Shell.cs", '''                var assets=AssetLoader.Load(actualAssets93,session.RouteId,session.RouteQuickDrive115,
                    UserSessionSourceCoordinator93.StateRoot(_options.StateDir));
                string? actualProfile93=userPlan93?.Row.Base.RuntimeSessionId??session.AuthoredProfileId;
                if(actualProfile93 is{}profileId)''', '''                string stateRoot93 = UserSessionSourceCoordinator93.StateRoot(_options.StateDir);
                var assets=AssetLoader.Load(actualAssets93,session.RouteId,session.RouteQuickDrive115 || northbayFirstSave94,
                    stateRoot93);
                string? actualProfile93=userPlan93?.Row.Base.RuntimeSessionId??session.AuthoredProfileId;
                if (northbayFirstSave94)
                    assets=NorthbayFirstSaveEditor98.Bind(assets,stateRoot93);
                else if(actualProfile93 is{}profileId)''')

edit("SurveyorProfileTrains20.cs", '''        try
        {
            if(NativeBytes.U32(_original,0)!=3)''', '''        if (NorthbayFirstSaveEditor98.ExactDat(_original))
        {
            // The pinned DAT4's train block has extent zero.
            _trains = new(Array.Empty<byte>(), profileBlock: true);
            return;
        }
        try
        {
            if(NativeBytes.U32(_original,0)!=3)''')

edit("SurveyorEditorSession.Authoring93.cs", '''        bool highlandProfile = scene.Assets.AuthoredSession is { } profile &&''', '''        if (scene.Assets.NorthbayFirstSave98 is { } firstSave)
        {
            var origin = NorthbayFirstSaveEditor98.Authoring(firstSave, _baseline, saved);
            _sourceAuthoringFingerprint93 = SurveyorAuthoring93.Hash(JsonSerializer.SerializeToUtf8Bytes(origin, SurveyorAuthoring93.Json));
            Authoring93 = new(origin, allowRoute: false, allowSession: true) { GlobalHistoryAttached = true };
            BindAuthoringWorld93(scene, NorthbayFirstSaveState98.ProfileSha);
            RuleMetadataStatus93 = NorthbayFirstSaveEditor98.LaunchRefusal;
            return;
        }
        bool highlandProfile = scene.Assets.AuthoredSession is { } profile &&''')
edit("SurveyorEditorSession.cs", '''            InitializeAuthoring93(actualScene,authoring93);
            if (_baseline.Track.IsPartitioned)''', '''            InitializeAuthoring93(actualScene,authoring93);
            if (actualScene.Assets.NorthbayFirstSave98 is { } firstSave)
            {
                var originalObs = _baseline.OriginalFile("route/mapfile.obs");
                var junctions = new NativeJunctionBank93(originalObs, originalObs, false);
                _ = NativeProfileJunctions98.Bind(firstSave.Points.Values.Select(point =>
                    new SurveyorProfileJunctionEdit98(point.ActorId, point.LegacyKnotId, point.Branch)).ToArray(),
                    junctions, CurrentSource20);
            }
            if (_baseline.Track.IsPartitioned)''')
edit("SurveyorEditorSession.cs", '''        Ready();var current=CurrentFiles();var baseline=_baseline.EncodeFiles();
        if (HasHighlandEndpointTrack98''', '''        Ready();var current=CurrentFiles();var baseline=_baseline.EncodeFiles();
        if (_actualScene18.Assets.NorthbayFirstSave98 is { } firstSave)
        {
            NorthbayFirstSaveEditor98.RequireDat(current["session/profile.dat"]);
            _ = NorthbayFirstSaveEditor98.Authoring(firstSave, _baseline, Authoring93.Snapshot());
        }
        if (HasHighlandEndpointTrack98''')

edit("SurveyorProfileJunctions98.cs", '''            if (_originalProfileBranches98 is not null) return _originalProfileBranches98;''', '''            if (_originalProfileBranches98 is not null) return _originalProfileBranches98;
            if (_actualScene18.Assets.NorthbayFirstSave98 is { } firstSave)
                return _originalProfileBranches98 = firstSave.Points.ToDictionary(pair => pair.Key, pair => pair.Value.Branch);''')
edit("SurveyorProfileJunctions98.cs", '''            if (key.Session ? AllowsSessionEditing : AllowsRouteEditing) return true;
            return !key.Session''', '''            if (_actualScene18.Assets.NorthbayFirstSave98 is not null) return false;
            if (key.Session ? AllowsSessionEditing : AllowsRouteEditing) return true;
            return !key.Session''')

edit("TrainzLabWindow.SurveyorSavedContext22.cs", '''        bool highland = HighlandProfile4Session98.Matches(session.RouteId, session.AuthoredProfileId ?? "");''', '''        bool highland = HighlandProfile4Session98.Matches(session.RouteId, session.AuthoredProfileId ?? "");
        bool northbayFirstSave98 = NorthbayFirstSaveEditor98.Matches(session);
        if (northbayFirstSave98)
        {
            NorthbayFirstSaveEditor98.RequireDat(sourceProfile);
            NorthbayFirstSaveEditor98.RequireDat(desiredProfile);
            if (sessionScope == false || !NorthbayFirstSaveEditor98.Matches(authoring93) ||
                authoring93!.TrainAuthoring93 is not null || authoring93.ProfileJunctions98 is { Length: > 0 })
                throw new InvalidDataException("The original Northbay first save belongs to its exact session editor.");
        }''')
edit("TrainzLabWindow.SurveyorSavedContext22.cs", '''        bool scope=!routeOnly98 && (sessionScope??_surveyorCurrentContent90?.SessionScope??false);''', '''        bool scope=northbayFirstSave98 || (!routeOnly98 && (sessionScope??_surveyorCurrentContent90?.SessionScope??false));''')

edit("TrainzLabWindow.Surveyor96.cs", '''        if (_surveyorCurrentContent90 is { RouteOnly98: true })''', '''        if (_scene?.Assets.NorthbayFirstSave98 is not null)
        {
            _shellMessage = NorthbayFirstSaveEditor98.LaunchRefusal;
            return;
        }
        if (_surveyorCurrentContent90 is { RouteOnly98: true })''')

edit("NativeNormalSession.cs", '''        else if ((assets.HighlandSavedJunctions98 ?? assets.HighlandProfile498?.JunctionBranches ??''', '''        else if (assets.NorthbayFirstSave98 is { } northbayFirstSave)
        {
            var sourcePoints = northbayFirstSave.Points.Values.ToDictionary(row => row.LegacyKnotId);
            var livePoints = junctionController.CaptureState();
            if (livePoints.Branches.Count != sourcePoints.Count ||
                livePoints.Branches.Any(point => !sourcePoints.ContainsKey(point.Knot)))
                throw new InvalidDataException("The original Northbay first-save points do not cover the live junction owners.");
            foreach (var point in livePoints.Branches) point.Branch = sourcePoints[point.Knot].Branch;
            junctionController.RestoreState(livePoints);
        }
        else if ((assets.HighlandSavedJunctions98 ?? assets.HighlandProfile498?.JunctionBranches ??''')
