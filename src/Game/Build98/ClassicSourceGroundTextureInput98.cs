using System.Buffers.Binary;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Assets;

public static partial class ClassicSourceGroundTextures98
{
    private static readonly Regex ConfigTokens = new("//[^\\r\\n]*|\"(?:\\\\.|[^\"\\\\])*\"|<[^>\\r\\n]+>|[{}]|[^\\s{}\"]+",
        RegexOptions.CultureInvariant);
    private static readonly Regex KuidTag = new(@"^<?kuid(2?):(-?[0-9]+):([0-9]+)(?::([0-9]+))?>?$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private static readonly Regex BareOwnerKey = new(@"\A(?:0|-?[1-9][0-9]{0,7}):(?:0|[1-9][0-9]{0,9})\z",
        RegexOptions.CultureInvariant);
    private static readonly Regex UnknownArchive = new(@"\.tzarc(?:_[0-9]+)?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    internal static Dictionary<string, object> BinaryConfig(byte[] bytes, int depth = 0)
    {
        if (bytes.Length > MiB || depth > 40) throw new InvalidDataException("Classic config exceeds its size or nesting limits.");
        var result = new Dictionary<string, object>(StringComparer.Ordinal);
        foreach (var field in new SurveyorNativeConfig(bytes).Fields)
        {
            string name = field.Name.ToLowerInvariant();
            object value = field.Kind switch
            {
                0 => BinaryConfig(Envelope(field.Value), depth + 1),
                3 when depth == 0 && name == "license" && field.Value.Length == 0 => "",
                3 when depth == 0 && field.Value.Length != 0 && ClassicSourceConsists98.IsLegacyMetadataField(name) =>
                    ClassicSourceConsists98.ReadNativeText(field.Value, allowLegacyMetadata: true),
                // Older archives can encode empty author and contact metadata as zero-byte strings.
                3 when depth == 0 && field.Value.Length == 0 &&
                    name is "author" or "organisation" or "contact-email" or "contact-website" => "",
                // Old CDPs can store one non-UTF-8 byte in this optional contact field.
                // Keep it opaque in the parsed metadata as well as in the retained original config.
                3 when depth == 0 && name == "contact-website" &&
                    field.Value is [>= 0x80, 0] => field.Value,
                3 => NativeText(field.Value),
                13 when field.Value.Length == 8 => NormalizeKey(new(
                    BinaryPrimitives.ReadUInt32LittleEndian(field.Value.AsSpan(4)),
                    BinaryPrimitives.ReadUInt32LittleEndian(field.Value))),
                1 when field.Value.Length == 4 => BinaryPrimitives.ReadInt32LittleEndian(field.Value),
                2 when field.Value.Length == 4 => BinaryPrimitives.ReadSingleLittleEndian(field.Value),
                2 when depth == 0 && name == "height-range" && field.Value.Length == 8 =>
                    new float[] { RgbComponent(field, 0), RgbComponent(field, 4) },
                1 or 2 when field.Value.Length == 12 &&
                    (depth == 0 && name == "rgb" || field.Kind == 2 && name == "fontcolor") =>
                    new float[] { RgbComponent(field, 0), RgbComponent(field, 4), RgbComponent(field, 8) },
                // Claude, 2 Dec 2026: an empty kind-5 tag is empty text, as the host reader and config.txt `""` give.
                5 when field.Value.Length == 0 => "",
                _ => field.Value,
            };
            if (name.Length == 0 || name.Any(char.IsControl) || !result.TryAdd(name, value))
                throw new InvalidDataException("Invalid or repeated Classic config field: " + name);
        }
        return result;
    }

    private static float RgbComponent(SurveyorNativeConfigField field, int offset) => field.Kind == 2
        ? BinaryPrimitives.ReadSingleLittleEndian(field.Value.AsSpan(offset))
        : BinaryPrimitives.ReadInt32LittleEndian(field.Value.AsSpan(offset));

    internal static Dictionary<string, object> TextConfig(byte[] bytes)
    {
        string text = DecodeText(bytes, allowUnicodeBom: true);
        var tokens = new List<Match>();
        int position = 0;
        foreach (Match token in ConfigTokens.Matches(text))
        {
            if (!text.AsSpan(position, token.Index - position).Trim().IsEmpty)
                throw new InvalidDataException("Invalid Classic config.txt token.");
            position = token.Index + token.Length;
            if (!token.Value.StartsWith("//", StringComparison.Ordinal)) tokens.Add(token);
        }
        if (!text.AsSpan(position).Trim().IsEmpty) throw new InvalidDataException("Invalid Classic config.txt tail.");
        int cursor = 0;
        return Read(0);

        Dictionary<string, object> Read(int depth)
        {
            if (depth > 40) throw new InvalidDataException("Classic config nesting exceeds 40.");
            var result = new Dictionary<string, object>(StringComparer.Ordinal);
            while (cursor < tokens.Count)
            {
                string tag = tokens[cursor++].Value;
                if (tag == "}" && depth != 0) return result;
                if (tag is "}" or "{") throw new InvalidDataException("Unbalanced Classic config field: " + tag);
                string name = Unquote(tag).ToLowerInvariant();
                if (depth == 0 && name is ("author" or "contact-email" or "contact-website" or "description" or "license" or "organisation"))
                {
                    var field = tokens[cursor - 1];
                    bool missing = cursor == tokens.Count || tokens[cursor].Value == "}" ||
                        text.AsSpan(field.Index + field.Length, tokens[cursor].Index - field.Index - field.Length).IndexOfAny('\r', '\n') >= 0 &&
                        Regex.IsMatch(tokens[cursor].Value, @"^[a-zA-Z][a-zA-Z0-9_-]*$", RegexOptions.CultureInvariant);
                    if (missing)
                    {
                        if (!result.TryAdd(name, "")) throw new InvalidDataException("Repeated Classic config field: " + name);
                        continue;
                    }
                }
                if (cursor == tokens.Count || tokens[cursor].Value == "}")
                    throw new InvalidDataException("Incomplete Classic config field: " + tag);
                var first = tokens[cursor++];
                string token = first.Value;
                object value = token == "{" ? Read(depth + 1) : Unquote(token);
                if (depth == 0 && name == "kuid" && int.TryParse(token, NumberStyles.None, CultureInfo.InvariantCulture, out int compactKuid))
                    value = compactKuid;
                if (depth == 0 && name is ("trackoffsets" or "trackdirections" or "chunky_info" or "rgb" or "height-range") && value is string list && token[0] != '"')
                {
                    var previous = first;
                    while (cursor < tokens.Count && (list.EndsWith(',') || tokens[cursor].Value.StartsWith(',')))
                    {
                        var next = tokens[cursor];
                        int gap = previous.Index + previous.Length;
                        if (text.AsSpan(gap, next.Index - gap).IndexOfAny('\r', '\n') >= 0) break;
                        if (next.Value is "{" or "}") break;
                        if (next.Length > 8192 - list.Length)
                            throw new InvalidDataException("Classic bridge lane declaration exceeds 8192 characters.");
                        list += next.Value;
                        previous = next;
                        cursor++;
                    }
                    value = list;
                }
                if (name.Length == 0 || name.Any(char.IsControl) || !result.TryAdd(name, value))
                    throw new InvalidDataException("Invalid or repeated Classic config field: " + name);
            }
            if (depth != 0) throw new InvalidDataException("Unclosed Classic config container.");
            return result;
        }

        static string Unquote(string token) => token[0] != '"' ? token :
            Regex.Replace(token[1..^1], "\\\\([\"\\\\])", "$1", RegexOptions.CultureInvariant);
    }

    private static string DecodeText(byte[] bytes, bool allowUnicodeBom)
    {
        ReadOnlySpan<byte> data = bytes;
        if (data.StartsWith(new byte[] { 0xef, 0xbb, 0xbf })) return Utf8.GetString(data[3..]);
        if (allowUnicodeBom && data.Length >= 2)
        {
            if (data[0] == 255 && data[1] == 254) return new UnicodeEncoding(false, false, true).GetString(data[2..]);
            if (data[0] == 254 && data[1] == 255) return new UnicodeEncoding(true, false, true).GetString(data[2..]);
        }
        try { return Utf8.GetString(data); }
        catch (DecoderFallbackException) when (allowUnicodeBom)
        {
            return CodePagesEncodingProvider.Instance.GetEncoding(1252)!.GetString(bytes);
        }
    }

    private static string? Text(Dictionary<string, object> config, string name) =>
        !config.TryGetValue(name, out var value) ? null : value as string ??
        throw new InvalidDataException("Expected authored Classic text field: " + name);

    private static string? FirstText(Dictionary<string, object> config, string first, string second) =>
        Text(config, first) is { Length: > 0 } text ? text : Text(config, second) is { Length: > 0 } fallback ? fallback : null;

    internal static SurveyorNativeKuid OwnerKuid(object? value, SurveyorNativeKuid? container)
    {
        if (value is string bare && BareOwnerKey.IsMatch(bare))
        {
            var declared = Kuid("kuid:" + bare);
            if (container is not { } owner || NormalizeKey(owner) != declared)
                throw new InvalidDataException("Classic bare asset identity requires its exact containing KUID.");
            return declared;
        }
        if (value is not int content) return Kuid(value);
        if (content < 0 || container is not { } key || key.Content != (uint)content)
            throw new InvalidDataException("Classic integer asset identity requires its matching containing KUID.");
        return NormalizeKey(key);
    }

    internal static SurveyorNativeKuid Kuid(object? value)
    {
        if (value is SurveyorNativeKuid native) return native;
        if (value is string text && (text.StartsWith('<') == text.EndsWith('>')) && KuidTag.Match(text) is { Success: true } match &&
            (match.Groups[1].Length != 0) == match.Groups[4].Success &&
            int.TryParse(match.Groups[2].Value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int user) &&
            uint.TryParse(match.Groups[3].Value, NumberStyles.None, CultureInfo.InvariantCulture, out uint content) &&
            uint.TryParse(match.Groups[4].Success ? match.Groups[4].Value : "0", NumberStyles.None,
                CultureInfo.InvariantCulture, out uint version) && user is >= -16777216 and <= 16777215 && version <= 127)
            return NormalizeKey(new(content, (unchecked((uint)user) & 0x1ffffff) | (version << 25)));
        throw new InvalidDataException("Invalid Classic asset KUID: " + value);
    }

    private static SurveyorNativeKuid NormalizeKey(SurveyorNativeKuid key)
    {
        if (key.User < 0 && key.Version == 0) key = new(key.Content, key.PackedUser | 0xfe000000);
        if (key.PackedUser == uint.MaxValue && key.Content == uint.MaxValue)
            throw new InvalidDataException("The Classic null resource is not an asset KUID.");
        return key;
    }

    private static string[] Dependencies(Dictionary<string, object> config, string name)
    {
        if (!config.TryGetValue(name, out var value)) return [];
        if (value is not Dictionary<string, object> rows || rows.Count > 4096)
            throw new InvalidDataException("Invalid Classic dependency container: " + name);
        return rows.Values.Select(Kuid).Distinct().OrderBy(key => key.User).ThenBy(key => key.Content)
            .ThenBy(key => key.Version).Select(key => key.ToString()).ToArray();
    }

#if CLASSIC_GROUND_STANDALONE_PROBE
    private static List<Source> ReadCdp(byte[] bytes, CancellationToken cancellation)
    {
        ReadOnlySpan<byte> data = bytes;
        if (data.Length < 16 || !data[..4].SequenceEqual("ACS$"u8) ||
            BinaryPrimitives.ReadUInt32LittleEndian(data[4..]) != 1 || BinaryPrimitives.ReadUInt32LittleEndian(data[8..]) != 0 ||
            BinaryPrimitives.ReadUInt32LittleEndian(data[12..]) != data.Length - 16)
            throw new InvalidDataException("Unsupported Classic ACS$ archive header or extent.");
        data = data[16..];
        int cursor = 0;
        var assets = Next(data, ref cursor);
        if (assets.Name != "assets" || assets.Kind != 0 || cursor != data.Length)
            throw new InvalidDataException("Classic ground archives require one assets container.");

        var result = new List<Source>();
        int position = 0, total = 0, count = 0;
        while (position < assets.Body.Length)
        {
            cancellation.ThrowIfCancellationRequested();
            var owner = Next(assets.Body, ref position);
            if (owner.Kind != 0 || result.Count >= 256)
                throw new InvalidDataException("Invalid Classic CDP ground asset container or count.");
            var expected = Kuid(owner.Name);
            var files = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
            bool hasFiles = false, compressed = false;
            ReadOnlySpan<byte> entries = default;
            string? dsid = null;
            using var config = new MemoryStream();
            int child = 0;
            while (child < owner.Body.Length)
            {
                var field = Next(owner.Body, ref child);
                switch (field.Name)
                {
                    case "files" when field.Kind == 0 && !hasFiles:
                        entries = field.Body;
                        hasFiles = true;
                        break;
                    case "compression" when field.Kind == 3 && !compressed && field.Body.SequenceEqual("LZSS\0"u8):
                        compressed = true;
                        break;
                    case "dsid" when field.Kind == 3 && dsid is null:
                        dsid = NativeText(field.Body);
                        if (!Regex.IsMatch(dsid, @"^[0-9]{1,10}:-?[0-9]{1,10}$", RegexOptions.CultureInvariant))
                            throw new InvalidDataException("Invalid Classic CDP download station identity.");
                        break;
                    case "files" or "compression" or "dsid":
                        throw new InvalidDataException("Unsupported or repeated Classic CDP metadata: " + field.Name);
                    default:
                        if (config.Length + field.Encoded.Length > MiB - 16)
                            throw new InvalidDataException("Classic CDP config exceeds 1 MiB.");
                        config.Write(field.Encoded);
                        break;
                }
            }
            var original = Envelope(config.ToArray());
            var parsed = BinaryConfig(original);
            RequireEligible(parsed);
            if (Kuid(parsed.GetValueOrDefault("kuid")) != expected)
                throw new InvalidDataException("Classic CDP asset identity differs from its authored KUID.");
            Add("config.chump", original);
            if (!entries.IsEmpty && !compressed)
                throw new InvalidDataException("Classic ground CDPs require a recognized LZSS file bank.");
            ReadFiles(entries, "", 0);
            result.Add(new(files, expected, dsid));

            void Add(string name, byte[] value)
            {
                if (count >= MaximumMembers || value.Length > MaximumPackageBytes - total || !files.TryAdd(name, value))
                    throw new InvalidDataException("Repeated or oversized Classic CDP member: " + name);
                count++;
                total += value.Length;
            }

            void ReadFiles(ReadOnlySpan<byte> body, string prefix, int depth)
            {
                if (depth > 40) throw new InvalidDataException("Classic CDP files nesting exceeds 40.");
                int item = 0;
                while (item < body.Length)
                {
                    cancellation.ThrowIfCancellationRequested();
                    var file = Next(body, ref item);
                    string name = SourcePath(prefix + file.Name);
                    if (file.Kind == 0) ReadFiles(file.Body, name + "/", depth + 1);
                    else if (file.Kind == 4 && file.Body.Length >= 5 && !name.Equals("config.json", StringComparison.OrdinalIgnoreCase))
                    {
                        uint extent = BinaryPrimitives.ReadUInt32LittleEndian(file.Body);
                        if (extent > MaximumMember || extent > MaximumPackageBytes - total || count >= MaximumMembers)
                            throw new InvalidDataException("Classic CDP file exceeds the package limits: " + name);
                        Add(name, DecodeFile(file.Body[4..], (int)extent, name, cancellation));
                    }
                    else throw new InvalidDataException("Invalid Classic CDP file member: " + name);
                }
            }
        }
        return result;
    }

#endif

    internal static byte[] DecodeFile(ReadOnlySpan<byte> payload, int extent, string name, CancellationToken cancellation)
    {
        int mode = (payload[0] >> 4) & 3, level = payload[0] & 15;
        if (level == 0)
        {
            if (payload.Length == extent + 1) return payload[1..].ToArray();
            throw new InvalidDataException("Classic CDP stored member extent differs: " + name);
        }
        if (mode > 2)
            throw new InvalidDataException("Unsupported Classic CDP LZSS payload mode: " + name);
        if (level >= 7)
            return ClassicCdpHuffman98.Decode(payload[1..], mode, extent, name, cancellation);
        var tokens = new LzssTokens(payload[1..]);
        int distanceBits = mode switch { 0 => 8, 1 => 12, _ => 14 };
        int distanceMask = (1 << distanceBits) - 1;
        int position = 0;
        var output = new byte[extent];
        while (position < output.Length)
        {
            if ((position & 0x3fff) == 0) cancellation.ThrowIfCancellationRequested();
            if (!tokens.Flag())
            {
                int literals = mode != 0 && tokens.Flag() ? tokens.Read(1) + 3 : 1;
                if (literals > output.Length - position) throw new InvalidDataException("Classic CDP literals overrun " + name);
                for (int i = 0; i < literals; i++) output[position++] = (byte)tokens.Read(1);
                continue;
            }
            int distance, length;
            if (mode == 0)
            {
                length = (tokens.Flag() ? 1 : 0) | (tokens.Flag() ? 2 : 0) | (tokens.Flag() ? 4 : 0);
                if (length == 7) length = tokens.Read(1);
                distance = tokens.Read(1);
            }
            else
            {
                int code = tokens.Read(2);
                length = code >> distanceBits;
                if (length == (1 << (16 - distanceBits)) - 1) length = tokens.Read(1);
                distance = code & distanceMask;
            }
            distance = Math.Max(1, distance);
            int end = Math.Min(position + length + 3, output.Length);
            // The initial LZSS window is zero-filled. A copy can overlap its own output.
            while (position < end)
            {
                output[position] = distance <= position ? output[position - distance] : (byte)0;
                position++;
            }
        }
        if (!tokens.AtEnd) throw new InvalidDataException("Unexpected trailing Classic CDP token bytes: " + name);
        return output;
    }

    private ref struct LzssTokens(ReadOnlySpan<byte> data)
    {
        private ReadOnlySpan<byte> remaining = data;
        private uint flags;
        private int bits;
        public readonly bool AtEnd => remaining.IsEmpty;

        public bool Flag()
        {
            if (bits == 0)
            {
                flags = BinaryPrimitives.ReadUInt32LittleEndian(Take(4));
                bits = 32;
            }
            bool set = (flags & 1) != 0;
            flags >>= 1;
            bits--;
            return set;
        }

        public int Read(int count) => count == 1 ? Take(1)[0] : BinaryPrimitives.ReadUInt16LittleEndian(Take(2));

        private ReadOnlySpan<byte> Take(int count)
        {
            if (count > remaining.Length) throw new InvalidDataException("Truncated Classic CDP LZSS token stream.");
            var value = remaining[..count];
            remaining = remaining[count..];
            return value;
        }
    }

#if CLASSIC_GROUND_STANDALONE_PROBE
    private readonly ref struct Frame(string name, byte kind, ReadOnlySpan<byte> body, ReadOnlySpan<byte> encoded)
    {
        public readonly string Name = name;
        public readonly byte Kind = kind;
        public readonly ReadOnlySpan<byte> Body = body;
        public readonly ReadOnlySpan<byte> Encoded = encoded;
    }

    private static Frame Next(ReadOnlySpan<byte> input, scoped ref int position)
    {
        if (input.Length - position < 7) throw new InvalidDataException("Truncated Classic ACS$ field.");
        var remainder = input[position..];
        uint size = BinaryPrimitives.ReadUInt32LittleEndian(remainder);
        if (size < 3 || size > remainder.Length - 4) throw new InvalidDataException("Invalid Classic ACS$ field extent.");
        int end = 4 + (int)size, name = remainder[4], type = 5 + name;
        if (name < 2 || type >= end) throw new InvalidDataException("Invalid Classic ACS$ field name extent.");
        position += end;
        return new(NativeText(remainder.Slice(5, name)), remainder[type], remainder[(type + 1)..end], remainder[..end]);
    }

#endif

    internal static byte[] Envelope(ReadOnlySpan<byte> body)
    {
        var bytes = new byte[16 + body.Length];
        "ACS$"u8.CopyTo(bytes);
        bytes[4] = 1;
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(12), body.Length);
        body.CopyTo(bytes.AsSpan(16));
        return bytes;
    }

