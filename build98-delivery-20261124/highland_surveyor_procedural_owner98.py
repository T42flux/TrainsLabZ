"""Keep Highland's production procedural rail owner in the editor geometry."""

edit("SurveyorSourceGeometry20.cs", '''        if(!actual.NativeSplineIdentities||actual.AuthoredRoute is null)throw new InvalidDataException("Actual original source/canonical spline catalog required.");
        if(actual.AuthoredRoute.Links.Values.Any''', '''        if(!actual.NativeSplineIdentities||actual.AuthoredRoute is null)throw new InvalidDataException("Actual original source/canonical spline catalog required.");
        // The installed plan is the same input that creates Scene's live PBR
        // owner. Its saved layout/caps are not ordinary spline mesh modules.
        if (actual.HighlandProceduralTrack98 is not null)
            _external.Add(HighlandProceduralTrackPlan98.Handle);
        if(actual.AuthoredRoute.Links.Values.Any''')

edit("SurveyorSourceGeometry20.cs", '''        var terrain=NativeTerrain(hash);var resources=new NativeRouteResourceOwner(source);''', '''        if (_actual.HighlandProceduralTrack98 is not null && source.Sha256 != _actual.AuthoredRoute!.Sha256)
            throw new InvalidDataException("Highland's procedural rail requires its authenticated authored layout.");
        var terrain=NativeTerrain(hash);var resources=new NativeRouteResourceOwner(source);''')
