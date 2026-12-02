"""Supplier edits added with wq.py."""

edit('ClassicSourceSceneryMaterials98.cs', r'''    private readonly Dictionary<string, string> prepared = new(StringComparer.OrdinalIgnoreCase);
    private int textureBytes;''',
    r'''    private readonly Dictionary<string, string> prepared = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<(string Mesh, string Binding, string Member)> missingTextures = [];
    internal IEnumerable<object> MissingTextures => missingTextures
        .OrderBy(row => row.Mesh, StringComparer.Ordinal).ThenBy(row => row.Binding, StringComparer.Ordinal)
        .ThenBy(row => row.Member, StringComparer.Ordinal)
        .Select(row => new { mesh = row.Mesh, binding = row.Binding, member = row.Member });
    private int textureBytes;''')

edit('ClassicSourceSceneryMaterials98.cs', r'''    internal (int MaterialIndex, string Name) Add(ReadOnlySpan<byte> material, string meshRelativePath) =>
        AddMaterial(material, meshRelativePath, allowLighting: true, allowFinishes: false);''',
    r'''    internal (int MaterialIndex, string Name) Add(ReadOnlySpan<byte> material, string meshRelativePath) =>
        AddMaterial(material, meshRelativePath, allowLighting: true, allowFinishes: false);

    internal (int MaterialIndex, string Name) AddScenery(ReadOnlySpan<byte> material, string meshRelativePath) =>
        AddMaterial(material, meshRelativePath, allowLighting: true, allowFinishes: false, allowMissingTexture: true);''')

edit('ClassicSourceSceneryMaterials98.cs', r'''        bool allowLighting, bool allowFinishes, bool plainTrackside = false)''',
    r'''        bool allowLighting, bool allowFinishes, bool plainTrackside = false, bool allowMissingTexture = false)''')

edit('ClassicSourceSceneryMaterials98.cs', r'''        string? reference = ReadDiffuse(ref input, name, materialType, count);
        string path = reference is null ? "" : ResolveTexture(reference, meshRelativePath);
        return RowsFor(new(name, PrepareTexture(path), color, sided != 0, authoredLighting, null));''',
    r'''        string? reference = ReadDiffuse(ref input, name, materialType, count);
        try
        {
            string path = reference is null ? "" : ResolveTexture(reference, meshRelativePath, allowMissingTexture);
            return RowsFor(new(name, PrepareTexture(path, allowMissingTexture), color, sided != 0, authoredLighting, null));
        }
        catch (FileNotFoundException error) when (allowMissingTexture && reference is not null && error.FileName is not null)
        {
            missingTextures.Add((meshRelativePath, reference, error.FileName));
            return RowsFor(new(name, PrepareTexture(""), new(1, 1, 1, color.W), sided != 0, null, null));
        }''')

edit('ClassicSourceSceneryMaterials98.cs', r'''    private string PrepareTexture(string path)
    {''',
    r'''    private string PrepareTexture(string path, bool reportMissingImages = false)
    {''')

edit('ClassicSourceSceneryMaterials98.cs', r'''        byte[] png = ClassicSourceGroundTextures98.PrepareSceneryTexture(members, path.Length == 0 ? null : path, cancellation);''',
    r'''        byte[] png = ClassicSourceGroundTextures98.PrepareSceneryTexture(members, path.Length == 0 ? null : path,
            cancellation, reportMissingImages);''')

edit('ClassicSourceSceneryMaterials98.cs', r'''    private string ResolveTexture(string reference, string meshPath)
    {''',
    r'''    private string ResolveTexture(string reference, string meshPath, bool reportMissing = false)
    {''')

edit('ClassicSourceSceneryMaterials98.cs', r'''            return ResolveAbsolute(normalized, parent);''',
    r'''            return ResolveAbsolute(normalized, parent, reportMissing);''')

edit('ClassicSourceSceneryMaterials98.cs', r'''        return selected ?? throw new InvalidDataException("Missing authored scenery texture: " + reference);
    }

    private string ResolveAbsolute(string reference, string parent)''',
    r'''        return selected ?? throw MissingTexture(reference, relative, reportMissing);
    }

    private static Exception MissingTexture(string reference, string member, bool reportMissing)
    {
        string message = "Missing authored scenery texture: " + reference;
        return reportMissing ? new FileNotFoundException(message, member) : new InvalidDataException(message);
    }

    private string ResolveAbsolute(string reference, string parent, bool reportMissing)''')

edit('ClassicSourceSceneryMaterials98.cs', r'''        if (matches.Length == 0)
            throw new InvalidDataException("No packaged member matches authored scenery texture: " + reference);''',
    r'''        if (matches.Length == 0)
            throw reportMissing ? MissingTexture(reference, name, reportMissing) :
                new InvalidDataException("No packaged member matches authored scenery texture: " + reference);''')

edit('ClassicSourceGroundTextures98.cs', r'''        CancellationToken cancellation = default)
        => EncodePng(member is null ? new Image(1, 1, [255, 255, 255, 255], false) : ReadTexture(files, member, cancellation));''',
    r'''        CancellationToken cancellation = default, bool reportMissingImages = false)
        => EncodePng(member is null ? new Image(1, 1, [255, 255, 255, 255], false) :
            ReadTexture(files, member, cancellation, reportMissingImages));''')

