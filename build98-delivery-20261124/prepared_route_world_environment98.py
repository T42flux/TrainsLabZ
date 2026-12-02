"""Sample an installed route's declared diurnal keys without a compiled map-name entry."""

add("PreparedRouteWorldEnvironment98.cs")

edit("RouteCatalogues98.cs", '''        new("lightingProfiles", "lighting", 1, null, "simulator-lighting-profiles/2", false),''',
'''        new("lightingProfiles", "lighting", 1, null, "simulator-lighting-profiles/2", false),
        new(PreparedRouteWorldEnvironment98.Kind, "lighting", 1, null, PreparedRouteWorldEnvironment98.Schema, true),''')

edit("RouteCatalogues98.cs", '''        "lightingProfiles" => (NativeRouteContent111.LightingProfilesFile(map), DeclaredSha(map, kind)),''',
'''        "lightingProfiles" => (NativeRouteContent111.LightingProfilesFile(map), DeclaredSha(map, kind)),
        PreparedRouteWorldEnvironment98.Kind => (DeclaredFile(map, kind) ?? "", DeclaredSha(map, kind)),''')

edit("NativeWorldEnvironment111.cs", '''        if (!Routes.TryGetValue(mapId == "new-route" ? "outback-australia" : mapId, out var route)) // build97-fix1: template keeps the Outback world origin
            throw new InvalidDataException("No original world environment for route: " + mapId);
        float phase''',
'''        // The New Route template keeps the original Outback world origin.
        if (!Routes.TryGetValue(mapId == "new-route" ? "outback-australia" : mapId, out var route) &&
            (lightingKeys is null || latitude is null))
            throw new InvalidDataException("No original world environment for route: " + mapId);
        float phase''')

edit("NativeWorldEnvironment111.cs", '''        Bracket97f11(lightingKeys ?? route.Keys, phase, out var a, out var b, out float t);''',
'''        Bracket97f11(lightingKeys ?? route!.Keys, phase, out var a, out var b, out float t);''')

edit("NativeWorldEnvironment111.cs", '''        return new(phase, Color(1), Color(5), Direction(phase, latitude ?? route.Latitude), fog, density, night)''',
'''        return new(phase, Color(1), Color(5), Direction(phase, latitude ?? route!.Latitude), fog, density, night)''')

edit("NativeWorldEnvironment111.cs", '''    public static EnvironmentState Apply(string mapId, in EnvironmentState skyAdapter,
        NativeWorldSettings? settings)
    {
        var state = SampleLighting97f11(mapId, skyAdapter.TimeOfDayHours,
            settings?.RainValue ?? 0, settings?.SnowValue ?? 0, lightingKeys: settings?.LightingKeys97f11,
            latitude: settings?.AuthoredWorldOrigin98?.Latitude);''',
'''    public static EnvironmentState Apply(string mapId, in EnvironmentState skyAdapter,
        NativeWorldSettings? settings) => Apply(mapId, skyAdapter, settings, null);

    internal static EnvironmentState Apply(string mapId, in EnvironmentState skyAdapter,
        NativeWorldSettings? settings, PreparedRouteWorldEnvironment98? route)
    {
        var state = SampleLighting97f11(mapId, skyAdapter.TimeOfDayHours,
            settings?.RainValue ?? 0, settings?.SnowValue ?? 0, lightingKeys: settings?.LightingKeys97f11 ?? route?.Keys,
            latitude: settings?.AuthoredWorldOrigin98?.Latitude ?? route?.Latitude);''')

edit("Renderer.cs", '''    public void ConfigureWorldEnvironment111(string mapId, NativeWorldSettings? settings)
    {
        _worldEnvironmentMap111 = mapId;
        _worldEnvironmentSettings111 = settings;
        ApplyEnvironment(Environment);
    }''',
'''    internal PreparedRouteWorldEnvironment98? PreparedWorldEnvironment98 { get; private set; }

    public void ConfigureWorldEnvironment111(string mapId, NativeWorldSettings? settings)
        => ConfigureWorldEnvironment111(mapId, settings, _worldEnvironmentMap111 == mapId ? PreparedWorldEnvironment98 : null);

    internal void ConfigureWorldEnvironment111(SceneAssets assets, NativeWorldSettings? settings)
        => ConfigureWorldEnvironment111(assets.MapId, settings, PreparedRouteWorldEnvironment98.Read(assets));

    private void ConfigureWorldEnvironment111(string mapId, NativeWorldSettings? settings, PreparedRouteWorldEnvironment98? prepared)
    {
        _worldEnvironmentMap111 = mapId;
        _worldEnvironmentSettings111 = settings;
        PreparedWorldEnvironment98 = prepared;
        ApplyEnvironment(Environment);
    }''')

edit("Renderer.cs", '''            NativeWorldEnvironment111.Apply(_worldEnvironmentMap111, sampled, _worldEnvironmentSettings111);''',
'''            NativeWorldEnvironment111.Apply(_worldEnvironmentMap111, sampled, _worldEnvironmentSettings111, PreparedWorldEnvironment98);''')

edit("Renderer.cs", '''            ConfigureWorldEnvironment111(scene.Assets.MapId, settings);''',
'''            ConfigureWorldEnvironment111(scene.Assets, settings);''')

edit("Renderer.Weather113.cs", '''            lightingKeys: _worldEnvironmentSettings111?.LightingKeys97f11,
            latitude: _worldEnvironmentSettings111?.AuthoredWorldOrigin98?.Latitude);''',
'''            lightingKeys: _worldEnvironmentSettings111?.LightingKeys97f11 ?? PreparedWorldEnvironment98?.Keys,
            latitude: _worldEnvironmentSettings111?.AuthoredWorldOrigin98?.Latitude ?? PreparedWorldEnvironment98?.Latitude);''')

edit("TrainzLabWindow.Environment.cs", '''        _renderer?.ConfigureWorldEnvironment111(assets.MapId, _sim?.WorldSettings);''',
'''        _renderer?.ConfigureWorldEnvironment111(assets, _sim?.WorldSettings);''')

edit("TrainzLabWindow.SurveyorDialogs96.cs", '''        var lighting = new LightingEdit97f11(NativeWorldEnvironment111.CloneAuthoredKeys97f11(map), env.LightingKeys97f11,
            env.WaterColour97f11, _scene.Assets.Water?.Color.Xyz ?? Vector3.Zero);''',
'''        var ownedKeys = _renderer?.PreparedWorldEnvironment98?.Keys;
        var sourceKeys = ownedKeys?.Select(row => (float[])row.Clone()).ToArray() ?? NativeWorldEnvironment111.CloneAuthoredKeys97f11(map);
        var lighting = new LightingEdit97f11(sourceKeys, env.LightingKeys97f11,
            env.WaterColour97f11, _scene.Assets.Water?.Color.Xyz ?? Vector3.Zero);''')

edit("TrainzLabWindow.Environment97f10.cs", '''        try { sample = NativeWorldEnvironment111.SampleLighting97f11(map, hours, lightingKeys: dialog.Lighting97f11?.Keys); }''',
'''        try { sample = NativeWorldEnvironment111.SampleLighting97f11(map, hours, lightingKeys: dialog.Lighting97f11?.Keys,
            latitude: _renderer?.PreparedWorldEnvironment98?.Latitude); }''')
