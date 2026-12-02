"""Connect native Classic map/profile preparation to the ordinary shared source receivers."""

exec(compile(open("build98-delivery-20261124/classic_raw_route_native_inputs98.py", encoding="utf-8").read(),
             "classic_raw_route_native_inputs98.py", "exec"))

source = "ClassicSourceImports98.cs"
archive = "ClassicSourceImports98.Cdp.cs"

edit(source, """    public static bool TryQueue(string userData, Stream source, CancellationToken cancellation = default)
""", """    public static bool TryQueue(string userData, Stream source, CancellationToken cancellation = default, string? routeStock = null)
""")
edit(source, """        PrepareDocument(header, body, cancellation).Publish(userData, cancellation);
""", """        PrepareDocument(header, body, cancellation).Publish(userData, routeStock, cancellation);
""")
edit(source, """    public static void QueueFolder(string userData, string rootName, IEnumerable<(string Name, Func<Stream> Open)> members,
        CancellationToken cancellation = default)
""", """    public static void QueueFolder(string userData, string rootName, IEnumerable<(string Name, Func<Stream> Open)> members,
        CancellationToken cancellation = default, string? routeStock = null)
""")
edit(source, """            var key = vehicle?.Key ?? ValidateCompanionOwner(kind, configName, config, expected);
""", """            var key = vehicle?.Key ?? (IsRouteOwner(kind)
                ? ClassicSourceGroundTextures98.ReadRawRouteOwnerKey98(kind, configName, config, expected)
                : ValidateCompanionOwner(kind, configName, config, expected));
""")
edit(source, """            if (vehicle is not null) batch.AddVehicleSource(new(vehicle, source, null), cancellation);
            else batch.AddPrepared(ConvertCompanionOwner(kind, source, key, null, cancellation));
        }
        batch.Publish(userData, cancellation);
""", """            if (vehicle is not null) batch.AddVehicleSource(new(vehicle, source, null), cancellation);
            else if (IsRouteOwner(kind)) batch.AddRouteSource(kind, key, source);
            else
            {
                batch.AddPrepared(ConvertCompanionOwner(kind, source, key, null, cancellation));
                if (kind == "groundtexture") batch.AddRoutePaint(key, source);
            }
        }
        batch.Publish(userData, routeStock, cancellation);
""")
edit(source, """    private static string ReadKind(string configName, byte[] bytes)
""", """    private static bool IsRouteOwner(string kind) => kind is "map" or "profile";

    private static string ReadKind(string configName, byte[] bytes)
""")
edit(source, """            return kind is "groundtexture" or "consist" or "scenery" or "track" or "bridge" or "mospeedboard" or "mosignal" ||
""", """            return IsRouteOwner(kind) || kind is "groundtexture" or "consist" or "scenery" or "track" or "bridge" or "mospeedboard" or "mosignal" ||
""")
edit(archive, """        var key = vehicle?.Key ?? ValidateCompanionOwner(kind, name, bytes, expected);
""", """        var key = vehicle?.Key ?? (IsRouteOwner(kind)
            ? ClassicSourceGroundTextures98.ReadRawRouteOwnerKey98(kind, name, bytes, expected)
            : ValidateCompanionOwner(kind, name, bytes, expected));
""")
edit(archive, """        if (vehicle is not null) batch.AddVehicleSource(new(vehicle, input, downloadStationId), cancellation);
        else batch.AddPrepared(ConvertCompanionOwner(kind, input, key, downloadStationId, cancellation));
""", """        if (vehicle is not null) batch.AddVehicleSource(new(vehicle, input, downloadStationId), cancellation);
        else if (IsRouteOwner(kind)) batch.AddRouteSource(kind, key, input);
        else
        {
            batch.AddPrepared(ConvertCompanionOwner(kind, input, key, downloadStationId, cancellation));
            if (kind == "groundtexture") batch.AddRoutePaint(key, input);
        }
""")
edit(source, """        private int contentsBytes;
        private long decodedBytes;
""", """        private int contentsBytes;
        private long decodedBytes;
        private readonly Dictionary<SurveyorNativeKuid, (string Kind, ClassicRawRouteNative98.Owner Source)> routeSources = [];
        private readonly Dictionary<string, Dictionary<string, byte[]>> routePaint = new(StringComparer.Ordinal);

        internal void AddRouteSource(string kind, SurveyorNativeKuid key, Dictionary<string, byte[]> input)
        {
            if (!routeSources.TryAdd(key, (kind, ClassicRawRouteNative98.ReadOwner(kind, input, key))))
                throw new InvalidDataException("Repeated exact Classic route/profile KUID: " + key);
        }

        internal void AddRoutePaint(SurveyorNativeKuid key, Dictionary<string, byte[]> input) => routePaint.Add(key.ToString(), input);
""")
edit(source, """            available.UnionWith(vehicleSources.Keys);
            if (declared is not null && !declared.SetEquals(available))
""", """            available.UnionWith(vehicleSources.Keys);
            available.UnionWith(routeSources.Keys);
            if (declared is not null && !declared.SetEquals(available))
""")
edit(source, """            if (!references.IsSubsetOf(available))
""", """            foreach (var row in routeSources.Values)
            {
                available.UnionWith((row.Source.Dependencies ?? []).Select(AssetLoader.ImportedContentKey98));
                if (row.Source.LinkedMap is { } map) available.Add(map);
                if (row.Source.Water is { } water) available.Add(water);
                if (row.Source.Region is { } region) available.Add(region);
            }
            if (!references.IsSubsetOf(available))
""")
edit(source, """        internal void Publish(string userData, CancellationToken cancellation)
        {
            if (vehicleSources.Count != 0)""", """        internal void Publish(string userData, string? routeStock, CancellationToken cancellation)
        {
            if (routeSources.Count != 0)
            {
                PublishRoute(userData, routeStock, cancellation);
                return;
            }
            if (vehicleSources.Count != 0)""")
