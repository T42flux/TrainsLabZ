"""Prepare exact, dependency-free ordinary rail companions from the selected Classic source group."""

edit("ClassicSourceConsists98.cs", '''                using (var archive = new ZipArchive(file, ZipArchiveMode.Create, leaveOpen: true))
                {
                    Write("package.json", manifest);
                    foreach (var member in members) Write(member.Path, member.Bytes);

                    void Write(string name, byte[] bytes)
                    {
                        cancellation.ThrowIfCancellationRequested();
                        var entry = archive.CreateEntry(name, CompressionLevel.Fastest);
                        entry.LastWriteTime = new DateTimeOffset(1980, 1, 1, 0, 0, 0, TimeSpan.Zero);
                        using var output = entry.Open();
                        output.Write(bytes);
                    }
                }''', '''                WritePreparedMembers(file, manifest, members, cancellation);''')

edit("ClassicSourceConsists98.cs", '''        finally { File.Delete(scratch); }
    }
''', '''        finally { File.Delete(scratch); }
    }

    internal static void WritePreparedMembers(Stream target, byte[] manifest,
        IEnumerable<Member> members, CancellationToken cancellation)
    {
        if (manifest.Length > 4 * MaximumConfigBytes)
            throw new InvalidDataException("Classic source package manifest exceeds 4 MiB.");
        using var archive = new ZipArchive(target, ZipArchiveMode.Create, leaveOpen: true);
        Write("package.json", manifest);
        foreach (var member in members) Write(member.Path, member.Bytes);

        void Write(string name, byte[] bytes)
        {
            cancellation.ThrowIfCancellationRequested();
            var entry = archive.CreateEntry(name, CompressionLevel.Fastest);
            entry.LastWriteTime = new DateTimeOffset(1980, 1, 1, 0, 0, 0, TimeSpan.Zero);
            using var output = entry.Open();
            output.Write(bytes);
        }
    }
''')

edit("ClassicSourceImports98.cs", '''        private readonly Dictionary<string, Dictionary<string, byte[]>> routePaint = new(StringComparer.Ordinal);''', '''        private readonly Dictionary<string, Dictionary<string, byte[]>> routePaint = new(StringComparer.Ordinal);
        private readonly HashSet<string> routeSplineMembers = new(StringComparer.Ordinal);''')

edit("ClassicSourceImports98.cs", '''                if (path == "package.json") continue;
                bool texture = row.Kind == "traincar"''', '''                if (path == "package.json") continue;
                if (row.Kind == "track") routeSplineMembers.Add(path);
                bool texture = row.Kind == "traincar"''')

edit("ClassicSourceImports98.cs", '''            byte[] manifest = JsonSerializer.SerializeToUtf8Bytes(new
            {
                schema = "trainzlab-prepared-kuid/1",
                assets = rows.OrderBy''', '''            byte[] manifest = SourceManifest(rows, ordered);
            ClassicSourceConsists98.QueuePreparedMembers(userData, "classic-source-", manifest, ordered, cancellation);
        }

        private static byte[] SourceManifest(IEnumerable<ClassicSourceGroundTextures98.Registration> rows,
            IEnumerable<ClassicSourceConsists98.Member> ordered) => JsonSerializer.SerializeToUtf8Bytes(new
            {
                schema = "trainzlab-prepared-kuid/1",
                assets = rows.OrderBy''')

edit("ClassicSourceImports98.cs", '''            });
            ClassicSourceConsists98.QueuePreparedMembers(userData, "classic-source-", manifest, ordered, cancellation);
        }

        private void PublishRoute''', '''            });

        private ClassicRawRouteNative98.SplineCompanion98? SplineCompanion(CancellationToken cancellation)
        {
            var tracks = rows.Where(row => row.Kind == "track").ToArray();
            if (tracks.Length == 0) return null;
            if (tracks.Any(row => row.Dependencies.Length != 0))
                throw new InvalidDataException("Raw Classic route rail companions with external dependencies require a prepared route.");
            var ordered = routeSplineMembers.Order(StringComparer.Ordinal).Select(path => members[path]).ToArray();
            using var target = new MemoryStream();
            ClassicSourceConsists98.WritePreparedMembers(target, SourceManifest(tracks, ordered), ordered, cancellation);
            return ClassicRawRouteNative98.ReadSplineCompanion(target.ToArray(),
                tracks.Select(row => (Key(row), members[row.Converted + "/asset.json"].Bytes)));
        }

        private void PublishRoute''')

edit("ClassicSourceImports98.cs", '''            if (vehicleSources.Count != 0 || rows.Any(row => row.Kind != "groundtexture" || routeSources.ContainsKey(Key(row))))
                throw new InvalidDataException("A raw Classic route drop may only include its linked profiles and exact required paint providers.");''', '''            if (vehicleSources.Count != 0 || rows.Any(row => row.Kind is not ("groundtexture" or "track") || routeSources.ContainsKey(Key(row))))
                throw new InvalidDataException("A raw Classic route drop may only include its linked profiles and exact required paint or ordinary rail providers.");''')

edit("ClassicSourceImports98.cs", '''                    ClassicRawRouteNative98.InstalledTrackMaterials(stock), routePaint, cancellation);''', '''                    ClassicRawRouteNative98.InstalledTrackMaterials(stock), routePaint, cancellation, SplineCompanion(cancellation));''')

edit("ClassicRawRoutePrepare98.cs", '''        TrackMaterials98 track, IReadOnlyDictionary<string, Dictionary<string, byte[]>> paintSources, CancellationToken cancellation)''', '''        TrackMaterials98 track, IReadOnlyDictionary<string, Dictionary<string, byte[]>> paintSources, CancellationToken cancellation,
        SplineCompanion98? companion = null)''')

