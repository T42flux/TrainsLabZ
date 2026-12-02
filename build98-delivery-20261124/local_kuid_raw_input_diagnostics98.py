"""Identify raw Classic input at the portable import boundary and report its preparation step."""

edit('LocalKuidPackages98.cs', r'''    public const long MaximumArchiveBytes = 256L * 1024 * 1024;''', r'''    public const long MaximumArchiveBytes = 256L * 1024 * 1024;
    internal const string PrepareClassicSource98 =
        "Prepare Classic source on Windows with import_local_kuid98.py --package, then import the .tlkuid.";''')

edit('LocalKuidPackages98.cs', r'''        if (input.Length > LocalKuidPackage98.MaximumArchiveBytes) throw new InvalidDataException("Archive exceeds 256 MiB.");
        using var archive = new ZipArchive(input, ZipArchiveMode.Read);
        if (archive.Entries.Count > 8193) throw new InvalidDataException("Archive has too many members.");
        var entries = new Dictionary<string, ZipArchiveEntry>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in archive.Entries)
            if (!PortableMemberPath98(entry.FullName) || !entries.TryAdd(entry.FullName, entry))
                throw new InvalidDataException("Invalid or duplicate archive member name.");
        if (!entries.Remove("package.json", out var manifest) || manifest.FullName != "package.json" ||
            manifest.Length > 4 * KuidMiB98)
            throw new InvalidDataException("Missing or oversized package.json.");

        using var manifestStream = manifest.Open();
        using var manifestBytes = new MemoryStream();
        ReadPortableMember98(manifestStream, manifestBytes, manifest.Length);
        using var document = JsonDocument.Parse(manifestBytes.ToArray());
        var root = document.RootElement;
        if (root.GetProperty("schema").GetString() != "trainzlab-prepared-kuid/1")
            throw new InvalidDataException("Unsupported prepared package format.");
        var rows = ReadPortableKuids98(root.GetProperty("assets"));
        var members = ReadPortableMembers98(root.GetProperty("members"), entries, rows);
        var index = ReadPortableIndex98(localIndex);''', r'''        using var archive = OpenPortableKuidArchive98(input);
        var (rows, members) = ReadPortableKuidArchive98(archive);
        var index = ReadPortableIndex98(localIndex);''')

edit('LocalKuidPackages98.cs', r'''    private static PortableKuid98[] ReadPortableKuids98(JsonElement rows)''', r'''    // The picker calls this on its private copy after checking route and profile ZIPs.
    // Admission at startup still verifies the original member bytes and local dependencies.
    public static void ValidatePreparedLocalKuidDocument98(string package, CancellationToken cancellation)
    {
        cancellation.ThrowIfCancellationRequested();
        UserSessionRegistry93.NoLinks(package);
        using var input = File.OpenRead(package);
        using var archive = OpenPortableKuidArchive98(input);
        try
        {
            _ = ReadPortableKuidArchive98(archive, cancellation);
        }
        catch (Exception error) when (error is JsonException or InvalidOperationException or KeyNotFoundException or FormatException)
        {
            throw new InvalidDataException("Invalid prepared asset package manifest.", error);
        }
        cancellation.ThrowIfCancellationRequested();
    }

    private static ZipArchive OpenPortableKuidArchive98(FileStream input)
    {
        if (input.Length > LocalKuidPackage98.MaximumArchiveBytes)
            throw new InvalidDataException("Archive exceeds 256 MiB.");
        try { return new ZipArchive(input, ZipArchiveMode.Read, leaveOpen: true); }
        catch (InvalidDataException error)
        {
            throw new InvalidDataException("The document is not a prepared asset ZIP. " +
                LocalKuidPackage98.PrepareClassicSource98, error);
        }
    }

    private static (PortableKuid98[] Rows, Dictionary<string, PortableMember98> Members) ReadPortableKuidArchive98(
        ZipArchive archive, CancellationToken cancellation = default)
    {
        if (archive.Entries.Count > 8193) throw new InvalidDataException("Archive has too many members.");
        var entries = new Dictionary<string, ZipArchiveEntry>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in archive.Entries)
            if (!PortableMemberPath98(entry.FullName) || !entries.TryAdd(entry.FullName, entry))
                throw new InvalidDataException("Invalid or duplicate archive member name.");
        if (!entries.Remove("package.json", out var manifest) || manifest.FullName != "package.json")
            throw new InvalidDataException("The asset archive is missing package.json. " + LocalKuidPackage98.PrepareClassicSource98);
        if (manifest.Length > 4 * KuidMiB98)
            throw new InvalidDataException("Package manifest exceeds 4 MiB.");

        using var manifestStream = manifest.Open();
        using var manifestBytes = new MemoryStream();
        ReadPortableMember98(manifestStream, manifestBytes, manifest.Length, cancellation);
        using var document = JsonDocument.Parse(manifestBytes.ToArray());
        var root = document.RootElement;
        if (root.GetProperty("schema").GetString() != "trainzlab-prepared-kuid/1")
            throw new InvalidDataException("Unsupported prepared package format.");
        var rows = ReadPortableKuids98(root.GetProperty("assets"));
        return (rows, ReadPortableMembers98(root.GetProperty("members"), entries, rows));
    }

    private static PortableKuid98[] ReadPortableKuids98(JsonElement rows)''')

