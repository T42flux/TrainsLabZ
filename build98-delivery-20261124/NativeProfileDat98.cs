using System.Buffers.Binary;

namespace TrainzLab.Engine;

/// <summary>Locate the editable packet owners in an original Classic profile DAT.</summary>
internal static class NativeProfileDat98
{
    private sealed record Layout(int PacketCount, int? ClockPacket, int? ExtensionPacket);

    private static readonly IReadOnlyDictionary<uint, Layout> EditableLayouts = new Dictionary<uint, Layout>
    {
        [3] = new(3, null, null),
        [4] = new(7, 5, 6),
    };

    internal static (int Offset, int Length)[] EditablePrefix(ReadOnlySpan<byte> data, int required)
    {
        uint version = Word(data, 0);
        if (!EditableLayouts.TryGetValue(version, out var layout))
            throw new NotSupportedException("Unsupported editable native profile DAT version " + version + ".");
        if (required < 1 || required > layout.PacketCount)
            throw new ArgumentOutOfRangeException(nameof(required));

        int offset = 4;
        var packets = new (int Offset, int Length)[layout.ClockPacket.HasValue ? layout.PacketCount : required];
        for (int i = 0; i < packets.Length; i++)
        {
            uint length = Word(data, offset);
            offset += 4;
            if (length > data.Length - offset)
                throw new InvalidDataException("Profile block exceeds its owning DAT extent.");
            packets[i] = (offset, (int)length);
            offset += (int)length;
        }

        if (layout.ClockPacket is int clockIndex)
        {
            var clock = packets[clockIndex];
            if (clock.Length != 20 || !data.Slice(clock.Offset, clock.Length).SequenceEqual(data[offset..]))
                throw new InvalidDataException("Profile does not retain the matching native clock suffix.");
        }
        if (layout.ExtensionPacket is int extensionIndex)
        {
            var extension = packets[extensionIndex];
            if (extension.Length != 12 || Word(data, extension.Offset) != 1 ||
                Word(data, extension.Offset + 4) != 0 || Word(data, extension.Offset + 8) != 0)
                throw new NotSupportedException("Unsupported extension in editable native profile DAT.");
        }
        return packets[..required];
    }

    private static uint Word(ReadOnlySpan<byte> data, int offset)
    {
        if (offset < 0 || offset > data.Length - 4)
            throw new InvalidDataException("Truncated native profile DAT packet header.");
        return BinaryPrimitives.ReadUInt32LittleEndian(data[offset..]);
    }
}
