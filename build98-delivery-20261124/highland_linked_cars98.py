"""Append exact retained Highland Carz meshes in their original saved parked placements."""

add("AssetLoader.HighlandLinkedCars98.cs")
edit("AssetLoader.cs",
    '''        Snapshot(Contract.SceneryPlacements, placements.Count, "contract scenery placements");''',
    '''        highlandStaticExpansion98 = AppendHighlandLinkedCars98(mapDir, catalogDir, mapMan, authoredTerrain,
            materials, meshes, textures, placements, highlandStaticExpansion98);
        Snapshot(Contract.SceneryPlacements, placements.Count, "contract scenery placements");''')
