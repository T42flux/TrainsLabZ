"""Supplier edits added with wq.py."""

edit('TrainzLabWindow.BrowserRows78.cs', r'''    private static bool IsBrowserRow78(string id)=>!id.StartsWith("session-browser83-",StringComparison.Ordinal)&&(''',
    r'''    private void RevealSelectedBrowserRoute78()
    {
        if (_shellRoute is not { } selected) return;
        var routes = BrowserRoutes97f1;
        int index = routes.FindIndex(route => route.Id == selected.Id);
        var bounds = BrowserListBounds78(ShellUiW, ShellUiH);
        if (index < 0 || routes.Count * bounds.Pitch <= bounds.H) return;

        // Original RoutesMenu.ScrollListForSelection divides the integer
        // source pane height before writing the selected route's scroll.
        var (density, _, _) = BrowserSourceSpace78(ShellUiW, ShellUiH);
        int sourceHeight = (int)MathF.Round(bounds.H / density);
        SetBrowserListScroll78(index * bounds.Pitch - (sourceHeight / 2) * density);
    }

    private static bool IsBrowserRow78(string id)=>!id.StartsWith("session-browser83-",StringComparison.Ordinal)&&(''')

edit('TrainzLabWindow.TutorialBrowser121.cs', r'''        else SetShellState(ShellStateKind.Routes,"back");''',
    r'''        else
        {
            _browserSession = null;
            _browserSave = null;
            SetShellState(ShellStateKind.Routes, "back");
            RevealSelectedBrowserRoute78();
        }''')
