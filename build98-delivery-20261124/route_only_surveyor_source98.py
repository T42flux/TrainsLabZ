"""Use the authenticated editor profile when a route's Driver entry is route-only."""

edit("TrainzLabWindow.SurveyorEditor90.cs",
     """    private ShellSession? SurveyorBrowserSession90(bool routeBrowser)
        =>ResolveSurveyorBrowserSession98(routeBrowser?_shellSessions.FirstOrDefault():_browserSession);""",
     """    private ShellSession? SurveyorBrowserSession90(bool routeBrowser)
    {
        var selected = ResolveSurveyorBrowserSession98(routeBrowser ? _shellSessions.FirstOrDefault() : _browserSession);
        // A route-only Free Drive has no profile bank to edit. Route editing
        // can use an installed fresh editor profile, while Edit Session still
        // operates on the specific saved or authored profile the player chose.
        return routeBrowser && selected is { RouteQuickDrive115: true }
            ? PackagedFreshSession98(selected.RouteId) ?? selected
            : selected;
    }""")
