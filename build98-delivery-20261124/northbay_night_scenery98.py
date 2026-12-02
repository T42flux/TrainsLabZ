"""Mount the approved Northbay day/night supplement in the existing scene batches."""

add("AssetLoader.NorthbayNightScenery98.cs")

edit("AssetLoader.cs",
     '''        Snapshot(Contract.SceneryPlacements, placements.Count, "contract scenery placements");''',
     '''        var northbayNightMeshes98 = AppendNorthbayNightScenery98(mapDir, catalogDir, mapMan, authoredTerrain,
            materials, meshes, textures, placements);
        Snapshot(Contract.SceneryPlacements, placements.Count, "contract scenery placements");''')
edit("AssetLoader.cs",
     '''            HighlandStaticExpansion98 = highlandStaticExpansion98,''',
     '''            HighlandStaticExpansion98 = highlandStaticExpansion98,
            NorthbayNightMeshes98 = northbayNightMeshes98,''')

edit("Scene.cs",
     '''            ? new HashSet<int>(authoredNight.NightMeshes) : new HashSet<int>();
        string assemblyPath''',
     '''            ? new HashSet<int>(authoredNight.NightMeshes) : new HashSet<int>();
        if (assets.NorthbayNightMeshes98 is { } northbayNight)
            nightOnlyMeshes.UnionWith(northbayNight);
        string assemblyPath''')
