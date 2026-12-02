"""Use verified map-owned Classic bridge plans in normal Surveyor and Driver."""

edit("SourceBridgeSpecifications.cs",
     '    public sealed record Specification(float Height,string Kind,string ConfigSha256);',
     '''    public sealed record Specification(float Height,string Kind,string ConfigSha256)
    {
        internal ExternalBridgeConstruction98? Construction98 { get; init; }
    }

    internal sealed record ExternalBridgeConstruction98(
        TrainzLab.Engine.Surveyor.Native.SurveyorNativeKuid Carried, float[] Offsets, bool[] Directions);''')
edit("SourceBridgeSpecifications.cs", '''            return new Specification(height,kind,hash);''',
     '''            var specification = new Specification(height, kind, hash);
            if (!p.Value.TryGetProperty("construction", out var construction)) return specification;
            if (kind != "bridge") throw new InvalidDataException("Construction requires a source bridge specification.");
            float[] offsets = construction.GetProperty("offsetBits").EnumerateArray()
                .Select(value => BitConverter.UInt32BitsToSingle(value.GetUInt32())).ToArray();
            bool[] directions = construction.GetProperty("directions").EnumerateArray()
                .Select(value => value.GetBoolean()).ToArray();
            var carried = construction.GetProperty("carriedWire");
            string? key = carried.GetString();
            TrainzLab.Engine.Surveyor.Native.SurveyorNativeKuid resource = default;
            if (key is not null)
            {
                var words = key.Split(':');
                if (words.Length != 2 || !int.TryParse(words[0], System.Globalization.NumberStyles.Integer,
                        System.Globalization.CultureInfo.InvariantCulture, out int packed) ||
                    !uint.TryParse(words[1], System.Globalization.NumberStyles.None,
                        System.Globalization.CultureInfo.InvariantCulture, out uint content))
                    throw new InvalidDataException("Invalid source bridge carried wire.");
                resource = new(content, unchecked((uint)packed));
                if (LocalBridgeDefinition98.Wire(resource) != key || key == p.Name)
                    throw new InvalidDataException("Invalid source bridge carried resource.");
            }
            if (offsets.Length > byte.MaxValue || offsets.Any(offset => !float.IsFinite(offset)) ||
                (key is null) != (offsets.Length == 0) || directions.Length > offsets.Length)
                throw new InvalidDataException("Invalid source bridge lane construction.");
            return specification with { Construction98 = new(resource, offsets, directions) };''')

edit("ExternalRouteSplineLod98.cs", '''    internal ExternalRouteSplineLods98? ExternalSplineLod98 { get; init; }''',
     '''    internal ExternalRouteSplineLods98? ExternalSplineLod98 { get; init; }

    internal bool HasSplineGeometry98(SplineAssetInfo asset) =>
        asset.ChunkyTrack is not null || asset.Meshes.Count != 0 ||
        ExternalSplineLod98?.Styles.ContainsKey(asset.Kuid) == true;

    internal SourceBridgeSpecifications.ExternalBridgeConstruction98? RouteBridgeConstruction98(string key) =>
        SourceBridgeSpecifications?.Specifications.GetValueOrDefault(key)?.Construction98;''')

edit("SurveyorBridgeAuthoring97f11.cs", '''                 carriedAsset.ChunkyTrack is null && carriedAsset.Meshes.Count == 0))''',
     '''                 !assets.HasSplineGeometry98(carriedAsset)))''')
edit("SurveyorBridgeAuthoring97f11.cs", '''        if (asset.Class is not ("bridge" or "road-bridge") ||
            !AuthoredChildOffsets.TryGetValue(asset.Kuid, out var offsets) ||
            !AuthoredChildResources.TryGetValue(asset.Kuid, out var carried) ||
            assets.SourceBridgeSpecifications is not { } definitions ||
            !definitions.Specifications.TryGetValue(asset.Kuid, out var spec) || spec.Kind != "bridge")
            return null;

        if (offsets.Length == 0)''',
     '''        if (asset.Class is not ("bridge" or "road-bridge") ||
            assets.SourceBridgeSpecifications is not { } definitions ||
            !definitions.Specifications.TryGetValue(asset.Kuid, out var spec) || spec.Kind != "bridge")
            return null;

        if (spec.Construction98 is { } route)
        {
            if (route.Offsets.Length != 0 &&
                (!assets.SplineAssets.TryGetValue(LocalBridgeDefinition98.Wire(route.Carried), out var carriedAsset) ||
                 carriedAsset.Class is not ("rail" or "road" or "wire" or "other") ||
                 !assets.HasSplineGeometry98(carriedAsset)))
                return null;
            return new(route.Carried, route.Offsets, spec.Height > 0f ? 8u : 0u) { LaneDirections98 = route.Directions };
        }

        if (!AuthoredChildOffsets.TryGetValue(asset.Kuid, out var offsets) ||
            !AuthoredChildResources.TryGetValue(asset.Kuid, out var carried)) return null;
        if (offsets.Length == 0)''')
edit("SurveyorBridgeAuthoring97f11.cs", '''            child.ChunkyTrack is null && child.Meshes.Count == 0)''',
     '''            !assets.HasSplineGeometry98(child))''')

