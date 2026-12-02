"""Use the same authored Highland roster at Save validation and editor reopen."""

owner = "TrainzLabWindow.SurveyorSavedContext22.cs"
edit(owner,
    """        byte[] sourceProfile=File.ReadAllBytes(original.SceneProfile),desiredProfile=files["session/profile.dat"];
        var profilePoints98""",
    """        byte[] sourceProfile=File.ReadAllBytes(original.SceneProfile),desiredProfile=files["session/profile.dat"];
        bool highland = HighlandProfile4Session98.Matches(session.RouteId, session.AuthoredProfileId ?? "");
        var profilePoints98""")
edit(owner,
    """        if(authoring93?.TrainAuthoring93 is{}trainReceipt93)""",
    """        if (highland)
        {
            var originalProfileCohort = new Dictionary<string,byte[]>(StringComparer.Ordinal)
            {
                ["route/mapfile.trk"] = File.ReadAllBytes(original.SceneTrack),
                ["session/profile.dat"] = sourceProfile,
                ["route/mapfile.lyr"] = File.ReadAllBytes(Path.Combine(original.Bundle,"route","mapfile.lyr")),
                ["session/profile.lyr"] = File.ReadAllBytes(Path.Combine(original.Bundle,"session","profile.lyr")),
            };
            if (!SurveyorHighlandProfileRetention98.Preserve(originalProfileCohort, files) ||
                authoring93 is null || authoring93.TrainAuthoring93 is not null || profilePoints98 is { Length: > 0 })
                throw new InvalidDataException("Highland reopen requires the original profile4 banks and scoped authoring document.");
        }
        else if(authoring93?.TrainAuthoring93 is{}trainReceipt93)""")
edit(owner,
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
            else sourceTrains.RequireRetirementAuthority();""",
    """            sourceTrains.RequireRetirementAuthority();""")
edit(owner,
    """            if(authoredTrains93 is not null)authoredTrains93.RequireNative(files["route/mapfile.trc"],desiredProfile);
            else _=SurveyorTrainVisibility90.BindSourceFrames90(scene.Assets,sourceProfile,desiredProfile);""",
    """            if (highland)
            {
                var source = scene.Assets.AuthoredRoute ?? throw new InvalidDataException("Highland reopen is missing its authored rail graph.");
                var profile = scene.Assets.AuthoredSession ?? throw new InvalidDataException("Highland reopen is missing its authored profile.");
                byte[] entry = TrainzLab.Assets.PreparedLocalVehicleStore98.Read(profile.PlacementPath,
                    64 * 1024, HighlandProfile4Placement98.EntrySha);
                _ = new SurveyorHighlandRoster98(source, desiredProfile, entry, files["session/profile.lyr"],
                    new SurveyorAuthoring93(authoring93!, allowRoute: !scope, allowSession: scope));
            }
            else if(authoredTrains93 is not null)authoredTrains93.RequireNative(files["route/mapfile.trc"],desiredProfile);
            else _=SurveyorTrainVisibility90.BindSourceFrames90(scene.Assets,sourceProfile,desiredProfile);""")
