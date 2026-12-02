"""Use prepared route-owned authored profile catalogues through ordinary Sessions."""

edit("RouteCatalogues98.cs", '''        new("classicScenerySupplement", "catalog", 1, null, "trainzlab-classic-scenery-supplement/1", true),
''', '''        new("classicScenerySupplement", "catalog", 1, null, "trainzlab-classic-scenery-supplement/1", true),
        new("authoredSessions", "catalog", 1, "routes", "original-authored-sessions/1", true),
        new("authoredSessionPlacements", "catalog", 1, null, "original-authored-session-placements/1", true),
        new("authoredSessionPrograms", "catalog/m5", 2, null, "avd-m5-compiled-sessions/1", true),
''')

edit("RouteCatalogues98.cs", '''    public static Declaration? Find(string map) => active.TryGetValue(map, out var value) ? value.Declaration : null;
''', '''    public static Declaration? Find(string map) => active.TryGetValue(map, out var value) ? value.Declaration : null;

    internal sealed record AuthoredProfileFiles98(string Inventory, string Placements, string Programs);

    internal static AuthoredProfileFiles98? AuthoredProfiles98(string assetsDir, string map)
    {
        string assets = Path.GetFullPath(assetsDir);
        string directory = Path.Combine(assets, "maps", map);
        var declaration = active.TryGetValue(map, out var cached) && string.Equals(directory, cached.Directory, PathComparison)
            ? cached.Declaration : Register(assets, map);
        if (declaration is null) return null;
        var entries = declaration.Catalogues;
        string? File(string kind) => entries.TryGetValue(kind, out var entry) ? Path.Combine(directory, entry.File) : null;
        string? inventory = File("authoredSessions");
        string? placements = File("authoredSessionPlacements");
        string? programs = File("authoredSessionPrograms");
        if (inventory is null && placements is null && programs is null) return null;
        if (inventory is null || placements is null || programs is null)
            throw new InvalidDataException("A route's authored profiles require their inventory, placement index and compiled programs together.");
        return new(inventory, placements, programs);
    }

    internal static void RequireAuthoredProfileMember98(string map, string relative)
    {
        if (!SafeRelative(relative) || !relative.StartsWith("maps/" + map + "/", StringComparison.Ordinal))
            throw new InvalidDataException("An imported authored profile references content outside its own route: " + relative);
    }
''')

edit("NativeRouteContent111.cs", '''    internal static string EditorPlacementIndex97f11(string map) => map == Rosworth
        ? "maps/rosworth-vale-sp2/surveyor/default-session/index.json" : "catalog/authored_session_placements.json";
''', '''    internal static string EditorPlacementIndex97f11(string map) => map == Rosworth
        ? "maps/rosworth-vale-sp2/surveyor/default-session/index.json" : "catalog/authored_session_placements.json";

    internal static string AuthoredPlacementPath98(string assets, string map, string? profile = null) =>
        (!IsFreshSession98(map, profile) ? RouteCatalogues98.AuthoredProfiles98(assets, map)?.Placements : null) ??
        System.IO.Path.Combine(assets, EditorPlacementIndex97f11(map, profile));

    internal static string AuthoredProgramPath98(string assets, string map, string? profile = null) =>
        (!IsFreshSession98(map, profile) ? RouteCatalogues98.AuthoredProfiles98(assets, map)?.Programs : null) ??
        System.IO.Path.Combine(assets, "catalog", "m5", SessionFile(map, profile));
''')

edit("ShellMenuModel.cs", '''        if(!File.Exists(path)||!File.Exists(placementsPath))return;
        using var source=JsonDocument.Parse(File.ReadAllBytes(path));using var placements=JsonDocument.Parse(File.ReadAllBytes(placementsPath));
        if(Text(source.RootElement,"schema")!="original-authored-sessions/1"||Text(placements.RootElement,"schema")!="original-authored-session-placements/1")
            throw new InvalidDataException("Unknown original session inventory.");
''', '''        bool hasStock = File.Exists(path) && File.Exists(placementsPath);
        using var stockInventory = hasStock ? JsonDocument.Parse(File.ReadAllBytes(path)) : null;
        using var stockPlacements = hasStock ? JsonDocument.Parse(File.ReadAllBytes(placementsPath)) : null;
        if (hasStock) RequireAuthoredCatalogues98(stockInventory!, stockPlacements!);
''')

