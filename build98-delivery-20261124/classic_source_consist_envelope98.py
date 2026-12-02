"""Validate the original Classic CDP package envelope around config-only consists."""

edit('ClassicSourceConsists98.cs', 'using System.Buffers.Binary;\n', 'using System.Buffers.Binary;\nusing System.Globalization;\n')

edit('ClassicSourceConsists98.cs', r'''    /// <summary>Returns false for a document without the ACS$ signature.</summary>''', r'''    public static string PreparationHint => LocalKuidPackage98.PrepareClassicSource98;

    /// <summary>Returns false for a document without the ACS$ signature.</summary>''')

edit('ClassicSourceConsists98.cs', r'''        var body = ChumpBody(bytes);
        ReadOnlySpan<byte> cursor = body;
        ReadOnlySpan<byte> assets = default;
        int frames = 0;
        bool hasAssets = false;
        while (!cursor.IsEmpty)
        {
            cancellation.ThrowIfCancellationRequested();
            var frame = Next(cursor);
            cursor = cursor[frame.Encoded.Length..];
            frames++;
            if (frame.Name != "assets") continue;
            if (hasAssets || frame.Kind != 0) throw new InvalidDataException("Invalid Classic CDP assets container.");
            hasAssets = true;
            assets = frame.Body;
        }
        if (!hasAssets) return [ConvertConfig(bytes, "config.chump")];
        if (frames != 1)
            throw new InvalidDataException("Classic CDP has unsupported archive-level data outside its assets container.");''', r'''        ReadOnlySpan<byte> cursor = ChumpBody(bytes, allowLegacyArchive: true);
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

        var (contents, references) = ReadPackageEnvelope(ChumpBody(bytes, allowLegacyArchive: true), cancellation);''')

edit('ClassicSourceConsists98.cs', r'''            converted.Add(asset);
        }
        return converted;
    }

    private static byte[] ExtractConfig''', r'''            converted.Add(asset);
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

    private static (HashSet<SurveyorNativeKuid>? Contents, HashSet<SurveyorNativeKuid> References) ReadPackageEnvelope(
        ReadOnlySpan<byte> data, CancellationToken cancellation)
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
                    if (field.Kind != 0 || !field.Body.IsEmpty)
                        throw new InvalidDataException("The Classic CDP requests unsupported asset obsolescence.");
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
                    string text = ReadNativeText(field.Body);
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

    private static byte[] ExtractConfig''')

edit('ClassicSourceConsists98.cs', r'''                    if (field.Kind != 3 || !field.Body.SequenceEqual("LZSS\0"u8))''', r'''                    if (field.Kind != 3 || !(field.Body.SequenceEqual("LZSS\0"u8) || field.Body.SequenceEqual("LZSS\0\0"u8)))''')

edit('ClassicSourceConsists98.cs', r'''    private static ReadOnlySpan<byte> ChumpBody(byte[] bytes)
    {
        var data = bytes.AsSpan();
        if (data.Length < 16 || !data[..4].SequenceEqual("ACS$"u8) ||
            BinaryPrimitives.ReadUInt32LittleEndian(data[4..]) != 1 ||''', r'''    private static ReadOnlySpan<byte> ChumpBody(byte[] bytes, bool allowLegacyArchive = false)
    {
        var data = bytes.AsSpan();
        if (data.Length < 16 || !data[..4].SequenceEqual("ACS$"u8) ||
            !(BinaryPrimitives.ReadUInt32LittleEndian(data[4..]) == 1 ||
              allowLegacyArchive && BinaryPrimitives.ReadUInt32LittleEndian(data[4..]) == 0) ||''')
