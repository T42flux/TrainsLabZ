"""Prepare exact, independently supplied passive Classic wagons for the portable vehicle receiver."""

add("ClassicSourcePassiveVehicles98.cs")

edit("ClassicSourceImports98.cs", "namespace TrainzLab.Assets;", """using RawVehicle = TrainzLab.Assets.ClassicSourceGroundTextures98.RawPassiveVehicle;

namespace TrainzLab.Assets;""")

edit("ClassicSourceImports98.cs", """            var key = ValidateCompanionOwner(kind, configName, config, ClassicSourceConsists98.FolderOwnerKey(owner));
            ClassicSourceConsists98.RequireConfigPathIdentity(provenance, key);
            var source = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase) { [configName] = config };""", """            var expected = ClassicSourceConsists98.FolderOwnerKey(owner);
            var vehicle = RawVehicle.IsKind(kind) ? RawVehicle.ReadOwner(kind, configName, config, expected) : null;
            var key = vehicle?.Key ?? ValidateCompanionOwner(kind, configName, config, expected);
            ClassicSourceConsists98.RequireConfigPathIdentity(provenance, key);
            if (kind == "engine" && filesByName.Count != 1)
                throw new InvalidDataException("A raw passive Classic Engine must contain only its original config.chump.");
            var source = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase) { [configName] = config };""")

edit("ClassicSourceImports98.cs", """            batch.AddPrepared(ConvertCompanionOwner(kind, source, key, null, cancellation));""", """            if (vehicle is not null) batch.AddVehicleSource(new(vehicle, source, null));
            else batch.AddPrepared(ConvertCompanionOwner(kind, source, key, null, cancellation));""")

edit("ClassicSourceImports98.cs", """            return kind is "groundtexture" or "consist" or "scenery" or "track" or "bridge" or "mospeedboard" or "mosignal" ? kind :""",
    """            return kind is "groundtexture" or "consist" or "scenery" or "track" or "bridge" or "mospeedboard" or "mosignal" ||
                RawVehicle.IsKind(kind) ? kind :""")

edit("ClassicSourceImports98.cs", """        private int contentsBytes;
        private long decodedBytes;""", """        private readonly Dictionary<SurveyorNativeKuid, RawVehicle.Source> vehicleSources = [];
        private int contentsBytes;
        private long decodedBytes;

        internal void AddVehicleSource(RawVehicle.Source source)
        {
            var key = source.Owner.Key;
            if (keys.Contains(key) || keys.Count + vehicleSources.Count >= MaximumAssets || !vehicleSources.TryAdd(key, source))
                throw new InvalidDataException("Too many or repeated exact Classic KUIDs: " + key);
        }""")

edit("ClassicSourceImports98.cs", """            Add(asset.Rows.Single());
            foreach (var (path, bytes) in asset.Members)
            {
                if (path == "package.json") continue;
                if (path.StartsWith("textures/", StringComparison.Ordinal) && !members.ContainsKey(path))""",
    """            var row = asset.Rows.Single();
            Add(row, preparedVehicle: row.Kind == "traincar");
            foreach (var (path, bytes) in asset.Members)
            {
                if (path == "package.json") continue;
                bool texture = row.Kind == "traincar" ? path.StartsWith(row.Folder + "/textures/", StringComparison.Ordinal) :
                    path.StartsWith("textures/", StringComparison.Ordinal);
                if (texture && !members.ContainsKey(path))""")

edit("ClassicSourceImports98.cs", """            if (declared is not null && !declared.SetEquals(keys))
                throw new InvalidDataException("The Classic CDP contents table differs from the included configs.");
            var available = new HashSet<SurveyorNativeKuid>(keys);""",
    """            var available = new HashSet<SurveyorNativeKuid>(keys);
            available.UnionWith(vehicleSources.Keys);
            if (declared is not null && !declared.SetEquals(available))
                throw new InvalidDataException("The Classic CDP contents table differs from the included configs.");""")

edit("ClassicSourceImports98.cs", """            if (rows.Count == 0) throw new InvalidDataException("Classic source contains no supported assets.");""",
    """            if (vehicleSources.Count != 0)
            {
                RawVehicle.ValidateSelection(vehicleSources);
                foreach (var body in vehicleSources.Values.Where(source => source.Owner.Kind == "traincar"))
                    AddPrepared(RawVehicle.Prepare(body, vehicleSources, MaximumSourceBytes - contentsBytes, cancellation));
            }
            if (rows.Count == 0) throw new InvalidDataException("Classic source contains no supported assets.");""")

