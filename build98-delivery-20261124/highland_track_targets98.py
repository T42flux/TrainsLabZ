"""Bind the original Highland OBS12 windows through the normal Driver owners."""

add("HighlandTrackTargets98.cs")

edit("NativeMapNameSource.External98.cs",
    '''        NorthbayJunctionScene98.AddSourceHashes(directory, map.RootElement, verifiedMembers);''',
    '''        NorthbayJunctionScene98.AddSourceHashes(directory, map.RootElement, verifiedMembers);
        HighlandTrackTargets98.AddNameSourceHashes(directory, verifiedMembers);''')

edit("NativeSessionTriggers.cs",
    '''            return NorthbayTrackTargets98.RangeRows(assets, directory);''',
    '''            return NorthbayTrackTargets98.RangeRows(assets, directory);
        if (HighlandTrackTargets98.IsMap(directory) && assets.NativeRemainingPlan93 is null && assets.NativeCompletion93 is null)
            return HighlandTrackTargets98.RangeRows(assets, directory);''')

edit("NativeJunctionContactSources83.cs",
    '''        string windowPath = NorthbayJunctionScene98.SelectWindowSource(assets.AssetsDir, directory);''',
    '''        if (HighlandTrackTargets98.IsMap(directory)) return HighlandTrackTargets98.JunctionWindows(directory, graph);
        string windowPath = NorthbayJunctionScene98.SelectWindowSource(assets.AssetsDir, directory);''')

edit("InProcessRouteRegistry83.cs",
    '''        var objects = new List<RouteObject>();
        foreach (var row in rows)''',
    '''        var objects = new List<RouteObject>();
        var highlandTargets = current53 is null && HighlandTrackTargets98.IsMap(mapDirectory)
            ? HighlandTrackTargets98.Targets(mapDirectory).ToDictionary(target => target.Key, StringComparer.Ordinal) : null;
        if (highlandTargets is not null) HighlandTrackTargets98.CheckScenarioInputs(mapDirectory, hashes["track.bin"], hashes);
        foreach (var row in rows)''')

edit("InProcessRouteRegistry83.cs",
    '''            if (DormantTrackside(row) || !IsRouteKind(kind) || !historicalRouteViews90&&defaultAliases.Contains(Text(row, "id"))) continue;
            var host = Child(row, "host"); var asset = Child(row, "asset"); var script = Child(row, "script");''',
    '''            var host = Child(row, "host"); var asset = Child(row, "asset"); var script = Child(row, "script");
            if (highlandTargets is not null && kind is ("trackmark" or "trigger"))
            {
                string key = Text(row, "id");
                if (!highlandTargets.Remove(key, out var target) || kind != target.Kind || Text(row, "class") != target.Class ||
                    Text(asset, "kuid") != target.Kuid || Text(asset, "username") != target.Username ||
                    Integer(host, "source_handle") != target.Coordinate.Edge || Integer(host, "facing") != target.Facing ||
                    host.GetProperty("source_distance").GetSingle() != target.Coordinate.Distance)
                    throw new InvalidDataException("Highland scenario target differs from its original Trackside record: " + key);
                graph.ValidateCoordinate(target.FittedEdge, target.FittedT);
                objects.Add(new(objects.Count, kind, target.Kuid, target.Username, "route:" + key, target.Position,
                    target.FittedEdge, SourceRound(target.FittedT, 4), null, null));
                continue;
            }
            if (DormantTrackside(row) || !IsRouteKind(kind) || !historicalRouteViews90&&defaultAliases.Contains(Text(row, "id"))) continue;''')

edit("InProcessRouteRegistry83.cs",
    '''        if (mapId == NorthbayFreeDrive98.MapId && current53 is null)''',
    '''        if (highlandTargets is { Count: > 0 })
            throw new InvalidDataException("The Highland scenario registry omitted original target identities.");
        if (mapId == NorthbayFreeDrive98.MapId && current53 is null)''')
