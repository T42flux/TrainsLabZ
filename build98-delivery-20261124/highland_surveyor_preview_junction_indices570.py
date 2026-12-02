"""Bind Highland preview junctions to the freshly allocated graph by source knot."""

edit("NativeSourceSplineGeometry.cs",
    """    public static void BindNetwork(SceneAssets assets, TrackNetwork network)
    {""",
    """    public static void BindNetwork(SceneAssets assets, TrackNetwork network)
        => BindNetwork(assets, network, null);

    internal static void BindNetwork(SceneAssets assets, TrackNetwork network, NativeTopologyGraph93? editorRail)
    {""")
edit("NativeSourceSplineGeometry.cs",
    """        var mirror = new NativeJunctionController(scene.Binding, records.Records, () => network, assets);""",
    """        var fitted = records.Records;
#if TRAINZLAB_SURVEYOR_90S1
        if (editorRail is not null && assets.HighlandSurveyorTrainPoses98)
            fitted = FitHighlandPreviewJunctions98(assets, network, editorRail, fitted);
#endif
        var mirror = new NativeJunctionController(scene.Binding, fitted, () => network, assets);""")
edit("NativeSourceSplineGeometry.cs",
    """    /// <summary>Bootstrap an imported initial layout by durable authored""",
    """    private static IReadOnlyList<NativeJunctionRecord> FitHighlandPreviewJunctions98(SceneAssets assets,
        TrackNetwork network, NativeTopologyGraph93 rail, IReadOnlyList<NativeJunctionRecord> originals)
    {
        var source = assets.AuthoredRoute;
        if (source is null || source.Sha256 != HighlandProfile4Placement98.TrackSha ||
            !ReferenceEquals(rail.Source.Source, source) || !ReferenceEquals(rail.Track, assets.Track))
            throw new InvalidDataException("The Highland preview junction graph differs from its authored rail source.");
        var fitted = new List<NativeJunctionRecord>(originals.Count);
        foreach (var original in originals)
        {
            if (!rail.KnotVertices.TryGetValue(original.Knot, out int owner) ||
                !source.Knots.TryGetValue(original.Knot, out var knot))
                throw new InvalidDataException("The Highland preview lost the authored junction knot: " + original.Id);
            int vertex = network.CanonicalTrackVertex(owner);
            var ports = knot.Handles.Where(handle => handle != uint.MaxValue).ToArray();
            if (ports.Length != original.IncidentEdges.Length)
                throw new InvalidDataException("The Highland preview junction port count differs: " + original.Id);
            var edges = new int[ports.Length];
            for (int i = 0; i < ports.Length; i++)
                if (!network.TryAuthoredIncidentEdge(assets, ports[i], vertex, out edges[i]))
                    throw new InvalidDataException("The Highland preview lost an authored incident span: " + original.Id);
            fitted.Add(original with { JunctionNode = vertex, IncidentEdges = edges });
        }
        return fitted.AsReadOnly();
    }

    /// <summary>Bootstrap an imported initial layout by durable authored""")
edit("TrackNetwork.SurveyorTrains93.cs",
    """network.ApplySmoothPath(assets);NativeSourceSplineGeometry.BindNetwork(assets,network);""",
    """network.ApplySmoothPath(assets);NativeSourceSplineGeometry.BindNetwork(assets,network,rail);""")
