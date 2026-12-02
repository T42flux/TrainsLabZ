"""Supplier edits added with wq.py."""

edit('AssetLoader.cs', r'''        if (!mapMan.TryGetProperty("splineClasses", out JsonElement splineClasses))
            throw new InvalidDataException(
                "map manifest has no splineClasses block (report 19 data missing)");
        // The rail class carries the game's own TrackBridge links, so its style
        // table includes bridge KUIDS (-1:1024/-1:101166/-1:110000): they are
        // rail infrastructure, accepted here and drawn by SplineBuilder
        // (rails continue across the run; bridges2 owns the modules).
        var highlandStyleKeys = ReadHighlandSplineAdmission98(mapDir, catalogDir, mapMan);
        HashSet<string> railStyleKuids = KuidSet(splineAssets, "rail");
        if (highlandStyleKeys is { } highlandKeys) railStyleKuids.UnionWith(highlandKeys.Rail);
        foreach ((string kuid, SplineAssetInfo info) in splineAssets)
            if (info.Class == "bridge")
                railStyleKuids.Add(kuid);
        List<SplineStyleRun> trackStyles = LoadStyles(
            MapPath(StyleFile(splineClasses, "rail")), track.VertexCount,
            railStyleKuids);
        // struct22 carries the -1:1058 Road_SteelBridge link as its own run;
        // the asset is catalog class 'bridge' (the deck is placed by the
        // engine road-bridge path), so bridge-class KUIDS are accepted on the
        // road side exactly like the rail side accepts the rail bridge styles.
        HashSet<string> roadStyleKuids = KuidSet(splineAssets, "road");
        foreach ((string kuid, SplineAssetInfo info) in splineAssets)
            if (info.Class == "bridge")
                roadStyleKuids.Add(kuid);
        List<SplineStyleRun> roadStyles = roads is null
            ? new List<SplineStyleRun>()
            : LoadStyles(MapPath(StyleFile(splineClasses, "road")), roads.VertexCount,
                roadStyleKuids);
        List<SplineStyleRun> fenceStyles = fences is null
            ? new List<SplineStyleRun>()
            : LoadStyles(MapPath(StyleFile(splineClasses, "fence")), fences.VertexCount,
                KuidSet(splineAssets, "fence"));
        List<SplineStyleRun> wireStyles = wires is null
            ? new List<SplineStyleRun>()
            : LoadStyles(MapPath(StyleFile(splineClasses, "wire")), wires.VertexCount,
                KuidSet(splineAssets, "wire"));
        List<SplineStyleRun> treeStyles = trees is null
            ? new List<SplineStyleRun>()
            : LoadStyles(MapPath(StyleFile(splineClasses, "trees")), trees.VertexCount,
                KuidSet(splineAssets, "trees"));

        var otherStyleKuids = KuidSet(splineAssets, "other");
        if (highlandStyleKeys is { } highlandOther) otherStyleKuids.UnionWith(highlandOther.Other);
        List<SplineStyleRun> otherStyles = other is null ? new() : LoadStyles(
            MapPath(StyleFile(splineClasses, "other")), other.VertexCount, otherStyleKuids);''',
    r'''''')

edit('AssetLoader.cs', r'''        LoadOriginalSplineSupplement98(catalogDir, materials, meshes, textures, splineAssets);''',
    r'''        LoadOriginalSplineSupplement98(catalogDir, materials, meshes, textures, splineAssets);
        if (!mapMan.TryGetProperty("splineClasses", out JsonElement splineClasses))
            throw new InvalidDataException(
                "map manifest has no splineClasses block (report 19 data missing)");
        // The rail class carries the game's own TrackBridge links, so its style
        // table includes bridge KUIDS (-1:1024/-1:101166/-1:110000): they are
        // rail infrastructure, accepted here and drawn by SplineBuilder
        // (rails continue across the run; bridges2 owns the modules).
        var highlandStyleKeys = ReadHighlandSplineAdmission98(mapDir, catalogDir, mapMan);
        HashSet<string> railStyleKuids = KuidSet(splineAssets, "rail");
        if (highlandStyleKeys is { } highlandKeys) railStyleKuids.UnionWith(highlandKeys.Rail);
        foreach ((string kuid, SplineAssetInfo info) in splineAssets)
            if (info.Class == "bridge")
                railStyleKuids.Add(kuid);
        List<SplineStyleRun> trackStyles = LoadStyles(
            MapPath(StyleFile(splineClasses, "rail")), track.VertexCount,
            railStyleKuids);
        // struct22 carries the -1:1058 Road_SteelBridge link as its own run;
        // the asset is catalog class 'bridge' (the deck is placed by the
        // engine road-bridge path), so bridge-class KUIDS are accepted on the
        // road side exactly like the rail side accepts the rail bridge styles.
        HashSet<string> roadStyleKuids = KuidSet(splineAssets, "road");
        foreach ((string kuid, SplineAssetInfo info) in splineAssets)
            if (info.Class == "bridge")
                roadStyleKuids.Add(kuid);
        List<SplineStyleRun> roadStyles = roads is null
            ? new List<SplineStyleRun>()
            : LoadStyles(MapPath(StyleFile(splineClasses, "road")), roads.VertexCount,
                roadStyleKuids);
        List<SplineStyleRun> fenceStyles = fences is null
            ? new List<SplineStyleRun>()
            : LoadStyles(MapPath(StyleFile(splineClasses, "fence")), fences.VertexCount,
                KuidSet(splineAssets, "fence"));
        List<SplineStyleRun> wireStyles = wires is null
            ? new List<SplineStyleRun>()
            : LoadStyles(MapPath(StyleFile(splineClasses, "wire")), wires.VertexCount,
                KuidSet(splineAssets, "wire"));
        List<SplineStyleRun> treeStyles = trees is null
            ? new List<SplineStyleRun>()
            : LoadStyles(MapPath(StyleFile(splineClasses, "trees")), trees.VertexCount,
                KuidSet(splineAssets, "trees"));

        var otherStyleKuids = KuidSet(splineAssets, "other");
        if (highlandStyleKeys is { } highlandOther) otherStyleKuids.UnionWith(highlandOther.Other);
        List<SplineStyleRun> otherStyles = other is null ? new() : LoadStyles(
            MapPath(StyleFile(splineClasses, "other")), other.VertexCount, otherStyleKuids);''')

edit('AssetLoader.cs', r'''        List<BridgeSpan2> bridges2 = structures is null
            ? new List<BridgeSpan2>() : LoadBridges2(MapFile("bridges2"), track.VertexCount);''',
    r'''        // Authored spline bridges use their own mesh catalogue and span bank.
        // The structures panel supplies fallback bridge and portal materials.
        bool hasBridgeSpans = structures is not null || mapMan.TryGetProperty("bridges2", out _);
        List<BridgeSpan2> bridges2 = hasBridgeSpans
            ? LoadBridges2(MapFile("bridges2"), track.VertexCount) : new();''')

edit('AssetLoader.cs', r'''        if (structures is not null)
        {
            Snapshot(Contract.Bridges2, bridges2.Count, "contract bridges2 spans");
            Snapshot(Contract.LegacyBridges, legacyBridges.Count, "contract legacy bridges");''',
    r'''        if (hasBridgeSpans)
            Snapshot(Contract.Bridges2, bridges2.Count, "contract bridges2 spans");
        if (structures is not null)
        {
            Snapshot(Contract.LegacyBridges, legacyBridges.Count, "contract legacy bridges");''')
