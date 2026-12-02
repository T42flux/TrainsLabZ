using System.Buffers.Binary;

namespace TrainzLab.Assets;

/// <summary>Validates the original PMIN bank alongside the retained indexed mesh resource.</summary>
internal static class ClassicProgressiveMesh98
{
    internal static void RequireModel(ReadOnlySpan<byte> data, string name, CancellationToken cancellation = default)
    {
        if (data.Length < 12 || !data[..4].SequenceEqual("JIRF"u8) || Word(data[4..]) != data.Length - 8 ||
            !data[8..12].SequenceEqual("IDXM"u8))
            throw Invalid(name, "Invalid progressive indexed JIRF header or extent");
        data = data[12..];
        while (data.Length >= 8)
        {
            cancellation.ThrowIfCancellationRequested();
            var tag = data[..4];
            uint size = Word(data[4..]);
            data = data[8..];
            if (size > data.Length) throw Invalid(name, "Truncated progressive JIRF chunk");
            if (tag.SequenceEqual("PMIN"u8))
            {
                if (size != data.Length) throw Invalid(name, "PMIN must be the final indexed JIRF chunk");
                ValidateBank(data, name, cancellation);
                return;
            }
            data = data[(int)size..];
        }
        throw Invalid(name, "Missing original PMIN bank");
    }

    internal static void ValidateBank(ReadOnlySpan<byte> data, string name, CancellationToken cancellation)
    {
        cancellation.ThrowIfCancellationRequested();
        if (data.Length < 20) throw Invalid(name, "Truncated PMIN header");
        uint version = Word(data);
        if (version != 101) throw Invalid(name, $"Unsupported PMIN version {version}");
        uint words = Word(data[4..]);
        uint items = Word(data[8..]);
        uint groups = Word(data[12..]);
        uint levels = Word(data[16..]);
        long first = 20 + words * 4L;
        long second = first + items * 16L;
        long third = second + groups * 8L;
        if (third + levels * 4L != data.Length) throw Invalid(name, "PMIN table extent differs from its counts");

        // The original mobile loader at 0x2a7284 constructs prefix pointers
        // across these three banks, then releases the temporary tables.
        CheckChildCount(data[(int)first..(int)second], 16, 12, words, name, cancellation);
        CheckChildCount(data[(int)second..(int)third], 8, 4, items, name, cancellation);
        CheckChildCount(data[(int)third..], 4, 0, groups, name, cancellation);
    }

    private static void CheckChildCount(ReadOnlySpan<byte> rows, int stride, int countOffset, uint limit,
        string name, CancellationToken cancellation)
    {
        long total = 0;
        for (int offset = 0; offset < rows.Length; offset += stride)
        {
            if ((offset & 0x3fff) == 0) cancellation.ThrowIfCancellationRequested();
            total += Word(rows[(offset + countOffset)..]);
            if (total > limit) throw Invalid(name, "PMIN child count leaves its original table");
        }
        if (total != limit) throw Invalid(name, "PMIN parent and child counts disagree");
    }

    private static uint Word(ReadOnlySpan<byte> data) => BinaryPrimitives.ReadUInt32LittleEndian(data);
    private static InvalidDataException Invalid(string name, string reason) => new($"{reason}: {name}");
}
