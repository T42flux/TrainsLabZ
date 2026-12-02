using System.Buffers.Binary;
using System.Text;

namespace TrainzLab.Engine;

/// <summary>Checks the executable format-2 library against the installed typed receiver's source.</summary>
internal static class ClassicRuleByteContract98
{
    private sealed record Library(byte[] Header, string[] Strings, (uint Kind, string Name)[] Classes,
        (uint Class, string Signature, uint Slot)[] Links, Dictionary<string, byte[]> Methods);

    internal static bool Extends(byte[] baseline, byte[] source, string script, string owner, string method, string constant)
    {
        try
        {
            Library original = Read(baseline, script);
            Library imported = Read(source, script);
            if (!original.Header.AsSpan().SequenceEqual(imported.Header) ||
                !original.Classes.SequenceEqual(imported.Classes) ||
                imported.Strings.Length != original.Strings.Length + 2 ||
                !original.Strings.SequenceEqual(imported.Strings.Where(value => value != method && value != constant)) ||
                imported.Methods.Count != original.Methods.Count + 1 ||
                !imported.Methods.TryGetValue(method, out var extension) ||
                extension is not [0x49, _, _, 0x6f] ||
                imported.Strings[U16(extension, 1)] != constant ||
                imported.Links.Length != original.Links.Length + 1 ||
                !original.Links.SequenceEqual(imported.Links.Where(link => link.Signature != method)))
                return false;

            var added = imported.Links.Single(link => link.Signature == method);
            if (imported.Classes[added.Class].Name != owner || original.Links.Any(link => link.Slot == added.Slot))
                return false;
            foreach (var (signature, body) in original.Methods)
            {
                if (!imported.Methods.TryGetValue(signature, out var actual) ||
                    !body.AsSpan().SequenceEqual(actual) ||
                    !Decode(body, original.Strings, imported.Strings, added.Slot))
                    return false;
            }
            return true;
        }
        catch (Exception ex) when (ex is InvalidDataException or IndexOutOfRangeException or ArgumentOutOfRangeException
                                   or OverflowException or InvalidOperationException)
        {
            return false;
        }
    }

    private static Library Read(byte[] bytes, string script)
    {
        ReadOnlySpan<byte> data = bytes;
        int nameLength = Count(data, 20, 256);
        if (U32(data, 0) != data.Length || nameLength < 2 ||
            data[23 + nameLength] != 0 || Encoding.Latin1.GetString(data.Slice(24, nameLength - 1)) != script)
            throw new InvalidDataException("Invalid typed rule library header.");
        int start = 24 + nameLength;
        int links = Count(data, start + 8, 1024);
        int cursor = start + 12 + 8 * links;
        if (links == 0 || U32(data, start) != 12 + 8 * links || U32(data, start + 4) != 2 ||
            !data.Slice(12, 8).SequenceEqual(data.Slice(start + 12, 8)))
            throw new InvalidDataException("Invalid typed rule library links.");
        byte[] header = data[..cursor].ToArray();
        header.AsSpan(0, 4).Clear();
        header.AsSpan(12, 8).Clear();
        header.AsSpan(start + 12, 8).Clear();

        var text = Section(data, ref cursor, 3);
        var type = Section(data, ref cursor, 4);
        var dispatch = Section(data, ref cursor, 5);
        var code = Section(data, ref cursor, 6);
        if (cursor != data.Length)
            throw new InvalidDataException("Extra typed rule library sections.");
        string[] strings = ReadStrings(text);
        int classCount = Count(type, 8, 1024), dispatchCount = Count(dispatch, 8, 4096);
        if (type.Length != 12 + 8 * classCount || dispatch.Length != 12 + 12 * dispatchCount)
            throw new InvalidDataException("Invalid typed rule class or dispatch table.");
        var classes = new (uint Kind, string Name)[classCount];
        for (int i = 0; i < classCount; i++)
            classes[i] = (U32(type, 12 + i * 8), strings[Count(type, 16 + i * 8, strings.Length - 1)]);
        var slots = new (uint Class, string Signature, uint Slot)[dispatchCount];
        for (int i = 0; i < dispatchCount; i++)
        {
            int at = 12 + i * 12;
            slots[i] = (checked((uint)Count(dispatch, at, classes.Length - 1)),
                        strings[Count(dispatch, at + 4, strings.Length - 1)], U32(dispatch, at + 8));
        }
        return new(header, strings, classes, slots, ReadMethods(code, strings));
    }

    private static string[] ReadStrings(ReadOnlySpan<byte> section)
    {
        int count = Count(section, 8, 4096);
        int start = 12 + 4 * count;
        var pool = section[start..];
        var offsets = new Dictionary<int, string>();
        var unique = new HashSet<string>(StringComparer.Ordinal);
        int cursor = 0;
        for (int i = 0; i < count; i++)
        {
            int size = pool[cursor..].IndexOf((byte)0);
            if (size < 0)
                throw new InvalidDataException("Invalid typed rule string pool.");
            string value = Encoding.Latin1.GetString(pool.Slice(cursor, size));
            if (!unique.Add(value))
                throw new InvalidDataException("Duplicate typed rule string.");
            offsets.Add(cursor, value);
            cursor += size + 1;
        }
        if (pool.Length - cursor > 3 || pool[cursor..].IndexOfAnyExcept((byte)0) >= 0)
            throw new InvalidDataException("Incomplete typed rule string pool.");
        var result = new string[count];
        for (int i = 0; i < result.Length; i++)
        {
            if (!offsets.Remove(Count(section, 12 + i * 4, pool.Length - 1), out var value))
                throw new InvalidDataException("Invalid typed rule string offset.");
            result[i] = value;
        }
        return result;
    }

