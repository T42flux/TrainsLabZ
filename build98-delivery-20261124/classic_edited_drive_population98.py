"""Keep edited Classic playtests on their own saved vehicle population."""

edit("TrainzLabWindow.AuthoredSessions.cs",
    """            if (_browserPendingRestore is null && _scene.Assets.MapId == NorthbayFreeDrive98.MapId && _sim.Trains.Count == 0)
                _northbayStarterWorld98 = _sim;
            if (_browserPendingRestore is null && HighlandC41FreeDrive98.HasBootstrap(_scene.Assets))
                _highlandStarterWorld98 = _sim;""",
    """            if (_browserPendingRestore is null && _scene.Assets.RoutePlaytest98 is null)
            {
                if (_scene.Assets.MapId == NorthbayFreeDrive98.MapId && _sim.Trains.Count == 0)
                    _northbayStarterWorld98 = _sim;
                if (HighlandC41FreeDrive98.HasBootstrap(_scene.Assets))
                    _highlandStarterWorld98 = _sim;
            }""")
