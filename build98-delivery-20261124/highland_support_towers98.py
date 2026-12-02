"""Load six source-backed Highland support towers without changing saved editor OBS."""

edit("AssetLoader.cs",
    """        AppendNorthbayWaterFilling98(assetsDir, mapDir, catalogDir, materials, meshes, textures, placements);""",
    """        AppendHighlandSupportTowers98(mapDir, catalogDir, mapMan, authoredTerrain, materials, meshes, textures, placements);
        AppendNorthbayWaterFilling98(assetsDir, mapDir, catalogDir, materials, meshes, textures, placements);""")
edit("AssetLoader.HighlandLinkedCars98.cs",
    """    private const string HighlandLinkedCarsReceipt98""",
    """    private static void AppendHighlandSupportTowers98(string mapDirectory, string catalogue,
        JsonElement map, AuthoredTerrainData? terrain, List<MaterialData> materials, List<MeshData> meshes,
        Dictionary<string, TextureImage> textures, List<SceneryPlacementData> placements)
    {
        if (!map.TryGetProperty("externalHighlandSupportTowers98", out var declaration)) return;
        const string bank = "external-highland-support-towers";
        const string receipt = "d4c97ed071354790241b5e982fe507c3d93f716bf35e496e7d9ab55b39393710";
        const string obs = "0633f923563ced4f9c085ec9f309d1ee0f78730cd908e894b21213eb443c9cb8";
        if (terrain is null || placements.Count != 1149 || !map.GetProperty("routePreparationOnly98").GetBoolean() ||
            map.GetProperty("sourceRoute").GetProperty("kuid").GetString() != HighlandRouteKuid98 ||
            declaration.GetProperty("receiptSha256").GetString() != receipt ||
            map.GetProperty("externalHighlandLinkedCars98").GetProperty("receiptSha256").GetString() != HighlandLinkedCarsReceipt98)
            throw new InvalidDataException("Highland support towers require their original private route and placement prefix.");
        string directory = Path.Combine(mapDirectory, bank);
        using var source = ReadNorthbaySceneryJson98(directory, "receipt.json", 8192, receipt);
        var row = source.RootElement;
        if (!row.GetProperty("localUseOnly").GetBoolean() || row.GetProperty("coveredActors").GetInt32() != 6)
            throw new InvalidDataException("The Highland tower receipt has a foreign scope.");
        _ = PreparedLocalVehicleStore98.Read(Path.Combine(mapDirectory, "source_scenery.json"), 8 * 1024 * 1024,
            row.GetProperty("bindingsSha256").GetString());
        foreach (var file in row.GetProperty("fileHashes").EnumerateObject())
        {
            if (file.Name is "meshes.bin" or "materials.json" or "scenery.json") continue;
            if (file.Name is not ("packed-owners.json" or "ATTRIBUTION.txt") && file.Name != "textures/" + file.Value.GetString() + ".png")
                throw new InvalidDataException("Unexpected Highland tower member: " + file.Name);
            _ = PreparedLocalVehicleStore98.Read(Path.Combine(directory, file.Name), 8 * 1024 * 1024, file.Value.GetString());
        }
        if (File.Exists(Path.Combine(directory, "textures.json")) || File.Exists(Path.Combine(directory, "gloss.json")))
            throw new InvalidDataException("Unpinned Highland tower material override.");
        int firstMesh = meshes.Count;
        AppendExternalScenery98(mapDirectory, catalogue, declaration, HighlandRouteKuid98, obs, terrain,
            materials, meshes, textures, placements, bank);
        if (meshes.Count != firstMesh + 2 || placements.Count != 1161)
            throw new InvalidDataException("The Highland tower placement extent changed.");
    }

    private const string HighlandLinkedCarsReceipt98""")
edit("SurveyorHighlandObsEditor98.SceneInputs.cs",
    """        using var proof = JsonDocument.Parse(ReadMember(directory, "editor-scene.json", SceneInputSha98, 8192));""",
    """        const string supportTowerSceneSha = "9f1f74cfdd30789d54d71d8bbe051a53581ef19653c5d34241782ccc50d79e15";
        string expected = assets.Placements.Count == 1161 ? supportTowerSceneSha : SceneInputSha98;
        using var proof = JsonDocument.Parse(ReadMember(directory, "editor-scene.json", expected, 8192));""")
