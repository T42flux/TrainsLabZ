"""Import exact authored Classic text consists through the existing portable loader"""

edit('ClassicSourceGroundTextureInput98.cs', r'''    private static Dictionary<string, object> TextConfig(byte[] bytes)''',
    r'''    internal static Dictionary<string, object> TextConfig(byte[] bytes)''')

edit('ClassicSourceGroundTextureInput98.cs', r'''    private static SurveyorNativeKuid Kuid(object? value)''',
    r'''    internal static SurveyorNativeKuid Kuid(object? value)''')

edit('LocalKuidConsists98.cs', r'''internal sealed record LocalPreparedConsist98(SurveyorNativeKuid Key, string Name, string SourceSha256,
    IReadOnlyList<LocalPreparedConsistCar98> Cars);''',
    r'''internal sealed record LocalPreparedConsist98(SurveyorNativeKuid Key, string Name, string SourceSha256,
    IReadOnlyList<LocalPreparedConsistCar98> Cars)
{
    internal IReadOnlyList<string> ThumbnailPaths { get; init; } = [];
    internal string Description { get; init; } = "";
    internal string? Author { get; init; }
}''')

edit('LocalKuidConsists98.cs', r'''        string native = Directory.EnumerateFiles(original).SingleOrDefault(path =>
            Path.GetFileName(path).Equals("config.chump", StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidDataException("A prepared consist needs its original config.chump.");
        byte[] raw = PreparedLocalVehicleStore98.Read(native, KuidMiB98);
        var (authored, required) = DecodeLocalConsistSource98(raw, new SurveyorNativeConfig(raw));''',
    r'''        string[] sources = Directory.GetFiles(original);
        string? binary = sources.SingleOrDefault(path =>
            Path.GetFileName(path).Equals("config.chump", StringComparison.OrdinalIgnoreCase));
        string source = binary ?? sources.SingleOrDefault(path =>
            Path.GetFileName(path).Equals("config.txt", StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidDataException("A prepared consist needs its original config.chump or config.txt.");
        byte[] raw = PreparedLocalVehicleStore98.Read(source, KuidMiB98);
        var (authored, required) = binary is null ? ClassicSourceConsists98.DecodeTextSource(raw) :
            DecodeLocalConsistSource98(raw, new SurveyorNativeConfig(raw));''')

edit('ClassicSourceConsists98.cs', r'''    internal sealed record Converted(LocalPreparedConsist98 Consist, string[] Dependencies, Member Original, Member Description);''',
    r'''    internal sealed record Converted(LocalPreparedConsist98 Consist, string[] Dependencies, Member Original, Member Description)
    {
        internal IReadOnlyList<Member> Companions { get; init; } = [];
    }

    internal const int MaximumThumbnailBytes = 8 * 1024 * 1024;''')

edit('ClassicSourceConsists98.cs', r'''            var asset = ConvertConfig(bytes, name);
            RequireConfigPathIdentity(name, asset.Consist.Key);''',
    r'''            var asset = ConvertConfig(bytes, name, name.EndsWith("/config.txt", StringComparison.OrdinalIgnoreCase) ||
                name.Equals("config.txt", StringComparison.OrdinalIgnoreCase));
            RequireConfigPathIdentity(name, asset.Consist.Key);''')

edit('ClassicSourceConsists98.cs', r'''                throw new InvalidDataException("A raw Classic consist folder must contain only its binary config.chump.");''',
    r'''                throw new InvalidDataException("A raw Classic config-only folder needs one config.chump or config.txt.");''')

edit('ClassicSourceConsists98.cs', r'''    private static bool IsConfig(string name) => name.Equals("config.chump", StringComparison.OrdinalIgnoreCase);
    private static bool HasConfig(string[] entries) => entries.Any(path =>
        IsConfig(Path.GetFileName(path)) || Path.GetFileName(path).Equals("config.txt", StringComparison.OrdinalIgnoreCase));''',
    r'''    private static bool IsConfig(string name) => name.Equals("config.chump", StringComparison.OrdinalIgnoreCase) ||
        name.Equals("config.txt", StringComparison.OrdinalIgnoreCase);
    private static bool HasConfig(string[] entries) => entries.Any(path => IsConfig(Path.GetFileName(path)));''')

