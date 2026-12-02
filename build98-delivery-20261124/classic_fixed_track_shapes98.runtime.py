"""Mount the opt-in original Classic fixed-track route model bank."""

add("AssetLoader.ClassicFixedTrackShapes98.cs")

edit("RouteCatalogues98.cs",
     '''        new("classicScenerySupplement", "catalog", 1, null, "trainzlab-classic-scenery-supplement/1", true),''',
     '''        new("classicScenerySupplement", "catalog", 1, null, "trainzlab-classic-scenery-supplement/1", true),
        new("classicFixedTrackShapes", "catalog", 1, null, "trainzlab-classic-fixed-track-shapes/1", true),''')
edit("AssetLoader.cs",
     '''        AppendClassicScenerySupplement98(mapId, mapDir, catalogDir, mapMan, authoredRoute, authoredTerrain,
            materials, meshes, textures, placements);
        Snapshot(Contract.SceneryPlacements, placements.Count, "contract scenery placements");''',
     '''        AppendClassicScenerySupplement98(mapId, mapDir, catalogDir, mapMan, authoredRoute, authoredTerrain,
            materials, meshes, textures, placements);
#if TRAINZLAB_SURVEYOR_90S1
        AppendClassicFixedTrackShapes98(mapId, mapDir, catalogDir, mapMan, authoredRoute, materials, meshes, textures, placements);
#endif
        Snapshot(Contract.SceneryPlacements, placements.Count, "contract scenery placements");''')
edit("InstalledRosworthScenery98.cs",
     '''    private static int LoadPortableCatalogueGeometry98(string catalogue, string root, List<MaterialData> materials,
        List<MeshData> meshes, Dictionary<string, TextureImage> textures, out int count)
    {''',
     '''    private static int LoadPortableCatalogueGeometry98(string catalogue, string root, List<MaterialData> materials,
        List<MeshData> meshes, Dictionary<string, TextureImage> textures, out int count) =>
        ReadPortableCatalogueGeometry98(catalogue, root, materials, meshes, textures, out count, readClassicLighting: false);

    private static int ReadPortableCatalogueGeometry98(string catalogue, string root, List<MaterialData> materials,
        List<MeshData> meshes, Dictionary<string, TextureImage> textures, out int count, bool readClassicLighting)
    {''')
edit("InstalledRosworthScenery98.cs",
     '''        var local = ParseMaterials(materialTable);
        var authoredFinishes = ReadClassicMeshFinishes98(materialTable, local);''',
     '''        var local = ParseMaterials(materialTable);
        var lighting = readClassicLighting ? ClassicSceneryLighting98.ReadRows(materialTable, local, "track") : null;
        var authoredFinishes = ReadClassicMeshFinishes98(materialTable, local);''')
edit("InstalledRosworthScenery98.cs",
     '''                UnlitAlphaSurface98 = material.UnlitAlphaSurface98,
                InstalledSceneryFinish98 = authoredFinishes.TryGetValue(material.Id, out var authored)''',
     '''                UnlitAlphaSurface98 = material.UnlitAlphaSurface98,
                ClassicLighting98 = lighting is not null && lighting.TryGetValue(material.Id, out var terms) ? terms : null,
                InstalledSceneryFinish98 = authoredFinishes.TryGetValue(material.Id, out var authored)''')
