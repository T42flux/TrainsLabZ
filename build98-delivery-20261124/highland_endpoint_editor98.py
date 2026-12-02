"""Use the verified Highland source refit in the live Surveyor Move tool."""

source_supplier = patch_path.with_name("highland_surveyor_endpoint_refit98.py")
exec(compile(source_supplier.read_text(encoding="utf-8"), str(source_supplier), "exec"))
add("SurveyorHighlandEndpointEditor98.cs")

edit("SurveyorSourceGeometry20.cs",
    """    internal string? SameLinkRowsBeforeMove98 { get; set; }""",
    """    internal string? SameLinkRowsBeforeMove98 { get; set; }
    internal SurveyorHighlandEndpointMove98[]? HighlandEndpoints98 { get; init; }""")
edit("SurveyorSourceGeometry20.cs",
    """        if (_preferred.Count != 0) return "preferred spline owners";""",
    """        if (packet.HighlandEndpoints98 is not null) return "Highland endpoint authoring";
        if (_preferred.Count != 0) return "preferred spline owners";""")
edit("SurveyorSourceGeometry20.cs",
    """    public SurveyorSourcePacket20 Build(byte[] actualTrk) => Build(actualTrk, bindEmptyGraph: false);""",
    """    public SurveyorSourcePacket20 Build(byte[] actualTrk) => Build(actualTrk, bindEmptyGraph: false);

    internal SurveyorSourcePacket20 BuildHighlandEndpoints98(byte[] actualTrk, SurveyorHighlandEndpointMove98[]? edits,
        string terrainHash) => Build(actualTrk, bindEmptyGraph: false, unchangedTerrainSha256: terrainHash, highlandEndpoints: edits);""")
edit("SurveyorSourceGeometry20.cs",
    """        HeldKnotCoordinate98? heldKnot=null,SurveyorSourcePacket20? driverMeshBasis=null)""",
    """        HeldKnotCoordinate98? heldKnot=null,SurveyorSourcePacket20? driverMeshBasis=null,
        SurveyorHighlandEndpointMove98[]? highlandEndpoints=null)""")
edit("SurveyorSourceGeometry20.cs",
    """            source=AuthoredRouteData.Read(actualTrk,hash);
            (points, assetsByHandle)=source.ReadHighlandSurveyorTrack98(actualTrk);
        }
        else
        {
            var links=new SurveyorNativeRecords(actualTrk,0,2);""",
    """            source = _actual.AuthoredRoute is { } original && original.Sha256 == hash ? original : AuthoredRouteData.Read(actualTrk,hash);
            (points, assetsByHandle)=source.ReadHighlandSurveyorTrack98(actualTrk);
            if (highlandEndpoints is { Length: > 0 })
            {
                source = source.WithHighlandEndpointMoves98(actualTrk, highlandEndpoints);
                foreach (var edit in highlandEndpoints)
                {
                    var point = source.Knots[edit.Knot].Point;
                    points[edit.Knot] = SurveyorNativeCoordinate.FromLocal((short)point.Sector, (short)(point.Sector >> 16),
                        point.Position.X, point.Position.Y, point.Position.Z);
                }
            }
        }
        else
        {
            if (highlandEndpoints is not null) throw new InvalidDataException("Highland endpoint edits require the original HPT1 bank.");
            var links=new SurveyorNativeRecords(actualTrk,0,2);""")
edit("SurveyorSourceGeometry20.cs",
    """            return _lastBuildPacket98 = new(hash,gnd,terrainHash,points,source.Links,words,bounds,packetMeshes,_external.ToHashSet(),carriedOwners,source,projection,curves);""",
    """            return _lastBuildPacket98 = new(hash,gnd,terrainHash,points,source.Links,words,bounds,packetMeshes,_external.ToHashSet(),carriedOwners,source,projection,curves)
                { HighlandEndpoints98 = highlandEndpoints };""")

