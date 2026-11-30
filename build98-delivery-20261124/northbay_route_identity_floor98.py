"""Seed new Northbay worlds from the validated route-only identity domain."""

edit("TrainzLabWindow.cs",
    "        if(_scene.Assets.MapId==NativeRouteContent111.Rosworth&&_scene.Assets.RouteQuickDrive115 is not null)",
    """        var routeOnly = _scene.Assets.RouteQuickDrive115;
        if (routeOnly is not null && (_scene.Assets.MapId == NativeRouteContent111.Rosworth ||
            _scene.Assets.MapId == NorthbayFreeDrive98.MapId && routeOnly.RouteKuid == NorthbayFreeDrive98.MapKuid))""")
