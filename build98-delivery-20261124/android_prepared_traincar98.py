"""Extend the existing portable picker and startup receiver to prepared traincars."""

add("PortablePreparedTraincar98.cs")

packages = "LocalKuidPackages98.cs"
edit(packages,
    "AdmitLocalKuidPackage98(package, local, localIndex, legacyIndex, builtIn, textures, ground, startup);",
    "AdmitLocalKuidPackage98(package, local, localIndex, legacyIndex, builtIn, textures, ground, startup, assets);")
edit(packages,
    "HashSet<SurveyorNativeKuid> builtIn, Dictionary<string, TextureImage> textures, GroundData? ground, bool startup)",
    "HashSet<SurveyorNativeKuid> builtIn, Dictionary<string, TextureImage> textures, GroundData? ground, bool startup, string assets)")
edit(packages,
    '''        var incoming = rows.Where(row => !known.Contains(row.Key)).ToArray();''',
    '''        var traincar = rows is [{ Kind: "traincar" }] ? rows[0] : null;
        if (traincar is not null && known.Any(key => key.User == traincar.Key.User && key.Content == traincar.Key.Content))
            throw new InvalidDataException("The prepared traincar conflicts with an indexed installed KUID.");
        var incoming = rows.Where(row => !known.Contains(row.Key)).ToArray();''')
edit(packages,
    '''                if (name.StartsWith("textures/", StringComparison.Ordinal) &&
                    (decodedTextures += CheckPortablePng98(destination)) > 128 * KuidMiB98)''',
    '''                if ((name.StartsWith("textures/", StringComparison.Ordinal) ||
                     traincar is not null && PortableTraincarTexture98(name, traincar.Original)) &&
                    (decodedTextures += CheckPortablePng98(destination)) > 128 * KuidMiB98)''')
edit(packages,
    '''            var preview = new LocalKuidAddons98();''',
    '''            if (traincar is not null)
            {
                PublishPortableTraincar98(scratch, local, assets, traincar, startup);
                return;
            }

            var preview = new LocalKuidAddons98();''')
edit(packages,
    '''            string original = PortableOriginalFolder98(key);
            string converted = FormattableString.Invariant($"converted/{key.User}-{key.Content}-{key.Version}");
            string kind = row.GetProperty("kind").GetString() ?? "";
            if (row.GetProperty("folder").GetString() != original || row.GetProperty("converted").GetString() != converted ||
                kind is not ("scenery" or "track" or "groundtexture"))''',
    '''            string kind = row.GetProperty("kind").GetString() ?? "";
            bool traincar = kind == "traincar";
            string leaf = FormattableString.Invariant($"{key.User}-{key.Content}-{key.Version}");
            string original = traincar ? "vehicles/" + leaf : PortableOriginalFolder98(key);
            string converted = traincar ? original : "converted/" + leaf;
            if (row.GetProperty("folder").GetString() != original || row.GetProperty("converted").GetString() != converted ||
                kind is not ("scenery" or "track" or "groundtexture" or "traincar") || traincar && rows.GetArrayLength() != 1)''')
edit(packages,
    '''            if (references.GetArrayLength() > 4096) throw new InvalidDataException($"Too many dependencies for {key}.");''',
    '''            if (references.GetArrayLength() > 4096 || traincar && references.GetArrayLength() != 0)
                throw new InvalidDataException($"Invalid portable dependencies for {key}. Prepared traincars must include their source dependencies.");''')
edit(packages,
    '''        var owned = assets.SelectMany(row => new[] { row.Original, row.Converted }).ToHashSet(StringComparer.Ordinal);''',
    '''        var traincar = assets is [{ Kind: "traincar" }] ? assets[0] : null;
        var owned = assets.SelectMany(row => new[] { row.Original, row.Converted }).ToHashSet(StringComparer.Ordinal);''')
edit(packages,
    '''            bool allowed = name.StartsWith("textures/", StringComparison.Ordinal)
                ? name == "textures/" + hash + ".png"
                : folder >= 0 && owned.Contains(name[..folder]) &&
                    (!name.StartsWith("converted/", StringComparison.Ordinal) ||
                     name[(folder + 1)..] is "asset.json" or "meshes.bin");''',
    '''            bool allowed;
            if (traincar is not null)
                allowed = PortableTraincarMember98(name, traincar.Original, hash);
            else
                allowed = name.StartsWith("textures/", StringComparison.Ordinal)
                    ? name == "textures/" + hash + ".png"
                    : folder >= 0 && owned.Contains(name[..folder]) &&
                        (!name.StartsWith("converted/", StringComparison.Ordinal) ||
                         name[(folder + 1)..] is "asset.json" or "meshes.bin");''')
edit(packages,
    '''        var exactNames = result.Keys.ToHashSet(StringComparer.Ordinal);
        foreach (var asset in assets)''',
    '''        var exactNames = result.Keys.ToHashSet(StringComparer.Ordinal);
        if (traincar is not null)
        {
            CheckPortableTraincarMembers98(exactNames, traincar.Original);
            return result;
        }
        foreach (var asset in assets)''')

vehicles = "PreparedLocalVehicles98.cs"
edit(vehicles,
    '''        List<MeshData> meshes, List<MaterialData> materials, Dictionary<string, TextureImage> textures)
    {
        var vehicles = new List<PreparedLocalVehicle98>();
        var candidates = PreparedLocalVehicleStore98.Directories(state).ToArray();''',
    '''        List<MeshData> meshes, List<MaterialData> materials, Dictionary<string, TextureImage> textures,
        string? preparedDirectory = null)
    {
        var vehicles = new List<PreparedLocalVehicle98>();
        string[] candidates = preparedDirectory is null ? PreparedLocalVehicleStore98.Directories(state).ToArray() : [preparedDirectory];''')
edit(vehicles,
    '''                    materials.Count + localMaterials.Count, textures, localImages) : null;
                var finishes''',
    '''                    materials.Count + localMaterials.Count, textures, localImages) : null;
                if (preparedDirectory is not null && Directory.Exists(Path.Combine(directory, "cab-sidecar")) && cab is null)
                    throw new InvalidDataException("Could not admit the prepared traincar cab sidecar.");
                var finishes''')
edit(vehicles,
    '''                Console.Error.WriteLine($"Prepared vehicle {Path.GetFileName(directory)}: {error.Message}");''',
    '''                if (preparedDirectory is not null)
                    throw new InvalidDataException("Prepared traincar validation failed: " + error.Message, error);
                Console.Error.WriteLine($"Prepared vehicle {Path.GetFileName(directory)}: {error.Message}");''')