edit('ClassicSourceConsists98.cs', r'''            throw new InvalidDataException("Classic source member must name a safe binary config.chump.");''',
    r'''            throw new InvalidDataException("Classic source member must name a safe config.chump or config.txt.");''')

edit('ClassicSourceConsists98.cs', r'''                throw new InvalidDataException("Classic hash source must use hash-XX/KUID/config.chump.");''',
    r'''                throw new InvalidDataException("Classic hash source must use hash-XX/KUID/config.chump or config.txt.");''')

edit('ClassicSourceConsists98.cs', r'''            throw new InvalidDataException("The Classic hash bucket differs from the binary config KUID.");''',
    r'''            throw new InvalidDataException("The Classic hash bucket differs from the authored config KUID.");''')

edit('ClassicSourceConsists98.cs', r'''    internal static Converted ConvertConfig(byte[] bytes, string label)
    {
        if (bytes.Length is < 16 or > MaximumConfigBytes)
            throw new InvalidDataException("Classic config.chump must be a complete ACS$ document within 1 MiB.");
        try
        {
            _ = ChumpBody(bytes);
            var config = new SurveyorNativeConfig(bytes);
            ValidateEligibility(config);
            var (consist, dependencies) = AssetLoader.DecodeLocalConsistSource98(bytes, config);''',
    r'''    internal static Converted ConvertConfig(byte[] bytes, string label, bool text = false)
    {
        if (bytes.Length > MaximumConfigBytes || bytes.Length < (text ? 1 : 16))
            throw new InvalidDataException("Classic consist config size is outside its 1 MiB limit.");
        try
        {
            var (consist, dependencies) = text ? DecodeTextSource(bytes) : DecodeBinarySource(bytes);''')

edit('ClassicSourceConsists98.cs', r'''            string source = AssetLoader.ImportedContentOriginal98(key) + "/config.chump";''',
    r'''            string source = AssetLoader.ImportedContentOriginal98(key) + (text ? "/config.txt" : "/config.chump");''')

edit('ClassicSourceConsists98.cs', r'''            return new(consist, dependencies.Select(item => item.ToString()).Order(StringComparer.Ordinal).ToArray(),
                new(source, bytes, consist.SourceSha256), new(target, description, Hash(description)));''',
    r'''            string[] requirements = text
                ? dependencies.OrderBy(item => item.User).ThenBy(item => item.Content).ThenBy(item => item.Version)
                    .Select(item => item.ToString()).ToArray()
                : dependencies.Select(item => item.ToString()).Order(StringComparer.Ordinal).ToArray();
            return new(consist, requirements, new(source, bytes, consist.SourceSha256),
                new(target, description, Hash(description)));''')

edit('ClassicSourceConsists98.cs', r'''        var members = rows.SelectMany(row => new[] { row.Original, row.Description })
            .OrderBy(member => member.Path, StringComparer.Ordinal).ToArray();''',
    r'''        var members = rows.SelectMany(row => new[] { row.Original, row.Description }.Concat(row.Companions))
            .OrderBy(member => member.Path, StringComparer.Ordinal).ToArray();''')

edit('ClassicSourceConsists98.cs', r'''if (data.Length + read > MaximumConfigBytes) throw new InvalidDataException("Classic config.chump exceeds 1 MiB.");''',
    r'''if (data.Length + read > MaximumConfigBytes) throw new InvalidDataException("Classic config exceeds 1 MiB.");''')

edit('ClassicSourceConsists98.cs', r'''    private static void ValidateEligibility(SurveyorNativeConfig config)''',
    r'''    private static (LocalPreparedConsist98 Consist, HashSet<SurveyorNativeKuid> Dependencies) DecodeBinarySource(byte[] bytes)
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
            if (field is "payware" or "is-payware" or "payware-status" or "privileges" or "drm")
            {
                if (value is not string restricted || restricted.ToLowerInvariant() is not ("" or "0" or "false"))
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

    private static void ValidateEligibility(SurveyorNativeConfig config)''')

