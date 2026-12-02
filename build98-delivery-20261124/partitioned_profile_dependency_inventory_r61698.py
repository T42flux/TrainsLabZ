"""Expose retained profile config references through Imported Content."""

edit("PartitionedNativeProfileImports98.cs", r'''    private static string[] Candidates(string root)''', r'''    internal static IEnumerable<(Profile Profile, IReadOnlySet<string> Dependencies)> InstalledDependencyInventory98(
        string sessionsDirectory)
    {
        foreach (string folder in Candidates(Path.Combine(sessionsDirectory, "partitioned-native")))
        {
            Profile profile;
            var dependencies = new HashSet<string>(StringComparer.Ordinal);
            try
            {
                string digest = Path.GetFileName(folder);
                var capture = ReadVerifiedReceipt(folder, digest);
                profile = ReadProfile(folder, digest, capture, rehash: true, dependencies);
                dependencies.Remove(profile.Identity);
                dependencies.Add(profile.Route);
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException or
                JsonException or InvalidOperationException or KeyNotFoundException or ArgumentException or OverflowException)
            {
                DebugLog.Add(DebugSeverity.Warning, "partitioned-profile-inventory", error.Message);
                continue;
            }
            yield return (profile, dependencies);
        }
    }

    private static string[] Candidates(string root)''')

edit("PartitionedNativeProfileImports98.cs", r'''    private static Profile ReadProfile(string folder, string digest, Capture capture, bool rehash)''',
    r'''    private static Profile ReadProfile(string folder, string digest, Capture capture, bool rehash,
        HashSet<string>? dependencies = null)''')
edit("PartitionedNativeProfileImports98.cs", r'''        var config = ReadConfig(Path.Combine(folder, "config.txt"));''',
    r'''        var config = ReadConfig(Path.Combine(folder, "config.txt"), dependencies);''')
edit("PartitionedNativeProfileImports98.cs", r'''    private static Dictionary<string, string> ReadConfig(string path)''',
    r'''    private static Dictionary<string, string> ReadConfig(string path, HashSet<string>? dependencies)''')
edit("PartitionedNativeProfileImports98.cs", r'''        int depth = 0;
        foreach (string line in File.ReadLines(path, new UTF8Encoding(false, true)))''',
    r'''        int depth = 0;
        string pending = "", container = "";
        foreach (string line in File.ReadLines(path, new UTF8Encoding(false, true)))''')
edit("PartitionedNativeProfileImports98.cs", r'''                int separator = text.IndexOfAny([' ', '\t']);
                string name = separator < 0 ? text : text[..separator];
                if (fields.Contains(name))''',
    r'''                int separator = text.IndexOfAny([' ', '\t']);
                string name = separator < 0 ? text : text[..separator];
                if (name.Length != 0 && name[0] != '{')
                    pending = name.TrimEnd('{');
                if (fields.Contains(name))''')
edit("PartitionedNativeProfileImports98.cs", r'''                if (c == '{') depth++;
                if (c == '}' && --depth < 0) throw new InvalidDataException("Unbalanced native profile config.");''',
    r'''                if (c == '{')
                {
                    if (depth == 0) container = pending;
                    depth++;
                }
                if (c == '}' && --depth < 0) throw new InvalidDataException("Unbalanced native profile config.");
                if (dependencies is not null && c == '<' && (depth == 0 || depth == 1 && container == "kuid-table"))
                {
                    int end = text.IndexOf('>', i + 1);
                    if (end > i && end - i < 64 && InstalledRouteIdentity(text[i..(end + 1)]) is string key)
                        dependencies.Add(key);
                }''')

edit("ImportedContentInventory98.cs", r'''        internal bool Powered { get; init; }''',
    r'''        internal SurveyorNativeKuid? ExactProfileMap { get; init; }
        internal bool Powered { get; init; }''')
edit("ImportedContentInventory98.cs", r'''        var baseDependencies = BaseDependencies98(items, builtIn);''',
    r'''        bool captures = false;
        foreach (var entry in PartitionedNativeProfileImports98.InstalledDependencyInventory98(registry))
        {
            var profile = entry.Profile;
            var key = AssetLoader.ImportedContentKey98(profile.Identity);
            var map = AssetLoader.ImportedContentKey98(profile.Route);
            var refs = entry.Dependencies.Select(AssetLoader.ImportedContentKey98)
                .Where(reference => reference != key && !reference.IsNullResource97f11).ToDictionary(reference => reference);
            string preview = Path.Combine(profile.Folder, "auxiliary", "thumbnail.jpg");
            captures |= items.TryAdd(key, new(key, profile.Name, "profile",
                profile.Members.Values.Sum(member => (long)member.Bytes),
                profile.Members.ContainsKey("auxiliary/thumbnail.jpg") ? preview : null, null, refs)
            {
                ExactProfileMap = map, Description = profile.Description, InstalledUtc = File.GetCreationTimeUtc(profile.Folder)
            });
        }
        HashSet<SurveyorNativeKuid> captureMaps = [];
        if (captures) TryRead(() => captureMaps = new ShellMenuModel(assetsDirectory).Routes
            .Where(route => !route.Hidden97f1 && route.State != "unavailable")
            .Select(route => PartitionedNativeProfileImports98.InstalledRouteIdentity(route.SourceIdentity))
            .Where(identity => identity is not null).GroupBy(identity => identity!, StringComparer.Ordinal)
            .Where(group => group.Count() == 1)
            .Select(group => AssetLoader.ImportedContentKey98(group.Key)).ToHashSet());

        var baseDependencies = BaseDependencies98(items, builtIn);''')

edit("ImportedContentInventory98.cs", r'''                .Select(pair => Dependency(pair.Key, pair.Value, item.EmbeddedReferences.Contains(pair.Key), items,
                    builtIn, bridgeRoadAlias, baseDependencies)).ToArray()),''',
    r'''                .Select(pair => item.ExactProfileMap == pair.Key
                    ? ProfileMapDependency98(pair.Key, items, captureMaps)
                    : Dependency(pair.Key, pair.Value, item.EmbeddedReferences.Contains(pair.Key), items,
                        builtIn, bridgeRoadAlias, baseDependencies)).ToArray()),''')

edit("ImportedContentInventory98.cs", r'''    private static string Section(string kind, bool powered)''',
    r'''    private static ImportedContentDependency98 ProfileMapDependency98(SurveyorNativeKuid key,
        IReadOnlyDictionary<SurveyorNativeKuid, Item> items, IReadOnlySet<SurveyorNativeKuid> registeredMaps)
    {
        string kuid = key.ToString();
        if (items.TryGetValue(key, out var map) && map.Kind == "map" || registeredMaps.Contains(key))
            return new(kuid, ImportedContentDependencyStatus98.Installed) { ResolvedKuid = kuid };
        return new(kuid, ImportedContentDependencyStatus98.Missing);
    }

    private static string Section(string kind, bool powered)''')
