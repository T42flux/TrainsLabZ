"""Append original Highland scenery, night parts and SoundScripts over r533."""

add("AssetLoader.HighlandStaticExpansion98.cs")

edit("AssetLoader.NorthbayScenery98.cs",
    '''        List<MeshData> meshes, Dictionary<string, TextureImage> textures, List<SceneryPlacementData> placements)
    {
        bool highland = route == HighlandRouteKuid98;
        string directory = Path.Combine(mapDirectory, "external-scenery");''',
    '''        List<MeshData> meshes, Dictionary<string, TextureImage> textures, List<SceneryPlacementData> placements,
        string assetBank = "external-scenery")
    {
        bool highland = route == HighlandRouteKuid98;
        string directory = Path.Combine(mapDirectory, assetBank);''')

edit("AssetLoader.cs",
    '''        Snapshot(Contract.SceneryPlacements, placements.Count, "contract scenery placements");''',
    '''        var highlandStaticExpansion98 = AppendHighlandStaticExpansion98(mapDir, catalogDir, mapMan, authoredTerrain,
            materials, meshes, textures, placements);
        Snapshot(Contract.SceneryPlacements, placements.Count, "contract scenery placements");''')

edit("AssetLoader.cs",
    '''            HighlandProceduralTrack98 = highlandProcedural98,''',
    '''            HighlandProceduralTrack98 = highlandProcedural98,
            HighlandStaticExpansion98 = highlandStaticExpansion98,''')

edit("Scene.cs",
    '''        var nightOnlyMeshes = new HashSet<int>();''',
    '''        var nightOnlyMeshes = assets.HighlandStaticExpansion98 is { } authoredNight
            ? new HashSet<int>(authoredNight.NightMeshes) : new HashSet<int>();''')

edit("ScenerySoundSystem.cs",
    '''        using var doc=JsonDocument.Parse(File.ReadAllBytes(path));var root=doc.RootElement;
        system._catalogSha256=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(path))).ToLowerInvariant();''',
    '''        byte[] catalogue = assets.HighlandStaticExpansion98 is { } highlandSound
            ? PreparedLocalVehicleStore98.Read(path, 4 * 1024 * 1024, highlandSound.SoundCatalogueSha256)
            : File.ReadAllBytes(path);
        using var doc=JsonDocument.Parse(catalogue);var root=doc.RootElement;
        system._catalogSha256=Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(catalogue)).ToLowerInvariant();''')

edit("NativeRouteContent111.cs",
    '''map==NorthbayFreeDrive98.MapId?"catalog-northbay.json":"catalog.json";''',
    '''map==NorthbayFreeDrive98.MapId?"catalog-northbay.json":
        map==HighlandProfile4Placement98.Map?TrainzLab.Assets.HighlandStaticExpansion98.SoundCatalogue:"catalog.json";''')
