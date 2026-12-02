"""Show verified loose-map preparation in Imported Content before runtime admission."""

add("PreparedLegacyMapInventory98.cs")

edit("ImportedContentInventory98.cs", '''        var baseDependencies = BaseDependencies98(items, builtIn);
        var rows = items.Values.Select(item => new ImportedContentRow98(item.Key.ToString(), item.Name, item.Kind,''', '''        IReadOnlyList<PreparedLegacyMapInventory98.Map> preparedMaps = [];
        TryRead(() => preparedMaps = PreparedLegacyMapInventory98.Read(userData));
        var displayItems = items.Values.Concat(preparedMaps.Where(map => !items.ContainsKey(map.Key))
            .Select(map => new Item(map.Key, map.Name, "map", map.Bytes, null, null, map.References)
            {
                Description = "Source prepared. A playable route requires the route assets and runtime bindings.",
                InstalledUtc = map.PreparedUtc
            })).ToArray();
        var baseDependencies = BaseDependencies98(displayItems, items, builtIn);
        var rows = displayItems.Select(item => new ImportedContentRow98(item.Key.ToString(), item.Name, item.Kind,''')

edit("ImportedContentInventory98.cs", '''    private static Dictionary<SurveyorNativeKuid, (bool Local, SurveyorNativeKuid? Unique)> BaseDependencies98(
        IReadOnlyDictionary<SurveyorNativeKuid, Item> items, HashSet<SurveyorNativeKuid> builtIn)
    {
        var missingBases = items.Values.SelectMany(item => item.References.Keys)''', '''    private static Dictionary<SurveyorNativeKuid, (bool Local, SurveyorNativeKuid? Unique)> BaseDependencies98(
        IEnumerable<Item> displayed, IReadOnlyDictionary<SurveyorNativeKuid, Item> items, HashSet<SurveyorNativeKuid> builtIn)
    {
        var missingBases = displayed.SelectMany(item => item.References.Keys)''')
