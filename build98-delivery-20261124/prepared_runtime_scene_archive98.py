"""Supplier edits added with wq.py."""

edit('PreparedRuntimeScenes98.cs', r'''    public static bool TryQueueFolder(string state, Stream receipt, Func<string, Stream?> openMember,
        CancellationToken cancellation)
    {''',
    r'''    public static bool TryQueueFolder(string state, Stream receipt, Func<string, Stream?> openMember,
        CancellationToken cancellation) =>
        TryQueueMembers(state, receipt, openMember, null, cancellation);

    public static bool TryQueueArchive(string state, string filename, CancellationToken cancellation)
    {
        cancellation.ThrowIfCancellationRequested();
        UserSessionRegistry93.NoLinks(filename);
        using var stream = File.OpenRead(filename);
        if (stream.Length > LocalKuidPackage98.MaximumArchiveBytes)
            throw new InvalidDataException("The prepared scene ZIP exceeds the import archive limit.");
        System.IO.Compression.ZipArchive? archive = null;
        System.IO.Compression.ZipArchiveEntry? receipt;
        try
        {
            archive = new System.IO.Compression.ZipArchive(stream, System.IO.Compression.ZipArchiveMode.Read, leaveOpen: true);
            receipt = archive.GetEntry(ReceiptName);
        }
        catch (InvalidDataException)
        {
            archive?.Dispose();
            return false;
        }
        using (archive)
        {
            if (receipt is null) return false;
            if (archive.Entries.Count > 25_001)
                throw new InvalidDataException("The prepared scene ZIP has too many members.");
            var entries = new Dictionary<string, System.IO.Compression.ZipArchiveEntry>(StringComparer.OrdinalIgnoreCase);
            long expandedBytes = 0;
            foreach (var entry in archive.Entries)
            {
                cancellation.ThrowIfCancellationRequested();
                if (!entries.TryAdd(entry.FullName, entry))
                    throw new InvalidDataException("Duplicate prepared scene ZIP member: " + entry.FullName);
                if (entry.Length > MemberLimit - expandedBytes)
                    throw new InvalidDataException("The prepared scene ZIP exceeds the expanded-byte limit.");
                expandedBytes += entry.Length;
            }
            using var manifest = receipt.Open();
            return TryQueueMembers(state, manifest, member => entries.GetValueOrDefault(member)?.Open(), entries.Keys, cancellation);
        }
    }

    private static bool TryQueueMembers(string state, Stream receipt, Func<string, Stream?> openMember,
        IReadOnlyCollection<string>? archiveMembers, CancellationToken cancellation)
    {''')

edit('PreparedRuntimeScenes98.cs', r'''        if (!root.TryGetProperty("schema", out var schema) || schema.GetString() != Schema) return false;
        string inbox = Inbox(state);''',
    r'''        if (!root.TryGetProperty("schema", out var schema) || schema.GetString() != Schema) return false;
        var files = root.GetProperty("files").EnumerateObject().Take(25_001).ToArray();
        if (files.Length > 25_000) throw new InvalidDataException("Too many prepared scene files.");
        if (archiveMembers is not null &&
            !files.Select(file => file.Name).Append(ReceiptName).ToHashSet(StringComparer.Ordinal).SetEquals(archiveMembers))
            throw new InvalidDataException("The prepared scene ZIP differs from its declared member set.");
        string inbox = Inbox(state);''')

edit('PreparedRuntimeScenes98.cs', r'''                    var files = root.GetProperty("files").EnumerateObject().Take(25_001).ToArray();
                    if (files.Length > 25_000) throw new InvalidDataException("Too many prepared scene files.");
                    foreach (var file in files)''',
    r'''                    long written = archiveMembers is null ? 0 : bytes.LongLength;
                    foreach (var file in files)''')

edit('PreparedRuntimeScenes98.cs', r'''                        using (var destination = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                            CopyBounded(source, destination, MemberLimit, cancellation);''',
    r'''                        using (var destination = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                        {
                            CopyBounded(source, destination, archiveMembers is null ? MemberLimit : MemberLimit - written, cancellation);
                            written += destination.Length;
                        }''')