edit("ShellMenuModel.cs", '''        var compiled=File.Exists(compiledPath)?CompiledSessionCatalog83.Load(compiledPath):null;
        foreach(var route in Routes)
        {
            if(!source.RootElement.GetProperty("routes").TryGetProperty(route.Id,out var entries))continue;
            var available=placements.RootElement.GetProperty("profiles").EnumerateArray().Where(p=>Text(p,"mapId")==route.Id).Select(p=>Text(p,"id")).ToHashSet(StringComparer.Ordinal);
            foreach(var profile in placements.RootElement.GetProperty("profiles").EnumerateArray().Where(p=>Text(p,"mapId")==route.Id))
''', '''        var stockPrograms = hasStock && File.Exists(compiledPath) ? CompiledSessionCatalog83.Load(compiledPath) : null;
        foreach (var route in Routes)
        {
            RouteCatalogues98.AuthoredProfileFiles98? declared;
            try
            {
                declared = RouteCatalogues98.AuthoredProfiles98(root, route.Id);
                if (declared is not null)
                {
                    using var localInventory = JsonDocument.Parse(File.ReadAllBytes(declared.Inventory));
                    using var localPlacements = JsonDocument.Parse(File.ReadAllBytes(declared.Placements));
                    var localPrograms = CompiledSessionCatalog83.Load(declared.Programs);
                    RequireAuthoredCatalogues98(localInventory, localPlacements);
                    RequireOwnedAuthoredProfiles98(route, localInventory, localPlacements, localPrograms);
                    AddAuthoredSessions98(root, origins, route, localInventory, localPlacements, localPrograms, true);
                }
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException or
                                          InvalidDataException or InvalidOperationException or ArgumentException or KeyNotFoundException)
            {
                Console.Error.WriteLine($"authored-session-catalogues: {route.Id}: {error.Message}");
                continue;
            }
            if (declared is null && hasStock)
                AddAuthoredSessions98(root, origins, route, stockInventory!, stockPlacements!, stockPrograms, false);
        }
    }

    private static void RequireAuthoredCatalogues98(JsonDocument inventory, JsonDocument placements)
    {
        if (Text(inventory.RootElement, "schema") != "original-authored-sessions/1" ||
            Text(placements.RootElement, "schema") != "original-authored-session-placements/1")
            throw new InvalidDataException("Unknown original session inventory.");
    }

    private static void RequireOwnedAuthoredProfiles98(ShellRoute route, JsonDocument inventory,
        JsonDocument placements, CompiledSessionCatalog83 programs)
    {
        var routes = inventory.RootElement.GetProperty("routes").EnumerateObject().ToArray();
        if (routes.Length != 1 || routes[0].Name != route.Id)
            throw new InvalidDataException("An imported authored session inventory may name only its own route.");
        var rows = routes[0].Value.GetProperty("sessions").EnumerateArray().ToDictionary(row => Text(row, "id"), StringComparer.Ordinal);
        var population = placements.RootElement.GetProperty("profiles").EnumerateArray().ToDictionary(row => Text(row, "id"), StringComparer.Ordinal);
        foreach (var row in population.Values)
        {
            if (Text(row, "mapId") != route.Id || !rows.TryGetValue(Text(row, "id"), out var owner) ||
                Text(owner, "kuid") != Text(row, "kuid"))
                throw new InvalidDataException("An imported placement index contains a different authored profile or route.");
            RouteCatalogues98.RequireAuthoredProfileMember98(route.Id, Text(row, "placementPath"));
            RouteCatalogues98.RequireAuthoredProfileMember98(route.Id, Text(row, "inputsPath"));
        }
        foreach (var program in programs.Sessions)
        {
            if (program.Route != route.Id || program.RouteKuid != route.SourceIdentity ||
                !population.TryGetValue(program.SessionId, out var source) ||
                program.Kuid != Text(source, "kuid") || program.SourceSha256 != Text(source, "sourceSha256"))
                throw new InvalidDataException("An imported compiled program contains a different authored profile or route.");
            RouteCatalogues98.RequireAuthoredProfileMember98(route.Id, program.DataPath);
        }
    }

    private void AddAuthoredSessions98(string root, BrowserAssetOrigins98 origins, ShellRoute route,
        JsonDocument source, JsonDocument placements, CompiledSessionCatalog83? compiled, bool declared)
    {
            if(!source.RootElement.GetProperty("routes").TryGetProperty(route.Id,out var entries))return;
            var profiles=placements.RootElement.GetProperty("profiles").EnumerateArray().Where(p=>Text(p,"mapId")==route.Id).ToArray();
            var available=profiles.Select(p=>Text(p,"id")).ToHashSet(StringComparer.Ordinal);
            foreach(var profile in profiles)
''')

