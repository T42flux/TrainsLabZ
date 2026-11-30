"""Bind the original Northbay TrackMark and Trigger actor identities and windows."""

add("NorthbayTrackTargets98.cs")

edit("TracksideObjectSource.cs",
    '''        if(includeMissingTriggers118)loaded.AddRange(NativeMissingMapTriggers118.Load(mapDirectory,route).Select(row=>row.Object));''',
    '''        if (NorthbayTrackTargets98.IsNorthbay(mapDirectory))
        {
            foreach (var source in NorthbayTrackTargets98.Load(mapDirectory, route, names))
            {
                if (loaded.Any(actor => actor.Id == source.Object.Id))
                    throw new InvalidDataException("Northbay Trackside has two providers for " + source.Object.Id);
                loaded.Add(source.Object);
                total++;
            }
        }
        if(includeMissingTriggers118)loaded.AddRange(NativeMissingMapTriggers118.Load(mapDirectory,route).Select(row=>row.Object));''')

edit("NativeSessionTriggers.cs",
    '''        using var document=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(assets.AssetsDir,"backend","track-trigger-ranges83.json")));''',
    '''        if (assets.MapId == NorthbayFreeDrive98.MapId && assets.NativeRemainingPlan93 is null &&
            assets.NativeCompletion93 is null)
            return NorthbayTrackTargets98.RangeRows(assets, directory);
        using var document=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(assets.AssetsDir,"backend","track-trigger-ranges83.json")));''')

edit("InProcessRouteRegistry83.cs",
    '''        using var special = JsonDocument.Parse(Read("special_records.json"));''',
    '''        if (mapId == NorthbayFreeDrive98.MapId && current53 is null)
        {
            foreach (var source in NorthbayTrackTargets98.Load(mapDirectory))
            {
                var actor = source.Object;
                string key = "route:" + actor.Id;
                if (objects.Any(item => item.VmKey == key))
                    throw new InvalidDataException("Northbay Trackside script registry has two providers for " + key);
                graph.ValidateCoordinate(source.FittedEdge, source.FittedT);
                objects.Add(new(objects.Count, actor.Kind, actor.AssetKuid, actor.AssetUsername, key,
                    source.SavedPosition, source.FittedEdge, SourceRound(source.FittedT, 4), null, null));
            }
            hashes["../../backend/" + NorthbayTrackTargets98.FileName] = NorthbayTrackTargets98.ManifestSha256;
        }
        using var special = JsonDocument.Parse(Read("special_records.json"));''')
