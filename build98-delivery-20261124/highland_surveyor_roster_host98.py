"""Use the normal editor train preview publisher for original Highland profile4 stock."""

add("SurveyorEditorSession.HighlandTrains98.cs")

edit("SurveyorEditorSession.NativeTrainUi93.cs",
    """    internal bool NativeTrainPreviewBound93=>_nativeTrains93 is not null&&_trainVehiclesUi93 is not null;""",
    """    internal bool NativeTrainPreviewBound93 => (_nativeTrains93 is not null || _highlandRoster98 is not null) &&
        _trainVehiclesUi93 is not null;""")
edit("SurveyorEditorSession.NativeTrainUi93.cs",
    """        RefreshNativeTrainRouteUi93();BindNativeTrainAuthoring93(_trainRoute93!,_trainModels93,_savedTrainAuthority93,_installedTrainStockUi93);
        PublishNativeTrainPreview93=PublishNativeTrainUi93;
        PublishNativeTrainUi93(_nativeTrains93!.CaptureAuthority(),_trainLayers19.Encode(),_profileTrains20.Encode());""",
    """        RefreshNativeTrainRouteUi93();
        if (_baseline.Track.IsPartitioned)
            BindHighlandTrainAuthoring98();
        else
        {
            BindNativeTrainAuthoring93(_trainRoute93!,_trainModels93,_savedTrainAuthority93,_installedTrainStockUi93);
            PublishNativeTrainPreview93=PublishNativeTrainUi93;
            PublishNativeTrainUi93(_nativeTrains93!.CaptureAuthority(),_trainLayers19.Encode(),_profileTrains20.Encode());
        }""")
edit("SurveyorEditorSession.NativeTrainUi93.cs",
    """        if(_nativeTrains93 is null||InStroke)return; // build96: trains are republished when the stroke ends""",
    """        if (InStroke) return; // Train previews are republished after a stroke.
        if (_highlandRoster98 is not null)
        {
            PublishHighlandTrainPreview98();
            return;
        }
        if (_nativeTrains93 is null) return;""")

edit("SurveyorHighlandRoster98.cs",
    """    internal bool SetSourceRailShift(uint manager, float shift)""",
    """    internal IReadOnlyList<Member> PlanSourceRailShift98(uint manager, float shift)
        => Project(_placement.Trains.Single(train => train.ManagerId == manager), shift);

    internal bool SetSourceRailShift(uint manager, float shift)""")
edit("SurveyorEditorSession.Trains93.cs",
    """            if(_nativeTrains93 is null)return Array.Empty<NativeEditorTrain93>();""",
    """            if (_highlandRoster98 is { } highland) return highland.EditorTrains();
            if(_nativeTrains93 is null)return Array.Empty<NativeEditorTrain93>();""")
edit("SurveyorEditorSession.Trains93.cs",
    """    public void MoveNativeTrain93(NativeEditorTrainKey93 train,NativeTrackCoordinate actualFrontPlane,byte layer,bool reverse=false)
    {
        RequireTrainRoute93();""",
    """    public void MoveNativeTrain93(NativeEditorTrainKey93 train,NativeTrackCoordinate actualFrontPlane,byte layer,bool reverse=false)
    {
        if (_highlandRoster98 is not null)
        {
            Destination(train.Session, layer);
            MoveHighlandTrainFromFront98(train, actualFrontPlane, reverse);
            return;
        }
        RequireTrainRoute93();""")
edit("SurveyorTrainTools98.cs",
    """    public void MoveNativeConsist98(NativeEditorTrainKey93 train, NativeTrackCoordinate target, bool reverse)
    {
        RequireTrainRoute93();""",
    """    public void MoveNativeConsist98(NativeEditorTrainKey93 train, NativeTrackCoordinate target, bool reverse)
    {
        if (_highlandRoster98 is not null)
        {
            MoveHighlandTrainFromFront98(train, target, reverse);
            return;
        }
        RequireTrainRoute93();""")
edit("SurveyorTrainClearance98.cs",
    """        foreach(var train in _nativeTrains93!.Trains)""",
    """        foreach(var train in NativeTrains93)""")
edit("SurveyorEditorSession.NativeTrainUi93.cs",
    """{Bank(key.Session);foreach(var car in _nativeTrains93!.Trains.Single(t=>t.Key==key).Vehicles)""",
    """{Bank(key.Session);foreach(var car in NativeTrains93.Single(t=>t.Key==key).Vehicles)""")
edit("SurveyorEditorSession.Trains96.cs",
    """        try { RequireTrainRoute93(); } catch (InvalidOperationException) { return null; }
        var train = _nativeTrains93!.Trains.FirstOrDefault(t => t.Key == key);""",
    """        try { RequireTrainPreviewRoute98(); } catch (InvalidOperationException) { return null; }
        var train = NativeTrains93.FirstOrDefault(t => t.Key == key);""")
edit("SurveyorEditorSession.Trains96.cs",
    """        try { RequireTrainRoute93(); } catch (InvalidOperationException) { yield break; }""",
    """        try { RequireTrainPreviewRoute98(); } catch (InvalidOperationException) { yield break; }""")
edit("SurveyorEditorSession.Trains96.cs",
    """        try { RequireTrainRoute93(); } catch (InvalidOperationException) { return null; }
        ray = ray.Normalized();""",
    """        try { RequireTrainPreviewRoute98(); } catch (InvalidOperationException) { return null; }
        ray = ray.Normalized();""")
edit("SurveyorEditorSession.Trains96.cs",
    """        foreach (var train in _nativeTrains93!.Trains)""",
    """        foreach (var train in NativeTrains93)""")
