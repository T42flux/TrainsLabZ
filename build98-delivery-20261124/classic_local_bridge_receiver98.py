"""Bind complete prepared bridge definitions to ordinary local add-on and track consumers."""

add("LocalBridgeAddons98.cs")

edit("SceneData.cs", '''    internal bool[] BridgeLaneDirections98 { get; init; } = [];
''', '''    internal bool[] BridgeLaneDirections98 { get; init; } = [];
    internal LocalBridgeDefinition98? LocalBridge98 { get; init; }
''')

edit("LocalKuidAddons98.cs", '''                var info = ReadLocalSpline98(row.GetProperty("spline"), wire, name, meshes.Count, localMeshes.Count);
''', '''                var spline = row.GetProperty("spline");
                var bridge = spline.TryGetProperty("bridge", out _)
                    ? ReadLocalBridge98(spline, root, key, name) : null;
                var info = ReadLocalSpline98(spline, wire, name, meshes.Count, localMeshes.Count, bridge);
''')

edit("LocalKuidAddons98.cs", '''    private static SplineAssetInfo ReadLocalSpline98(JsonElement row, string wire, string name, int offset, int count)
''', '''    private static SplineAssetInfo ReadLocalSpline98(JsonElement row, string wire, string name, int offset, int count,
        LocalBridgeDefinition98? bridge = null)
''')

edit("LocalKuidAddons98.cs", '''        if (clazz is not ("rail" or "road" or "fence" or "wire" or "trees" or "other") ||
''', '''        if (clazz is not ("rail" or "road" or "fence" or "wire" or "trees" or "other" or "bridge") ||
            (clazz == "bridge") != (bridge is not null) ||
''')

# Limit the Spline flag edit to the exact property, so other metadata additions in the same initializer survive.
edit("LocalKuidAddons98.cs", '''Username = name, Spline = true, SegmentLengthM = length, Meshes = meshes,''',
     '''Username = name, Spline = bridge is null, SegmentLengthM = length, Meshes = meshes,''')

edit("LocalKuidAddons98.cs", '''            IsTrack97f11 = clazz == "rail", GroundedOffsetM = grounded
''', '''            IsTrack97f11 = bridge is null ? clazz == "rail" : bridge.IsTrack, GroundedOffsetM = grounded,
            IsRoadSnap98 = bridge?.IsRoad, IsTunnelSnap98 = bridge?.IsTunnel == true,
            LocalBridge98 = bridge,
            BridgeLaneDirections98 = bridge is null ? [] : ReadBridgeLaneDirections98(row.GetProperty("bridge")),
''')

edit("AssetLoader.cs", '''            SourceBridgeSpecifications = mapMan.TryGetProperty("externalBridgeSpecs98", out JsonElement externalBridges)
                ? SourceBridgeSpecifications.LoadExternal98(mapDir, mapId, authoredRoute, externalBridges)
                : SourceBridgeSpecifications.LoadOptional(assetsDir,mapId,authoredRoute),
''', '''            SourceBridgeSpecifications = SourceBridgeSpecifications.IncludeLocalBridges98(
                mapMan.TryGetProperty("externalBridgeSpecs98", out JsonElement externalBridges)
                    ? SourceBridgeSpecifications.LoadExternal98(mapDir, mapId, authoredRoute, externalBridges)
                    : SourceBridgeSpecifications.LoadOptional(assetsDir,mapId,authoredRoute),
                mapId, authoredRoute, splineAssets),
''')

