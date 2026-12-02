"""Report the same base KUID availability in Imported Content as the inbox admits."""

inventory = "ImportedContentInventory98.cs"
edit(inventory,
     '''        var rows = items.Values.Select(item => new ImportedContentRow98(item.Key.ToString(), item.Name, item.Kind,''',
     '''        var baseDependencies = BaseDependencies98(items, builtIn);
        var rows = items.Values.Select(item => new ImportedContentRow98(item.Key.ToString(), item.Name, item.Kind,''')
edit(inventory,
     '''                .Select(pair => Dependency(pair.Key, pair.Value, item.EmbeddedReferences.Contains(pair.Key), items, builtIn, bridgeRoadAlias)).ToArray()),''',
     '''                .Select(pair => Dependency(pair.Key, pair.Value, item.EmbeddedReferences.Contains(pair.Key), items,
                    builtIn, bridgeRoadAlias, baseDependencies)).ToArray()),''')
edit(inventory,
     '''    private static ImportedContentDependency98 Dependency(SurveyorNativeKuid asked, SurveyorNativeKuid selected, bool embedded,
        IReadOnlyDictionary<SurveyorNativeKuid, Item> items, HashSet<SurveyorNativeKuid> builtIn,
        (SurveyorNativeKuid Requested, SurveyorNativeKuid Selected)? bridgeRoadAlias)''',
     '''    private static Dictionary<SurveyorNativeKuid, (bool Local, SurveyorNativeKuid? Unique)> BaseDependencies98(
        IReadOnlyDictionary<SurveyorNativeKuid, Item> items, HashSet<SurveyorNativeKuid> builtIn)
    {
        var missingBases = items.Values.SelectMany(item => item.References.Keys)
            .Where(key => key.Version == 0 && !items.ContainsKey(key) && !builtIn.Contains(key)).ToHashSet();
        var available = new Dictionary<SurveyorNativeKuid, (bool Local, SurveyorNativeKuid? Unique)>();
        if (missingBases.Count == 0) return available;

        foreach (var key in items.Keys.Concat(builtIn).Distinct())
        {
            var baseKey = new SurveyorNativeKuid(key.Content, key.PackedUser & 0x01ffffffu);
            if (!missingBases.Contains(baseKey)) continue;
            bool local = items.ContainsKey(key);
            available[baseKey] = available.TryGetValue(baseKey, out var previous) ? (previous.Local || local, null) : (local, key);
        }
        return available;
    }

    private static ImportedContentDependency98 Dependency(SurveyorNativeKuid asked, SurveyorNativeKuid selected, bool embedded,
        IReadOnlyDictionary<SurveyorNativeKuid, Item> items, HashSet<SurveyorNativeKuid> builtIn,
        (SurveyorNativeKuid Requested, SurveyorNativeKuid Selected)? bridgeRoadAlias,
        IReadOnlyDictionary<SurveyorNativeKuid, (bool Local, SurveyorNativeKuid? Unique)> baseDependencies)''')
edit(inventory,
     '''        if (status == ImportedContentDependencyStatus98.Missing && bridgeRoadAlias is { } alias && alias.Requested == asked)
            return new(asked.ToString(), ImportedContentDependencyStatus98.BuiltIn) { ResolvedKuid = alias.Selected.ToString() };
        return new(asked.ToString(), status)''',
     '''        if (status == ImportedContentDependencyStatus98.Missing && bridgeRoadAlias is { } alias && alias.Requested == asked)
            return new(asked.ToString(), ImportedContentDependencyStatus98.BuiltIn) { ResolvedKuid = alias.Selected.ToString() };
        if (status == ImportedContentDependencyStatus98.Missing && baseDependencies.TryGetValue(asked, out var candidate))
            return new(asked.ToString(), candidate.Local ? ImportedContentDependencyStatus98.Installed : ImportedContentDependencyStatus98.BuiltIn)
                { ResolvedKuid = candidate.Unique?.ToString() };
        return new(asked.ToString(), status)''')
