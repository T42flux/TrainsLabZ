"""Recognize the installed original bridge road alias during portable dependency admission."""

packages = "LocalKuidPackages98.cs"
edit(packages,
     '''                var builtIn = PortableBuiltIns98(assets);
                while (packages.Length != 0)''',
     '''                var builtIn = PortableBuiltIns98(assets);
                var bridgeRoadAlias = PortableBridgeRoadAlias98(assets, builtIn)?.Requested;
                while (packages.Length != 0)''')
edit(packages,
     '''                            AdmitLocalKuidPackage98(package, local, localIndex, legacyIndex, builtIn, textures, ground, startup, assets);''',
     '''                            AdmitLocalKuidPackage98(package, local, localIndex, legacyIndex, builtIn, textures, ground, startup, assets, bridgeRoadAlias);''')
edit(packages,
     '''    private static void AdmitLocalKuidPackage98(string package, string local, string localIndex, string legacyIndex,
        HashSet<SurveyorNativeKuid> builtIn, Dictionary<string, TextureImage> textures, GroundData? ground, bool startup, string assets)''',
     '''    internal static (SurveyorNativeKuid Requested, SurveyorNativeKuid Selected)? PortableBridgeRoadAlias98(
        string assets, HashSet<SurveyorNativeKuid> builtIn)
    {
        // mobile-1.ja config of -1:9100614 explicitly obsoletes -1:100614:127.
        // The typed original spline supplement exposes the old key to the stock bridge.
        var physical = PortableKey98(-1, 9100614, 127);
        if (!builtIn.Contains(physical) ||
            OriginalSplineSupplementDirectory98(Path.Combine(assets, "catalog")) is not { } directory)
            return null;

        string catalog = Path.Combine(directory, "spline_assets.json");
        string meshes = Path.Combine(directory, "meshes.bin");
        try
        {
            UserSessionRegistry93.NoLinks(catalog);
            UserSessionRegistry93.NoLinks(meshes);
            if (!File.Exists(catalog) || !File.Exists(meshes) || new FileInfo(catalog).Length > 2 * KuidMiB98)
                return null;
            using var document = JsonDocument.Parse(File.ReadAllBytes(catalog));
            if (document.RootElement.TryGetProperty("-1:100614", out var road) &&
                road.GetProperty("class").GetString() == "road" &&
                road.GetProperty("meshes").EnumerateArray().Any(mesh => mesh.GetProperty("file").GetString() == "road_bridge.im"))
                return (PortableKey98(-1, 100614, 127), physical);
        }
        catch (Exception error) when (LocalAddonDataError98(error) || error is InvalidOperationException)
        {
            // An unavailable catalogue leaves the authored dependency pending.
        }
        return null;
    }

    private static void AdmitLocalKuidPackage98(string package, string local, string localIndex, string legacyIndex,
        HashSet<SurveyorNativeKuid> builtIn, Dictionary<string, TextureImage> textures, GroundData? ground,
        bool startup, string assets, SurveyorNativeKuid? bridgeRoadAlias)''')
edit(packages,
     '''        available.UnionWith(known.Select(key => new SurveyorNativeKuid(key.Content, key.PackedUser & 0x01ffffffu)));
        foreach (var row in incoming)''',
     '''        available.UnionWith(known.Select(key => new SurveyorNativeKuid(key.Content, key.PackedUser & 0x01ffffffu)));
        if (bridgeRoadAlias is { } obsolete) available.Add(obsolete);
        foreach (var row in incoming)''')

inventory = "ImportedContentInventory98.cs"
edit(inventory,
     '''        HashSet<SurveyorNativeKuid> builtIn = [];
        TryRead(() => builtIn = AssetLoader.ImportedContentBuiltIns98(assetsDirectory));''',
     '''        HashSet<SurveyorNativeKuid> builtIn = [];
        (SurveyorNativeKuid Requested, SurveyorNativeKuid Selected)? bridgeRoadAlias = null;
        TryRead(() =>
        {
            builtIn = AssetLoader.ImportedContentBuiltIns98(assetsDirectory);
            bridgeRoadAlias = AssetLoader.PortableBridgeRoadAlias98(assetsDirectory, builtIn);
        });''')
edit(inventory,
     '''                .Select(pair => Dependency(pair.Key, pair.Value, item.EmbeddedReferences.Contains(pair.Key), items, builtIn)).ToArray()),''',
     '''                .Select(pair => Dependency(pair.Key, pair.Value, item.EmbeddedReferences.Contains(pair.Key), items, builtIn, bridgeRoadAlias)).ToArray()),''')
edit(inventory,
     '''        IReadOnlyDictionary<SurveyorNativeKuid, Item> items, HashSet<SurveyorNativeKuid> builtIn)
    {
        // A differing key here is an explicit, verified as-bundled binding in the vehicle manifest.
        if (embedded) return new(asked.ToString(), ImportedContentDependencyStatus98.Installed) { ResolvedKuid = selected.ToString() };
        var status = items.ContainsKey(asked) ? ImportedContentDependencyStatus98.Installed : builtIn.Contains(asked)
            ? ImportedContentDependencyStatus98.BuiltIn : ImportedContentDependencyStatus98.Missing;
        return new(asked.ToString(), status) { ResolvedKuid = status == ImportedContentDependencyStatus98.Missing ? null : asked.ToString() };
    }''',
     '''        IReadOnlyDictionary<SurveyorNativeKuid, Item> items, HashSet<SurveyorNativeKuid> builtIn,
        (SurveyorNativeKuid Requested, SurveyorNativeKuid Selected)? bridgeRoadAlias)
    {
        // A differing key here is an explicit, verified as-bundled binding in the vehicle manifest.
        if (embedded) return new(asked.ToString(), ImportedContentDependencyStatus98.Installed) { ResolvedKuid = selected.ToString() };
        var status = items.ContainsKey(asked) ? ImportedContentDependencyStatus98.Installed : builtIn.Contains(asked)
            ? ImportedContentDependencyStatus98.BuiltIn : ImportedContentDependencyStatus98.Missing;
        if (status == ImportedContentDependencyStatus98.Missing && bridgeRoadAlias is { } alias && alias.Requested == asked)
            return new(asked.ToString(), ImportedContentDependencyStatus98.BuiltIn) { ResolvedKuid = alias.Selected.ToString() };
        return new(asked.ToString(), status) { ResolvedKuid = status == ImportedContentDependencyStatus98.Missing ? null : asked.ToString() };
    }''')
