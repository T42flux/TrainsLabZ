using System.Text;

namespace TrainzLab.Backend;

/// <summary>One FIL entry of a JA archive.</summary>
public sealed class JaEntry
{
    public int Index { get; init; }
    public required string Name { get; init; }
    public uint HeaderOffset { get; init; }
    public uint DataOffset { get; init; }
    public uint UncompressedSize { get; init; }
    public uint StoredSize { get; init; }
    public uint Checksum { get; init; }
    public uint Flags { get; init; }

    public bool Compressed => (Flags & JaFormat.EntryFlagCompressed) != 0;

    /// <summary>Single-line listing used by the CLI tools and the DB sidecar.</summary>
    public string Mode(byte[]? stored = null)
    {
        if (!Compressed || stored is null || stored.Length < JaFormat.CfilHeaderSize ||
            stored[0] != (byte)'C' || stored[1] != (byte)'F' ||
            stored[2] != (byte)'I' || stored[3] != (byte)'L')
            return "raw";
        ushort seg1 = JaFormat.ReadU16(stored, 12);
        return seg1 == stored.Length - JaFormat.CfilHeaderSize ? "CFIL" : "CFIL*";
    }
}

/// <summary>One IDX record of a JA archive (lower-cased name, trailing table).</summary>
public sealed class JaIdxEntry
{
    public int Index { get; init; }
    public required string Name { get; init; }
    public uint DataOffset { get; init; }
    public uint StoredSize { get; init; }
    public uint UncompressedSize { get; init; }
    public uint Checksum { get; init; }
    public uint Flags { get; init; }
}

/// <summary>
/// Read-only access to a Trainz "JA" (Auran JET) archive. Parses the ARCHINFO
/// header, walks the contiguous FIL records and parses the trailing IDX table;
/// extraction goes through <see cref="JaFormat.DecompressCfil"/> and the CRC
/// helper. Mirrors <c>ja-lab/scripts/ja_format.py</c>.
/// </summary>
public sealed class JaArchive : IDisposable
{
    private readonly FileStream _stream;

    public string Path { get; }
    public long Size { get; }
    public string Tag { get; }
    public uint Version { get; }
    public uint Field1c { get; }
    public uint Field20 { get; }
    public uint Count { get; }
    public uint IdxOffset { get; }
    public IReadOnlyList<JaEntry> Entries { get; }
    public IReadOnlyList<JaIdxEntry> IdxEntries { get; }

    public JaArchive(string path)
    {
        Path = path;
        _stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read,
            bufferSize: 1 << 16);
        Size = _stream.Length;

        if (Size < JaFormat.ArchiveHeaderSize)
            throw new JaException($"{path}: too small to be a JA archive");

        var header = new byte[JaFormat.ArchiveHeaderSize];
        ReadAt(header, 0, header.Length);
        if (Encoding.ASCII.GetString(header, 0, 9) != JaFormat.ArchiveMagic)
            throw new JaException("not a JA archive (missing ARCHINFO magic)");

        Tag = Encoding.Latin1.GetString(header, 12, 4);
        Version = JaFormat.ReadU32(header, 0x10);
        Count = JaFormat.ReadU32(header, 0x14);
        IdxOffset = JaFormat.ReadU32(header, 0x18);
        Field1c = JaFormat.ReadU32(header, 0x1C);
        Field20 = JaFormat.ReadU32(header, 0x20);

        if ((long)Count * JaFormat.IdxRecordSize + 8 > Size)
            throw new JaException("implausible entry count");
        if (IdxOffset > Size)
            throw new JaException("IDX offset past end of file");

