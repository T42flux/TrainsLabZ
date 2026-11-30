using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace TrainzLab.Backend;

/// <summary>
/// One row of the TrainzLab backend asset database: an archive file entry with
/// the KUID parsed from its asset directory (when the entry lives under one).
/// </summary>
public sealed class AssetDbEntry
{
    public required int UserId { get; init; }
    public required int ContentId { get; init; }
    public required int Version { get; init; }
    public required ushort Flags { get; init; }
    public required byte ArchiveId { get; init; }
    public required string Name { get; init; }

    public bool HasKuid => (Flags & JaDatabase.FlagHasKuid) != 0;
    public bool Compressed => (Flags & JaDatabase.FlagCompressed) != 0;
    public bool Cfil => (Flags & JaDatabase.FlagCfil) != 0;
    public bool MultiChunk => (Flags & JaDatabase.FlagMultiChunk) != 0;
    public bool RawChunk => (Flags & JaDatabase.FlagRawChunk) != 0;

    public string KuidString => !HasKuid
        ? string.Empty
        : Version > 0
            ? $"kuid2 {UserId} {ContentId} {Version}"
            : $"kuid {UserId} {ContentId}";
}

/// <summary>
/// Reader/writer for <c>assets/backend/assetdb.bin</c>, the compact backend
/// index of every entry in the eight shipped Trainz mobile archives. The
/// binary is little-endian; a human-readable copy is written alongside as
/// <c>assetdb.json</c> by the <c>--scandb</c> CLI.
///
/// Layout (TLDB v1):
/// <code>
///   +0x00  char[4]  "TLDB"
///   +0x04  u16      version = 1
///   +0x06  u8       archiveCount
///   +0x07  u8       reserved
///   +0x08  u32      entryCount
///   +0x0C  u32      stringCount
///   +0x10  u32      stringsOffset
///   +0x14  u16[archiveCount] archive name indexes into the string pool
///   ...    entryCount x 20-byte records:
///            i32 user, i32 content, u16 version, u16 flags,
///            u8 archiveId, u8[3] pad, u32 nameIndex
///   ...    NUL-terminated UTF-8 string pool
/// </code>
/// Flags: bit0 has KUID, bit1 compressed entry, bit2 CFIL wrapper present,
/// bit3 multi-chunk CFIL, bit4 first chunk stored raw.
/// </summary>
public sealed class JaDatabase
{
    public const uint Magic = 0x42444C54; // "TLDB" little-endian
    public const ushort CurrentVersion = 1;

    public const ushort FlagHasKuid = 1 << 0;
    public const ushort FlagCompressed = 1 << 1;
    public const ushort FlagCfil = 1 << 2;
    public const ushort FlagMultiChunk = 1 << 3;
    public const ushort FlagRawChunk = 1 << 4;

    public IReadOnlyList<string> ArchiveNames { get; }
    public IReadOnlyList<AssetDbEntry> Entries { get; }

    private JaDatabase(IReadOnlyList<string> archiveNames, IReadOnlyList<AssetDbEntry> entries)
    {
        ArchiveNames = archiveNames;
        Entries = entries;
    }

    public int Count => Entries.Count;

    public int KuidEntryCount
    {
        get
        {
            int n = 0;
            foreach (AssetDbEntry entry in Entries)
                if (entry.HasKuid)
                    n++;
            return n;
        }
    }

    public int DistinctKuidCount
    {
        get
        {
            var set = new HashSet<(int, int, int)>();
            foreach (AssetDbEntry entry in Entries)
                if (entry.HasKuid)
                    set.Add((entry.UserId, entry.ContentId, entry.Version));
            return set.Count;
        }
    }

    // ------------------------------------------------------------------ load

    public static JaDatabase Load(string path)
    {
        using var stream = new FileStream(path, FileMode.Open, FileAccess.Read,
            FileShare.Read, bufferSize: 1 << 16);
        using var reader = new BinaryReader(stream, Encoding.UTF8, leaveOpen: true);

        if (reader.ReadUInt32() != Magic)
            throw new JaException($"{path}: not a TrainzLab asset database (bad magic)");
        ushort version = reader.ReadUInt16();
        if (version != CurrentVersion)
            throw new JaException($"{path}: unsupported asset DB version {version}");
        int archiveCount = reader.ReadByte();
        reader.ReadByte();
        int entryCount = checked((int)reader.ReadUInt32());
        int stringCount = checked((int)reader.ReadUInt32());
        int stringsOffset = checked((int)reader.ReadUInt32());

        var archiveNameIndexes = new ushort[archiveCount];
        for (int i = 0; i < archiveCount; i++)
            archiveNameIndexes[i] = reader.ReadUInt16();

        stream.Seek(stringsOffset, SeekOrigin.Begin);
        var strings = new string[stringCount];
        for (int i = 0; i < stringCount; i++)
        {
            var bytes = new List<byte>(32);
            int b;
            while ((b = stream.ReadByte()) > 0)
                bytes.Add((byte)b);
            strings[i] = Encoding.UTF8.GetString(bytes.ToArray());
        }

        stream.Seek(0x14 + 2L * archiveCount, SeekOrigin.Begin);
        var entries = new List<AssetDbEntry>(entryCount);
        for (int i = 0; i < entryCount; i++)
        {
            int user = reader.ReadInt32();
            int content = reader.ReadInt32();
            ushort entryVersion = reader.ReadUInt16();
            ushort flags = reader.ReadUInt16();
            byte archiveId = reader.ReadByte();
            reader.ReadBytes(3);
            uint nameIndex = reader.ReadUInt32();
            entries.Add(new AssetDbEntry
            {
                UserId = user,
                ContentId = content,
                Version = entryVersion,
                Flags = flags,
                ArchiveId = archiveId,
                Name = strings[nameIndex],
            });
        }

        var archiveNames = new string[archiveCount];
        for (int i = 0; i < archiveCount; i++)
            archiveNames[i] = strings[archiveNameIndexes[i]];

        return new JaDatabase(archiveNames, entries);
    }

