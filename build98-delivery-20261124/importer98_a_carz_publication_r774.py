"""Publish exact linked moving Carz source owners and reusable model libraries."""

add("ClassicCarzPortable98.cs")

edit("ClassicSourceImports98.cs", '''using ModelLibrary = TrainzLab.Assets.ClassicSourceGroundTextures98.ModelLibrary98;
''', '''using ModelLibrary = TrainzLab.Assets.ClassicSourceGroundTextures98.ModelLibrary98;
using Carz = TrainzLab.Assets.ClassicSourceGroundTextures98.ClassicCarzAssetBinding98;
using CarzPortable = TrainzLab.Assets.ClassicSourceGroundTextures98.CarzPortable98;
''')

edit("ClassicSourceImports98.cs", '''            if (kind == ClassicSourceGroundTextures98.DriverMesh.Kind && ModelLibrary.IsPassiveMesh(configName, bytes))
''', '''            if (kind == "scenery" && CarzPortable.IsLinkedCar(configName, bytes)) return CarzPortable.Kind;
            if (kind == ClassicSourceGroundTextures98.DriverMesh.Kind && ModelLibrary.IsPassiveMesh(configName, bytes))
''')

edit("ClassicSourceImports98.cs", '''            ModelLibrary.Kind => ModelLibrary.ReadOwner(configName, config, expected).Key,
''', '''            ModelLibrary.Kind => ModelLibrary.ReadOwner(configName, config, expected).Key,
            CarzPortable.Kind => CarzPortable.Key(configName, config, expected),
''')

edit("ClassicSourceImports98.cs", '''        private readonly Dictionary<SurveyorNativeKuid, (RawScenery.Owner Owner, Dictionary<string, byte[]> Files,
            string? DownloadStationId)> linkedScenery = [];
''', '''        private sealed record LinkedScenery(SurveyorNativeKuid Request, string[] Dependencies,
            Dictionary<string, byte[]> Files, string? DownloadStationId, Carz.Owner? MovingOwner);
        private readonly Dictionary<SurveyorNativeKuid, LinkedScenery> linkedScenery = [];
''')

edit("ClassicSourceImports98.cs", '''            if (scenery?.MeshLibrary98 is not null)
            {
                if (keys.Contains(key) || vehicleSources.ContainsKey(key) ||
                    keys.Count + vehicleSources.Count + linkedScenery.Count >= MaximumAssets ||
                    !linkedScenery.TryAdd(key, (scenery, files, downloadStationId)))
''', '''            var moving = kind == CarzPortable.Kind ? Carz.ReadOwner(files, key) : null;
            if ((moving?.LibraryRequest ?? scenery?.MeshLibrary98) is { } request)
            {
                string[] dependencies = scenery?.Dependencies ?? [request.ToString()];
                if (keys.Contains(key) || vehicleSources.ContainsKey(key) ||
                    keys.Count + vehicleSources.Count + linkedScenery.Count >= MaximumAssets ||
                    !linkedScenery.TryAdd(key, new(request, dependencies, files, downloadStationId, moving)))
''')

edit("ClassicSourceImports98.cs", '''            var groups = linkedScenery.Values.GroupBy(source => ModelLibrary.Resolve(source.Owner.MeshLibrary98!.Value, available)).ToArray();
            linkedScenery.Clear();
            foreach (var group in groups)
            {
                var files = installed.TryGetValue(group.Key, out var published) ?
                    AssetLoader.ReadClassicLibrary98(userData, group.Key, published, cancellation) : modelLibraries[group.Key];
                foreach (var source in group)
                    AddPrepared(RawScenery.Convert(source.Files, source.Owner.Key, source.DownloadStationId,
                        cancellation, (group.Key, files)));
            }
''', '''            var groups = linkedScenery.GroupBy(pair => ModelLibrary.Resolve(pair.Value.Request, available)).ToArray();
            linkedScenery.Clear();
            foreach (var group in groups)
            {
                var files = installed.TryGetValue(group.Key, out var published) ?
                    AssetLoader.ReadClassicLibrary98(userData, group.Key, published, cancellation) : modelLibraries[group.Key];
                Carz.Library? movingLibrary = null;
                foreach (var (key, source) in group)
                {
                    if (source.MovingOwner is { } moving)
                    {
                        movingLibrary ??= new(files, group.Key, cancellation);
                        AddPrepared(CarzPortable.Prepare(movingLibrary.Bind(moving), source.Files, source.DownloadStationId, cancellation));
                    }
                    else AddPrepared(RawScenery.Convert(source.Files, key, source.DownloadStationId,
                        cancellation, (group.Key, files)));
                }
            }
''')

