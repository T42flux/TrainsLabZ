"""Classic rigid spline mesh roles, invisible rails and authored bridge end cells."""

SPLINE = "ClassicSourceSplines98.cs"
BRIDGE = "ClassicSourceBridge98.cs"
RECEIVER = "LocalKuidAddons98.cs"

edit(SPLINE, "bool? VisibleOnMinimap);", "bool? VisibleOnMinimap, bool Invisible);")

edit(SPLINE, '''            string? initiator = Reference(config, "initiator");
            string? divider = Reference(config, "divider");
            string? terminator = Reference(config, "terminator");
            bool modern = config.ContainsKey("track") || config.ContainsKey("mesh-table");''', '''            bool modern = config.ContainsKey("track");
            var (rigidBody, initiator, divider, terminator) = modern
                ? ((string?)null, Reference(config, "initiator"), Reference(config, "divider"), Reference(config, "terminator"))
                : ReadRigidRoles(config);
            bool table = config.ContainsKey("mesh-table");''')

edit(SPLINE, '(_, _, "") when modern && explicitNonRail => "other",',
     '(_, _, "") when (modern || table) && explicitNonRail => "other",')

edit(SPLINE, '''            ValidateLegacyOptions(config);
            bool? visibleOnMinimap''', '''            int invisibleFlag = Integer(config, "invisible");
            if (invisibleFlag is not (0 or 1) || invisibleFlag == 1 && (splineClass != "rail" || modern ||
                initiator is not null || divider is not null || terminator is not null))
                throw new InvalidDataException("Classic spline invisible flag requires a legacy rail without end roles.");
            bool invisible = invisibleFlag == 1;
            ValidateLegacyOptions(config, invisible);
            bool? visibleOnMinimap''')

edit(SPLINE, '''                body = Reference(config, "asset-filename") ??
                    throw new InvalidDataException("Legacy spline has no authored body mesh reference.");''', '''                body = rigidBody ?? (invisible ? "default.im" :
                    throw new InvalidDataException("Legacy spline has no authored body mesh reference."));''')

edit(SPLINE, '''                body, initiator, divider, terminator, dsid, chunky, visibleOnMinimap);''', '''                body, initiator, divider, terminator, dsid, chunky, visibleOnMinimap, invisible);''')

edit(SPLINE, '''            if (owner.VisibleOnMinimap is bool visibleOnMinimap)''', '''            if (owner.Invisible)
                spline.Add("invisibleInDriver", true);
            if (owner.VisibleOnMinimap is bool visibleOnMinimap)''')

edit(SPLINE, "ValidateLegacyOptions(Dictionary<string, object> config)", "ValidateLegacyOptions(Dictionary<string, object> config, bool invisible)")
edit(SPLINE, '''            Default("repeats", 1);
            foreach (string field in new[] { "carrate", "casts_shadows", "shadows", "endlength", "invisible",''', '''            if (!invisible || Integer(config, "repeats", 1) != 0)
                Default("repeats", 1);
            foreach (string field in new[] { "carrate", "casts_shadows", "shadows", "endlength",''')

edit(SPLINE, '''        internal static string? Reference(Dictionary<string, object> config, string field) =>''', '''        internal static (string? Body, string? Initiator, string? Divider, string? Terminator)
            ReadRigidRoles(Dictionary<string, object> config)
        {
            var fields = new Dictionary<string, string>(StringComparer.Ordinal)
            {
                ["default"] = "asset-filename", ["initiator"] = "initiator",
                ["divider"] = "divider", ["terminator"] = "terminator",
            };
            var roles = fields.ToDictionary(pair => pair.Key, pair => Reference(config, pair.Value), StringComparer.Ordinal);
            if (!config.TryGetValue("mesh-table", out var value))
                return (roles["default"], roles["initiator"], roles["divider"], roles["terminator"]);
            if (value is not Dictionary<string, object> table || table.Count == 0)
                throw new InvalidDataException("Classic rigid spline needs a passive mesh table.");
            foreach (var (slot, entry) in table)
            {
                if (!fields.ContainsKey(slot) || entry is not Dictionary<string, object> mesh ||
                    mesh.Keys.Any(field => field is not ("mesh" or "auto-create")) ||
                    Reference(mesh, "mesh") is not { } path)
                    throw new InvalidDataException("Classic rigid spline mesh-table role requires its own runtime support: " + slot);
                if (mesh.ContainsKey("auto-create") && Integer(mesh, "auto-create") is not (0 or 1))
                    throw new InvalidDataException("Invalid Classic rigid spline mesh-table auto-create flag.");
                if (roles[slot] is { } legacy && !legacy.Equals(path, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("Classic rigid spline has conflicting references for role: " + slot);
                roles[slot] = path;
            }
            return (roles["default"], roles["initiator"], roles["divider"], roles["terminator"]);
        }

        internal static string? Reference(Dictionary<string, object> config, string field) =>''')

edit(RECEIVER, '''            VisibleOnMinimap98 = visibleOnMinimap,''', '''            VisibleOnMinimap98 = visibleOnMinimap,
            InvisibleInDriver98 = invisible,''')
