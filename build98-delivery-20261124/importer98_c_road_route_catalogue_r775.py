"""Register the optional prepared Classic road traffic catalogue and source reader."""

add("ClassicRoadTrafficRoute98.cs")

edit("RouteCatalogues98.cs", '''        new("classicFixedTrackShapes", "catalog", 1, null, "trainzlab-classic-fixed-track-shapes/1", true),''',
     '''        new("classicFixedTrackShapes", "catalog", 1, null, "trainzlab-classic-fixed-track-shapes/1", true),
        new(Assets.ClassicRoadTrafficRoute98.Catalogue, "catalog", 1, null, Assets.ClassicRoadTrafficRoute98.Schema, true),''')
