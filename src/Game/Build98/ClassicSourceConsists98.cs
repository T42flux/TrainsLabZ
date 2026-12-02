using System.Buffers.Binary;
using System.Globalization;
using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using TrainzLab.Engine;
using TrainzLab.Engine.Surveyor.Native;

namespace TrainzLab.Assets;

/// <summary>Converts config-only Classic consist sources into the normal portable admission queue.</summary>
public static class ClassicSourceConsists98
{
    public const int MaximumConfigs = 256;
    private const int MaximumConfigBytes = 1024 * 1024;
    private const int MaximumSourceBytes = 16 * MaximumConfigBytes;
    private static readonly UTF8Encoding StrictUtf8 = new(false, true);
    private static readonly Regex ArchiveIdentity = new(
        @"^kuid(2?):(-?[0-9]+):([0-9]+)(?::([0-9]+))?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private static readonly Regex FolderIdentity = new(
        @"^kuid(2?)[ ]+([-_]?[0-9]+)[ ]+([0-9]+)(?:[ ]+([0-9]+))?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private static readonly Regex LooseFolderIdentity = new(
        @"^kuid(2)?[ ]+([-_]?[0-9]+)[ ]+([0-9]+)(?(1)[ ]+([0-9]+))(?:[ ]+.+)?$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    // Claude, 2 Dec 2026: a licence that forbids payware use is not a payware claim (ClassicRightsText98).
    private static readonly ClassicRightsText98 RestrictedText = new();
    private static readonly Regex LocalizedText = new(
        @"^(username|description)-[a-z]{2,3}$", RegexOptions.CultureInvariant);

    internal sealed record Member(string Path, byte[] Bytes, string Sha256);
    internal sealed record Converted(LocalPreparedConsist98 Consist, string[] Dependencies, Member Original, Member Description)
    {
        internal IReadOnlyList<Member> Companions { get; init; } = [];
    }

    internal const int MaximumThumbnailBytes = 8 * 1024 * 1024;
    internal readonly ref struct Frame(string name, byte kind, ReadOnlySpan<byte> body, ReadOnlySpan<byte> encoded)
    {
        internal readonly string Name = name;
        internal readonly byte Kind = kind;
        internal readonly ReadOnlySpan<byte> Body = body;
        internal readonly ReadOnlySpan<byte> Encoded = encoded;
    }

    public static string PreparationHint => LocalKuidPackage98.PrepareClassicSource98;

    /// <summary>Returns false for a document without the ACS$ signature.</summary>
    public static bool TryQueue(string userData, string source, CancellationToken cancellation = default)
    {
        cancellation.ThrowIfCancellationRequested();
        UserSessionRegistry93.NoLinks(source);
        using var stream = File.OpenRead(source);
        Span<byte> magic = stackalloc byte[4];
        if (stream.ReadAtLeast(magic, magic.Length, throwOnEndOfStream: false) != magic.Length ||
            !magic.SequenceEqual("ACS$"u8)) return false;
        if (stream.Length is < 16 or > MaximumSourceBytes)
            throw new InvalidDataException("Classic source must be a complete ACS$ document within 16 MiB.");
        byte[] bytes = new byte[(int)stream.Length];
        magic.CopyTo(bytes);
        ReadExactly(stream, bytes.AsSpan(magic.Length), cancellation);
        if (stream.ReadByte() != -1) throw new InvalidDataException("Classic source changed while it was being read.");
        Publish(userData, ReadDocument(bytes, cancellation), cancellation);
        return true;
    }

    /// <summary>Receives the complete config-only listing verified by the folder adapter.</summary>
    public static void QueueConfigs(string userData, IEnumerable<(string Name, Func<Stream> Open)> configs,
        CancellationToken cancellation = default)
    {
        var converted = new List<Converted>();
        var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        int total = 0;
        foreach (var (name, open) in configs)
        {
            cancellation.ThrowIfCancellationRequested();
            ValidateConfigPath(name);
            if (converted.Count == MaximumConfigs || !paths.Add(name))
                throw new InvalidDataException("Classic folder has too many configs or repeated member names.");
            using var stream = open();
            byte[] bytes = ReadConfigStream(stream, cancellation);
            if ((total += bytes.Length) > MaximumSourceBytes)
                throw new InvalidDataException("Classic folder config data exceeds 16 MiB.");
            var asset = ConvertConfig(bytes, name, name.EndsWith("/config.txt", StringComparison.OrdinalIgnoreCase) ||
                name.Equals("config.txt", StringComparison.OrdinalIgnoreCase));
            RequireConfigPathIdentity(name, asset.Consist.Key);
            converted.Add(asset);
        }
        Publish(userData, converted, cancellation);
    }

    /// <summary>Receives a single config folder, a hash bucket, or a collection of hash buckets.</summary>
    public static bool TryQueueFolder(string userData, string directory, CancellationToken cancellation = default)
    {
        cancellation.ThrowIfCancellationRequested();
        UserSessionRegistry93.NoLinks(directory);
        if (!Directory.Exists(directory)) return false;
        string name = Path.GetFileName(Path.TrimEndingDirectorySeparator(directory));
        string[] entries = Entries(directory, cancellation);
        var configs = new List<(string Name, Func<Stream> Open)>();
        if (IsBucket(name))
            AddBucket(directory, entries);
        else if (HasConfig(entries) || IsKuidLeaf(name))
            AddLeaf(name, entries);
        else if (entries.Any(path => IsBucket(Path.GetFileName(path))))
        {
            foreach (string path in entries)
            {
                UserSessionRegistry93.NoLinks(path);
                if (!Directory.Exists(path) || !IsBucket(Path.GetFileName(path)))
                    throw new InvalidDataException("The Classic hash-folder collection contains an unsupported sibling.");
                AddBucket(path, Entries(path, cancellation));
            }
        }
        else return false;
        QueueConfigs(userData, configs, cancellation);
        return true;

        void AddBucket(string bucket, string[] members)
        {
            if (members.Length == 0) throw new InvalidDataException("A Classic hash bucket has no consist folders.");
            foreach (string leaf in members)
            {
                cancellation.ThrowIfCancellationRequested();
                UserSessionRegistry93.NoLinks(leaf);
                if (!Directory.Exists(leaf) || !IsKuidLeaf(Path.GetFileName(leaf)))
                    throw new InvalidDataException("A Classic hash bucket must contain only KUID asset folders.");
                AddLeaf(Path.GetFileName(bucket) + "/" + Path.GetFileName(leaf), Entries(leaf, cancellation));
            }
        }

        void AddLeaf(string relative, string[] members)
        {
            if (members.Length != 1 || !IsConfig(Path.GetFileName(members[0])) || !File.Exists(members[0]))
                throw new InvalidDataException("A raw Classic config-only folder needs one config.chump or config.txt.");
            string path = members[0];
            UserSessionRegistry93.NoLinks(path);
            if (configs.Count == MaximumConfigs) throw new InvalidDataException("Classic folder has more than 256 configs.");
            configs.Add((relative + "/" + Path.GetFileName(path), () =>
            {
                UserSessionRegistry93.NoLinks(path);
                return File.OpenRead(path);
            }));
        }
    }

    private static string[] Entries(string path, CancellationToken cancellation)
    {
        var result = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string entry in Directory.EnumerateFileSystemEntries(path))
        {
            cancellation.ThrowIfCancellationRequested();
            if (result.Count == MaximumConfigs || !seen.Add(Path.GetFileName(entry)))
                throw new InvalidDataException("Classic source folder has too many entries or ambiguous names.");
            result.Add(entry);
        }
        return result.ToArray();
    }

