"""Resolve route-owned Trackside poses through the installed portable mesh pack."""

add("AssetLoader.ClassicInstalledTrackside98.cs")

edit("RouteCatalogues98.cs", '''        new("bufferSpeeds", "backend", 1, "maps", "original-route-buffer-speeds/1", true),''',
    '''        new("bufferSpeeds", "backend", 1, "maps", "original-route-buffer-speeds/1", true),
        new("installedTracksidePlacements", "catalog", 1, null, "trainzlab-classic-installed-trackside-placements/1", true),''')

edit("AssetLoader.cs", '''        List<SceneryPlacementData> ReadMapScenery()
        {
            using var timing = new TrainzLab.Engine.LoadTiming("decode scenery input");
            var scenery = LoadScenery(MapFile("scenery"), meshes.Count);
            LoadNativeAttachments(mapDir, scenery);''', '''        var installedTrackside98 = RouteCatalogues98.Find(mapId)?.Catalogues.GetValueOrDefault("installedTracksidePlacements");
        List<SceneryPlacementData> ReadMapScenery()
        {
            using var timing = new TrainzLab.Engine.LoadTiming("decode scenery input");
            var scenery = LoadScenery(MapFile("scenery"), meshes.Count);
            if (installedTrackside98 is null) LoadNativeAttachments(mapDir, scenery);''')
edit("AssetLoader.cs", '''        List<SceneryPlacementData> placements = highlandPlacementBase98 ? new() : scenerySource?.Result ?? ReadMapScenery();
        AppendNorthbayScenery98''', '''        List<SceneryPlacementData> placements = highlandPlacementBase98 ? new() : scenerySource?.Result ?? ReadMapScenery();
        if (installedTrackside98 is not null)
        {
            if (highlandPlacementBase98) throw new InvalidDataException("A supplemental Trackside catalogue needs the ordinary base scenery owner.");
            AppendClassicInstalledTrackside98(assetsDir, mapDir, mapId, authoredRoute, installedTrackside98,
                localAddons98.FreshSignalMeshOffset98, meshes, placements);
            LoadNativeAttachments(mapDir, placements);
        }
        AppendNorthbayScenery98''')