edit("SourceBridgeSpecifications.cs", '''    /// <summary>build96: Surveyor-edited track of a registered map (each bridge still needs its KUID specification).</summary>
''', '''    internal static SourceBridgeSpecifications? IncludeLocalBridges98(SourceBridgeSpecifications? original,
        string map, AuthoredRouteData? source, IReadOnlyDictionary<string, SplineAssetInfo> splines)
    {
        var installed = splines.Values.Where(asset => asset.LocalBridge98 is not null).ToArray();
        if (installed.Length == 0 || source is null) return original;
        if (original is null && source.Links.Values.Any(link => link.Kind == "rBkt"))
            throw new InvalidDataException("Original bridge specifications are required before adding local bridges.");
        var routes = original?.routes.ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal) ??
            new Dictionary<string, string>(StringComparer.Ordinal) { [map] = source.Sha256 };
        var specs = original?.Specifications.ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal) ??
            new Dictionary<string, Specification>(StringComparer.Ordinal);
        foreach (var asset in installed)
        {
            var bridge = asset.LocalBridge98!;
            if (!specs.TryAdd(asset.Kuid, new(bridge.Height, "bridge", bridge.SourceSha256)))
                throw new InvalidDataException("Local bridge collides with an original bridge specification: " + asset.Kuid);
        }
        return new(routes, specs);
    }

    /// <summary>build96: Surveyor-edited track of a registered map (each bridge still needs its KUID specification).</summary>
''')

edit("SurveyorBridgeAuthoring97f11.cs", '''        if (asset.Class is not ("bridge" or "road-bridge") ||
''', '''        if (asset.LocalBridge98 is { } local)
        {
            if (local.Offsets.Length != 0 &&
                (!assets.SplineAssets.TryGetValue(LocalBridgeDefinition98.Wire(local.Carried), out var carriedAsset) ||
                 carriedAsset.Class is not ("rail" or "road" or "wire" or "other") ||
                 carriedAsset.ChunkyTrack is null && carriedAsset.Meshes.Count == 0))
                return null;
            return new(local.Carried, local.Offsets, local.Flags) { LaneDirections98 = asset.BridgeLaneDirections98 };
        }
        if (asset.Class is not ("bridge" or "road-bridge") ||
''')

edit("NativeTopologyGraph93.cs", '''            string carriedKuid = $"{bridge.Carried.User}:{bridge.Carried.Content}";
''', '''            string carriedKuid = asset.LocalBridge98 is null ? $"{bridge.Carried.User}:{bridge.Carried.Content}" :
                LocalBridgeDefinition98.Wire(bridge.Carried);
''')

edit("SurveyorEditorSession.Preview96.cs", '''        => _actualScene18.Assets.SplineAssets.TryGetValue(key.User + ":" + key.Content, out var asset) ? asset : null;
''', '''    {
        var splines = _actualScene18.Assets.SplineAssets;
        if (splines.TryGetValue(LocalBridgeDefinition98.Wire(key), out var exact)) return exact;
        return splines.TryGetValue(key.User + ":" + key.Content, out var asset) && asset.LocalBridge98 is null ? asset : null;
    }
''')

edit("SurveyorEditorSession.Tools96.cs", '''        string laneKey = $"{plan.Carried.User}:{plan.Carried.Content}";
''', '''        string laneKey = SplineAsset96(key)?.LocalBridge98 is not null
            ? TrainzLab.Assets.LocalBridgeDefinition98.Wire(plan.Carried) : $"{plan.Carried.User}:{plan.Carried.Content}";
''')

edit("SurveyorEditorSession.Tools96.cs", '''        if (!_actualScene18.Assets.SplineAssets.TryGetValue(key.User + ":" + key.Content, out var asset)) return "";
        if (asset.Class is "bridge" or "road-bridge")
''', '''        if (SplineAsset96(key) is not { } asset) return "";
        if (asset.LocalBridge98 is { } bridge && bridge.Offsets.Length != 0)
            return _actualScene18.Assets.SplineAssets.GetValueOrDefault(
                TrainzLab.Assets.LocalBridgeDefinition98.Wire(bridge.Carried))?.Class ?? asset.Class;
        if (asset.Class is "bridge" or "road-bridge")
''')