    // ----------------------------------------------------------------- write

    public static void Write(
        string path, IReadOnlyList<AssetDbEntry> entries, IReadOnlyList<string> archiveNames)
    {
        var pool = new List<string>();
        var poolIndex = new Dictionary<string, int>(StringComparer.Ordinal);

        int Intern(string value)
        {
            if (!poolIndex.TryGetValue(value, out int index))
            {
                index = pool.Count;
                pool.Add(value);
                poolIndex[value] = index;
            }
            return index;
        }

        var nameIndexes = new int[entries.Count];
        for (int i = 0; i < entries.Count; i++)
            nameIndexes[i] = Intern(entries[i].Name);
        var archiveIndexes = new int[archiveNames.Count];
        for (int i = 0; i < archiveNames.Count; i++)
            archiveIndexes[i] = Intern(archiveNames[i]);

        int headerSize = 0x14 + 2 * archiveNames.Count;
        long stringsOffset = headerSize + (long)entries.Count * 20;

        using var stream = new FileStream(path, FileMode.Create, FileAccess.Write,
            FileShare.None, bufferSize: 1 << 16);
        using var writer = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true);

        writer.Write(Magic);
        writer.Write(CurrentVersion);
        writer.Write((byte)archiveNames.Count);
        writer.Write((byte)0);
        writer.Write((uint)entries.Count);
        writer.Write((uint)pool.Count);
        writer.Write((uint)stringsOffset);
        foreach (int index in archiveIndexes)
            writer.Write((ushort)index);

        for (int i = 0; i < entries.Count; i++)
        {
            AssetDbEntry entry = entries[i];
            writer.Write(entry.UserId);
            writer.Write(entry.ContentId);
            writer.Write((ushort)entry.Version);
            writer.Write(entry.Flags);
            writer.Write(entry.ArchiveId);
            writer.Write((byte)0);
            writer.Write((byte)0);
            writer.Write((byte)0);
            writer.Write((uint)nameIndexes[i]);
        }

        foreach (string value in pool)
        {
            writer.Write(Encoding.UTF8.GetBytes(value));
            writer.Write((byte)0);
        }
    }

    // --------------------------------------------------------------- queries

    /// <summary>Entries whose KUID matches; pass a negative version for "any".</summary>
    public List<AssetDbEntry> FindByKuid(int userId, int contentId, int version = -1)
    {
        var hits = new List<AssetDbEntry>();
        foreach (AssetDbEntry entry in Entries)
        {
            if (!entry.HasKuid || entry.UserId != userId || entry.ContentId != contentId)
                continue;
            if (version >= 0 && entry.Version != version)
                continue;
            hits.Add(entry);
        }
        return hits;
    }

    /// <summary>Case-insensitive substring search over entry paths.</summary>
    public List<AssetDbEntry> FindByName(string substring)
    {
        var hits = new List<AssetDbEntry>();
        if (string.IsNullOrEmpty(substring))
            return hits;
        foreach (AssetDbEntry entry in Entries)
            if (entry.Name.Contains(substring, StringComparison.OrdinalIgnoreCase))
                hits.Add(entry);
        return hits;
    }

    // ----------------------------------------------------------- kuid parsing

    private static readonly Regex KuidDirRegex = new(
        @"^(kuid2?)[ _](-?_?[0-9]+)[ _]([0-9]+)(?:[ _]([0-9]+))?$",
        RegexOptions.IgnoreCase | RegexOptions.Compiled | RegexOptions.CultureInvariant);

    /// <summary>
    /// Parse a KUID from an archive entry path. Asset directories are named
    /// <c>kuid U C</c> / <c>kuid2 U C V</c> (underscore or space separated) and
    /// live under a <c>hash-XX</c> or <c>asset-libraries</c> bucket; a leading
    /// underscore or minus on the user id means negative.
    /// </summary>
    public static (int User, int Content, int Version)? ParseKuidFromPath(string path)
    {
        foreach (string segment in path.Split('/', '\\'))
        {
            Match match = KuidDirRegex.Match(segment);
            if (!match.Success)
                continue;
            string userText = match.Groups[2].Value.Replace('_', '-');
            int user = int.Parse(userText, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture);
            int content = int.Parse(match.Groups[3].Value, CultureInfo.InvariantCulture);
            int version = match.Groups[4].Success
                ? int.Parse(match.Groups[4].Value, CultureInfo.InvariantCulture)
                : 0;
            return (user, content, version);
        }
        return null;
    }
}
