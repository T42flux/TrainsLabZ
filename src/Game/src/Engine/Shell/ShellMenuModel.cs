using System.Text.Json;
namespace TrainzLab.Engine;
public sealed class ShellRoute
{
    public string Id = "", Name = "", RegisteredPath = "", State = "preview", Thumb = "";
    public string? Reason, SourceIdentity;
    internal BrowserAssetOrigin98 BrowserOrigin98;
    public int SessionCount;
    internal ClassicLocalFreeDrive98? ClassicFreeDrive98;
    internal string? ClassicFreeDriveRefusal98;
    public bool Hidden97f1;            // build97-fix1: the blank New Route template (not listed)
    public string? UserRouteName97f1;  // build97-fix1: a player's own route published on the template
    public string? Region97f1;
    internal string? EditedDescription97f11;
    internal string? EditedScale97f11;
    internal string? EditedUnits97f11;
    internal string? EditedThumbnail97f11;
}
public sealed class ShellSession
{
    public string Id = "", RouteId = "", Name = "", SourceIdentity = "", State = "unavailable", Description = "", Kind = "";
    public string? Reason, RulesDetail;
    internal BrowserAssetOrigin98 BrowserOrigin98;
    public int TrainCount, VehicleCount, RuleCount, UnresolvedRules;
    public string? AuthoredProfileId;
    public bool RouteQuickDrive115;
    internal string? ClassicFreeDriveSha98;
    public bool IsTutorial121;
}
/// <summary>Reads registered manifests and exported sessions. Driving a
/// sandbox does not imply that its authored scenario rules are running.</summary>
public sealed class ShellMenuModel
{
    public List<ShellRoute> Routes { get; } = new();
    private readonly Dictionary<string, List<ShellSession>> _sessions = new();
    private readonly Dictionary<string,List<ShellSession>> _legacySessions=new();
    private readonly Dictionary<string,(string Placement,string PlacementSha,string Inputs,string InputsSha)> _profileFiles=new();
    private static string Text(JsonElement e, string key, string fallback = "")
        => e.TryGetProperty(key, out var p) && p.ValueKind == JsonValueKind.String ? p.GetString() ?? fallback : fallback;
    public ShellMenuModel(string assetsDir) : this(assetsDir, null) { }

