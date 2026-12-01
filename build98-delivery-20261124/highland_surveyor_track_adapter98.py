"""Bind Highland's partitioned source fields and authored curve catalogue in Surveyor geometry."""

add("AuthoredRouteData.HighlandSurveyorTrack98.cs")

edit("AuthoredRouteData.HighlandPartitions98.cs", """    internal NativeAuthoredTrackRoute OpenHighlandDriverGraph98()
    {
""", """    internal NativeAuthoredTrackRoute OpenHighlandDriverGraph98() => BuildHighlandGraph98(Knots);

    private NativeAuthoredTrackRoute BuildHighlandGraph98(IReadOnlyDictionary<uint, NativePortKnot> knots)
    {
""")

edit("AuthoredRouteData.HighlandPartitions98.cs",
    """        var catalog = new NativePortCurveCatalog(links, Knots, new Dictionary<uint, NativeBridgePortOwner>());""",
    """        var catalog = new NativePortCurveCatalog(links, knots, new Dictionary<uint, NativeBridgePortOwner>());""")

edit("AuthoredRouteData.HighlandPartitions98.cs", """        var knots = new Dictionary<uint, NativePortKnot>();
        var links""", """        var knots = new Dictionary<uint, NativePortKnot>();
        var knotFrames = new Dictionary<uint, HighlandKnotFrame98>();
        var links""")

edit("AuthoredRouteData.HighlandPartitions98.cs",
    """                        throw new InvalidDataException("Invalid or repeated original Highland knot.");
                }
                else""",
    """                        throw new InvalidDataException("Invalid or repeated original Highland knot.");
                    knotFrames.Add(id, new(frame, rowSize));
                }
                else""")

edit("AuthoredRouteData.HighlandPartitions98.cs",
    """        return new AuthoredRouteData(hash, knots, links, parents) { HighlandCurves98 = curves.ToFrozenDictionary() };""",
    """        return new AuthoredRouteData(hash, knots, links, parents)
        {
            HighlandCurves98 = curves.ToFrozenDictionary(),
            HighlandKnotFrames98 = knotFrames.ToFrozenDictionary(),
        };""")

edit("SurveyorSourceGeometry20.cs",
    """        return new NativePortCurveCatalog(links,knots,owners,_preferred,snapshotResources?null:resources);""",
    """        var catalog = new NativePortCurveCatalog(links,knots,owners,_preferred,snapshotResources?null:resources);
        if (source.HighlandCurves98 is { } authoredCurves) catalog.BindHighlandCurves98(authoredCurves);
        return catalog;""")

edit("SurveyorSourceGeometry20.cs", """            assetsByHandle=held.Basis.Assets;
        }
        else
        {
            var links=new SurveyorNativeRecords(actualTrk,0,2);""", """            assetsByHandle=held.Basis.Assets;
        }
        else if (actualTrk.AsSpan().StartsWith("HPT1"u8))
        {
            source=AuthoredRouteData.Read(actualTrk,hash);
            (points, assetsByHandle)=source.ReadHighlandSurveyorTrack98(actualTrk);
        }
        else
        {
            var links=new SurveyorNativeRecords(actualTrk,0,2);""")
