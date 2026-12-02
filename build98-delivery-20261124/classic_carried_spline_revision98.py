"""Bind Classic carried spline geometry while preserving the authored save key."""

edit("LocalBridgeAddons98.cs", '''    private static LocalBridgeDefinition98 ReadLocalBridge98(JsonElement spline, string root,
''', '''    private static Dictionary<string, SplineAssetInfo> ClassicCarriedSplineAliases98(
        IReadOnlyDictionary<string, SplineAssetInfo> splines, ExternalRouteSplineLods98? lods)
    {
        var aliases = new Dictionary<string, SplineAssetInfo>(StringComparer.Ordinal);
        var requests = splines.Values.Select(spline => spline.LocalBridge98)
            .OfType<LocalBridgeDefinition98>().Where(bridge => bridge.Offsets.Length != 0)
            .Select(bridge => bridge.Carried).Distinct();
        foreach (var request in requests)
        {
            string wire = LocalBridgeDefinition98.Wire(request);
            if (!splines.ContainsKey(wire) && ResolveClassicCarriedSpline98(splines, request, lods) is { } provider)
                aliases.Add(wire, provider);
        }
        return aliases;
    }

    private static SplineAssetInfo? ResolveClassicCarriedSpline98(
        IReadOnlyDictionary<string, SplineAssetInfo> splines, SurveyorNativeKuid requested, ExternalRouteSplineLods98? lods)
    {
        if (splines.TryGetValue(LocalBridgeDefinition98.Wire(requested), out var exact))
            return HasCarriedGeometry(exact) ? exact : null;
        if (requested.Version != 0) return null;

        // ANG1 resolves the pylon's revision-zero KUID to the physical wire,
        // while the track writer keeps the originally requested lane key.
        string suffix = ":" + requested.Content.ToString(System.Globalization.CultureInfo.InvariantCulture);
        SplineAssetInfo? selected = null;
        foreach (var (wire, asset) in splines)
        {
            if (!wire.EndsWith(suffix, StringComparison.Ordinal) ||
                !int.TryParse(wire.AsSpan(0, wire.Length - suffix.Length),
                    System.Globalization.NumberStyles.AllowLeadingSign, System.Globalization.CultureInfo.InvariantCulture,
                    out int packedUser)) continue;
            var candidate = new SurveyorNativeKuid(requested.Content, unchecked((uint)packedUser));
            if (candidate.User != requested.User) continue;
            if (selected is not null) return null;
            selected = asset;
        }
        return selected is not null && HasCarriedGeometry(selected) ? selected : null;

        bool HasCarriedGeometry(SplineAssetInfo spline) => spline.Class is ("rail" or "road" or "wire" or "other") &&
            (spline.ChunkyTrack is not null || spline.Meshes.Count != 0 || lods?.Styles.ContainsKey(spline.Kuid) == true);
    }

    private static LocalBridgeDefinition98 ReadLocalBridge98(JsonElement spline, string root,
''')

edit("AssetLoader.cs", '''#endif
        var preparedVehicles98 = LoadPreparedVehicles98(addonStateDir, assetsDir, meshes, materials, textures);''', '''#endif
        var carriedSplineAliases98 = ClassicCarriedSplineAliases98(splineAssets, externalSplineLod98);
        foreach (var (requested, provider) in carriedSplineAliases98)
            splineAssets.Add(requested, provider);
        var preparedVehicles98 = LoadPreparedVehicles98(addonStateDir, assetsDir, meshes, materials, textures);''')

edit("AssetLoader.cs", '''            SplineAssets = splineAssets,
            LocalAddons98 = localAddons98,''', '''            SplineAssets = splineAssets,
            CarriedSplineAliases98 = carriedSplineAliases98.Keys.ToHashSet(StringComparer.Ordinal),
            LocalAddons98 = localAddons98,''')

edit("AssetLoader.cs", '''                SplineAssets = splineAssets.Count,
''', '''                SplineAssets = splineAssets.Count - carriedSplineAliases98.Count,
''')

edit("LocalKuidAddons98.cs", '''    internal LocalKuidAddons98 LocalAddons98 { get; init; } = LocalKuidAddons98.Empty;
''', '''    internal LocalKuidAddons98 LocalAddons98 { get; init; } = LocalKuidAddons98.Empty;
    internal IReadOnlySet<string> CarriedSplineAliases98 { get; init; } = new HashSet<string>();
''')

edit("SurveyorEditorSession.cs", '''public IReadOnlyList<SurveyorNativeKuid> TrackPalette18=>_actualScene18.Assets.SplineAssets
    .Where(p=>p.Value.ChunkyTrack is not null || _actualScene18.Assets.HasSplineGeometry98(p.Value) &&''',
'''public IReadOnlyList<SurveyorNativeKuid> TrackPalette18=>_actualScene18.Assets.SplineAssets
    .Where(p => !_actualScene18.Assets.CarriedSplineAliases98.Contains(p.Key))
    .Where(p=>p.Value.ChunkyTrack is not null || _actualScene18.Assets.HasSplineGeometry98(p.Value) &&''')