edit('ClassicSourceGroundTextures98.cs', r'''    private static Image ReadTexture(Dictionary<string, byte[]> files, string path, CancellationToken cancellation)''',
    r'''    private static Image ReadTexture(Dictionary<string, byte[]> files, string path, CancellationToken cancellation,
        bool reportMissingImages = false)''')

edit('ClassicSourceGroundTextures98.cs', r'''            return files.TryGetValue(member, out var bytes) ? DecodeImage(member, bytes) :
                throw new InvalidDataException("Missing declared ground image: " + member);''',
    r'''            if (files.TryGetValue(member, out var bytes)) return DecodeImage(member, bytes);
            string message = "Missing declared ground image: " + member;
            throw reportMissingImages ? new FileNotFoundException(message, member) : new InvalidDataException(message);''')

edit('ClassicStaticScenery98.cs', r'''                        ? materials.Add(geometry.Material.Span, member)''',
    r'''                        ? materials.AddScenery(geometry.Material.Span, member)''')

edit('ClassicStaticScenery98.cs', r'''            foreach (var (path, png) in materials.Textures)''',
    r'''            var missingTextures = materials.MissingTextures.ToArray();
            if (missingTextures.Length > 0) description.Add("missingTextures", missingTextures);
            foreach (var (path, png) in materials.Textures)''')

edit('LocalKuidAddons98.cs', r'''    internal readonly List<(string Source, string Message, string Detail)> Failures = [];''',
    r'''    internal readonly List<(string Source, string Message, string Detail)> Failures = [];
    internal readonly Dictionary<SurveyorNativeKuid, string[]> MissingSceneryTextures98 = new();''')

edit('LocalKuidAddons98.cs', r'''        // Keep the content-addressed renderer key stable across storage layouts.
        var localImages = LoadTextures(root, missing, "addons/");''',
    r'''        var whiteFallback = new HashSet<string>(StringComparer.Ordinal);
        if (kind == "scenery" && !startup && !packagePreview)
        {
            // Installed ordinary scenery may lose a diffuse image between launches.
            // A finish or a package still being validated requires all its members.
            var strict = authoredFinishes.Values.Select(finish => finish.Map).Concat(
                localMaterials.Where(material => authoredFinishes.ContainsKey(material.Id))
                    .Select(material => material.Texture!)).ToHashSet(StringComparer.Ordinal);
            foreach (string path in missing.Select(material => material.Texture!).Distinct(StringComparer.Ordinal))
                if (!strict.Contains(path) && AbsentSceneryTexture98(Path.Combine(root, path["addons/".Length..])))
                    whiteFallback.Add(path);
            missing.RemoveAll(material => whiteFallback.Contains(material.Texture!));
        }
        // Keep the content-addressed renderer key stable across storage layouts.
        var localImages = LoadTextures(root, missing, "addons/");''')

edit('LocalKuidAddons98.cs', r'''        foreach (var material in localMaterials)
            materials.Add(new MaterialData
            {
                Id = materials.Count, Name = material.Name, Texture = material.Texture,
                BaseColor = material.BaseColor, DoubleSided = material.DoubleSided,''',
    r'''        foreach (var material in localMaterials)
        {
            bool white = whiteFallback.Contains(material.Texture!);
            materials.Add(new MaterialData
            {
                Id = materials.Count, Name = material.Name, Texture = white ? null : material.Texture,
                BaseColor = white ? new(1, 1, 1, material.BaseColor.W) : material.BaseColor, DoubleSided = material.DoubleSided,''')

edit('LocalKuidAddons98.cs', r'''                ClassicLighting98 = authoredLighting.TryGetValue(material.Id, out var lighting) ? lighting : null,
                InstalledSceneryFinish98 = authoredFinishes.TryGetValue(material.Id, out var finish)
                    ? finish.Bind(localImages.TryGetValue(finish.Map, out var environmentImage) ? environmentImage : textures[finish.Map])
                    : null
            });
        foreach (var (path, image) in localImages) textures.Add(path, image);
    }

    private static bool LocalTexturePath98''',
    r'''                ClassicLighting98 = !white && authoredLighting.TryGetValue(material.Id, out var lighting) ? lighting : null,
                InstalledSceneryFinish98 = authoredFinishes.TryGetValue(material.Id, out var finish)
                    ? finish.Bind(localImages.TryGetValue(finish.Map, out var environmentImage) ? environmentImage : textures[finish.Map])
                    : null
            });
        }
        foreach (var (path, image) in localImages) textures.Add(path, image);
        if (whiteFallback.Count > 0)
        {
            string[] paths = whiteFallback.Order(StringComparer.Ordinal).ToArray();
            loaded.MissingSceneryTextures98.Add(key, paths);
            foreach (var path in paths)
                Console.Error.WriteLine($"Local scenery {key} is missing {path}; drawing its material white.");
        }
    }

    private static bool AbsentSceneryTexture98(string path)
    {
        try { _ = File.GetAttributes(path); }
        catch (FileNotFoundException) { return true; }
        catch (DirectoryNotFoundException) { return true; }
        return false;
    }

    private static bool LocalTexturePath98''')