edit(RECEIVER, '''        return new()
        {
            UsesImportedSplineRoles98 = bridge is null,''', '''        bool invisible = row.TryGetProperty("invisibleInDriver", out var visibilityInDriver) &&
            visibilityInDriver.GetBoolean();
        if (invisible && (clazz != "rail" || chunky is not null || roles.Count != 1))
            throw new InvalidDataException("Invalid prepared invisible rail roles.");
        return new()
        {
            UsesImportedSplineRoles98 = bridge is null,''')

edit(BRIDGE, '''            "carrate", "light", "casts_shadows", "uncached_alphas", "script", "class", "width",
''', '''            "carrate", "light", "casts_shadows", "uncached_alphas", "script", "class", "width", "mesh-table",
''')
edit(BRIDGE, '''            // The separate end-span controls need their own renderer. These ordinary rigid decks use the module length.
            Default("endlength", 0f);''', '''            float endLength = RawSpline.Number(config.GetValueOrDefault("endlength", 0), "endlength");
            if (endLength < 0f)
                throw new InvalidDataException("Classic bridge endlength cannot be negative.");''')
edit(BRIDGE, '''            var bridge = new LocalBridgeDefinition98(height, carried, offsets, Flag("istrack"), Flag("isroad"),
                Flag("istunnel") == true, Hash(bytes));''', '''            var (body, initiator, divider, terminator) = RawSpline.ReadRigidRoles(config);
            if (endLength > 0f && (initiator is null || terminator is null || divider is not null))
                throw new InvalidDataException("Classic bridge endlength needs both authored end roles and no divider.");
            var bridge = new LocalBridgeDefinition98(height, carried, offsets, Flag("istrack"), Flag("isroad"),
                Flag("istunnel") == true, Hash(bytes), endLength);''')
edit(BRIDGE, '''                RawSpline.Reference(config, "asset-filename") ?? throw new InvalidDataException("Classic bridge has no authored body mesh reference."),
                RawSpline.Reference(config, "initiator"), RawSpline.Reference(config, "divider"),
                RawSpline.Reference(config, "terminator"), dsid, dependencies, bridge, offsetWords, directionWords);''', '''                body ?? throw new InvalidDataException("Classic bridge has no authored body mesh reference."),
                initiator, divider, terminator, dsid, dependencies, bridge, offsetWords, directionWords);''')
edit(BRIDGE, '''                        sourceSha256 = owner.Bridge.SourceSha256, height = owner.Bridge.Height,''', '''                        sourceSha256 = owner.Bridge.SourceSha256, height = owner.Bridge.Height,
                        endLength = owner.Bridge.EndLength,''')
edit(BRIDGE, '''    bool? IsTrack, bool? IsRoad, bool IsTunnel, string SourceSha256)''', '''    bool? IsTrack, bool? IsRoad, bool IsTunnel, string SourceSha256, float EndLength = 0f)''')

edit("LocalBridgeAddons98.cs", '''            Bits(row.GetProperty("height").GetSingle()) != Bits(expected.Height) ||''', '''            Bits(row.GetProperty("height").GetSingle()) != Bits(expected.Height) ||
            Bits(row.TryGetProperty("endLength", out var endLength) ? endLength.GetSingle() : 0f) != Bits(expected.EndLength) ||''')

edit("SplineBuilder.cs", '''        var result = new List<SplineAssetMeshInfo>();
        foreach (SplineAssetMeshInfo mesh in asset.Meshes)
        {
            if (IsShadow(assets, mesh))
                continue;
            string name = BaseName(mesh.File);''', '''        var result = new List<SplineAssetMeshInfo>();
        if (asset.LocalBridge98 is not null && !asset.Roles.ContainsKey("divider"))
        {
            string role = kind == "start" ? "initiator" : kind == "end" ? "terminator" : "body";
            if (asset.Roles.TryGetValue(role, out var parts))
                result.AddRange(parts.Where(mesh => !IsShadow(assets, mesh)));
            return result;
        }
        foreach (SplineAssetMeshInfo mesh in asset.Meshes)
        {
            if (IsShadow(assets, mesh))
                continue;
            string name = BaseName(mesh.File);''')

edit("SplineBuilder.cs", '''        bool originalPonyDeck =''', '''        bool authoredEnds = ApplyClassicBridgeCells98(asset, ref mainLen, ref startLen, ref endLen,
            ref mainZ0, ref startZ0, ref endZ0);
        bool originalPonyDeck =''')
edit("SplineBuilder.cs", '''        float period = asset.SegmentLengthM > 1f ? asset.SegmentLengthM : 20f;''', '''        float period = authoredEnds || asset.SegmentLengthM > 1f ? asset.SegmentLengthM : 20f;''')
edit("SplineBuilder.cs", '''                    longitudinalScale: scale, extendEndPlanes: originalPonyDeck);''', '''                    longitudinalScale: scale, extendEndPlanes: originalPonyDeck || authoredEnds);''')
edit("SplineBuilder.cs", '''    private static (float Z0, float Z1) GroupZSpan''', '''    private static bool ApplyClassicBridgeCells98(SplineAssetInfo asset,
        ref float body, ref float start, ref float end, ref float bodyOrigin, ref float startOrigin, ref float endOrigin)
    {
        if (asset.LocalBridge98 is not { EndLength: > 0f } bridge) return false;
        body = asset.SegmentLengthM;
        start = end = bridge.EndLength;
        bodyOrigin = startOrigin = endOrigin = 0f;
        return true;
    }

    private static (float Z0, float Z1) GroupZSpan''')

