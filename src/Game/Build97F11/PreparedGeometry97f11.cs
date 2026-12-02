using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using OpenTK.Mathematics;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

// Shipped render preparation for immutable built-in routes. The editable source and the
// live simulation graph still come from the route. This file stores the ordered results of
// the normal terrain and spline builders, with every float and index retained.
internal sealed class PreparedGeometry97f11
{
    private const int Format = 2;
    private const int MaxPayload = 512 * 1024 * 1024;
    private static readonly JsonSerializerOptions StatsJson = new()
    {
        PreferredObjectCreationHandling = JsonObjectCreationHandling.Populate,
        Converters = { new VectorJson() }
    };

    internal required TerrainBoards97f1 Terrain { get; init; }
    internal required SplineBuildStats Stats { get; init; }
    internal required List<SplinePlacement> Instances { get; init; }
    internal required List<(int Material, Mesh Mesh)> Chunks { get; init; }

    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<SceneAssets, object> ImmutableDrivers = new();
    internal static void MarkImmutableDriver(SceneAssets assets) => ImmutableDrivers.GetValue(assets, _ => new object());
    internal static bool IsImmutableDriver(SceneAssets assets) => ImmutableDrivers.TryGetValue(assets, out _);

    internal sealed record DriverResources(VehicleAnimationCatalogue? Animations, NativeVehicleVisibilityCatalogue? Visibility);
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<SceneAssets, DriverResources> PreparedDriverResources = new();

    internal static DriverResources DriverAnimationResources(SceneAssets assets)
    {
        static DriverResources Read(SceneAssets source)
        {
            var animations = VehicleAnimationCatalogue.LoadForScene98(source);
            return new(animations, animations is null ? null : NativeVehicleVisibilityCatalogue.LoadOptional(source.AssetsDir, animations));
        }
        return IsImmutableDriver(assets) ? PreparedDriverResources.GetValue(assets, Read) : Read(assets);
    }

    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<SceneAssets, NativeTrackNavigationInputs> DriverNavigation = new();
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<SceneAssets, NativeMapNameSource> MapNames = new();
    private static readonly AsyncLocal<SceneAssets?> MapNameScope = new();

    internal static NativeTrackNavigationInputs DriverNavigationResources(SceneAssets assets)
        => IsImmutableDriver(assets) ? DriverNavigation.GetValue(assets, NativeTrackNavigationInputs.Load)
            : NativeTrackNavigationInputs.Load(assets);

    private sealed class RestoreMapNameScope(SceneAssets? previous) : IDisposable
    {
        public void Dispose() => MapNameScope.Value = previous;
    }

    internal static IDisposable? ShareMapNames(SceneAssets assets)
    {
        if (!IsImmutableDriver(assets) && assets.ClassicFreeDrive98 is null) return null;
        var previous = MapNameScope.Value;
        MapNameScope.Value = assets;
        return new RestoreMapNameScope(previous);
    }

    private sealed record SourceInit(string Json);
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<SceneAssets, SourceInit> SourceInits = new();

    internal static string? DriverSourceInit97f11(string directory)
    {
        if (MapNameScope.Value is not { } assets || !SourceInits.TryGetValue(assets, out var init)) return null;
        string canonical = Path.GetFullPath(Path.Combine(assets.AssetsDir, "maps", assets.MapId));
        var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        return Path.TrimEndingDirectorySeparator(Path.GetFullPath(directory)).Equals(canonical, comparison) ? init.Json : null;
    }

    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<SceneAssets, InProcessRouteRegistry83> Registries = new();
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<SceneAssets, NativeDefaultSignalBindings83> DefaultSignals = new();

    internal static NativeMapNameSource ReadMapNames(string directory, Func<string, NativeMapNameSource> read)
        => ReadMapData(MapNames, directory, path =>
            MapNameScope.Value is { } assets && DriverMetadataPack97f11.For(assets) is { } pack
                ? pack.Names : read(path));