edit("SurveyorTrackGraph20.cs",
    """internal bool RebindSameHeights98(SurveyorNativeGround ground,TerrainData terrain)""",
    """internal bool CanMoveHighlandEndpoint98(uint point) => _highlandSource98?.CanMoveHighlandEndpoint98(point) == true;

internal SurveyorNativeCoordinate OriginalHighlandEndpoint98(uint point)
{
    Owner();
    return (_highlandPoints98 ?? throw new InvalidOperationException("Original Highland endpoints are unavailable."))[point];
}

internal SurveyorHighlandEndpointMove98 CreateHighlandEndpointMove98(uint point, NativeSectorPoint target)
{
    Owner();
    return (_highlandSource98 ?? throw new InvalidOperationException("Original Highland refit source is unavailable."))
        .CreateHighlandEndpointMove98(_bytes, point, target);
}

internal SurveyorSourcePacket20 ApplyHighlandEndpoints98(SurveyorHighlandEndpointMove98[]? edits)
{
    Owner();
    var current = CurrentSource20 ?? throw new InvalidOperationException("Actual current source geometry is not prepared.");
    if (ReferenceEquals(current.HighlandEndpoints98, edits)) return current;
    if (_highlandSource98 is null || _source20 is null)
        throw new InvalidDataException("Highland endpoint authoring requires its actual partition-aware geometry owner.");
    return CurrentSource20 = _source20.BuildHighlandEndpoints98(_bytes, edits, current.TerrainSha256);
}

internal bool RebindSameHeights98(SurveyorNativeGround ground,TerrainData terrain)""")
edit("SurveyorTrackGraph20.cs",
    """    return _highlandPoints98 is { } points ? points[point] : SurveyorNativeCoordinate.Read(Point(ReadCurrentModel98(),point),24);""",
    """    return _highlandPoints98 is { } points ? (CurrentSource20?.Points ?? points)[point] : SurveyorNativeCoordinate.Read(Point(ReadCurrentModel98(),point),24);""")

edit("SurveyorAuthoring93.cs",
    """    SurveyorHighlandRosterEdits98? HighlandRoster98=null);""",
    """    SurveyorHighlandRosterEdits98? HighlandRoster98=null,
    [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    TrainzLab.Assets.SurveyorHighlandEndpointMove98[]? HighlandEndpoints98=null);""")
edit("SurveyorAuthoring93.cs",
    """        if (value.HighlandJunctions98 is { } highlandJunctions)""",
    """        if (value.HighlandEndpoints98 is { } endpoints &&
            (value.RouteId != HighlandProfile4Placement98.RouteKuid || value.SessionId != HighlandProfile4Placement98.ProfileKuid ||
             value.SourceSha256 != HighlandProfile4Placement98.ProfileSha || endpoints.Length is 0 or > 350 ||
             !endpoints.Select(edit => edit.Knot).SequenceEqual(endpoints.Select(edit => edit.Knot).Distinct().Order())))
            throw new InvalidDataException("Highland endpoint journal has a foreign source or repeated point.");
        if (value.HighlandJunctions98 is { } highlandJunctions)""")

edit("SurveyorEditorSession.cs",
    """    if (sameTerrain && samePreferences && current is not null) return current;""",
    """    if (sameTerrain && samePreferences && current is not null) return _routeTrack18.ApplyHighlandEndpoints98(ActiveHighlandEndpoints98);""")
edit("SurveyorEditorSession.cs",
    """    _geometryPreferred97f11.UnionWith(_preferredTracks18);
    return _routeTrack18.CurrentSource20!;""",
    """    _geometryPreferred97f11.UnionWith(_preferredTracks18);
    return _routeTrack18.ApplyHighlandEndpoints98(ActiveHighlandEndpoints98);""")
edit("SurveyorEditorSession.cs",
    """    CheckPointMovable96(point);
    position = ConstrainMovedSplineKnot98(point, position);""",
    """    if (MoveHighlandEndpoint98(point, position)) return;
    CheckPointMovable96(point);
    position = ConstrainMovedSplineKnot98(point, position);""")
