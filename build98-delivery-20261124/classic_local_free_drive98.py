"""Register an explicitly prepared Classic map as a local Free Drive domain."""

add("ClassicLocalFreeDrive98.cs")
add("SceneAssets.ClassicLocalFreeDrive98.cs")

edit("ShellMenuModel.cs", '''    public int SessionCount;
''', '''    public int SessionCount;
    internal ClassicLocalFreeDrive98? ClassicFreeDrive98;
    internal string? ClassicFreeDriveRefusal98;
''')
edit("ShellMenuModel.cs", '''    public bool RouteQuickDrive115;
''', '''    public bool RouteQuickDrive115;
    internal string? ClassicFreeDriveSha98;
''')
edit("ShellMenuModel.cs", '''            string dir=Path.GetDirectoryName(path)!;
''', '''            string dir=Path.GetDirectoryName(path)!;
            try { route.ClassicFreeDrive98 = ClassicLocalFreeDrive98.Read(root, route.Id, path); }
            catch (Exception error) when (TrainzLab.Assets.PreparedLocalVehicleStore98.DataError(error))
            {
                route.ClassicFreeDriveRefusal98 = "Local Free Drive unavailable: " + error.Message;
                Console.WriteLine($"local-free-drive: {route.Id}: {error.Message}");
            }
''')
edit("ShellMenuModel.cs", '''        if (state is not null)
            LoadPartitionedProfileCaptures98(state);
''', '''        if (state is not null)
            LoadPartitionedProfileCaptures98(state);
        foreach (var route in Routes)
        {
            if (route.ClassicFreeDrive98 is not { } local) continue;
            var sessions = _sessions[route.Id];
            var session = local.Session(route.BrowserOrigin98);
            if (sessions.Any(row => row.Id == session.Id)) continue;
            sessions.Insert(0, session);
            route.State = "playable";
            route.SessionCount = sessions.Count;
        }
''')
edit("ShellMenuModel.cs", '''                nativeRoute.NativeDefaultsSha256!=NativeRouteQuickDriveIdentity115.NativeDefaultsCodeSha256)return null;
            return new(){Id="route-quickdrive:"+routeId,RouteId=routeId,Name="Quick Drive",SourceIdentity=route.SourceIdentity??"",
''', '''                nativeRoute.NativeDefaultsSha256!=NativeRouteQuickDriveIdentity115.NativeDefaultsCodeSha256)return null;
            if (identity.FileSha256.TryGetValue(ClassicLocalFreeDrive98.FileName, out string? sha))
                return route.ClassicFreeDrive98 is { } local && local.Sha256 == sha ? local.Session(route.BrowserOrigin98) : null;
            return new(){Id="route-quickdrive:"+routeId,RouteId=routeId,Name="Quick Drive",SourceIdentity=route.SourceIdentity??"",
''')

edit("AssetLoader.cs", '''        bool overlap = wantedMap == "rosworth-vale-sp2" && TrainzLab.Engine.RoutePreparation926.AllowPreparedGeometry97f11;
''', '''        var classicFreeDrive = routeQuickDrive115
            ? TrainzLab.Engine.ClassicLocalFreeDrive98.Read(assetsDir, wantedMap, Path.Combine(mapDir, "manifest.json"))
            : null;
        bool overlap = wantedMap == "rosworth-vale-sp2" && TrainzLab.Engine.RoutePreparation926.AllowPreparedGeometry97f11;
''')
edit("AssetLoader.cs", '''        if(routeQuickDrive115)scene.BindRouteQuickDrive115(exportedModels115);
''', '''        if(routeQuickDrive115)scene.BindRouteQuickDrive115(exportedModels115);
        scene.ClassicFreeDrive98 = classicFreeDrive;
''')

edit("TrainzLabWindow.RouteQuickDrive115.cs", '''        BeginShellLoad(RouteQuickDriveSession115(route));
''', '''        if (route.ClassicFreeDriveRefusal98 is { } refusal)
        {
            _shellMessage = refusal;
            return;
        }
        BeginShellLoad(route.ClassicFreeDrive98?.Session(route.BrowserOrigin98) ?? RouteQuickDriveSession115(route));
''')
edit("TrainzLabWindow.Shell.cs", '''                string? actualProfile93=userPlan93?.Row.Base.RuntimeSessionId??session.AuthoredProfileId;
''', '''                if (session.ClassicFreeDriveSha98 is { } localSha && assets.ClassicFreeDrive98?.Sha256 != localSha)
                    throw new InvalidDataException("The selected Local Free Drive preparation has changed.");
                string? actualProfile93=userPlan93?.Row.Base.RuntimeSessionId??session.AuthoredProfileId;
''')
edit("TrainzLabWindow.cs", '''        if (routeOnly is not null && (_scene.Assets.MapId == NativeRouteContent111.Rosworth ||
''', '''        if (routeOnly is not null && (_scene.Assets.ClassicFreeDrive98 is not null ||
            _scene.Assets.MapId == NativeRouteContent111.Rosworth ||
''')
edit("SessionSnapshot.cs", '''        if(assets.RouteQuickDrive115 is{}routeDefaults115)
''', '''        if (assets.ClassicFreeDrive98 is { } local)
            identity.FileSha256[ClassicLocalFreeDrive98.FileName] = local.Sha256;
        if(assets.RouteQuickDrive115 is{}routeDefaults115)
''')