edit("SurveyorEditorSession.cs",
     '''    .Where(p=>p.Value.ChunkyTrack is not null || p.Value.Meshes.Count > 0 &&''',
     '''    .Where(p=>p.Value.ChunkyTrack is not null || _actualScene18.Assets.HasSplineGeometry98(p.Value) &&''')
edit("SurveyorEditorSession.cs",
     '''    if (!_actualScene18.Assets.SplineAssets.TryGetValue(key,out var asset) || asset.ChunkyTrack is null && asset.Meshes.Count==0)''',
     '''    if (!_actualScene18.Assets.SplineAssets.TryGetValue(key,out var asset) || !_actualScene18.Assets.HasSplineGeometry98(asset) ||
        asset.Class is ("bridge" or "road-bridge") && BridgeGuideGeometry97f11.AuthoringPlan(_actualScene18.Assets, asset) is null)''')

edit("NativeEditedSnapshot93.cs",
     '''            if (!assets.SplineAssets.TryGetValue(key, out var asset) || asset.LocalBridge98 is null ||''',
     '''            if (!assets.SplineAssets.TryGetValue(key, out var asset) ||
                (asset.LocalBridge98 is null && assets.RouteBridgeConstruction98(key) is null) ||''')

edit("SurveyorSplinePlacement98.cs",
     '''        internal float[]? LocalBridgeOffsets98(string key) => _actual.SplineAssets.GetValueOrDefault(key)?.LocalBridge98?.Offsets;''',
     '''        internal float[]? LocalBridgeOffsets98(AuthoredRouteLink link) =>
            _actual.SplineAssets.GetValueOrDefault(link.Kuid)?.LocalBridge98?.Offsets ??
            (_actual.AuthoredRoute?.Links.ContainsKey(link.Id) == true ? null :
                _actual.RouteBridgeConstruction98(link.Kuid)?.Offsets);''')
edit("SurveyorSplinePlacement98.cs", '''                _actual.SplineAssets.TryGetValue(asset.LocalBridge98 is null ? plan.Carried.User + ":" + plan.Carried.Content :
                    LocalBridgeDefinition98.Wire(plan.Carried), out carried);''',
     '''                _actual.SplineAssets.TryGetValue(LocalBridgeDefinition98.Wire(plan.Carried), out carried);''')
for file, link in (("SurveyorTrackGraph.BridgeDraft98.cs", "bridge"),
                   ("SurveyorTrackGraph.BridgeOrientation98.cs", "owner"),
                   ("SurveyorTrackGraph.MoveBridge98.cs", "owner")):
    edit(file, f"LocalBridgeOffsets98({link}.Kuid)", f"LocalBridgeOffsets98({link})")

edit("SplineBuilder.ExternalRouteLod98.cs", '''        if (link.Kind == "rBkt")
        {
            if (asset.WireKuid != "63290:38022:0" || link.Children.Count != 1 ||
                source.Links[link.Children[0].Link].Kuid != "63290:38023")
                throw new InvalidDataException("Authored LOD bridge has a different carried-track owner.");
        }
        else if ((asset.WireKuid == "63290:38023:0") != source.CompositeParents.ContainsKey(link.Id))
            throw new InvalidDataException("Authored LOD rail has a different source placement owner.");''',
     '''        if (asset.AttachedSplines.ValueKind == System.Text.Json.JsonValueKind.Object)
        {
            if (link.Kind != "rBkt" || link.Children.Count != asset.AttachedSplines.EnumerateObject().Count())
                throw new InvalidDataException("Authored LOD bridge has a different carried-track owner.");
            for (int i = 0; i < link.Children.Count; ++i)
            {
                var child = asset.AttachedSplines.GetProperty(i.ToString(System.Globalization.CultureInfo.InvariantCulture))
                    .GetProperty("spline-kuid");
                var words = child.GetProperty("kuid").GetString()!.Split(':');
                int user = int.Parse(words[0], System.Globalization.CultureInfo.InvariantCulture);
                int revision = child.GetProperty("version").GetInt32();
                string wire = FormattableString.Invariant($"{(user & 0x1ffffff) | revision << 25}:{words[1]}");
                if (source.Links[link.Children[i].Link].Kuid != wire)
                    throw new InvalidDataException("Authored LOD bridge has a different carried-track resource.");
            }
        }
        else if (link.Kind != "tSkt")
            throw new InvalidDataException("Authored LOD rail has a different source placement owner.");''')

edit("SplineBuilder.ExternalRouteLod98.cs",
     '''        var curve = state.Curve ?? throw new InvalidDataException("External LOD source link has no native curve.");''',
     '''        EmitExternalRouteLodModules98(asset, terrain, state, position, modules);
    }

    internal static void EmitExternalRouteLodModules98(ExternalSplineLodAsset98 asset, TerrainData terrain,
        NativePortCurveState state, Func<float, Vector3> position, List<ExternalSplineLodModule98> modules)
    {
        var curve = state.Curve ?? throw new InvalidDataException("External LOD source link has no native curve.");''')

