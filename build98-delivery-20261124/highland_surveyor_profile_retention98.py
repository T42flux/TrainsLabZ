"""Preserve the exact original Highland profile4 and its layer tables in Save and reopen."""

add("SurveyorHighlandProfileRetention98.cs")

edit("SurveyorEditorSession.cs",
    """private IReadOnlyList<SurveyorLayerReference18> ActualLayerReferences18()
{
    var rows""",
    """private IReadOnlyList<SurveyorLayerReference18> ActualLayerReferences18(bool includeProfileTrains = true)
{
    var rows""")
edit("SurveyorEditorSession.cs",
    """    _profileTrains20.RequireRetirementAuthority();rows.AddRange(_profileTrains20.Members.Select(m=>new SurveyorLayerReference18("session/profile.dat",m.TrainId,m.Layer)));
    return rows;""",
    """    if (includeProfileTrains)
    {
        _profileTrains20.RequireRetirementAuthority();
        rows.AddRange(_profileTrains20.Members.Select(m=>new SurveyorLayerReference18("session/profile.dat",m.TrainId,m.Layer)));
    }
    return rows;""")
edit("SurveyorEditorSession.cs",
    """        foreach(var reference in ActualLayerReferences18())_= _layers.Row(reference.Layer); // No dangling original actor/track/train layer at save.""",
    """        bool retainedProfile = SurveyorHighlandProfileRetention98.Preserve(baseline, current);
        foreach(var reference in ActualLayerReferences18(includeProfileTrains: !retainedProfile))
            _ = _layers.Row(reference.Layer);""")

edit("TrainzLabWindow.SurveyorSavedContext22.cs",
    """            sourceTrains.RequireRetirementAuthority();
            sourceTrains.ValidateSave(sourceProfile,NativeProfileJunctions98.RequireAndStrip(sourceProfile,desiredProfile,profilePoints98));""",
    """            if (context[0] == HighlandProfile4Placement98.Map)
            {
                var originalProfileCohort = new Dictionary<string,byte[]>(StringComparer.Ordinal)
                {
                    ["route/mapfile.trk"] = File.ReadAllBytes(original.SceneTrack),
                    ["session/profile.dat"] = sourceProfile,
                    ["route/mapfile.lyr"] = File.ReadAllBytes(Path.Combine(original.Bundle,"route","mapfile.lyr")),
                    ["session/profile.lyr"] = File.ReadAllBytes(Path.Combine(original.Bundle,"session","profile.lyr")),
                };
                if (!SurveyorHighlandProfileRetention98.Preserve(originalProfileCohort, files))
                    sourceTrains.RequireRetirementAuthority();
            }
            else sourceTrains.RequireRetirementAuthority();
            sourceTrains.ValidateSave(sourceProfile,NativeProfileJunctions98.RequireAndStrip(sourceProfile,desiredProfile,profilePoints98));""")