    private static string NativeText(ReadOnlySpan<byte> bytes)
    {
        if (bytes.IsEmpty || bytes[^1] != 0 || bytes[..^1].Contains((byte)0))
            throw new InvalidDataException("Classic source text must have one trailing NUL.");
        return Utf8.GetString(bytes[..^1]);
    }

    internal static bool IsUnknownArchive(string name) => UnknownArchive.IsMatch(name);

    internal static string SourcePath(string path)
    {
        string normalized = path.Replace('\\', '/');
        if (normalized.Length > 450) throw new InvalidDataException("Classic member path exceeds 450 characters.");
        foreach (string part in normalized.Split('/'))
        {
            string stem = part.Split('.')[0].TrimEnd().ToUpperInvariant();
            if (part.Length is < 1 or > 255 || part.EndsWith('.') || part.EndsWith(' ') || UnknownArchive.IsMatch(part) ||
                part.Any(ch => char.IsControl(ch) || "<>:\"|?*".Contains(ch)) || stem is "CON" or "PRN" or "AUX" or "NUL" ||
                stem.Length == 4 && (stem.StartsWith("LPT", StringComparison.Ordinal) || stem.StartsWith("COM", StringComparison.Ordinal)) &&
                "123456789¹²³".Contains(stem[3]))
                throw new InvalidDataException("Unsupported Classic member name: " + path);
        }
        return normalized;
    }

    internal static byte[] ReadBounded(Stream input, int maximum, CancellationToken cancellation)
    {
        cancellation.ThrowIfCancellationRequested();
        if (input.CanSeek)
        {
            long extent = input.Length - input.Position;
            if (extent < 0 || extent > maximum)
                throw new InvalidDataException("Classic source member exceeds its byte limit.");
            var bytes = new byte[(int)extent];
            int position = 0;
            while (position < bytes.Length)
            {
                cancellation.ThrowIfCancellationRequested();
                int read = input.Read(bytes.AsSpan(position, Math.Min(bytes.Length - position, 64 * 1024)));
                if (read == 0) throw new InvalidDataException("Classic source changed while it was being read.");
                position += read;
            }
            if (input.ReadByte() != -1) throw new InvalidDataException("Classic source changed while it was being read.");
            return bytes;
        }
        using var result = new MemoryStream();
        var buffer = new byte[64 * 1024];
        int count;
        while ((count = input.Read(buffer)) != 0)
        {
            cancellation.ThrowIfCancellationRequested();
            if (count > maximum - result.Length) throw new InvalidDataException("Classic source member exceeds its byte limit.");
            result.Write(buffer, 0, count);
        }
        return result.ToArray();
    }
}
