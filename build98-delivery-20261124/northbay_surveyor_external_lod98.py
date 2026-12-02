"""Feed current Surveyor rail and trestle geometry into the existing seasonal LOD renderer."""

lod_source = source_path("SplineBuilder.ExternalRouteLod98.cs")
lod_code = lod_source.read_text(encoding="utf-8-sig")
fit_start = lod_code.index("            if (link.Kind == ")
module_start = lod_code.index("            var state = binding.Catalog.Build(link.Id);", fit_start)
fit_end = lod_code.index("\n        }\n        if (!covered.SetEquals", module_start)
validation = lod_code[fit_start:module_start]
emission = lod_code[module_start:fit_end]
emission = emission.replace("            var state = binding.Catalog.Build(link.Id);\n", "")
emission = emission.replace("            int handle = checked((int)link.Id);\n", "")
emission = emission.replace("            Vector3 Position(float arc) => binding.Route.Position(new NativeTrackCoordinate(handle, arc, true));\n", "")
emission = emission.replace("Position(start)", "position(start)").replace("Position(end)", "position(end)").replace("Position(arc)", "position(arc)")
emission = emission.replace("assets.Terrain.SampleSurfaceHeight", "terrain.SampleSurfaceHeight")
entry = """            var state = binding.Catalog.Build(link.Id);
            int handle = checked((int)link.Id);
            EmitExternalRouteLodLink98(source, link, asset, assets.Terrain, state,
                arc => binding.Route.Position(new NativeTrackCoordinate(handle, arc, true)), modules);"""
lod_code = lod_code[:fit_start] + entry + lod_code[fit_end:]
fit_body = "\n".join(line[4:] if line.startswith("    ") else line for line in (validation + emission).splitlines())
anchor = "        return modules;\n\n        static Vector3 Read"
assert lod_code.count(anchor) == 1
lod_code = lod_code.replace(anchor, """        return modules;
    }

    internal static void EmitExternalRouteLodLink98(AuthoredRouteData source, AuthoredRouteLink link,
        ExternalSplineLodAsset98 asset, TerrainData terrain, NativePortCurveState state,
        Func<float, Vector3> position, List<ExternalSplineLodModule98> modules)
    {
""" + fit_body + "\n\n        static Vector3 Read")
lod_source.write_text(lod_code, encoding="utf-8")

edit("SplineBuilder.ExternalRouteLod98.cs",
    "    internal ExternalSplineLodDraw98? ExternalSplineLodDraw { get; private set; }",
    """    internal ExternalSplineLodDraw98? ExternalSplineLodDraw { get; private set; }
    internal ExternalSplineLodDraw98? SurveyorExternalSplineLod98 { get; set; }""")
edit("SplineBuilder.ExternalRouteLod98.cs",
    "        if (scene.ExternalSplineLodDraw is null && scene.HighlandProceduralDraw98 is null)",
    """        var externalDraw = scene.SurveyorExternalSplineLod98 ?? scene.ExternalSplineLodDraw;
        if (externalDraw is null && scene.HighlandProceduralDraw98 is null)""")
edit("SplineBuilder.ExternalRouteLod98.cs",
    "        if (scene.ExternalSplineLodDraw is { } draw && scene.Assets.ExternalSplineLod98 is { } lod)",
    "        if (externalDraw is { } draw && scene.Assets.ExternalSplineLod98 is { } lod)")

edit("SurveyorSourceGeometry20.cs",
    "    internal SurveyorHighlandEndpointMove98[]? HighlandEndpoints98 { get; init; }",
    """    internal SurveyorHighlandEndpointMove98[]? HighlandEndpoints98 { get; init; }
    internal IReadOnlyDictionary<uint, ExternalSplineLodModule98[]>? ExternalLodModules98 { get; init; }

    internal bool HasSeparateMesh98(uint handle) =>
        ExternallyRendered.Contains(handle) || ExternalLodModules98?.ContainsKey(handle) == true;""")
edit("SurveyorSourceGeometry20.cs",
    "            int emitterCount = 0, parallelBatches = 0, reusedDriverOwners = 0;",
    """            var externalStyles = _actual.ExternalSplineLod98?.Styles;
            var externalModules = externalStyles is null ? null : new Dictionary<uint, ExternalSplineLodModule98[]>();
            int emitterCount = 0, parallelBatches = 0, reusedDriverOwners = 0;""")
