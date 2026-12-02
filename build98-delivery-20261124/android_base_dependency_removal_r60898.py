"""Protect authored base dependencies during Android queued removal and restart."""

edit('AndroidLocalContentRestart98.cs', r'''                ApplyAndroidLocalRemovals98(state, userData, removals, legacy, index, result);''',
    r'''                ApplyAndroidLocalRemovals98(assets, state, userData, removals, legacy, index, result);''')

edit('AndroidLocalContentRestart98.cs', r'''    internal static string QueueAndroidLocalRemoval98(string? state, string kuid)
    {
        try''',
    r'''    internal static string QueueAndroidLocalRemoval98(string? state, string kuid)
        => QueueAndroidLocalRemovalCore98(null, state, kuid);

    internal static string QueueAndroidLocalRemovalFromAssets98(string assets, string? state, string kuid)
        => QueueAndroidLocalRemovalCore98(assets, state, kuid);

    private static string QueueAndroidLocalRemovalCore98(string? assets, string? state, string kuid)
    {
        try''')

edit('AndroidLocalContentRestart98.cs', r'''
                var row = AndroidRemovalTarget98(state, index, legacy, key);''',
    r'''
                var row = AndroidRemovalTarget98(state, index, legacy, key,
                    assets is null ? null : new(() => AndroidRemovalStock98(assets, userData)));''')

edit('AndroidLocalContentRestart98.cs', r'''    private static void ApplyAndroidLocalRemovals98(string state, string userData, string pending, string legacy,''',
    r'''    private static void ApplyAndroidLocalRemovals98(string assets, string state, string userData, string pending, string legacy,''')

edit('AndroidLocalContentRestart98.cs', r'''            foreach (string marker in Directory.EnumerateFiles(pending, "*.json").Order(StringComparer.Ordinal))''',
    r'''            var stock = new Lazy<HashSet<SurveyorNativeKuid>>(() => AndroidRemovalStock98(assets, userData));
            foreach (string marker in Directory.EnumerateFiles(pending, "*.json").Order(StringComparer.Ordinal))''')

edit('AndroidLocalContentRestart98.cs', r'''
                    var row = AndroidRemovalTarget98(state, index, legacy, key);''',
    r'''
                    var row = AndroidRemovalTarget98(state, index, legacy, key, stock);''')

edit('AndroidLocalContentRestart98.cs', r'''    private static JsonObject? AndroidRemovalTarget98(string? state, JsonObject index, string legacy, SurveyorNativeKuid key)
    {''',
    r'''    private static HashSet<SurveyorNativeKuid> AndroidRemovalStock98(string assets, string userData)
    {
        var known = PortableBuiltIns98(assets);
        known.UnionWith(PortablePreparedVehicleKeys98(userData));
        return known;
    }

    private static JsonObject? AndroidRemovalTarget98(string? state, JsonObject index, string legacy,
        SurveyorNativeKuid key, Lazy<HashSet<SurveyorNativeKuid>>? stock)
    {''')

edit('AndroidLocalContentRestart98.cs', r'''        foreach (var dependent in current.Concat(CheckedRows(old)))
        {
            if (ReferenceEquals(dependent, row)) continue;
            var dependencies = dependent["dependencies"] as JsonArray
                ?? throw new InvalidDataException("Could not verify the dependencies in the installed asset index.");
            if (dependencies.Any(reference => PortableKey98(reference?.GetValue<string>()) == key))
                throw new InvalidDataException($"Installed asset {IndexedKuid98(dependent)} requires {key}.");
        }''',
    r'''        var retained = current.Concat(CheckedRows(old)).Where(item => !ReferenceEquals(item, row)).ToArray();
        bool SameFamily(SurveyorNativeKuid other) => other.User == key.User && other.Content == key.Content;
        bool? baseStillAvailable = null;
        bool RemovalLosesReference98(SurveyorNativeKuid requested)
        {
            if (requested.Version != 0) return requested == key;
            if (!SameFamily(requested)) return false;
            baseStillAvailable ??= retained.Any(item => SameFamily(IndexedKuid98(item))) ||
                stock?.Value.Any(candidate => candidate != key && SameFamily(candidate)) == true;
            return baseStillAvailable == false;
        }

        foreach (var dependent in retained)
        {
            var dependencies = dependent["dependencies"] as JsonArray
                ?? throw new InvalidDataException("Could not verify the dependencies in the installed asset index.");
            foreach (var reference in dependencies)
            {
                var requested = PortableKey98(reference?.GetValue<string>());
                if (RemovalLosesReference98(requested))
                    throw new InvalidDataException($"Installed asset {IndexedKuid98(dependent)} requires {requested}; removing {key} leaves no match.");
            }
        }''')

edit('TrainzLabWindow.ImportedContent98.cs', r'''_importedRemoval98 = Task.Run(() => AssetLoader.QueueAndroidLocalRemoval98(_options.StateDir, portable.Kuid));''',
    r'''_importedRemoval98 = Task.Run(() => AssetLoader.QueueAndroidLocalRemovalFromAssets98(_options.AssetsDir, _options.StateDir, portable.Kuid));''')

edit('AndroidLocalContentRestart98.cs', r'''        CheckAndroidRetainedWorlds98(state, key, kind);''',
    r'''        CheckAndroidRetainedWorlds98(state, key, kind, RemovalLosesReference98);''')

edit('AndroidLocalContentRestart98.cs', r'''    private static void CheckAndroidRetainedWorlds98(string? state, SurveyorNativeKuid key, string kind)''',
    r'''    private static void CheckAndroidRetainedWorlds98(string? state, SurveyorNativeKuid key, string kind,
        Func<SurveyorNativeKuid, bool> losesDeclaredReference)''')

edit('AndroidLocalContentRestart98.cs', r'''            return ImportedContentInventory98.ConfigReferences(config, default).ContainsKey(key);''',
    r'''            return ImportedContentInventory98.ConfigReferences(config, default).Keys.Any(losesDeclaredReference);''')