edit(source, """        private void Add(ClassicSourceGroundTextures98.Registration row, bool preparedVehicle = false)
""", """        private void PublishRoute(string userData, string? stock, CancellationToken cancellation)
        {
            if (string.IsNullOrWhiteSpace(stock))
                throw new InvalidDataException("Classic route and profile preparation needs the installed stock assets.");
            var maps = routeSources.Values.Where(row => row.Kind == "map").Select(row => row.Source).ToArray();
            var profiles = routeSources.Values.Where(row => row.Kind == "profile").Select(row => row.Source).ToArray();
            if (maps.Length != 1 || profiles.Length == 0)
                throw new InvalidDataException("Select one Classic map with its exact linked authored profile or profiles.");
            if (vehicleSources.Count != 0 || rows.Any(row => row.Kind != "groundtexture" || routeSources.ContainsKey(Key(row))))
                throw new InvalidDataException("A raw Classic route drop may only include its linked profiles and exact required paint providers.");
            try
            {
                var scene = ClassicRawRouteNative98.Prepare(stock, maps[0], profiles,
                    ClassicRawRouteNative98.InstalledTrackMaterials(stock), routePaint, cancellation);
                scene.Queue(userData, cancellation);
            }
            catch (Exception error) when (error is NotSupportedException or ArgumentException or JsonException or
                KeyNotFoundException or InvalidOperationException or OverflowException or FormatException)
            {
                throw new InvalidDataException("Classic route preparation could not complete: " + error.Message, error);
            }
        }

        private void Add(ClassicSourceGroundTextures98.Registration row, bool preparedVehicle = false)
""")

windows = "WindowsClassicSourceDrops98.cs"
edit(windows, """    internal static void Queue(string userData, string source)
""", """    internal static void Queue(string userData, string source, string? routeStock = null)
""")
edit(windows, """        Complete(userData, Path.GetDirectoryName(source)!, pending);
""", """        Complete(userData, Path.GetDirectoryName(source)!, pending, routeStock);
""")
edit(windows, """    internal static void Resume(string userData, string inbox)
""", """    internal static void Resume(string userData, string inbox, string? routeStock = null)
""")
edit(windows, """            try { Complete(userData, inbox, pending); }
""", """            try { Complete(userData, inbox, pending, routeStock); }
""")
edit(windows, """    private static void Complete(string userData, string inbox, string pending)
""", """    private static void Complete(string userData, string inbox, string pending, string? routeStock)
""")
edit(windows, """                ClassicSourceImports98.QueueFolder(userData, name, FolderMembers(source));
""", """                ClassicSourceImports98.QueueFolder(userData, name, FolderMembers(source), routeStock: routeStock);
""")
edit(windows, """                if (!ClassicSourceImports98.TryQueue(userData, input))
""", """                if (!ClassicSourceImports98.TryQueue(userData, input, routeStock: routeStock))
""")

inbox = "PartitionedNativeProfileImports98.Archive.cs"
edit(inbox, """    internal static void QueueWindowsDropInputs(string state)
""", """    internal static void QueueWindowsDropInputs(string state, string? routeStock = null)
""")
edit(inbox, """        try { WindowsClassicSourceDrops98.Resume(userData, inbox); }
""", """        try { WindowsClassicSourceDrops98.Resume(userData, inbox, routeStock); }
""")
edit(inbox, """                    WindowsClassicSourceDrops98.Queue(userData, source);
""", """                    WindowsClassicSourceDrops98.Queue(userData, source, routeStock);
""")
edit(inbox, """                    try { WindowsClassicSourceDrops98.Queue(userData, source); }
""", """                    try { WindowsClassicSourceDrops98.Queue(userData, source, routeStock); }
""")
edit("AndroidLocalContentRestart98.cs", """    private static void ApplyLocalContentAtStartup98(string assets, string state, bool windowsDrops)
""", """    internal static void PrepareDesktopLocalContentInputs98(string stock, string state)
    {
        try { PartitionedNativeProfileImports98.QueueWindowsDropInputs(state, stock); }
        catch (Exception error) when (LocalAddonDataError98(error))
        { DebugLog.Add(DebugSeverity.Warning, "local-content-startup", error.Message); }
    }

    internal static void ApplyDesktopPublishedLocalContentAtStartup98(string assets, string state)
        => ApplyLocalContentAtStartup98(assets, state, windowsDrops: false);

    private static void ApplyLocalContentAtStartup98(string assets, string state, bool windowsDrops)
""")
edit("Program.cs", """                assetsDir = PreparedRuntimeScenes98.Resolve(assetsDir, stateDir);
                Assets.AssetLoader.ApplyDesktopLocalContentAtStartup98(assetsDir, stateDir);
""", """                string player = UserSessionSourceCoordinator93.StateRoot(stateDir);
                if (OperatingSystem.IsWindows())
                    Assets.AssetLoader.PrepareDesktopLocalContentInputs98(assetsDir, player);
                assetsDir = PreparedRuntimeScenes98.Resolve(assetsDir, stateDir);
                if (OperatingSystem.IsWindows())
                    Assets.AssetLoader.ApplyDesktopPublishedLocalContentAtStartup98(assetsDir, player);
                else
                    Assets.AssetLoader.ApplyDesktopLocalContentAtStartup98(assetsDir, stateDir);
""")
