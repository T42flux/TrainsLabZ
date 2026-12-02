"""Review the saved Highland board with its exact typed profile and terrain."""

edit("UserNativeEnvelopeAdmission93.cs",
    """        using var selections=JsonDocument.Parse(Pinned(Member(scene, NativeRouteContent111.EditorPlacementIndex97f11(basis.RuntimeRouteId,basis.RuntimeSessionId)), 8*1024*1024));
        if(selections.RootElement.GetProperty("schema").GetString()!="original-authored-session-placements/1")throw new InvalidDataException("Unknown original board session source.");
        var rows=selections.RootElement.GetProperty("profiles").EnumerateArray().Where(r=>r.GetProperty("mapId").GetString()==basis.RuntimeRouteId&&
            r.GetProperty("id").GetString()==basis.RuntimeSessionId).ToArray();
        if(rows.Length!=1||!SameBase(rows[0].GetProperty("kuid").GetString(),basis.NativeProfileKuid)||rows[0].GetProperty("sourceSha256").GetString()!=basis.SourceSha256)
            throw new InvalidDataException("Original board selected session identity differs.");
        string canonical=basis.RuntimeRouteId+"@"+rows[0].GetProperty("kuid").GetString()+"@"+basis.SourceSha256;""",
    """        string profileKuid;
        if (HighlandProfile4Session98.Matches(basis.RuntimeRouteId, basis.RuntimeSessionId))
        {
            string entryPath = Member(Path.GetDirectoryName(map)!, HighlandProfile4Session98.Bank + "/entry.json");
            byte[] entry = Pinned(entryPath, 64 * 1024);
            if (basis.NativeRouteKuid != HighlandProfile4Placement98.RouteKuid ||
                basis.NativeProfileKuid != HighlandProfile4Placement98.ProfileKuid ||
                basis.SourceSha256 != HighlandProfile4Placement98.ProfileSha ||
                Hash(entry) != HighlandProfile4Placement98.EntrySha)
                throw new InvalidDataException("The Highland board review requires its exact typed source profile.");
            profileKuid = HighlandProfile4Placement98.ProfileKuid;
        }
        else
        {
            using var selections=JsonDocument.Parse(Pinned(Member(scene, NativeRouteContent111.EditorPlacementIndex97f11(basis.RuntimeRouteId,basis.RuntimeSessionId)), 8*1024*1024));
            if(selections.RootElement.GetProperty("schema").GetString()!="original-authored-session-placements/1")throw new InvalidDataException("Unknown original board session source.");
            var rows=selections.RootElement.GetProperty("profiles").EnumerateArray().Where(r=>r.GetProperty("mapId").GetString()==basis.RuntimeRouteId&&
                r.GetProperty("id").GetString()==basis.RuntimeSessionId).ToArray();
            if(rows.Length!=1||!SameBase(rows[0].GetProperty("kuid").GetString(),basis.NativeProfileKuid)||rows[0].GetProperty("sourceSha256").GetString()!=basis.SourceSha256)
                throw new InvalidDataException("Original board selected session identity differs.");
            profileKuid = rows[0].GetProperty("kuid").GetString()!;
        }
        string canonical=basis.RuntimeRouteId+"@"+profileKuid+"@"+basis.SourceSha256;""")
