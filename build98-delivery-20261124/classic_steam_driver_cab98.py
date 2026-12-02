"""Bind the independently prepared Classic interior to the matching steam locomotive."""

add("PreparedClassicSteamCab98.cs")

edit("CabCatalogue.cs", '''        JsonElement root = doc.RootElement;
        string schema = root.TryGetProperty("schema", out JsonElement s)
            ? s.GetString() ?? "" : "";
        if (schema != Schema)
            throw new InvalidDataException(
                $"{path}: schema '{schema}', expected '{Schema}'");
        JsonElement asset = root.GetProperty("asset");
        string catalogDirectory=Path.GetFullPath(Path.Combine(Path.GetDirectoryName(path)!,"..",".."));
        var sourceControls = (catalogue?.Value ?? CabControlSources.Load(catalogDirectory))
            .Interiors[asset.GetProperty("kuid").GetString()!];
        JsonElement cam = root.GetProperty("camera");''', '''        JsonElement root = doc.RootElement;
        ValidateCatalogueSchema98(root, path);
        string catalogDirectory=Path.GetFullPath(Path.Combine(Path.GetDirectoryName(path)!,"..",".."));
        var sourceControls = (catalogue?.Value ?? CabControlSources.Load(catalogDirectory))
            .Interiors[root.GetProperty("asset").GetProperty("kuid").GetString()!];
        return ReadCatalogue98(root, sourceControls, 0, path);
    }

    internal static CabCatalogue ReadPrepared98(JsonElement root, CabControlSources.Interior controls, int meshBase)
    {
        ValidateCatalogueSchema98(root, controls.Kuid);
        return ReadCatalogue98(root, controls, meshBase, controls.Kuid);
    }

    private static void ValidateCatalogueSchema98(JsonElement root, string path)
    {
        string schema = root.TryGetProperty("schema", out JsonElement s) ? s.GetString() ?? "" : "";
        if (schema != Schema) throw new InvalidDataException($"{path}: schema '{schema}', expected '{Schema}'");
    }

    private static CabCatalogue ReadCatalogue98(JsonElement root, CabControlSources.Interior sourceControls, int meshBase, string path)
    {
        JsonElement asset = root.GetProperty("asset");
        JsonElement cam = root.GetProperty("camera");''')

edit("CabCatalogue.cs", '''                MeshId = p.GetProperty("meshId").GetInt32(),''',
     '''                MeshId = checked(meshBase + p.GetProperty("meshId").GetInt32()),''')

edit("CabControlSources.cs", "    public static CabControlSources Load(string catalogDirectory)", '''    internal static CabControlSources ReadPrepared98(byte[] bytes, string directory) =>
        new(bytes, Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant(), directory);

    public static CabControlSources Load(string catalogDirectory)''')

edit("PreparedLocalVehicles98.cs", '''    internal CabControlSources.Interior? GarrattCabSource98 { get; init; }''',
     '''    internal CabControlSources.Interior? GarrattCabSource98 { get; init; }
    internal (CabControlSources.Interior Source, string Digest)? ClassicSteamCab98 { get; init; }
    internal PreparedClassicCabAudio98? ClassicSteamCabAudio98 { get; init; }''')

edit("PreparedLocalVehicles98.cs", '''                if (preparedDirectory is not null && Directory.Exists(Path.Combine(directory, "cab-sidecar")) && cab is null)''',
     '''                var steamCab = schema == PreparedClassicSteamComponent98.VehicleSchema ?
                    ReadClassicSteamCab98(directory, row, key, meshes.Count + localMeshes.Count,
                        materials.Count + localMaterials.Count, textures, localImages) : null;
                if (preparedDirectory is not null && Directory.Exists(Path.Combine(directory, "cab-sidecar")) &&
                    cab is null && steamCab is null)''')

edit("PreparedLocalVehicles98.cs", '''                occupied.Add(key);
                vehicles.Add(vehicle);''', '''                if (steamCab is not null)
                {
                    meshes.AddRange(steamCab.Meshes);
                    materials.AddRange(steamCab.Materials);
                    foreach (var (path, image) in steamCab.Textures) textures.Add(path, image);
                    vehicle = vehicle with { Interior = steamCab.Interior, RenderAttachment = steamCab.Mount,
                        ClassicSteamCab98 = (steamCab.Controls, steamCab.ControlsSha256), ClassicSteamCabAudio98 = steamCab.Audio };
                }
                occupied.Add(key);
                vehicles.Add(vehicle);''')

edit("TrainSim.NativeCabControls.cs", '''    private CabControlSources.Interior? garrattCabSource98;''',
     '''    private CabControlSources.Interior? garrattCabSource98;
    private readonly Dictionary<string, (CabControlSources.Interior Source, string Digest)> classicSteamCabs98 =
        new(StringComparer.Ordinal);''')

edit("TrainSim.NativeCabControls.cs", '''        garrattCabSource98=assets.PreparedVehicles98.Select(vehicle => vehicle.GarrattCabSource98).OfType<CabControlSources.Interior>().SingleOrDefault();''',
     '''        garrattCabSource98=assets.PreparedVehicles98.Select(vehicle => vehicle.GarrattCabSource98).OfType<CabControlSources.Interior>().SingleOrDefault();
        classicSteamCabs98.Clear();
        foreach (var vehicle in assets.PreparedVehicles98)
            if (vehicle.ClassicSteamCab98 is { } cab) classicSteamCabs98.Add(vehicle.Template.Kuid, cab);''')