edit('PreparedKuidFolderIntake98.cs', r'''            throw new InvalidDataException("Choose a prepared folder containing package.json. Prepare a raw Trainz folder on Windows first."))''', r'''            throw new InvalidDataException("Choose a prepared folder containing package.json. " + LocalKuidPackage98.PrepareClassicSource98))''')

edit('PartitionedNativeProfileImports98.Archive.cs', r'''                else if (Directory.Exists(source) && File.Exists(Path.Combine(source, PreparedLegacyMapImports98.ReceiptName)))
                    QueueWindowsFolder(state, source, PreparedLegacyMapImports98.ReceiptName);''', r'''                else if (Directory.Exists(source) && File.Exists(Path.Combine(source, PreparedLegacyMapImports98.ReceiptName)))
                    QueueWindowsFolder(state, source, PreparedLegacyMapImports98.ReceiptName);
                else if (IsClassicSourceDrop98(source))
                    DebugLog.Add(DebugSeverity.Warning, "local-asset-import",
                        Path.GetFileName(source) + ": " + LocalKuidPackage98.PrepareClassicSource98);''')

edit('PartitionedNativeProfileImports98.Archive.cs', r'''    private static void QueueWindowsFolder(string state, string source, string receiptName)''', r'''    private static bool IsClassicSourceDrop98(string source)
    {
        if (File.Exists(source))
            return Path.GetExtension(source).Equals(".cdp", StringComparison.OrdinalIgnoreCase) ||
                Path.GetExtension(source).Equals(".cdp2", StringComparison.OrdinalIgnoreCase);
        if (!Directory.Exists(source) || (File.GetAttributes(source) & FileAttributes.ReparsePoint) != 0) return false;
        if (HashBucket(Path.GetFileName(source)) || File.Exists(Path.Combine(source, "config.txt")) ||
            File.Exists(Path.Combine(source, "config.chump"))) return true;
        return Directory.EnumerateDirectories(source, "hash-*").Any(directory => HashBucket(Path.GetFileName(directory)));

        static bool HashBucket(string name) => name.Length == 7 && name.StartsWith("hash-", StringComparison.OrdinalIgnoreCase) &&
            Uri.IsHexDigit(name[5]) && Uri.IsHexDigit(name[6]);
    }

    private static void QueueWindowsFolder(string state, string source, string receiptName)''')

edit('TrainzLabWindow.Browser93.cs', r'''            _importedStatus98 = "Copy a .tlkuid package or prepared map or profile here. For a prepared runtime scene, place its folder in prepared-scenes. Restart TrainzLab to apply changes.";''', r'''            _importedStatus98 = "Copy prepared content here, then restart TrainzLab. Raw CDP or hash folders need preparation.";
            DebugLog.Add(DebugSeverity.Info, "local-asset-import",
                "Use the inbox for .tlkuid packages and prepared maps or profiles. Put prepared runtime scene folders in prepared-scenes. " +
                global::TrainzLab.Assets.LocalKuidPackage98.PrepareClassicSource98);''')