    private static Dictionary<string, byte[]> ReadMethods(ReadOnlySpan<byte> section, string[] strings)
    {
        if (U32(section, 8) != 1 || U32(section, 12) != section.Length - 12)
            throw new InvalidDataException("Invalid typed rule code section.");
        var result = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        int start = 12;
        for (int end = 16; end <= section.Length; end += 4)
        {
            if (end < section.Length && !section.Slice(end, 4).SequenceEqual("lgbd"u8))
                continue;

            string signature = "<library initializer>";
            int firstWord = start;
            if (start != 12)
            {
                int debugCount = Count(section, start, 4096);
                int tag = start + 8 + 8 * debugCount;
                if (tag + 8 > end || U32(section, start + 4) != 0 || U32(section, tag) != 9)
                    throw new InvalidDataException("Invalid typed rule method descriptor.");
                signature = strings[Count(section, tag + 4, strings.Length - 1)];
                if (!signature.Contains("::", StringComparison.Ordinal))
                    throw new InvalidDataException("Invalid typed rule method signature.");
                firstWord = tag + 8;
            }
            // A recorded method ends at the next aligned marker, or the section end.
            // Consider compiler padding only after its size word and a complete instruction stream.
            for (int sizeAt = firstWord; sizeAt <= end - 5; sizeAt += 4)
            {
                uint size = U32(section, sizeAt);
                int available = end - sizeAt - 4;
                if (size == 0 || size > available || available - size > 3)
                    continue;
                var body = section.Slice(sizeAt + 4, (int)size);
                if ((size == 1 && body[0] != 0x6d) || !Decode(body, strings, strings, null) ||
                    section.Slice(sizeAt + 4 + (int)size, available - (int)size).IndexOfAnyExcept((byte)0xff) >= 0)
                    continue;
                if (result.TryAdd(signature, body.ToArray()))
                    break;
                throw new InvalidDataException("Duplicate typed rule method.");
            }
            if (!result.ContainsKey(signature))
                throw new InvalidDataException("Incomplete typed rule method body.");
            start = end + 4;
        }
        if (start != section.Length + 4 || result.Count == 0)
            throw new InvalidDataException("Incomplete typed rule code section.");
        return result;
    }

    // Format-2 operand sizes from the original ANG1 opcode table. Shared bodies must
    // preserve even literal references whose string indexes are reused by the compiler.
    private static bool Decode(ReadOnlySpan<byte> body, string[] original, string[] source, uint? addedSlot)
    {
        for (int at = 0; at < body.Length;)
        {
            byte op = body[at];
            int size = op switch
            {
                0x1e or >= 0x2b and <= 0x33 or >= 0x5e and <= 0x60 => 5,
                >= 0x1f and <= 0x24 or 0x49 or >= 0x57 and <= 0x5a or >= 0x61 and <= 0x6c or 0x72 => 3,
                0x70 when body.Length - at >= 3 => 3 + 8 * U16(body, at + 1),
                0x71 when body.Length - at >= 3 => 7 + 8 * U16(body, at + 1),
                0x70 or 0x71 or > 0x73 => 0,
                _ => 1,
            };
            if (size == 0 || size > body.Length - at)
                return false;
            if (op == 0x49 && !SameLiteral(U16(body, at + 1), original, source))
                return false;
            if (op is >= 0x5e and <= 0x60 && U16(body, at + 3) == addedSlot ||
                op == 0x72 && U16(body, at + 1) == addedSlot)
                return false;
            if (op == 0x70)
            {
                int end = at + 3 + 4 * U16(body, at + 1);
                for (int index = at + 3; index < end; index += 2)
                    if (!SameLiteral(U16(body, index), original, source))
                        return false;
            }
            at += size;
        }
        return true;
    }

    private static bool SameLiteral(int index, string[] baseline, string[] source) =>
        index < baseline.Length && index < source.Length && baseline[index] == source[index];

    private static ReadOnlySpan<byte> Section(ReadOnlySpan<byte> data, ref int cursor, uint kind)
    {
        int size = Count(data, cursor, data.Length - cursor);
        if (size < 12 || U32(data, cursor + 4) != kind)
            throw new InvalidDataException("Unexpected typed rule library section.");
        var section = data.Slice(cursor, size);
        cursor += size;
        return section;
    }

    private static ushort U16(ReadOnlySpan<byte> data, int at) => BinaryPrimitives.ReadUInt16LittleEndian(data[at..]);
    private static uint U32(ReadOnlySpan<byte> data, int at) => BinaryPrimitives.ReadUInt32LittleEndian(data[at..]);
    private static int Count(ReadOnlySpan<byte> data, int at, int max)
    {
        uint count = U32(data, at);
        return max >= 0 && count <= max ? (int)count : throw new InvalidDataException("Invalid typed rule extent.");
    }
}