edit("ShellMenuModel.cs", '''                bool active=free||Text(row,"runtimeSupport")=="implemented"||compiledSessionsRequested||directProfile;''',
'''                bool active = directProfile || !declared && (free || Text(row, "runtimeSupport") == "implemented" || compiledSessionsRequested);''')

edit("ShellMenuModel.cs", '''            if(sessions.Count>0){_sessions[route.Id]=sessions;route.SessionCount=sessions.Count;}
        }
    }
    public ShellSession? ForSavedSession''', '''            if(sessions.Count>0){_sessions[route.Id]=sessions;route.SessionCount=sessions.Count;}
    }
    public ShellSession? ForSavedSession''')

edit("AuthoredSessionPopulation.cs", '''        string index = fresh
            ? Path.Combine(assets.AssetsDir, NativeRouteContent111.EditorPlacementIndex97f11(assets.MapId, sessionId))
            : assets.MapId == NativeRouteContent111.Rosworth && sessionId == "970000-3"
            ? Path.Combine(assets.AssetsDir, NativeRouteContent111.EditorPlacementIndex97f11(assets.MapId))
            : Path.Combine(assets.AssetsDir,"catalog","authored_session_placements.json");''',
'''        var declared = fresh ? null : RouteCatalogues98.AuthoredProfiles98(assets.AssetsDir, assets.MapId);
        string index = declared?.Placements ?? (fresh || assets.MapId == NativeRouteContent111.Rosworth && sessionId == "970000-3"
            ? Path.Combine(assets.AssetsDir, NativeRouteContent111.EditorPlacementIndex97f11(assets.MapId, sessionId))
            : Path.Combine(assets.AssetsDir, "catalog", "authored_session_placements.json"));''')

edit("AuthoredSessionPopulation.cs", '''        string placementPath=Inside(assets.AssetsDir,Text("placementPath")),inputsPath=Inside(assets.AssetsDir,Text("inputsPath"));''',
'''        if (declared is not null)
        {
            RouteCatalogues98.RequireAuthoredProfileMember98(assets.MapId, Text("placementPath"));
            RouteCatalogues98.RequireAuthoredProfileMember98(assets.MapId, Text("inputsPath"));
        }
        string placementPath=Inside(assets.AssetsDir,Text("placementPath")),inputsPath=Inside(assets.AssetsDir,Text("inputsPath"));''')

edit("GslHost.CompiledSessions83.cs", '''        return Path.GetFullPath(Path.Combine(compiledSignalMapDir83, "..", "..", "catalog", "m5",
            NativeRouteContent111.SessionFile(route, profile)));''',
'''        string assets = Path.GetFullPath(Path.Combine(compiledSignalMapDir83, "..", ".."));
        return RouteQuickDrive115 is null ? NativeRouteContent111.AuthoredProgramPath98(assets, route, profile) :
            Path.Combine(assets, "catalog", "m5", NativeRouteContent111.SessionFile(route, profile));''')

edit("GslHost.CompiledSessionConditions83.cs", '''        using var catalog=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(root,"catalog","authored_session_placements.json")));''',
'''        string map = Path.GetFileName(Path.TrimEndingDirectorySeparator(compiledSignalMapDir83));
        string index = RouteCatalogues98.AuthoredProfiles98(root, map)?.Placements ??
            Path.Combine(root, "catalog", "authored_session_placements.json");
        using var catalog=JsonDocument.Parse(File.ReadAllBytes(index));''')

