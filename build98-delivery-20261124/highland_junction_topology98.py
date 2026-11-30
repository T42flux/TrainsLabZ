"""Bind the original Highland switch levers to their exact fitted source ports."""

add("HighlandJunctionTopology98.cs")

edit("NativeJunctionController.cs",
    '''        ArgumentNullException.ThrowIfNull(route);
        string path = Path.Combine(mapDirectory, TracksideObjectSource.FileName);''',
    '''        ArgumentNullException.ThrowIfNull(route);
        if (HighlandTrackTargets98.IsMap(mapDirectory)) return HighlandJunctionTopology98.Load(mapDirectory, route);
        string path = Path.Combine(mapDirectory, TracksideObjectSource.FileName);''')

edit("TrackNetwork.NativeRailTopology98.cs",
    '''        if (assets.MapId != NorthbayFreeDrive98.MapId || !ReferenceEquals(track, assets.Track) ||
            assets.AuthoredRoute is not { } route || !assets.NativeSplineIdentities)
            throw new InvalidDataException("Explicit rail topology requires the original Northbay map context.");''',
    '''        if (assets.MapId is not (NorthbayFreeDrive98.MapId or HighlandCompoundDriver98.Map) ||
            !ReferenceEquals(track, assets.Track) || assets.AuthoredRoute is not { } route || !assets.NativeSplineIdentities ||
            (assets.MapId == HighlandCompoundDriver98.Map && route.Sha256 != HighlandProfile4Placement98.TrackSha))
            throw new InvalidDataException("Explicit rail topology requires its original source map context.");''')
