using System.IO.Compression;
using System.Runtime.CompilerServices;
using System.Security.Cryptography;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

internal sealed record DriverMetadataPack97f11(NativeMapNameSource Names,
    TracksideObjectLoadResult Standard, TracksideObjectLoadResult WithMissingTriggers)
{
    private const uint Magic = 0x4d4c5a54;
    private const int Format = 1;
    private const int MaxBody = 16 * 1024 * 1024;
    private static readonly ConditionalWeakTable<SceneAssets, Lazy<DriverMetadataPack97f11?>> Cache = new();

    internal static DriverMetadataPack97f11? For(SceneAssets assets)
    {
        if (assets.MapId != "rosworth-vale-sp2" || !PreparedGeometry97f11.IsImmutableDriver(assets) ||
            Environment.GetEnvironmentVariable("TRAINZLAB_PACKED_DRIVER97F11") == "0")
            return null;
        return Cache.GetValue(assets, input => new(() => TryLoad(input))).Value;
    }

    private static DriverMetadataPack97f11? TryLoad(SceneAssets assets)
    {
        string path = Path.Combine(assets.AssetsDir, "prepared-geometry", assets.MapId + "-driver.bin");
        if (!File.Exists(path)) return null;
        try
        {
            using var timing = new LoadTiming("packed Driver metadata");
            return Read(assets, path);
        }
        catch (Exception error) when (error is IOException or InvalidDataException or ArgumentException or OverflowException)
        {
            Console.WriteLine("loading: packed Driver metadata refused: " + error.Message);
            return null;
        }
    }

    private static DriverMetadataPack97f11 Read(SceneAssets assets, string path)
    {
        using var file = File.OpenRead(path);
        using var header = new BinaryReader(file);
        if (header.ReadUInt32() != Magic || header.ReadInt32() != Format ||
            !header.ReadBytes(32).AsSpan().SequenceEqual(PreparedGeometry97f11.SourceDigest(assets)))
            throw new InvalidDataException("Driver metadata inputs differ");
        int length = header.ReadInt32();
        if (length < 1 || length > MaxBody) throw new InvalidDataException("Driver metadata extent");
        byte[] sha = header.ReadBytes(32);
        byte[] data = new byte[length];
        using (var zip = new DeflateStream(file, CompressionMode.Decompress, true))
        {
            zip.ReadExactly(data.AsSpan());
            if (zip.ReadByte() >= 0) throw new InvalidDataException("Driver metadata trailing bytes");
        }
        if (!SHA256.HashData(data).AsSpan().SequenceEqual(sha))
            throw new InvalidDataException("Driver metadata payload checksum");
        using var body = new BinaryReader(new MemoryStream(data, writable: false));
        var names = NativeMapNameSource.ReadDriverPack97f11(body);
        var standard = ReadObjects(body);
        var extra = ReadObjects(body);
        if (body.BaseStream.Position != length || standard.Total != extra.Total ||
            standard.WithoutAuthoredHandle != extra.WithoutAuthoredHandle)
            throw new InvalidDataException("Driver metadata incompatible records");
        return new(names, standard, extra);
    }

    internal static void BakeAndVerify(SceneAssets assets, string path)
    {
        var route = assets.AuthoredRoute ?? throw new InvalidDataException("Missing source route");
        string directory = Path.Combine(assets.AssetsDir, "maps", assets.MapId);
        var original = new DriverMetadataPack97f11(NativeMapNameSource.Load(directory),
            TracksideObjectSource.Load(directory, route), TracksideObjectSource.Load(directory, route, false, true));
        var data = original.Body();
        if (data.Length > MaxBody) throw new InvalidDataException("Driver metadata extent");
        using (var file = File.Create(path))
        using (var header = new BinaryWriter(file))
        {
            header.Write(Magic);
            header.Write(Format);
            header.Write(PreparedGeometry97f11.SourceDigest(assets));
            header.Write(data.Length);
            header.Write(SHA256.HashData(data));
            using var zip = new DeflateStream(file, CompressionLevel.Optimal, true);
            zip.Write(data);
        }
        var reopened = Read(assets, path);
        if (!data.AsSpan().SequenceEqual(reopened.Body()))
            throw new InvalidDataException("Driver metadata changed in binary round trip");
        Console.WriteLine($"Driver metadata: {original.Names.Records.Count} names, " +
            $"{original.Standard.Objects.Count} actors, {original.WithMissingTriggers.Objects.Count} with triggers, " +
            $"{data.Length} bit-preserved bytes, SHA-256 {Convert.ToHexString(SHA256.HashData(data))}");
    }

    private byte[] Body()
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        Names.WriteDriverPack97f11(writer);
        WriteObjects(writer, Standard);
        WriteObjects(writer, WithMissingTriggers);
        writer.Flush();
        return stream.ToArray();
    }

    internal static int Count(BinaryReader reader)
    {
        int length = reader.ReadInt32();
        if (length < 0 || length > 250_000) throw new InvalidDataException("Driver metadata row count");
        return length;
    }

    private static string[] ReadStrings(BinaryReader reader)
    {
        var array = new string[Count(reader)];
        for (int i = 0; i < array.Length; i++) array[i] = reader.ReadString();
        return array;
    }

    private static void WriteStrings(BinaryWriter writer, IReadOnlyList<string> values)
    {
        writer.Write(values.Count);
        foreach (var value in values) writer.Write(value);
    }

    private static TracksideObjectLoadResult ReadObjects(BinaryReader reader)
    {
        int total = Count(reader);
        int missing = Count(reader);
        var foreign = ReadStrings(reader);
        var objects = new TracksideObject[Count(reader)];
        for (int i = 0; i < objects.Length; i++)
        {
            string id = reader.ReadString(), kind = reader.ReadString(), @class = reader.ReadString();
            string kuid = reader.ReadString(), name = reader.ReadString();
            string? classification = reader.ReadBoolean() ? reader.ReadString() : null;
            bool detached = reader.ReadBoolean();
            var coordinate = new NativeTrackCoordinate(reader.ReadInt32(), reader.ReadSingle(), reader.ReadBoolean());
            int facing = reader.ReadInt32();
            float distance = reader.ReadSingle(), yaw = reader.ReadSingle();
            var position = new float[Count(reader)];
            for (int j = 0; j < position.Length; j++) position[j] = reader.ReadSingle();
            var slots = ReadStrings(reader);
            var entries = new Dictionary<string, string>(StringComparer.Ordinal);
            int entryCount = Count(reader);
            for (int j = 0; j < entryCount; j++) entries.Add(reader.ReadString(), reader.ReadString());
            objects[i] = new()
            {
                Id = id, Kind = kind, Class = @class, AssetKuid = kuid, AssetUsername = name,
                ClassificationAsset922 = classification, DetachedJunction = detached, Coordinate = coordinate,
                Facing = facing, SourceDistance = distance, Yaw = yaw, WorldPosition = position,
                NativeSlots = slots, EntryPoints = entries
            };
        }
        return new(objects, total, missing, foreign);
    }

    private static void WriteObjects(BinaryWriter writer, TracksideObjectLoadResult rows)
    {
        writer.Write(rows.Total);
        writer.Write(rows.WithoutAuthoredHandle);
        WriteStrings(writer, rows.ForeignHandles);
        writer.Write(rows.Objects.Count);
        foreach (var row in rows.Objects)
        {
            writer.Write(row.Id);
            writer.Write(row.Kind);
            writer.Write(row.Class);
            writer.Write(row.AssetKuid);
            writer.Write(row.AssetUsername);
            writer.Write(row.ClassificationAsset922 is not null);
            if (row.ClassificationAsset922 is { } classification) writer.Write(classification);
            writer.Write(row.DetachedJunction);
            writer.Write(row.Coordinate.Edge);
            writer.Write(row.Coordinate.Distance);
            writer.Write(row.Coordinate.Flipped);
            writer.Write(row.Facing);
            writer.Write(row.SourceDistance);
            writer.Write(row.Yaw);
            writer.Write(row.WorldPosition.Length);
            foreach (float value in row.WorldPosition) writer.Write(value);
            WriteStrings(writer, row.NativeSlots);
            writer.Write(row.EntryPoints.Count);
            foreach (var pair in row.EntryPoints)
            {
                writer.Write(pair.Key);
                writer.Write(pair.Value);
            }
        }
    }
}
