"""Validate sealed external road offsets before the ordinary spline reader."""

edit("AssetLoader.ExternalRouteSplines98.cs",
     '''        foreach (string optional in new[] { "textures.json", "gloss.json", "source_spline_grounded.v1.json",
                     "source_chunky_track.v1.json" })''',
     '''        const string grounding = "source_spline_grounded.v1.json";
        if (members.TryGetProperty(grounding, out _))
            RequireMember(grounding, 64 * 1024);
        else if (File.Exists(Path.Combine(directory, grounding)))
            throw new InvalidDataException("External road grounding is absent from the catalogue manifest.");
        foreach (string optional in new[] { "textures.json", "gloss.json", "source_chunky_track.v1.json" })''')
