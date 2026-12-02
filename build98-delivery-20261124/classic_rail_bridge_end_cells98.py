"""Preserve authored end cells on legacy one-lane rail BridgeSpecs."""

bridge = 'ClassicSourceBridge98.cs'
edit(bridge, r'''            Default("bendy", 1f);''',
    r'''            float bendy = RawSpline.Number(config.GetValueOrDefault("bendy", 1), "bendy");''')
edit(bridge, r'''            var bridge = new LocalBridgeDefinition98(height, carried, offsets, Flag("istrack"), Flag("isroad"),
                Flag("istunnel") == true, Hash(bytes), endLength, castsShadows);
            float? grounded = config.TryGetValue("grounded", out var grounding) ? RawSpline.Number(grounding, "grounded") : null;
            return new(key, name, Text(config, "type") ?? "", length, RawSpline.Integer(config, "upright"),''',
    r'''            bool? isTrack = Flag("istrack"), isRoad = Flag("isroad");
            bool isTunnel = Flag("istunnel") == true;
            string type = Text(config, "type") ?? "";
            int upright = RawSpline.Integer(config, "upright");
            bool legacyRailEndCells = bendy == 0f;
            string normalizedType = type.Trim().ToLowerInvariant();
            if (bendy is not (0f or 1f) || legacyRailEndCells && (isTrack != true || isRoad == true || isTunnel ||
                height >= 0f || endLength <= 0f || length < .1f || offsets.Length != 1 || alias.HasValue || upright != 0 ||
                normalizedType is not ("bridge" or "bridges")))
                throw new InvalidDataException("Classic bridge field requires its own runtime support: bendy");
            var bridge = new LocalBridgeDefinition98(height, carried, offsets, isTrack, isRoad, isTunnel,
                Hash(bytes), endLength, castsShadows, legacyRailEndCells);
            float? grounded = config.TryGetValue("grounded", out var grounding) ? RawSpline.Number(grounding, "grounded") : null;
            return new(key, name, type, length, upright,''')
edit(bridge, r'''    bool? CastsShadows = null)
{
    internal uint Flags''',
    r'''    bool? CastsShadows = null, bool UsesLegacyRailEndCells = false)
{
    internal uint Flags''')

runtime = 'SplineBuilder.cs'
edit(runtime, r'''    private static bool ApplyClassicBridgeCells98(SplineAssetInfo asset,''',
    r'''    private static bool SeatClassicRailBridgeEndCells98(SplineAssetInfo asset, float length,
        Action<string, float, float, float> emit)
    {
        if (asset.LocalBridge98 is not { UsesLegacyRailEndCells: true } bridge) return false;

        // TrackBridge reserves each authored end only while a positive body
        // interval remains, then truncates the interior divided by its period.
        // BridgeSpec draws both end roles at their authored scale.
        float head = bridge.EndLength < length ? bridge.EndLength : 0f;
        float tail = bridge.EndLength < length - head ? bridge.EndLength : 0f;
        float interior = length - head - tail;
        int count = Math.Max(1, (int)(interior / asset.SegmentLengthM));
        float step = interior / count;
        if (head > 0f) emit("initiator", 0f, head, 1f);
        for (int cell = 0; cell < count; cell++)
            emit("body", head + cell * step, step, step / asset.SegmentLengthM);
        if (tail > 0f) emit("terminator", length - tail, tail, 1f);
        return true;
    }

    private static bool ApplyClassicBridgeCells98(SplineAssetInfo asset,''')
edit(runtime, r'''        for (int a = 0; !noRuns && a < items.Count; a++)
        {''',
    r'''        for (int a = 0; !noRuns && a < items.Count; a++)
        {
            if (items[a].Asset.LocalBridge98 is { UsesLegacyRailEndCells: true }) continue;''')
edit(runtime, r'''        if (useEnds)
        {
            Emit(start, startZ0, 0f, startLen);''',
    r'''        bool classicEnds = SeatClassicRailBridgeEndCells98(asset, length, (role, seat, cellLength, scale) =>
            Emit(role == "initiator" ? start : role == "terminator" ? end : main, 0f, seat, cellLength, scale));
        if (!classicEnds && useEnds)
        {
            Emit(start, startZ0, 0f, startLen);''')
edit(runtime, r'''            Emit(end, endZ0, length - endLen, endLen);
        }
        else
        {
            int slots = Math.Max(1, (int)(asset.SourceType.Equals("Bridges", StringComparison.OrdinalIgnoreCase)''',
    r'''            Emit(end, endZ0, length - endLen, endLen);
        }
        else if (!classicEnds)
        {
            int slots = Math.Max(1, (int)(asset.SourceType.Equals("Bridges", StringComparison.OrdinalIgnoreCase)''')

edit('SplineBuilder.Surveyor20.cs', r'''        bool authoredRoles = asset.Roles.TryGetValue("body", out var body);
        var main = body ?? PickGroup(assets, asset, "main");''',
    r'''        if (SeatClassicRailBridgeEndCells98(asset, length, (role, seat, _, scale) =>
        {
            foreach (var mesh in asset.Roles[role])
                if (!IsShadow(assets, mesh))
                    BendModule(assets, stats, path, length, mesh, seat, 0f, 0f, TrackLift, scale,
                        extendEndPlanes: true);
        })) return;
        bool authoredRoles = asset.Roles.TryGetValue("body", out var body);
        var main = body ?? PickGroup(assets, asset, "main");''')
