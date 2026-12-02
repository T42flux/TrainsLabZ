"""Admit Classic driver portraits and resolve their exact authored Driver Setup identities."""

add("ClassicDriverCharacters98.cs")

edit("ClassicSourceImports98.cs", '''                kind == ClassicSourceGroundTextures98.HtmlAsset.Kind || RawVehicle.IsKind(kind) ? kind :''',
     '''                kind is ClassicSourceGroundTextures98.HtmlAsset.Kind or ClassicSourceGroundTextures98.DriverCharacter.Kind or
                    ClassicSourceGroundTextures98.DriverMesh.Kind ||
                    RawVehicle.IsKind(kind) ? kind :''')
edit("ClassicSourceImports98.cs", '''            ClassicSourceGroundTextures98.HtmlAsset.Kind => ClassicSourceGroundTextures98.HtmlAsset.ReadOwner(configName, config, expected).Key,''',
     '''            ClassicSourceGroundTextures98.HtmlAsset.Kind => ClassicSourceGroundTextures98.HtmlAsset.ReadOwner(configName, config, expected).Key,
            ClassicSourceGroundTextures98.DriverCharacter.Kind => ClassicSourceGroundTextures98.DriverCharacter.ReadOwner(configName, config, expected).Key,
            ClassicSourceGroundTextures98.DriverMesh.Kind => ClassicSourceGroundTextures98.DriverMesh.ReadOwner(configName, config, expected).Key,''')
edit("ClassicSourceImports98.cs", '''            ClassicSourceGroundTextures98.HtmlAsset.Kind => ClassicSourceGroundTextures98.HtmlAsset.Prepare(files, key, downloadStationId, cancellation),''',
     '''            ClassicSourceGroundTextures98.HtmlAsset.Kind => ClassicSourceGroundTextures98.HtmlAsset.Prepare(files, key, downloadStationId, cancellation),
            ClassicSourceGroundTextures98.DriverCharacter.Kind => ClassicSourceGroundTextures98.DriverCharacter.Prepare(files, key, downloadStationId, cancellation),
            ClassicSourceGroundTextures98.DriverMesh.Kind => ClassicSourceGroundTextures98.DriverMesh.Prepare(files, key, downloadStationId, cancellation),''')

edit("LocalKuidPackages98.cs", '''                var payload = Path.Combine(converted, "asset.json");''',
     '''                if (row.Kind == ClassicSourceGroundTextures98.DriverMesh.Kind)
                {
                    _ = ClassicSourceGroundTextures98.DriverMesh.ReadInstalled(PortablePath98(scratch, row.Original),
                        converted, row.Key, row.IndexRow["name"]!.GetValue<string>(), row.Dependencies.Select(key => key.ToString()));
                    continue;
                }
                if (row.Kind == ClassicSourceGroundTextures98.DriverCharacter.Kind)
                {
                    _ = CheckPortablePng98(Path.Combine(converted, ClassicSourceGroundTextures98.DriverCharacter.PortraitMember));
                    _ = ClassicSourceGroundTextures98.DriverCharacter.ReadInstalled(PortablePath98(scratch, row.Original),
                        converted, row.Key, row.IndexRow["name"]!.GetValue<string>(), row.Dependencies.Select(key => key.ToString()));
                    continue;
                }
                var payload = Path.Combine(converted, "asset.json");''')
edit("LocalKuidPackages98.cs", '''                    ClassicSourceGroundTextures98.HtmlAsset.Kind) ||''',
     '''                    ClassicSourceGroundTextures98.HtmlAsset.Kind or ClassicSourceGroundTextures98.DriverCharacter.Kind or
                    ClassicSourceGroundTextures98.DriverMesh.Kind) ||''')
edit("LocalKuidPackages98.cs", '''                        member is "asset.json" or "meshes.bin");''',
     '''                        owner.Kind == ClassicSourceGroundTextures98.DriverCharacter.Kind
                            ? member is "asset.json" or ClassicSourceGroundTextures98.DriverCharacter.PortraitMember
                            : member == "asset.json" || owner.Kind != ClassicSourceGroundTextures98.DriverMesh.Kind && member == "meshes.bin");''')
