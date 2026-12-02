"""Admit the authored default Classic cab control branch and its original slots."""

add("PreparedElectricCabControls98.cs")

edit("PreparedElectricVehicle98.cs",
    '''    internal static CabCatalogue Cab(string directory, JsonElement row, SurveyorNativeConfig body, int meshBase,
        List<MeshData> meshes)''',
    '''    internal static CabCatalogue Cab(string directory, JsonElement row, SurveyorNativeConfig body, int meshBase,
        List<MeshData> meshes, out (CabControlSources.Interior Source, string Digest)? controls)''')

edit("PreparedElectricVehicle98.cs",
    '''        if (PreparedLocalVehicleStore98.Hash(ReadMember(directory, row, "interior", member, 64 * 1024 * 1024)) !=
            PreparedLocalVehicleStore98.Text(description, "sourceMeshSha256"))''',
    '''        byte[] originalShell = ReadMember(directory, row, "interior", member, 64 * 1024 * 1024);
        if (PreparedLocalVehicleStore98.Hash(originalShell) != PreparedLocalVehicleStore98.Text(description, "sourceMeshSha256"))''')

edit("PreparedElectricVehicle98.cs",
    '''            vertices += meshes[mesh].Vertices.Length / MeshData.VertexStrideFloats;
            triangles += meshes[mesh].TriangleCount;
        }
        if (parts.Count == 0) throw new InvalidDataException("The prepared cab has no drawable parts.");''',
    '''        }
        controls = PreparedElectricCabControls98.Read(directory, row, config, resource, originalShell, member, parts, meshes, meshBase);
        foreach (var part in parts)
        {
            var model = meshes[part.MeshId - meshBase];
            vertices += model.VertexCount;
            triangles += model.TriangleCount;
        }
        if (parts.Count == 0) throw new InvalidDataException("The prepared cab has no drawable parts.");''')

edit("PreparedLocalVehicles98.cs",
    '''    internal (CabControlSources.Interior Source, string Digest)? ClassicSteamCab98 { get; init; }''',
    '''    internal (CabControlSources.Interior Source, string Digest)? ClassicSteamCab98 { get; init; }
    internal (CabControlSources.Interior Source, string Digest)? ClassicElectricCab98 { get; init; }''')

edit("PreparedLocalVehicles98.cs",
    '''            Interior = electric ? PreparedElectricVehicle98.Cab(directory, row, config, meshBase, meshes) : null,''',
    '''            Interior = electricCab,
            ClassicElectricCab98 = electricCabControls,''')

edit("PreparedLocalVehicles98.cs",
    '''        return new(resource, manifestSha256, template, donor, new(key, occurrences, bogies) { InstanceCargo = cargo.AsReadOnly() },''',
    '''        (CabControlSources.Interior Source, string Digest)? electricCabControls = null;
        var electricCab = electric ? PreparedElectricVehicle98.Cab(directory, row, config, meshBase, meshes, out electricCabControls) : null;
        return new(resource, manifestSha256, template, donor, new(key, occurrences, bogies) { InstanceCargo = cargo.AsReadOnly() },''')

edit("TrainSim.NativeCabControls.cs",
    '''    private readonly Dictionary<string, (CabControlSources.Interior Source, string Digest)> classicSteamCabs98 =''',
    '''    private readonly Dictionary<string, (CabControlSources.Interior Source, string Digest)> classicPreparedCabs98 =''')

edit("TrainSim.NativeCabControls.cs",
    '''        classicSteamCabs98.Clear();
        foreach (var vehicle in assets.PreparedVehicles98)
            if (vehicle.ClassicSteamCab98 is { } cab) classicSteamCabs98.Add(vehicle.Template.Kuid, cab);''',
    '''        classicPreparedCabs98.Clear();
        foreach (var vehicle in assets.PreparedVehicles98)
            if ((vehicle.ClassicSteamCab98 ?? vehicle.ClassicElectricCab98) is { } cab)
                classicPreparedCabs98.Add(vehicle.Template.Kuid, cab);''')

edit("TrainSim.NativeCabControls.cs",
    '''        if (classicSteamCabs98.TryGetValue(car.Spec.Traincar, out var local))''',
    '''        if (classicPreparedCabs98.TryGetValue(car.Spec.Traincar, out var local))''')

edit("TrainSim.NativeCabControls.cs",
    '''            if (prepared?.ClassicSteamCab98 is { } local)''',
    '''            if ((prepared?.ClassicSteamCab98 ?? prepared?.ClassicElectricCab98) is { } local)''')

edit("TrainzLabWindow.CabControls.cs",
    '''                        DebugLog.Add(DebugSeverity.Info, "cab-sound", "Classic cab control sound source unavailable: " + owner.Source.Kuid);
                }
                else
                {
                    _cabSoundSources??=new''',
    '''                        DebugLog.Add(DebugSeverity.Info, "cab-sound", "Classic cab control sound source unavailable: " + owner.Source.Kuid);
                }
                else if (_scene?.Assets.PreparedVehicles98.Any(vehicle =>
                    vehicle.Template.Kuid == owner.Vehicle.Spec.Traincar && vehicle.ClassicElectricCab98 is not null) != true)
                {
                    _cabSoundSources??=new''')

