"""Bind the authenticated Highland OBS view to the normal Surveyor save owner."""

add("SurveyorEditorSession.HighlandObs98.cs")

edit("SurveyorS1Source.cs",
    """    private void Reservations()=>_ids.Reserve(_history.SelectMany(h=>h.Ids).Concat(_strokeIds)
#if TRAINZLAB_SURVEYOR_90S1
        .Concat(_directStockJunctionRetirements98.Keys)""",
    """#if TRAINZLAB_SURVEYOR_90S1
    private IReadOnlySet<uint>? _retainedActorIds98;

    internal void BindRetainedActorIds98(IReadOnlySet<uint> ids)
    {
        Ready();
        if (_retainedActorIds98 is not null || ids.Any(id => id >= 1000000))
            throw new InvalidDataException("Invalid retained OBS actor membership.");
        _retainedActorIds98 = ids.ToHashSet();
        Reservations();
    }
#endif
    private void Reservations()=>_ids.Reserve(_history.SelectMany(h=>h.Ids).Concat(_strokeIds)
#if TRAINZLAB_SURVEYOR_90S1
        .Concat(_directStockJunctionRetirements98.Keys)
        .Concat(_retainedActorIds98 is { } retained ? retained : Array.Empty<uint>())""")

edit("SurveyorEditorSession.cs",
    """            SurveyorS1Source.BindLayerMergeObsPeers98(_route, _session);
            if(junction27""",
    """            SurveyorS1Source.BindLayerMergeObsPeers98(_route, _session);
            BindHighlandObs98(actualScene.Assets, incoming22, sceneOriginalRouteObs);
            if(junction27""")

edit("SurveyorEditorSession.cs",
    """        Ready();var current=CurrentFiles();var baseline=_baseline.EncodeFiles();
        ValidateProfileJunctionOwners98""",
    """        Ready();var current=CurrentFiles();var baseline=_baseline.EncodeFiles();
        ValidateHighlandObs98(current);
        ValidateProfileJunctionOwners98""")
