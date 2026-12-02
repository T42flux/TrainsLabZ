"""Authenticate the retained turntable track independently of unrelated route edits."""

edit("Turntable.cs", """                edited.OriginalHashes["route/mapfile.trk"] == northbayTrack &&
                new[] { "route/mapfile.trk", "session/profile.trk", "route/mapfile.obs" }
                    .All(member => edited.OriginalHashes[member] == edited.Hashes[member]);
""", """                edited.OriginalHashes["route/mapfile.trk"] == northbayTrack &&
                edited.OriginalHashes["route/mapfile.obs"] == edited.Hashes["route/mapfile.obs"] &&
                assets.NativeCompletion93?.Original.AuthoredRoute is { } sourceTrack &&
                sourceTrack.Sha256 == northbayTrack && assets.AuthoredRoute is { } activeTrack &&
                SameAuthoredTableTrack98(sourceTrack, activeTrack, authoredOrder);
""")

edit("Turntable.cs", """    private static Vector3 ToVector(float[] v) => new(v[0], v[1], v[2]);
""", """    private static bool SameAuthoredTableTrack98(AuthoredRouteData original, AuthoredRouteData active,
        IReadOnlyList<uint> sectionHandles)
    {
        var endpoints = new HashSet<uint>();
        foreach (uint handle in sectionHandles)
        {
            if (!original.Links.TryGetValue(handle, out var before) ||
                !active.Links.TryGetValue(handle, out var after) ||
                before.Start != after.Start || before.End != after.End || before.Kuid != after.Kuid ||
                before.Kind != after.Kind || before.Flags != after.Flags ||
                !before.Children.SequenceEqual(after.Children) ||
                !SameLabel(before.BridgeLabel, after.BridgeLabel))
                return false;
            endpoints.Add(before.Start);
            endpoints.Add(before.End);
        }
        foreach (uint endpoint in endpoints)
        {
            if (!original.Knots.TryGetValue(endpoint, out var before) ||
                !active.Knots.TryGetValue(endpoint, out var after) ||
                before.Point.Sector != after.Point.Sector ||
                !SamePoint(before.Point.Position, after.Point.Position) ||
                !before.Handles.SequenceEqual(after.Handles) ||
                !before.Groups.SequenceEqual(after.Groups))
                return false;
        }
        return true;

        static bool SameLabel(IReadOnlyList<byte>? a, IReadOnlyList<byte>? b) =>
            a is null ? b is null : b is not null && a.SequenceEqual(b);

        static bool SamePoint(Vector3 a, Vector3 b) =>
            BitConverter.SingleToInt32Bits(a.X) == BitConverter.SingleToInt32Bits(b.X) &&
            BitConverter.SingleToInt32Bits(a.Y) == BitConverter.SingleToInt32Bits(b.Y) &&
            BitConverter.SingleToInt32Bits(a.Z) == BitConverter.SingleToInt32Bits(b.Z);
    }

    private static Vector3 ToVector(float[] v) => new(v[0], v[1], v[2]);
""")
