"""Bind the immutable Trackside catalogue to the original bank of an authenticated edit."""

edit("ClassicTrackNavigation98.cs", """        var contract = catalogue.GetProperty("nativeContract");
        using var manifest = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(directory, "manifest.json")));
        if (map.GetProperty("routeKuid").GetString() != manifest.RootElement.GetProperty("sourceRoute").GetProperty("kuid").GetString() ||
            map.GetProperty("originalTrackSha256").GetString() != route.Sha256 ||
""", """        var contract = catalogue.GetProperty("nativeContract");
        using var manifest = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(directory, "manifest.json")));
        string? trackHash = map.GetProperty("originalTrackSha256").GetString();
        // The catalogue declares the immutable map source. F2 publishes a separate
        // validated route/profile graph, with each actor's current handle checked below.
        bool matchesTrack = trackHash == route.Sha256 ||
            trackHash is not null && assets.NativeCompletion93 is { } conversion &&
            ReferenceEquals(conversion.Geometry.Source, route) &&
            conversion.Original.AuthoredRoute?.Sha256 == trackHash &&
            conversion.Snapshot.RemainingDomains93.OriginalHashes.GetValueOrDefault("route/mapfile.trk") == trackHash;
        if (map.GetProperty("routeKuid").GetString() != manifest.RootElement.GetProperty("sourceRoute").GetProperty("kuid").GetString() ||
            !matchesTrack ||
""")
