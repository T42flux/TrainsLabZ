"""Resolve Highland Surveyor preview poses from the admitted authoring overlay."""

edit("SceneAssets.SurveyorTrains93.cs",
    """    private byte[]? _surveyorTrainRoute93;
    internal byte[]? SurveyorTrainRouteBytes93""",
    """    private byte[]? _surveyorTrainRoute93;
    internal bool HighlandSurveyorTrainPoses98 { get; private set; }
    internal byte[]? SurveyorTrainRouteBytes93""")

edit("SceneAssets.SurveyorTrains93.cs",
    """    {if(_surveyorTrainRoute93 is null)throw new InvalidOperationException("Current editor train source is not prepared.");var view=(SceneAssets)MemberwiseClone();view._consists=vehicles.Consists.ToList();return view;}""",
    """    {
        if(_surveyorTrainRoute93 is null)throw new InvalidOperationException("Current editor train source is not prepared.");
        var view=(SceneAssets)MemberwiseClone();
        view._consists=vehicles.Consists.ToList();
        view.HighlandSurveyorTrainPoses98=vehicles.SourceSha256==HighlandProfile4Placement98.EntrySha &&
            vehicles.Members.Count>0 && vehicles.Members.All(row=>row.HighlandActor98.HasValue);
        return view;
    }""")

edit("NativeSourceSplineGeometry.cs",
    """            var coordinate = new NativeTrackCoordinate((int)seed.Handle, BitConverter.UInt32BitsToSingle(seed.DistanceBits), seed.Forward);
            if (!poses.TryResolve(coordinate, out var pose))""",
    """            var coordinate = new NativeTrackCoordinate((int)seed.Handle, BitConverter.UInt32BitsToSingle(seed.DistanceBits), seed.Forward);
#if TRAINZLAB_SURVEYOR_90S1
            if (bound.Assets.HighlandSurveyorTrainPoses98)
            {
                if (bound.Scene.Binding.Source.Sha256 != HighlandProfile4Placement98.TrackSha ||
                    seed.SessionSha256 != HighlandProfile4Placement98.EntrySha || seed.ProfileSha256 != HighlandProfile4Placement98.ProfileSha ||
                    seed.ResolvedHandle != seed.Handle || seed.ResolvedForward != seed.Forward)
                    throw new InvalidDataException("Edited Highland preview pose lost its exact source-owned directed span.");
                coordinate = new((int)seed.ResolvedHandle, BitConverter.UInt32BitsToSingle(seed.ResolvedDistanceBits), seed.ResolvedForward);
            }
#endif
            if (!poses.TryResolve(coordinate, out var pose))""")
