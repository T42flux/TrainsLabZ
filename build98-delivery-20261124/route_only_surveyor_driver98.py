"""Connect native map-only Surveyor saves to the Driver scene loader."""

add("TrainzLabWindow.RouteOnlyPlaytest98.cs")

edit("UserNativeEnvelopeAdmission93.cs", '''    private static void VerifySharedTrainStockPins98(string assets,''', '''    internal static void VerifySharedTrainStockPins98(string assets,''')

edit("NativeEditorHydrationContract93.cs", '''    private readonly string? constructedSourceHash;''', '''    private readonly string? constructedSourceHash;
    private readonly bool routeOnly98;''')
edit("NativeEditorHydrationContract93.cs", '''        IReadOnlyList<TrainzLab.Engine.Surveyor.EditorIntegration.SurveyorProfileJunctionEdit98>? points98=null)
    {
        if(trainAuthority is not null)''', '''        IReadOnlyList<TrainzLab.Engine.Surveyor.EditorIntegration.SurveyorProfileJunctionEdit98>? points98=null,
        bool routeOnly98=false)
    {
        this.routeOnly98 = routeOnly98;
        if (routeOnly98 && (original.ContainsKey("session/profile.dat") || current.ContainsKey("session/profile.dat") || points98 is { Count: > 0 }))
            throw new InvalidDataException("Map-only hydration cannot own a saved session population.");
        if(trainAuthority is not null)''')
edit("NativeEditorHydrationContract93.cs", '''            trainConstruction=new NativeEditorTrainHydration93(original["route/mapfile.trc"],original["session/profile.dat"],trainAuthority,current["route/mapfile.trc"],current["session/profile.dat"],installedStock,points98);
            trainConstruction.RequireNative(current["route/mapfile.trc"],current["session/profile.dat"]);
            var population=new NativeVehiclePopulation93(current);''', '''            byte[] originalProfile = routeOnly98 ? [] : original["session/profile.dat"];
            byte[] currentProfile = routeOnly98 ? [] : current["session/profile.dat"];
            trainConstruction=new NativeEditorTrainHydration93(original["route/mapfile.trc"],originalProfile,trainAuthority,current["route/mapfile.trc"],currentProfile,installedStock,points98,routeOnly98);
            trainConstruction.RequireNative(current["route/mapfile.trc"],currentProfile);
            var population=new NativeVehiclePopulation93(current,routeOnly98);''')
edit("NativeEditorHydrationContract93.cs", '''        var profile=new SurveyorProfileTrains20(original["session/profile.dat"]);
        var trainProfile=NativeProfileJunctions98.RequireAndStrip(original["session/profile.dat"],current["session/profile.dat"],points98);
        profile.ValidateSave(original["session/profile.dat"],trainProfile);
        var rows=new List<NativeVehicleLayerHydration93>();
        Project("route/mapfile.trc",original["route/mapfile.trc"],current["route/mapfile.trc"],route.Members,new SurveyorTrainLayers20(current["route/mapfile.trc"]).Members,rows);
        profile.RequireRetirementAuthority();var actualProfile=new SurveyorProfileTrains20(current["session/profile.dat"]);actualProfile.RequireRetirementAuthority();
        Project("session/profile.dat",original["session/profile.dat"],current["session/profile.dat"],profile.Members,actualProfile.Members,rows);''', '''        var rows=new List<NativeVehicleLayerHydration93>();
        Project("route/mapfile.trc",original["route/mapfile.trc"],current["route/mapfile.trc"],route.Members,new SurveyorTrainLayers20(current["route/mapfile.trc"]).Members,rows);
        if (!routeOnly98)
        {
            var profile=new SurveyorProfileTrains20(original["session/profile.dat"]);
            var trainProfile=NativeProfileJunctions98.RequireAndStrip(original["session/profile.dat"],current["session/profile.dat"],points98);
            profile.ValidateSave(original["session/profile.dat"],trainProfile);
            profile.RequireRetirementAuthority();
            var actualProfile=new SurveyorProfileTrains20(current["session/profile.dat"]);
            actualProfile.RequireRetirementAuthority();
            Project("session/profile.dat",original["session/profile.dat"],current["session/profile.dat"],profile.Members,actualProfile.Members,rows);
        }''')
edit("NativeEditorHydrationContract93.cs", '''        trainConstruction?.RequireNative(current["route/mapfile.trc"],current["session/profile.dat"]);''', '''        trainConstruction?.RequireNative(current["route/mapfile.trc"],routeOnly98 ? [] : current["session/profile.dat"]);''')

edit("NativeRemainingSourceInput93.cs", '''    public NativeEditorHydrationContract93 Hydration93 {get;}''', '''    public NativeEditorHydrationContract93 Hydration93 {get;}
    internal bool RouteOnly98 {get;}''')
edit("NativeRemainingSourceInput93.cs", '''        IReadOnlyList<TrainzLab.Engine.Surveyor.EditorIntegration.SurveyorStockJunctionMove98>? stockMoves=null)
    {''', '''        IReadOnlyList<TrainzLab.Engine.Surveyor.EditorIntegration.SurveyorStockJunctionMove98>? stockMoves=null,
        bool routeOnly98=false)
    {
        RouteOnly98 = routeOnly98;''')
