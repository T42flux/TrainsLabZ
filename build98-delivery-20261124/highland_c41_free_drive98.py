"""Arm the private C-41 pair after normal fresh Highland Driver registration."""

add("HighlandC41FreeDrive98.cs")

edit("TrainzLabWindow.AuthoredSessions.cs",
    """        _northbayStarterWorld98 = null;
        if(_scene?.Assets.RouteQuickDrive115 is not null)""",
    """        _northbayStarterWorld98 = null;
        _highlandStarterWorld98 = null;
        if(_scene?.Assets.RouteQuickDrive115 is not null)""")

edit("TrainzLabWindow.AuthoredSessions.cs",
    """            if (_browserPendingRestore is null && _scene.Assets.MapId == NorthbayFreeDrive98.MapId)
                _northbayStarterWorld98 = _sim;""",
    """            if (_browserPendingRestore is null && _scene.Assets.MapId == NorthbayFreeDrive98.MapId)
                _northbayStarterWorld98 = _sim;
            if (_browserPendingRestore is null && HighlandC41FreeDrive98.HasBootstrap(_scene.Assets))
                _highlandStarterWorld98 = _sim;""")

edit("TrainzLabWindow.cs",
    "            AdvanceNorthbayFreeDrive98();",
    """            AdvanceNorthbayFreeDrive98();
            AdvanceHighlandC41FreeDrive98();""")