edit("RosworthEditorGeometry97f11.cs", '''            Text(asset.CarriedClass97f11);
''', '''            Text(asset.CarriedClass97f11);
            if (asset.LocalBridge98 is { } bridge) Text(bridge.SourceSha256);
''')

edit("TrainzLabWindow.SplineRibbon97f10.cs", '''        var offsets = BridgeGuideGeometry97f11.ChildOffsets(kuid, UsesTwoBridgeGuides97f11(spline));
''', '''        ReadOnlySpan<float> offsets = spline.LocalBridge98 is { } local ? local.Offsets :
            BridgeGuideGeometry97f11.ChildOffsets(kuid, UsesTwoBridgeGuides97f11(spline));
''')

edit("TrainzLabWindow.SplineRibbon97f10.cs", '''        if (BridgeGuideGeometry97f11.UsesAuthoredChildren(kuid)) DrawBand(0f);
''', '''        if (spline.LocalBridge98 is not null || BridgeGuideGeometry97f11.UsesAuthoredChildren(kuid)) DrawBand(0f);
''')

edit("SurveyorSplinePlacement98.cs", '''    public sealed partial class SurveyorSourceGeometry20
    {
''', '''    public sealed partial class SurveyorSourceGeometry20
    {
        internal float[]? LocalBridgeOffsets98(string key) => _actual.SplineAssets.GetValueOrDefault(key)?.LocalBridge98?.Offsets;

''')

edit("SurveyorSplinePlacement98.cs", '''            float? parentHeight = plan is null ? null : _actual.SourceBridgeSpecifications!.Specifications[asset.Kuid].Height;
''', '''            float? parentHeight = plan is null ? null : asset.LocalBridge98?.Height ??
                _actual.SourceBridgeSpecifications!.Specifications[asset.Kuid].Height;
''')

edit("SurveyorSplinePlacement98.cs", '''            if (plan is { Offsets.Length: > 0 })
                _actual.SplineAssets.TryGetValue(plan.Carried.User + ":" + plan.Carried.Content, out carried);
''', '''            if (plan is { Offsets.Length: > 0 })
                _actual.SplineAssets.TryGetValue(asset.LocalBridge98 is null ? plan.Carried.User + ":" + plan.Carried.Content :
                    LocalBridgeDefinition98.Wire(plan.Carried), out carried);
''')

edit("SurveyorTrackGraph.BridgeDraft98.cs", '''            if (BridgeGuideGeometry97f11.UsesAuthoredChildren(bridge.Kuid))
                RefitBridgeLanes98(held.Rows,held.Source,held.Curves,bridge,
                    BridgeGuideGeometry97f11.ChildOffsets(bridge.Kuid,legacyTwoBands:false));''', '''            var installedOffsets = _source20?.LocalBridgeOffsets98(bridge.Kuid);
            if (installedOffsets is not null || BridgeGuideGeometry97f11.UsesAuthoredChildren(bridge.Kuid))
                RefitBridgeLanes98(held.Rows,held.Source,held.Curves,bridge, installedOffsets is not null ? installedOffsets :
                    BridgeGuideGeometry97f11.ChildOffsets(bridge.Kuid,legacyTwoBands:false));''')

edit("SurveyorTrackGraph.BridgeOrientation98.cs", '''        if (BridgeGuideGeometry97f11.UsesAuthoredChildren(owner.Kuid))
            RefitBridgeLanes98(model,source,curves,owner,
                BridgeGuideGeometry97f11.ChildOffsets(owner.Kuid,legacyTwoBands:false),''', '''        var installedOffsets = _source20?.LocalBridgeOffsets98(owner.Kuid);
        if (installedOffsets is not null || BridgeGuideGeometry97f11.UsesAuthoredChildren(owner.Kuid))
            RefitBridgeLanes98(model,source,curves,owner, installedOffsets is not null ? installedOffsets :
                BridgeGuideGeometry97f11.ChildOffsets(owner.Kuid,legacyTwoBands:false),''')

