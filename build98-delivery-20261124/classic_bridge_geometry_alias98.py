"""Bind a metadata-only Classic bridge alias to the installed stock bridge mesh owner."""

BRIDGE = "ClassicSourceBridge98.cs"
RECEIVER = "LocalKuidAddons98.cs"

add("ClassicBridgeAlias98.cs")

edit(BRIDGE, '''"script", "class", "width", "mesh-table",''',
     '''"script", "class", "width", "mesh-table", "alias",''')
edit(BRIDGE, '''            bool Silent, float? Grounded, string Body, string? Initiator, string? Divider, string? Terminator,
            string? Dsid, string[] Dependencies, LocalBridgeDefinition98 Bridge, float[] OffsetWords, float[] DirectionWords);''',
     '''            bool Silent, float? Grounded, string? Body, string? Initiator, string? Divider, string? Terminator,
            string? Dsid, string[] Dependencies, LocalBridgeDefinition98 Bridge, float[] OffsetWords, float[] DirectionWords,
            SurveyorNativeKuid? Alias, IReadOnlySet<string> AliasThumbnails);''')
edit(BRIDGE, '''            _ = Dependencies(config, "optional-kuid-table");
            string? dsid = Text(config, "dsid");''', '''            _ = Dependencies(config, "optional-kuid-table");
            SurveyorNativeKuid? alias = config.TryGetValue("alias", out var aliasValue) ? Kuid(aliasValue) : null;
            if (alias == key)
                throw new InvalidDataException("Classic bridge cannot alias its own geometry.");
            if (alias is { } geometryOwner)
                dependencies = dependencies.Append(geometryOwner.ToString()).Distinct(StringComparer.Ordinal)
                    .OrderBy(value => value, StringComparer.Ordinal).ToArray();
            string? dsid = Text(config, "dsid");''')
edit(BRIDGE, '''            var (body, initiator, divider, terminator) = RawSpline.ReadRigidRoles(config);
            if (endLength > 0f''', '''            var (body, initiator, divider, terminator) = RawSpline.ReadRigidRoles(config);
            if (body is null && alias is null)
                throw new InvalidDataException("Classic bridge has no authored body mesh reference.");
            if (alias.HasValue && (castsShadows == false || divider is not null))
                throw new InvalidDataException("Classic bridge alias has unsupported shadow or divider overrides.");
            if (endLength > 0f''')
edit(BRIDGE, '''                body ?? throw new InvalidDataException("Classic bridge has no authored body mesh reference."),
                initiator, divider, terminator, dsid, dependencies, bridge, offsetWords, directionWords);''',
     '''                body, initiator, divider, terminator, dsid, dependencies, bridge, offsetWords, directionWords,
                alias, alias.HasValue ? ReadAliasThumbnails(config) : new HashSet<string>());''')
edit(BRIDGE, '''        private static SurveyorNativeKuid ReadCarried''', '''        private static IReadOnlySet<string> ReadAliasThumbnails(Dictionary<string, object> config)
        {
            var images = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (RawSpline.Reference(config, "thumbnail") is { } legacy) Add(legacy);
            if (config.TryGetValue("thumbnails", out var value))
            {
                if (value is not Dictionary<string, object> table)
                    throw new InvalidDataException("Invalid Classic bridge alias thumbnail table.");
                foreach (var entry in table.Values)
                {
                    if (entry is not Dictionary<string, object> row || RawSpline.Reference(row, "image") is not { } image)
                        throw new InvalidDataException("Invalid Classic bridge alias thumbnail.");
                    Add(image);
                }
            }
            return images;

            void Add(string image)
            {
                if (Path.GetExtension(image).ToLowerInvariant() is not (".jpg" or ".jpeg" or ".png"))
                    throw new InvalidDataException("Unsupported Classic bridge alias thumbnail: " + image);
                images.Add(image);
            }
        }

        internal static void RequireAliasMembers(Owner owner, IEnumerable<string> members)
        {
            foreach (string member in members)
                if (!IsConfig(member) && !owner.AliasThumbnails.Contains(member))
                    throw new InvalidDataException("Classic bridge alias member requires its own override support: " + member);
        }

        private static SurveyorNativeKuid ReadCarried''')
edit(BRIDGE, '''            var geometry = ClassicSourceSplineGeometry98.Prepare(members, owner.Name, owner.Body,
                owner.Initiator, owner.Divider, owner.Terminator, MaximumPackageBytes - total, cancellation);
            foreach (var (path, bytes) in geometry.Textures) Add(path, bytes);''',
     '''            if (owner.Alias.HasValue) RequireAliasMembers(owner, members.Keys);
            var geometry = owner.Alias.HasValue ? null : ClassicSourceSplineGeometry98.Prepare(members, owner.Name, owner.Body!,
                owner.Initiator, owner.Divider, owner.Terminator, MaximumPackageBytes - total, cancellation);
            if (geometry is not null)
                foreach (var (path, bytes) in geometry.Textures) Add(path, bytes);
            var bridge = new Dictionary<string, object?>
            {
                ["sourceSha256"] = owner.Bridge.SourceSha256, ["height"] = owner.Bridge.Height,
                ["endLength"] = owner.Bridge.EndLength, ["castsShadows"] = owner.Bridge.CastsShadows,
                ["carried"] = owner.Bridge.Carried.ToString(), ["trackoffsets"] = owner.OffsetWords,
                ["trackdirections"] = owner.DirectionWords, ["istrack"] = owner.Bridge.IsTrack,
                ["isroad"] = owner.Bridge.IsRoad, ["istunnel"] = owner.Bridge.IsTunnel,
            };
            if (owner.Alias is { } alias) bridge.Add("alias", alias.ToString());''')