    internal static TracksideObjectLoadResult? ReadDriverTrackside97f11(
        string directory, AuthoredRouteData route, bool includeMissing)
    {
        if (MapNameScope.Value is not { } assets || !ReferenceEquals(route, assets.AuthoredRoute)) return null;
        var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        string expected = Path.GetFullPath(Path.Combine(assets.AssetsDir, "maps", assets.MapId));
        if (!Path.TrimEndingDirectorySeparator(Path.GetFullPath(directory)).Equals(expected, comparison) ||
            DriverMetadataPack97f11.For(assets) is not { } pack)
            return null;
        return includeMissing ? pack.WithMissingTriggers : pack.Standard;
    }
    internal static SceneAssets? RegistrationAssets98(string directory)
    {
        if (MapNameScope.Value is not { UserTrackInput93: null, NativeRemainingPlan93: null } assets) return null;
        string expected = Path.GetFullPath(Path.Combine(assets.AssetsDir, "maps", assets.MapId));
        var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        return Path.TrimEndingDirectorySeparator(Path.GetFullPath(directory)).Equals(expected, comparison) ? assets : null;
    }

    internal static InProcessRouteRegistry83 ReadRegistration(string directory, Func<string, InProcessRouteRegistry83> read)
        => ReadMapData(Registries, directory, read);
    internal static NativeDefaultSignalBindings83 ReadDefaultSignals(string directory, Func<string, NativeDefaultSignalBindings83> read)
        => ReadMapData(DefaultSignals, directory, read);

    private static T ReadMapData<T>(System.Runtime.CompilerServices.ConditionalWeakTable<SceneAssets, T> store,
        string directory, Func<string, T> read) where T : class
    {
        if (MapNameScope.Value is not { } assets) return read(directory);
        string expected = Path.GetFullPath(Path.Combine(assets.AssetsDir, "maps", assets.MapId));
        var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        return Path.TrimEndingDirectorySeparator(Path.GetFullPath(directory)).Equals(expected, comparison)
            ? store.GetValue(assets, _ => read(directory)) : read(directory);
    }

    internal static TracksideObjectLoadResult PrepareFreshDriverMetadata(SceneAssets assets, AuthoredRouteData source)
    {
        using var timing = new LoadTiming("prepared Driver metadata");
        using var scope = ShareMapNames(assets);
        using var animation = new RoutePreparation926.Joined<DriverResources>(() => DriverAnimationResources(assets));
        using var navigation = new RoutePreparation926.Joined<NativeTrackNavigationInputs>(() => DriverNavigationResources(assets));
        using var registration = CompiledGameplayBackend83.Requested
            ? new RoutePreparation926.Joined<bool>(() =>
            {
                string directory = Path.Combine(assets.AssetsDir, "maps", assets.MapId);
                var registry = InProcessRouteRegistry83.Load(directory);
                _ = NativeDefaultSignalBindings83.Load(directory);
                if (assets.MapId == NativeRouteContent111.Rosworth &&
                    Environment.GetEnvironmentVariable("TRAINZLAB_OVERLAP_DRIVER_START97F11") != "0")
                {
                    var names = NativeMapNameSource.Load(directory);
                    string? AuthoredName(string key) => names.TryActor(key, out var record) ? record.AuthoredName : null;
                    SourceInits.Add(assets, new(registry.ToInitJson(AuthoredName)));
                    NativeSignalQueryLogicalClass92.PrepareRows97f11(directory, registry);
                }
                return true;
            }) : null;
        using (new LoadTiming("prepared Driver names"))
            _ = NativeMapNameSource.Load(Path.Combine(assets.AssetsDir, "maps", assets.MapId));
        using var identityFloor = assets.RouteQuickDrive115 is not null && assets.MapId == NativeRouteContent111.Rosworth
            ? new RoutePreparation926.Joined<uint>(() => NativeRouteIdentityFloor922.FromSource(assets)) : null;
        TracksideObjectLoadResult registry;
        using (new LoadTiming("prepared Driver trackside"))
            registry = TracksideObjectSource.Load(assets, source, legacyCoordinates83: false, includeMissingTriggers118: true);
        using var contacts = new RoutePreparation926.Joined<bool>(() =>
        {
            bool prepared = DriverContacts97f11.Prepare(assets, source);
            DriverQuerySource97f11.Prepare(assets);
            return prepared;
        });
        _ = navigation.Result;
        _ = identityFloor?.Result;
        _ = animation.Result;
        _ = contacts.Result;
        _ = registration?.Result;
        return registry;
    }