edit("SurveyorEditorSession.cs",
    """Domain {Route,Session,Layers,Terrain,Track18,TrackFactory27,LayerWorld18,Authoring93,TrainAuthoring93,Bookmarks98,ObsPair98}""",
    """Domain {Route,Session,Layers,Terrain,Track18,TrackFactory27,LayerWorld18,Authoring93,TrainAuthoring93,Bookmarks98,ObsPair98,HighlandEndpoint98}""")
edit("SurveyorEditorSession.cs",
    """            if(junction27 is not null)BindJunctionFactory27(junction27);
            using (new LoadTiming("Surveyor initial save validation"))""",
    """            if(junction27 is not null)BindJunctionFactory27(junction27);
            if (Authoring93.HighlandEndpoints98 is not null) Publish();
            using (new LoadTiming("Surveyor initial save validation"))""")
edit("SurveyorEditorSession.cs",
    """        Ready(false);var domain=_strokeDomain??throw new InvalidOperationException("No editor stroke.");var before=_strokeBefore!;
        if (domain == Domain.TrackFactory27)""",
    """        Ready(false);var domain=_strokeDomain??throw new InvalidOperationException("No editor stroke.");var before=_strokeBefore!;
        if (domain == Domain.HighlandEndpoint98) { CommitHighlandEndpointStroke98(); return; }
        if (domain == Domain.TrackFactory27)""")
edit("SurveyorEditorSession.cs",
    """            if(domain==Domain.TrackFactory27)CancelJunctionTrackStroke27();else if(domain==Domain.Terrain)""",
    """            if(domain==Domain.HighlandEndpoint98)ClearHighlandEndpointStroke98();else if(domain==Domain.TrackFactory27)CancelJunctionTrackStroke27();else if(domain==Domain.Terrain)""")
edit("SurveyorEditorSession.cs",
    """        Ready();var current=CurrentFiles();var baseline=_baseline.EncodeFiles();
        ValidateHighlandObs98(current);""",
    """        Ready();var current=CurrentFiles();var baseline=_baseline.EncodeFiles();
        if (HasHighlandEndpointTrack98 && !ReferenceEquals(CurrentSource20.HighlandEndpoints98, Authoring93.HighlandEndpoints98))
            throw new InvalidDataException("The published Highland refit differs from its saved endpoint journal.");
        ValidateHighlandObs98(current);""")

edit("SurveyorEditorSession.Tools96.cs",
    """    internal void MovePointInStroke96(uint point, SurveyorNativeCoordinate position)
        => MovePointInStrokeCore98(point, position, refreshPlain: true, deferPublication: true);""",
    """    internal void MovePointInStroke96(uint point, SurveyorNativeCoordinate position)
    {
        if (InHighlandEndpointStroke98) StageHighlandEndpoint98(point, position);
        else MovePointInStrokeCore98(point, position, refreshPlain: true, deferPublication: true);
    }""")
edit("SurveyorEditorSession.Tools96.cs",
    """        _splineMovePublicationPending98 = false;
        Publish(splineDragPreview: !commitTerrain);""",
    """        _splineMovePublicationPending98 = false;
        Publish(splineDragPreview: !commitTerrain && !InHighlandEndpointStroke98);""")
edit("SurveyorGestureFixes98.cs",
    """                _editor.CheckPointMovable96(point);
                _editor.BeginSplineMoveStroke98(ActiveLayer);""",
    """                if (!_editor.TryBeginHighlandEndpointStroke98(point, ActiveLayer))
                {
                    _editor.CheckPointMovable96(point);
                    _editor.BeginSplineMoveStroke98(ActiveLayer);
                }""")
edit("SurveyorPanels97f10.cs",
    """                    if(_splineMoveSamplePixel98!=_viewPixel90)
                        MoveSplineGesture98(ray);
                    if(_splineMoveStroke98)
                    {
                        JoinMovedSpline98();""",
    """                    if(!_editor.HasHighlandEndpointTrack98 && _splineMoveSamplePixel98!=_viewPixel90)
                        MoveSplineGesture98(ray);
                    if(_splineMoveStroke98)
                    {
                        if (!_editor.HasHighlandEndpointTrack98) JoinMovedSpline98();""")
