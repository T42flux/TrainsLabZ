"""Use the Classic route's editor descriptor for map-only Edit Route, Save and F2."""

add("ClassicRouteEditorSource98.cs")

edit("SurveyorNativeRoute.cs", '''            if (RouteId != SurveyorNorthbayRouteOnly98.NativeMap || SessionId != SurveyorNorthbayRouteOnly98.WorkingSession ||
                _files.ContainsKey("session/profile.dat"))
                throw new InvalidDataException("Northbay route-only source requires its own map and no active profile DAT.");''',
    '''            if (SessionId != new SurveyorNativeKuid(RouteId.Content, 970000) ||
                _files.ContainsKey("session/profile.dat") || SessionObjects.Records.Count != 0 || SessionTrack.RawLinks.Count != 0)
                throw new InvalidDataException("Map-only source requires its own empty working profile and no profile DAT.");
            _=FileAt("session/profile.rlr");''')

edit("TrainzLabWindow.SurveyorEditor90.cs", "bool RouteOnly98=false,bool HighlandCheckpoint98=false);",
    "bool RouteOnly98=false,bool HighlandCheckpoint98=false,ClassicRouteEditorSource98? ClassicSource98=null);")
edit("TrainzLabWindow.SurveyorEditor90.cs", '''        if (routeBrowser && selected?.RouteId == SurveyorNorthbayRouteOnly98.Map &&
            File.Exists(SurveyorMember90(_options.AssetsDir, "maps/" + selected.RouteId + "/" + SurveyorNorthbayRouteOnly98.Descriptor)))
            return SurveyorNorthbayRouteOnly98.Create();''',
    '''        if (routeBrowser && selected is not null && TryClassicRouteEditor98(selected.RouteId) is { } classic)
            return classic.Create();''')
edit("TrainzLabWindow.SurveyorEditor90.cs", "    private ShellSession? ResolveSurveyorBrowserSession98(ShellSession? selected)",
    '''    private readonly Dictionary<string, (long Stamp, long Length, ClassicRouteEditorSource98 Source)> _classicEditorSources98
        = new(StringComparer.Ordinal);

    private ClassicRouteEditorSource98? TryClassicRouteEditor98(string mapId)
    {
        string map = SurveyorMember90(_options.AssetsDir, "maps/" + mapId);
        string descriptor = SurveyorMember90(map, ClassicRouteEditorSource98.Descriptor);
        var info = new FileInfo(descriptor);
        if (!info.Exists) return null;
        if (_classicEditorSources98.TryGetValue(descriptor, out var cached) &&
            cached.Stamp == info.LastWriteTimeUtc.Ticks && cached.Length == info.Length)
            return cached.Source;
        using var content = JsonDocument.Parse(File.ReadAllBytes(descriptor));
        var source = ReadClassicRouteEditor98(mapId, map, content.RootElement);
        _classicEditorSources98[descriptor] = (info.LastWriteTimeUtc.Ticks, info.Length, source);
        return source;
    }

    private static ClassicRouteEditorSource98 ReadClassicRouteEditor98(string mapId, string map, JsonElement descriptor)
    {
        using var manifest = JsonDocument.Parse(File.ReadAllBytes(SurveyorMember90(map, "manifest.json")));
        return ClassicRouteEditorSource98.Read(mapId, manifest.RootElement, descriptor);
    }

    private ShellSession? ResolveSurveyorBrowserSession98(ShellSession? selected)''')
edit("TrainzLabWindow.SurveyorEditor90.cs", "bool routeOnly98 = SurveyorNorthbayRouteOnly98.Matches(session);",
    "bool routeOnly98 = session.Kind == ClassicRouteEditorSource98.Kind;")
edit("TrainzLabWindow.SurveyorEditor90.cs", "routeOnly98 ? SurveyorNorthbayRouteOnly98.Descriptor :",
    "routeOnly98 ? ClassicRouteEditorSource98.Descriptor :")
edit("TrainzLabWindow.SurveyorEditor90.cs", '''        if (routeOnly98 && (!root.GetProperty("routeOnly98").GetBoolean() ||
            profile.GetProperty("runtimeSessionId").GetString() != SurveyorNorthbayRouteOnly98.Runtime ||
            profile.GetProperty("profileSha256").GetString() != SurveyorNorthbayRouteOnly98.EvidenceSha))
            throw new InvalidDataException("Northbay's map-only working source differs from the retained route context.");''',
    '''        var classic = routeOnly98 ? ReadClassicRouteEditor98(session.RouteId, map, root) : null;
        if (classic is not null && !classic.Matches(session))
            throw new InvalidDataException("The selected map-only working source differs from the registered route.");''')