    private static bool Spatial(SceneAssets assets) => assets.AuthoredTerrain?.Grids.Count > 64 || Renderer.TrackDetail94 < 2;
    private static bool Eligible(SceneAssets assets, bool legacyBridges, bool fix22, bool fix23, bool fix24)
        => (Scene.EditorLoad94 ? assets.MapId == NativeRouteContent111.Rosworth : RoutePreparation926.AllowPreparedGeometry97f11) &&
            Scene.DeferDriverStructures94 &&
            assets.NativeCompletion93 is null && !legacyBridges && fix22 && fix23 && fix24 &&
            assets.MapId is "british-midlands" or "rosworth-vale-sp2" &&
            Environment.GetEnvironmentVariable("TRAINZLAB_BRIDGE_NORUNS") is null &&
            Environment.GetEnvironmentVariable("TRAINZLAB_GEO_DUMP") is null &&
            Environment.GetEnvironmentVariable("TRAINZLAB_PREPARED_GEOMETRY97F11") != "0";

    private static string? ExplicitCache98 =>
        Environment.GetEnvironmentVariable("TRAINZLAB_PREPARED_CACHE97F11") is { Length: > 0 } path ? path : null;

    internal static string? RuntimeCache97f11() => ExplicitCache98 ??
        (RoutePreparation926.StateRoot97f11 is { } root ? PlayerDataLayout98.Cache(root, "prepared-geometry97f11") : null);