edit("ClassicSourceImports98.cs", '''            foreach (var source in linkedScenery.Values)
                available.UnionWith(source.Owner.Dependencies.Select(AssetLoader.ImportedContentKey98));
''', '''            foreach (var source in linkedScenery.Values)
                available.UnionWith(source.Dependencies.Select(AssetLoader.ImportedContentKey98));
''')

edit("ClassicModelLibrary98.cs", '''        string root = Path.Combine(userData, "local");
        string original = PortablePath98(root, PortableOriginalFolder98(key));
''', '''        return ReadClassicLibraryMembers98(Path.Combine(userData, "local"), key,
            row["name"]!.GetValue<string>(), row["dependencies"]!.AsArray().Select(value => value!.GetValue<string>()), cancellation);
    }

    private static Dictionary<string, byte[]> ReadClassicLibraryMembers98(string root, SurveyorNativeKuid key,
        string name, IEnumerable<string> dependencies, CancellationToken cancellation)
    {
        string original = PortablePath98(root, PortableOriginalFolder98(key));
''')

edit("ClassicModelLibrary98.cs", '''        var files = ClassicSourceGroundTextures98.ModelLibrary98.InstalledMembers(original, converted, key,
            row["name"]!.GetValue<string>(), row["dependencies"]!.AsArray().Select(value => value!.GetValue<string>()));
''', '''        var files = ClassicSourceGroundTextures98.ModelLibrary98.InstalledMembers(original, converted, key, name, dependencies);
''')

edit("LocalKuidAddons98.cs", '''using TrainzLab.Engine.Surveyor.Native;
''', '''using TrainzLab.Engine.Surveyor.Native;
using Carz = TrainzLab.Assets.ClassicSourceGroundTextures98.ClassicCarzAssetBinding98;
using CarzPortable = TrainzLab.Assets.ClassicSourceGroundTextures98.CarzPortable98;
''')

edit("LocalKuidAddons98.cs", '''    internal readonly Dictionary<SurveyorNativeKuid, SurveyorGlobalPalette97f10.Entry> Scenery = new();
''', '''    internal readonly Dictionary<SurveyorNativeKuid, SurveyorGlobalPalette97f10.Entry> Scenery = new();
    internal readonly Dictionary<SurveyorNativeKuid, Carz.Binding> Carz98 = new();
''')

edit("LocalKuidAddons98.cs", '''            foreach (var row in store.RootElement.GetProperty("assets").EnumerateArray())
''', '''            var localRows = store.RootElement.GetProperty("assets");
            var carzLibraries = new Dictionary<SurveyorNativeKuid, Carz.Library>();
            foreach (var row in localRows.EnumerateArray())
''')

edit("LocalKuidAddons98.cs", '''                    if (kind == "consist")
''', '''                    if (kind == CarzPortable.Kind)
                    {
                        var dependencies = row.GetProperty("dependencies").EnumerateArray()
                            .Select(reference => PortableKey98(reference.GetString()));
                        var source = CarzPortable.ReadInstalled(PortablePath98(root, PortableOriginalFolder98(key)), folder,
                            key, PreparedLocalVehicleStore98.Text(row, "name"), dependencies);
                        if (!carzLibraries.TryGetValue(source.Provider, out var library))
                        {
                            var provider = localRows.EnumerateArray().SingleOrDefault(item =>
                                item.TryGetProperty("kind", out var providerKind) &&
                                providerKind.GetString() == ClassicSourceGroundTextures98.ModelLibrary98.Kind &&
                                ImportedContentKey98(item) == source.Provider);
                            if (provider.ValueKind == JsonValueKind.Undefined)
                                throw new InvalidDataException("Moving Carz is missing its exact installed library: " + source.Provider);
                            var original = ReadClassicLibraryMembers98(root, source.Provider,
                                PreparedLocalVehicleStore98.Text(provider, "name"),
                                provider.GetProperty("dependencies").EnumerateArray().Select(reference => reference.GetString()!),
                                CancellationToken.None);
                            library = new(original, source.Provider);
                            carzLibraries.Add(source.Provider, library);
                        }
                        loaded.Carz98.Add(key, CarzPortable.BindInstalled(source, library));
                    }
                    else if (kind == "consist")
''')

