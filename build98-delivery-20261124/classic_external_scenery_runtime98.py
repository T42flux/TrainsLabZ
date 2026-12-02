"""Admit additional original stationary scenes through the shared portable model loader."""

edit("RouteCatalogues98.cs",
    '        new("installedTracksidePlacements", "catalog", 1, null, "trainzlab-classic-installed-trackside-placements/1", true),',
    '''        new("installedTracksidePlacements", "catalog", 1, null, "trainzlab-classic-installed-trackside-placements/1", true),
        new("classicScenerySupplement", "catalog", 1, null, "trainzlab-classic-scenery-supplement/1", true),''')

edit("AssetLoader.cs",
    '        Snapshot(Contract.SceneryPlacements, placements.Count, "contract scenery placements");',
    '''        AppendClassicScenerySupplement98(mapId, mapDir, catalogDir, mapMan, authoredRoute, authoredTerrain,
            materials, meshes, textures, placements);
        Snapshot(Contract.SceneryPlacements, placements.Count, "contract scenery placements");''')

edit("AssetLoader.NorthbayScenery98.cs",
    '    private static void AppendExternalScenery98(string mapDirectory, string catalogue, JsonElement declaration,',
    '''    private static void AppendClassicScenerySupplement98(string mapId, string mapDirectory, string catalogue,
        JsonElement map, AuthoredRouteData? route, AuthoredTerrainData? terrain, List<MaterialData> materials,
        List<MeshData> meshes, Dictionary<string, TextureImage> textures, List<SceneryPlacementData> placements)
    {
        var source = RouteCatalogues98.Find(mapId)?.Catalogues.GetValueOrDefault("classicScenerySupplement");
        if (source is null) return;
        using var doc = JsonDocument.Parse(PreparedLocalVehicleStore98.Read(Path.Combine(mapDirectory, source.File),
            1024 * 1024, source.Sha256));
        var proof = doc.RootElement;
        var routeKuid = map.GetProperty("sourceRoute").GetProperty("kuid").GetString();
        int first = placements.Count;
        int additional = proof.GetProperty("parts").GetInt32();
        if (proof.GetProperty("schema").GetString() != "trainzlab-classic-scenery-supplement/1" ||
            proof.GetProperty("map").GetString() != mapId || routeKuid is null ||
            routeKuid != proof.GetProperty("routeKuid").GetString() ||
            proof.GetProperty("first").GetInt32() != first || additional <= 0 || route is null || terrain is null ||
            route.Sha256 != proof.GetProperty("trackSha256").GetString() ||
            terrain.SourceSha256 != proof.GetProperty("terrainSha256").GetString())
            throw new InvalidDataException("Classic scenery supplement differs from the admitted original map or placement order.");
        string obs = proof.GetProperty("obsSha256").GetString() ??
            throw new InvalidDataException("Classic scenery supplement needs the original OBS hash.");
        _ = PreparedLocalVehicleStore98.Read(Path.Combine(mapDirectory, "native-source", "route", "mapfile.obs"),
            32 * 1024 * 1024, obs);
        const string bank = "extra-static-scenery";
        foreach (var texture in proof.GetProperty("textures").EnumerateObject())
        {
            string sha = texture.Value.GetString() ?? "";
            if (sha.Length != 64 || !sha.All(Uri.IsHexDigit) || texture.Name != sha + ".png")
                throw new InvalidDataException("Classic scenery supplement texture needs a content-addressed name.");
            _ = PreparedLocalVehicleStore98.Read(Path.Combine(mapDirectory, bank, "textures", texture.Name),
                16 * 1024 * 1024, sha);
        }
        AppendExternalScenery98(mapDirectory, catalogue, proof, routeKuid, obs, terrain, materials, meshes,
            textures, placements, bank);
        if (placements.Count - first != additional)
            throw new InvalidDataException("Classic scenery supplement has an unexpected number of placement parts.");
    }

    private static void AppendExternalScenery98(string mapDirectory, string catalogue, JsonElement declaration,''')
