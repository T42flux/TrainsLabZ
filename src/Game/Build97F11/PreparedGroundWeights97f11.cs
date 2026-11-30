using System.IO.Compression;
using System.Security.Cryptography;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

internal static class PreparedGroundWeights97f11
{
    internal static byte[][]? Read(SceneAssets assets, GroundWeightAtlas922 atlas)
    {
        string path = Path.Combine(assets.AssetsDir, "prepared-geometry", assets.MapId + "-ground.bin");
        if (!File.Exists(path)) return null;
        using var timing = new LoadTiming("prepared ground weights");
        try
        {
            using var packed = File.OpenRead(path);
            using var reader = new BinaryReader(packed);
            int pageBytes = checked(atlas.Width * atlas.Height * 4);
            if (packed.Length > (long)pageBytes * atlas.Pages + 128 ||
                reader.ReadUInt32() != 0x57475a54 || reader.ReadInt32() != 1 ||
                reader.ReadInt32() != atlas.Width || reader.ReadInt32() != atlas.Height ||
                reader.ReadInt32() != atlas.Pages ||
                !reader.ReadBytes(32).AsSpan().SequenceEqual(PreparedGeometry97f11.SourceDigest(assets)))
                throw new InvalidDataException("Prepared ground atlas differs from its source.");

            byte[] expected = reader.ReadBytes(32);
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            using var compressed = new DeflateStream(packed, CompressionMode.Decompress);
            var result = new byte[atlas.Pages][];
            for (int i = 0; i < result.Length; i++)
            {
                GpuUploadQueue.CheckColdCancellation922();
                byte[] page = new byte[pageBytes];
                compressed.ReadExactly(page);
                hash.AppendData(page);
                result[i] = page;
            }
            if (compressed.ReadByte() != -1 || !hash.GetHashAndReset().AsSpan().SequenceEqual(expected))
                throw new InvalidDataException("Prepared ground weight bytes differ.");
            return result;
        }
        catch (Exception error) when (error is IOException or InvalidDataException or UnauthorizedAccessException)
        {
            Console.WriteLine($"loading: prepared ground weights refused: {error.Message}");
            return null;
        }
    }
}
