"""Reopen the exact Northbay saved session through the ordinary Edit Session action."""

edit("NorthbayRouteEditorResume98.cs", '''    private const string Marker = "northbay-route-editor98";''', '''    private static string Marker(bool sessionScope) => sessionScope ? "northbay-first-save-editor98" : "northbay-route-editor98";''')
edit("NorthbayRouteEditorResume98.cs", '''    internal static (string Path, string ManifestSha256)? Read(string? stateDirectory)
    {
        string root = Path.Combine(PlayerDataLayout98.LocalRoutes(stateDirectory), "surveyor");
        string marker = Path.Combine(root, Marker);''', '''    internal static (string Path, string ManifestSha256)? Read(string? stateDirectory, bool sessionScope = false)
    {
        string root = Path.Combine(PlayerDataLayout98.LocalRoutes(stateDirectory), "surveyor");
        string marker = Path.Combine(root, Marker(sessionScope));''')
edit("NorthbayRouteEditorResume98.cs", '''    internal static void Write(string root, string folder, string manifest)''', '''    internal static void Write(string root, string folder, string manifest, bool sessionScope = false)''')
edit("NorthbayRouteEditorResume98.cs", '''        string marker = Path.Combine(root, Marker);
        string temporary = Path.Combine(root, Marker + "." + Guid.NewGuid().ToString("N"));''', '''        string markerName = Marker(sessionScope);
        string marker = Path.Combine(root, markerName);
        string temporary = Path.Combine(root, markerName + "." + Guid.NewGuid().ToString("N"));''')

edit("TrainzLabWindow.SurveyorEditor90.cs", '''            if (NorthbayFirstSaveEditor98.Matches(session) && (routes || !editSession))
                throw new InvalidOperationException("Use Edit Session for this exact original Northbay save.");''', '''            if (NorthbayFirstSaveEditor98.Matches(session))
            {
                if (routes || !editSession)
                    throw new InvalidOperationException("Use Edit Session for this exact original Northbay save.");
                if (NorthbayRouteEditorResume98.Read(_options.StateDir, sessionScope: true) is { } firstSave)
                {
                    ReopenSurveyorBundleScoped98(firstSave.Path, true, firstSave.ManifestSha256);
                    return;
                }
            }''')
edit("TrainzLabWindow.SurveyorEditor90.cs", '''            if (highland)
            {
                var checkpoint = new PendingHighlandCheckpoint98''', '''            if (_scene?.Assets.NorthbayFirstSave98 is not null)
            {
                NorthbayRouteEditorResume98.Write(parent, receipt.Destination, receipt.EnvelopeManifestSha25698!, sessionScope: true);
                _svLatestManualSave98 = null;
                _shellMessage = "Northbay County editor session saved.";
                return receipt.Destination;
            }
            if (highland)
            {
                var checkpoint = new PendingHighlandCheckpoint98''')
edit("TrainzLabWindow.SurveyorSavedContext22.cs", '''        else if (expectedManifest is not null && !routeOnly98)
            throw new InvalidDataException("The saved Northbay route locator points to a different editor document.");''', '''        else if (expectedManifest is not null &&
            (recovery93 is not null || (sessionScope == true
                ? !NorthbayFirstSaveEditor98.Matches(authoring93)
                : !routeOnly98)))
            throw new InvalidDataException("The saved Northbay locator points to a different editor document.");''')
edit("TrainzLabWindow.SurveyorSession98.cs", '''                return new(rule.Script,"",null,depth);''', '''                string label = _scene?.Assets.NorthbayFirstSave98 is not null
                    ? rule.SessionDisplayLabel98 ?? rule.Script : rule.Script;
                return new(label,"",null,depth);''')
