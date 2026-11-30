"""Admit the pinned private Northbay physical trackside visual bank."""

add("AssetLoader.NorthbayPhysicalTrackside98.cs")
edit("AssetLoader.cs",
    "        Snapshot(Contract.SceneryPlacements, placements.Count, \"contract scenery placements\");",
    """        AppendNorthbayPhysicalTrackside98(mapDir, catalogDir, mapMan, authoredRoute, materials, meshes, textures, placements);
        Snapshot(Contract.SceneryPlacements, placements.Count, "contract scenery placements");""")
