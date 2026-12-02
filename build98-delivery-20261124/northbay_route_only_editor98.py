"""Admit the source-backed Northbay map in the normal Edit Route and reopen paths."""

for supplier_name in ("northbay_route_only_bundle98.py", "northbay_route_only_train_owners98.py", "northbay_route_only_session98.py"):
    supplier = patch_path.with_name(supplier_name)
    exec(compile(supplier.read_text(encoding="utf-8"), str(supplier), "exec"))

edit("TrainzLabWindow.SurveyorEditor90.cs",
    "SurveyorRecoveryMetadata93? Recovery93=null,string? OriginalBundle28=null);",
    "SurveyorRecoveryMetadata93? Recovery93=null,string? OriginalBundle28=null,bool RouteOnly98=false);")
edit("TrainzLabWindow.SurveyorEditor90.cs",
    "        return routeBrowser && selected is { RouteQuickDrive115: true }",
    """        if (routeBrowser && selected?.RouteId == SurveyorNorthbayRouteOnly98.Map &&
            File.Exists(SurveyorMember90(_options.AssetsDir, "maps/" + selected.RouteId + "/" + SurveyorNorthbayRouteOnly98.Descriptor)))
            return SurveyorNorthbayRouteOnly98.Create();
        return routeBrowser && selected is { RouteQuickDrive115: true }""")
edit("TrainzLabWindow.SurveyorEditor90.cs",
    "        string descriptor=Path.Combine(map,NativeRouteContent111.EditorDescriptor97f11(session.RouteId,session.AuthoredProfileId));",
    """        bool routeOnly98 = SurveyorNorthbayRouteOnly98.Matches(session);
        string descriptor=SurveyorMember90(map,routeOnly98 ? SurveyorNorthbayRouteOnly98.Descriptor :
            NativeRouteContent111.EditorDescriptor97f11(session.RouteId,session.AuthoredProfileId));""")
edit("TrainzLabWindow.SurveyorEditor90.cs",
    "        var profile=profiles[0];\n        var pins = ReadSurveyorDescriptorPins98",
    """        var profile=profiles[0];
        if (routeOnly98 && (!root.GetProperty("routeOnly98").GetBoolean() ||
            profile.GetProperty("runtimeSessionId").GetString() != SurveyorNorthbayRouteOnly98.Runtime ||
            profile.GetProperty("profileSha256").GetString() != SurveyorNorthbayRouteOnly98.EvidenceSha))
            throw new InvalidDataException("Northbay's map-only working source differs from the retained route context.");
        var pins = ReadSurveyorDescriptorPins98""")
edit("TrainzLabWindow.SurveyorEditor90.cs",
    '''"session/profile.trk","session/profile.lyr","session/profile.dat"};
        foreach(string member in required)''',
    '''"session/profile.trk","session/profile.lyr"};
        required = required.Append(routeOnly98 ? "session/profile.rlr" : "session/profile.dat").ToArray();
        foreach(string member in required)''')
edit("TrainzLabWindow.SurveyorEditor90.cs",
    '''        string sceneAssets=assets;
        if(root.TryGetProperty("sceneAssetsRoot",out var contextField))''',
    '''        string sceneProfile = SurveyorMember90(bundle,"session/profile.dat");
        if (routeOnly98)
        {
            if (File.Exists(sceneProfile)) throw new InvalidDataException("Map-only Surveyor cannot open a session DAT.");
            sceneProfile = Required(root, "routeOnlyEvidence98");
            string pointSource = Required(root, "routeOnlyPoints98");
            if (pins[sceneProfile] != SurveyorNorthbayRouteOnly98.EvidenceSha ||
                pins[pointSource] != SurveyorNorthbayRouteOnly98.PointsSha)
                throw new InvalidDataException("The Northbay map-only source or original point evidence differs.");
        }
        string sceneAssets=assets;
        if(root.TryGetProperty("sceneAssetsRoot",out var contextField))''')
edit("TrainzLabWindow.SurveyorEditor90.cs", "SurveyorEditorContent.LoadBundle(bundle).Bundle",
    "SurveyorEditorContent.LoadBundle(bundle,routeOnly98).Bundle")
edit("TrainzLabWindow.SurveyorEditor90.cs",
    '''Required(root,"assembly"),SurveyorMember90(bundle,"session/profile.dat"),sceneAssets''',
    '''Required(root,"assembly"),sceneProfile,sceneAssets''')
edit("TrainzLabWindow.SurveyorEditor90.cs", "OriginalBundle28:bundle);",
    "OriginalBundle28:bundle,RouteOnly98:routeOnly98);")
