using System.Buffers.Binary;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Engine;

internal sealed record PartitionedSaveActor98(uint Id, uint Tag, SurveyorNativeKuid Asset,
    string Member, int Offset, ReadOnlyMemory<byte> State);
internal sealed record PartitionedSaveVertex98(uint Id, short X, short Y, byte Branch, string Member, int Offset);
internal sealed record PartitionedSaveFrame98(uint Id, SurveyorNativeKuid Asset, int Offset, ReadOnlyMemory<byte> Body);

/// <summary>Read the shared partition and DAT4 frames without applying runtime state.</summary>
internal static class PartitionedFirstSaveWire98
{
    private static readonly byte[] ActorHeader = Convert.FromHexString("080000000c000000ffffffff");
    private static readonly byte[] ActorTrailer = Convert.FromHexString("ffffffffffffffffffffffff00000000");
    private static readonly byte[] VertexHeader = Convert.FromHexString("0800000002000000ffffffffffffffff");
    private static readonly byte[] VertexTrailer = Convert.FromHexString("ffffffffffffffff00000000");
    private static readonly byte[] DatBankTrailer = Convert.FromHexString("ffffffff10000000ebceedfe0800000000000000ffffffff");

    internal static Dictionary<uint, PartitionedSaveActor98> Actors(PartitionedNativeProfileImports98.Profile profile,
        SurveyorNativeRecords route)
    {
        var owners = route.Records.ToDictionary(row => row.Id);
        var result = new Dictionary<uint, PartitionedSaveActor98>();
        foreach (var (name, _, _) in Members(profile, "obs"))
        {
            byte[] data = profile.ReadMember(name);
            int end = PayloadEnd(data, ActorHeader, ActorTrailer, name);
            int cursor = ActorHeader.Length;
            while (cursor < end)
            {
                if (cursor > end - 16) throw new InvalidDataException("Truncated profile OBS state header.");
                uint id = Word(data, cursor), tag = Word(data, cursor + 4);
                int start = cursor + 16;
                int count = FrameSize(data, cursor + 8, end - start);
                if (count < 10 || Word(data, cursor + 12) != 0 || Word(data, start) != 102 || Word(data, start + 4) != 1 ||
                    !owners.TryGetValue(id, out var owner) || owner.Tag != tag ||
                    !result.TryAdd(id, new(id, tag, owner.Asset, name, cursor, data.AsMemory(start, count))))
                    throw new InvalidDataException("A profile OBS state has no unique exact route actor and tag.");
                cursor = start + count;
            }
        }
        return result;
    }

    internal static Dictionary<uint, PartitionedSaveVertex98> Vertices(PartitionedNativeProfileImports98.Profile profile,
        SurveyorNativeTrack route)
    {
        var knots = route.RawKnots.ToDictionary(row => row.Id);
        var result = new Dictionary<uint, PartitionedSaveVertex98>();
        foreach (var (name, x, y) in Members(profile, "vtx"))
        {
            byte[] data = profile.ReadMember(name);
            int end = PayloadEnd(data, VertexHeader, VertexTrailer, name);
            if ((end - VertexHeader.Length) % 10 != 0) throw new InvalidDataException("Invalid profile VTX row extent.");
            for (int at = VertexHeader.Length; at < end; at += 10)
            {
                uint id = Word(data, at);
                byte branch = data[at + 9];
                if (Word(data, at + 4) != 2 || data[at + 8] != 7 || branch > 1 || !knots.ContainsKey(id))
                    throw new InvalidDataException("Unsupported or foreign profile VTX state.");
                var point = route.ReadKnot(id).Position;
                if (point.SectorX != x || point.SectorY != y || !result.TryAdd(id, new(id, x, y, branch, name, at)))
                    throw new InvalidDataException("A profile VTX state has no unique same-sector legacy knot.");
            }
        }
        return result;
    }

    internal static bool HasEmptyTrackState(PartitionedNativeProfileImports98.Profile profile)
    {
        foreach (var (name, _, _) in Members(profile, "trk"))
            if (PayloadEnd(profile.ReadMember(name), VertexHeader, VertexTrailer, name) != VertexHeader.Length) return false;
        return true;
    }

    private static (string Name, short X, short Y)[] Members(PartitionedNativeProfileImports98.Profile profile, string extension)
    {
        byte[] index = profile.ReadMember("profile_index." + extension);
        if (index.Length < 16 || Word(index, 0) != 2 || (index.Length - 16) % 5 != 0 || Word(index, 4) != (index.Length - 16) / 5)
            throw new InvalidDataException("Invalid profile partition index extent.");
        var members = new (string, short, short)[(index.Length - 16) / 5];
        var seen = new HashSet<(short, short)>();
        for (int i = 0; i < members.Length; i++)
        {
            int at = 8 + i * 5;
            short x = BinaryPrimitives.ReadInt16LittleEndian(index.AsSpan(at)), y = BinaryPrimitives.ReadInt16LittleEndian(index.AsSpan(at + 2));
            if (index[at + 4] != 0 || !seen.Add((x, y))) throw new InvalidDataException("Invalid profile partition coordinate.");
            members[i] = (FormattableString.Invariant($"profile_{x}_{y}.{extension}"), x, y);
        }
        return members;
    }