    // Read older prepared packs in place. The readers still validate all the original source pins.
    internal static string? ReadCachedPack98(string member, out bool writable)
    {
        string? cache = RuntimeCache97f11();
        string? current = cache is null ? null : Path.Combine(cache, member);
        writable = File.Exists(current);
        if (writable) return current;
        if (ExplicitCache98 is not null || RoutePreparation926.StateRoot97f11 is not { } root) return null;
        string legacy = Path.Combine(root, "prepared-geometry97f11", member);
        return File.Exists(legacy) ? legacy : null;
    }
    internal static bool ShippedPack97f11(string path)
        => Environment.GetEnvironmentVariable("TRAINZLAB_SHIPPED_PREPARED97F11") != "0" && File.Exists(path);
    internal static bool CachingAllowed97f11 => Environment.GetEnvironmentVariable("TRAINZLAB_CACHE_PREPARED97F11") != "0";
    internal static void DeleteCached97f11(string path)
    {
        try { File.Delete(path); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { Console.WriteLine("loading: stale prepared pack kept: " + error.Message); }
    }

    private static string AssetPath(SceneAssets assets) => Path.Combine(assets.AssetsDir, "prepared-geometry",
        assets.MapId + (Spatial(assets) ? "-spatial" : "-merged") + ".bin");

    private sealed record SourcePin(byte[] Bytes);
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<SceneAssets, SourcePin> SourcePins = new();
    internal static byte[] SourceDigest(SceneAssets assets) => SourcePins.GetValue(assets, a => new(HashSource(a))).Bytes;

    internal static byte[]? ReadSourcePinEarly(string assetsDir, string map)
    {
        try { return HashSource(assetsDir, map); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException) { return null; }
    }

    internal static void StoreSourcePin(SceneAssets assets, byte[] verifiedDigest)
        => SourcePins.Add(assets, new(verifiedDigest));

    private static byte[] HashSource(SceneAssets assets) => HashSource(assets.AssetsDir, assets.MapId);

    private static byte[] HashSource(string assetsDir, string map)
    {
        var paths = Directory.EnumerateFiles(Path.Combine(assetsDir, "maps", map))
            .Where(p => Path.GetExtension(p) is ".bin" or ".json" or ".trk")
            .Concat(Directory.EnumerateFiles(Path.Combine(assetsDir, "catalog"), "*.json"))
            .Append(Path.Combine(assetsDir, "catalog", "meshes.bin"))
            .Select(p => (Path: p, Key: Path.GetRelativePath(assetsDir, p).Replace('\\', '/')))
            .OrderBy(p => p.Key, StringComparer.Ordinal);
        using var digest = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        foreach (var path in paths)
        {
            GpuUploadQueue.CheckColdCancellation922();
            digest.AppendData(Encoding.UTF8.GetBytes(path.Key + "\0"));
            using var input = File.OpenRead(path.Path);
            digest.AppendData(SHA256.HashData(input));
        }
        return digest.GetHashAndReset();
    }

    private static void ReadHeader97f11(BinaryReader reader, SceneAssets assets)
    {
        if (reader.BaseStream.Length > MaxPayload || reader.ReadUInt32() != 0x47505a54 || reader.ReadInt32() != Format ||
            reader.ReadBoolean() != Spatial(assets)) throw new InvalidDataException("Prepared geometry header differs.");
        if (!reader.ReadBytes(32).AsSpan().SequenceEqual(SourceDigest(assets)))
            throw new InvalidDataException("Prepared geometry source differs.");
    }

    private static TerrainBoards97f1 ReadTerrain97f11(BinaryReader reader, string path, SceneAssets assets)
    {
        var file = reader.BaseStream;
        int boardCount = Count(reader, 2048);
        var boards = new List<TerrainBoards97f1.Board>(boardCount);
        if (boardCount != assets.Terrain.Sections.Count) throw new InvalidDataException("Prepared baseboard count differs.");
        for (int i = 0; i < boardCount; i++)
        {
            GpuUploadQueue.CheckColdCancellation922();
            var section = assets.Terrain.Sections[i];
            var board = new TerrainBoards97f1.Board { H = reader.ReadInt32(), V = reader.ReadInt32(), Min = ReadVector(reader), Max = ReadVector(reader) };
            if (board.H != section.H || board.V != section.V) throw new InvalidDataException("Prepared baseboard coordinates differ.");
            board.Blocks = new (int, int, Vector3, Vector3)[Count(reader, TerrainBoards97f1.Blocks * TerrainBoards97f1.Blocks + 1)];
            for (int block = 0; block < board.Blocks.Length; block++)
                board.Blocks[block] = (reader.ReadInt32(), reader.ReadInt32(), ReadVector(reader), ReadVector(reader));
            int floats = Count(reader, 4_000_000), indices = Count(reader, 4_000_000);
            if (floats % TerrainBoards97f1.Stride != 0 || indices % 3 != 0 || board.Blocks.Any(b => b.First < 0 || b.Count < 0 || b.First > indices - b.Count))
                throw new InvalidDataException("Prepared baseboard ranges differ.");
            byte[] digest = new byte[32];
            file.ReadExactly(digest);
            board.PreparedClassicEdgeHeights98 = assets.AuthoredTerrain?.Grids
                .GetValueOrDefault(TerrainBoards97f1.SectorKey98(board.H, board.V))?.Board;
            board.SetPreparedGeometry97f11(floats, indices, ReadSlice(reader, path, 24 * 1024 * 1024), digest);
            boards.Add(board);
        }
        return new TerrainBoards97f1(boards);
    }

    internal static PreparedGeometry97f11? TryRead(SceneAssets assets, bool legacyBridges, bool fix22, bool fix23, bool fix24)
    {
        if (!Eligible(assets, legacyBridges, fix22, fix23, fix24)) return null;
        string path = AssetPath(assets);
        bool cached97f11 = !ShippedPack97f11(path), writableCache98 = false;
        if (cached97f11)
        {
            if (ReadCachedPack98(Path.GetFileName(path), out writableCache98) is not { } cached) return null;
            path = cached;
        }
        using var timing = new LoadTiming(cached97f11 ? "prepared geometry read (device cache)" : "prepared geometry read");
        try
        {
            using var file = File.OpenRead(path);
            using var reader = new BinaryReader(file);
            ReadHeader97f11(reader, assets);
            var terrain = ReadTerrain97f11(reader, path, assets);

            var stats = JsonSerializer.Deserialize<SplineBuildStats>(ReadBytes(reader, 32 * 1024 * 1024), StatsJson)
                ?? throw new InvalidDataException("Prepared spline statistics are missing.");
            int instanceCount = Count(reader, 1_000_000);
            var instances = new List<SplinePlacement>(instanceCount);
            for (int i = 0; i < instanceCount; i++)
            {
                int id = reader.ReadInt32();
                var model = new Matrix4(ReadRow(reader), ReadRow(reader), ReadRow(reader), ReadRow(reader));
                instances.Add(new SplinePlacement { MeshId = id, Model = model, WorldMin = ReadVector(reader), WorldMax = ReadVector(reader), Class = reader.ReadString(), Kuid = reader.ReadString() });
            }

            int chunkCount = Count(reader, 100_000);
            var chunks = new List<(int, Mesh)>(chunkCount);
            for (int i = 0; i < chunkCount; i++)
            {
                GpuUploadQueue.CheckColdCancellation922();
                int material = reader.ReadInt32();
                if ((uint)material >= (uint)assets.Materials.Count) throw new InvalidDataException("Prepared spline material differs.");
                chunks.Add((material, Mesh.ReadPreparedWorld97f11(reader, path)));
            }
            if (file.Position != file.Length) throw new InvalidDataException("Extra bytes after prepared geometry.");
            return new() { Terrain = terrain, Instances = instances, Stats = stats, Chunks = chunks };
        }
        catch (Exception error) when (error is IOException or InvalidDataException or JsonException or UnauthorizedAccessException)
        {
            Console.WriteLine("loading: prepared route geometry refused: " + error.Message);
            if (writableCache98) DeleteCached97f11(path);
            return null;
        }
    }

    internal static bool Exporting(SceneAssets assets, bool legacyBridges, bool fix22, bool fix23, bool fix24)
        => Eligible(assets, legacyBridges, fix22, fix23, fix24) &&
            (Environment.GetEnvironmentVariable("TRAINZLAB_BAKE_GEOMETRY97F11") is not null ||
             !Scene.EditorLoad94 && CachingAllowed97f11 && !ShippedPack97f11(AssetPath(assets)) && RuntimeCache97f11() is not null);

    internal static void Export(SceneAssets assets, TerrainBoards97f1 terrain, SplineBuildStats stats,
        List<SplinePlacement> instances, List<(int Material, Mesh Mesh)> chunks)
    {
        if (Environment.GetEnvironmentVariable("TRAINZLAB_BAKE_GEOMETRY97F11") is { } bake)
        {
            ExportTo97f11(bake, assets, terrain, stats, instances, chunks);
            return;
        }
        // build97-fix11 v2: the first load without an installed pack keeps the normal builders' result.
        if (RuntimeCache97f11() is not { } cache) return;
        try { ExportTo97f11(cache, assets, terrain, stats, instances, chunks); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException)
        { Console.WriteLine("loading: prepared route geometry not cached: " + error.Message); }
    }

    private static void ExportTo97f11(string directory, SceneAssets assets, TerrainBoards97f1 terrain, SplineBuildStats stats,
        List<SplinePlacement> instances, List<(int Material, Mesh Mesh)> chunks)
    {
        Directory.CreateDirectory(directory);
        string path = Path.Combine(directory, Path.GetFileName(AssetPath(assets)));
        if (File.Exists(path)) return;
        using var timing = new LoadTiming("prepared geometry export");
        string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var file = File.Open(temporary, FileMode.CreateNew, FileAccess.ReadWrite))
            using (var writer = new BinaryWriter(file))
            {
                writer.Write(0x47505a54u);
                writer.Write(Format);
                writer.Write(Spatial(assets));
                writer.Write(SourceDigest(assets));
                writer.Write(terrain.Boards.Count);
                foreach (var board in terrain.Boards)
                {
                    GpuUploadQueue.CheckColdCancellation922();
                    writer.Write(board.H);
                    writer.Write(board.V);
                    WriteVector(writer, board.Min);
                    WriteVector(writer, board.Max);
                    writer.Write(board.Blocks.Length);
                    foreach (var block in board.Blocks)
                    {
                        writer.Write(block.First);
                        writer.Write(block.Count);
                        WriteVector(writer, block.Min);
                        WriteVector(writer, block.Max);
                    }
                    writer.Write(board.Vertices.Length);
                    writer.Write(board.Indices.Length);
                    var vertices = MemoryMarshal.AsBytes(board.Vertices.AsSpan());
                    var indices = MemoryMarshal.AsBytes(board.Indices.AsSpan());
                    using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
                    RoutePreparation926.AppendGeometryBytes(hash, vertices);
                    RoutePreparation926.AppendGeometryBytes(hash, indices);
                    writer.Write(hash.GetHashAndReset());
                    using var storage = new MemoryStream();
                    using (var zip = new DeflateStream(storage, CompressionLevel.Fastest, true))
                    {
                        zip.Write(vertices);
                        zip.Write(indices);
                    }
                    writer.Write(checked((int)storage.Length));
                    storage.WriteTo(file);
                }
                WriteBytes(writer, JsonSerializer.SerializeToUtf8Bytes(stats, StatsJson));
                writer.Write(instances.Count);
                foreach (var instance in instances)
                {
                    writer.Write(instance.MeshId);
                    WriteRow(writer, instance.Model.Row0);
                    WriteRow(writer, instance.Model.Row1);
                    WriteRow(writer, instance.Model.Row2);
                    WriteRow(writer, instance.Model.Row3);
                    WriteVector(writer, instance.WorldMin);
                    WriteVector(writer, instance.WorldMax);
                    writer.Write(instance.Class);
                    writer.Write(instance.Kuid);
                }
                writer.Write(chunks.Count);
                foreach (var (material, mesh) in chunks)
                {
                    writer.Write(material);
                    mesh.WritePreparedWorld97f11(writer);
                }
                writer.Flush();
                if (file.Length > MaxPayload) throw new InvalidDataException($"Prepared route exceeds the package budget ({file.Length} bytes).");
            }
            File.Move(temporary, path);
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }

