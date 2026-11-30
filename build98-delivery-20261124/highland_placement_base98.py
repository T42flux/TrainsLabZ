"""Read the exact private Highland TLSP placement base with map-local mesh indices."""

add("AssetLoader.HighlandPlacementBase98.cs")

edit("AssetLoader.cs", '''        List<SceneryPlacementData> placements = scenerySource?.Result ?? ReadMapScenery();
        AppendNorthbayScenery98(mapDir, catalogDir, mapMan, authoredTerrain, materials, meshes, textures, placements);
        AppendHighlandScenery98(mapDir, catalogDir, mapMan, authoredTerrain, materials, meshes, textures, placements);
        Snapshot(Contract.SceneryPlacements, placements.Count, "contract scenery placements");''',
    '''        bool highlandPlacementBase98 = mapMan.TryGetProperty("externalHighlandPlacementBase98", out var highlandPlacement98);
        List<SceneryPlacementData> placements = highlandPlacementBase98 ? new() : scenerySource?.Result ?? ReadMapScenery();
        AppendNorthbayScenery98(mapDir, catalogDir, mapMan, authoredTerrain, materials, meshes, textures, placements);
        AppendHighlandScenery98(mapDir, catalogDir, mapMan, authoredTerrain, materials, meshes, textures, placements);
        if (highlandPlacementBase98)
            AppendHighlandPlacementBase98(mapDir, catalogDir, mapMan, highlandPlacement98, authoredTerrain, materials, meshes, textures, placements);
        Snapshot(Contract.SceneryPlacements, placements.Count, "contract scenery placements");''')