edit("NativeRemainingSourceInput93.cs", '''        Source=new(baseline,current,map==NativeRouteContent111.NewRoute97f1);''', '''        Source=new(baseline,current,map==NativeRouteContent111.NewRoute97f1,routeOnly98);''')
edit("NativeRemainingSourceInput93.cs", '''        Hydration93=new NativeEditorHydrationContract93(original,Source.Capture(),trainAuthority,authenticatedStock,profilePoints98);
        static SurveyorNativeRoute Decode(IReadOnlyDictionary<string,byte[]> files)
        {var catalogue=new SurveyorNativeCatalog();catalogue.Admit(files["route/config.chump"]);catalogue.Admit(files["session/config.chump"]);return new(files,catalogue);}''', '''        Hydration93=new NativeEditorHydrationContract93(original,Source.Capture(),trainAuthority,authenticatedStock,profilePoints98,routeOnly98);
        SurveyorNativeRoute Decode(IReadOnlyDictionary<string,byte[]> files)
        {var catalogue=new SurveyorNativeCatalog();catalogue.Admit(files["route/config.chump"]);catalogue.Admit(files["session/config.chump"]);return new(files,catalogue,routeOnly98);}''')

edit("NativeEditedSnapshot93.cs", '''    {
        const string companion="port/surveyor-board-construction-v1.bin";
        RemainingDomains93=new(original,edited,allowNewBookmark98);''', '''        : this(original,edited,allowNewBookmark98,false) { }

    internal NativeEditedSnapshot93(IReadOnlyDictionary<string,byte[]> original,IReadOnlyDictionary<string,byte[]> edited,
        bool allowNewBookmark98,bool routeOnly98)
    {
        const string companion="port/surveyor-board-construction-v1.bin";
        RemainingDomains93=new(original,edited,allowNewBookmark98,routeOnly98);''')
edit("UserNativeTopologyInput93.cs", '''        Snapshot=new(original,current,mapId==NativeRouteContent111.NewRoute97f1);Composition=new(Snapshot.RouteTrack,Snapshot.SessionTrack);''', '''        Snapshot=new(original,current,mapId==NativeRouteContent111.NewRoute97f1,remaining?.RouteOnly98 == true);Composition=new(Snapshot.RouteTrack,Snapshot.SessionTrack);''')
edit("UserNativeTopologyInput93.cs", '''        var footprint = new UserTrackMetadataFootprint93(sceneRoot, map, pins, collectCurveOwners: Remaining93 is null);''', '''        var footprint = new UserTrackMetadataFootprint93(sceneRoot, map, pins, collectCurveOwners: Remaining93 is null,
            routeOnly98: Remaining93?.RouteOnly98 == true);''')
edit("UserTrackMetadataFootprint93.cs", '''        bool collectCurveOwners)
    {''', '''        bool collectCurveOwners, bool routeOnly98 = false)
    {''')
edit("UserTrackMetadataFootprint93.cs", '''            Verify("catalog/source_bridge_specs.json");
            using var sessions = Read(index);''', '''            Verify("catalog/source_bridge_specs.json");
            if (routeOnly98) return;
            using var sessions = Read(index);''')

edit("TrainzLabWindow.Surveyor96.cs", '''        if (_surveyorCurrentContent90 is { RouteOnly98: true })
        {
            _shellMessage = "Select an initialized Northbay session to start Driver.";
            return;
        }
        if (_svDriverPending96''', '''        if (_svDriverPending96''')
edit("TrainzLabWindow.Surveyor96.cs", '''            using var timing = new LoadTiming("Surveyor F2 save on owner thread");
            if (IsHighlandEditorCheckpoint98())''', '''            using var timing = new LoadTiming("Surveyor F2 save on owner thread");
            if (_surveyorCurrentContent90 is { RouteOnly98: true })
            {
                StartRouteOnlyPlaytest98();
                return;
            }
            if (IsHighlandEditorCheckpoint98())''')

edit("TrainzLabWindow.Shell.cs", '''    private void BeginShellLoadWithReview98(ShellSession session,UserSessionSaveIdentity93? publishedIdentity,
        BrowserRestorePage98? browserRestorePage,UserNativeEnvelopeResult93? f2Review)''', '''    private void BeginShellLoadWithReview98(ShellSession session,UserSessionSaveIdentity93? publishedIdentity,
        BrowserRestorePage98? browserRestorePage,UserNativeEnvelopeResult93? f2Review,
        Func<SceneAssets, SceneAssets>? routePlaytest98 = null)''')
edit("TrainzLabWindow.Shell.cs", '''                if(userPlan93 is not null)assets=userPlan93.PrepareTopologySource93(assets, closedGeometry);
                if(userPlan93?.Native.Track93''', '''                if(userPlan93 is not null)assets=userPlan93.PrepareTopologySource93(assets, closedGeometry);
                if (routePlaytest98 is not null) assets = routePlaytest98(assets);
                if(userPlan93?.Native.Track93''')

edit("TrainzLabWindow.AuthoredSessions.cs", '''            if (_browserPendingRestore is null && _scene.Assets.MapId == NorthbayFreeDrive98.MapId)
                _northbayStarterWorld98 = _sim;''', '''            if (_browserPendingRestore is null && _scene.Assets.MapId == NorthbayFreeDrive98.MapId && _sim.Trains.Count == 0)
                _northbayStarterWorld98 = _sim;''')