    internal static ReadOnlyMemory<byte>[] DatBlocks(byte[] data, int count, out int tail)
    {
        if (data.Length < 4 || Word(data, 0) != 4) throw new InvalidDataException("Expected a native DAT4 profile.");
        var blocks = new ReadOnlyMemory<byte>[count];
        tail = 4;
        for (int block = 0; block < count; block++)
        {
            if (tail > data.Length - 4) throw new InvalidDataException("Truncated native DAT4 block.");
            int size = FrameSize(data, tail, data.Length - tail - 4);
            blocks[block] = data.AsMemory(tail + 4, size);
            tail += 4 + size;
        }
        return blocks;
    }

    internal static PartitionedSaveFrame98[] DatBank(ReadOnlyMemory<byte> block, int sourceOffset, ReadOnlySpan<byte> tag)
    {
        ReadOnlySpan<byte> data = block.Span;
        if (data.Length < 8 + DatBankTrailer.Length || Word(data, 0) != 8 || Word(data, 4) != 0 || !data.EndsWith(DatBankTrailer))
            throw new InvalidDataException("Unsupported native DAT4 bank envelope.");
        int end = data.Length - DatBankTrailer.Length, cursor = 8;
        var result = new List<PartitionedSaveFrame98>();
        var owners = new HashSet<uint>();
        while (cursor < end)
        {
            uint id = 0;
            if (cursor > end - 20 || !data.Slice(cursor + 4, 4).SequenceEqual(tag) || !owners.Add(id = Word(data, cursor)))
                throw new InvalidDataException("Invalid native DAT4 bank record.");
            int start = cursor + 20, size = FrameSize(data, cursor + 16, end - start);
            result.Add(new(id, new(Word(data, cursor + 8), Word(data, cursor + 12)), sourceOffset + cursor, block.Slice(start, size)));
            cursor = start + size;
        }
        return result.ToArray();
    }

    internal static SurveyorNativeConfig RuleProperties(PartitionedSaveFrame98 rule)
    {
        var body = rule.Body.Span;
        if (body.Length < 24 || Word(body, 0) != 6 || Word(body, 4) != body.Length - 8)
            throw new InvalidDataException("Unknown DAT4 rule body version.");
        int marker = body[8..].IndexOf("ACS$"u8);
        if (marker < 0) throw new InvalidDataException("Missing DAT4 rule property frame.");
        return new SurveyorNativeConfig(body[(marker + 8)..].ToArray());
    }

    internal static SurveyorNativeConfig Nested(SurveyorNativeConfig source, string key)
    {
        byte[] payload = Field(source, key, 0);
        var framed = new byte[16 + payload.Length];
        "ACS$"u8.CopyTo(framed);
        BinaryPrimitives.WriteUInt32LittleEndian(framed.AsSpan(4), 1);
        BinaryPrimitives.WriteInt32LittleEndian(framed.AsSpan(12), payload.Length);
        payload.CopyTo(framed, 16);
        return new SurveyorNativeConfig(framed);
    }

    internal static int Integer(SurveyorNativeConfig source, string key) => unchecked((int)Word(Field(source, key, 1, 4), 0));
    internal static float Real(SurveyorNativeConfig source, string key) => BitConverter.UInt32BitsToSingle(Word(Field(source, key, 2, 4), 0));

    private static byte[] Field(SurveyorNativeConfig source, string key, byte kind, int? length = null)
    {
        var matches = source.Fields.Where(field => field.Name == key).ToArray();
        if (matches.Length != 1 || matches[0].Kind != kind || length is int size && matches[0].Value.Length != size)
            throw new InvalidDataException("Invalid native DAT4 rule property: " + key);
        return matches[0].Value;
    }

    private static int PayloadEnd(byte[] data, byte[] header, byte[] trailer, string name)
    {
        var span = data.AsSpan();
        if (span.Length < header.Length + trailer.Length || !span.StartsWith(header) || !span.EndsWith(trailer))
            throw new InvalidDataException("Unsupported native partition framing: " + name);
        return span.Length - trailer.Length;
    }

    private static int FrameSize(ReadOnlySpan<byte> data, int at, int maximum)
    {
        uint size = Word(data, at);
        if (maximum < 0 || size > maximum) throw new InvalidDataException("Native record exceeds its owning extent.");
        return (int)size;
    }

    internal static uint Word(ReadOnlySpan<byte> data, int at) => BinaryPrimitives.ReadUInt32LittleEndian(data[at..]);
}
