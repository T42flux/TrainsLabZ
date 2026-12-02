"""Bind source-owned junction ports to the current Surveyor rail preview graph."""

edit("NativeSourceSplineGeometry.cs",
    """        var records = NativeCompletionBindings93.JunctionSources(assets,scene.Binding.Source);
        var fitted = records.Records;
#if TRAINZLAB_SURVEYOR_90S1
        if (editorRail is not null && assets.HighlandSurveyorTrainPoses98)
            fitted = FitHighlandPreviewJunctions98(assets, network, editorRail, fitted);
#endif""",
    """        IReadOnlyList<NativeJunctionRecord> fitted;
#if TRAINZLAB_SURVEYOR_90S1
        if (editorRail is not null && assets.SourceRailTopology98)
            fitted = CurrentPreviewJunctions98(assets, network, editorRail);
        else
#endif
        {
            fitted = NativeCompletionBindings93.JunctionSources(assets,scene.Binding.Source).Records;
#if TRAINZLAB_SURVEYOR_90S1
            if (editorRail is not null && assets.HighlandSurveyorTrainPoses98)
                fitted = FitHighlandPreviewJunctions98(assets, network, editorRail, fitted);
#endif
        }""")

edit("NativeSourceSplineGeometry.cs",
    """    private static IReadOnlyList<NativeJunctionRecord> FitHighlandPreviewJunctions98(SceneAssets assets,""",
    """#if TRAINZLAB_SURVEYOR_90S1
    private static IReadOnlyList<NativeJunctionRecord> CurrentPreviewJunctions98(SceneAssets assets,
        TrackNetwork network, NativeTopologyGraph93 rail)
    {
        var source = rail.Source.Source;
        if (source is null && rail.KnotVertices.Count == 0) return Array.Empty<NativeJunctionRecord>();
        if (source is null || !ReferenceEquals(source, assets.AuthoredRoute) || !ReferenceEquals(rail.Track, assets.Track))
            throw new InvalidDataException("The Surveyor junctions need their current native rail graph.");
        var records = new List<NativeJunctionRecord>();
        foreach (var (knot, owner) in rail.KnotVertices)
        {
            var ports = source.Knots[knot].Handles.Where(handle => handle != uint.MaxValue).ToArray();
            if (ports.Length < 3) continue;
            int vertex = network.CanonicalTrackVertex(owner);
            var edges = new int[ports.Length];
            for (int i = 0; i < ports.Length; i++)
                if (!network.TryAuthoredIncidentEdge(assets, ports[i], vertex, out edges[i]))
                    throw new InvalidDataException($"Current Surveyor junction {knot} lost its authored port {ports[i]}.");
            records.Add(new($"junction:knot:{knot}", vertex, knot, edges, network.Vertex(vertex)));
        }
        return records.AsReadOnly();
    }
#endif

    private static IReadOnlyList<NativeJunctionRecord> FitHighlandPreviewJunctions98(SceneAssets assets,""")
