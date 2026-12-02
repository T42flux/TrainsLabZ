"""Join each admitted Classic signal alias to its original OBS actor name and identity."""

edit("NativeDefaultSignalBindings83.cs", '''    internal bool IsExactDefinition88(InProcessRouteRegistry83.Signal info)=>info.RecordIds.Count>0&&
''', '''    internal IEnumerable<(string Alias, uint Actor)> OriginalAliases98() =>
        byAlias.Select(pair => (pair.Key, pair.Value.RecordId));

    internal bool IsExactDefinition88(InProcessRouteRegistry83.Signal info)=>info.RecordIds.Count>0&&
''')

edit("NativeMapNameSource.External98.cs", '''        if (root.TryGetProperty("trackmarkAliases", out var trackmarkAliases))
''', '''        string mapId = Path.GetFileName(Path.TrimEndingDirectorySeparator(directory));
        RouteCatalogues98.EnsureRegistered(directory);
        if (RouteCatalogues98.DeclaredFormat(mapId, "trackDirection") == RouteCatalogues98.ClassicTrackside &&
            RouteCatalogues98.DeclaredFile(mapId, "signalAdmission") is not null)
        {
            foreach (var (alias, id) in NativeDefaultSignalBindings83.Load(directory).OriginalAliases98())
            {
                string key = "route:" + alias;
                if (!result._records.TryGetValue(id, out var actor) || actor.Family != NativeMapNameFamily.Trackside ||
                    result._actors.TryGetValue(key, out var existing) && existing.Identity != id)
                    throw new InvalidDataException("Classic signal alias does not match its original OBS actor: " + alias);
                result._actors.TryAdd(key, actor);
            }
        }
        if (root.TryGetProperty("trackmarkAliases", out var trackmarkAliases))
''')
