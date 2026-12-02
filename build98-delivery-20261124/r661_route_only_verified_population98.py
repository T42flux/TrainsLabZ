"""Admit route-owned stock and unchanged turntable authority in a map-only Driver playtest."""

edit("SceneAssets.EditedDomains93.cs", '''    public NativeRemainingScenePlan93? NativeRemainingPlan93 {get;private set;}
    public SceneAssets WithEditedDomains93''', '''    public NativeRemainingScenePlan93? NativeRemainingPlan93 {get;private set;}

    internal bool HasVerifiedRouteOnlyPopulation98 => NativeRemainingPlan93 is { } plan &&
        !plan.Source.Hashes.ContainsKey("session/profile.dat") && plan.Vehicles.Consists.Count == Consists.Count;

    public SceneAssets WithEditedDomains93''')

edit("GslHost.RouteQuickDrive115.cs", '''        if(!IsInProcess83||_frameInFlight||CurrentSession is not null||!double.IsFinite(clock)||clock<0||
            assets.Consists.Count!=0||world.Trains.Count!=0||
            compiledSessions83''', '''        bool hasMapStock = assets.HasVerifiedRouteOnlyPopulation98 &&
            world.Trains.Sum(train => train.Vehicles.Count) == assets.NativeRemainingPlan93!.Vehicles.Members.Count;
        if(!IsInProcess83||_frameInFlight||CurrentSession is not null||!double.IsFinite(clock)||clock<0||
            !hasMapStock && (assets.Consists.Count!=0||world.Trains.Count!=0)||
            compiledSessions83''')

edit("NativeProductionVehicleInputs.RouteQuickDrive115.cs", '''        if(assets.Consists.Count!=0||assets.AuthoredSession is not null||assets.NativeVehicleInitialInputs is not null||
            RouteQuickDriveDomain115 is not null&&RouteQuickDriveDomain115!=identity)''', '''        if(assets.Consists.Count!=0&&!assets.HasVerifiedRouteOnlyPopulation98||
            assets.AuthoredSession is not null||assets.NativeVehicleInitialInputs is not null||
            RouteQuickDriveDomain115 is not null&&RouteQuickDriveDomain115!=identity)''')

edit("Turntable.cs", '''            if (assets.AuthoredRoute?.Sha256 != northbayTrack || offset != 340124 || row.GetProperty("recordId").GetUInt32() != 6539 ||''',
    '''            var edited = assets.NativeRemainingPlan93?.Source;
            bool hasOriginalTrack = assets.AuthoredRoute?.Sha256 == northbayTrack ||
                assets.HasVerifiedRouteOnlyPopulation98 && edited is not null &&
                edited.OriginalHashes["route/mapfile.trk"] == northbayTrack &&
                new[] { "route/mapfile.trk", "session/profile.trk", "route/mapfile.obs" }
                    .All(member => edited.OriginalHashes[member] == edited.Hashes[member]);
            if (!hasOriginalTrack || offset != 340124 || row.GetProperty("recordId").GetUInt32() != 6539 ||''')
