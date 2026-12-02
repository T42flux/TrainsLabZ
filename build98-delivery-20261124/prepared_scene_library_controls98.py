"""List admitted runtime routes in Imported Content and withdraw exact revisions on restart."""

add("PreparedRuntimeSceneLibrary98.cs")

edit("PreparedRuntimeScenes98.cs", '''public static class PreparedRuntimeScenes98''',
     '''public static partial class PreparedRuntimeScenes98''')

edit("PreparedRuntimeScenes98.cs", '''        string selection = Path.Combine(inbox, ".active", queued.Map);
        UserSessionRegistry93.NoLinks(selection);
        Directory.CreateDirectory(Path.GetDirectoryName(selection)!);
        string pendingSelection = selection + ".pending-" + Guid.NewGuid().ToString("N");
        try
        {
            File.WriteAllText(pendingSelection, digest);
            File.Move(pendingSelection, selection, overwrite: true);
        }
        finally { if (File.Exists(pendingSelection)) File.Delete(pendingSelection); }
        return true;''', '''        using var gate = OpenStartupLock98(Store98(state), cancellation);
        string withdrawal = Withdrawal98(inbox, queued.Map, digest);
        UserSessionRegistry93.NoLinks(withdrawal);
        PublishSelector98(Member(inbox, ".active/" + queued.Map), digest);
        if (File.Exists(withdrawal)) File.Delete(withdrawal);
        return true;''')

edit("PreparedRuntimeScenes98.cs", '''            string store = Path.Combine(PlayerDataLayout98.LocalRoutes(state), "prepared-runtime98");
            UserSessionRegistry93.NoLinks(store);
            Directory.CreateDirectory(store);
            string guard = Path.Combine(store, "startup.lock");
            UserSessionRegistry93.NoLinks(guard);
            using var gate = new FileStream(guard, FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);''',
     '''            string store = Store98(state);
            using var gate = OpenStartupLock98(store);''')

edit("PreparedRuntimeScenes98.cs", '''        var folders = Directory.EnumerateDirectories(inbox).Where(path => !Path.GetFileName(path).StartsWith('.'));''',
     '''        var withdrawals = ApplyLibraryRemovals98(inbox);
        var folders = Directory.EnumerateDirectories(inbox).Where(path => !Path.GetFileName(path).StartsWith('.'));''')

edit("PreparedRuntimeScenes98.cs", '''                if (packages.Any(previous => previous.Digest == package.Digest)) continue;''',
     '''                if (withdrawals.Contains((package.Map, package.Digest)) ||
                    packages.Any(previous => previous.Digest == package.Digest)) continue;''')

edit("ImportedContentInventory98.cs", '''    public string? RailyardManifestSha256 { get; init; }
}''', '''    public string? RailyardManifestSha256 { get; init; }
    internal PreparedRuntimeScenes98.LibraryRoute? RuntimeRoute { get; init; }
}''')

edit("ImportedContentInventory98.cs", '''        internal string? RailyardManifestSha256 { get; init; }
        internal HashSet''', '''        internal string? RailyardManifestSha256 { get; init; }
        internal PreparedRuntimeScenes98.LibraryRoute? RuntimeRoute { get; init; }
        internal HashSet''')

edit("ImportedContentInventory98.cs", '''        IReadOnlyList<PreparedLegacyMapInventory98.Map> preparedMaps = [];''',
     '''        TryRead(() =>
        {
            foreach (var route in PreparedRuntimeScenes98.Library98(assetsDirectory, stateDirectory))
            {
                var key = AssetLoader.ImportedContentKey98(route.Kuid);
                Dictionary<SurveyorNativeKuid, SurveyorNativeKuid> references = [];
                string author = "";
                if (route.Config is { } path && route.ConfigSha is { } sha)
                    TryRead(() =>
                    {
                        var config = new SurveyorNativeConfig(PreparedLocalVehicleStore98.Read(path, 1024 * 1024, sha));
                        if (config.ReadKuid("kuid") != key)
                            throw new InvalidDataException("Prepared runtime route config names a different KUID.");
                        references = ConfigReferences(config, key);
                        author = Creator98(config);
                    });
                items[key] = new(key, route.Name, "map", route.Bytes, null, null, references)
                {
                    RuntimeRoute = route, InstalledUtc = route.InstalledUtc, Author = author,
                    Description = "Installed prepared runtime route."
                };
            }
        });

        IReadOnlyList<PreparedLegacyMapInventory98.Map> preparedMaps = [];''')

edit("ImportedContentInventory98.cs", '''                CategoryArt = item.CategoryArt
            })''', '''                CategoryArt = item.CategoryArt, RuntimeRoute = item.RuntimeRoute
            })''')

edit("TrainzLabWindow.ImportedContent98.cs", '''        else if (_options.PickLocalKuidPackage98 is not null &&
            _importedSelected98 is { Kind: "scenery" or "track" or "trackside" or "groundtexture" or "consist" } portable)
            Button("remove", "Remove on Restart",
                new(footer.X + footer.W - 193 * d, footer.Y + (footer.H - 41 * d) / 2, 193 * d, 41 * d),
                () =>
                {
                    _importedStatus98 = "Checking whether this asset can be removed...";
                    _importedRemoval98 = Task.Run(() => AssetLoader.QueueAndroidLocalRemovalFromAssets98(_options.AssetsDir, _options.StateDir, portable.Kuid));
                }, enabled: _importedRemoval98 is null);''', '''        else if (_importedSelected98 is { RuntimeRoute: { } route })
            RemoveButton(() => PreparedRuntimeScenes98.QueueLibraryRemoval98(_options.AssetsDir, _options.StateDir,
                route.Map, route.Digest));
        else if (_options.PickLocalKuidPackage98 is not null &&
            _importedSelected98 is { Kind: "scenery" or "track" or "trackside" or "groundtexture" or "consist" } portable)
            RemoveButton(() => AssetLoader.QueueAndroidLocalRemovalFromAssets98(_options.AssetsDir, _options.StateDir, portable.Kuid));

        void RemoveButton(Func<string> queue) => Button("remove", "Remove on Restart",
            new(footer.X + footer.W - 193 * d, footer.Y + (footer.H - 41 * d) / 2, 193 * d, 41 * d),
            () =>
            {
                _importedStatus98 = "Checking whether this asset can be removed...";
                _importedRemoval98 = Task.Run(queue);
            }, enabled: _importedRemoval98 is null);''')
