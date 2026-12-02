"""Keep the original event on a repeated authored Map visibility request."""

edit("TrainzLabWindow.DriverUi.cs",
     '''        if (_scene is null || _camera is null || visible == DriverMapVisible) return;
        // Interface.SetMapView toggles the overlay over the retained camera.''',
     '''        if (_scene is null || _camera is null) return;
        if (visible == DriverMapVisible)
        {
            // Original Interface.SetMapView posts on every explicit request.
            if (_sim is { SourcePostedRouter: not null } && _gslHost is { IsInProcess83: true, Available: true } host &&
                _shellState is (ShellStateKind.Driver or ShellStateKind.Paused))
                host.PostDriverCameraEvent98("Interface-Event", visible ? "MapViewOn" : "MapViewOff");
            return;
        }
        // Interface.SetMapView toggles the overlay over the retained camera.''')