edit("TrainzLabWindow.SurveyorEditor90.cs", '''            string pointSource = Required(root, "routeOnlyPoints98");
            if (pins[sceneProfile] != SurveyorNorthbayRouteOnly98.EvidenceSha ||
                pins[pointSource] != SurveyorNorthbayRouteOnly98.PointsSha)
                throw new InvalidDataException("The Northbay map-only source or original point evidence differs.");''',
    '''            if (!pins.ContainsKey(SurveyorMember90(map, "manifest.json")) || pins[sceneProfile] != classic!.EvidenceSha)
                throw new InvalidDataException("The Classic map-only route or working-layer source is unpinned.");
            if (root.TryGetProperty("routeOnlyPoints98", out _))
                _=Required(root, "routeOnlyPoints98");''')
edit("TrainzLabWindow.SurveyorEditor90.cs", "            var decoded = SurveyorEditorContent.LoadBundle(bundle,routeOnly98).Bundle;",
    '''            var decoded = SurveyorEditorContent.LoadBundle(bundle,routeOnly98).Bundle;
            if (classic is not null && (decoded.RouteId.ToString() != classic.RouteKuid ||
                decoded.SessionId.ToString() != classic.WorkingIdentity + ":0"))
                throw new InvalidDataException("The native map-only bundle belongs to a different Classic route.");''')
edit("TrainzLabWindow.SurveyorEditor90.cs", "OriginalBundle28:bundle,RouteOnly98:routeOnly98);",
    "OriginalBundle28:bundle,RouteOnly98:routeOnly98,ClassicSource98:classic);")
edit("TrainzLabWindow.SurveyorEditor90.cs", '''            if (routes && SurveyorNorthbayRouteOnly98.Matches(session) &&
                NorthbayRouteEditorResume98.Read(_options.StateDir) is { } saved)
            {
                ReopenSurveyorBundleScoped98(saved.Path, false, saved.ManifestSha256);''',
    '''            if (routes && session.Kind == ClassicRouteEditorSource98.Kind &&
                NorthbayRouteEditorResume98.Read(_options.StateDir, map: session.RouteId) is { } saved)
            {
                ReopenSurveyorBundleWithCheckpoint98(saved.Path, false, saved.ManifestSha256,
                    highlandCheckpoint: false, expectedClassicMap: session.RouteId);''')
edit("TrainzLabWindow.SurveyorEditor90.cs", '''                    ? SurveyorMember90(content.OriginalBundle28 ?? content.Bundle, "source/session") : null);''',
    '''                    ? SurveyorMember90(content.OriginalBundle28 ?? content.Bundle, "source/session") : null,
                routeOnlySourceSha98: content.ClassicSource98?.EvidenceSha);''')
edit("TrainzLabWindow.SurveyorEditor90.cs", '''        bool highlandCheckpoint)
    {
        var resolved=ResolveSurveyorSavedContextWithCheckpoint98(directory, sessionScope, expectedManifest, highlandCheckpoint);''',
    '''        bool highlandCheckpoint, string? expectedClassicMap = null)
    {
        var resolved=ResolveSurveyorSavedContextWithCheckpoint98(directory, sessionScope, expectedManifest, highlandCheckpoint, expectedClassicMap);''')
edit("TrainzLabWindow.SurveyorEditor90.cs", '''            if (_surveyorCurrentContent90 is { RouteOnly98: true })
            {
                NorthbayRouteEditorResume98.Write(parent, receipt.Destination, receipt.EnvelopeManifestSha25698!);''',
    '''            if (_surveyorCurrentContent90?.ClassicSource98 is { } classic)
            {
                NorthbayRouteEditorResume98.Write(parent, receipt.Destination, receipt.EnvelopeManifestSha25698!, map: classic.Map);''')

edit("TrainzLabWindow.SurveyorSavedContext22.cs", "string? expectedManifest, bool highlandCheckpoint)",
    "string? expectedManifest, bool highlandCheckpoint, string? expectedClassicMap = null)")
