"""Resolve the shared route catalogue type from the assets namespace."""

edit("AssetLoader.cs", '''        var installedTrackside98 = RouteCatalogues98.Find(mapId)?.Catalogues.GetValueOrDefault("installedTracksidePlacements");''',
    '''        var installedTrackside98 = TrainzLab.Engine.RouteCatalogues98.Find(mapId)?.Catalogues.GetValueOrDefault("installedTracksidePlacements");''')
