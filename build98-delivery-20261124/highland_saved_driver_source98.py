"""Apply the verified Highland spline and roster journals to the actual Driver input."""

add("HighlandSavedDriverSource98.cs")

edit("SceneData.cs",
    "    public TrackData? Other { get; init; }",
    """    private TrackData? originalOtherTrack98;
    public TrackData? Other { get => originalOtherTrack98; init => originalOtherTrack98 = value; }""")

edit("AssetLoader.cs",
    '''                throw new InvalidDataException(
                    $"track.bin: junction index {junctions[i]} >= {vertexCount}");

        double total = 0;''',
    '''                throw new InvalidDataException(
                    $"track.bin: junction index {junctions[i]} >= {vertexCount}");

        return TrackFromBuffers98(vertices, edges, junctions);
    }

    internal static TrackData TrackFromBuffers98(float[] vertices, uint[] edges, uint[] junctions)
    {
        int edgeCount = edges.Length / 2;
        double total = 0;''')

edit("HighlandProfile4Session98.cs",
    "using TrainzLab.Engine;",
    """using TrainzLab.Engine;
using TrainzLab.Engine.Surveyor.EditorIntegration;""")
edit("HighlandProfile4Session98.cs",
    "        internal static SceneAssets Apply(SceneAssets assets)",
    "        internal static SceneAssets Apply(SceneAssets assets, SurveyorHighlandRoster98? roster = null)")
edit("HighlandProfile4Session98.cs",
    "            var models = profile.BindModels(assets);",
    """            var models = profile.BindModels(assets);
            var positions = roster?.Read().SelectMany(train => train.Members)
                .ToDictionary(car => car.Source.Actor, car => car.Coordinate);""")
edit("HighlandProfile4Session98.cs",
    "                    var placed = DescribeCar98(car, sourceTrack, track, car.Source.Coordinate);",
    """                    var coordinate = positions is null ? car.Source.Coordinate : positions[car.Source.Actor];
                    var placed = DescribeCar98(car, sourceTrack, track, coordinate);""")

edit("NativeSourceSplineGeometry.cs",
    """#if TRAINZLAB_SURVEYOR_90S1
            if (bound.Assets.HighlandSurveyorTrainPoses98)
            {""",
    """            bool useSavedHighlandPose = bound.Assets.HighlandSavedRoster98;
#if TRAINZLAB_SURVEYOR_90S1
            useSavedHighlandPose |= bound.Assets.HighlandSurveyorTrainPoses98;
#endif
            if (useSavedHighlandPose)
            {""")
edit("NativeSourceSplineGeometry.cs",
    """                    throw new InvalidDataException("Edited Highland preview pose lost its exact source-owned directed span.");
                coordinate = new((int)seed.ResolvedHandle, BitConverter.UInt32BitsToSingle(seed.ResolvedDistanceBits), seed.ResolvedForward);
            }
#endif""",
    """                    throw new InvalidDataException("Edited Highland vehicle pose lost its exact source-owned directed span.");
                coordinate = new((int)seed.ResolvedHandle, BitConverter.UInt32BitsToSingle(seed.ResolvedDistanceBits), seed.ResolvedForward);
            }""")

edit("NativeNormalSession.cs",
    "            world.BindAuthoredInitialGeometry(assets, route, AuthoredSeedCoordinateKind.Raw);",
    """            world.BindAuthoredInitialGeometry(assets, route, assets.HighlandSavedRoster98
                ? AuthoredSeedCoordinateKind.Resolved : AuthoredSeedCoordinateKind.Raw);""")

edit("UserSessionSourceCoordinator93.cs",
    "        var source = PrepareNativeTopology93(original, closedGeometry);",
    """        var source = PrepareNativeTopology93(original, closedGeometry);
        source = source.WithHighlandSavedDriverSource98(Row.Authoring, Native.OriginalBundle);""")

edit("UserNativeEnvelopeAdmission93.cs",
    """            // With no recorded differences and no admitted bookmark edit, raw contains""",
    """            if ((authored.HighlandEndpoints98 is not null || authored.HighlandRoster98 is not null) &&
                (basis.RuntimeRouteId != HighlandProfile4Placement98.Map || conversion is not null || water is not null ||
                 height is not null || track is not null || topology is not null || remaining is not null ||
                 (differences.Count != 0 && layerMetadata is not { OnlyMetadataChanges: true })))
                throw new NotSupportedException("Saved Highland journals require unchanged physical route and profile members.");
            // With no recorded differences and no admitted bookmark edit, raw contains""")

edit("UserNativeEnvelopeAdmission93.cs",
    "            HighlandJunctionBranches98=differences.Count==0 ? highlandBranches : null",
    """            HighlandJunctionBranches98=differences.Count==0 ||
                (layerMetadata is { OnlyMetadataChanges: true } && differences.All(row => row.Member is "route/mapfile.lyr" or "session/profile.lyr"))
                ? highlandBranches : null""")