edit("SurveyorSplinePlacement98.cs",
     '''    internal sealed record SurveyorDraftMesh98(NativePortCurveState Guide, IReadOnlyList<SurveyorSourceMesh20> Meshes);''',
     '''    internal sealed record SurveyorDraftMesh98(NativePortCurveState Guide, IReadOnlyList<SurveyorSourceMesh20> Meshes,
        IReadOnlyList<ExternalSplineLodModule98> ExternalLod);''')
edit("SurveyorSplinePlacement98.cs",
     '''            var meshes = new List<SurveyorSourceMesh20>();''',
     '''            var meshes = new List<SurveyorSourceMesh20>();
            var externalLod = new List<ExternalSplineLodModule98>();''')
edit("SurveyorSplinePlacement98.cs", '''                return new(main,meshes);''',
     '''                return new(main, meshes, externalLod);''')
edit("SurveyorSplinePlacement98.cs", '''            return new(main, meshes);''',
     '''            return new(main, meshes, externalLod);''')
edit("SurveyorSplinePlacement98.cs",
     '''                var link = original ?? new AuthoredRouteLink(0, 0, 1, 0, bridge ? "rBkt" : "tSkt", selected.Kuid, 0, []);''',
     '''                if (_actual.ExternalSplineLod98?.Styles.TryGetValue(selected.Kuid, out var lod) == true)
                {
                    // The committed renderer still owns existing neighbours during a draft.
                    if (original is null)
                        SplineBuilder.EmitExternalRouteLodModules98(lod, _terrain, state, arc =>
                        {
                            uint sector = state.Sector;
                            var local = Project(ref sector, curve.PositionAt(arc));
                            return PlacementWorld98(sector, local);
                        }, externalLod);
                    return;
                }
                var link = original ?? new AuthoredRouteLink(0, 0, 1, 0, bridge ? "rBkt" : "tSkt", selected.Kuid, 0, []);''')
edit("SurveyorSplinePlacement98.cs",
     '''        private SurveyorPlacementNeighbourWorld98? _placementNeighbourWorld98;''',
     '''        private SurveyorPlacementNeighbourWorld98? _placementNeighbourWorld98;
        private ExternalSplineLodDraw98? _placementExternalLod98;''')
edit("SurveyorSplinePlacement98.cs", '''            _placementNeighbourWorld98 = null;
            _placementPick98''', '''            _placementNeighbourWorld98 = null;
            _placementExternalLod98?.Dispose();
            _placementExternalLod98 = null;
            _placementPick98''')
edit("SurveyorSplinePlacement98.cs", '''                (prepareWorld || _placementMeshes98.Count == 0))''',
     '''                (prepareWorld || (_placementMeshes98.Count == 0 && _placementExternalLod98 is null)))''')
edit("SurveyorSplinePlacement98.cs", '''                    _placementNeighbourWorld98 = null;
                    try''', '''                    _placementNeighbourWorld98 = null;
                    _placementExternalLod98?.Dispose();
                    _placementExternalLod98 = null;
                    try''')
edit("SurveyorSplinePlacement98.cs", '''                        _placementNeighbourWorld98 = editor.BuildPlacementNeighbourWorld98(_placementGeometry98);''',
     '''                        _placementNeighbourWorld98 = editor.BuildPlacementNeighbourWorld98(_placementGeometry98);
                        if (_placementGeometry98.ExternalLod.Count != 0)
                            _placementExternalLod98 = scene.CreateExternalSplineLodDraw98(_placementGeometry98.ExternalLod);''')
edit("SurveyorSplinePlacement98.cs", '''                        DebugLog.Add(DebugSeverity.Warning, "surveyor98", "Spline draft unavailable: " + error.Message);''',
     '''                        _placementNeighbourWorld98?.Dispose();
                        _placementNeighbourWorld98 = null;
                        _placementExternalLod98?.Dispose();
                        _placementExternalLod98 = null;
                        _placementGeometry98 = null;
                        DebugLog.Add(DebugSeverity.Warning, "surveyor98", "Spline draft unavailable: " + error.Message);''')
edit("SurveyorSplinePlacement98.cs", '''                if (_placementMeshes98.Count == 0) return;''',
     '''                if (_placementMeshes98.Count == 0 && _placementExternalLod98 is null) return;''')
edit("SurveyorSplinePlacement98.cs", '''                    renderer.DrawSurveyorSplineDraft98(scene, _placementMeshes98,
                        _camera.ViewMatrix * _camera.ProjectionMatrix(aspect), depthWrite);''',
     '''                    var viewProjection = _camera.ViewMatrix * _camera.ProjectionMatrix(aspect);
                    renderer.DrawSurveyorSplineDraft98(scene, _placementMeshes98, viewProjection, depthWrite);
                    if (_placementExternalLod98 is { } external && scene.Assets.ExternalSplineLod98 is { } lod)
                        renderer.DrawExternalSplineLod98(external,
                            ExternalSplineLodView98.FromObserver(_camera.Position, 0, Renderer.TrackDetail94 * .5f, 0),
                            Frustum.FromViewProj(viewProjection), false, lod.Climate);''')
