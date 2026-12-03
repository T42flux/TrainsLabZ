using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text.Json;
using TrainzLab.Engine.Surveyor.Native;

using RawVehicle = TrainzLab.Assets.ClassicSourceGroundTextures98.RawOrdinaryVehicle;
using RawScenery = TrainzLab.Assets.ClassicSourceGroundTextures98.RawScenery;
using ModelLibrary = TrainzLab.Assets.ClassicSourceGroundTextures98.ModelLibrary98;
using Carz = TrainzLab.Assets.ClassicSourceGroundTextures98.ClassicCarzAssetBinding98;
using CarzPortable = TrainzLab.Assets.ClassicSourceGroundTextures98.CarzPortable98;

namespace TrainzLab.Assets;

/// <summary>Prepares supported Classic assets through the existing portable KUID queue.</summary>
public static partial class ClassicSourceImports98
{
    private const int MiB = 1024 * 1024;
    private const int MaximumConfigBytes = MiB;
    public const int MaximumAssets = 256;
    public const int MaximumMembers = 8192;
    public const int MaximumMemberBytes = 64 * MiB;
    public const int MaximumSourceBytes = 256 * MiB;
    public const int MaximumPathLength = 450;
    public const int MaximumPathDepth = 40;
    public static string PreparationHint => ClassicSourceConsists98.PreparationHint;

    /// <summary>Queues a recognized ACS$ source. Only a different signature returns false.</summary>
    public static bool TryQueue(string userData, Stream source, CancellationToken cancellation = default, string? routeStock = null)
    {
        cancellation.ThrowIfCancellationRequested();
        Span<byte> header = stackalloc byte[16];
        if (source.ReadAtLeast(header[..4], 4, throwOnEndOfStream: false) != 4 ||
            !header[..4].SequenceEqual("ACS$"u8)) return false;
        if (source.ReadAtLeast(header[4..], 12, throwOnEndOfStream: false) != 12 ||
            BinaryPrimitives.ReadUInt32LittleEndian(header[4..]) > 1 || BinaryPrimitives.ReadUInt32LittleEndian(header[8..]) != 0 ||
            BinaryPrimitives.ReadUInt32LittleEndian(header[12..]) > MaximumSourceBytes - header.Length)
            throw new InvalidDataException("Invalid or oversized Classic ACS$ header.");
        int declared = BinaryPrimitives.ReadInt32LittleEndian(header[12..]);
        if (source.CanSeek && source.Length - source.Position != declared)
            throw new InvalidDataException("Classic ACS$ source extent differs from its header.");
        var body = ClassicSourceGroundTextures98.ReadBounded(source, declared, cancellation);
        if (body.Length != declared) throw new InvalidDataException("Truncated Classic ACS$ source.");
        PrepareDocument(header, body, cancellation).Publish(userData, routeStock, cancellation);
        return true;
    }

