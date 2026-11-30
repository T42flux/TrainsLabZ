using System.Runtime.InteropServices;
using System.Security.Cryptography;
using OpenTK.Mathematics;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

public sealed partial class SmoothRailPath
{
    private const uint PreparedPathVersion97f11 = 0x31505a54;

    private static bool CanPreparePath97f11(SceneAssets assets) =>
        RoutePreparation926.AllowPreparedGeometry97f11 && !Scene.EditorLoad94 &&
        assets.NativeCompletion93 is null && assets.UserTrackInput93 is null &&
        assets.MapId is "british-midlands" or "rosworth-vale-sp2" &&
        Environment.GetEnvironmentVariable("TRAINZLAB_PREPARED_GEOMETRY97F11") != "0";

    internal static SmoothRailPath? ReadPrepared97f11(SceneAssets assets, ReadOnlySpan<uint> endpoints)
    {
        if (!CanPreparePath97f11(assets)) return null;
        string path = Path.Combine(assets.AssetsDir, "prepared-geometry", assets.MapId + "-path.bin");
        bool cached97f11 = !PreparedGeometry97f11.ShippedPack97f11(path), writableCache98 = false;
        if (cached97f11)
        {
            if (PreparedGeometry97f11.ReadCachedPack98(Path.GetFileName(path), out writableCache98) is not { } cached) return null;
            path = cached;
        }
        using var timing = new LoadTiming(cached97f11 ? "prepared railway path read (device cache)" : "prepared railway path read");
        try
        {
            using var file = File.OpenRead(path);
            using var reader = new BinaryReader(file);
            if (file.Length > 192 * 1024 * 1024 || reader.ReadUInt32() != PreparedPathVersion97f11 ||
                !reader.ReadBytes(32).AsSpan().SequenceEqual(PreparedGeometry97f11.SourceDigest(assets)))
                throw new InvalidDataException("Prepared rail path source differs.");
            var expected = reader.ReadBytes(32);
            long start = file.Position;
            if (!SHA256.HashData(file).AsSpan().SequenceEqual(expected)) throw new InvalidDataException("Prepared rail path checksum differs.");
            file.Position = start;
            int edges = PreparedGeometry97f11.Count(reader, 2_000_000), samples = PreparedGeometry97f11.Count(reader, 5_000_000);
            if (edges * 2 != endpoints.Length || edges == 0 || samples == 0) throw new InvalidDataException("Prepared rail path extent differs.");
            var positions = ReadArray97f11<Vector3>(file, samples);
            var tangents = ReadArray97f11<Vector3>(file, samples);
            var arc = ReadArray97f11<double>(file, samples);
            var first = ReadArray97f11<int>(file, edges);
            var last = ReadArray97f11<int>(file, edges);
            var length = ReadArray97f11<float>(file, edges);
            var reversed = ReadArray97f11<bool>(file, edges);
            var a = ReadArray97f11<int>(file, edges);
            var b = ReadArray97f11<int>(file, edges);
            var chainFirst = ReadArray97f11<int>(file, edges);
            var chainLast = ReadArray97f11<int>(file, edges);
            for (int i = 0; i < edges; i++)
                if (a[i] != endpoints[i * 2] || b[i] != endpoints[i * 2 + 1] || chainFirst[i] < 0 ||
                    chainFirst[i] > first[i] || first[i] > last[i] || last[i] > chainLast[i] || chainLast[i] >= samples)
                    throw new InvalidDataException("Prepared rail path edge ownership differs.");
            int chainCount = PreparedGeometry97f11.Count(reader, edges);
            var chains = new List<List<int>>(chainCount);
            int remaining = edges;
            for (int i = 0; i < chainCount; i++)
            {
                int size = PreparedGeometry97f11.Count(reader, remaining);
                var chain = ReadArray97f11<int>(file, size);
                if (chain.Any(edge => (uint)edge >= (uint)edges)) throw new InvalidDataException("Prepared rail path chain differs.");
                chains.Add(new List<int>(chain));
                remaining -= size;
            }
            if (remaining != 0 || file.Position != file.Length) throw new InvalidDataException("Prepared rail path trailer differs.");
            return new SmoothRailPath(positions, tangents, arc, first, last, length, reversed, a, b, chains, chainFirst, chainLast);
        }
        catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            Console.WriteLine("loading: prepared railway path refused: " + error.Message);
            if (writableCache98) PreparedGeometry97f11.DeleteCached97f11(path);
            return null;
        }
    }

    internal void ExportPrepared97f11(SceneAssets assets)
    {
        if (!CanPreparePath97f11(assets)) return;
        if (Environment.GetEnvironmentVariable("TRAINZLAB_BAKE_GEOMETRY97F11") is { } bake)
        {
            ExportPreparedTo97f11(assets, bake);
            return;
        }
        // build97-fix11 v2: keep the first load's railway path when the package leaves the pack out.
        if (!PreparedGeometry97f11.CachingAllowed97f11 ||
            PreparedGeometry97f11.ShippedPack97f11(Path.Combine(assets.AssetsDir, "prepared-geometry", assets.MapId + "-path.bin")) ||
            PreparedGeometry97f11.RuntimeCache97f11() is not { } cache) return;
        try { ExportPreparedTo97f11(assets, cache); }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        { Console.WriteLine("loading: prepared railway path not cached: " + error.Message); }
    }

    private void ExportPreparedTo97f11(SceneAssets assets, string directory)
    {
        Directory.CreateDirectory(directory);
        string path = Path.Combine(directory, assets.MapId + "-path.bin");
        if (File.Exists(path)) return;
        string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            using (var file = File.Open(temporary, FileMode.CreateNew, FileAccess.ReadWrite))
            using (var writer = new BinaryWriter(file))
            {
                writer.Write(PreparedPathVersion97f11);
                writer.Write(PreparedGeometry97f11.SourceDigest(assets));
                long checksum = file.Position;
                writer.Write(new byte[32]);
                long start = file.Position;
                writer.Write(EdgeCount);
                writer.Write(SampleCount);
                WriteArray97f11(file, _positions);
                WriteArray97f11(file, _tangents);
                WriteArray97f11(file, _arc);
                WriteArray97f11(file, _edgeFirst);
                WriteArray97f11(file, _edgeLast);
                WriteArray97f11(file, _edgeLength);
                WriteArray97f11(file, _edgeReversed);
                WriteArray97f11(file, _edgeA);
                WriteArray97f11(file, _edgeB);
                WriteArray97f11(file, _edgeChainFirst);
                WriteArray97f11(file, _edgeChainLast);
                writer.Write(_edgeChains.Count);
                foreach (var chain in _edgeChains)
                {
                    writer.Write(chain.Count);
                    file.Write(MemoryMarshal.AsBytes(CollectionsMarshal.AsSpan(chain)));
                }
                writer.Flush();
                file.Position = start;
                byte[] digest = SHA256.HashData(file);
                file.Position = checksum;
                writer.Write(digest);
            }
            File.Move(temporary, path);
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }

    private static T[] ReadArray97f11<T>(Stream file, int count) where T : unmanaged
    {
        var result = new T[count];
        file.ReadExactly(MemoryMarshal.AsBytes(result.AsSpan()));
        return result;
    }

    private static void WriteArray97f11<T>(Stream file, T[] values) where T : unmanaged
        => file.Write(MemoryMarshal.AsBytes(values.AsSpan()));
}
