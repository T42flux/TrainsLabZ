"""Use working layers and route train state for Northbay's map-only Surveyor owner."""

edit("SurveyorEditorSession.cs",
    '    _trainLayers19=new(_baseline.OriginalFile("route/mapfile.trc"));_profileTrains20=new(StripOpenedProfileJunctions98(_baseline.OriginalFile("session/profile.dat")));_actualScene18=actualScene;',
    '''    _trainLayers19=new(_baseline.OriginalFile("route/mapfile.trc"));
    _profileTrains20=OpenProfileTrainLayers98(_baseline.RouteOnly98 ? Array.Empty<byte>() :
        StripOpenedProfileJunctions98(_baseline.OriginalFile("session/profile.dat")));
    _actualScene18=actualScene;''')
edit("SurveyorEditorSession.cs",
    "_baseline=new(SurveyorBoardConstruction22.NativeFiles(incoming22),actualOriginalCatalog);_allowRoute=allowRouteEditing;_allowSession=allowSessionEditing;",
    '''_baseline=new(SurveyorBoardConstruction22.NativeFiles(incoming22),actualOriginalCatalog,actualLoadedBundle.RouteOnly98);
        _allowRoute=allowRouteEditing;_allowSession=allowSessionEditing;
        if (_baseline.RouteOnly98 && (!_allowRoute || _allowSession || actualScene.Assets.MapId != SurveyorNorthbayRouteOnly98.Map ||
            actualScene.Assets.AuthoredSession is not null || (authoring93 is not null && !SurveyorNorthbayRouteOnly98.Matches(authoring93))))
            throw new InvalidDataException("Map-only editing requires the verified Northbay route and no active authored session.");''')
edit("SurveyorEditorSession.cs",
    '''        _originalTrainProfile93=(byte[])(originalProfileTrains93??_baseline.OriginalFile("session/profile.dat")).Clone();_savedTrainAuthority93=authoring93?.TrainAuthoring93;''',
    '''        _originalTrainProfile93=_baseline.RouteOnly98 ? Array.Empty<byte>() :
            (byte[])(originalProfileTrains93??_baseline.OriginalFile("session/profile.dat")).Clone();
        _savedTrainAuthority93=authoring93?.TrainAuthoring93;''')
edit("SurveyorEditorSession.cs",
    '''                var authored = actualScene.Assets.AuthoredSession ??
                    throw new InvalidDataException("Exact original profile source identity is required.");
                _boards20 = new(actualScene.Assets.MapId+"@"+authored.Kuid+"@"+authored.SourceSha256,''',
    '''                string context;
                if (_baseline.RouteOnly98)
                    context = SurveyorNorthbayRouteOnly98.Map + "@" + SurveyorNorthbayRouteOnly98.Context +
                        "@" + SurveyorNorthbayRouteOnly98.EvidenceSha;
                else
                {
                    var authored = actualScene.Assets.AuthoredSession ??
                        throw new InvalidDataException("Exact original profile source identity is required.");
                    context = actualScene.Assets.MapId+"@"+authored.Kuid+"@"+authored.SourceSha256;
                }
                _boards20 = new(context,''')
edit("SurveyorEditorSession.cs", "    private Dictionary<string,byte[]> CurrentFiles()",
    """    private SurveyorProfileTrains20 OpenProfileTrainLayers98(byte[] bytes) => new(bytes, _baseline.RouteOnly98);

    private Dictionary<string,byte[]> CurrentFiles()""")
edit("SurveyorEditorSession.cs",
    '''files["route/mapfile.trc"]=_trainLayers19.Encode();files["session/profile.dat"]=WriteProfileJunctions98(_profileTrains20.Encode());return files;''',
    '''files["route/mapfile.trc"]=_trainLayers19.Encode();
        if (!_baseline.RouteOnly98) files["session/profile.dat"]=WriteProfileJunctions98(_profileTrains20.Encode());
        return files;''')
edit("SurveyorEditorSession.cs", "private SurveyorNativeRoute CurrentBundle()=>new(CurrentFiles(),_nativeCatalog);",
    "private SurveyorNativeRoute CurrentBundle()=>new(CurrentFiles(),_nativeCatalog,_baseline.RouteOnly98);")
edit("SurveyorEditorSession.cs", "bool retainedProfile = SurveyorHighlandProfileRetention98.Preserve(baseline, current);",
    "bool retainedProfile = !_baseline.RouteOnly98 && SurveyorHighlandProfileRetention98.Preserve(baseline, current);")
edit("SurveyorEditorSession.cs", '''            _profileTrains20.ValidateSave(StripOpenedProfileJunctions98(baseline["session/profile.dat"]),trainProfile);''',
    '''            if (!_baseline.RouteOnly98)
                _profileTrains20.ValidateSave(StripOpenedProfileJunctions98(baseline["session/profile.dat"]),trainProfile);''')
edit("SurveyorEditorSession.cs", "            string before=SurveyorSaveBytes.Hash(baseline[file]),after=SurveyorSaveBytes.Hash(current[file]);contributions.Add",
    '''            if (_baseline.RouteOnly98 && file == "session/profile.dat") continue;
            string before=SurveyorSaveBytes.Hash(baseline[file]),after=SurveyorSaveBytes.Hash(current[file]);contributions.Add''')
