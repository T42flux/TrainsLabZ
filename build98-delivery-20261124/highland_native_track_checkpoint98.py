"""Keep the Highland route and session bytes separate in saved Driver composition."""

edit("NativeEditedSnapshot93.cs",
    """        if(combinedAuthority is null)_=new SurveyorTrackGraph20(current,session);
        else
        {
            string member=session?"session/profile.trk":"route/mapfile.trk";
            if(!combinedAuthority.Member(member).AsSpan().SequenceEqual(current)||combinedAuthority.OriginalHashes[member]!=NativeDomainBytes93.Hash(original))throw new InvalidDataException("Track bank does not belong to the actual combined native authority.");
        }
        var before=new SurveyorNativeTrack(original);var after=new SurveyorNativeTrack(current);""",
    """        if(combinedAuthority is not null)
        {
            string member=session?"session/profile.trk":"route/mapfile.trk";
            if(!combinedAuthority.Member(member).AsSpan().SequenceEqual(current)||combinedAuthority.OriginalHashes[member]!=NativeDomainBytes93.Hash(original))throw new InvalidDataException("Track bank does not belong to the actual combined native authority.");
        }
        if (original.AsSpan().StartsWith("HPT1"u8) || current.AsSpan().StartsWith("HPT1"u8))
        {
            if (session || !original.AsSpan().SequenceEqual(current))
                throw new InvalidDataException("Highland track ownership requires the retained route bank; junction selectors are saved separately.");
            _ = new SurveyorNativeTrack(bytes);
            AddedLinks = RetiredLinks = AddedKnots = RetiredKnots = Array.Empty<uint>();
            return;
        }
        if(combinedAuthority is null)_=new SurveyorTrackGraph20(current,session);
        var before=new SurveyorNativeTrack(original);var after=new SurveyorNativeTrack(current);""")

edit("NativeTrackComposition93.cs",
    """        var al=new SurveyorNativeRecords(a,0,2);var ak=new SurveyorNativeRecords(a,al.EndOffset);""",
    """        if (a.AsSpan().StartsWith("HPT1"u8))
        {
            if (!AuthoredRouteData.IsCanonicalEmptyTrack98(b))
                throw new NotSupportedException("Highland session track geometry requires its original empty bank.");
            bytes = a;
            GraphSha256 = RouteSha256;
            Source = AuthoredRouteData.Read(bytes, SurveyorNativeTrack.HighlandTrackSha98);
            return;
        }
        var al=new SurveyorNativeRecords(a,0,2);var ak=new SurveyorNativeRecords(a,al.EndOffset);""")