edit("TrainzLabWindow.SurveyorSavedContext22.cs", "bool routeOnly98=SurveyorNorthbayRouteOnly98.Matches(authoring93);",
    '''bool routeOnly98=authoring93 is not null && !File.Exists(Path.Combine(nativeDirectory93,"session","profile.dat"));''')
edit("TrainzLabWindow.SurveyorSavedContext22.cs", '''                : !routeOnly98)))
            throw new InvalidDataException("The saved Northbay locator points to a different editor document.");''',
    '''                : !routeOnly98)))
            throw new InvalidDataException("The editor locator points to a different editor document.");''')
edit("TrainzLabWindow.SurveyorSavedContext22.cs", '''            if (context[0] != SurveyorNorthbayRouteOnly98.Map || context[1] != SurveyorNorthbayRouteOnly98.Context ||
                context[2] != SurveyorNorthbayRouteOnly98.EvidenceSha || sessionScope == true ||
                authoring93!.RuleGraph is not null || authoring93.Rules.Length != 0 ||
                authoring93.ProfileJunctions98 is { Length: > 0 })
                throw new InvalidDataException("Saved Northbay route-only context differs from its route and working layers.");
            candidates = [SurveyorNorthbayRouteOnly98.Create()];''',
    '''            var classic = TryClassicRouteEditor98(context[0]);
            if (classic is null || !classic.Matches(authoring93) || context[1] != ClassicRouteEditorSource98.Context ||
                context[2] != classic.EvidenceSha || sessionScope == true ||
                (expectedClassicMap is not null && expectedClassicMap != classic.Map))
                throw new InvalidDataException("Saved map-only context differs from its route and working layers.");
            candidates = [classic.Create()];''')
edit("TrainzLabWindow.SurveyorSavedContext22.cs", "Saved Northbay route trains need their original construction proof.",
    "Saved map-only trains need their original construction proof.")

edit("SurveyorEditorSession.cs", "    public SurveyorEditorSession(Scene actualScene,SurveyorNativeRoute actualLoadedBundle,",
    '''    private readonly string? _routeOnlySourceSha98;

    public SurveyorEditorSession(Scene actualScene,SurveyorNativeRoute actualLoadedBundle,''')
edit("SurveyorEditorSession.cs", "string? originalProfileObsDirectory98=null)",
    "string? originalProfileObsDirectory98=null,string? routeOnlySourceSha98=null)")
edit("SurveyorEditorSession.cs", '''        if (_baseline.RouteOnly98 && (!_allowRoute || _allowSession || actualScene.Assets.MapId != SurveyorNorthbayRouteOnly98.Map ||
            actualScene.Assets.AuthoredSession is not null || (authoring93 is not null && !SurveyorNorthbayRouteOnly98.Matches(authoring93))))
            throw new InvalidDataException("Map-only editing requires the verified Northbay route and no active authored session.");''',
    '''        _routeOnlySourceSha98=routeOnlySourceSha98;
        if (_baseline.RouteOnly98 && (!_allowRoute || _allowSession || _routeOnlySourceSha98 is null ||
            actualScene.Assets.AuthoredSession is not null))
            throw new InvalidDataException("Map-only editing requires a verified route and no active authored session.");''')
edit("SurveyorEditorSession.cs", '''                    context = SurveyorNorthbayRouteOnly98.Map + "@" + SurveyorNorthbayRouteOnly98.Context +
                        "@" + SurveyorNorthbayRouteOnly98.EvidenceSha;''',
    '''                    context = actualScene.Assets.MapId + "@" + ClassicRouteEditorSource98.Context + "@" + _routeOnlySourceSha98;''')
edit("SurveyorEditorSession.Authoring93.cs", "_baseline.SessionId.ToString(), SurveyorNorthbayRouteOnly98.EvidenceSha,",
    "_baseline.SessionId.ToString(), _routeOnlySourceSha98!,")
edit("SurveyorEditorSession.Authoring93.cs", '''                if (!SurveyorNorthbayRouteOnly98.Matches(saved) || saved.RuleGraph is not null || saved.Rules.Length != 0 ||
                    saved.ProfileJunctions98 is { Length: > 0 })''',
    '''                if (!ClassicRouteEditorSource98.Matches(saved, origin.RouteId, origin.SessionId, origin.SourceSha256))''')
edit("SurveyorEditorSession.Authoring93.cs", "BindAuthoringWorld93(scene, SurveyorNorthbayRouteOnly98.EvidenceSha);",
    "BindAuthoringWorld93(scene, origin.SourceSha256);")