edit("SurveyorEditorSession.cs", "var decoded=new SurveyorNativeRoute(current,_nativeCatalog);",
    "var decoded=new SurveyorNativeRoute(current,_nativeCatalog,_baseline.RouteOnly98);")
edit("SurveyorEditorSession.cs", "decoded.RouteId,decoded.SessionId);_save.VerifyStillCurrent(plan);",
    "decoded.RouteId,decoded.SessionId,decoded.RouteOnly98);_save.VerifyStillCurrent(plan);")
edit("SurveyorEditorSession.cs", "_profileTrains20 = new(_nativeTrains93.ProfileBytes());",
    "_profileTrains20 = OpenProfileTrainLayers98(_nativeTrains93.ProfileBytes());")
edit("SurveyorEditorSession.cs", "_profileTrains20 = new(profileTrains);",
    "_profileTrains20 = OpenProfileTrainLayers98(profileTrains);")
edit("SurveyorEditorSession.cs", "()=>_profileTrains20=new(profileTrainWanted),()=>_profileTrains20=new(profileTrainBefore)",
    "()=>_profileTrains20=OpenProfileTrainLayers98(profileTrainWanted),()=>_profileTrains20=OpenProfileTrainLayers98(profileTrainBefore)")

edit("SurveyorEditorSession.Trains93.cs", "new NativeTrainAuthoring93(_originalTrainRoute93,_originalTrainProfile93)",
    "new NativeTrainAuthoring93(_originalTrainRoute93,_originalTrainProfile93,_baseline.RouteOnly98)")
edit("SurveyorEditorSession.Trains93.cs", "_profileTrains20=new(owner.ProfileBytes());",
    "_profileTrains20=OpenProfileTrainLayers98(owner.ProfileBytes());")
edit("SurveyorEditorSession.Trains93.cs", "actualRoute,actualProfile,_installedTrainStockUi93);return true;",
    "actualRoute,actualProfile,_installedTrainStockUi93,null,_baseline.RouteOnly98);return true;")

edit("SurveyorEditorSession.NativeTrainUi93.cs",
    '''            route,profile,_installedTrainStockUi93);
        var original=_baseline.EncodeFiles();var current=CurrentFiles();current["route/mapfile.trc"]=route;current["session/profile.dat"]=profile;
        var source=new NativeDomainBundle93(original,current,_canCreateBookmarkBank98).WithLiveTrack97f10(_trackBanks20.SnapshotCombined());''',
    '''            route,profile,_installedTrainStockUi93,null,_baseline.RouteOnly98);
        var original=_baseline.EncodeFiles();var current=CurrentFiles();current["route/mapfile.trc"]=route;
        if (!_baseline.RouteOnly98) current["session/profile.dat"]=profile;
        var source=new NativeDomainBundle93(original,current,_canCreateBookmarkBank98,_baseline.RouteOnly98)
            .WithLiveTrack97f10(_trackBanks20.SnapshotCombined());''')

edit("SurveyorEditorSession.Authoring93.cs",
    "    private void InitializeAuthoring93(Scene scene,SurveyorAuthoringDocument93? saved)\n    {",
    """    private void InitializeAuthoring93(Scene scene,SurveyorAuthoringDocument93? saved)
    {
        if (_baseline.RouteOnly98)
        {
            var origin = new SurveyorAuthoringDocument93(SurveyorAuthoring93.Schema,
                _baseline.RouteId.ToString(), _baseline.SessionId.ToString(), SurveyorNorthbayRouteOnly98.EvidenceSha,
                new(_baseline.RouteConfig.ReadText("username"), ""),
                new(_baseline.SessionConfig.ReadText("username"), ""), null, null, [], []);
            if (saved is not null)
            {
                if (!SurveyorNorthbayRouteOnly98.Matches(saved) || saved.RuleGraph is not null || saved.Rules.Length != 0 ||
                    saved.ProfileJunctions98 is { Length: > 0 })
                    throw new InvalidDataException("A route-only save cannot introduce profile rule or junction ownership.");
                SurveyorAuthoring93.ValidateSourceRules(saved, origin);
            }
            _sourceAuthoringFingerprint93 = SurveyorAuthoring93.Hash(JsonSerializer.SerializeToUtf8Bytes(origin, SurveyorAuthoring93.Json));
            Authoring93 = new(saved ?? origin, allowRoute: true, allowSession: false) { GlobalHistoryAttached = true };
            BindAuthoringWorld93(scene, SurveyorNorthbayRouteOnly98.EvidenceSha);
            return;
        }""")
edit("SurveyorEditorSession.Authoring93.cs",
    """        // These are existing canonical profile object keys emitted by the same""",
    """        BindAuthoringWorld93(scene, sourceHash);
    }

    private void BindAuthoringWorld93(Scene scene,string sourceHash)
    {
        // These are existing canonical profile object keys emitted by the same""")
