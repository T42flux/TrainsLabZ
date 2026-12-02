"""Recognize the same published Highland endpoint edits after authoring rebuilds."""

edit("SurveyorSourceGeometry20.cs",
    """    internal SurveyorHighlandEndpointMove98[]? HighlandEndpoints98 { get; init; }""",
    """    internal SurveyorHighlandEndpointMove98[]? HighlandEndpoints98 { get; init; }

    internal bool MatchesHighlandEndpoints98(SurveyorHighlandEndpointMove98[]? edits) =>
        ReferenceEquals(HighlandEndpoints98, edits) ||
        (HighlandEndpoints98 is not null && edits is not null && HighlandEndpoints98.AsSpan().SequenceEqual(edits));""")
edit("SurveyorTrackGraph20.cs",
    """    if (ReferenceEquals(current.HighlandEndpoints98, edits)) return current;""",
    """    if (current.MatchesHighlandEndpoints98(edits)) return current;""")
edit("SurveyorEditorSession.cs",
    """        if (HasHighlandEndpointTrack98 && !ReferenceEquals(CurrentSource20.HighlandEndpoints98, Authoring93.HighlandEndpoints98))""",
    """        if (HasHighlandEndpointTrack98 && !CurrentSource20.MatchesHighlandEndpoints98(Authoring93.HighlandEndpoints98))""")
