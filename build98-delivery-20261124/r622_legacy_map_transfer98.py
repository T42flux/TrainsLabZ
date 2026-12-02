"""Share exact prepared legacy map intake between Windows and Android."""

add("PreparedLegacyMapImports98.cs")

edit("PreparedLegacyMapInventory98.cs", '''using System.Security.Cryptography;
using System.Text.Json;''', '''using System.Text.Json;''')
edit("PreparedLegacyMapInventory98.cs", '''    private static readonly string[] RequiredSource = ["mapfile.gnd", "mapfile.trk", "mapfile.obs"];
    private static readonly string[] RequiredPrepared = ["authored_route.json", "authored_route.trk",
        "authored_terrain.json", "authored_terrain.bin", "classic_ground.json", "terrain.bin",
        "source_ground_paint.bin", "source_ground_water.bin"];

''', "")
edit("PreparedLegacyMapInventory98.cs", '''        using var document = JsonDocument.Parse(PreparedLocalVehicleStore98.Read(receipt, 2 * 1024 * 1024));
        var row = document.RootElement;
        if (row.GetProperty("schema").GetString() != "trainzlab-native-loose-map-preparation/1" ||
            row.GetProperty("status").GetString() != "prepared" ||
            row.GetProperty("digest").GetString() != Path.GetFileName(directory))
            throw new InvalidDataException("The preparation receipt has a different source identity.");
        string identity = row.GetProperty("mapKuid").GetString() ?? "";
        var key = AssetLoader.ImportedContentKey98(identity);
        string name = row.GetProperty("displayName").GetString() ?? "";
        if (key.ToString() != identity || key.IsNullResource97f11 || name.Length is 0 or > 1024)
            throw new InvalidDataException("The preparation receipt lacks its canonical map identity and name.");

        var members = row.GetProperty("members");
        if (!members.TryGetProperty("config.chump", out _) && !members.TryGetProperty("config.txt", out _))
            throw new InvalidDataException("The route preparation is missing its source configuration.");
        long bytes = CheckFiles(members, Path.Combine(directory, "source"), RequiredSource);
        _ = CheckFiles(row.GetProperty("prepared"), Path.Combine(directory, "prepared"), RequiredPrepared);
        var references = new Dictionary<SurveyorNativeKuid, SurveyorNativeKuid>();
        foreach (var dependency in row.GetProperty("resources").EnumerateArray())
        {
            var target = AssetLoader.ImportedContentKey98(dependency.GetProperty("kuid").GetString());
            if (target != key && !target.IsNullResource97f11) references.TryAdd(target, target);
        }
        return new(key, name, bytes, File.GetLastWriteTimeUtc(receipt), references);
    }

    private static long CheckFiles(JsonElement pins, string root, string[] required)
    {
        UserSessionRegistry93.NoLinks(root);
        if (required.Any(name => !pins.TryGetProperty(name, out _)))
            throw new InvalidDataException("The route preparation is missing a required bank.");
        long bytes = 0;
        foreach (var entry in pins.EnumerateObject())
        {
            string name = entry.Name;
            string? hash = entry.Value.GetProperty("sha256").GetString();
            long size = entry.Value.GetProperty("bytes").GetInt64();
            if (name.Length is 0 or > 80 || name is "." or ".." || name.EndsWith('.') ||
                name.Any(c => !char.IsAsciiLetterOrDigit(c) && c is not ('.' or '_' or '-')) ||
                !IsHash(hash) || size is < 0 or > 134217728)
                throw new InvalidDataException("The route preparation has an invalid bank pin.");
            string path = Path.Combine(root, name);
            UserSessionRegistry93.NoLinks(path);
            using var stream = File.OpenRead(path);
            if (stream.Length != size || !Convert.ToHexString(SHA256.HashData(stream)).Equals(hash, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("The prepared bank no longer matches its receipt for " + name);
            bytes = checked(bytes + size);
        }
        return bytes;
    }''', '''        UserSessionRegistry93.NoLinks(receipt);
        using var stream = File.OpenRead(receipt);
        if (PreparedLegacyMapImports98.ReadReceipt(stream, CancellationToken.None) is not { } package ||
            package.Digest != Path.GetFileName(directory))
            throw new InvalidDataException("The preparation receipt has a different source identity.");
        PreparedLegacyMapImports98.VerifyStored(directory, package);
        return new(package.Key, package.Name, package.Source.Sum(pin => (long)pin.Length),
            File.GetLastWriteTimeUtc(receipt), package.References);
    }''')

