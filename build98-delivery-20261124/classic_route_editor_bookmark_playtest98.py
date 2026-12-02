"""Keep fitted Classic track for an exact unchanged rail pair after saving the opening view."""

edit("NativeDomainBundle93.cs", '''    internal void UseUnchangedRouteTrack98()
    {
        const string route = "route/mapfile.trk", profile = "session/profile.trk";
        var session = new Surveyor.Native.SurveyorNativeTrack(files[profile]);
        if (files.ContainsKey("session/profile.dat") || OriginalHashes[route] != Hashes[route] ||
            OriginalHashes[profile] != Hashes[profile] || session.RawLinks.Count != 0 || session.RawKnots.Count != 0)''',
    '''    internal bool HasUnchangedRouteTrackBanks98 => !files.ContainsKey("session/profile.dat") &&
        OriginalHashes["route/mapfile.trk"] == Hashes["route/mapfile.trk"] &&
        OriginalHashes["session/profile.trk"] == Hashes["session/profile.trk"];

    internal void UseUnchangedRouteTrack98()
    {
        const string route = "route/mapfile.trk", profile = "session/profile.trk";
        var session = new Surveyor.Native.SurveyorNativeTrack(files[profile]);
        if (!HasUnchangedRouteTrackBanks98 || session.RawLinks.Count != 0 || session.RawKnots.Count != 0)''')

edit("TrainzLabWindow.RouteOnlyPlaytest98.cs", '''            if (native.Remaining93 is { } remaining && native.Snapshot.ChangedMembers.All(member =>
                    member == "route/mapfile.trc" || native.Snapshot.LayerMetadata?.CurrentSha256.ContainsKey(member) == true))''',
    '''            if (native.Remaining93 is { } remaining && remaining.Source.HasUnchangedRouteTrackBanks98 &&
                native.Snapshot.ChangedMembers.All(member => member is "route/mapfile.trc" or SurveyorNativeBookmarks98.File ||
                    native.Snapshot.LayerMetadata?.CurrentSha256.ContainsKey(member) == true))''')