edit("SurveyorTrackGraph.MoveBridge98.cs", '''                if(BridgeGuideGeometry97f11.UsesAuthoredChildren(owner.Kuid))
                    RefitBridgeLanes98(model,source,curves,owner,
                        BridgeGuideGeometry97f11.ChildOffsets(owner.Kuid,legacyTwoBands:false),''', '''                var installedOffsets = geometry.LocalBridgeOffsets98(owner.Kuid);
                if(installedOffsets is not null || BridgeGuideGeometry97f11.UsesAuthoredChildren(owner.Kuid))
                    RefitBridgeLanes98(model,source,curves,owner, installedOffsets is not null ? installedOffsets :
                        BridgeGuideGeometry97f11.ChildOffsets(owner.Kuid,legacyTwoBands:false),''')

edit("NativeEditedSnapshot93.cs", '''        bool allowNewBookmark98,bool routeOnly98)
''', '''        bool allowNewBookmark98,bool routeOnly98,bool admitInstalledBridges98=false)
''')

edit("NativeEditedSnapshot93.cs", '''        RouteTrack=new(original["route/mapfile.trk"],current["route/mapfile.trk"],false,RemainingDomains93);SessionTrack=new(original["session/profile.trk"],current["session/profile.trk"],true,RemainingDomains93);
''', '''        RouteTrack=new(original["route/mapfile.trk"],current["route/mapfile.trk"],false,RemainingDomains93,admitInstalledBridges98);
        SessionTrack=new(original["session/profile.trk"],current["session/profile.trk"],true,RemainingDomains93,admitInstalledBridges98);
''')

edit("NativeEditedSnapshot93.cs", '''    public NativeTrackBank93(byte[] original,byte[] current,bool session,NativeDomainBundle93? combinedAuthority=null)
''', '''    public NativeTrackBank93(byte[] original,byte[] current,bool session,NativeDomainBundle93? combinedAuthority=null)
        : this(original,current,session,combinedAuthority,false) { }

    internal NativeTrackBank93(byte[] original,byte[] current,bool session,NativeDomainBundle93? combinedAuthority,
        bool admitInstalledBridges98)
''')

edit("NativeEditedSnapshot93.cs", '''            ValidateAddedBridge97f11(parent,Record(current,parent),current,links,added,carried);
''', '''            ValidateAddedBridge97f11(parent,Record(current,parent),current,links,added,carried,admitInstalledBridges98);
''')

edit("NativeEditedSnapshot93.cs", '''    private static void ValidateAddedBridge97f11(SurveyorNativeRecord row, byte[] parent, byte[] current,
        IReadOnlyDictionary<uint, SurveyorNativeRecord> links, IReadOnlySet<uint> added, HashSet<uint> children)
''', '''    private sealed record InstalledBridge98(SurveyorNativeKuid Asset, uint Flags, SurveyorNativeKuid[] Children);
    private readonly List<InstalledBridge98> installedBridges98 = [];

    internal void RequireInstalledBridges98(TrainzLab.Assets.SceneAssets assets)
    {
        foreach (var row in installedBridges98)
        {
            string key = TrainzLab.Assets.LocalBridgeDefinition98.Wire(row.Asset);
            if (!assets.SplineAssets.TryGetValue(key, out var asset) || asset.LocalBridge98 is null ||
                BridgeGuideGeometry97f11.AuthoringPlan(assets, asset) is not { } plan ||
                plan.Flags != row.Flags || plan.Offsets.Length != row.Children.Length ||
                row.Children.Any(child => child != plan.Carried))
                throw new InvalidDataException("Added native bridge differs from its installed construction source: " + row.Asset);
        }
    }

    private void ValidateAddedBridge97f11(SurveyorNativeRecord row, byte[] parent, byte[] current,
        IReadOnlyDictionary<uint, SurveyorNativeRecord> links, IReadOnlySet<uint> added, HashSet<uint> children,
        bool admitInstalledBridges98)
''')