edit(BRIDGE, '''                ["materials"] = geometry.Materials,''', '''                ["materials"] = geometry?.Materials ?? [],''')
edit(BRIDGE, '''                    silent = owner.Silent, grounded = owner.Grounded, roles = geometry.Roles,
                    bridge = new
                    {
                        sourceSha256 = owner.Bridge.SourceSha256, height = owner.Bridge.Height,
                        endLength = owner.Bridge.EndLength, castsShadows = owner.Bridge.CastsShadows,
                        carried = owner.Bridge.Carried.ToString(), trackoffsets = owner.OffsetWords,
                        trackdirections = owner.DirectionWords, istrack = owner.Bridge.IsTrack,
                        isroad = owner.Bridge.IsRoad, istunnel = owner.Bridge.IsTunnel,
                    },''', '''                    silent = owner.Silent, grounded = owner.Grounded,
                    roles = geometry?.Roles ?? new Dictionary<string, List<ClassicSourceSplineGeometry98.Piece>>(),
                    bridge,''')
edit(BRIDGE, '''            Add(target + "/meshes.bin", geometry.Meshes);''',
     '''            Add(target + "/meshes.bin", geometry?.Meshes ?? AssetLoader.EmptyBridgeAliasMeshBank98.ToArray());''')

edit("LocalBridgeAddons98.cs", '''        SurveyorNativeKuid key, string name)
    {''', '''        SurveyorNativeKuid key, string name) =>
        ReadLocalBridgeOwner98(spline, root, key, name).Bridge;

    private static ClassicSourceGroundTextures98.RawBridge.Owner ReadLocalBridgeOwner98(JsonElement spline,
        string root, SurveyorNativeKuid key, string name)
    {''')
edit("LocalBridgeAddons98.cs", '''            PortableKey98(row.GetProperty("carried").GetString()) != expected.Carried ||''',
     '''            PortableKey98(row.GetProperty("carried").GetString()) != expected.Carried ||
            (row.TryGetProperty("alias", out var alias) ? PortableKey98(alias.GetString()) : (SurveyorNativeKuid?)null) != owner.Alias ||''')
edit("LocalBridgeAddons98.cs", '''        return expected;''', '''        return owner;''')

edit(RECEIVER, '''        ReadLocalStore98(legacyIndex, legacy, loaded, seen, materials, meshes, textures, splines, ground);
        ReadLocalStore98(localIndex, Path.Combine(userData, "local"), loaded, seen, materials, meshes, textures, splines, ground);''',
     '''        ReadLocalStore98(assets, legacyIndex, legacy, loaded, seen, materials, meshes, textures, splines, ground);
        ReadLocalStore98(assets, localIndex, Path.Combine(userData, "local"), loaded, seen, materials, meshes, textures, splines, ground);''')
edit(RECEIVER, '''    private static void ReadLocalStore98(string index, string root,''',
     '''    private static void ReadLocalStore98(string assets, string index, string root,''')
edit(RECEIVER, '''                    else LoadLocalAddon98(root, folder, key, materials, meshes, textures, splines, ground, loaded);''',
     '''                    else LoadLocalAddonCore98(root, folder, key, materials, meshes, textures, splines, ground, loaded,
                        startup: false, assets, packagePreview: false);''')
edit(RECEIVER, '''        GroundData? ground, LocalKuidAddons98 loaded, bool startup = false)
    {
        string assetPath''', '''        GroundData? ground, LocalKuidAddons98 loaded, bool startup = false) =>
        LoadLocalAddonCore98(root, folder, key, materials, meshes, textures, splines, ground, loaded, startup,
            assets: null, packagePreview: false);

    private static void LoadLocalAddonCore98(string root, string folder, SurveyorNativeKuid key,
        List<MaterialData> materials, List<MeshData> meshes,
        Dictionary<string, TextureImage> textures, Dictionary<string, SplineAssetInfo> splines,
        GroundData? ground, LocalKuidAddons98 loaded, bool startup, string? assets, bool packagePreview)
    {
        string assetPath''')
edit(RECEIVER, '''        bool skipBridgeSunShadow = false;''', '''        if (kind == "track" && TryLoadClassicBridgeAlias98(row, root, folder, assets, key, name, wire,
                meshes, splines, packagePreview))
            return;

        bool skipBridgeSunShadow = false;''')
edit("LocalKuidPackages98.cs", '''                LoadLocalAddon98(scratch, converted, row.Key, previewMaterials, previewMeshes, previewTextures,
                    previewSplines, ground, preview, startup);''',
     '''                LoadLocalAddonCore98(scratch, converted, row.Key, previewMaterials, previewMeshes, previewTextures,
                    previewSplines, ground, preview, startup, assets, packagePreview: true);''')
