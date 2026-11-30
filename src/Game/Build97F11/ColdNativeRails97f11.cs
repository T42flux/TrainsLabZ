using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

public static partial class NativeSourceSplineGeometry
{
    private const uint ColdRailMagic97f11 = 0x524c5a54;
    private const int ColdRailFormat97f11 = 1;
    private const int MaximumPackedRails97f11 = 32 * 1024 * 1024;
    private sealed record ColdRailPreparation97f11(Preparation Report, float[] Positions,
        IReadOnlyDictionary<int, SourceEdge> Edges);

    private static ColdRailPreparation97f11? TryReadColdRails97f11(SceneAssets assets)
    {
        if (assets.MapId != "rosworth-vale-sp2" || !PreparedGeometry97f11.IsImmutableDriver(assets) ||
            Environment.GetEnvironmentVariable("TRAINZLAB_PREPARED_GEOMETRY97F11") == "0" ||
            Environment.GetEnvironmentVariable("TRAINZLAB_PACKED_RAILS97F11") == "0")
            return null;
        string file = Path.Combine(assets.AssetsDir, "prepared-geometry", assets.MapId + "-native-rail.bin");
        if (!File.Exists(file)) return null;
        try
        {
            using var timing = new LoadTiming("packed source rail preparation");
            return ReadColdRails97f11(assets, file);
        }
        catch (Exception error) when (error is IOException or InvalidDataException or ArgumentException or OverflowException)
        {
            Console.WriteLine("loading: packed source rail preparation refused: " + error.Message);
            return null;
        }
    }

    private static ColdRailPreparation97f11 ReadColdRails97f11(SceneAssets assets, string path)
    {
        using var file = File.OpenRead(path);
        using var header = new BinaryReader(file);
        if (header.ReadUInt32() != ColdRailMagic97f11 || header.ReadInt32() != ColdRailFormat97f11 ||
            !header.ReadBytes(32).AsSpan().SequenceEqual(PreparedGeometry97f11.SourceDigest(assets)))
            throw new InvalidDataException("Cold rail input fingerprint differs");
        int bytes = header.ReadInt32();
        if (bytes < 1 || bytes > MaximumPackedRails97f11) throw new InvalidDataException("Cold rail pack bounds");
        var sha = header.ReadBytes(32);
        var data = new byte[bytes];
        using (var zip = new DeflateStream(file, CompressionMode.Decompress, true))
        {
            zip.ReadExactly(data);
            if (zip.ReadByte() >= 0) throw new InvalidDataException("Cold rail pack trailer");
        }
        if (!SHA256.HashData(data).AsSpan().SequenceEqual(sha))
            throw new InvalidDataException("Cold rail output fingerprint differs");

        using var reader = new BinaryReader(new MemoryStream(data, writable: false));
        var report = new Preparation(reader.ReadInt32(), reader.ReadInt32(), reader.ReadInt32(),
            reader.ReadSingle(), reader.ReadSingle());
        if (report.Vertices != assets.Track.VertexCount || report.InteriorVertices > report.Vertices ||
            report.InteriorVertices < 0 || report.Links != assets.LinkHandles.Count(row => row.Class == "rail") ||
            !float.IsFinite(report.MaxDisplacementM) || !float.IsFinite(report.MaxEndpointRoundingM))
            throw new InvalidDataException("Cold rail pack is from another layout");
        var positions = ReadFloatArray97f11(reader, checked(report.Vertices * 3));
        int count = reader.ReadInt32();
        if (count < 1 || count > report.Links) throw new InvalidDataException("Cold rail coefficient extent");
        var coefficients = new float[count][];
        for (int i = 0; i < count; i++) coefficients[i] = ReadFloatArray97f11(reader, 12);
        var edges = new Dictionary<int, SourceEdge>(assets.Track.EdgeCount);
        for (int edge = 0; edge < assets.Track.EdgeCount; edge++)
        {
            int row = reader.ReadInt32();
            uint sector = reader.ReadUInt32();
            float start = reader.ReadSingle();
            float end = reader.ReadSingle();
            if ((uint)row >= (uint)count || !float.IsFinite(start) || start is < 0 or > 1 ||
                !float.IsFinite(end) || end is < 0 or > 1)
                throw new InvalidDataException("Cold rail edge has no valid coefficient owner");
            edges.Add(edge, new(coefficients[row], sector, start, end));
        }
        if (reader.BaseStream.Position != bytes) throw new InvalidDataException("Cold rail pack has unconsumed data");
        return new(report, positions, edges);
    }

    private static float[] ReadFloatArray97f11(BinaryReader reader, int count)
    {
        var values = new float[count];
        reader.BaseStream.ReadExactly(MemoryMarshal.AsBytes(values.AsSpan()));
        if (values.Any(value => !float.IsFinite(value))) throw new InvalidDataException("Non-finite cold rail input");
        return values;
    }

    private static byte[] ColdRailBody97f11(Preparation report, float[] positions,
        IReadOnlyDictionary<int, SourceEdge> edges)
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write(report.Links);
        writer.Write(report.Vertices);
        writer.Write(report.InteriorVertices);
        writer.Write(report.MaxDisplacementM);
        writer.Write(report.MaxEndpointRoundingM);
        writer.Write(MemoryMarshal.AsBytes(positions.AsSpan()));

        var coefficientRows = new List<float[]>();
        var indices = new Dictionary<float[], int>(ReferenceEqualityComparer.Instance);
        for (int edge = 0; edge < edges.Count; edge++)
        {
            float[] values = edges[edge].Coefficients;
            if (!indices.TryAdd(values, coefficientRows.Count)) continue;
            coefficientRows.Add(values);
        }
        writer.Write(coefficientRows.Count);
        foreach (float[] row in coefficientRows) writer.Write(MemoryMarshal.AsBytes(row.AsSpan()));
        for (int edge = 0; edge < edges.Count; edge++)
        {
            var value = edges[edge];
            writer.Write(indices[value.Coefficients]);
            writer.Write(value.Sector);
            writer.Write(value.A);
            writer.Write(value.B);
        }
        writer.Flush();
        return stream.ToArray();
    }

    internal static void BakeColdRails97f11(SceneAssets assets, string path)
    {
        if (PreparedGeometry97f11.IsImmutableDriver(assets))
            throw new InvalidOperationException("Bake requires the unpacked producer");
        var report = Prepare(assets) ?? throw new InvalidDataException("No native rail geometry");
        var data = ColdRailBody97f11(report, assets.Track.Vertices, Prepared.GetValue(assets,
            _ => throw new InvalidOperationException("No completed rail geometry")).Edges);
        if (data.Length > MaximumPackedRails97f11) throw new InvalidDataException("Cold rail pack extent");
        using (var file = File.Create(path))
        using (var header = new BinaryWriter(file))
        {
            header.Write(ColdRailMagic97f11);
            header.Write(ColdRailFormat97f11);
            header.Write(PreparedGeometry97f11.SourceDigest(assets));
            header.Write(data.Length);
            header.Write(SHA256.HashData(data));
            using var zip = new DeflateStream(file, CompressionLevel.Optimal, true);
            zip.Write(data);
        }
        var read = ReadColdRails97f11(assets, path);
        if (!data.AsSpan().SequenceEqual(ColdRailBody97f11(read.Report, read.Positions, read.Edges)))
            throw new InvalidDataException("Source rail binary comparison failed");
        Console.WriteLine($"Prepared source rail matches {data.Length} bytes, {read.Report.Links} links, " +
            $"{read.Report.Vertices} vertices, {read.Edges.Count} edge samples. SHA-256 {Convert.ToHexString(SHA256.HashData(data))}");
    }
}