edit("PreparedClassicSteamCab98.cs",
    '''        byte[] table = Read(sound + "cabin.txt", 128 * 1024);
        var audioRows = new List<CabSoundSources.Row>();''',
    '''        var audio = ReadClassicCabAudio98(provider, interior, configHash, sound,
            member => files.TryGetProperty(member, out var hash) ? hash.GetString() : null, Read);
        return new(cab, attachment, mounted, controlsMetadata.Sha256, meshes, materials, newImages, audio);
    }

    private static PreparedClassicCabAudio98 ReadClassicCabAudio98(SurveyorNativeKuid provider, string interior,
        string configHash, string sound, Func<string, string?> pin, Func<string, int, byte[]> read)
    {
        byte[] table = read(sound + "cabin.txt", 128 * 1024);
        var audioRows = new List<CabSoundSources.Row>();''')

edit("PreparedClassicSteamCab98.cs",
    '''            if (!tokens[2].EndsWith(".wav", StringComparison.OrdinalIgnoreCase) ||
                !files.TryGetProperty(member, out var hash))''',
    '''            string? hash = pin(member);
            if (!tokens[2].EndsWith(".wav", StringComparison.OrdinalIgnoreCase) || hash is null)''')

edit("PreparedClassicSteamCab98.cs",
    '''            waves.Add(id, Read(member, 16 * 1024 * 1024));
            samples.Add(id, new(id, false, member, hash.GetString()));
        }
        var audio = new PreparedClassicCabAudio98(new(interior, configHash, audioRows, samples),
            PreparedLocalVehicleStore98.Hash(table), waves);
        return new(cab, attachment, mounted, controlsMetadata.Sha256, meshes, materials, newImages, audio);''',
    '''            waves.Add(id, read(member, 16 * 1024 * 1024));
            samples.Add(id, new(id, false, member, hash));
        }
        return new(new(interior, configHash, audioRows, samples), PreparedLocalVehicleStore98.Hash(table), waves);''')

edit("PreparedLocalVehicles98.cs",
    '''    internal (CabControlSources.Interior Source, string Digest)? ClassicElectricCab98 { get; init; }''',
    '''    internal (CabControlSources.Interior Source, string Digest)? ClassicElectricCab98 { get; init; }
    internal PreparedClassicCabAudio98? ClassicElectricCabAudio98 { get; init; }''')

edit("PreparedLocalVehicles98.cs",
    '''            ClassicElectricCab98 = electricCabControls,''',
    '''            ClassicElectricCab98 = electricCabControls,
            ClassicElectricCabAudio98 = electricCabControls is { } controls
                ? ReadClassicElectricCabAudio98(directory, row, controls.Source) : null,''')

edit("PreparedClassicSteamCab98.cs",
    '''    private static PreparedClassicCabAudio98 ReadClassicCabAudio98(SurveyorNativeKuid provider, string interior,''',
    '''    private static PreparedClassicCabAudio98? ReadClassicElectricCabAudio98(string directory, JsonElement row,
        CabControlSources.Interior controls)
    {
        var original = row.GetProperty("sources").GetProperty("interior");
        var members = original.GetProperty("members");
        const string sound = "sound/";
        if (!members.TryGetProperty(sound + "cabin.txt", out _)) return null;
        var provider = PreparedLocalVehicleStore98.Kuid(original.GetProperty("kuid"));
        return ReadClassicCabAudio98(provider, controls.Kuid, controls.ConfigSha256, sound,
            member => members.TryGetProperty(member, out var hash) ? PreparedLocalVehicleStore98.Text(hash, "sha256") : null,
            (member, maximum) => PreparedElectricVehicle98.ReadMember(directory, row, "interior", member, maximum));
    }

    private static PreparedClassicCabAudio98 ReadClassicCabAudio98(SurveyorNativeKuid provider, string interior,''')

edit("TrainzLabWindow.CabControls.cs",
    '''                    vehicle.Template.Kuid == owner.Vehicle.Spec.Traincar && vehicle.ClassicSteamCab98 is not null) is { } localCab)
                {
                    if (localCab.ClassicSteamCabAudio98 is { } prepared)''',
    '''                    vehicle.Template.Kuid == owner.Vehicle.Spec.Traincar &&
                    (vehicle.ClassicSteamCab98 is not null || vehicle.ClassicElectricCab98 is not null)) is { } localCab)
                {
                    if ((localCab.ClassicSteamCabAudio98 ?? localCab.ClassicElectricCabAudio98) is { } prepared)''')

edit("TrainzLabWindow.CabControls.cs",
    '''                else if (_scene?.Assets.PreparedVehicles98.Any(vehicle =>
                    vehicle.Template.Kuid == owner.Vehicle.Spec.Traincar && vehicle.ClassicElectricCab98 is not null) != true)
                {''',
    '''                else
                {''')