    private static bool IsConfig(string name) => name.Equals("config.chump", StringComparison.OrdinalIgnoreCase) ||
        name.Equals("config.txt", StringComparison.OrdinalIgnoreCase);
    private static bool HasConfig(string[] entries) => entries.Any(path => IsConfig(Path.GetFileName(path)));
    internal static bool IsKuidLeaf(string name) => name.StartsWith("kuid ", StringComparison.OrdinalIgnoreCase) ||
        name.StartsWith("kuid2 ", StringComparison.OrdinalIgnoreCase);
    internal static bool IsBucket(string name) => name.Length == 7 && name.StartsWith("hash-", StringComparison.OrdinalIgnoreCase) &&
        Uri.IsHexDigit(name[5]) && Uri.IsHexDigit(name[6]);

    private static void ValidateConfigPath(string name)
    {
        if (!AssetLoader.ImportedContentMemberPath98(name) || !IsConfig(name[(name.LastIndexOf('/') + 1)..]))
            throw new InvalidDataException("Classic source member must name a safe config.chump or config.txt.");
        string[] parts = name.Split('/');
        for (int i = 0; i < parts.Length - 1; i++)
            if (parts[i].StartsWith("hash-", StringComparison.OrdinalIgnoreCase) &&
                (i != parts.Length - 3 || !IsBucket(parts[i]) || !IsKuidLeaf(parts[i + 1])))
                throw new InvalidDataException("Classic hash source must use hash-XX/KUID/config.chump or config.txt.");
    }

