"""Share the authenticated specular lookup with the British built-in Surveyor context."""

edit("AssetLoader.OriginalSplineSupplement98.cs", r'''        // The alternate British context has independent stock IDs. Its
        // supplement can use the identical package stored under the main root.
        var context = Directory.GetParent(catalog);
        if (context?.Name != "british-builtin" || context.Parent?.Name != "surveyor-contexts" ||
            context.Parent.Parent is not { } root)
            return null;
        string shared = Path.Combine(root.FullName, "catalog", OriginalSplineSupplement98);
        return File.Exists(Path.Combine(shared, "manifest.json")) ? shared : null;
    }''', r'''        // The alternate British context has independent stock IDs. Its
        // supplement can use the identical package stored under the main root.
        if (Directory.GetParent(catalog) is not { } context ||
            BuiltInSurveyorInstallation98(context.FullName) is not { } installation)
            return null;
        string shared = Path.Combine(installation, "catalog", OriginalSplineSupplement98);
        return File.Exists(Path.Combine(shared, "manifest.json")) ? shared : null;
    }

    internal static string? BuiltInSurveyorInstallation98(string assets)
    {
        var context = new DirectoryInfo(assets);
        return context is { Name: "british-builtin", Parent: { Name: "surveyor-contexts", Parent: { } installation } }
            ? installation.FullName : null;
    }''')

edit("StockBumpMaterials98.cs", r'''        if (!File.Exists(path))
        {
            if (placed.Count != 0 || prepared?.Any(vehicle => vehicle.BumpParts98.Length > 0) == true)
                throw new InvalidDataException("Prepared authored bump surfaces require the original specular lookup.");
            return null;
        }
        using var document = JsonDocument.Parse(File.ReadAllBytes(path));''', r'''        bool sharedLookup = false;
        if (!File.Exists(path))
        {
            if (AssetLoader.BuiltInSurveyorInstallation98(assetsDir) is { } installation)
            {
                string shared = Path.Combine(installation, "catalog", "bump-materials98");
                string sharedManifest = Path.Combine(shared, "manifest.json");
                if (File.Exists(sharedManifest))
                {
                    UserSessionRegistry93.NoLinks(assetsDir);
                    dir = shared;
                    path = sharedManifest;
                    sharedLookup = true;
                }
            }
            if (!sharedLookup)
            {
                if (placed.Count != 0 || prepared?.Any(vehicle => vehicle.BumpParts98.Length > 0) == true)
                    throw new InvalidDataException("Prepared authored bump surfaces require the original specular lookup.");
                return null;
            }
        }
        using var document = JsonDocument.Parse(sharedLookup
            ? PreparedLocalVehicleStore98.Read(path, 1024 * 1024)
            : File.ReadAllBytes(path));''')

edit("StockBumpMaterials98.cs", r'''        byte[] tangents = File.ReadAllBytes(Path.Combine(dir, "tangents.bin"));
        byte[] lookup = File.ReadAllBytes(Path.Combine(dir, "specpow16.bin"));
        if (!HasDigest(tangents, manifest.GetProperty("tangentStreamSha256").GetString()) ||
            lookup.Length != 512 || !HasDigest(lookup, manifest.GetProperty("specPow16Sha256").GetString()))
            throw new InvalidDataException("Source bump stream or power lookup identity differs.");
        var result = new StockBumpMaterials98(tangents, lookup);
        var maps = new Dictionary<string, TextureImage>(StringComparer.Ordinal);
        foreach (var row in manifest.GetProperty("parts").EnumerateArray())''', r'''        const int lookupSize = 512;
        string lookupPath = Path.Combine(dir, "specpow16.bin");
        byte[] lookup = sharedLookup ? PreparedLocalVehicleStore98.Read(lookupPath, lookupSize) : File.ReadAllBytes(lookupPath);
        byte[] tangents = sharedLookup ? [] : File.ReadAllBytes(Path.Combine(dir, "tangents.bin"));
        if ((!sharedLookup && !HasDigest(tangents, manifest.GetProperty("tangentStreamSha256").GetString())) ||
            lookup.Length != lookupSize || !HasDigest(lookup, manifest.GetProperty("specPow16Sha256").GetString()))
            throw new InvalidDataException("Source bump stream or power lookup identity differs.");
        var result = new StockBumpMaterials98(tangents, lookup);
        var maps = new Dictionary<string, TextureImage>(StringComparer.Ordinal);
        // Stock mesh IDs and tangents are local to the catalogue that declared them.
        IEnumerable<JsonElement> stockParts = sharedLookup ? [] : manifest.GetProperty("parts").EnumerateArray();
        foreach (var row in stockParts)''')