edit("ClassicSourceImports98.cs", """        private void Add(ClassicSourceGroundTextures98.Registration row)
        {
            if (rows.Count == MaximumAssets || !keys.Add(Key(row)))
                throw new InvalidDataException("Too many or repeated exact Classic KUIDs: " + Key(row));
            rows.Add(row);
        }""", """        private void Add(ClassicSourceGroundTextures98.Registration row, bool preparedVehicle = false)
        {
            var key = Key(row);
            if (rows.Count == MaximumAssets || !preparedVehicle &&
                (vehicleSources.ContainsKey(key) || keys.Count + vehicleSources.Count >= MaximumAssets) || !keys.Add(key))
                throw new InvalidDataException("Too many or repeated exact Classic KUIDs: " + key);
            rows.Add(row);
        }""")

edit("ClassicSourceImports98.Cdp.cs", "namespace TrainzLab.Assets;", """using RawVehicle = TrainzLab.Assets.ClassicSourceGroundTextures98.RawPassiveVehicle;

namespace TrainzLab.Assets;""")

edit("ClassicSourceImports98.Cdp.cs", """        var key = ValidateCompanionOwner(kind, name, bytes, ClassicSourceConsists98.ArchiveOwnerKey(owner));
        ClassicSourceConsists98.RequireArchiveIdentity(owner, key);
        if (files.IsEmpty || !compressed) throw new InvalidDataException($"Classic CDP {kind} requires an LZSS file bank.");
        var input = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase) { [name] = bytes };
        ReadFiles(files, "", input, budget, cancellation);
        CheckFileDirectoryCollisions(input);
        batch.AddPrepared(ConvertCompanionOwner(kind, input, key, downloadStationId, cancellation));""", """        var expected = ClassicSourceConsists98.ArchiveOwnerKey(owner);
        var vehicle = RawVehicle.IsKind(kind) ? RawVehicle.ReadOwner(kind, name, bytes, expected) : null;
        var key = vehicle?.Key ?? ValidateCompanionOwner(kind, name, bytes, expected);
        ClassicSourceConsists98.RequireArchiveIdentity(owner, key);
        if (kind == "engine" && !files.IsEmpty)
            throw new InvalidDataException("A raw passive Classic Engine must contain only its original config.chump.");
        if (kind != "engine" && (files.IsEmpty || !compressed))
            throw new InvalidDataException($"Classic CDP {kind} requires an LZSS file bank.");
        var input = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase) { [name] = bytes };
        ReadFiles(files, "", input, budget, cancellation);
        CheckFileDirectoryCollisions(input);
        if (vehicle is not null) batch.AddVehicleSource(new(vehicle, input, downloadStationId));
        else batch.AddPrepared(ConvertCompanionOwner(kind, input, key, downloadStationId, cancellation));""")

edit("PreparedPassiveEngine98.cs", """        byte[] bytes = PreparedElectricVehicle98.ReadMember(directory, row, "engine", "config.chump", 1024 * 1024);
        var config = new SurveyorNativeConfig(bytes);""", """        byte[] bytes = PreparedElectricVehicle98.ReadMember(directory, row, "engine", "config.chump", 1024 * 1024);
        return ReadOriginal(bytes, requested, provider, diesel);
    }

    internal static EngineData ReadOriginal(byte[] bytes, SurveyorNativeKuid requested, SurveyorNativeKuid provider,
        bool diesel = false)
    {
        var config = new SurveyorNativeConfig(bytes);""")

edit("ClassicSourceSceneryMaterials98.cs", """    private (int MaterialIndex, string Name) AddMaterial(ReadOnlySpan<byte> material, string meshRelativePath,
        bool allowLighting, bool allowFinishes, bool plainTrackside = false)""",
    """    internal (int MaterialIndex, string Name, object Terms) AddVehicle(ReadOnlySpan<byte> material, string meshRelativePath)
    {
        object? terms = null;
        var result = AddMaterial(material, meshRelativePath, allowLighting: true, allowFinishes: false,
            recordVehicleTerms: value => terms = value);
        return (result.MaterialIndex, result.Name, terms!);
    }

    private (int MaterialIndex, string Name) AddMaterial(ReadOnlySpan<byte> material, string meshRelativePath,
        bool allowLighting, bool allowFinishes, bool plainTrackside = false, Action<object>? recordVehicleTerms = null)""")

edit("ClassicSourceSceneryMaterials98.cs", """        string path = reference is null ? "" : ResolveTexture(reference, meshRelativePath);
        return RowsFor(new(name, PrepareTexture(path), color, sided != 0, authoredLighting, null));""",
    """        string path = reference is null ? "" : ResolveTexture(reference, meshRelativePath);
        recordVehicleTerms?.Invoke(new
        {
            ambient = new[] { ambient.X, ambient.Y, ambient.Z },
            diffuse = new[] { diffuse.X, diffuse.Y, diffuse.Z },
            specular = new[] { specular.X, specular.Y, specular.Z },
            emissive = new[] { emissive.X, emissive.Y, emissive.Z },
            shininess, opacity,
        });
        return RowsFor(new(name, PrepareTexture(path), color, sided != 0, authoredLighting, null));""")
