"""Read the saved Highland rules from their verified profile4 authoring data."""

edit("SurveyorEditorSession.Authoring93.cs",
    """        byte[] sourceBytes=File.ReadAllBytes(scene.Assets.SourceSessionPath);""",
    """        byte[] sourceBytes = scene.Assets.AuthoredSession is { } profile &&
            HighlandProfile4Session98.Matches(scene.Assets.MapId, profile.Id)
            ? PreparedLocalVehicleStore98.Read(
                Path.Combine(scene.Assets.AssetsDir, "maps", scene.Assets.MapId, HighlandProfile4Session98.Bank, "authored-rules.json"),
                256 * 1024, "2690bdc6d632e3b497eaf09be50a9c6f8f1e0b9c2336823271c5f02c17ace4d1")
            : File.ReadAllBytes(scene.Assets.SourceSessionPath);""")
