using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text.Json;
using TrainzLab.Engine;
using TrainzLab.Engine.Surveyor.Native;
using TrainzLab.Engine.Surveyor.TrainAuthoring;

namespace TrainzLab.Assets;

public enum ImportedContentDependencyStatus98 { Installed, BuiltIn, Missing }

public sealed record ImportedContentDependency98(string Kuid, ImportedContentDependencyStatus98 Status)
{
    public string? ResolvedKuid { get; init; }
}

public sealed record ImportedContentRow98(string Kuid, string Name, string Kind, string Section, long SizeBytes,
    IReadOnlyList<ImportedContentDependency98> Dependencies, string? ThumbnailPath, string? ModelPath)
{
    public string Description { get; init; } = "";
    public string Author { get; init; } = "";
    public DateTime InstalledUtc { get; init; }
    public bool PreparedMap { get; init; }
    public string? DownloadStationId { get; init; }
    public string? CategoryArt { get; init; }
    public string? RailyardManifestSha256 { get; init; }
    internal bool RemovablePreparedTraincar98 { get; init; }
    internal PreparedRuntimeScenes98.LibraryRoute? RuntimeRoute { get; init; }
}

public sealed class ImportedContentInventory98
{
    private sealed record Item(SurveyorNativeKuid Key, string Name, string Kind, long Bytes, string? Thumbnail,
        string? Model, IReadOnlyDictionary<SurveyorNativeKuid, SurveyorNativeKuid> References)
    {
        internal string Description { get; init; } = "";
        internal string Author { get; init; } = "";
        internal DateTime InstalledUtc { get; init; }
        internal bool PreparedMap { get; init; }
        internal string? DownloadStationId { get; init; }
        internal string? CategoryArt { get; init; }
        internal SurveyorNativeKuid? ExactProfileMap { get; init; }
        internal bool Powered { get; init; }
        internal string? RailyardManifestSha256 { get; init; }
        internal bool RemovablePreparedTraincar98 { get; init; }
        internal PreparedRuntimeScenes98.LibraryRoute? RuntimeRoute { get; init; }
        internal HashSet<SurveyorNativeKuid> EmbeddedReferences { get; init; } = [];
    }

    public IReadOnlyList<ImportedContentRow98> Rows { get; }
    public IReadOnlyList<string> Sections { get; }

    private ImportedContentInventory98(ImportedContentRow98[] rows)
    {
        Rows = Array.AsReadOnly(rows);
        Sections = Array.AsReadOnly(rows.Select(row => row.Section).Distinct().Order(StringComparer.Ordinal).ToArray());
    }

    public IReadOnlyList<ImportedContentRow98> Find(string? query, string? section = null)
    {
        string text = query?.Trim() ?? "";
        string identity = text.Trim('<', '>');
        if (identity.StartsWith("kuid2:", StringComparison.OrdinalIgnoreCase)) identity = identity[6..];
        else if (identity.StartsWith("kuid:", StringComparison.OrdinalIgnoreCase)) identity = identity[5..];
        string? exact = null;
        if (identity.Count(character => character == ':') == 2)
            TryRead(() => exact = AssetLoader.ImportedContentKey98(identity).ToString());
        return Rows.Where(row => (string.IsNullOrWhiteSpace(section) || section.Equals(row.Section, StringComparison.OrdinalIgnoreCase)) &&
            (exact is not null ? row.Kuid == exact : text.Length == 0 || row.Name.Contains(text, StringComparison.OrdinalIgnoreCase) ||
             row.Kind.Contains(text, StringComparison.OrdinalIgnoreCase) || row.Section.Contains(text, StringComparison.OrdinalIgnoreCase) ||
             row.Description.Contains(text, StringComparison.OrdinalIgnoreCase) ||
             identity.Length != 0 && row.Kuid.Contains(identity, StringComparison.Ordinal))).ToArray();
    }