edit("LocalKuidPackages98.cs", '''            foreach (var row in incoming)
            {
                string converted = PortablePath98(scratch, row.Converted);
                if (row.Kind == "consist")
''', '''            var carzLibraries = new Dictionary<SurveyorNativeKuid, ClassicSourceGroundTextures98.ClassicCarzAssetBinding98.Library>();
            foreach (var row in incoming)
            {
                string converted = PortablePath98(scratch, row.Converted);
                if (row.Kind == ClassicSourceGroundTextures98.CarzPortable98.Kind)
                {
                    var carz = ClassicSourceGroundTextures98.CarzPortable98.ReadInstalled(
                        PortablePath98(scratch, row.Original), converted, row.Key,
                        row.IndexRow["name"]!.GetValue<string>(), row.Dependencies);
                    if (!carzLibraries.TryGetValue(carz.Provider, out var library))
                    {
                        var selected = incoming.SingleOrDefault(item => item.Key == carz.Provider &&
                            item.Kind == ClassicSourceGroundTextures98.ModelLibrary98.Kind);
                        var published = index["assets"]!.AsArray().OfType<JsonObject>().SingleOrDefault(item =>
                            item["kind"]?.GetValue<string>() == ClassicSourceGroundTextures98.ModelLibrary98.Kind &&
                            PortableKey98(item["user"]!.GetValue<int>(), item["content"]!.GetValue<uint>(),
                                item["version"]!.GetValue<uint>()) == carz.Provider);
                        Dictionary<string, byte[]> original;
                        if (published is not null)
                            original = ReadClassicLibraryMembers98(local, carz.Provider, published["name"]!.GetValue<string>(),
                                published["dependencies"]!.AsArray().Select(value => value!.GetValue<string>()), CancellationToken.None);
                        else if (selected is not null)
                            original = ReadClassicLibraryMembers98(scratch, selected.Key, selected.IndexRow["name"]!.GetValue<string>(),
                                selected.Dependencies.Select(reference => reference.ToString()), CancellationToken.None);
                        else throw new PortableDependencyUnavailable98($"{row.Key} requires exact Carz library {carz.Provider}.");
                        library = new(original, carz.Provider);
                        carzLibraries.Add(carz.Provider, library);
                    }
                    _ = ClassicSourceGroundTextures98.CarzPortable98.BindInstalled(carz, library);
                    continue;
                }
                if (row.Kind == "consist")
''')

edit("LocalKuidPackages98.cs", '''                    ClassicSourceGroundTextures98.DriverMesh.Kind or ClassicSourceGroundTextures98.ModelLibrary98.Kind) ||
                stockDonor''', '''                    ClassicSourceGroundTextures98.DriverMesh.Kind or ClassicSourceGroundTextures98.ModelLibrary98.Kind or
                    ClassicSourceGroundTextures98.CarzPortable98.Kind) ||
                stockDonor''')

edit("LocalKuidPackages98.cs", '''                                ClassicSourceGroundTextures98.ModelLibrary98.Kind) && member == "meshes.bin" ||
''', '''                                ClassicSourceGroundTextures98.ModelLibrary98.Kind or ClassicSourceGroundTextures98.CarzPortable98.Kind) && member == "meshes.bin" ||
''')

edit("LocalKuidPackages98.cs", '''                    ClassicSourceGroundTextures98.ModelLibrary98.Kind) &&
                    !exactNames.Contains(asset.Converted + "/meshes.bin") ||
''', '''                    ClassicSourceGroundTextures98.ModelLibrary98.Kind or ClassicSourceGroundTextures98.CarzPortable98.Kind) &&
                    !exactNames.Contains(asset.Converted + "/meshes.bin") ||
''')

edit("ImportedContentInventory98.cs", '''                    ClassicSourceGroundTextures98.DriverMesh.Kind or ClassicSourceGroundTextures98.ModelLibrary98.Kind)) return;
''', '''                    ClassicSourceGroundTextures98.DriverMesh.Kind or ClassicSourceGroundTextures98.ModelLibrary98.Kind or
                    ClassicSourceGroundTextures98.CarzPortable98.Kind)) return;
''')

edit("ImportedContentInventory98.cs", '''                if (kind == ClassicSourceGroundTextures98.ModelLibrary98.Kind)
''', '''                if (kind == ClassicSourceGroundTextures98.CarzPortable98.Kind)
                {
                    var source = ClassicSourceGroundTextures98.CarzPortable98.ReadInstalled(original, converted, key,
                        Text(entry, "name"), refs.Keys);
                    SurveyorNativeConfig? metadata = null;
                    if (File.Exists(config)) TryRead(() => metadata = new(PreparedLocalVehicleStore98.Read(config, 1024 * 1024)));
                    items.Add(key, new(key, source.Owner.Name, kind, checked(TreeSize(original) + TreeSize(converted)),
                        Thumbnail(original, metadata), null, refs)
                    {
                        Description = metadata is null ? "" : Description(metadata),
                        Author = Creator98(metadata), InstalledUtc = File.GetCreationTimeUtc(converted)
                    });
                    return;
                }
                if (kind == ClassicSourceGroundTextures98.ModelLibrary98.Kind)
''')
