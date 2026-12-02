"""Compose the checked native static scenery package owner and share config and receipt primitives."""

add("ClassicStaticScenery98.cs")

edit("ClassicSourceGroundTextureInput98.cs", '''                1 when field.Value.Length == 4 => BinaryPrimitives.ReadInt32LittleEndian(field.Value),
                _ => field.Value,''', '''                1 when field.Value.Length == 4 => BinaryPrimitives.ReadInt32LittleEndian(field.Value),
                2 when field.Value.Length == 4 => BinaryPrimitives.ReadSingleLittleEndian(field.Value),
                _ => field.Value,''')

edit("ClassicSourceGroundTextures98.cs", '''        var manifest = JsonSerializer.SerializeToUtf8Bytes(new
        {
            schema = "trainzlab-prepared-kuid/1",
            assets = rows.OrderBy(row => row.User).ThenBy(row => row.Content).ThenBy(row => row.Version),
            members = converted.OrderBy(row => row.Key, StringComparer.Ordinal)
                .ToDictionary(row => row.Key, row => new { size = row.Value.Length, sha256 = Hash(row.Value) }, StringComparer.Ordinal),
        }, JsonOptions);
        if (manifest.Length > 4 * MiB) throw new InvalidDataException("Classic package manifest exceeds 4 MiB.");
        converted.Add("package.json", manifest);
        return new(converted, rows);

        void Add''', '''        return CreatePreparedPackage(converted, rows);

        void Add''')

edit("ClassicSourceGroundTextures98.cs", '''    private static void RequireEligible(Dictionary<string, object> config)
    {
        if (!string.Equals(Text(config, "kind"), Kind, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Native Classic ground preparation requires kind groundtexture.");
        foreach (var (name, value) in config)
        {
            bool localized = Regex.IsMatch(name, @"^(?:username|description)-[a-z]{2,3}$", RegexOptions.CultureInvariant);
            if ((localized || name is "license" or "description" or "username") &&
                (value is not string text || RestrictedText.IsMatch(text)))
                throw new InvalidDataException("Classic ground texture has restricted or ambiguous rights metadata.");
            if (RightsFlags.Contains(name))
            {
                if (value is 0 || value is string flag && (flag.Length == 0 || flag == "0" ||
                    flag.Equals("false", StringComparison.OrdinalIgnoreCase))) continue;
                throw new InvalidDataException("Classic ground texture has rights-restricted metadata: " + name);
            }
            if (!localized && !Metadata.Contains(name))
                throw new InvalidDataException("Unsupported authored ground texture field: " + name);
        }
    }''', '''    private static Package CreatePreparedPackage(Dictionary<string, byte[]> members, IReadOnlyList<Registration> rows)
    {
        var manifest = JsonSerializer.SerializeToUtf8Bytes(new
        {
            schema = "trainzlab-prepared-kuid/1",
            assets = rows.OrderBy(row => row.User).ThenBy(row => row.Content).ThenBy(row => row.Version),
            members = members.OrderBy(row => row.Key, StringComparer.Ordinal)
                .ToDictionary(row => row.Key, row => new { size = row.Value.Length, sha256 = Hash(row.Value) }, StringComparer.Ordinal),
        }, JsonOptions);
        if (manifest.Length > 4 * MiB) throw new InvalidDataException("Classic package manifest exceeds 4 MiB.");
        members.Add("package.json", manifest);
        return new(members, rows);
    }

    private static bool CheckUnrestrictedField(string owner, string name, object value)
    {
        bool localized = Regex.IsMatch(name, @"^(?:username|description)-[a-z]{2,3}$", RegexOptions.CultureInvariant);
        if ((localized || name is "license" or "description" or "username") &&
            (value is not string text || RestrictedText.IsMatch(text)))
            throw new InvalidDataException(owner + " has restricted or ambiguous rights metadata.");
        if (RightsFlags.Contains(name))
        {
            if (value is 0 || value is string flag && (flag.Length == 0 || flag == "0" ||
                flag.Equals("false", StringComparison.OrdinalIgnoreCase))) return true;
            throw new InvalidDataException(owner + " has rights-restricted metadata: " + name);
        }
        return localized;
    }

    private static void RequireEligible(Dictionary<string, object> config)
    {
        if (!string.Equals(Text(config, "kind"), Kind, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Native Classic ground preparation requires kind groundtexture.");
        foreach (var (name, value) in config)
            if (!CheckUnrestrictedField("Classic ground texture", name, value) && !Metadata.Contains(name))
                throw new InvalidDataException("Unsupported authored ground texture field: " + name);
    }''')