edit("LocalKuidPackages98.cs", '''                !consist && asset.Kind is not ("groundtexture" or ClassicSourceGroundTextures98.HtmlAsset.Kind) &&
                    !exactNames.Contains(asset.Converted + "/meshes.bin") ||''',
     '''                !consist && asset.Kind is not ("groundtexture" or ClassicSourceGroundTextures98.HtmlAsset.Kind or
                    ClassicSourceGroundTextures98.DriverCharacter.Kind or ClassicSourceGroundTextures98.DriverMesh.Kind) &&
                    !exactNames.Contains(asset.Converted + "/meshes.bin") ||
                asset.Kind == ClassicSourceGroundTextures98.DriverCharacter.Kind &&
                    !exactNames.Contains(asset.Converted + "/" + ClassicSourceGroundTextures98.DriverCharacter.PortraitMember) ||''')
edit("LocalKuidAddons98.cs", '''                    if (kind is "traincar" or ClassicSourceGroundTextures98.HtmlAsset.Kind) continue;''',
     '''                    if (kind is "traincar" or ClassicSourceGroundTextures98.HtmlAsset.Kind or
                        ClassicSourceGroundTextures98.DriverCharacter.Kind or ClassicSourceGroundTextures98.DriverMesh.Kind) continue;''')
edit("ImportedContentInventory98.cs", '''                    ClassicSourceGroundTextures98.HtmlAsset.Kind)) return;''',
     '''                    ClassicSourceGroundTextures98.HtmlAsset.Kind or ClassicSourceGroundTextures98.DriverCharacter.Kind or
                    ClassicSourceGroundTextures98.DriverMesh.Kind)) return;''')
edit("ImportedContentInventory98.cs", '''                using var asset = JsonDocument.Parse(PreparedLocalVehicleStore98.Read(Path.Combine(converted, "asset.json"), 4 * 1024 * 1024));''',
     '''                if (kind == ClassicSourceGroundTextures98.DriverMesh.Kind)
                {
                    var mesh = ClassicSourceGroundTextures98.DriverMesh.ReadInstalled(original, converted, key,
                        Text(entry, "name"), refs.Keys.Select(reference => reference.ToString()));
                    items.Add(key, new(key, mesh.Name, kind, checked(TreeSize(original) + TreeSize(converted)),
                        Thumbnail(original, null), null, refs) { InstalledUtc = File.GetCreationTimeUtc(converted) });
                    return;
                }
                if (kind == ClassicSourceGroundTextures98.DriverCharacter.Kind)
                {
                    var driver = ClassicSourceGroundTextures98.DriverCharacter.ReadInstalled(original, converted, key,
                        Text(entry, "name"), refs.Keys.Select(reference => reference.ToString()));
                    items.Add(key, new(key, driver.Name, kind, checked(TreeSize(original) + TreeSize(converted)),
                        driver.LocalPortrait, null, refs) { InstalledUtc = File.GetCreationTimeUtc(converted) });
                    return;
                }
                using var asset = JsonDocument.Parse(PreparedLocalVehicleStore98.Read(Path.Combine(converted, "asset.json"), 4 * 1024 * 1024));''')

edit("TrainzLabWindow.SurveyorDriverSetup98.cs", '''        using var source = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(_options.AssetsDir,
            "catalog", "quickdrive_driver_assets.json")));
        var portraits = source.RootElement.GetProperty("drivers").EnumerateArray()
            .OrderBy(row => row.GetProperty("order").GetInt32())
            .Select(row => new DriverSetupPortrait98(row.GetProperty("kuid").GetString()!,
                row.GetProperty("nativeVersion").GetInt32(), row.GetProperty("name").GetString()!,
                row.GetProperty("portrait").GetString()!)).ToArray();''',
     '''        var portraits = TrainzLab.Assets.ClassicSourceGroundTextures98.DriverCharacter.ReadChoices(_options.AssetsDir, _options.StateDir)
            .Select(row => new DriverSetupPortrait98(row.BaseKey, row.Version, row.Name, row.Image)).ToArray();''')
edit("TrainzLabWindow.SurveyorDriverSetup98.cs", '''                int driver = Array.FindIndex(portraits, portrait => portrait.Key == identity);''',
     '''                int version = row["driver"]?["version"]?.GetValue<int>() ?? 0;
                int driver = Array.FindIndex(portraits, portrait => portrait.Key == identity && portrait.Version == version);
                if (driver < 0 && version == 0)
                    driver = Array.FindIndex(portraits, portrait => portrait.Key == identity);''')
