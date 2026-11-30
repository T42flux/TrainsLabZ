"""Attach Highland's two original AUS_2 visuals to built-in mode0 and mode1."""

add("AssetLoader.HighlandTurntableVisuals98.cs")

edit("AssetLoader.cs",
    '''        Snapshot(Contract.SceneryPlacements, placements.Count, "contract scenery placements");''',
    '''        var highlandTurntables98 = AppendHighlandTurntableVisuals98(mapDir, catalogDir, mapMan, authoredRoute, meshes, placements);
        Snapshot(Contract.SceneryPlacements, placements.Count, "contract scenery placements");''')
edit("AssetLoader.cs",
    '''            HighlandStaticExpansion98 = highlandStaticExpansion98,''',
    '''            HighlandStaticExpansion98 = highlandStaticExpansion98,
            HighlandTurntableVisuals98 = highlandTurntables98,''')

edit("NativeRouteResourceAcquisition.cs",
    '''            result.Add(new(tag, offset, kuid, handles,
                record.GetProperty("placementIndices").EnumerateArray().Select(r => r.GetInt32()).ToArray()) { Bank98 = bank });''',
    '''            int[] placements = tag == "bOtt" && bank == "route" &&
                assets.HighlandTurntableVisuals98?.PlacementsByOwner.TryGetValue(offset, out var admitted) == true
                ? admitted : record.GetProperty("placementIndices").EnumerateArray().Select(r => r.GetInt32()).ToArray();
            result.Add(new(tag, offset, kuid, handles, placements) { Bank98 = bank });''')

edit("Scene.Turntables.cs",
    '''        if(_turntablesByMesh97f11 is null)''',
    '''        if (assets.HighlandTurntableVisuals98 is { } highland)
        {
            if (!highland.SpinnerOwnerByPlacement.TryGetValue(placement, out int offset))
                return;
            var table = Turntables.Tables.Single(candidate => candidate.Record.RecordOffset == offset);
            if (table.Record.Kuid != "-1:100506" || p.MeshId != 980 || p.Position != table.Record.Pivot)
                throw new InvalidDataException("Highland spinner differs from its original turntable owner or pivot.");
            AddVisual(table);
            return;
        }
        if(_turntablesByMesh97f11 is null)''')
