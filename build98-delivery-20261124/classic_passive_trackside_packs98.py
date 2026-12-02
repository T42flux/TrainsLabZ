"""Select the installed stock pack named by each prepared Classic Trackside part."""

edit("AssetLoader.cs",
    "                localAddons98.FreshSignalMeshOffset98, meshes, placements);",
    "                localAddons98, meshes, placements);")

edit("AssetLoader.ClassicInstalledTrackside98.cs",
    "        AuthoredRouteData? route, RouteCatalogues98.Entry source, int? meshOffset, IReadOnlyList<MeshData> meshes,",
    "        AuthoredRouteData? route, RouteCatalogues98.Entry source, LocalKuidAddons98 addons, IReadOnlyList<MeshData> meshes,")

edit("AssetLoader.ClassicInstalledTrackside98.cs",
    """        var checkedMeshes = new Dictionary<int, string>();""",
    """        var checkedPacks = new Dictionary<string, int?>(StringComparer.Ordinal)
        {
            [InstalledTrackObjects98.SignalDirectoryName] = addons.FreshSignalMeshOffset98,
        };
        if (root.TryGetProperty("packs", out var packs))
        {
            foreach (var pack in packs.EnumerateObject())
            {
                var (directory, member, offset) = pack.Name switch
                {
                    InstalledTrackObjects98.SpeedboardDirectoryName => (pack.Name, "entries.json.gz", addons.FreshSpeedboardMeshOffset98),
                    InstalledTrackObjects98.DecorationDirectoryName => (pack.Name, "entries.json.gz", addons.FreshDecorationMeshOffset98),
                    "track-objects98/main" => (InstalledTrackObjects98.DirectoryName, "main.json.gz", (int?)null),
                    _ => throw new InvalidDataException("Unknown Classic installed Trackside pack."),
                };
                _ = PreparedLocalVehicleStore98.Read(Path.Combine(assetsRoot, "catalog", directory, member),
                    8 * 1024 * 1024, pack.Value.GetString());
                if (!checkedPacks.TryAdd(pack.Name, offset))
                    throw new InvalidDataException("Repeated Classic installed Trackside pack.");
            }
        }

        var checkedMeshes = new Dictionary<int, string>();""")

edit("AssetLoader.ClassicInstalledTrackside98.cs",
    """            int mesh = row.GetProperty("mesh").GetInt32();
            if (mesh < 0)
                mesh = checked((meshOffset ?? throw new InvalidDataException("The installed Trackside mesh pack is missing.")) + ~mesh);""",
    """            int mesh = row.GetProperty("mesh").GetInt32();
            string pack = row.TryGetProperty("pack", out var packMember)
                ? packMember.GetString() ?? throw new InvalidDataException("Missing Classic installed Trackside pack name.")
                : InstalledTrackObjects98.SignalDirectoryName;
            if (!checkedPacks.TryGetValue(pack, out int? meshOffset))
                throw new InvalidDataException("Unpinned Classic installed Trackside pack.");
            if (mesh < 0)
                mesh = checked((meshOffset ?? throw new InvalidDataException("The installed Trackside mesh pack is missing.")) + ~mesh);
            else if (pack is not (InstalledTrackObjects98.SignalDirectoryName or "track-objects98/main"))
                throw new InvalidDataException("A portable Classic Trackside part needs a pack-local mesh index.");""")