    public static ImportedContentInventory98 Read(string assetsDirectory, string? stateDirectory)
    {
        // Resolve the same adopted root without running migration or index repair on this read path.
        string root = Path.TrimEndingDirectorySeparator(AppLinkPolicy95.FromOwnerRoot(UserSessionSourceCoordinator93.StateRoot(stateDirectory)));
        string userData = Path.GetFileName(root).Equals("UserData", StringComparison.OrdinalIgnoreCase)
            ? root : Path.Combine(root, "UserData");
        var items = new Dictionary<SurveyorNativeKuid, Item>();
        HashSet<SurveyorNativeKuid> builtIn = [];
        (SurveyorNativeKuid Requested, SurveyorNativeKuid Selected)? bridgeRoadAlias = null;
        TryRead(() =>
        {
            builtIn = AssetLoader.ImportedContentBuiltIns98(assetsDirectory);
            bridgeRoadAlias = AssetLoader.PortableBridgeRoadAlias98(assetsDirectory, builtIn);
        });
        string local = Path.Combine(userData, "local");
        ReadAddons(Path.Combine(local, "addons", "index.json"), Path.Combine(local, "addons"), items, builtIn);
        ReadAddons(Path.Combine(userData, "assets-index.json"), local, items, builtIn);
        TryRead(() =>
        {
            foreach (string directory in PreparedLocalVehicleStore98.Directories(userData))
                TryRead(() => AddVehicle(directory, items));
        });
        string registry = PlayerDataLayout98.ReadOnlyUserSessions98(stateDirectory);
        foreach (string directory in Directories(Path.Combine(userData, "editing", "route-inbox")))
            if (File.Exists(Path.Combine(directory, "receipt.json"))) TryRead(() => AddRoute(directory, local, registry, items));

        bool captures = false;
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

        TryRead(() =>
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

        IReadOnlyList<PreparedLegacyMapInventory98.Map> preparedMaps = [];
        TryRead(() => preparedMaps = PreparedLegacyMapInventory98.Read(userData));
        var displayItems = items.Values.Concat(preparedMaps.Where(map => !items.ContainsKey(map.Key))
            .Select(map => new Item(map.Key, map.Name, "map", map.Bytes, null, null, map.References)
            {
                Description = "Source prepared. A playable route requires the route assets and runtime bindings.",
                InstalledUtc = map.PreparedUtc,
                PreparedMap = true
            })).ToArray();
        var baseDependencies = BaseDependencies98(displayItems, items, builtIn);
        var rows = displayItems.Select(item => new ImportedContentRow98(item.Key.ToString(), item.Name, item.Kind,
            Section(item.Kind, item.Powered), item.Bytes, Array.AsReadOnly(item.References.OrderBy(pair => pair.Key.ToString(), StringComparer.Ordinal)
                .Select(pair => item.ExactProfileMap == pair.Key
                    ? ProfileMapDependency98(pair.Key, items, captureMaps)
                    : Dependency(pair.Key, pair.Value, item.EmbeddedReferences.Contains(pair.Key), items,
                        builtIn, bridgeRoadAlias, baseDependencies)).ToArray()),
            item.Thumbnail, item.Model)
            {
                Description = item.Description, RailyardManifestSha256 = item.RailyardManifestSha256,
                RemovablePreparedTraincar98 = item.RemovablePreparedTraincar98,
                Author = item.Author.Length > 0 ? item.Author : item.Key.User > 0 ? $"#{item.Key.User}" : "Unknown",
                InstalledUtc = item.InstalledUtc, PreparedMap = item.PreparedMap, DownloadStationId = item.DownloadStationId,
                CategoryArt = item.CategoryArt, RuntimeRoute = item.RuntimeRoute
            })
            .OrderBy(row => row.Name, StringComparer.OrdinalIgnoreCase).ThenBy(row => row.Kuid, StringComparer.Ordinal).ToArray();
        return new(rows);
    }

    private static Dictionary<SurveyorNativeKuid, (bool Local, SurveyorNativeKuid? Unique)> BaseDependencies98(
        IEnumerable<Item> displayed, IReadOnlyDictionary<SurveyorNativeKuid, Item> items, HashSet<SurveyorNativeKuid> builtIn)
    {
        var missingBases = displayed.SelectMany(item => item.References.Keys)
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
        IReadOnlyDictionary<SurveyorNativeKuid, (bool Local, SurveyorNativeKuid? Unique)> baseDependencies)
    {
        // A differing key here is an explicit, verified as-bundled binding in the vehicle manifest.
        if (embedded) return new(asked.ToString(), ImportedContentDependencyStatus98.Installed) { ResolvedKuid = selected.ToString() };
        var status = items.ContainsKey(asked) ? ImportedContentDependencyStatus98.Installed : builtIn.Contains(asked)
            ? ImportedContentDependencyStatus98.BuiltIn : ImportedContentDependencyStatus98.Missing;
        if (status == ImportedContentDependencyStatus98.Missing && bridgeRoadAlias is { } alias && alias.Requested == asked)
            return new(asked.ToString(), ImportedContentDependencyStatus98.BuiltIn) { ResolvedKuid = alias.Selected.ToString() };
        if (status == ImportedContentDependencyStatus98.Missing && baseDependencies.TryGetValue(asked, out var candidate))
            return new(asked.ToString(), candidate.Local ? ImportedContentDependencyStatus98.Installed : ImportedContentDependencyStatus98.BuiltIn)
                { ResolvedKuid = candidate.Unique?.ToString() };
        return new(asked.ToString(), status) { ResolvedKuid = status == ImportedContentDependencyStatus98.Missing ? null : asked.ToString() };
    }

    private static ImportedContentDependency98 ProfileMapDependency98(SurveyorNativeKuid key,
        IReadOnlyDictionary<SurveyorNativeKuid, Item> items, IReadOnlySet<SurveyorNativeKuid> registeredMaps)
    {
        string kuid = key.ToString();
        if (items.TryGetValue(key, out var map) && map.Kind == "map" || registeredMaps.Contains(key))
            return new(kuid, ImportedContentDependencyStatus98.Installed) { ResolvedKuid = kuid };
        return new(kuid, ImportedContentDependencyStatus98.Missing);
    }

    private static string Section(string kind, bool powered) => kind switch
    {
        "map" => "Routes", "profile" => "Sessions", "traincar" => powered ? "Locomotives" : "Trains", "consist" => "Trains",
        "track" => "Splines", "scenery" or "trackside" or "fixedtrack" or "mocrossing" or "turntable" => "Objects", _ => "Assets"
    };

    private static void ReadAddons(string index, string local, Dictionary<SurveyorNativeKuid, Item> items,
        HashSet<SurveyorNativeKuid> builtIn)
    {
        if (!File.Exists(index)) return;
        TryRead(() =>
        {
            using var doc = JsonDocument.Parse(PreparedLocalVehicleStore98.Read(index, 16 * 1024 * 1024));
            if (Text(doc.RootElement, "schema") != "trainzlab-local-addons/1") return;
            foreach (var entry in doc.RootElement.GetProperty("assets").EnumerateArray()) TryRead(() =>
            {
                var key = AssetLoader.ImportedContentKey98(entry);
                if (items.ContainsKey(key) || builtIn.Contains(key)) return;
                string kind = Text(entry, "kind");
                if (kind is not ("scenery" or "track" or "trackside" or "groundtexture" or "consist" or "fixedtrack" or "mocrossing" or "turntable" or
                    ClassicSourceGroundTextures98.HtmlAsset.Kind or ClassicSourceGroundTextures98.DriverCharacter.Kind or
                    ClassicSourceGroundTextures98.DriverMesh.Kind or ClassicSourceGroundTextures98.ModelLibrary98.Kind or
                    ClassicSourceGroundTextures98.CarzPortable98.Kind)) return;
                string original = Path.Combine(local, AssetLoader.ImportedContentOriginal98(key));
                string converted = Path.Combine(local, "converted", FormattableString.Invariant($"{key.User}-{key.Content}-{key.Version}"));
                string config = Path.Combine(original, "config.chump"), configText = Path.Combine(original, "config.txt");
                if (!File.Exists(config) && !File.Exists(configText)) return;
                var refs = entry.GetProperty("dependencies").EnumerateArray()
                    .Select(value => AssetLoader.ImportedContentKey98(value.GetString())).Distinct().ToDictionary(id => id);
                if (kind == "consist")
                {
                    var consist = AssetLoader.ReadLocalConsist98(original, converted, key, Text(entry, "name"), refs.Keys);
                    string? consistThumbnail = consist.ThumbnailPaths.Count == 0 ? null :
                        Thumbnail(original, null, consist.ThumbnailPaths);
                    items.Add(key, new(key, consist.Name, kind, checked(TreeSize(original) + TreeSize(converted)), consistThumbnail, null, refs)
                    {
                        Description = consist.Description, Author = consist.Author ?? "",
                        InstalledUtc = File.GetCreationTimeUtc(converted)
                    });
                    return;
                }
                if (kind == ClassicSourceGroundTextures98.HtmlAsset.Kind)
                {
                    var html = ClassicSourceGroundTextures98.HtmlAsset.ReadInstalled(original, converted, key,
                        Text(entry, "name"), refs.Keys.Select(reference => reference.ToString()));
                    items.Add(key, new(key, html.Source.Name, kind, checked(TreeSize(original) + TreeSize(converted)),
                        Thumbnail(original, null, html.Source.Thumbnails), null, refs) { InstalledUtc = File.GetCreationTimeUtc(converted) });
                    return;
                }
                if (kind == ClassicSourceGroundTextures98.CarzPortable98.Kind)
                {
                    var source = ClassicSourceGroundTextures98.CarzPortable98.ReadInstalled(original, converted, key,
                        Text(entry, "name"), refs.Keys);
                    SurveyorNativeConfig? metadata = null;
                    if (File.Exists(config)) TryRead(() => metadata = new(PreparedLocalVehicleStore98.Read(config, 1024 * 1024)));
                    items.Add(key, new(key, source.Owner.Name, kind, checked(TreeSize(original) + TreeSize(converted)),
                        Thumbnail(original, metadata), null, refs)
                    {
                        Description = metadata is null ? "" : Description(metadata),
                        Author = Creator98(metadata), InstalledUtc = File.GetCreationTimeUtc(converted)
                    });
                    return;
                }
                if (kind == ClassicSourceGroundTextures98.ModelLibrary98.Kind)
                {
                    string name = Text(entry, "name");
                    _ = ClassicSourceGroundTextures98.ModelLibrary98.InstalledMembers(original, converted, key,
                        name, refs.Keys.Select(reference => reference.ToString()));
                    SurveyorNativeConfig? metadata = null;
                    if (File.Exists(config)) TryRead(() => metadata = new(PreparedLocalVehicleStore98.Read(config, 1024 * 1024)));
                    items.Add(key, new(key, name, kind, checked(TreeSize(original) + TreeSize(converted)),
                        Thumbnail(original, metadata), null, refs)
                    {
                        Description = metadata is null ? "" : Description(metadata),
                        Author = Creator98(metadata), InstalledUtc = File.GetCreationTimeUtc(converted)
                    });
                    return;
                }
                if (kind == ClassicSourceGroundTextures98.DriverMesh.Kind)
                {
                    var mesh = ClassicSourceGroundTextures98.DriverMesh.ReadInstalled(original, converted, key,
                        Text(entry, "name"), refs.Keys.Select(reference => reference.ToString()));
                    items.Add(key, new(key, mesh.Name, kind, checked(TreeSize(original) + TreeSize(converted)),
                        Thumbnail(original, null), null, refs) { InstalledUtc = File.GetCreationTimeUtc(converted) });
                    return;
                }
                if (kind == ClassicSourceGroundTextures98.DriverCharacter.Kind)
                {
                    var driver = ClassicSourceGroundTextures98.DriverCharacter.ReadInstalled(original, converted, key,
                        Text(entry, "name"), refs.Keys.Select(reference => reference.ToString()));
                    items.Add(key, new(key, driver.Name, kind, checked(TreeSize(original) + TreeSize(converted)),
                        driver.LocalPortrait, null, refs) { InstalledUtc = File.GetCreationTimeUtc(converted) });
                    return;
                }
                using var asset = JsonDocument.Parse(PreparedLocalVehicleStore98.Read(Path.Combine(converted, "asset.json"), 4 * 1024 * 1024));
                var row = asset.RootElement;
                if (Text(row, "kind") != kind || Text(row, "name") != Text(entry, "name")) return;
                var materials = row.GetProperty("materials");
                bool bridgeAlias = kind == "track" && row.TryGetProperty("spline", out var spline) &&
                    Text(spline, "class") == "bridge" && spline.TryGetProperty("bridge", out var bridge) &&
                    bridge.TryGetProperty("alias", out _);
                if (bridgeAlias && (materials.GetArrayLength() != 0 ||
                    !PreparedLocalVehicleStore98.Read(Path.Combine(converted, "meshes.bin"), 16)
                        .AsSpan().SequenceEqual(AssetLoader.EmptyBridgeAliasMeshBank98)))
                    throw new InvalidDataException("Invalid metadata-only Classic bridge alias preview.");
                string? model = kind == "groundtexture" || bridgeAlias ? null : Model(converted, materials.GetArrayLength());
                SurveyorNativeConfig? native = null;
                if (File.Exists(config)) TryRead(() => native = new SurveyorNativeConfig(PreparedLocalVehicleStore98.Read(config, 1024 * 1024)));
                string? thumbnail = Thumbnail(original, native);
                long size = checked(TreeSize(original) + TreeSize(converted));
                foreach (var value in materials.EnumerateArray()
                    .Select(material => Text(material, "texture")).Distinct(StringComparer.Ordinal))
                {
                    bool validTexture = kind == "scenery"
                        ? AssetLoader.ImportedContentSceneryTexturePath98(value)
                        : AssetLoader.ImportedContentTexturePath98(value);
                    if (!validTexture) throw new InvalidDataException("Invalid local texture path.");
                    string texture = Path.Combine(local, value["addons/".Length..]);
                    size = checked(size + MemberSize(texture, Path.GetFileNameWithoutExtension(texture)));
                    if (kind == "groundtexture") thumbnail ??= texture;
                }
                string description = native is not null ? Description(native) : "";
                items.Add(key, new(key, Text(row, "name"), kind, size, thumbnail, model, refs)
                {
                    Description = description, Author = Creator98(native),
                    InstalledUtc = File.GetCreationTimeUtc(File.Exists(config) ? config : configText),
                    DownloadStationId = PackageDownloadStationId98(row),
                    CategoryArt = CategoryArt98(kind, AuthoredCategory98(native, configText), AuthoredSplineClass98(row))
                });
            });
        });
    }

    private static void AddVehicle(string directory, Dictionary<SurveyorNativeKuid, Item> items)
    {
        using var doc = PreparedLocalVehicleStore98.Open(directory, out var key, out string manifestSha256);
        var row = doc.RootElement;
        var materials = row.GetProperty("materials");
        string model = Model(directory, materials.GetArrayLength(), Text(row, "meshesSha256"));
        foreach (var value in materials.EnumerateArray().Select(material => Text(material, "texture")).Distinct(StringComparer.Ordinal))
        {
            if (!AssetLoader.ImportedContentTexturePath98(value)) throw new InvalidDataException("Invalid prepared texture path.");
            string texture = Path.Combine(directory, value["addons/".Length..]);
            _ = MemberSize(texture, Path.GetFileNameWithoutExtension(texture));
        }
        var sources = row.GetProperty("sources");
        var embedded = new HashSet<SurveyorNativeKuid>();
        SurveyorNativeConfig? body = null;
        foreach (var source in sources.EnumerateObject())
        {
            if (Path.GetFileName(source.Name) != source.Name || source.Name is "." or ".." || source.Name.Contains('\\'))
                throw new InvalidDataException("Invalid prepared dependency directory.");
            var members = source.Value.GetProperty("members");
            if (!members.TryGetProperty("config.chump", out var digest)) continue;
            string configPath = Path.Combine(directory, "original", source.Name, "config.chump");
            var config = new SurveyorNativeConfig(PreparedLocalVehicleStore98.Read(configPath, 1024 * 1024, Text(digest, "sha256")));
            var id = source.Value.TryGetProperty("kuid", out var declared)
                ? PreparedLocalVehicleStore98.Kuid(declared) : config.ReadKuid("kuid");
            if (!PreparedFreshNativeStock98.OwnKuid(config, id))
                throw new InvalidDataException("Prepared dependency source KUID differs.");
            if (source.Name == "body") body = config;
            else embedded.Add(id);
        }
        if (body is null || !PreparedFreshNativeStock98.OwnKuid(body, key))
            throw new InvalidDataException("Prepared vehicle original identity differs.");
        var refs = ConfigReferences(body, key);
        foreach (var bogey in row.GetProperty("bogeys").EnumerateArray())
        {
            var requested = PreparedLocalVehicleStore98.Kuid(bogey.GetProperty("requested"));
            var selected = PreparedLocalVehicleStore98.Kuid(bogey.GetProperty("source"));
            if (requested.User != selected.User || requested.Content != selected.Content)
                throw new InvalidDataException("Prepared bogey resolves to another KUID family.");
            if (embedded.Contains(selected)) refs[requested] = selected;
        }
        // Exact embedded dependencies count as installed for this vehicle only.
        var privateRefs = refs.Where(pair => embedded.Contains(pair.Value)).Select(pair => pair.Key).ToHashSet();
        bool powered = body.Fields.Any(field => field.Name == "engine" && field.Kind == 1 && field.Value.Length == 4 &&
            BinaryPrimitives.ReadInt32LittleEndian(field.Value) == 1);
        items.TryAdd(key, new(key, body.ReadText("username"), "traincar", TreeSize(directory),
            Thumbnail(Path.Combine(directory, "original", "body"), body), model, refs)
            {
                EmbeddedReferences = privateRefs, Description = Description(body), Powered = powered,
                RailyardManifestSha256 = manifestSha256, Author = Creator98(body),
                RemovablePreparedTraincar98 = PreparedLocalVehicleStore98.IsIndexedPortableDirectory98(directory),
                InstalledUtc = File.GetCreationTimeUtc(Path.Combine(directory, "vehicle.json"))
            });
    }

    private static void AddRoute(string inbox, string local, string registry, Dictionary<SurveyorNativeKuid, Item> items)
    {
        string digest = Path.GetFileName(inbox);
        if (digest.Length != 64 || digest.Any(c => !Uri.IsHexDigit(c))) return;
        using var receipt = JsonDocument.Parse(PreparedLocalVehicleStore98.Read(Path.Combine(inbox, "receipt.json"), 64 * 1024));
        var record = receipt.RootElement;
        if (Text(record, "status") != "installed" || Text(record, "digest") != digest ||
            !HasActiveRoutePublication98(registry, Text(record, "session"), digest)) return;
        var route = AssetLoader.ImportedContentKey98(Text(record, "routeKuid"));
        var profile = AssetLoader.ImportedContentKey98(Text(record, "profileKuid"));
        string envelope = Path.Combine(local, "routes", "imports", digest);
        if (!Directory.Exists(envelope)) envelope = Path.Combine(inbox, "envelope");
        using var manifest = JsonDocument.Parse(PreparedLocalVehicleStore98.Read(Path.Combine(envelope, "surveyor93.json"),
            8 * 1024 * 1024, digest));
        var root = manifest.RootElement;
        if (Text(root, "Schema") != "trainslabz-surveyor-envelope/1") return;
        string native = Path.Combine(envelope, "native");
        var files = root.GetProperty("NativeHashes");
        long sharedSize = checked(MemberSize(Path.Combine(envelope, "surveyor93.json")) +
            MemberSize(Path.Combine(envelope, "authoring.json"), Text(root, "AuthoringSha256")));
        foreach (var member in files.EnumerateObject().Where(p => p.Name.StartsWith("port/", StringComparison.Ordinal)))
        {
            if (!AssetLoader.ImportedContentMemberPath98(member.Name)) throw new InvalidDataException("Invalid authoring member name.");
            sharedSize = checked(sharedSize + MemberSize(Path.Combine(native, member.Name), member.Value.GetString()));
        }
        Item Read(string group, string kind, SurveyorNativeKuid key)
        {
            string directory = Path.Combine(native, group);
            string configPath = Path.Combine(directory, "config.chump");
            var cfg = new SurveyorNativeConfig(PreparedLocalVehicleStore98.Read(configPath, 1024 * 1024,
                Text(files, group + "/config.chump")));
            if (cfg.ReadKuid("kuid") != key || cfg.ReadText("kind") != kind ||
                kind == "profile" && cfg.ReadKuid("map-kuid") != route)
                throw new InvalidDataException("Imported route and profile identity differs from installation receipt.");
            long size = 0;
            foreach (var member in files.EnumerateObject().Where(p => p.Name.StartsWith(group + "/", StringComparison.Ordinal)))
            {
                string leaf = member.Name[(group.Length + 1)..];
                if (Path.GetFileName(leaf) != leaf || leaf is "." or ".." || leaf.Contains('\\') || leaf.Contains(':'))
                    throw new InvalidDataException("Invalid imported route member name.");
                size = checked(size + MemberSize(Path.Combine(directory, leaf), member.Value.GetString()));
            }
            return new(key, cfg.ReadText("username"), kind, size, Thumbnail(directory, cfg), null, ConfigReferences(cfg, key))
                { Description = Description(cfg), Author = Creator98(cfg), InstalledUtc = File.GetCreationTimeUtc(configPath) };
        }
        var map = Read("route", "map", route);
        var session = Read("session", "profile", profile);
        items.TryAdd(route, map with { Bytes = checked(map.Bytes + sharedSize) });
        items.TryAdd(profile, session);
    }

    private static bool HasActiveRoutePublication98(string registry, string session, string digest)
    {
        const string prefix = "user-session:";
        if (!session.StartsWith(prefix, StringComparison.Ordinal)) return false;
        string id = session[prefix.Length..];
        if (!Guid.TryParseExact(id, "N", out var parsed) || parsed.ToString("N") != id) return false;
        string active = Path.Combine(registry, "user-sessions", id);
        if (!Directory.Exists(active)) return false;
        using var manifest = JsonDocument.Parse(PreparedLocalVehicleStore98.Read(Path.Combine(active, "manifest.json"), 64 * 1024));
        var publication = manifest.RootElement;
        if (Text(publication, "UserId") != id) return false;
        string locator = Text(publication.GetProperty("Files"), "editor-context.json");
        using var context = JsonDocument.Parse(PreparedLocalVehicleStore98.Read(Path.Combine(active, "editor-context.json"),
            64 * 1024, locator));
        return Text(context.RootElement, "ManifestSha256") == digest;
    }

    private static string Creator98(SurveyorNativeConfig? config)
    {
        if (config is null) return "";
        var fields = config.Fields.Where(field => field.Name == "author").ToArray();
        if (fields.Length != 1 || fields[0] is not { Kind: 3, Value.Length: > 0 } author) return "";
        string creator = "";
        TryRead(() => creator = ClassicSourceConsists98.ReadNativeText(author.Value, allowLegacyMetadata: true).Trim());
        return creator;
    }

    private static string? AuthoredCategory98(SurveyorNativeConfig? config, string configText)
    {
        string? code = null;
        if (config is not null && config.Fields.Any(field => field.Name == "category-class" && field.Kind == 3))
            TryRead(() => code = config.ReadText("category-class").Trim());
        if (string.IsNullOrEmpty(code) && File.Exists(configText))
            TryRead(() =>
            {
                string text = System.Text.Encoding.UTF8.GetString(PreparedLocalVehicleStore98.Read(configText, 1024 * 1024));
                var matches = System.Text.RegularExpressions.Regex.Matches(text,
                    @"(?im)^[\t \uFEFF]*category-class[\t ]+(?:""(?<code>[a-z;]+)""|(?<code>[a-z;]+))[\t ]*(?://[^\r\n]*)?\r?$");
                if (matches.Count == 1) code = matches[0].Groups["code"].Value;
            });
        return code?.Split(';', 2)[0].ToUpperInvariant();
    }

    private static string? AuthoredSplineClass98(JsonElement asset) =>
        asset.TryGetProperty("spline", out var spline) && spline.ValueKind == JsonValueKind.Object &&
        spline.TryGetProperty("class", out var field) && field.ValueKind == JsonValueKind.String
            ? field.GetString() : null;

    // ANG1 category stems at 0x80d428–0x80d9cc and legacy aliases at
    // 0x80a884–0x80ad2c, 0x80b958–0x80ba54 and 0x80c404–0x80c53c.
    internal static string CategoryArt98(string kind, string? category, string? splineClass) => kind switch
    {
        "traincar" => "train",
        "groundtexture" => "textureenv",
        "trackside" or "fixedtrack" or "mocrossing" or "turntable" => "trackobjects",
        "track" => splineClass switch
        {
            "rail" => "track", "road" => "road", "trees" => "flora",
            "fence" or "wire" or "other" => "scenery",
            _ => category switch
            {
                "TK" or "TR" or "TB" or "TF" or "FIXD" => "track",
                "RD" or "SR" => "road", "FL" or "SV" => "flora", _ => "scenery"
            }
        },
        "scenery" => category switch
        {
            "BD" or "BB" or "BC" or "BH" or "BI" or "BIN" or "BPN" or "BPF" or "BR" or "BU" => "building",
            "VE" or "VA" or "VL" or "VS" => "vehicle",
            "TO" or "WA" or "WS" or "WX" => "trackobjects",
            "RD" or "BT" => "road", "FA" => "fauna", "FL" or "FC" or "FF" or "FS" or "FT" => "flora",
            "PP" => "people", _ => "scenery"
        },
        _ => "misc"
    };

    private static string? PackageDownloadStationId98(JsonElement asset)
    {
        // This badge identifies the identifier supplied by the CDP. It does not establish live DLS availability.
        if (!asset.TryGetProperty("downloadStationId", out var field) || field.ValueKind != JsonValueKind.String)
            return null;
        string? id = field.GetString();
        return id is { Length: >= 3 and <= 22 } && System.Text.RegularExpressions.Regex.IsMatch(id,
            @"\A[0-9]{1,10}:-?[0-9]{1,10}\z") ? id : null;
    }

    internal static Dictionary<SurveyorNativeKuid, SurveyorNativeKuid> ConfigReferences(SurveyorNativeConfig cfg, SurveyorNativeKuid own)
    {
        var fields = cfg.Fields;
        var nested = fields.Where(field => field.Name == "kuid-table" && field.Kind == 0)
            .SelectMany(field => ConfigContainer(field).Fields);
        return fields.Concat(nested).Where(field => field.Kind == 13 && field.Value.Length == 8).Select(field =>
            new SurveyorNativeKuid(BinaryPrimitives.ReadUInt32LittleEndian(field.Value.AsSpan(4)),
                BinaryPrimitives.ReadUInt32LittleEndian(field.Value))).Where(key => key != own && !key.IsNullResource97f11)
            .Distinct().ToDictionary(key => key);
    }

    internal static SurveyorNativeConfig ConfigContainer(SurveyorNativeConfigField field)
    {
        // Reuse the original chump field parser for the bounded table payload.
        var envelope = new byte[16 + field.Value.Length];
        "ACS$"u8.CopyTo(envelope);
        BinaryPrimitives.WriteUInt32LittleEndian(envelope.AsSpan(4), 1);
        BinaryPrimitives.WriteUInt32LittleEndian(envelope.AsSpan(12), (uint)field.Value.Length);
        field.Value.CopyTo(envelope, 16);
        return new SurveyorNativeConfig(envelope);
    }

    private static string[] Directories(string path)
    {
        string[] result = [];
        TryRead(() =>
        {
            UserSessionRegistry93.NoLinks(path);
            if (Directory.Exists(path)) result = Directory.EnumerateDirectories(path)
                .Where(dir => !Path.GetFileName(dir).StartsWith('.')).Order(StringComparer.Ordinal).ToArray();
        });
        return result;
    }

    private static string Model(string directory, int materials, string? digest = null)
    {
        string path = Path.Combine(directory, "meshes.bin");
        if (MemberSize(path, digest) is <= 0 or > 64L * 1024 * 1024)
            throw new InvalidDataException("Invalid prepared mesh extent.");
        AssetLoader.ValidateImportedContentMesh98(directory, materials);
        return path;
    }

    private static string? Thumbnail(string root, SurveyorNativeConfig? config, IEnumerable<string>? authoredNames = null)
    {
        var names = authoredNames?.ToList() ?? new List<string>();
        if (config is not null) TryRead(() =>
        {
            foreach (var table in config.Fields.Where(field => field.Name == "thumbnails" && field.Kind == 0))
                foreach (var entry in ConfigContainer(table).Fields.Where(entry => entry.Kind == 0))
                {
                    var descriptor = ConfigContainer(entry);
                    if (descriptor.Fields.Any(field => field.Name == "image" && field.Kind == 3))
                        names.Add(descriptor.ReadText("image").Replace('\\', '/'));
                }
        });
        names.AddRange(new[] { "thumbnail.png", "thumbnail.jpg", "dls_thumbnail.jpg", "$screenshot$.jpg" });
        foreach (string name in names)
        {
            if (!AssetLoader.ImportedContentMemberPath98(name) ||
                Path.GetExtension(name).ToLowerInvariant() is not (".png" or ".jpg" or ".jpeg")) continue;
            string path = Path.Combine(root, name);
            if (!File.Exists(path)) continue;
            bool supported = false;
            TryRead(() =>
            {
                UserSessionRegistry93.NoLinks(path);
                using var stream = File.OpenRead(path);
                if (stream.Length is < 8 or > 8 * 1024 * 1024) return;
                Span<byte> signature = stackalloc byte[8];
                stream.ReadExactly(signature);
                supported = ClassicSourceConsists98.IsThumbnailImage(signature);
            });
            if (supported) return path;
        }
        return null;
    }

    private static long TreeSize(string path)
    {
        UserSessionRegistry93.NoLinks(path);
        long size = 0;
        foreach (string member in Directory.EnumerateFileSystemEntries(path))
        {
            UserSessionRegistry93.NoLinks(member);
            size = checked(size + (Directory.Exists(member) ? TreeSize(member) : MemberSize(member)));
        }
        return size;
    }

    private static long MemberSize(string path, string? digest = null)
    {
        UserSessionRegistry93.NoLinks(path);
        if (digest is null) return new FileInfo(path).Length;
        using var stream = File.OpenRead(path);
        if (!Convert.ToHexString(SHA256.HashData(stream)).Equals(digest, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Installed content digest differs.");
        return stream.Length;
    }

    private static string Text(JsonElement row, string field) => PreparedLocalVehicleStore98.Text(row, field);

    private static string Description(SurveyorNativeConfig config)
    {
        string result = "";
        if (config.Fields.Any(field => field.Name == "description" && field.Kind == 3))
            TryRead(() => result = config.ReadText("description"));
        return result;
    }

    private static void TryRead(Action read)
    {
        try { read(); }
        catch (Exception error) when (PreparedLocalVehicleStore98.DataError(error)) { }
    }
}

public static partial class AssetLoader
{
    internal static HashSet<SurveyorNativeKuid> ImportedContentBuiltIns98(string assets) => PortableBuiltIns98(assets);
    internal static SurveyorNativeKuid ImportedContentKey98(JsonElement row) =>
        PortableKey98(row.GetProperty("user").GetInt32(), row.GetProperty("content").GetUInt32(), row.GetProperty("version").GetUInt32());
    internal static SurveyorNativeKuid ImportedContentKey98(string? text) => PortableKey98(text);
    internal static string ImportedContentOriginal98(SurveyorNativeKuid key) => PortableOriginalFolder98(key);
    internal static bool ImportedContentTexturePath98(string path) => LocalTexturePath98(path);
    internal static bool ImportedContentSceneryTexturePath98(string path) => LocalSceneryTexturePath98(path, out _);
    internal static bool ImportedContentMemberPath98(string path) => PortableMemberPath98(path);
    internal static void ValidateImportedContentMesh98(string directory, int materials)
    {
        var (meshes, _) = LoadCatalogMeshes(directory, "meshes.bin");
        if (meshes.Count == 0 || meshes.Any(mesh => (uint)mesh.MaterialId >= (uint)materials ||
            mesh.Vertices.Any(value => !float.IsFinite(value))))
            throw new InvalidDataException("Invalid installed mesh or material binding.");
    }
}