edit("PartitionedNativeProfileImports98.Archive.cs", '''                if (File.Exists(source) && Path.GetExtension(source).Equals(".zip", StringComparison.OrdinalIgnoreCase))
                    _ = TryQueueArchive(state, source, CancellationToken.None);
                else if (Directory.Exists(source) && File.Exists(Path.Combine(source, CaptureName)))
                    QueueWindowsFolder(state, source);''', '''                if (File.Exists(source) && Path.GetExtension(source).Equals(".zip", StringComparison.OrdinalIgnoreCase))
                {
                    if (!TryQueueArchive(state, source, CancellationToken.None))
                        _ = PreparedLegacyMapImports98.TryQueueArchive(state, source, CancellationToken.None);
                }
                else if (Directory.Exists(source) && File.Exists(Path.Combine(source, CaptureName)))
                    QueueWindowsFolder(state, source, CaptureName);
                else if (Directory.Exists(source) && File.Exists(Path.Combine(source, PreparedLegacyMapImports98.ReceiptName)))
                    QueueWindowsFolder(state, source, PreparedLegacyMapImports98.ReceiptName);''')
edit("PartitionedNativeProfileImports98.Archive.cs", '''    private static void QueueWindowsFolder(string state, string source)
    {
        UserSessionRegistry93.NoLinks(source);
        using var receipt = Open(CaptureName) ?? throw new InvalidDataException("The prepared folder capture receipt moved.");
        QueueFolder(state, receipt, Open, CancellationToken.None);''', '''    private static void QueueWindowsFolder(string state, string source, string receiptName)
    {
        UserSessionRegistry93.NoLinks(source);
        using var receipt = Open(receiptName) ?? throw new InvalidDataException("The prepared folder receipt moved.");
        if (receiptName == CaptureName)
            QueueFolder(state, receipt, Open, CancellationToken.None);
        else
            _ = PreparedLegacyMapImports98.TryQueueFolder(state, receipt, Open, CancellationToken.None);''')
edit("TrainzLabWindow.Browser93.cs",
    '            _importedStatus98 = "Copy a .tlkuid package, prepared profile ZIP or prepared profile folder here. Restart TrainzLab.";',
    '            _importedStatus98 = "Copy a .tlkuid package or a prepared map or profile ZIP or folder here. Restart TrainzLab.";')

edit("ImportedContentInventory98.cs", '''    public DateTime InstalledUtc { get; init; }
    public string? DownloadStationId''', '''    public DateTime InstalledUtc { get; init; }
    public bool PreparedMap { get; init; }
    public string? DownloadStationId''')
edit("ImportedContentInventory98.cs", '''        internal DateTime InstalledUtc { get; init; }
        internal string? DownloadStationId''', '''        internal DateTime InstalledUtc { get; init; }
        internal bool PreparedMap { get; init; }
        internal string? DownloadStationId''')
edit("ImportedContentInventory98.cs", '''                InstalledUtc = map.PreparedUtc''', '''                InstalledUtc = map.PreparedUtc,
                PreparedMap = true''')
edit("ImportedContentInventory98.cs", '''                InstalledUtc = item.InstalledUtc, DownloadStationId = item.DownloadStationId,''',
    '''                InstalledUtc = item.InstalledUtc, PreparedMap = item.PreparedMap, DownloadStationId = item.DownloadStationId,''')
edit("TrainzLabWindow.ImportedContent98.cs",
    '''                entry.InstalledUtc.ToLocalTime().ToString("dd/MM/yy HH:mm", System.Globalization.CultureInfo.InvariantCulture), muted, d);''',
    '''                entry.PreparedMap ? "Prepared" :
                    entry.InstalledUtc.ToLocalTime().ToString("dd/MM/yy HH:mm", System.Globalization.CultureInfo.InvariantCulture), muted, d);''')