    /// <summary>Receives all files in the selected source directory, named relative to that directory.</summary>
    public static void QueueFolder(string userData, string rootName, IEnumerable<(string Name, Func<Stream> Open)> members,
        CancellationToken cancellation = default, string? routeStock = null)
    {
        var files = ReadFolderMembers(rootName, members, cancellation, out _);
        var groups = GroupFolder(rootName, files);
        var batch = new Batch();
        var budget = new SourceBudget();
        foreach (var (owner, filesByName) in groups)
        {
            cancellation.ThrowIfCancellationRequested();
            string configName = ConfigName(filesByName)!;
            using var configStream = filesByName[configName]();
            byte[] config = budget.Read(configStream, MaximumConfigBytes, cancellation);
            string kind = ReadKind(configName, config);
            string provenance = owner + "/" + configName;
            if (kind == "consist")
            {
                bool text = !IsBinary(configName);
                if (!text && filesByName.Count != 1)
                    throw new InvalidDataException("A raw binary Classic consist folder must contain only its config.chump.");
                var consist = ClassicSourceConsists98.ConvertConfig(config, provenance, text);
                ClassicSourceConsists98.RequireConfigPathIdentity(provenance, consist.Consist.Key);
                if (text)
                {
                    string parent = AssetLoader.ImportedContentOriginal98(consist.Consist.Key);
                    var thumbnails = consist.Consist.ThumbnailPaths.ToDictionary(path => path, StringComparer.OrdinalIgnoreCase);
                    var companions = new List<ClassicSourceConsists98.Member>();
                    foreach (var (name, open) in filesByName)
                    {
                        if (name.Equals(configName, StringComparison.OrdinalIgnoreCase)) continue;
                        if (!thumbnails.TryGetValue(name, out string? authored))
                            throw new InvalidDataException("Unsupported Classic consist companion: " + name);
                        using var stream = open();
                        byte[] bytes = budget.Read(stream, ClassicSourceConsists98.MaximumThumbnailBytes, cancellation);
                        if (!ClassicSourceConsists98.IsThumbnailImage(bytes))
                            throw new InvalidDataException("Invalid Classic consist thumbnail: " + name);
                        companions.Add(new(parent + "/" + authored, bytes, Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant()));
                    }
                    consist = consist with { Companions = companions };
                }
                batch.AddConsist(consist);
                continue;
            }

            var expected = ClassicSourceConsists98.FolderOwnerKey(owner);
            var vehicle = RawVehicle.IsKind(kind) ? RawVehicle.ReadOwner(kind, configName, config, expected) : null;
            var scenery = kind == "scenery" ? RawScenery.ReadOwner(configName, config, expected) : null;
            var key = vehicle?.Key ?? scenery?.Key ?? (IsRouteOwner(kind)
                ? ClassicSourceGroundTextures98.ReadRawRouteOwnerKey98(kind, configName, config, expected)
                : ValidateCompanionOwner(kind, configName, config, expected));
            ClassicSourceConsists98.RequireConfigPathIdentity(provenance, key);
            if (RawVehicle.IsConfigOnlyKind(kind) && filesByName.Count != 1)
                throw new InvalidDataException($"A raw Classic {kind} must contain only its original config.chump.");
            var source = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase) { [configName] = config };
            foreach (var (name, open) in filesByName)
            {
                if (name.Equals(configName, StringComparison.OrdinalIgnoreCase)) continue;
                using var stream = open();
                source.Add(name, budget.Read(stream, IsConfig(name) ? MaximumConfigBytes : RawVehicle.MemberLimit(kind, name), cancellation));
            }
            if (vehicle is not null) batch.AddVehicleSource(new(vehicle, source, null), cancellation);
            else if (IsRouteOwner(kind)) batch.AddRouteSource(kind, key, source);
            else batch.AddCompanion(kind, scenery, key, source, null, cancellation);
        }
        batch.Publish(userData, routeStock, cancellation);
    }

    internal const string PackedHashFolderMessage =
        "This bucket has packed .tzarc files. Choose a Trainz 12 hash folder with loose KUID folders.";

    internal static Dictionary<string, Func<Stream>> InspectFolder(string rootName,
        IEnumerable<(string Name, Func<Stream> Open)> members, out int skippedArchives)
    {
        var files = ReadFolderMembers(rootName, members, CancellationToken.None, out skippedArchives);
        _ = GroupFolder(rootName, files);
        return files;
    }

    private static Dictionary<string, Func<Stream>> ReadFolderMembers(string rootName,
        IEnumerable<(string Name, Func<Stream> Open)> members, CancellationToken cancellation, out int skippedArchives)
    {
        string root = SourcePath(rootName);
        if (root.Contains('/')) throw new InvalidDataException("Expected one Classic selected directory name.");
        bool bucket = ClassicSourceConsists98.IsBucket(root);
        var files = new Dictionary<string, Func<Stream>>(StringComparer.OrdinalIgnoreCase);
        skippedArchives = 0;
        int count = 0;
        foreach (var (name, open) in members)
        {
            cancellation.ThrowIfCancellationRequested();
            if (++count > MaximumMembers)
                throw new InvalidDataException("The selected Classic folder contains too many files.");

            string normalized = name.Replace('\\', '/');
            int separator = normalized.IndexOf('/');
            bool archiveSibling = separator < 0 ? bucket : !bucket &&
                separator == normalized.LastIndexOf('/') && ClassicSourceConsists98.IsBucket(normalized[..separator]);
            if (archiveSibling && ClassicSourceGroundTextures98.IsUnknownArchive(normalized))
            {
                _ = SourcePath(normalized[..normalized.LastIndexOf('.')]);
                skippedArchives++;
                continue;
            }

            string path = SourcePath(normalized);
            if (!files.TryAdd(path, open))
                throw new InvalidDataException("Repeated Classic source member: " + path);
        }
        if (skippedArchives != 0 && files.Count == 0)
            throw new InvalidDataException(PackedHashFolderMessage);
        if (skippedArchives != 0 && ConfigName(files) is not null)
            throw new InvalidDataException("A loose Classic KUID folder contains a packed archive.");
        if (files.Count == 0)
            throw new InvalidDataException("This folder is empty. Choose a KUID folder containing config.txt or config.chump.");
        CheckFileDirectoryCollisions(files);
        return files;
    }

    private static Dictionary<string, Dictionary<string, Func<Stream>>> GroupFolder(string root,
        Dictionary<string, Func<Stream>> files)
    {
        bool hasDirectConfig = ConfigName(files) is not null;
        bool hasBucketChildren = !hasDirectConfig && files.Keys.Any(path =>
        {
            int slash = path.IndexOf('/');
            return slash > 0 && ClassicSourceConsists98.IsBucket(path[..slash]);
        });
        bool selectedBucket = !hasBucketChildren && ClassicSourceConsists98.IsBucket(root);
        if (!selectedBucket && hasDirectConfig)
            return new(StringComparer.OrdinalIgnoreCase) { [root] = files };
        if (!hasBucketChildren && ClassicSourceConsists98.IsKuidLeaf(root))
            throw new InvalidDataException("The selected Classic KUID folder has no direct config.");

        var groups = new Dictionary<string, Dictionary<string, Func<Stream>>>(StringComparer.OrdinalIgnoreCase);
        foreach (var (path, open) in files)
        {
            string[] parts = path.Split('/');
            bool childBucket = parts[0].StartsWith("hash-", StringComparison.OrdinalIgnoreCase);
            if (selectedBucket && (parts.Length < 2 || !ClassicSourceConsists98.IsKuidLeaf(parts[0])) ||
                childBucket && (selectedBucket || parts.Length < 3 || !ClassicSourceConsists98.IsBucket(parts[0]) ||
                    !ClassicSourceConsists98.IsKuidLeaf(parts[1])) || parts.Length < 2)
                throw new InvalidDataException("Classic source folders must use a loose owner or hash-XX/KUID layout: " + path);

            string owner = selectedBucket ? root + "/" + parts[0] : childBucket ? parts[0] + "/" + parts[1] : parts[0];
            if (!groups.TryGetValue(owner, out var bank))
            {
                if (groups.Count == MaximumAssets) throw new InvalidDataException("Classic source has more than 256 assets.");
                groups.Add(owner, bank = new(StringComparer.OrdinalIgnoreCase));
            }
            bank.Add(string.Join('/', parts.AsSpan(childBucket ? 2 : 1).ToArray()), open);
        }
        if (groups.Count == 0 || groups.Values.Any(bank => ConfigName(bank) is null))
            throw new InvalidDataException("Classic source has an empty or unsupported owner folder.");
        return groups;
    }

    private static string? ConfigName<T>(Dictionary<string, T> files) =>
        files.Keys.FirstOrDefault(IsBinary) ?? files.Keys.FirstOrDefault(name => name.Equals("config.txt", StringComparison.OrdinalIgnoreCase));

    private static bool IsBinary(string name) => name.Equals("config.chump", StringComparison.OrdinalIgnoreCase);
    private static bool IsConfig(string name) => IsBinary(name) || name.Equals("config.txt", StringComparison.OrdinalIgnoreCase);

    private static bool IsRouteOwner(string kind) => kind is "map" or "profile";

    private static string ReadKind(string configName, byte[] bytes)
    {
        try
        {
            string kind = ClassicSourceGroundTextures98.ReadOwnerKind(configName, bytes);
            if (kind == "scenery" && CarzPortable.IsLinkedCar(configName, bytes)) return CarzPortable.Kind;
            if (kind == ClassicSourceGroundTextures98.DriverMesh.Kind && ModelLibrary.IsPassiveMesh(configName, bytes))
                return ModelLibrary.Kind;
            return IsRouteOwner(kind) || kind is "groundtexture" or "consist" or "scenery" or "track" or "bridge" or "mospeedboard" or "mosignal" or "mojunction" ||
                kind is ClassicSourceGroundTextures98.HtmlAsset.Kind or ClassicSourceGroundTextures98.DriverCharacter.Kind or
                    ClassicSourceGroundTextures98.RawFixedTrack98.Kind or ClassicSourceGroundTextures98.RawFixedTrack98.Crossing or
                    ClassicSourceGroundTextures98.RawRotaryTurntable98.Kind or ClassicSourceGroundTextures98.DriverMesh.Kind or ModelLibrary.Kind ||
                    RawVehicle.IsKind(kind) ? kind :
                throw new InvalidDataException("Unsupported authored Classic kind: " + kind);
        }
        catch (Exception error) when (error is NotSupportedException or ArgumentException or EndOfStreamException or OverflowException)
        {
            throw new InvalidDataException("Invalid authored Classic config: " + error.Message, error);
        }
    }

    private static SurveyorNativeKuid ValidateCompanionOwner(string kind, string configName, byte[] config, SurveyorNativeKuid? expected) =>
        kind switch
        {
            "track" => ClassicSourceSplines98.ValidateOwnerMetadata(configName, config, expected),
            "bridge" => ClassicSourceBridge98.ValidateOwnerMetadata(configName, config, expected),
            "scenery" or "mospeedboard" or "mosignal" or "mojunction" or ClassicSourceGroundTextures98.RawFixedTrack98.Kind or ClassicSourceGroundTextures98.RawFixedTrack98.Crossing or ClassicSourceGroundTextures98.RawRotaryTurntable98.Kind => ClassicStaticScenery98.ValidateOwnerMetadata(configName, config, expected),
            "groundtexture" => ClassicSourceGroundTextures98.ValidateOwnerMetadata(configName, config, expected),
            ClassicSourceGroundTextures98.HtmlAsset.Kind => ClassicSourceGroundTextures98.HtmlAsset.ReadOwner(configName, config, expected).Key,
            ClassicSourceGroundTextures98.DriverCharacter.Kind => ClassicSourceGroundTextures98.DriverCharacter.ReadOwner(configName, config, expected).Key,
            ClassicSourceGroundTextures98.DriverMesh.Kind => ClassicSourceGroundTextures98.DriverMesh.ReadOwner(configName, config, expected).Key,
            ModelLibrary.Kind => ModelLibrary.ReadOwner(configName, config, expected).Key,
            CarzPortable.Kind => CarzPortable.Key(configName, config, expected),
            _ => throw new InvalidDataException("Unsupported Classic source kind: " + kind)
        };

    private static ClassicSourceGroundTextures98.Package ConvertCompanionOwner(string kind,
        Dictionary<string, byte[]> files, SurveyorNativeKuid key, string? downloadStationId, CancellationToken cancellation) =>
        kind switch
        {
            "track" => ClassicSourceSplines98.ConvertOwner(files, key, downloadStationId, cancellation),
            "bridge" => ClassicSourceBridge98.ConvertOwner(files, key, downloadStationId, cancellation),
            "scenery" or "mospeedboard" or "mosignal" or "mojunction" or ClassicSourceGroundTextures98.RawFixedTrack98.Kind or ClassicSourceGroundTextures98.RawFixedTrack98.Crossing or ClassicSourceGroundTextures98.RawRotaryTurntable98.Kind => ClassicStaticScenery98.ConvertOwner(files, key, downloadStationId, cancellation),
            "groundtexture" => ClassicSourceGroundTextures98.ConvertOwner(files, key, downloadStationId, cancellation),
            ClassicSourceGroundTextures98.HtmlAsset.Kind => ClassicSourceGroundTextures98.HtmlAsset.Prepare(files, key, downloadStationId, cancellation),
            ClassicSourceGroundTextures98.DriverCharacter.Kind => ClassicSourceGroundTextures98.DriverCharacter.Prepare(files, key, downloadStationId, cancellation),
            ClassicSourceGroundTextures98.DriverMesh.Kind => ClassicSourceGroundTextures98.DriverMesh.Prepare(files, key, downloadStationId, cancellation),
            ModelLibrary.Kind => ModelLibrary.Prepare(files, key, downloadStationId, cancellation),
            _ => throw new InvalidDataException("Unsupported Classic source kind: " + kind)
        };

    private static string SourcePath(string path)
    {
        string normalized = ClassicSourceGroundTextures98.SourcePath(path);
        if (normalized.Length > MaximumPathLength || normalized.Count(character => character == '/') >= MaximumPathDepth)
            throw new InvalidDataException("Classic source member path exceeds its bounds: " + path);
        return normalized;
    }

    private static void CheckFileDirectoryCollisions<T>(Dictionary<string, T> files)
    {
        foreach (string path in files.Keys)
            for (int slash = path.IndexOf('/'); slash >= 0; slash = path.IndexOf('/', slash + 1))
                if (files.ContainsKey(path[..slash]))
                    throw new InvalidDataException("A Classic member is also used as a folder: " + path[..slash]);
    }

    private sealed class SourceBudget
    {
        private int bytes, count;
        internal int RemainingBytes => MaximumSourceBytes - bytes;

        internal byte[] Read(Stream source, int maximum, CancellationToken cancellation)
        {
            Reserve(0);
            byte[] data = ClassicSourceGroundTextures98.ReadBounded(source, Math.Min(maximum, MaximumSourceBytes - bytes), cancellation);
            bytes += data.Length;
            return data;
        }

        internal void Reserve(int extent)
        {
            if (count >= MaximumMembers || extent < 0 || extent > MaximumSourceBytes - bytes)
                throw new InvalidDataException("Classic original members exceed the aggregate source limits.");
            count++;
            bytes += extent;
        }
    }

    private static SurveyorNativeKuid Key(ClassicSourceGroundTextures98.Registration row) => new(row.Content,
        (unchecked((uint)row.User) & 0x1ffffff) | (row.Version << 25));

    private sealed class Batch
    {
        private readonly List<ClassicSourceConsists98.Converted> consists = [];
        private readonly List<ClassicSourceGroundTextures98.Registration> rows = [];
        private readonly Dictionary<string, ClassicSourceConsists98.Member> members = new(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<SurveyorNativeKuid> keys = [];
        private readonly Dictionary<SurveyorNativeKuid, RawVehicle.Source> vehicleSources = [];
        private readonly Dictionary<SurveyorNativeKuid, Dictionary<string, byte[]>> modelLibraries = [];
        private sealed record LinkedScenery(SurveyorNativeKuid Request, string[] Dependencies,
            Dictionary<string, byte[]> Files, string? DownloadStationId, Carz.Owner? MovingOwner);
        private readonly Dictionary<SurveyorNativeKuid, LinkedScenery> linkedScenery = [];
        private int contentsBytes;
        private long decodedBytes;
        private readonly Dictionary<SurveyorNativeKuid, (string Kind, ClassicRawRouteNative98.Owner Source)> routeSources = [];
        private readonly Dictionary<string, Dictionary<string, byte[]>> routePaint = new(StringComparer.Ordinal);
        private readonly HashSet<string> routeSplineMembers = new(StringComparer.Ordinal);
        private readonly Dictionary<SurveyorNativeKuid, ClassicSourceGroundTextures98.Package> routeFixedTracks = [];

        internal void AddRouteSource(string kind, SurveyorNativeKuid key, Dictionary<string, byte[]> input)
        {
            if (!routeSources.TryAdd(key, (kind, ClassicRawRouteNative98.ReadOwner(kind, input, key))))
                throw new InvalidDataException("Repeated exact Classic route/profile KUID: " + key);
        }

        internal void AddCompanion(string kind, RawScenery.Owner? scenery, SurveyorNativeKuid key,
            Dictionary<string, byte[]> files, string? downloadStationId, CancellationToken cancellation)
        {
            var moving = kind == CarzPortable.Kind ? Carz.ReadOwner(files, key) : null;
            if ((moving?.LibraryRequest ?? scenery?.MeshLibrary98) is { } request)
            {
                string[] dependencies = scenery?.Dependencies ?? [request.ToString()];
                if (keys.Contains(key) || vehicleSources.ContainsKey(key) ||
                    keys.Count + vehicleSources.Count + linkedScenery.Count >= MaximumAssets ||
                    !linkedScenery.TryAdd(key, new(request, dependencies, files, downloadStationId, moving)))
                    throw new InvalidDataException("Too many or repeated exact Classic KUIDs: " + key);
                return;
            }
            var package = ConvertCompanionOwner(kind, files, key, downloadStationId, cancellation);
            AddPrepared(package);
            if (kind == ModelLibrary.Kind) modelLibraries.Add(key, files);
            if (kind == "groundtexture") routePaint.Add(key.ToString(), files);
            if (kind == ClassicSourceGroundTextures98.RawFixedTrack98.Kind) routeFixedTracks.Add(key, package);
        }

        private void PrepareLinkedScenery(string userData, CancellationToken cancellation)
        {
            if (linkedScenery.Count == 0) return;
            var installed = AssetLoader.InstalledClassicLibraries98(userData);
            var available = modelLibraries.Keys.Concat(installed.Keys).ToHashSet();
            var groups = linkedScenery.GroupBy(pair => ModelLibrary.Resolve(pair.Value.Request, available)).ToArray();
            linkedScenery.Clear();
            foreach (var group in groups)
            {
                var files = installed.TryGetValue(group.Key, out var published) ?
                    AssetLoader.ReadClassicLibrary98(userData, group.Key, published, cancellation) : modelLibraries[group.Key];
                Carz.Library? movingLibrary = null;
                foreach (var (key, source) in group)
                {
                    if (source.MovingOwner is { } moving)
                    {
                        movingLibrary ??= new(files, group.Key, cancellation);
                        AddPrepared(CarzPortable.Prepare(movingLibrary.Bind(moving), source.Files, source.DownloadStationId, cancellation));
                    }
                    else AddPrepared(RawScenery.Convert(source.Files, key, source.DownloadStationId,
                        cancellation, (group.Key, files)));
                }
            }
        }

        internal void AddVehicleSource(RawVehicle.Source source, CancellationToken cancellation)
        {
            RawVehicle.ValidateEngineMembers(source);
            RawVehicle.ValidateProductTextures(source, cancellation);
            var key = source.Owner.Key;
            if (keys.Contains(key) || linkedScenery.ContainsKey(key) ||
                keys.Count + vehicleSources.Count + linkedScenery.Count >= MaximumAssets || !vehicleSources.TryAdd(key, source))
                throw new InvalidDataException("Too many or repeated exact Classic KUIDs: " + key);
        }

        internal void AddConsist(ClassicSourceConsists98.Converted asset)
        {
            var key = asset.Consist.Key;
            Add(new(key.User, key.Content, key.Version, asset.Consist.Name, "consist",
                Parent(asset.Original.Path), Parent(asset.Description.Path), asset.Dependencies));
            AddMember(asset.Original);
            AddMember(asset.Description);
            foreach (var companion in asset.Companions) AddMember(companion);
            consists.Add(asset);
        }

        internal void AddPrepared(ClassicSourceGroundTextures98.Package asset)
        {
            var row = asset.Rows.Single();
            Add(row, preparedVehicle: row.Kind == "traincar");
            foreach (var (path, bytes) in asset.Members)
            {
                if (path == "package.json") continue;
                if (row.Kind == "track") routeSplineMembers.Add(path);
                bool texture = row.Kind == "traincar" ? path.StartsWith(row.Folder + "/textures/", StringComparison.Ordinal) :
                    path.StartsWith("textures/", StringComparison.Ordinal);
                if (texture && !members.ContainsKey(path))
                {
                    int width = BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(16)), height = BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(20));
                    if ((decodedBytes += (long)width * height * 4) > 128L * MiB)
                        throw new InvalidDataException("Classic prepared textures exceed 128 MiB decoded.");
                }
                AddMember(new(path, bytes, Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant()));
            }
        }

        internal void CheckArchiveEnvelope(HashSet<SurveyorNativeKuid>? declared, HashSet<SurveyorNativeKuid> references)
        {
            var available = new HashSet<SurveyorNativeKuid>(keys);
            available.UnionWith(vehicleSources.Keys);
            available.UnionWith(linkedScenery.Keys);
            available.UnionWith(routeSources.Keys);
            if (declared is not null && !declared.SetEquals(available))
                throw new InvalidDataException("The Classic CDP contents table differs from the included configs.");
            available.UnionWith(rows.SelectMany(row => row.Dependencies).Select(AssetLoader.ImportedContentKey98));
            foreach (var source in vehicleSources.Values) available.UnionWith(source.Owner.Dependencies());
            foreach (var source in linkedScenery.Values)
                available.UnionWith(source.Dependencies.Select(AssetLoader.ImportedContentKey98));
            foreach (var row in routeSources.Values)
            {
                available.UnionWith((row.Source.Dependencies ?? []).Select(AssetLoader.ImportedContentKey98));
                if (row.Source.LinkedMap is { } map) available.Add(map);
                if (row.Source.Water is { } water) available.Add(water);
                if (row.Source.Region is { } region) available.Add(region);
            }
            if (!references.IsSubsetOf(available))
                throw new InvalidDataException("The Classic CDP declares package-only dependencies outside the asset configs.");
        }

        internal void Publish(string userData, string? routeStock, CancellationToken cancellation)
        {
            if (routeSources.Count != 0)
            {
                PublishRoute(userData, routeStock, cancellation);
                return;
            }
            PrepareLinkedScenery(userData, cancellation);
            if (vehicleSources.Count != 0)
            {
                RawVehicle.ValidateSelection(vehicleSources);
                foreach (var body in vehicleSources.Values.Where(source => source.Owner.Kind == "traincar"))
                    AddPrepared(RawVehicle.Prepare(body, vehicleSources, MaximumSourceBytes - contentsBytes, cancellation));
            }
            if (rows.Count == 0) throw new InvalidDataException("Classic source contains no supported assets.");
            if (rows.Count == consists.Count)
            {
                ClassicSourceConsists98.Publish(userData, consists, cancellation);
                return;
            }
            var ordered = members.Values.OrderBy(member => member.Path, StringComparer.Ordinal).ToArray();
            byte[] manifest = SourceManifest(rows, ordered);
            ClassicSourceConsists98.QueuePreparedMembers(userData, "classic-source-", manifest, ordered, cancellation);
        }

        private static byte[] SourceManifest(IEnumerable<ClassicSourceGroundTextures98.Registration> rows,
            IEnumerable<ClassicSourceConsists98.Member> ordered) => JsonSerializer.SerializeToUtf8Bytes(new
            {
                schema = "trainzlab-prepared-kuid/1",
                assets = rows.OrderBy(row => row.User).ThenBy(row => row.Content).ThenBy(row => row.Version).Select(row => new
                {
                    user = row.User, content = row.Content, version = row.Version, name = row.Name,
                    kind = row.Kind, folder = row.Folder, converted = row.Converted, dependencies = row.Dependencies,
                }),
                members = ordered.ToDictionary(member => member.Path,
                    member => new { size = member.Bytes.Length, sha256 = member.Sha256 }, StringComparer.Ordinal),
            });

        private ClassicRawRouteNative98.SplineCompanion98? SplineCompanion(CancellationToken cancellation)
        {
            var tracks = rows.Where(row => row.Kind == "track").ToArray();
            if (tracks.Length == 0) return null;
            if (tracks.Any(row => row.Dependencies.Length != 0))
                throw new InvalidDataException("Raw Classic route rail companions with external dependencies require a prepared route.");
            var ordered = routeSplineMembers.Order(StringComparer.Ordinal).Select(path => members[path]).ToArray();
            using var target = new MemoryStream();
            ClassicSourceConsists98.WritePreparedMembers(target, SourceManifest(tracks, ordered), ordered, cancellation);
            return ClassicRawRouteNative98.ReadSplineCompanion(target.ToArray(),
                tracks.Select(row => (Key(row), members[row.Converted + "/asset.json"].Bytes)));
        }

        private void PublishRoute(string userData, string? stock, CancellationToken cancellation)
        {
            if (string.IsNullOrWhiteSpace(stock))
                throw new InvalidDataException("Classic route and profile preparation needs the installed stock assets.");
            var maps = routeSources.Values.Where(row => row.Kind == "map").Select(row => row.Source).ToArray();
            var profiles = routeSources.Values.Where(row => row.Kind == "profile").Select(row => row.Source).ToArray();
            if (maps.Length != 1 || profiles.Length == 0)
                throw new InvalidDataException("Select one Classic map with its exact linked authored profile or profiles.");
            if (vehicleSources.Count != 0 || linkedScenery.Count != 0 ||
                rows.Any(row => row.Kind is not ("groundtexture" or "track" or ClassicSourceGroundTextures98.RawFixedTrack98.Kind) ||
                    routeSources.ContainsKey(Key(row))))
                throw new InvalidDataException("A raw Classic route drop may only include its linked profiles and exact required paint, ordinary rail or fixed-track providers.");
            if (routeFixedTracks.Count != 0)
            {
                var declared = profiles.Append(maps[0]).SelectMany(owner => owner.Dependencies ?? [])
                    .ToHashSet(StringComparer.Ordinal);
                var undeclared = routeFixedTracks.Keys.Where(key => !declared.Contains(key.ToString())).ToArray();
                if (undeclared.Length != 0)
                    throw new InvalidDataException("Raw Classic route drop contains undeclared exact fixed-track providers: " +
                        string.Join(", ", undeclared));
            }
            try
            {
                var scene = ClassicRawRouteNative98.Prepare(stock, maps[0], profiles,
                    ClassicRawRouteNative98.InstalledTrackMaterials(stock), routePaint, cancellation, SplineCompanion(cancellation),
                    fixedTrackCompanions: routeFixedTracks);
                scene.Queue(userData, cancellation);
            }
            catch (Exception error) when (error is NotSupportedException or ArgumentException or JsonException or
                KeyNotFoundException or InvalidOperationException or OverflowException or FormatException)
            {
                throw new InvalidDataException("Classic route preparation could not complete: " + error.Message, error);
            }
        }

        private void Add(ClassicSourceGroundTextures98.Registration row, bool preparedVehicle = false)
        {
            var key = Key(row);
            if (rows.Count == MaximumAssets || !preparedVehicle &&
                (vehicleSources.ContainsKey(key) || linkedScenery.ContainsKey(key) ||
                    keys.Count + vehicleSources.Count + linkedScenery.Count >= MaximumAssets) || !keys.Add(key))
                throw new InvalidDataException("Too many or repeated exact Classic KUIDs: " + key);
            rows.Add(row);
        }

        private void AddMember(ClassicSourceConsists98.Member member)
        {
            if (members.TryGetValue(member.Path, out var prior))
            {
                if (member.Path.StartsWith("textures/", StringComparison.Ordinal) &&
                    member.Path == prior.Path && member.Bytes.AsSpan().SequenceEqual(prior.Bytes)) return;
                throw new InvalidDataException("Repeated Classic prepared member: " + member.Path);
            }
            if (members.Count == MaximumMembers || member.Bytes.Length > MaximumSourceBytes - contentsBytes)
                throw new InvalidDataException("Classic package exceeds the aggregate prepared limits.");
            members.Add(member.Path, member);
            contentsBytes += member.Bytes.Length;
        }

        private static string Parent(string path) => path[..path.LastIndexOf('/')];
    }
}
