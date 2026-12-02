"""Join rebuilt Northbay target ranges to the retained fitted-contact receiver."""

edit("NorthbayTrackTargets98.cs", '''        var input = map.GetProperty("inputs");
        foreach (string member in new[] { "source_attachments.json", "source_scenery.json", "external-map-names.json", "trackside_scripts.json" })
        {
            if (!names.SourceHashes.TryGetValue(member, out string? expected) || expected != input.GetProperty(member).GetString())
                throw new InvalidDataException("Northbay source Trackside windows belong to another original contact ledger: " + member);
        }''', '''        RouteCatalogues98.EnsureRegistered(directory);
        if (RouteCatalogues98.DeclaredSource(NorthbayFreeDrive98.MapId, "trackTriggerRanges") is { } shared)
            CompareSharedTargets98(directory, shared, map.GetProperty("rows"));
        else
        {
            var input = map.GetProperty("inputs");
            foreach (string member in new[] { "source_attachments.json", "source_scenery.json", "external-map-names.json", "trackside_scripts.json" })
                if (!names.SourceHashes.TryGetValue(member, out string? expected) || expected != input.GetProperty(member).GetString())
                    throw new InvalidDataException("Northbay source Trackside windows belong to another original contact ledger: " + member);
        }''')
edit("NorthbayTrackTargets98.cs", '''    internal static IReadOnlyList<Source> Load(string directory, AuthoredRouteData? route = null,''', '''    private static void CompareSharedTargets98(string directory, (string File, string Sha256) source, JsonElement original)
    {
        string path = Path.Combine(directory, "..", "..", "backend", source.File);
        using var document = JsonDocument.Parse(PreparedLocalVehicleStore98.Read(path, 4 * 1024 * 1024, source.Sha256));
        var map = document.RootElement.GetProperty("maps").GetProperty(NorthbayFreeDrive98.MapId);
        foreach (var input in map.GetProperty("inputs").EnumerateObject())
            _ = PreparedLocalVehicleStore98.Read(Path.Combine(directory, input.Name), 64 * 1024 * 1024, input.Value.GetString());
        var rows = map.GetProperty("rows").EnumerateArray().ToDictionary(row => row.GetProperty("routeId").GetString()!, StringComparer.Ordinal);
        if (rows.Count != original.GetArrayLength())
            throw new InvalidDataException("The shared Trackside catalogue omits original Northbay targets.");
        foreach (var expected in original.EnumerateArray())
        {
            string key = expected.GetProperty("routeId").GetString()!;
            if (!rows.TryGetValue(key, out var current) ||
                current.GetProperty("kuid").GetString() != expected.GetProperty("kuid").GetString() ||
                current.GetProperty("recordOffset").GetUInt32() != expected.GetProperty("recordOffset").GetUInt32() ||
                current.GetProperty("sourceHandle").GetUInt32() != expected.GetProperty("sourceHandle").GetUInt32() ||
                current.GetProperty("sourceDistanceBits").GetUInt32() != expected.GetProperty("sourceDistanceBits").GetUInt32() ||
                current.GetProperty("facing").GetInt32() != expected.GetProperty("facing").GetInt32() ||
                !current.GetProperty("rangeWords").EnumerateArray().Select(value => value.GetUInt32())
                    .SequenceEqual(expected.GetProperty("rangeWords").EnumerateArray().Select(value => value.GetUInt32())))
                throw new InvalidDataException("The shared target differs from the original Northbay source: " + key);
        }
    }

    internal static IReadOnlyList<Source> Load(string directory, AuthoredRouteData? route = null,''')
edit("TracksideObjectSource.cs", '''                if (loaded.Any(actor => actor.Id == source.Object.Id))
                    throw new InvalidDataException("Northbay Trackside has two providers for " + source.Object.Id);
                loaded.Add(source.Object);
                total++;''', '''                int existing = loaded.FindIndex(actor => actor.Id == source.Object.Id);
                if (existing < 0)
                {
                    loaded.Add(source.Object);
                    total++;
                }
                else if (RouteCatalogues98.DeclaredFile(NorthbayFreeDrive98.MapId, "trackTriggerRanges") is not null &&
                         loaded[existing].Kind == source.Object.Kind && loaded[existing].AssetKuid == source.Object.AssetKuid)
                    loaded[existing] = source.Object;
                else
                    throw new InvalidDataException("Northbay Trackside has two providers for " + source.Object.Id);''')
edit("InProcessRouteRegistry83.cs", '''                if (objects.Any(item => item.VmKey == key))
                    throw new InvalidDataException("Northbay Trackside script registry has two providers for " + key);
                graph.ValidateCoordinate(source.FittedEdge, source.FittedT);
                objects.Add(new(objects.Count, actor.Kind, actor.AssetKuid, actor.AssetUsername, key,
                    source.SavedPosition, source.FittedEdge, SourceRound(source.FittedT, 4), null, null));''', '''                int existing = objects.FindIndex(item => item.VmKey == key);
                if (existing >= 0 && (RouteCatalogues98.DeclaredFile(mapId, "trackTriggerRanges") is null ||
                    objects[existing].Kind != actor.Kind || objects[existing].Kuid != actor.AssetKuid))
                    throw new InvalidDataException("Northbay Trackside script registry has two providers for " + key);
                graph.ValidateCoordinate(source.FittedEdge, source.FittedT);
                var value = new RouteObject(existing >= 0 ? existing : objects.Count, actor.Kind, actor.AssetKuid,
                    actor.AssetUsername, key, source.SavedPosition, source.FittedEdge, SourceRound(source.FittedT, 4), null, null);
                if (existing < 0) objects.Add(value);
                else objects[existing] = value;''')
