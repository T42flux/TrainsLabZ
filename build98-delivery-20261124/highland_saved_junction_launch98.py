"""Carry authenticated Highland junction choices from a saved editor to Driver."""

add("SceneAssets.HighlandSavedJunctions98.cs")

edit("SurveyorEditorSession.cs",
    """            InitializeAuthoring93(actualScene,authoring93);
            _expected=Capture();""",
    """            InitializeAuthoring93(actualScene,authoring93);
            if (_baseline.Track.IsPartitioned)
                BindHighlandJunctionEditor98(sceneOriginalTrack);
            _expected=Capture();""")

edit("UserNativeEnvelopeAdmission93.cs",
    """    internal string? RosworthF2Manifest98 { get; init; }""",
    """    internal string? RosworthF2Manifest98 { get; init; }
    internal IReadOnlyDictionary<uint,sbyte>? HighlandJunctionBranches98 { get; init; }""")
edit("UserNativeEnvelopeAdmission93.cs",
    """        bool reusableRosworthF298=false;
        try""",
    """        bool reusableRosworthF298=false;
        IReadOnlyDictionary<uint,sbyte>? highlandBranches = null;
        try""")
edit("UserNativeEnvelopeAdmission93.cs",
    """            userPath = verifiedNativeDirectory;""",
    """            if (authored.HighlandJunctions98 is not null)
            {
                if (basis.RuntimeRouteId != HighlandProfile4Placement98.Map ||
                    !original["route/mapfile.trk"].AsSpan().SequenceEqual(user["route/mapfile.trk"]) ||
                    !original["session/profile.trk"].AsSpan().SequenceEqual(user["session/profile.trk"]))
                    throw new InvalidDataException("Saved Highland junction directions need their exact original track banks.");
                string mapSource = Member(scene, "maps/" + basis.RuntimeRouteId);
                var journal = new SurveyorAuthoring93(authored, allowRoute: false, allowSession: false);
                var junctions = new SurveyorHighlandJunctionBank98(original["route/mapfile.trk"], mapSource, journal);
                highlandBranches = junctions.EffectiveBranches(SurveyorScope93.Session);
            }
            userPath = verifiedNativeDirectory;""")
edit("UserNativeEnvelopeAdmission93.cs",
    """            RosworthF2Manifest98=reusableRosworthF298 && topology is not null && remaining is not null ? expectedManifest : null""",
    """            RosworthF2Manifest98=reusableRosworthF298 && topology is not null && remaining is not null ? expectedManifest : null,
            HighlandJunctionBranches98=differences.Count==0 ? highlandBranches : null""")

edit("UserSessionSourceCoordinator93.cs",
    """    internal SceneAssets PrepareTopologySource93(SceneAssets original, RosworthEditorGeometry97f11? closedGeometry)
    {
        if(Native.Remaining93 is{}remaining)""",
    """    internal SceneAssets PrepareTopologySource93(SceneAssets original, RosworthEditorGeometry97f11? closedGeometry)
    {
        var source = PrepareNativeTopology93(original, closedGeometry);
        if (Native.HighlandJunctionBranches98 is { } branches)
            source.BindHighlandSavedJunctions98(branches);
        return source;
    }

    private SceneAssets PrepareNativeTopology93(SceneAssets original, RosworthEditorGeometry97f11? closedGeometry)
    {
        if(Native.Remaining93 is{}remaining)""")

edit("NativeNormalSession.cs",
    """        else if ((assets.HighlandProfile498?.JunctionBranches ??
            assets.NativeRemainingPlan93?.ProfileJunctionBranches98) is { Count: >0 } points98)""",
    """        else if ((assets.HighlandSavedJunctions98 ?? assets.HighlandProfile498?.JunctionBranches ??
            assets.NativeRemainingPlan93?.ProfileJunctionBranches98) is { Count: >0 } points98)""")
