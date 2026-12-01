"""Connect the prepared Highland raw source cohort to the real editor host."""

edit("SurveyorEditorSession.HighlandObs98.cs",
    """        byte[] sceneRouteObs)""",
    """        byte[] sceneRouteObs, string? originalProfileObsDirectory)""")
edit("SurveyorEditorSession.HighlandObs98.cs",
    """            ? Path.Combine(assets.AssetsDir, "maps", assets.MapId, HighlandProfile4Session98.Bank)
            : null;""",
    """            ? originalProfileObsDirectory ?? throw new InvalidDataException("The Highland original profile OBS source is missing.")
            : null;""")
edit("SurveyorEditorSession.HighlandObs98.cs",
    """adapter.RequireOriginalMembers(_highlandObsMembers98.ToDictionary(member => member, member => nativeFiles[member],""",
    """adapter.RequireOriginalMembers(_highlandObsMembers98.ToDictionary(member => member, member => nativeFiles["source/" + member],""")
edit("SurveyorEditorSession.cs",
    """byte[]? originalRouteTrains93=null,byte[]? originalProfileTrains93=null)""",
    """byte[]? originalRouteTrains93=null,byte[]? originalProfileTrains93=null,string? originalProfileObsDirectory98=null)""")
edit("SurveyorEditorSession.cs",
    """BindHighlandObs98(actualScene.Assets, incoming22, sceneOriginalRouteObs);""",
    """BindHighlandObs98(actualScene.Assets, incoming22, sceneOriginalRouteObs, originalProfileObsDirectory98);""")
edit("TrainzLabWindow.SurveyorEditor90.cs",
    """File.ReadAllBytes(SurveyorMember90(content.OriginalBundle28??content.Bundle,"session/profile.dat")));""",
    """File.ReadAllBytes(SurveyorMember90(content.OriginalBundle28??content.Bundle,"session/profile.dat")),
                originalProfileObsDirectory98: loaded.Bundle.Track.IsPartitioned
                    ? SurveyorMember90(content.OriginalBundle28 ?? content.Bundle, "source/session") : null);""")