edit('ClassicSourceConsists98.cs', r'''            else if (field.Name is "kind" or "license" or "username" or "description" or "author" or "asset-filename" or
                "category-class" or "category-era" or "category-region" or "organisation" or "contact-email" or "contact-website" ||
                LocalizedText.IsMatch(field.Name))''',
    r'''            else if (IsTextMetadata(field.Name))''')

edit('ClassicSourceImports98.cs', r'''                if (filesByName.Count != 1 || !IsBinary(configName))
                    throw new InvalidDataException("A raw Classic consist folder must contain only its binary config.chump.");
                var consist = ClassicSourceConsists98.ConvertConfig(config, provenance);
                ClassicSourceConsists98.RequireConfigPathIdentity(provenance, consist.Consist.Key);
                batch.AddConsist(consist);''',
    r'''                bool text = !IsBinary(configName);
                if (!text && filesByName.Count != 1)
                    throw new InvalidDataException("A raw binary Classic consist folder must contain only its config.chump.");
                var consist = ClassicSourceConsists98.ConvertConfig(config, provenance, text);
                ClassicSourceConsists98.RequireConfigPathIdentity(provenance, consist.Consist.Key);
                if (text)
                {
                    string parent = AssetLoader.ImportedContentOriginal98(consist.Consist.Key);
                    var thumbnails = consist.Consist.ThumbnailPaths.ToDictionary(path => path, StringComparer.OrdinalIgnoreCase);
                    var companions = new List<ClassicSourceConsists98.Member>();
                    foreach (var (name, open) in filesByName)
                    {
                        if (name.Equals(configName, StringComparison.OrdinalIgnoreCase)) continue;
                        if (!thumbnails.TryGetValue(name, out string? authored))
                            throw new InvalidDataException("Unsupported Classic consist companion: " + name);
                        using var stream = open();
                        byte[] bytes = budget.Read(stream, ClassicSourceConsists98.MaximumThumbnailBytes, cancellation);
                        if (!ClassicSourceConsists98.IsThumbnailImage(bytes))
                            throw new InvalidDataException("Invalid Classic consist thumbnail: " + name);
                        companions.Add(new(parent + "/" + authored, bytes, Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant()));
                    }
                    consist = consist with { Companions = companions };
                }
                batch.AddConsist(consist);''')

edit('ClassicSourceImports98.cs', r'''            AddMember(asset.Original);
            AddMember(asset.Description);
            consists.Add(asset);''',
    r'''            AddMember(asset.Original);
            AddMember(asset.Description);
            foreach (var companion in asset.Companions) AddMember(companion);
            consists.Add(asset);''')

edit('ImportedContentInventory98.cs', r'''                    items.Add(key, new(key, consist.Name, kind, checked(TreeSize(original) + TreeSize(converted)), null, null, refs)
                    {
                        InstalledUtc = File.GetCreationTimeUtc(converted)
                    });''',
    r'''                    string? consistThumbnail = Thumbnail(original, null, consist.ThumbnailPaths);
                    items.Add(key, new(key, consist.Name, kind, checked(TreeSize(original) + TreeSize(converted)), consistThumbnail, null, refs)
                    {
                        Description = consist.Description, Author = consist.Author ?? "",
                        InstalledUtc = File.GetCreationTimeUtc(converted)
                    });''')

edit('ImportedContentInventory98.cs', r'''    private static string? Thumbnail(string root, SurveyorNativeConfig? config)
    {
        var names = new List<string>();''',
    r'''    private static string? Thumbnail(string root, SurveyorNativeConfig? config, IEnumerable<string>? authoredNames = null)
    {
        var names = authoredNames?.ToList() ?? new List<string>();''')

edit('ImportedContentInventory98.cs', r'''                supported = signature.SequenceEqual(new byte[] { 0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a }) ||
                    signature[0] == 0xff && signature[1] == 0xd8 && signature[2] == 0xff;''',
    r'''                supported = ClassicSourceConsists98.IsThumbnailImage(signature);''')