edit("TrainSim.NativeCabControls.cs", '''        string? interior=cabControlAttachments.InteriorFor(car.Spec.Traincar);''',
     '''        if (classicSteamCabs98.TryGetValue(car.Spec.Traincar, out var local))
        {
            owner = new(car, local.Source, local.Digest);
            cabControlOwners.Add(car, owner);
            return owner;
        }
        string? interior=cabControlAttachments.InteriorFor(car.Spec.Traincar);''')

edit("TrainSim.NativeCabControls.cs", '''            string? kuid=attachments.InteriorFor(car.Spec.Traincar);''',
     '''            var prepared = assets.PreparedVehicles98.SingleOrDefault(vehicle => vehicle.Template.Kuid == car.Spec.Traincar);
            if (prepared?.ClassicSteamCab98 is { } local)
            {
                new CabControlRuntime(car, local.Source, local.Digest).Validate(row);
                continue;
            }
            string? kuid=attachments.InteriorFor(car.Spec.Traincar);''')

edit("PortablePreparedTraincar98.cs", '''            "cab-sidecar/cab.json" or "cab-sidecar/meshes.bin" ||''',
     '''            "cab-sidecar/cab.json" or "cab-sidecar/meshes.bin" or "cab-sidecar/cab_catalogue.json" or
            "cab-sidecar/cab_control_sources.json" or "cab-sidecar/cab_materials.json" or
            "cab-sidecar/bump_tangents.bin" ||''')

edit("OriginalCabSoundPlayer.cs", '''    {
        this.audio=audio;this.owner=owner;this.eligible=eligible;SourceSha256=sources.Sha256;
        source=sources.Interiors.TryGetValue(owner.Source.Kuid,out var interior)?interior:
            throw new InvalidDataException("Original cab has no local sound table.");
        if(source.ConfigSha256!=owner.Source.ConfigSha256)
            throw new InvalidDataException("Cab control and sound tables differ in original interior identity.");
        foreach(var sample in source.Samples.Values)
            if(sample.Missing)audio.OriginalSampleMissing(sample.Id);
            else audio.RegisterOriginalSample(sample.Id,sample.Path!,sample.Sha256!);
        owner.SoundRequested+=Apply;
    }''', '''        : this(audio, sources.Interiors.TryGetValue(owner.Source.Kuid, out var interior) ? interior :
            throw new InvalidDataException("Original cab has no local sound table."), sources.Sha256, owner, eligible, null) { }

    internal OriginalCabSoundPlayer(AudioEngine audio, PreparedClassicCabAudio98 prepared,
        CabControlRuntime owner, Func<bool> eligible)
        : this(audio, prepared.Source, prepared.Digest, owner, eligible, prepared.Waves) { }

    private OriginalCabSoundPlayer(AudioEngine audio, CabSoundSources.Interior source, string digest,
        CabControlRuntime owner, Func<bool> eligible, IReadOnlyDictionary<string, byte[]>? localWaves)
    {
        this.audio=audio; this.owner=owner; this.eligible=eligible; SourceSha256=digest;
        this.source=source;
        if(source.Kuid != owner.Source.Kuid || source.ConfigSha256!=owner.Source.ConfigSha256)
            throw new InvalidDataException("Cab control and sound tables differ in original interior identity.");
        if (localWaves is not null) audio.BindPreparedClassicCabAudio98(localWaves);
        foreach(var sample in source.Samples.Values)
            if(sample.Missing)audio.OriginalSampleMissing(sample.Id);
            else if (localWaves is null) audio.RegisterOriginalSample(sample.Id,sample.Path!,sample.Sha256!);
        owner.SoundRequested+=Apply;
    }''')

edit("PreparedElectricAudio98.cs", "    private void BindPreparedSample98(string voice, byte[] bytes)",
     '''    internal void BindPreparedClassicCabAudio98(IReadOnlyDictionary<string, byte[]> waves)
    {
        foreach (var (voice, bytes) in waves)
        {
            if (_preparedWaves98.TryGetValue(voice, out var previous))
            {
                if (!bytes.AsSpan().SequenceEqual(previous))
                    throw new InvalidDataException("Conflicting Classic cab sample: " + voice);
            }
            else if (_files.ContainsKey(voice) || _gains.ContainsKey(voice) || _logical.ContainsKey(voice))
                throw new InvalidDataException("Classic cab sample conflicts with a registered clip: " + voice);
        }
        foreach (var (voice, bytes) in waves)
            if (!_preparedWaves98.ContainsKey(voice)) BindPreparedSample98(voice, bytes);
    }

    private void BindPreparedSample98(string voice, byte[] bytes)''')

edit("TrainzLabWindow.CabControls.cs", '''                else
                {
                    _cabSoundSources??=new(System.IO.Path.Combine(_options.AssetsDir,"sounds"));''', '''                else if (_scene?.Assets.PreparedVehicles98.SingleOrDefault(vehicle =>
                    vehicle.Template.Kuid == owner.Vehicle.Spec.Traincar && vehicle.ClassicSteamCab98 is not null) is { } localCab)
                {
                    if (localCab.ClassicSteamCabAudio98 is { } prepared)
                        _cabSoundPlayer = new(_audio, prepared, owner, () => world.NativeCabSoundsEligible(owner.Vehicle));
                    else
                        DebugLog.Add(DebugSeverity.Info, "cab-sound", "Classic cab control sound source unavailable: " + owner.Source.Kuid);
                }
                else
                {
                    _cabSoundSources??=new(System.IO.Path.Combine(_options.AssetsDir,"sounds"));''')