edit("NativeEditedSnapshot93.cs", '''        int countOffset=SurveyorTrackWire98.EmptyLabelEnd(parent,49);
        if (countOffset<0 || !BridgeGuideGeometry97f11.TryNativeConstructor97f11(Wire(row.Asset), out var carried,
                out int laneCount, out uint flags) ||
            parent.Length != countOffset + 1 + 12 * laneCount || Word(parent, 20) != 3 || Word(parent, 24) != 6 ||
            !EmbeddedKuid(parent, 36, row.Asset) || (Word(parent, 44) & ~0x30u) != flags ||
            parent[countOffset] != laneCount)
            throw new InvalidDataException("Added native bridge differs from its original constructor fields.");

        uint parentFlags = Word(parent,44);
''', '''        int countOffset=SurveyorTrackWire98.EmptyLabelEnd(parent,49);
        if (countOffset < 0 || countOffset >= parent.Length)
            throw new InvalidDataException("Added native bridge has an invalid lane table extent.");
        // Preserve the established built-in identity rule. Exact local revisions are checked against their installed source.
        bool stock = BridgeGuideGeometry97f11.TryNativeConstructor97f11(Wire(row.Asset), out var carried,
            out int laneCount, out uint flags);
        uint parentFlags = Word(parent,44);
        if (!stock && admitInstalledBridges98)
        {
            laneCount = parent[countOffset];
            flags = parentFlags & ~0x30u;
        }
        if ((!stock && !admitInstalledBridges98) || (!stock && flags is not (0u or 8u)) ||
            parent.Length != countOffset + 1 + 12 * laneCount || Word(parent, 20) != 3 || Word(parent, 24) != 6 ||
            !EmbeddedKuid(parent, 36, row.Asset) || (parentFlags & ~0x30u) != flags || parent[countOffset] != laneCount)
            throw new InvalidDataException("Added native bridge differs from its original constructor fields.");

        var installed = stock ? null : new SurveyorNativeKuid[laneCount];
''')

edit("NativeEditedSnapshot93.cs", '''                carriedRow.Tag != 0x746b5374 || Wire(carriedRow.Asset) != carried)
                throw new InvalidDataException("Added native bridge has a foreign or missing carried track.");
            byte[] child = Record(current, carriedRow);
''', '''                carriedRow.Tag != 0x746b5374 || stock && Wire(carriedRow.Asset) != carried)
                throw new InvalidDataException("Added native bridge has a foreign or missing carried track.");
            if (installed is not null) installed[lane] = carriedRow.Asset;
            byte[] child = Record(current, carriedRow);
''')

edit("NativeEditedSnapshot93.cs", '''                throw new InvalidDataException("Added native bridge has inconsistent carried track endpoints or layer.");
        }
    }
''', '''                throw new InvalidDataException("Added native bridge has inconsistent carried track endpoints or layer.");
        }
        if (installed is not null) installedBridges98.Add(new(row.Asset, flags, installed));
    }
''')

edit("UserNativeTopologyInput93.cs", '''        Snapshot=new(original,current,mapId==NativeRouteContent111.NewRoute97f1,remaining?.RouteOnly98 == true);Composition=new(Snapshot.RouteTrack,Snapshot.SessionTrack);
''', '''        Snapshot=new(original,current,mapId==NativeRouteContent111.NewRoute97f1,remaining?.RouteOnly98 == true,admitInstalledBridges98:true);
        Composition=new(Snapshot.RouteTrack,Snapshot.SessionTrack);
''')

edit("UserNativeTopologyInput93.cs", '''        string directory=Path.Combine(sceneRoot,"maps",map);
''', '''#if TRAINZLAB_SURVEYOR_90S1
        Snapshot.RouteTrack.RequireInstalledBridges98(original);
        Snapshot.SessionTrack.RequireInstalledBridges98(original);
#endif
        string directory=Path.Combine(sceneRoot,"maps",map);
''')
