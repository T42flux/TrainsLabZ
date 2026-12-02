"""Bind original Classic ChunkyTrack config and atlas into the native generator."""

add("ClassicSourceChunkyTrack98.cs")

raw = "ClassicSourceSplines98.cs"
edit(raw, '''            "invisible", "hidden", "secret", "isfreeway", "numlanes", "uncached_alphas",
''', '''            "invisible", "hidden", "secret", "isfreeway", "numlanes", "uncached_alphas",
            "chunky_mesh", "chunky_info",
''')
edit(raw, '''            bool Unlit, string Body, string? Initiator, string? Divider, string? Terminator, string? Dsid);
''', '''            bool Unlit, string Body, string? Initiator, string? Divider, string? Terminator, string? Dsid,
            ChunkySource98? Chunky);
''')
edit(raw, '''            ValidateLegacyOptions(config);

            string body;''', '''            ValidateLegacyOptions(config);
            var chunky = ReadChunkySource98(config, configName, bytes, splineClass, modern);
            if (chunky is not null && (initiator is not null || divider is not null || terminator is not null))
                throw new InvalidDataException("Classic ChunkyTrack cannot omit authored mesh role behavior.");

            string body;''')
edit(raw, '''                body, initiator, divider, terminator, dsid);''',
     '''                body, initiator, divider, terminator, dsid, chunky);''')
edit(raw, '''            var owner = members.TryGetValue("config.chump", out var binary) ? ReadOwner("config.chump", binary, expected) :
                members.TryGetValue("config.txt", out var text) ? ReadOwner("config.txt", text, expected) :
                throw new InvalidDataException("Classic spline has no original config.chump or config.txt.");''',
     '''            string configName = members.Keys.FirstOrDefault(path => path.Equals("config.chump", StringComparison.OrdinalIgnoreCase))
                ?? members.Keys.FirstOrDefault(path => path.Equals("config.txt", StringComparison.OrdinalIgnoreCase))
                ?? throw new InvalidDataException("Classic spline has no original config.chump or config.txt.");
            byte[] config = members[configName];
            var owner = ReadOwner(configName, config, expected);''')
edit(raw, '''                materials = rows;
            }
            var description = new Dictionary<string, object>
''', '''                materials = rows;
            }
            var spline = new Dictionary<string, object?>
            {
                ["class"] = owner.Class, ["type"] = owner.Type, ["length"] = owner.Length,
                ["upright"] = owner.Upright, ["silent"] = owner.Silent, ["grounded"] = owner.Grounded,
                ["roles"] = geometry.Roles,
            };
            if (owner.Chunky is { } chunky)
            {
                var (atlas, sourceAtlas, pixels) = PrepareChunkyAtlas98(chunky, members, cancellation);
                if (!prepared.ContainsKey(atlas))
                    Add(atlas, pixels);
                int ballast = geometry.Materials.Count;
                string texture = "addons/" + atlas;
                materials = geometry.Materials.Cast<object>().Concat(new[]
                {
                    new { id = ballast, name = owner.Name + "/ballast", texture, baseColor = new[] { 1, 1, 1, 1 }, doubleSided = false },
                    new { id = ballast + 1, name = owner.Name + "/rails", texture, baseColor = new[] { 1, 1, 1, 1 }, doubleSided = false },
                }).ToArray();
                spline.Add("chunkyTrack", new { config = configName, configSha256 = Hash(config), atlas = sourceAtlas,
                    ballastMaterialId = ballast, railMaterialId = ballast + 1 });
            }
            var description = new Dictionary<string, object>
''')
edit(raw, '''                ["spline"] = new
                {
                    @class = owner.Class, type = owner.Type, length = owner.Length,
                    upright = owner.Upright, silent = owner.Silent, grounded = owner.Grounded, roles = geometry.Roles,
                },''', '''                ["spline"] = spline,''')

receiver = "LocalKuidAddons98.cs"
edit(receiver, '''                var info = ReadLocalSpline98(spline, wire, name, meshes.Count, localMeshes.Count, bridge);
''', '''                var chunky = spline.TryGetProperty("chunkyTrack", out var profile)
                    ? ClassicSourceGroundTextures98.ReadPackagedChunky98(
                        PortablePath98(root, PortableOriginalFolder98(key)), key, profile, materialRows, localMaterials, materials.Count)
                    : null;
                var info = ReadLocalSpline98(spline, wire, name, meshes.Count, localMeshes.Count, bridge, chunky);
''')
edit(receiver, '''        LocalBridgeDefinition98? bridge = null)
''', '''        LocalBridgeDefinition98? bridge = null, SourceChunkyTrackProfile? chunky = null)
''')
edit(receiver, '''            (clazz == "bridge") != (bridge is not null) ||
''', '''            (clazz == "bridge") != (bridge is not null) ||
            chunky is not null && (clazz != "rail" || length != chunky.Period) ||
''')
edit(receiver, '''            Roles = roles, SourceType = row.GetProperty("type").GetString() ?? "",
''', '''            Roles = roles, ChunkyTrack = chunky, SourceType = row.GetProperty("type").GetString() ?? "",
''')
edit(receiver, '''        var groundedValue = row.GetProperty("grounded");
''', '''        if (chunky is not null && roles.Count != 1)
            throw new InvalidDataException("Classic ChunkyTrack can carry only its authored preview body.");
        var groundedValue = row.GetProperty("grounded");
''')
