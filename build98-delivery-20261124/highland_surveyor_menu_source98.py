"""Expose the authenticated Highland editor source through the normal browser."""

edit("HighlandAuthoredRules98.cs",
    """    internal const string TimeClass = "TimeRateRule";""",
    """    internal const string EditorSourceFile = "authored-rules.json";
    internal const string EditorSourceSha = "2690bdc6d632e3b497eaf09be50a9c6f8f1e0b9c2336823271c5f02c17ace4d1";
    internal const string TimeClass = "TimeRateRule";""")
edit("SurveyorEditorSession.Authoring93.cs",
    """Path.Combine(scene.Assets.AssetsDir, "maps", scene.Assets.MapId, HighlandProfile4Session98.Bank, "authored-rules.json"),
                256 * 1024, "2690bdc6d632e3b497eaf09be50a9c6f8f1e0b9c2336823271c5f02c17ace4d1")""",
    """Path.Combine(scene.Assets.AssetsDir, "maps", scene.Assets.MapId, HighlandProfile4Session98.Bank, HighlandAuthoredRules98.EditorSourceFile),
                256 * 1024, HighlandAuthoredRules98.EditorSourceSha)""")
edit("ShellMenuModel.cs",
    """        LoadAuthoredSessions(root, origins);
        var rosworth""",
    """        LoadAuthoredSessions(root, origins);
        LoadHighlandEditorProfile98(root, origins);
        var rosworth""")
edit("ShellMenuModel.cs",
    """    private void LoadAuthoredSessions(string root, BrowserAssetOrigins98 origins)""",
    """    private void LoadHighlandEditorProfile98(string root, BrowserAssetOrigins98 origins)
    {
        var route = Routes.SingleOrDefault(row => row.Id == HighlandProfile4Placement98.Map &&
            row.SourceIdentity == HighlandProfile4Placement98.RouteKuid);
        if (route is null || !_sessions.TryGetValue(route.Id, out var entries) ||
            entries.Any(row => row.AuthoredProfileId == HighlandProfile4Session98.Id))
            return;

        string map = Path.Combine(root, "maps", route.Id);
        string descriptor = Path.Combine(map, NativeRouteContent111.EditorDescriptor97f11(route.Id, HighlandProfile4Session98.Id));
        string bank = Path.Combine(map, HighlandProfile4Session98.Bank);
        string sourcePath = Path.Combine(bank, HighlandAuthoredRules98.EditorSourceFile);
        if (!File.Exists(descriptor) || !File.Exists(sourcePath)) return;
        try
        {
            byte[] bytes = TrainzLab.Assets.PreparedLocalVehicleStore98.Read(sourcePath, 256 * 1024, HighlandAuthoredRules98.EditorSourceSha);
            using var source = JsonDocument.Parse(bytes);
            _ = TrainzLab.Assets.PreparedLocalVehicleStore98.Read(Path.Combine(bank, "profile.dat"),
                64 * 1024, HighlandProfile4Placement98.ProfileSha);
            entries.Add(new()
            {
                Id = HighlandProfile4Session98.Id, RouteId = route.Id, AuthoredProfileId = HighlandProfile4Session98.Id,
                Name = Text(source.RootElement, "name"), SourceIdentity = HighlandProfile4Placement98.ProfileKuid,
                BrowserOrigin98 = origins.Installed(HighlandProfile4Placement98.ProfileKuid),
                Kind = "authored-profile", State = "unavailable",
                Reason = "The original Driver Setup program is unavailable.",
                TrainCount = 5, VehicleCount = 45, RuleCount = 5, UnresolvedRules = 1,
            });
            route.SessionCount = entries.Count;
            AuthoredSessionInventoryCount++;
        }
        catch (Exception error) when (error is IOException or InvalidDataException or JsonException)
        {
            Console.WriteLine("Highland editor catalogue: " + error.Message);
        }
    }

    private void LoadAuthoredSessions(string root, BrowserAssetOrigins98 origins)""")
edit("TrainzLabWindow.SurveyorEditor90.cs",
    """            ? PackagedFreshSession98(selected.RouteId) ?? selected
            : selected;""",
    """            ? PackagedFreshSession98(selected.RouteId) ??
              (selected.RouteId == HighlandProfile4Placement98.Map
                  ? _shellSessions.FirstOrDefault(session => HighlandProfile4Session98.Matches(session.RouteId, session.AuthoredProfileId ?? ""))
                  : null) ?? selected
            : selected;""")
