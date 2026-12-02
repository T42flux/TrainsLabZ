"""Per-route catalogue declarations for imported routes (Claude, 1 December 2026).

An imported route lists its own catalogue files in maps/<id>/route-catalogues.json (RouteCatalogues98.cs).
NativeRouteContent111 consults that declaration before its built-in route names, and the trigger-range and
junction-window readers pick their file through it, so a new route needs data instead of a code change and a
recompile. Routes without a declaration keep their existing files, hashes and save identities.
AssetLoader logs every catalogue gap of an imported route when the route loads, so one run lists all of them.
Make the declaration with build_route_catalogues98.py. Apply on r629 or later.
"""

add("RouteCatalogues98.cs")


def declared(function, kind, signature="string map", call="map"):
    stock = "Stock" + function
    edit("NativeRouteContent111.cs",
         f"    public static string {function}({signature})=>",
         f'    public static string {function}({signature})=>RouteCatalogues98.{kind[0]}({kind[1]})??{stock}({call});\n'
         f"    private static string {stock}({signature})=>")


declared("SignalFile", ("DeclaredFile", 'map,"signalAdmission"'))
declared("SignalHash", ("DeclaredSha", 'map,"signalAdmission"'))
declared("DirectionFile", ("DeclaredFile", 'map,"trackDirection"'))
declared("DirectionHash", ("DeclaredSha", 'map,"trackDirection"'))
declared("CommodityFile", ("DeclaredFile", 'map,"commodityProducts"'))
declared("IndustryAttachmentFile922", ("DeclaredFile", 'map,portals?"portalAttachments":"industryAttachments"'),
         "string map,bool portals", "map,portals")
declared("IndustryAttachmentHash922", ("DeclaredSha", 'map,portals?"portalAttachments":"industryAttachments"'),
         "string map,bool portals", "map,portals")
declared("SceneryFile", ("DeclaredFile", 'map,"scenerySounds"'))
declared("LightingFile", ("DeclaredFile", 'map,"lighting"'))

edit("NativeRouteContent111.cs",
     "    public static string LightingProfilesFile(string map)=>",
     '    public static string TrackTriggerFile(string map)=>RouteCatalogues98.DeclaredFile(map,"trackTriggerRanges")??"track-trigger-ranges83.json";\n'
     '    public static string JunctionTriggerFile(string map)=>RouteCatalogues98.DeclaredFile(map,"junctionTriggerRanges")??"junction-trigger-ranges83.json";\n'
     '    public static string LightingProfilesFile(string map)=>RouteCatalogues98.DeclaredFile(map,"lightingProfiles")??StockLightingProfilesFile(map);\n'
     "    private static string StockLightingProfilesFile(string map)=>")

edit("NativeRouteContent111.cs",
     "    public static (string File,string Sha256) SignalSource(string map,string mapDirectory)\n    {\n",
     "    public static (string File,string Sha256) SignalSource(string map,string mapDirectory)\n    {\n"
     "        RouteCatalogues98.EnsureRegistered(mapDirectory);\n"
     '        if (RouteCatalogues98.DeclaredSource(map,"signalAdmission") is { } declaredSignals) return declaredSignals;\n')

edit("NativeRouteContent111.cs",
     "    public static (string File,string Sha256) DirectionSource(string map,string mapDirectory)\n    {\n",
     "    public static (string File,string Sha256) DirectionSource(string map,string mapDirectory)\n    {\n"
     "        RouteCatalogues98.EnsureRegistered(mapDirectory);\n"
     '        if (RouteCatalogues98.DeclaredSource(map,"trackDirection") is { } declaredDirections) return declaredDirections;\n')

edit("NativeSessionTriggers.cs",
     'using var document=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(assets.AssetsDir,"backend","track-trigger-ranges83.json")));',
     'using var document=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(assets.AssetsDir,"backend",NativeRouteContent111.TrackTriggerFile(assets.MapId))));')

edit("NorthbayJunctionScene98.cs",
     '        string path = Path.Combine(assetsDirectory, "backend", "junction-trigger-ranges83.json");\n',
     '        string path = Path.Combine(assetsDirectory, "backend",\n'
     '            NativeRouteContent111.JunctionTriggerFile(Path.GetFileName(Path.TrimEndingDirectorySeparator(mapDirectory))));\n')

edit("NativeTrackNavigationInputs.cs",
     "        if (assets.MapId == ClassicTrackNavigation98.OlderHighlandMap)\n        {\n",
     "        if (assets.MapId == ClassicTrackNavigation98.OlderHighlandMap ||\n"
     '            RouteCatalogues98.DeclaredFormat(assets.MapId, "trackDirection") == RouteCatalogues98.ClassicTrackside)\n        {\n')

edit("AssetLoader.cs",
     '                $"[{string.Join(", ", registered)}]");\n        string mapDir = Path.GetDirectoryName(Path.Combine(assetsDir,',
     '                $"[{string.Join(", ", registered)}]");\n'
     "        // Imported routes may declare their own catalogue files; list every gap once at load.\n"
     "        TrainzLab.Engine.RouteCatalogues98.Register(assetsDir, wantedMap);\n"
     "        TrainzLab.Engine.RouteCatalogues98.Report(assetsDir, wantedMap);\n"
     "        string mapDir = Path.GetDirectoryName(Path.Combine(assetsDir,")