edit("NorthbayRouteEditorResume98.cs", '''    private static string Marker(bool sessionScope) => sessionScope ? "northbay-first-save-editor98" : "northbay-route-editor98";''',
    '''    private static string Marker(bool sessionScope, string? map)
    {
        if (sessionScope) return "northbay-first-save-editor98";
        if (map is null || map == SurveyorNorthbayRouteOnly98.Map) return "northbay-route-editor98";
        if (map.Length is 0 or > 128 || !map.All(c => c is >= 'a' and <= 'z' or >= '0' and <= '9' or '-'))
            throw new InvalidDataException("Invalid map identifier for the editor locator.");
        return "classic-route-editor98-" + map;
    }''')
edit("NorthbayRouteEditorResume98.cs", "Read(string? stateDirectory, bool sessionScope = false)",
    "Read(string? stateDirectory, bool sessionScope = false, string? map = null)")
edit("NorthbayRouteEditorResume98.cs", "Path.Combine(root, Marker(sessionScope))", "Path.Combine(root, Marker(sessionScope, map))")
edit("NorthbayRouteEditorResume98.cs", "Write(string root, string folder, string manifest, bool sessionScope = false)",
    "Write(string root, string folder, string manifest, bool sessionScope = false, string? map = null)")
edit("NorthbayRouteEditorResume98.cs", "string markerName = Marker(sessionScope);", "string markerName = Marker(sessionScope, map);")
edit("NorthbayRouteEditorResume98.cs", "Northbay's editor locator is too large.", "The editor locator is too large.")
edit("NorthbayRouteEditorResume98.cs", "Northbay's editor locator has an invalid save name or manifest.",
    "The editor locator has an invalid save name or manifest.")
edit("NorthbayRouteEditorResume98.cs", "Northbay's editor save is outside", "The editor save is outside")

edit("TrainzLabWindow.RouteOnlyPlaytest98.cs", '''        if (!SurveyorNorthbayRouteOnly98.Matches(source))
            throw new InvalidDataException("Surveyor cannot identify the original map-only source.");''',
    '''        if (_surveyorCurrentContent90?.ClassicSource98 is not { } classic || !classic.Matches(source))
            throw new InvalidDataException("Surveyor cannot identify the original map-only source.");''')
edit("TrainzLabWindow.RouteOnlyPlaytest98.cs", "NorthbayRouteEditorResume98.Read(_options.StateDir);",
    "NorthbayRouteEditorResume98.Read(_options.StateDir, map: classic.Map);")
edit("TrainzLabWindow.RouteOnlyPlaytest98.cs", '''        if (!SurveyorNorthbayRouteOnly98.Matches(source))
            throw new InvalidDataException("An edited route checkpoint requires its matching map-only descriptor.");''',
    '''        if (source.Kind != ClassicRouteEditorSource98.Kind)
            throw new InvalidDataException("An edited route checkpoint requires its matching map-only descriptor.");''')
edit("TrainzLabWindow.RouteOnlyPlaytest98.cs", "if (!original.RouteOnly98 || originalBundle is null)",
    "if (original.ClassicSource98 is not { } classic || originalBundle is null)")
edit("TrainzLabWindow.RouteOnlyPlaytest98.cs", '''        if (!SurveyorNorthbayRouteOnly98.Matches(document) || document.RuleGraph is not null ||
            document.Rules.Length != 0 || document.ProfileJunctions98 is { Length: > 0 })''',
    '''        if (!classic.Matches(document))''')
edit("TrainzLabWindow.RouteOnlyPlaytest98.cs", '''            if (snapshot.UserSession93 is not null || save.Map != SurveyorNorthbayRouteOnly98.Map ||
                _shellMenu?.Routes.Any(route => route.Id == save.Map) != true)''',
    '''            if (snapshot.UserSession93 is not null || _shellMenu?.Routes.Any(route => route.Id == save.Map) != true ||
                TryClassicRouteEditor98(save.Map) is not { } classic)''')
edit("TrainzLabWindow.RouteOnlyPlaytest98.cs", "var source = SurveyorNorthbayRouteOnly98.Create();", "var source = classic.Create();")
edit("TrainzLabWindow.RouteOnlyPlaytest98.cs", "SurveyorNorthbayRouteOnly98.Context", "ClassicRouteEditorSource98.Context")
