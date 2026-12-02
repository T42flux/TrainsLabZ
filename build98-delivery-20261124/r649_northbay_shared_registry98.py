"""Use authenticated fitted coordinates for rebuilt target entries in the Driver registry."""

edit("InProcessRouteRegistry83.cs", '''        if (highlandTargets is not null) HighlandTrackTargets98.CheckScenarioInputs(mapDirectory, hashes["track.bin"], hashes);
        foreach (var row in rows)''', '''        if (highlandTargets is not null) HighlandTrackTargets98.CheckScenarioInputs(mapDirectory, hashes["track.bin"], hashes);
        var sharedNorthbayTargets = mapId == NorthbayFreeDrive98.MapId && current53 is null &&
            RouteCatalogues98.DeclaredFile(mapId, "trackTriggerRanges") is not null
            ? NorthbayTrackTargets98.Load(mapDirectory) : null;
        var sharedNorthbayAliases = sharedNorthbayTargets?.ToDictionary(source => source.Object.Id, StringComparer.Ordinal);
        foreach (var row in rows)''')
edit("InProcessRouteRegistry83.cs", '''            if (DormantTrackside(row) || !IsRouteKind(kind) || !historicalRouteViews90&&defaultAliases.Contains(Text(row, "id"))) continue;
            var currentCoordinate93=current53?.NativeCompletion93''', '''            if (sharedNorthbayAliases is not null && sharedNorthbayAliases.TryGetValue(Text(row, "id"), out var sharedTarget))
            {
                var original = sharedTarget.Object;
                if (kind != original.Kind || Text(asset, "kuid") != original.AssetKuid || Text(row, "class") != original.Class ||
                    Integer(host, "source_handle") != original.Coordinate.Edge || Integer(host, "facing") != original.Facing ||
                    BitConverter.SingleToUInt32Bits(host.GetProperty("source_distance").GetSingle()) !=
                        BitConverter.SingleToUInt32Bits(original.Coordinate.Distance))
                    throw new InvalidDataException("The shared target registry differs from its original source: " + original.Id);
                continue;
            }
            if (DormantTrackside(row) || !IsRouteKind(kind) || !historicalRouteViews90&&defaultAliases.Contains(Text(row, "id"))) continue;
            var currentCoordinate93=current53?.NativeCompletion93''')
edit("InProcessRouteRegistry83.cs", '''            foreach (var source in NorthbayTrackTargets98.Load(mapDirectory))
            {
                var actor = source.Object;
                string key = "route:" + actor.Id;
                int existing = objects.FindIndex(item => item.VmKey == key);
                if (existing >= 0 && (RouteCatalogues98.DeclaredFile(mapId, "trackTriggerRanges") is null ||
                    objects[existing].Kind != actor.Kind || objects[existing].Kuid != actor.AssetKuid))
                    throw new InvalidDataException("Northbay Trackside script registry has two providers for " + key);
                graph.ValidateCoordinate(source.FittedEdge, source.FittedT);
                var value = new RouteObject(existing >= 0 ? existing : objects.Count, actor.Kind, actor.AssetKuid,
                    actor.AssetUsername, key, source.SavedPosition, source.FittedEdge, SourceRound(source.FittedT, 4), null, null);
                if (existing < 0) objects.Add(value);
                else objects[existing] = value;
            }''', '''            foreach (var source in sharedNorthbayTargets ?? NorthbayTrackTargets98.Load(mapDirectory))
            {
                var actor = source.Object;
                string key = "route:" + actor.Id;
                if (objects.Any(item => item.VmKey == key))
                    throw new InvalidDataException("Northbay Trackside script registry has two providers for " + key);
                graph.ValidateCoordinate(source.FittedEdge, source.FittedT);
                objects.Add(new(objects.Count, actor.Kind, actor.AssetKuid, actor.AssetUsername, key,
                    source.SavedPosition, source.FittedEdge, SourceRound(source.FittedT, 4), null, null));
            }''')
