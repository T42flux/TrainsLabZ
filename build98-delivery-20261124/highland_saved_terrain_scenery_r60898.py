"""Admit Highland's exact editor ground projection and disjoint saved scenery moves."""

edit("UserTerrainHeightProof93.cs",
    '''    public SurveyorNativeGround CurrentNative()=>new(current);''',
    '''    internal bool MatchesOriginalTerrain98(string map, AuthoredTerrainData? terrain)
    {
        if (terrain is null || terrain.RouteSha256 != OriginalTrackSha256) return false;
        if (terrain.SourceSha256 == OriginalGroundSha256) return true;

        // The Highland editor's pinned GND14 carries the same height words as
        // the authored classic partitions. The two containers keep distinct identities.
        if (map != HighlandProfile4Placement98.Map || OriginalTrackSha256 != HighlandProfile4Placement98.TrackSha ||
            OriginalGroundSha256 != "e6b3ae14660b40d38cbdb26328ffd0bd4d8ccae96b1cbbae3c68af2d3a6e7993" ||
            terrain.SourceSha256 != "ccf77a0c2bcb3ee9182ee6501d0b4e2cdc3b099321288d4bd3f1a513e427ed34" ||
            terrain.Sha256 != "df46dd5a726bc0777331f2f0872892cef7b2ef23d3dba7bc7912445f1936b766")
            return false;

        var source = new SurveyorNativeGround(original);
        if (source.Sections.Count != terrain.Grids.Count) return false;
        foreach (var board in source.Sections)
        {
            uint sector = (ushort)board.X | ((uint)(ushort)board.Y << 16);
            if (!terrain.Grids.TryGetValue(sector, out var grid) || grid.Heights.Count != 76 * 76) return false;
            for (int y = 0; y < 76; ++y)
                for (int x = 0; x < 76; ++x)
                    if (source.HeightBitsAt97f11(board.X, board.Y, x, y) !=
                        BitConverter.SingleToUInt32Bits(grid.Heights[y * 76 + x])) return false;
        }
        return true;
    }

    public SurveyorNativeGround CurrentNative()=>new(current);''')

edit("UserTerrainHeightConsumer93.cs",
    '''            original.AuthoredTerrain?.SourceSha256!=Proof.OriginalGroundSha256||original.AuthoredTerrain.RouteSha256!=Proof.OriginalTrackSha256)''',
    '''            !Proof.MatchesOriginalTerrain98(MapId, original.AuthoredTerrain))''')

edit("UserNativeEnvelopeAdmission93.cs",
    '''                if (!fullLayers93 && changed.SequenceEqual(new[] { HighlandSavedScenery98.RouteMember }) &&
                    HighlandProfile4Session98.Matches(basis.RuntimeRouteId, basis.RuntimeSessionId) &&''',
    '''                if (!fullLayers93 && changed.Contains(HighlandSavedScenery98.RouteMember) &&
                    changed.All(member => member is HighlandSavedScenery98.RouteMember or "route/mapfile.gnd") &&
                    (!changedGround || water is not null || height is not null) &&
                    HighlandProfile4Session98.Matches(basis.RuntimeRouteId, basis.RuntimeSessionId) &&''')
edit("UserNativeEnvelopeAdmission93.cs",
    '''                differences.All(row => row.Member == HighlandSavedScenery98.RouteMember ||
                    layerMetadata?.CurrentSha256.ContainsKey(row.Member) == true);''',
    '''                differences.All(row => row.Member == HighlandSavedScenery98.RouteMember ||
                    (row.Member == "route/mapfile.gnd" && (water is not null || height is not null)) ||
                    layerMetadata?.CurrentSha256.ContainsKey(row.Member) == true);''')