        Entries = WalkFil();
        IdxEntries = ParseIdx();
    }

    private void ReadAt(byte[] buffer, long offset, int count)
    {
        _stream.Seek(offset, SeekOrigin.Begin);
        _stream.ReadExactly(buffer, 0, count);
    }

    private IReadOnlyList<JaEntry> WalkFil()
    {
        var records = new List<JaEntry>((int)Count);
        var buffer = new byte[JaFormat.FilRecordOverhead];
        long pos = JaFormat.ArchiveHeaderSize;

        for (int i = 0; i < Count; i++)
        {
            if (pos + JaFormat.FilRecordOverhead > Size)
                throw new JaException($"FIL record {i} runs past end of file");
            ReadAt(buffer, pos, buffer.Length);
            if (buffer[0] != (byte)'F' || buffer[1] != (byte)'I' ||
                buffer[2] != (byte)'L' || buffer[3] != (byte)' ')
                throw new JaException(
                    $"FIL record {i} not found at {pos:#x} " +
                    $"(got {Encoding.Latin1.GetString(buffer, 0, 4)})");

            uint psize = JaFormat.ReadU32(buffer, 4);
            int headerStart = 8;
            string name = DecodeName(buffer, headerStart, JaFormat.FilHeaderSize);
            uint unc = JaFormat.ReadU32(buffer, headerStart + 260);
            uint stored = JaFormat.ReadU32(buffer, headerStart + 264);
            uint checksum = JaFormat.ReadU32(buffer, headerStart + 268);
            uint flags = JaFormat.ReadU32(buffer, headerStart + 284);

            records.Add(new JaEntry
            {
                Index = i,
                Name = name,
                HeaderOffset = (uint)pos,
                DataOffset = (uint)(pos + JaFormat.FilRecordOverhead),
                UncompressedSize = unc,
                StoredSize = stored,
                Checksum = checksum,
                Flags = flags,
            });

            pos += 8L + psize;
        }

        if ((uint)pos != IdxOffset)
            throw new JaException(
                $"FIL walk ended at {pos:#x}, expected IDX offset {IdxOffset:#x}");
        return records;
    }

    private IReadOnlyList<JaIdxEntry> ParseIdx()
    {
        var head = new byte[8];
        ReadAt(head, IdxOffset, 8);
        if (Encoding.ASCII.GetString(head, 0, 4) != JaFormat.IdxMagic)
            throw new JaException("IDX table not found at offset from ARCHINFO");
        uint area = JaFormat.ReadU32(head, 4);
        if (area != Count * JaFormat.IdxRecordSize)
            throw new JaException($"IDX area size mismatch: {area} != 296*{Count}");

        var records = new List<JaIdxEntry>((int)Count);
        var buffer = new byte[JaFormat.IdxRecordSize];
        long pos = IdxOffset + 8;
        for (int i = 0; i < Count; i++)
        {
            ReadAt(buffer, pos, buffer.Length);
            records.Add(new JaIdxEntry
            {
                Index = i,
                Name = DecodeName(buffer, 8, JaFormat.IdxRecordSize - 8),
                DataOffset = JaFormat.ReadU32(buffer, 0),
                StoredSize = JaFormat.ReadU32(buffer, 4),
                UncompressedSize = JaFormat.ReadU32(buffer, 0x10C),
                Checksum = JaFormat.ReadU32(buffer, 0x114),
                Flags = JaFormat.ReadU32(buffer, 0x124),
            });
            pos += JaFormat.IdxRecordSize;
        }
        return records;
    }

    private static string DecodeName(byte[] buffer, int offset, int maxLength)
    {
        int end = buffer.AsSpan(offset, maxLength).IndexOf((byte)0);
        int length = end < 0 ? maxLength : end;
        return Encoding.Latin1.GetString(buffer, offset, length);
    }

    public byte[] ReadStored(JaEntry entry)
    {
        var data = new byte[entry.StoredSize];
        ReadAt(data, entry.DataOffset, data.Length);
        return data;
    }

    /// <summary>
    /// Decode one entry: stored raw when flags bit 0x80 is clear, otherwise
    /// through the CFIL decoder. Returns the decoded bytes (a partial prefix
    /// when <paramref name="allowPartial"/> and the stream is truncated).
    /// </summary>
    public (byte[] Data, bool Complete, string Detail) Extract(
        JaEntry entry, bool allowPartial = false)
    {
        byte[] blob = ReadStored(entry);
        if (!entry.Compressed)
            return (blob, true, "raw");
        JaFormat.CfilResult info = JaFormat.DecompressCfil(blob, allowPartial);
        return (info.Data, info.Complete, info.Detail);
    }

    /// <summary>
    /// CRC-32/BZIP2 check. <c>null</c> when the entry has no usable checksum
    /// scope (compressed payloads and pass-through entries are checked; raw
    /// mode entries are checked when the decoded size matches the header).
    /// </summary>
    public bool? Check(JaEntry entry, byte[] data)
    {
        if (entry.Compressed || entry.StoredSize == entry.UncompressedSize)
            return data.Length == entry.UncompressedSize
                ? JaFormat.Crc32Bzip2(data) == entry.Checksum
                : null;
        return null;
    }

    /// <summary>Find an entry by path (case-insensitive, / or \ accepted).</summary>
    public JaEntry? Find(string name)
    {
        string wanted = Normalize(name);
        foreach (JaEntry entry in Entries)
            if (Normalize(entry.Name) == wanted)
                return entry;
        return null;
    }

    private static string Normalize(string name) =>
        name.Replace('\\', '/').ToLowerInvariant();

    /// <summary>
    /// Cross-check the FIL name table against the trailing IDX table: same
    /// order, same case-insensitive names, same offsets/sizes/checksum/flags.
    /// Returns a list of human-readable mismatches (empty when consistent).
    /// </summary>
    public List<string> CrossCheckIdx()
    {
        var problems = new List<string>();
        for (int i = 0; i < Entries.Count; i++)
        {
            JaEntry fil = Entries[i];
            JaIdxEntry idx = IdxEntries[i];
            if (Normalize(fil.Name) != Normalize(idx.Name))
                problems.Add($"idx {i}: name '{fil.Name}' != '{idx.Name}'");
            if (fil.DataOffset != idx.DataOffset)
                problems.Add($"idx {i}: data offset {fil.DataOffset:#x} != {idx.DataOffset:#x}");
            if (fil.StoredSize != idx.StoredSize || fil.UncompressedSize != idx.UncompressedSize)
                problems.Add($"idx {i}: size mismatch on '{fil.Name}'");
            if (fil.Checksum != idx.Checksum)
                problems.Add($"idx {i}: checksum mismatch on '{fil.Name}'");
            if (fil.Flags != idx.Flags)
                problems.Add($"idx {i}: flags mismatch on '{fil.Name}'");
        }
        return problems;
    }

    public void Dispose() => _stream.Dispose();
}
