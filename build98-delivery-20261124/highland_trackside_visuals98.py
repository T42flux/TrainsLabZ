"""Append exact private Highland signal and trackside object body meshes."""

add("AssetLoader.HighlandTracksideVisuals98.cs")

edit("AssetLoader.cs",
    '''        var highlandTurntables98 = AppendHighlandTurntableVisuals98(mapDir, catalogDir, mapMan, authoredRoute, meshes, placements);
        Snapshot(Contract.SceneryPlacements, placements.Count, "contract scenery placements");''',
    '''        var highlandTurntables98 = AppendHighlandTurntableVisuals98(mapDir, catalogDir, mapMan, authoredRoute, meshes, placements);
        AppendHighlandTracksideVisuals98(mapDir, catalogDir, mapMan, authoredRoute, materials, meshes, textures, placements);
        Snapshot(Contract.SceneryPlacements, placements.Count, "contract scenery placements");''')