edit("SplineBuilder.Surveyor20.cs", '''        if(!float.IsFinite(mainLen)||mainLen<=0)throw new InvalidDataException("Actual bridge module has no length.");
        float period=asset.SegmentLengthM>1?asset.SegmentLengthM:20;''', '''        bool authoredEnds = ApplyClassicBridgeCells98(asset, ref mainLen, ref startLen, ref endLen,
            ref mainZ, ref startZ, ref endZ);
        if(!float.IsFinite(mainLen)||mainLen<=0)throw new InvalidDataException("Actual bridge module has no length.");
        float period=authoredEnds||asset.SegmentLengthM>1?asset.SegmentLengthM:20;''')
edit("SplineBuilder.Surveyor20.cs", '''        {foreach(var mesh in group)BendModule(assets,stats,path,length,mesh,at,origin,0,road?RoadBridgeLift:TrackLift,scale);}''', '''        {foreach(var mesh in group)BendModule(assets,stats,path,length,mesh,at,origin,0,road?RoadBridgeLift:TrackLift,scale,
            extendEndPlanes: authoredEnds);}''')

edit(BRIDGE, '''            Default("casts_shadows", 0f);''', '''            bool? castsShadows = null;
            if (config.ContainsKey("casts_shadows"))
            {
                int flag = RawSpline.Integer(config, "casts_shadows");
                if (flag is not (0 or 1))
                    throw new InvalidDataException("Classic bridge casts_shadows must be 0 or 1.");
                castsShadows = flag == 1;
            }''')
edit(BRIDGE, '''Flag("istunnel") == true, Hash(bytes), endLength);''',
     '''Flag("istunnel") == true, Hash(bytes), endLength, castsShadows);''')
edit(BRIDGE, '''                        endLength = owner.Bridge.EndLength,''',
     '''                        endLength = owner.Bridge.EndLength, castsShadows = owner.Bridge.CastsShadows,''')
edit(BRIDGE, '''    bool? IsTrack, bool? IsRoad, bool IsTunnel, string SourceSha256, float EndLength = 0f)''',
     '''    bool? IsTrack, bool? IsRoad, bool IsTunnel, string SourceSha256, float EndLength = 0f,
    bool? CastsShadows = null)''')
edit("LocalBridgeAddons98.cs", '''            Bits(row.TryGetProperty("endLength", out var endLength) ? endLength.GetSingle() : 0f) != Bits(expected.EndLength) ||''',
     '''            Bits(row.TryGetProperty("endLength", out var endLength) ? endLength.GetSingle() : 0f) != Bits(expected.EndLength) ||
            row.TryGetProperty("castsShadows", out _) && Flag("castsShadows") != expected.CastsShadows ||''')
edit(RECEIVER, '''        var materialRows = row.GetProperty("materials");''', '''        bool skipBridgeSunShadow = false;
        var materialRows = row.GetProperty("materials");''')
edit(RECEIVER, '''                splines.Add(wire, info);''', '''                splines.Add(wire, info);
                skipBridgeSunShadow = bridge?.CastsShadows == false;''')
edit(RECEIVER, '''                UnlitAlphaSurface98 = material.UnlitAlphaSurface98,''',
     '''                UnlitAlphaSurface98 = material.UnlitAlphaSurface98,
                SuppressSunShadow98 = skipBridgeSunShadow,''')
edit("SceneData.cs", '''    internal bool UnlitAlphaSurface98 { get; init; }''', '''    internal bool UnlitAlphaSurface98 { get; init; }
    internal bool SuppressSunShadow98 { get; init; }''')
edit("Scene.cs", '''    internal bool SunShadowAlphaCaster98 { get; init; }''',
     '''    internal bool SunShadowAlphaCaster98 { get; init; }
    internal bool SuppressSunShadow98 { get; init; }''')
edit("Scene.cs", '''                SunShadowAlphaCaster98 = wireSheet''',
     '''                SuppressSunShadow98 = m.SuppressSunShadow98,
                SunShadowAlphaCaster98 = wireSheet''')
edit("Renderer.SunShadowWorld98.cs", '''        => (!material.Blend || material.SunShadowAlphaCaster98) && !material.AdditiveGlow;''',
     '''        => !material.SuppressSunShadow98 && (!material.Blend || material.SunShadowAlphaCaster98) && !material.AdditiveGlow;''')
edit("Renderer.SunShadows98.cs", '''        if (material is { AdditiveGlow: true } or { Blend: true, SunShadowAlphaCaster98: false }) return false;''',
     '''        if (material is { SuppressSunShadow98: true } or { AdditiveGlow: true } or
            { Blend: true, SunShadowAlphaCaster98: false }) return false;''')