edit("TrainzLabWindow.SurveyorEditor90.cs", "var loaded=SurveyorEditorContent.LoadBundle(content.Bundle);",
    "var loaded=SurveyorEditorContent.LoadBundle(content.Bundle,content.RouteOnly98);")
edit("TrainzLabWindow.SurveyorEditor90.cs", "!content.SessionScope,true,content.VerifiedPackagedOriginal22",
    "!content.SessionScope,!content.RouteOnly98,content.VerifiedPackagedOriginal22")
edit("TrainzLabWindow.SurveyorEditor90.cs",
    '''File.ReadAllBytes(SurveyorMember90(content.OriginalBundle28??content.Bundle,"session/profile.dat")),''',
    '''content.RouteOnly98 ? null : File.ReadAllBytes(SurveyorMember90(content.OriginalBundle28??content.Bundle,"session/profile.dat")),''')
edit("TrainzLabWindow.SurveyorEditor90.cs",
    "            visibility=new SurveyorTrainVisibility90(_scene,editor,File.ReadAllBytes(content.SceneProfile));",
    """            visibility=new SurveyorTrainVisibility90(_scene,editor,content.RouteOnly98
                ? Array.Empty<byte>() : File.ReadAllBytes(content.SceneProfile));""")

edit("TrainzLabWindow.SurveyorSavedContext22.cs", "var loaded=SurveyorEditorContent.LoadBundle(nativeDirectory93);",
    """bool routeOnly98=SurveyorNorthbayRouteOnly98.Matches(authoring93);
        var loaded=SurveyorEditorContent.LoadBundle(nativeDirectory93,routeOnly98);""")
edit("TrainzLabWindow.SurveyorSavedContext22.cs",
    "        if (candidates.Length == 0 && PackagedFreshSession98(context[0])",
    """        if (routeOnly98)
        {
            if (context[0] != SurveyorNorthbayRouteOnly98.Map || context[1] != SurveyorNorthbayRouteOnly98.Context ||
                context[2] != SurveyorNorthbayRouteOnly98.EvidenceSha || sessionScope == true ||
                authoring93!.RuleGraph is not null || authoring93.Rules.Length != 0 ||
                authoring93.ProfileJunctions98 is { Length: > 0 })
                throw new InvalidDataException("Saved Northbay route-only context differs from its route and working layers.");
            candidates = [SurveyorNorthbayRouteOnly98.Create()];
        }
        if (candidates.Length == 0 && PackagedFreshSession98(context[0])""")
edit("TrainzLabWindow.SurveyorSavedContext22.cs",
    '''        byte[] sourceProfile=File.ReadAllBytes(original.SceneProfile),desiredProfile=files["session/profile.dat"];''',
    '''        byte[] sourceProfile=routeOnly98 ? Array.Empty<byte>() : File.ReadAllBytes(original.SceneProfile);
        byte[] desiredProfile=routeOnly98 ? Array.Empty<byte>() : files["session/profile.dat"];''')
edit("TrainzLabWindow.SurveyorSavedContext22.cs",
    "UserSessionSourceCoordinator93.StateRoot(_options.StateDir)),profilePoints98);",
    "UserSessionSourceCoordinator93.StateRoot(_options.StateDir)),profilePoints98,routeOnly98);")
edit("TrainzLabWindow.SurveyorSavedContext22.cs",
    "            var sourceTrains=new SurveyorProfileTrains20(sourceProfile);",
    """            if (routeOnly98 && !files["route/mapfile.trc"].AsSpan().SequenceEqual(File.ReadAllBytes(Path.Combine(original.Bundle,"route","mapfile.trc"))))
                throw new InvalidDataException("Saved Northbay route trains need their original construction proof.");
            var sourceTrains=new SurveyorProfileTrains20(sourceProfile,routeOnly98);""")
edit("TrainzLabWindow.SurveyorSavedContext22.cs",
    "bool scope=sessionScope??_surveyorCurrentContent90?.SessionScope??false;",
    "bool scope=!routeOnly98 && (sessionScope??_surveyorCurrentContent90?.SessionScope??false);")
edit("TrainzLabWindow.SurveyorSavedContext22.cs",
    "            else _=SurveyorTrainVisibility90.BindSourceFrames90(scene.Assets,sourceProfile,desiredProfile);",
    "            else if (!routeOnly98) _=SurveyorTrainVisibility90.BindSourceFrames90(scene.Assets,sourceProfile,desiredProfile);")