edit("UserNativeEnvelopeAdmission93.cs", '''            using var selections=JsonDocument.Parse(Pinned(Member(scene, NativeRouteContent111.EditorPlacementIndex97f11(basis.RuntimeRouteId,basis.RuntimeSessionId)), 8*1024*1024));''',
'''            string placementIndex = NativeRouteContent111.AuthoredPlacementPath98(scene, basis.RuntimeRouteId, basis.RuntimeSessionId);
            using var selections=JsonDocument.Parse(Pinned(placementIndex, 8*1024*1024));''')

edit("UserTrackMetadataFootprint93.cs", '''        string index = NativeRouteContent111.EditorPlacementIndex97f11(map);''',
'''        string index = Path.GetRelativePath(assets, NativeRouteContent111.AuthoredPlacementPath98(assets, map)).Replace('\\\\', '/');''')

edit("UserSessionSourceCoordinator93.cs", '''        =>Path.Combine(assets,"catalog","m5",NativeRouteContent111.SessionFile(route,profile));''',
'''        =>NativeRouteContent111.AuthoredProgramPath98(assets,route,profile);''')

edit("UserSessionSourceCoordinator93.cs", '''        byte[] cat=ReadOriginalMember(assets,"catalog/m5/"+NativeRouteContent111.SessionFile(basis.RuntimeRouteId,basis.RuntimeSessionId),32*1024*1024);''',
'''        byte[] cat=Read(CataloguePath(assets,basis.RuntimeRouteId,basis.RuntimeSessionId),32*1024*1024);''')

edit("SurveyorEditorSession.Authoring93.cs", '''        string preferredCatalogue = NativeRouteContent111.SessionFile(scene.Assets.MapId, runtimeSession);
        foreach (string name in new[] { preferredCatalogue, "compiled-sessions.json" }.Distinct(StringComparer.Ordinal))
        {
            string path=Path.Combine(scene.Assets.AssetsDir,"catalog","m5",name);if(!File.Exists(path))continue;''',
'''        string assets = scene.Assets.AssetsDir;
        string preferredCatalogue = NativeRouteContent111.AuthoredProgramPath98(assets, scene.Assets.MapId, runtimeSession);
        var declared = RouteCatalogues98.AuthoredProfiles98(assets, scene.Assets.MapId);
        string[] catalogues = declared is null ? [preferredCatalogue, Path.Combine(assets, "catalog", "m5", "compiled-sessions.json")] : [preferredCatalogue];
        foreach (string path in catalogues.Distinct(StringComparer.Ordinal))
        {
            if(!File.Exists(path))continue;''')

edit("PreparedRuntimeScenes98.cs", '''    public static string Resolve(string stock, string? state)
''', '''    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, string> ResolvedViews98 =
        new(OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);

    internal static bool OwnsResolvedView98(string state, string assets)
    {
        string candidate = Path.TrimEndingDirectorySeparator(Path.GetFullPath(assets));
        string store = Path.GetFullPath(Store98(state));
        return ResolvedViews98.TryGetValue(candidate, out string? owner) &&
            string.Equals(owner, store, OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal);
    }

    public static string Resolve(string stock, string? state)
''')

edit("PreparedRuntimeScenes98.cs", '''            return ResolveLocked(stock, inbox, store);''', '''            string view = ResolveLocked(stock, inbox, store);
            string fullView = Path.TrimEndingDirectorySeparator(Path.GetFullPath(view));
            if (!string.Equals(fullView, Path.TrimEndingDirectorySeparator(Path.GetFullPath(stock)),
                OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal))
                ResolvedViews98[fullView] = Path.GetFullPath(store);
            return view;''')

edit("UserSessionRegistry93.cs", '''        if(Within(originalRoot,state)||Within(state,originalRoot)||!Within(originalRoot,cataloguePath)||
            state.Contains(".tzarc",StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Registry requires a separate actual user-state root.");''',
'''        bool resolvedView = PreparedRuntimeScenes98.OwnsResolvedView98(state, originalRoot);
        if(Within(originalRoot,state)||Within(state,originalRoot)&&!resolvedView||!Within(originalRoot,cataloguePath)||
            Within(Root,originalRoot)||Within(originalRoot,Root)||
            state.Contains(".tzarc",StringComparison.OrdinalIgnoreCase))throw new InvalidDataException("Registry requires a separate actual user-state root.");''')