    internal static void RequireConfigPathIdentity(string name, SurveyorNativeKuid key)
    {
        string[] parts = name.Split('/');
        bool bucket = parts.Length > 2 && IsBucket(parts[^3]);
        if (parts.Length > 1 && IsKuidLeaf(parts[^2]))
            RequireIdentity((bucket ? FolderIdentity : LooseFolderIdentity).Match(parts[^2]), key);
        if (bucket &&
            !AssetLoader.ImportedContentOriginal98(key).StartsWith(parts[^3] + "/", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("The Classic hash bucket differs from the authored config KUID.");
    }

    internal static void RequireArchiveIdentity(string name, SurveyorNativeKuid key)
    {
        if (name.StartsWith('<') && name.EndsWith('>')) name = name[1..^1];
        RequireIdentity(ArchiveIdentity.Match(name), key);
    }

    internal static SurveyorNativeKuid? FolderOwnerKey(string folder)
    {
        string leaf = folder[(folder.LastIndexOf('/') + 1)..];
        var match = (folder.Contains('/') ? FolderIdentity : LooseFolderIdentity).Match(leaf);
        return match.Success ? DeclaredOwnerKey(match) : null;
    }

    internal static SurveyorNativeKuid ArchiveOwnerKey(string owner)
    {
        if (owner.StartsWith('<') && owner.EndsWith('>')) owner = owner[1..^1];
        return DeclaredOwnerKey(ArchiveIdentity.Match(owner));
    }

    private static SurveyorNativeKuid DeclaredOwnerKey(Match owner)
    {
        if (!owner.Success || (owner.Groups[1].Length != 0) != owner.Groups[4].Success)
            throw new InvalidDataException("Invalid authored KUID container name.");
        string revision = owner.Groups[4].Success ? owner.Groups[4].Value : "0";
        return AssetLoader.ImportedContentKey98(
            owner.Groups[2].Value.Replace('_', '-') + ":" + owner.Groups[3].Value + ":" + revision);
    }

    private static void RequireIdentity(Match owner, SurveyorNativeKuid key)
    {
        var declared = DeclaredOwnerKey(owner);
        if (declared != key && !(declared.User < 0 && declared.Version == 0 && key.Version == 127 &&
            declared.User == key.User && declared.Content == key.Content))
            throw new InvalidDataException("The Classic source owner differs from the binary config KUID.");
    }

    private static List<Converted> ReadDocument(byte[] bytes, CancellationToken cancellation)
    {
        ReadOnlySpan<byte> cursor = ChumpBody(bytes, allowLegacyArchive: true);
        ReadOnlySpan<byte> assets = default;
        while (!cursor.IsEmpty)
        {
            cancellation.ThrowIfCancellationRequested();
            var frame = Next(cursor);
            cursor = cursor[frame.Encoded.Length..];
            if (frame.Name != "assets") continue;
            if (frame.Kind != 0 || frame.Body.IsEmpty)
                throw new InvalidDataException("Invalid or empty Classic CDP assets container.");
            assets = frame.Body;
            break;
        }
        if (assets.IsEmpty) return [ConvertConfig(bytes, "config.chump")];

        var (contents, references) = ReadPackageEnvelope(ChumpBody(bytes, allowLegacyArchive: true), cancellation);
        var converted = new List<Converted>();
        while (!assets.IsEmpty)
        {
            cancellation.ThrowIfCancellationRequested();
            if (converted.Count == MaximumConfigs) throw new InvalidDataException("Classic CDP has more than 256 assets.");
            var owner = Next(assets);
            assets = assets[owner.Encoded.Length..];
            if (owner.Kind != 0) throw new InvalidDataException("Every Classic CDP asset must be a config container.");
            var name = owner.Name;
            if (name.StartsWith('<') && name.EndsWith('>')) name = name[1..^1];
            var match = ArchiveIdentity.Match(name);
            if (!match.Success) throw new InvalidDataException("Invalid Classic CDP asset identity.");
            var asset = ConvertConfig(ExtractConfig(owner.Body, cancellation), owner.Name);
            RequireIdentity(match, asset.Consist.Key);
            converted.Add(asset);
        }

        var keys = converted.Select(asset => asset.Consist.Key).ToHashSet();
        if (contents is not null && !contents.SetEquals(keys))
            throw new InvalidDataException("The Classic CDP contents table differs from the included configs.");
        if (references.Count != 0)
        {
            keys.UnionWith(converted.SelectMany(asset => asset.Dependencies).Select(AssetLoader.ImportedContentKey98));
            if (!references.IsSubsetOf(keys))
                throw new InvalidDataException("The Classic CDP declares package-only dependencies outside the consist configs.");
        }
        return converted;
    }

    internal static (HashSet<SurveyorNativeKuid>? Contents, HashSet<SurveyorNativeKuid> References) ReadPackageEnvelope(
        ReadOnlySpan<byte> data, CancellationToken cancellation, HashSet<SurveyorNativeKuid>? obsolete = null)
    {
        var names = new HashSet<string>(StringComparer.Ordinal);
        HashSet<SurveyorNativeKuid>? contents = null;
        HashSet<SurveyorNativeKuid> references = [];
        while (!data.IsEmpty)
        {
            cancellation.ThrowIfCancellationRequested();
            var field = Next(data);
            data = data[field.Encoded.Length..];
            if (!names.Add(field.Name)) throw new InvalidDataException($"Repeated Classic CDP field {field.Name}.");
            switch (field.Name)
            {
                case "assets": break; // ReadDocument owns the actual asset container.
                case "contents-table": contents = ReadPackageKeyTable(field, MaximumConfigs); break;
                case "kuid-table": references = ReadPackageKeyTable(field, 4096); break;
                case "obsolete-table":
                    if (field.Kind == 0 && field.Body.IsEmpty) break;
                    // Claude, 2 Dec 2026: the Classic CDP intake compares the envelope with its assets' own tables.
                    if (obsolete is null)
                        throw new InvalidDataException("The Classic CDP requests unsupported asset obsolescence.");
                    obsolete.UnionWith(ReadPackageKeyTable(field, 4096));
                    break;
                case "kind":
                    if (field.Kind != 3 || !field.Body.SequenceEqual("archive\0"u8))
                        throw new InvalidDataException("The Classic CDP document kind must be archive.");
                    break;
                case "package-version":
                    if (field.Kind != 1 || field.Body.Length != 4 || BinaryPrimitives.ReadInt32LittleEndian(field.Body) != 1)
                        throw new InvalidDataException("Unsupported Classic CDP package version.");
                    break;
                case "thumbnail":
                    // The original outer preview is document metadata. Asset files are checked separately.
                    if (field.Kind != 4 || field.Body.Length > MaximumConfigBytes)
                        throw new InvalidDataException("Invalid Classic CDP package thumbnail.");
                    break;
                case "username": case "description": case "license": case "author": case "organisation":
                case "contact-email": case "contact-website":
                    if (field.Kind != 3 || field.Body.Length > MaximumConfigBytes)
                        throw new InvalidDataException($"Invalid Classic CDP text metadata {field.Name}.");
                    string text = ReadNativeText(field.Body, allowLegacyMetadata: IsLegacyMetadataField(field.Name));
                    if ((field.Name is "username" or "description" or "license") && RestrictedText.IsMatch(text))
                        throw new InvalidDataException("The Classic CDP is payware or rights-restricted.");
                    break;
                default: throw new InvalidDataException($"Unsupported Classic CDP document field {field.Name}.");
            }
        }
        if (names.Count != 1 && contents is null)
            throw new InvalidDataException("The Classic CDP document metadata is missing its contents table.");
        return (contents, references);
    }

    /// <summary>Claude, 2 Dec 2026: the KUIDs one CDP asset container's own obsolete-table names.</summary>
    internal static void ReadOwnerObsolescence98(ReadOnlySpan<byte> owner, HashSet<SurveyorNativeKuid> into)
    {
        while (!owner.IsEmpty)
        {
            var field = Next(owner);
            owner = owner[field.Encoded.Length..];
            if (field.Name == "obsolete-table" && !(field.Kind == 0 && field.Body.IsEmpty))
                into.UnionWith(ReadPackageKeyTable(field, 4096));
        }
    }

    private static HashSet<SurveyorNativeKuid> ReadPackageKeyTable(Frame field, int limit)
    {
        if (field.Kind != 0 || field.Body.Length > limit * 20)
            throw new InvalidDataException($"Invalid or oversized Classic CDP {field.Name}.");
        var native = ImportedContentInventory98.ConfigContainer(new SurveyorNativeConfigField(field.Name, field.Kind, field.Body.ToArray()));
        var members = native.Fields;
        if (members.Count > limit) throw new InvalidDataException($"Too many rows in Classic CDP {field.Name}.");
        var keys = new HashSet<SurveyorNativeKuid>();
        for (int i = 0; i < members.Count; i++)
        {
            var row = members[i];
            if (row.Name != i.ToString(CultureInfo.InvariantCulture) || row.Kind != 13 || row.Value.Length != 8)
                throw new InvalidDataException($"Invalid indexed KUID in Classic CDP {field.Name}.");
            var key = native.ReadKuid(row.Name);
            if (key.IsNullResource97f11 || !keys.Add(key))
                throw new InvalidDataException($"Null or repeated KUID in Classic CDP {field.Name}.");
        }
        return keys;
    }

    private static byte[] ExtractConfig(ReadOnlySpan<byte> body, CancellationToken cancellation)
    {
        using var config = new MemoryStream();
        config.Write("ACS$"u8);
        config.Write([1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0]);
        var transport = new HashSet<string>(StringComparer.Ordinal);
        while (!body.IsEmpty)
        {
            cancellation.ThrowIfCancellationRequested();
            var field = Next(body);
            body = body[field.Encoded.Length..];
            if (field.Name is "files" or "compression" or "dsid")
            {
                if (!transport.Add(field.Name)) throw new InvalidDataException("Repeated Classic CDP transport metadata.");
                if (field.Name == "files")
                {
                    if (field.Kind != 0 || !field.Body.IsEmpty)
                        throw new InvalidDataException("Classic CDP contains asset payloads. Direct consist import requires config-only assets.");
                }
                else if (field.Name == "compression")
                {
                    if (field.Kind != 3 || !(field.Body.SequenceEqual("LZSS\0"u8) || field.Body.SequenceEqual("LZSS\0\0"u8)))
                        throw new InvalidDataException("Unsupported Classic CDP compression metadata.");
                }
                else if (field.Kind != 3 || field.Body.Length > 24 ||
                    !Regex.IsMatch(ReadNativeText(field.Body), @"^[0-9]{1,10}:-?[0-9]{1,10}$", RegexOptions.CultureInvariant))
                    throw new InvalidDataException("Invalid Classic CDP download-station identity.");
                continue;
            }
            if (config.Length + field.Encoded.Length > MaximumConfigBytes)
                throw new InvalidDataException("The embedded Classic config.chump exceeds 1 MiB.");
            config.Write(field.Encoded);
        }
        byte[] bytes = config.ToArray();
        BinaryPrimitives.WriteInt32LittleEndian(bytes.AsSpan(12), bytes.Length - 16);
        return bytes;
    }

    private static ReadOnlySpan<byte> ChumpBody(byte[] bytes, bool allowLegacyArchive = false)
    {
        var data = bytes.AsSpan();
        if (data.Length < 16 || !data[..4].SequenceEqual("ACS$"u8) ||
            !(BinaryPrimitives.ReadUInt32LittleEndian(data[4..]) == 1 ||
              allowLegacyArchive && BinaryPrimitives.ReadUInt32LittleEndian(data[4..]) == 0) ||
            BinaryPrimitives.ReadUInt32LittleEndian(data[8..]) != 0 ||
            BinaryPrimitives.ReadUInt32LittleEndian(data[12..]) != data.Length - 16)
            throw new InvalidDataException("Invalid or unsupported Classic ACS$ header or extent.");
        return data[16..];
    }

    internal static Frame Next(ReadOnlySpan<byte> remaining)
    {
        if (remaining.Length < 6) throw new InvalidDataException("Truncated Classic ACS$ field.");
        uint length = BinaryPrimitives.ReadUInt32LittleEndian(remaining);
        if (length > remaining.Length - 4 || length < 3)
            throw new InvalidDataException("Invalid Classic ACS$ field extent.");
        int end = 4 + (int)length, size = remaining[4], kind = 5 + size;
        if (size <= 1 || kind >= end || remaining[kind - 1] != 0)
            throw new InvalidDataException("Invalid Classic ACS$ field name.");
        var source = remaining[..end];
        string name = ReadNativeText(source.Slice(5, size));
        return new(name, source[kind], source[(kind + 1)..], source);
    }

    internal static bool IsLegacyMetadataField(string name) =>
        name is "author" or "description" or "license" or "organisation" or "region" or "type";

    internal static string ReadNativeText(ReadOnlySpan<byte> bytes, bool allowLegacyMetadata = false)
    {
        if (bytes.IsEmpty || bytes[^1] != 0 || bytes[..^1].Contains((byte)0))
            throw new InvalidDataException("Classic metadata requires a single NUL-terminated string.");
        try { return StrictUtf8.GetString(bytes[..^1]); }
        catch (DecoderFallbackException error)
        {
            var text = bytes[..^1];
            if (!allowLegacyMetadata || text.StartsWith("\uFEFF"u8))
                throw new InvalidDataException("Invalid UTF-8 in Classic metadata.", error);
            // Old authored descriptions, credits and categories use the printable range
            // shared by Latin-1 and Windows-1252.
            foreach (byte value in text)
                if (value is not (9 or 10 or 13 or >= 0x20 and <= 0x7e or >= 0xa0))
                    throw new InvalidDataException("Invalid single-byte Classic metadata.", error);
            return Encoding.Latin1.GetString(text);
        }
    }

    internal static Converted ConvertConfig(byte[] bytes, string label, bool text = false)
    {
        if (bytes.Length > MaximumConfigBytes || bytes.Length < (text ? 1 : 16))
            throw new InvalidDataException("Classic consist config size is outside its 1 MiB limit.");
        try
        {
            var (consist, dependencies) = text ? DecodeTextSource(bytes) : DecodeBinarySource(bytes);
            if (dependencies.Count > 4096 || dependencies.Contains(consist.Key))
                throw new InvalidDataException("Invalid Classic consist dependency declaration.");
            var key = consist.Key;
            string source = AssetLoader.ImportedContentOriginal98(key) + (text ? "/config.txt" : "/config.chump");
            string target = FormattableString.Invariant($"converted/{key.User}-{key.Content}-{key.Version}/consist.json");
            var description = JsonSerializer.SerializeToUtf8Bytes(new
            {
                schema = "trainzlab-local-consist/1", kuid = key.ToString(), name = consist.Name,
                sourceSha256 = consist.SourceSha256,
                vehicles = consist.Cars.Select(car => new { kuid = car.Key.ToString(), facing = car.Facing })
            });
            if (description.Length > MaximumConfigBytes) throw new InvalidDataException("The prepared consist exceeds 1 MiB.");
            string[] requirements = text
                ? dependencies.OrderBy(item => item.User).ThenBy(item => item.Content).ThenBy(item => item.Version)
                    .Select(item => item.ToString()).ToArray()
                : dependencies.Select(item => item.ToString()).Order(StringComparer.Ordinal).ToArray();
            return new(consist, requirements, new(source, bytes, consist.SourceSha256),
                new(target, description, Hash(description)));
        }
        catch (Exception error) when (error is InvalidDataException or NotSupportedException or ArgumentException or
            InvalidOperationException or OverflowException or EndOfStreamException or IndexOutOfRangeException)
        {
            throw new InvalidDataException($"Classic source {label}: {error.Message}", error);
        }
    }

    private static (LocalPreparedConsist98 Consist, HashSet<SurveyorNativeKuid> Dependencies) DecodeBinarySource(byte[] bytes)
    {
        _ = ChumpBody(bytes);
        var config = new SurveyorNativeConfig(bytes);
        ValidateEligibility(config);
        return AssetLoader.DecodeLocalConsistSource98(bytes, config);
    }

    internal static (LocalPreparedConsist98 Consist, HashSet<SurveyorNativeKuid> Dependencies) DecodeTextSource(byte[] raw)
    {
        if (raw.Length is < 1 or > MaximumConfigBytes)
            throw new InvalidDataException("Classic config.txt size is outside its 1 MiB limit.");
        var config = ClassicSourceGroundTextures98.TextConfig(raw);
        var key = ClassicSourceGroundTextures98.Kuid(config.GetValueOrDefault("kuid"));
        if (config.GetValueOrDefault("kind") is not "consist" ||
            config.GetValueOrDefault("username") is not string name || name.Length is 0 or > 512)
            throw new InvalidDataException("The text consist needs an exact KUID, kind and authored username.");

        var thumbnails = new List<string>();
        foreach (var (field, value) in config)
        {
            if (ClassicRightsText98.IsFlag(field))
            {
                if (!ClassicRightsText98.IsUnrestrictedFlag(field, value))
                    throw new InvalidDataException("The Classic consist is payware or rights-restricted.");
            }
            else if (field is "script" or "class")
                throw new InvalidDataException("The Classic consist declares an unsupported script or class.");
            else if (field == "thumbnails")
            {
                if (value is not Dictionary<string, object> table || table.Count > MaximumConfigs)
                    throw new InvalidDataException("Invalid Classic consist thumbnail table.");
                foreach (var (slot, entry) in table)
                {
                    if (entry is not Dictionary<string, object> row || row.GetValueOrDefault("image") is not string image ||
                        row.Any(pair => pair.Key != "image" &&
                            (pair.Key is not ("width" or "height") || pair.Value is not string number ||
                             !uint.TryParse(number, NumberStyles.None, CultureInfo.InvariantCulture, out _))))
                        throw new InvalidDataException("Invalid authored Classic consist thumbnail: " + slot);
                    string path = image.Replace('\\', '/');
                    if (!AssetLoader.ImportedContentMemberPath98(path) ||
                        Path.GetExtension(path).ToLowerInvariant() is not (".png" or ".jpg" or ".jpeg"))
                        throw new InvalidDataException("Invalid authored Classic consist thumbnail path.");
                    if (!thumbnails.Contains(path, StringComparer.OrdinalIgnoreCase)) thumbnails.Add(path);
                }
            }
            else if (field == "optional-kuid-table")
            {
                if (value is not Dictionary<string, object> { Count: 0 })
                    throw new InvalidDataException("Classic consist optional-kuid-table requires optional resources.");
            }
            else if (field is "kuid" or "consist-list" or "kuid-table")
                continue;
            else if (field == "trainz-build")
            {
                if (value is not string version || !float.TryParse(version, NumberStyles.Float, CultureInfo.InvariantCulture, out float number) ||
                    !float.IsFinite(number))
                    throw new InvalidDataException("Invalid Classic trainz-build value.");
            }
            else if (IsTextMetadata(field))
            {
                if (value is not string metadata || metadata.Contains('\0'))
                    throw new InvalidDataException("Invalid Classic text metadata " + field + ".");
                if ((field is "license" or "username" or "description" || LocalizedText.IsMatch(field)) && RestrictedText.IsMatch(metadata))
                    throw new InvalidDataException("The Classic consist is payware or rights-restricted.");
            }
            else
                throw new InvalidDataException("Unsupported Classic consist field " + field + ".");
        }

        var dependencies = new HashSet<SurveyorNativeKuid>();
        if (config.TryGetValue("kuid-table", out var required))
        {
            if (required is not Dictionary<string, object> references || references.Count > 4096)
                throw new InvalidDataException("The original consist has an invalid KUID table.");
            foreach (var reference in references.Values)
                dependencies.Add(ClassicSourceGroundTextures98.Kuid(reference));
        }

        if (config.GetValueOrDefault("consist-list") is not Dictionary<string, object> authored ||
            authored.Count is 0 or > 4096)
            throw new InvalidDataException("The original consist needs 1–4096 ordered car records.");
        var cars = new LocalPreparedConsistCar98[authored.Count];
        int index = 0;
        foreach (var (ordinal, entry) in authored)
        {
            if (ordinal != FormattableString.Invariant($"car{index}") ||
                entry is not Dictionary<string, object> { Count: 2 } car ||
                car.GetValueOrDefault("car-dir") is not ("0" or "1"))
                throw new InvalidDataException($"Consist car {index} needs its ordered record and an authored direction of 0 or 1.");
            var vehicle = ClassicSourceGroundTextures98.Kuid(car.GetValueOrDefault("car-kuid"));
            cars[index++] = new(vehicle, car.GetValueOrDefault("car-dir") is "1");
            dependencies.Add(vehicle);
        }
        if (dependencies.Count > 4096 || dependencies.Contains(key))
            throw new InvalidDataException("Invalid Classic consist dependency declaration.");
        var consist = new LocalPreparedConsist98(key, name, Hash(raw), Array.AsReadOnly(cars))
        {
            ThumbnailPaths = thumbnails.AsReadOnly(),
            Author = config.GetValueOrDefault("author") as string,
            Description = config.GetValueOrDefault("description") as string ?? "",
        };
        return (consist, dependencies);
    }

    internal static bool IsThumbnailImage(ReadOnlySpan<byte> bytes) =>
        bytes.Length >= 8 && (bytes[..8].SequenceEqual(new byte[] { 0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a }) ||
            bytes[0] == 0xff && bytes[1] == 0xd8 && bytes[2] == 0xff);

    private static bool IsTextMetadata(string name) =>
        name is "kind" or "license" or "username" or "description" or "author" or "asset-filename" or
            "category-class" or "category-era" or "category-region" or "organisation" or "contact-email" or "contact-website" ||
        LocalizedText.IsMatch(name);

    private static void ValidateEligibility(SurveyorNativeConfig config)
    {
        if (config.ReadText("kind") != "consist")
            throw new InvalidDataException("Only config-only Classic consists can be imported directly. Mixed or other asset kinds need Windows preparation.");
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var field in config.Fields)
        {
            if (!names.Add(field.Name)) throw new InvalidDataException($"Repeated Classic config field {field.Name}.");
            string rightsField = field.Name.ToLowerInvariant();
            if (ClassicRightsText98.IsFlag(rightsField))
            {
                object? value = field.Kind switch
                {
                    0 when rightsField == "privileges" => ClassicSourceGroundTextures98.BinaryConfig(
                        ClassicSourceGroundTextures98.Envelope(field.Value)),
                    1 when field.Value.Length == 4 => BinaryPrimitives.ReadInt32LittleEndian(field.Value),
                    3 => ReadNativeText(field.Value),
                    _ => null
                };
                if (!ClassicRightsText98.IsUnrestrictedFlag(rightsField, value))
                    throw new InvalidDataException("The Classic consist is payware or rights-restricted.");
            }
            else if (field.Name is "script" or "class")
                throw new InvalidDataException("The Classic consist declares an unsupported script or class.");
            else if (field.Name is "thumbnails" or "optional-kuid-table")
            {
                if (field.Kind != 0 || field.Value.Length != 0)
                    throw new InvalidDataException($"Classic consist field {field.Name} requires additional payload or optional resources.");
            }
            else if (field.Name is "kuid" or "consist-list" or "kuid-table")
                continue; // The shared native consist owner decodes these mandatory authored data.
            else if (field.Name == "trainz-build")
            {
                bool valid = field.Kind == 2 && field.Value.Length == 4 &&
                    float.IsFinite(BinaryPrimitives.ReadSingleLittleEndian(field.Value));
                if (!valid) throw new InvalidDataException("Invalid Classic trainz-build value.");
            }
            else if (IsTextMetadata(field.Name))
            {
                if (field.Kind != 3) throw new InvalidDataException($"Invalid Classic text metadata {field.Name}.");
                string text = ReadNativeText(field.Value, allowLegacyMetadata: IsLegacyMetadataField(field.Name));
                if ((field.Name is "license" or "username" or "description" || LocalizedText.IsMatch(field.Name)) &&
                    RestrictedText.IsMatch(text))
                    throw new InvalidDataException("The Classic consist is payware or rights-restricted.");
            }
            else
                throw new InvalidDataException($"Unsupported Classic consist field {field.Name}.");
        }
    }

    internal static void Publish(string userData, List<Converted> converted, CancellationToken cancellation)
    {
        if (converted.Count == 0) throw new InvalidDataException("Classic source contains no config-only consists.");
        var rows = converted.OrderBy(asset => asset.Consist.Key.User).ThenBy(asset => asset.Consist.Key.Content)
            .ThenBy(asset => asset.Consist.Key.Version).ToArray();
        if (rows.Select(row => row.Consist.Key).Distinct().Count() != rows.Length)
            throw new InvalidDataException("Classic source repeats an exact consist KUID.");
        var members = rows.SelectMany(row => new[] { row.Original, row.Description }.Concat(row.Companions))
            .OrderBy(member => member.Path, StringComparer.Ordinal).ToArray();
        byte[] manifest = JsonSerializer.SerializeToUtf8Bytes(new
        {
            schema = "trainzlab-prepared-kuid/1",
            assets = rows.Select(row => new
            {
                user = row.Consist.Key.User, content = row.Consist.Key.Content, version = row.Consist.Key.Version,
                name = row.Consist.Name, kind = "consist", folder = Parent(row.Original.Path),
                converted = Parent(row.Description.Path), dependencies = row.Dependencies
            }),
            members = members.ToDictionary(member => member.Path, member => new { size = member.Bytes.Length, sha256 = member.Sha256 },
                StringComparer.Ordinal)
        });
        QueuePreparedMembers(userData, "classic-consists-", manifest, members, cancellation);

        static string Parent(string name) => name[..name.LastIndexOf('/')];
    }

    internal static void QueuePreparedMembers(string userData, string prefix, byte[] manifest,
        IEnumerable<Member> members, CancellationToken cancellation)
    {
        if (manifest.Length > 4 * MaximumConfigBytes)
            throw new InvalidDataException("Classic source package manifest exceeds 4 MiB.");
        cancellation.ThrowIfCancellationRequested();
        string inbox = Path.Combine(userData, "editing", "kuid-inbox");
        UserSessionRegistry93.NoLinks(inbox);
        Directory.CreateDirectory(inbox);
        string target = Path.Combine(inbox, prefix + Hash(manifest) + LocalKuidPackage98.Extension);
        UserSessionRegistry93.NoLinks(target);
        string scratch = Path.Combine(inbox, Guid.NewGuid().ToString("N") + ".copying");
        try
        {
            using (var file = new FileStream(scratch, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None))
            {
                WritePreparedMembers(file, manifest, members, cancellation);
                file.Flush(flushToDisk: true);
            }
            cancellation.ThrowIfCancellationRequested();
            AssetLoader.ValidatePreparedLocalKuidDocument98(scratch, cancellation);
            try { File.Move(scratch, target); }
            catch (IOException) when (File.Exists(target))
            {
                UserSessionRegistry93.NoLinks(target);
                using var existing = File.OpenRead(target);
                using var written = File.OpenRead(scratch);
                if (existing.Length != written.Length || !SHA256.HashData(existing).AsSpan().SequenceEqual(SHA256.HashData(written)))
                    throw new InvalidDataException("The existing queued Classic consist package differs from the validated source.");
            }
        }
        finally { File.Delete(scratch); }
    }

    internal static void WritePreparedMembers(Stream target, byte[] manifest,
        IEnumerable<Member> members, CancellationToken cancellation)
    {
        if (manifest.Length > 4 * MaximumConfigBytes)
            throw new InvalidDataException("Classic source package manifest exceeds 4 MiB.");
        using var archive = new ZipArchive(target, ZipArchiveMode.Create, leaveOpen: true);
        Write("package.json", manifest);
        foreach (var member in members) Write(member.Path, member.Bytes);

        void Write(string name, byte[] bytes)
        {
            cancellation.ThrowIfCancellationRequested();
            var entry = archive.CreateEntry(name, CompressionLevel.Fastest);
            entry.LastWriteTime = new DateTimeOffset(1980, 1, 1, 0, 0, 0, TimeSpan.Zero);
            using var output = entry.Open();
            output.Write(bytes);
        }
    }

    private static byte[] ReadConfigStream(Stream stream, CancellationToken cancellation)
    {
        using var data = new MemoryStream();
        byte[] buffer = new byte[64 * 1024];
        int read;
        while ((read = stream.Read(buffer)) != 0)
        {
            cancellation.ThrowIfCancellationRequested();
            if (data.Length + read > MaximumConfigBytes) throw new InvalidDataException("Classic config exceeds 1 MiB.");
            data.Write(buffer, 0, read);
        }
        return data.ToArray();
    }

    private static void ReadExactly(Stream stream, Span<byte> bytes, CancellationToken cancellation)
    {
        while (!bytes.IsEmpty)
        {
            cancellation.ThrowIfCancellationRequested();
            int read = stream.Read(bytes[..Math.Min(bytes.Length, 64 * 1024)]);
            if (read == 0) throw new InvalidDataException("Truncated Classic source document.");
            bytes = bytes[read..];
        }
    }

    private static string Hash(byte[] bytes) => Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
}
