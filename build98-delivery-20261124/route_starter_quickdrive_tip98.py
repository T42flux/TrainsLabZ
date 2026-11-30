"""Keep the empty-world guide for routes without a scheduled starting train."""

edit("TrainzLabWindow.QuickDrivePopups111.cs",
    """        // This explicit port-created session seeds its source fleet immediately
        // after the normal editable-route constructor. Its transient empty
        // constructor frame is not an empty user route needing placement help.
        if(_shellLoad?.Session?.Id==RosworthFreeDrive922.SessionId&&_browserPendingRestore is null)return;""",
    """        // These starts fill the world after the editable-route constructor.
        // Evaluate the empty-world guide after accounting for their starting fleet.
        if (_browserPendingRestore is null &&
            (_shellLoad?.Session?.Id == RosworthFreeDrive922.SessionId ||
             _scene?.Assets is { MapId: NorthbayFreeDrive98.MapId,
                 RouteQuickDrive115: { RouteKuid: NorthbayFreeDrive98.MapKuid } } ||
             _scene?.Assets is { RouteQuickDrive115: not null } assets && HighlandC41FreeDrive98.HasBootstrap(assets)))
            return;""")