    internal static int Count(BinaryReader reader, int maximum)
    {
        int count = reader.ReadInt32();
        if ((uint)count > (uint)maximum) throw new InvalidDataException("Invalid prepared geometry extent.");
        return count;
    }

    internal static byte[] ReadBytes(BinaryReader reader, int maximum)
    {
        int size = Count(reader, maximum);
        byte[] result = new byte[size];
        reader.BaseStream.ReadExactly(result);
        return result;
    }

    internal static void WriteBytes(BinaryWriter writer, byte[] bytes) { writer.Write(bytes.Length); writer.Write(bytes); }
    internal readonly record struct Slice(string Path, long Offset, int Length)
    {
        internal byte[] Read()
        {
            using var input = File.OpenRead(Path);
            input.Position = Offset;
            byte[] bytes = new byte[Length];
            input.ReadExactly(bytes);
            return bytes;
        }
    }

    internal static Slice ReadSlice(BinaryReader reader, string path, int maximum)
    {
        int size = Count(reader, maximum);
        var input = reader.BaseStream;
        long offset = input.Position;
        if (size == 0 || size > input.Length - offset) throw new InvalidDataException("Prepared geometry slice exceeds the file.");
        input.Position += size;
        return new(path, offset, size);
    }
    internal static Vector3 ReadVector(BinaryReader reader) => new(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
    internal static void WriteVector(BinaryWriter writer, Vector3 v) { writer.Write(v.X); writer.Write(v.Y); writer.Write(v.Z); }
    private static Vector4 ReadRow(BinaryReader reader) => new(reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle(), reader.ReadSingle());
    private static void WriteRow(BinaryWriter writer, Vector4 v) { writer.Write(v.X); writer.Write(v.Y); writer.Write(v.Z); writer.Write(v.W); }

    private sealed class VectorJson : JsonConverter<Vector3>
    {
        public override Vector3 Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
        {
            reader.Read(); float x = reader.GetSingle();
            reader.Read(); float y = reader.GetSingle();
            reader.Read(); float z = reader.GetSingle();
            if (!reader.Read() || reader.TokenType != JsonTokenType.EndArray) throw new JsonException();
            return new(x, y, z);
        }

        public override void Write(Utf8JsonWriter writer, Vector3 value, JsonSerializerOptions options)
        {
            writer.WriteStartArray();
            writer.WriteNumberValue(value.X);
            writer.WriteNumberValue(value.Y);
            writer.WriteNumberValue(value.Z);
            writer.WriteEndArray();
        }
    }
}
