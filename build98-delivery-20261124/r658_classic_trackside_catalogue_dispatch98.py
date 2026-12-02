"""Report optional mounted Trackside catalogues through the shared declaration."""

edit("RouteCatalogues98.cs", '''        "bufferSpeeds" => (DeclaredFile(map, kind) ?? "", DeclaredSha(map, kind)),''',
    '''        "bufferSpeeds" or "installedTracksidePlacements" => (DeclaredFile(map, kind) ?? "", DeclaredSha(map, kind)),''')