    internal ShellMenuModel(string assetsDir, string? state)
    {
        string root = Path.GetFullPath(assetsDir);
        var origins = new BrowserAssetOrigins98(root);
        using var manifest = JsonDocument.Parse(File.ReadAllText(Path.Combine(root,"manifest.json")));
        foreach (var entry in manifest.RootElement.GetProperty("maps").EnumerateArray())
        {
            var route = new ShellRoute { Id=Text(entry,"id"), RegisteredPath=Text(entry,"path") };
            Routes.Add(route);
            var sessions = new List<ShellSession>(); _sessions[route.Id]=sessions;
            string path=Path.GetFullPath(Path.Combine(root,route.RegisteredPath));
            if (!path.StartsWith(root+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("Registered map escapes assets directory");
            if (!File.Exists(path)) { route.Name=route.Id; route.State="unavailable"; route.Reason="Map files are missing."; continue; }
            using var map=JsonDocument.Parse(File.ReadAllText(path));
            route.Name=Text(map.RootElement,"name",route.Id);
            route.Hidden97f1=map.RootElement.TryGetProperty("template97f1",out var template97f1)&&template97f1.ValueKind==JsonValueKind.True;
            route.SourceIdentity=map.RootElement.TryGetProperty("sourceRoute",out var routeSource) && routeSource.ValueKind==JsonValueKind.Object ? Text(routeSource,"kuid") : Text(map.RootElement,"sourceRoute");
            route.BrowserOrigin98 = origins.InstalledRoute(route.Id, route.SourceIdentity);
            string dir=Path.GetDirectoryName(path)!;
            try { route.ClassicFreeDrive98 = ClassicLocalFreeDrive98.Read(root, route.Id, path); }
            catch (Exception error) when (TrainzLab.Assets.PreparedLocalVehicleStore98.DataError(error))
            {
                route.ClassicFreeDriveRefusal98 = "Local Free Drive unavailable: " + error.Message;
                Console.WriteLine($"local-free-drive: {route.Id}: {error.Message}");
            }
            string source=Path.Combine(dir,"source_session.json");
            if (File.Exists(source))
            {
                using var profile=JsonDocument.Parse(File.ReadAllText(source));
                var p=profile.RootElement;
                var session=new ShellSession { Id=route.Id+"-sandbox",RouteId=route.Id, Name="Free drive",
                    SourceIdentity=Text(map.RootElement,"sourceSession","Exported session"), State="playable",Kind="local-sandbox",
                    Description="Drive the exported trains. Authored objectives are not running." };
                if (p.TryGetProperty("trains",out var trains))
                { session.TrainCount=trains.GetArrayLength(); foreach (var train in trains.EnumerateArray()) if(train.TryGetProperty("vehicles",out var vehicles)) session.VehicleCount+=vehicles.GetArrayLength(); }
                if(p.TryGetProperty("semantics",out var sem)&&sem.TryGetProperty("rules",out var rules))
                {
                    session.RuleCount=rules.GetArrayLength();
                    session.UnresolvedRules=rules.EnumerateArray().Count(r=>!r.TryGetProperty("resolved",out var resolved)||resolved.ValueKind!=JsonValueKind.Object);
                    session.RulesDetail=$"{session.RuleCount} authored rules; {session.UnresolvedRules} unresolved assets. Scenario execution unavailable.";
                }
                string metadata=Path.Combine(dir,"session_catalog.json");
                if(File.Exists(metadata))
                {
                    using var catalog=JsonDocument.Parse(File.ReadAllText(metadata));
                    if(Text(catalog.RootElement,"schema")!="route-session-catalog/1") throw new InvalidDataException("Unsupported session catalog");
                    session.Name=Text(catalog.RootElement,"primaryName","Free drive")+" (free driving)";
                    session.SourceIdentity=Text(catalog.RootElement,"primaryKuid",session.SourceIdentity);
                }
                sessions.Add(session); route.State="playable-sandbox";
            }
            else if (map.RootElement.TryGetProperty("routePreparationOnly98", out var preparation) &&
                preparation.ValueKind == JsonValueKind.True &&
                (route.Id, route.SourceIdentity) is
                    (NorthbayFreeDrive98.MapId, NorthbayFreeDrive98.MapKuid) or
                    (HighlandProfile4Placement98.Map, HighlandProfile4Placement98.RouteKuid))
            {
                sessions.Add(new ShellSession
                {
                    Id = "route-quickdrive:" + route.Id,
                    RouteId = route.Id,
                    Name = "Free Drive",
                    SourceIdentity = route.SourceIdentity!,
                    State = "playable",
                    Kind = "native-route-quickdrive",
                    RouteQuickDrive115 = true,
                    Description = "Explore the route and drive its available trains.",
                });
                route.State = "playable";
            }
            else sessions.Add(new ShellSession {Id=route.Id+"-preview",RouteId=route.Id, Name="Explore route",SourceIdentity="Viewer placement export",State="preview",Kind="local-preview", Description="Explore the route and drive its available trains. No authored objectives."});
            route.SessionCount=sessions.Count;
            string coverage=Path.Combine(dir,"import_coverage.json");
            if(File.Exists(coverage))
            {
                using var audit=JsonDocument.Parse(File.ReadAllText(coverage));
                if(Text(audit.RootElement,"status")=="preview-incomplete")
                    route.Reason="Available for free driving; some imported features are incomplete.";
            }
        }
        foreach (var pair in _sessions)
        {
            foreach (var session in pair.Value)
                session.BrowserOrigin98 = origins.Installed(session.SourceIdentity);
            _legacySessions[pair.Key] = new(pair.Value);
        }
        LoadAuthoredSessions(root, origins);
        LoadHighlandEditorProfile98(root, origins);
        var rosworth=Routes.SingleOrDefault(r=>r.Id==NativeRouteContent111.Rosworth);
        if(rosworth is not null)
        {
            _sessions[rosworth.Id]=[new(){Id=RosworthFreeDrive922.SessionId,RouteId=rosworth.Id,
                Name="Free Drive",SourceIdentity=rosworth.SourceIdentity??"",State="playable",
                Kind="port-free-drive",RouteQuickDrive115=true,TrainCount=3,VehicleCount=3,RuleCount=5,
                BrowserOrigin98 = BrowserAssetOrigin98.BuiltInOrPayware,
                Description="Explore Rosworth Vale with the BR Deltic and both BR Class 47 liveries. Port-created fleet on the original route; no authored objectives."}];
            rosworth.State="playable";rosworth.SessionCount=1;
        }
        if (state is not null)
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
    }

    private void LoadPartitionedProfileCaptures98(string state)
    {
        var routes = Routes.Where(row => !row.Hidden97f1 && row.State != "unavailable")
            .Select(row => (Row: row, Key: PartitionedNativeProfileImports98.InstalledRouteIdentity(row.SourceIdentity)))
            .Where(row => row.Key is not null)
            .GroupBy(row => row.Key!, StringComparer.Ordinal)
            .Where(group => group.Count() == 1)
            .ToDictionary(group => group.Key, group => group.Single().Row, StringComparer.Ordinal);
        foreach (var profile in PartitionedNativeProfileImports98.InstallAndList(state, routes.Keys.ToHashSet(StringComparer.Ordinal)))
        {
            var route = routes[profile.Route];
            var sessions = _sessions[route.Id];
            if (sessions.Any(row => PartitionedNativeProfileImports98.InstalledRouteIdentity(row.SourceIdentity) == profile.Identity))
                continue;
            sessions.Add(new()
            {
                Id = "partitioned-profile:" + profile.Digest, RouteId = route.Id,
                SourceIdentity = profile.Identity, Name = profile.Name, Description = profile.Description,
                Kind = PartitionedNativeProfileImports98.SessionKind, State = "unavailable",
                Reason = "Original profile retained. Compatible editor and Driver loading are pending.",
                BrowserOrigin98 = BrowserAssetOrigins98.Publication(profile.Identity, imported: true),
            });
            route.SessionCount = sessions.Count;
        }
    }
    /// <summary>Total authored session inventory rows including tutorial rows that the
    /// Sessions(route) menu admits through actual population/runtime availability.</summary>
    public int AuthoredSessionInventoryCount { get; private set; }
    private void LoadHighlandEditorProfile98(string root, BrowserAssetOrigins98 origins)
    {
        var route = Routes.SingleOrDefault(row => row.Id == HighlandProfile4Placement98.Map &&
            row.SourceIdentity == HighlandProfile4Placement98.RouteKuid);
        if (route is null || !_sessions.TryGetValue(route.Id, out var entries) ||
            entries.Any(row => row.AuthoredProfileId == HighlandProfile4Session98.Id))
            return;

        string map = Path.Combine(root, "maps", route.Id);
        string descriptor = Path.Combine(map, NativeRouteContent111.EditorDescriptor97f11(route.Id, HighlandProfile4Session98.Id));
        string bank = Path.Combine(map, HighlandProfile4Session98.Bank);
        string sourcePath = Path.Combine(bank, HighlandAuthoredRules98.EditorSourceFile);
        if (!File.Exists(descriptor) || !File.Exists(sourcePath)) return;
        try
        {
            byte[] bytes = TrainzLab.Assets.PreparedLocalVehicleStore98.Read(sourcePath, 256 * 1024, HighlandAuthoredRules98.EditorSourceSha);
            using var source = JsonDocument.Parse(bytes);
            _ = TrainzLab.Assets.PreparedLocalVehicleStore98.Read(Path.Combine(bank, "profile.dat"),
                64 * 1024, HighlandProfile4Placement98.ProfileSha);
            entries.Add(new()
            {
                Id = HighlandProfile4Session98.Id, RouteId = route.Id, AuthoredProfileId = HighlandProfile4Session98.Id,
                Name = Text(source.RootElement, "name"), SourceIdentity = HighlandProfile4Placement98.ProfileKuid,
                BrowserOrigin98 = origins.Installed(HighlandProfile4Placement98.ProfileKuid),
                Kind = "authored-profile", State = "unavailable",
                Reason = HighlandDriverSetup98.MissingServices,
                TrainCount = 5, VehicleCount = 45, RuleCount = 5, UnresolvedRules = 1,
            });
            route.SessionCount = entries.Count;
            AuthoredSessionInventoryCount++;
        }
        catch (Exception error) when (error is IOException or InvalidDataException or JsonException)
        {
            Console.WriteLine("Highland editor catalogue: " + error.Message);
        }
    }

    private void LoadAuthoredSessions(string root, BrowserAssetOrigins98 origins)
    {
        string path=Path.Combine(root,"catalog","authored_sessions.json"),placementsPath=Path.Combine(root,"catalog","authored_session_placements.json");
        bool hasStock = File.Exists(path) && File.Exists(placementsPath);
        using var stockInventory = hasStock ? JsonDocument.Parse(File.ReadAllBytes(path)) : null;
        using var stockPlacements = hasStock ? JsonDocument.Parse(File.ReadAllBytes(placementsPath)) : null;
        if (hasStock) RequireAuthoredCatalogues98(stockInventory!, stockPlacements!);
        // The normal in-process host admits direct authored programs without
        // the legacy diagnostic opt-in. Bind menu admission to the installed
        // compiled profile identity, not stale runtimeSupport metadata.
        string compiledPath=Path.Combine(root,"catalog","m5","compiled-sessions.json");
        var stockPrograms = hasStock && File.Exists(compiledPath) ? CompiledSessionCatalog83.Load(compiledPath) : null;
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
            {
                string Relative(string key)=>Path.GetRelativePath(Path.Combine(root,"maps",route.Id),Path.Combine(root,Text(profile,key))).Replace('\\','/');
                _profileFiles[route.Id+"/"+Text(profile,"id")]=(Relative("placementPath"),Text(profile,"placementSha256"),Relative("inputsPath"),Text(profile,"inputsSha256"));
            }
            string defaultId=Text(entries,"defaultSession");var sessions=new List<ShellSession>();
            foreach(var row in entries.GetProperty("sessions").EnumerateArray().OrderBy(r=>Text(r,"id")==defaultId?0:1))
            {
                AuthoredSessionInventoryCount++;
                // Tutorial sessions use the same actual population/runtime admission as every authored profile.
                string id=Text(row,"id"),name=Text(row,"name");bool free=name=="Free Drive";
                // A decoded objective tree is not proof that its gameplay services
                // execute. The same inventory can enable a profile after acceptance.
                bool compiledSessionsRequested = CompiledSessionRuntime83.Requested;
                // Tutorials now share the exact installed-profile admission gate.
                // Missing population, foreign KUID/route and unsupported rows still refuse.
                bool directProfile=compiled is not null&&
                    compiled.SessionMap.TryGetValue(id,out var program)&&program.Kuid==Text(row,"kuid")&&program.Route==route.Id;
                bool active = directProfile || !declared && (free || Text(row, "runtimeSupport") == "implemented" || compiledSessionsRequested);
                string kuid = Text(row, "kuid");
                sessions.Add(new(){Id=id,RouteId=route.Id,Name=name,SourceIdentity=kuid,AuthoredProfileId=id,
                    BrowserOrigin98 = origins.Installed(kuid),
                    Description=Text(row,"description"),Kind="authored-profile",State=available.Contains(id)&&active?"playable":"unavailable",
                    IsTutorial121=row.TryGetProperty("tutorial",out var tutorial)&&tutorial.ValueKind==JsonValueKind.True,
                    Reason=available.Contains(id)?"Session objectives are not available yet.":"Session content is unavailable.",
                    TrainCount=row.GetProperty("trainCount").GetInt32(),VehicleCount=row.GetProperty("vehicleCount").GetInt32(),
                    RuleCount=row.GetProperty("ruleCount").GetInt32(),UnresolvedRules=row.GetProperty("unresolvedRules").GetInt32()});
            }
            if(sessions.Count>0){_sessions[route.Id]=sessions;route.SessionCount=sessions.Count;}
    }
    public ShellSession? ForSavedSession(string routeId,string? kuid,SnapshotIdentity? identity=null)
    {
        if(identity?.RouteQuickDrive115 is{}nativeRoute&&string.IsNullOrEmpty(kuid))
        {
            var route=Routes.SingleOrDefault(r=>r.Id==routeId);
            if(route is null||nativeRoute.MapId!=routeId||nativeRoute.RouteKuid!=route.SourceIdentity||
                nativeRoute.NativeDefaultsSha256!=NativeRouteQuickDriveIdentity115.NativeDefaultsCodeSha256)return null;
            if (identity.FileSha256.TryGetValue(ClassicLocalFreeDrive98.FileName, out string? sha))
                return route.ClassicFreeDrive98 is { } local && local.Sha256 == sha ? local.Session(route.BrowserOrigin98) : null;
            return new(){Id="route-quickdrive:"+routeId,RouteId=routeId,Name="Quick Drive",SourceIdentity=route.SourceIdentity??"",
                State="playable",Kind="native-route-quickdrive",RouteQuickDrive115=true};
        }
        var authored=Sessions(routeId).FirstOrDefault(s=>s.SourceIdentity==kuid);
        if(authored?.AuthoredProfileId is{} id&&identity is not null&&_profileFiles.TryGetValue(routeId+"/"+id,out var files)&&
            identity.FileSha256.TryGetValue(files.Placement,out string? p)&&string.Equals(p,files.PlacementSha,StringComparison.OrdinalIgnoreCase)&&
            identity.FileSha256.TryGetValue(files.Inputs,out string? i)&&string.Equals(i,files.InputsSha,StringComparison.OrdinalIgnoreCase))return authored;
        // KUID alone is not lineage: the older exported USA population and
        // original Local Freight share a KUID but have different source bytes.
        if(identity is not null&&_legacySessions.TryGetValue(routeId,out var legacy))
            return legacy.FirstOrDefault(s=>s.SourceIdentity==kuid)??(string.IsNullOrEmpty(kuid)?legacy.FirstOrDefault():null);
        return authored??(string.IsNullOrEmpty(kuid)?Sessions(routeId).FirstOrDefault():null);
    }
    public List<ShellSession> Sessions(string routeId) => _sessions.TryGetValue(routeId,out var list) ? new(list) : new();
}