edit("TrainzLabWindow.SurveyorDriverRule98.cs", '''        if(_ui is not { } ui||_shellArt.ContainsKey(file))return;
        string path=Path.Combine(_options.AssetsDir,"ui",file);''',
     '''        if(_ui is not { } ui||_shellArt.ContainsKey(file))return;
        if (file.StartsWith(TrainzLab.Assets.ClassicSourceGroundTextures98.DriverCharacter.PortraitPrefix, StringComparison.Ordinal))
        {
            _ = Art(file);
            return;
        }
        string path=Path.Combine(_options.AssetsDir,"ui",file);''')
edit("TrainzLabWindow.Shell.cs", '''    private UiImage? Art(string file)
        => _shellArt.TryGetValue(file, out UiImage? img) ? img : null;''',
     '''    private Dictionary<string, string>? _classicDriverPortraitPaths98;

    private UiImage? Art(string file)
    {
        if (_shellArt.TryGetValue(file, out UiImage? image)) return image;
        if (_ui is not { } ui ||
            !file.StartsWith(TrainzLab.Assets.ClassicSourceGroundTextures98.DriverCharacter.PortraitPrefix, StringComparison.Ordinal))
            return null;
        _classicDriverPortraitPaths98 ??= TrainzLab.Assets.ClassicSourceGroundTextures98.DriverCharacter.ReadLocal(_options.StateDir)
            .ToDictionary(row => row.Image, row => row.LocalPortrait!, StringComparer.Ordinal);
        if (!_classicDriverPortraitPaths98.TryGetValue(file, out string? path)) return null;
        image = ui.Load(path);
        _shellArt.Add(file, image);
        return image;
    }''')

edit("NativeDriverAssignmentOwner.cs", '''    public void BindPool(Dictionary<string,DriverAssignment> pool)''',
     '''    internal void LoadLocalCatalogue98(string? stateDirectory)
    {
        foreach (var row in TrainzLab.Assets.ClassicSourceGroundTextures98.DriverCharacter.ReadLocal(stateDirectory))
            _catalog.TryAdd(row.RuntimeKey, new() { Kuid = row.RuntimeKey, Name = row.Name, Portrait = row.Image });
    }

    internal bool HasDriverAsset98(string key) => _catalog.ContainsKey(key);

    internal string ResolveAuthoredDriver98(JsonElement properties)
    {
        string key = CompiledSessionProperties83.Text(properties, "driver");
        if (CompiledSessionProperties83.Find(properties, "driver") is { ValueKind: JsonValueKind.Object } identity &&
            identity.TryGetProperty("version", out var revision) && revision.TryGetInt32(out int version))
        {
            string exact = FormattableString.Invariant($"{key}:{version}");
            if (_catalog.ContainsKey(exact)) return exact;
        }
        return key;
    }

    public void BindPool(Dictionary<string,DriverAssignment> pool)''')
edit("GslHost.DriverLifecycle.cs", '''        if(_driverLifecycleCatalog is {} path)world.NativeDrivers.LoadCatalog(path);''',
     '''        if (_driverLifecycleCatalog is { } path)
        {
            world.NativeDrivers.LoadCatalog(path);
            if (!ReferenceEquals(_nativeDriverOwner, world.NativeDrivers))
                world.NativeDrivers.LoadLocalCatalogue98(ClassicHtmlStateDirectory98);
        }''')
edit("GslHost.CompiledDriverSetup83.cs", '''                var p=row.Value;string name=CompiledSessionProperties83.Text(p,"name"),kuid=CompiledSessionProperties83.Text(p,"driver");''',
     '''                var p=row.Value;string name=CompiledSessionProperties83.Text(p,"name"),kuid=world.NativeDrivers.ResolveAuthoredDriver98(p);''')
edit("GslHost.CompiledDriverSetup83.cs", '''                    using var catalog=JsonDocument.Parse(File.ReadAllBytes(_driverLifecycleCatalog!));
                    if(catalog.RootElement.GetProperty("drivers").EnumerateArray().Any(d=>d.GetProperty("kuid").GetString()==definition.Kuid))''',
     '''                    if(world.NativeDrivers.HasDriverAsset98(definition.Kuid))''')