edit("SurveyorSourceGeometry20.cs",
    "                if (point || _external.Contains(link.Id)) continue;",
    """                if (point || _external.Contains(link.Id)) continue;
                if (externalStyles is not null && externalStyles.TryGetValue(link.Kuid, out var lodStyle))
                {
                    if (_lastBuildPacket98 is { } prior && prior.TerrainSha256 == terrainHash &&
                        prior.ExternalLodModules98 is { } oldModules && oldModules.TryGetValue(link.Id, out var retainedLod) &&
                        retainedLod.Length != 0 && ReferenceEquals(retainedLod[0].Asset, lodStyle) &&
                        prior.CurveWords[link.Id].AsSpan().SequenceEqual(words[link.Id]) &&
                        prior.Projection!.Owners[link.Id] == projection.Owners[link.Id])
                        externalModules!.Add(link.Id, retainedLod);
                    else
                    {
                        var sampled = state.Cache.SamplingCurve();
                        Vector3 Position(float arc)
                        {
                            var p = sampled.PositionAt(arc);
                            uint sector = state.Sector;
                            p = projection.Projection.Project(link.Id, ref sector, p);
                            return new(p.X + (short)sector * 720f, p.Z, -(p.Y + (short)(sector >> 16) * 720f));
                        }
                        var modules = new List<ExternalSplineLodModule98>();
                        SplineBuilder.EmitExternalRouteLodLink98(source, link, lodStyle, _terrain, state, Position, modules);
                        externalModules!.Add(link.Id, modules.ToArray());
                    }
                    continue;
                }""")
edit("SurveyorSourceGeometry20.cs",
    "                { HighlandEndpoints98 = highlandEndpoints };",
    "                { HighlandEndpoints98 = highlandEndpoints, ExternalLodModules98 = externalModules };")

edit("SurveyorSourcePublication21.cs",
    "    private List<(Mesh Mesh,SceneMaterial Material)> _active=new();",
    """    private List<(Mesh Mesh,SceneMaterial Material)> _active=new();
    private ExternalSplineLodModule98[][]? _visibleExternalLods98;""")
edit("SurveyorSourcePublication21.cs",
    """        if (_publishedPacket is { } previous && ReferenceEquals(packet.Meshes, previous.Meshes) &&
""",
    """        if (_publishedPacket is { } previous && ReferenceEquals(packet.Meshes, previous.Meshes) &&
            ReferenceEquals(packet.ExternalLodModules98, previous.ExternalLodModules98) &&
""")
edit("SurveyorSourcePublication21.cs", "!packet.ExternallyRendered.Contains(id)", "!packet.HasSeparateMesh98(id)")
edit("SurveyorSourcePublication21.cs", "!packet.ExternallyRendered.Contains(h)", "!packet.HasSeparateMesh98(h)")
edit("SurveyorSourcePublication21.cs",
    """            var retained = new HashSet<Mesh>(stage.Select(entry => entry.Mesh), ReferenceEqualityComparer.Instance);
            _scene.SplineStructureMeshes.EnsureCapacity(stage.Count);""",
    """            ExternalSplineLodModule98[][]? visibleLods = null;
            ExternalSplineLodDraw98? stagedLod = _scene.SurveyorExternalSplineLod98;
            if (_scene.ExternalSplineLodDraw is not null)
            {
                visibleLods = packet.ExternalLodModules98 is { } modules
                    ? modules.Where(row => Visible(row.Key)).OrderBy(row => packet.Links[row.Key].RecordOffset)
                        .Select(row => row.Value).ToArray()
                    : Array.Empty<ExternalSplineLodModule98[]>();
                if (_visibleExternalLods98 is null || !_visibleExternalLods98.SequenceEqual(visibleLods))
                    stagedLod = stagedOwners.Own(_scene.CreateExternalSplineLodDraw98(visibleLods.SelectMany(row => row)));
            }
            var retained = new HashSet<Mesh>(stage.Select(entry => entry.Mesh), ReferenceEqualityComparer.Instance);
            _scene.SplineStructureMeshes.EnsureCapacity(stage.Count);""")
edit("SurveyorSourcePublication21.cs",
    """            stagedOwners.TransferAll();
            using var retiredOwners = new SurveyorOwnedResources21();""",
    """            var retiredLod = _scene.SurveyorExternalSplineLod98;
            _scene.SurveyorExternalSplineLod98 = stagedLod;
            _visibleExternalLods98 = visibleLods;
            stagedOwners.TransferAll();
            using var retiredOwners = new SurveyorOwnedResources21();
            if (retiredLod is not null && !ReferenceEquals(retiredLod, stagedLod)) retiredOwners.Own(retiredLod);""")
edit("SurveyorSourcePublication21.cs",
    """                using var retired = new SurveyorOwnedResources21();
                foreach (var gpu in _active.Select""",
    """                using var retired = new SurveyorOwnedResources21();
                if (_scene.SurveyorExternalSplineLod98 is { } externalDraw) retired.Own(externalDraw);
                _scene.SurveyorExternalSplineLod98 = null;
                _visibleExternalLods98 = null;
                foreach (var gpu in _active.Select""")