edit("ClassicRawRoutePrepare98.cs", '''        var roles = ReadInstalledSplineRoles(stock, pair, cancellation);''', '''        var roles = ReadInstalledSplineRoles(stock, pair, cancellation, companion);''')

edit("ClassicRawRoutePrepare98.cs", '''        var files = new Dictionary<string, byte[]>(ProjectEmptyScene(pair, geometry, rail, roles, cancellation), StringComparer.Ordinal);
        foreach (var (name, data) in rail.Render) files.Add(name, data);''', '''        var files = new Dictionary<string, byte[]>(ProjectEmptyScene(pair, geometry, rail, roles, cancellation), StringComparer.Ordinal);
        if (companion is not null) files.Add(companion.Path, companion.Archive);
        foreach (var (name, data) in rail.Render) files.Add(name, data);''')

edit("ClassicRawRouteSplineRoles98.cs", '''    internal sealed record SplineRole98(string BindingKuid, string CatalogueKey, string Class, string Source, JsonElement Config);''', '''    internal sealed record SplineRole98(string BindingKuid, string CatalogueKey, string Class, string Source, JsonElement Config,
        bool Supplied = false);
    internal sealed record SplineCompanion98(string Path, byte[] Archive, IReadOnlyDictionary<SurveyorNativeKuid, SplineRole98> Roles);

    internal static SplineCompanion98 ReadSplineCompanion(byte[] archive,
        IEnumerable<(SurveyorNativeKuid Key, byte[] Descriptor)> descriptors)
    {
        string path = "companion-packages/" + NativeBytes.Hash(archive) + ".tlkuid";
        var roles = new Dictionary<SurveyorNativeKuid, SplineRole98>();
        foreach (var (key, bytes) in descriptors)
        {
            using var document = JsonDocument.Parse(bytes);
            var config = document.RootElement;
            if (config.GetProperty("kind").GetString() != "track" ||
                config.GetProperty("spline").GetProperty("class").GetString() != "rail")
                throw new InvalidDataException("Raw Classic route requires an ordinary rail companion: " + key);
            string logical = key.ToString();
            roles.Add(key, new(logical, logical, "rail", path, config.Clone(), Supplied: true));
        }
        return new(path, archive, roles);
    }''')

edit("ClassicRawRouteSplineRoles98.cs", '''        string stock, NativePair pair, CancellationToken cancellation)''', '''        string stock, NativePair pair, CancellationToken cancellation, SplineCompanion98? companion = null)''')

edit("ClassicRawRouteSplineRoles98.cs", '''            .Select(row => row.Asset).Distinct().OrderBy(key => key.User).ThenBy(key => key.Content).ThenBy(key => key.Version);
        foreach (var key in keys)''', '''            .Select(row => row.Asset).Distinct().OrderBy(key => key.User).ThenBy(key => key.Content).ThenBy(key => key.Version).ToArray();
        if (companion is not null)
        {
            var unused = companion.Roles.Keys.Except(keys).OrderBy(key => key.User).ThenBy(key => key.Content).ThenBy(key => key.Version).ToArray();
            if (unused.Length != 0)
                throw new InvalidDataException("Classic route drop contains unrelated rail providers: " + string.Join(", ", unused));
        }
        foreach (var key in keys)''')

edit("ClassicRawRouteSplineRoles98.cs", '''                    if (!catalogues[name].TryGetProperty(alias, out var row)) continue;
                    if (row.TryGetProperty("class", out var clazz)''', '''                    if (!catalogues[name].TryGetProperty(alias, out var row)) continue;
                    if (companion is not null && companion.Roles.ContainsKey(key))
                        throw new InvalidDataException("Classic route rail companion conflicts with an exact installed provider: " + logical);
                    if (row.TryGetProperty("class", out var clazz)''')

edit("ClassicRawRouteSplineRoles98.cs", '''        Chosen:
            if (role is null) missing.Add(logical);''', '''        Chosen:
            if (role is null && companion is not null && companion.Roles.TryGetValue(key, out var supplied))
                role = supplied;
            if (role is null) missing.Add(logical);''')

edit("ClassicRawRouteEmptyScene98.cs", '''                roleEvidence = "exact installed spline declaration", bindingKuid = row.Value.BindingKuid, source = row.Value.Source''', '''                roleEvidence = row.Value.Supplied ? "exact original rail in route companion" : "exact installed spline declaration",
                bindingKuid = row.Value.BindingKuid, source = row.Value.Source''')

edit("AssetLoader.cs", '''        var localAddons98 = LoadLocalAddons98(assetsDir, addonStateDir, materials, meshes, textures, splineAssets, ground);
        localAddons98.BuiltInMeshCount98 = builtInMeshCount98;''', '''        localAddons98.BuiltInMeshCount98 = builtInMeshCount98;''')

edit("AssetLoader.cs", '''        LoadOriginalSplineSupplement98(catalogDir, materials, meshes, textures, splineAssets);
        if (!mapMan.TryGetProperty("splineClasses", out JsonElement splineClasses))''', '''        LoadOriginalSplineSupplement98(catalogDir, materials, meshes, textures, splineAssets);
        var localAddons98 = LoadLocalAddons98(assetsDir, addonStateDir, materials, meshes, textures, splineAssets, ground);
        if (!mapMan.TryGetProperty("splineClasses", out JsonElement splineClasses))''')
