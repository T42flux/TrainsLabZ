"""Select the verified Highland Trackside5 direction catalogue."""

add("HighlandTrackNavigation98.cs")

edit("NativeRouteContent111.cs",
    """    public static (string File,string Sha256) DirectionSource(string map,string mapDirectory)
    {""",
    """    public static (string File,string Sha256) DirectionSource(string map,string mapDirectory)
    {
        if (map == HighlandProfile4Placement98.Map)
            return (HighlandTrackNavigation98.File, HighlandTrackNavigation98.Sha256);""")
edit("NativeTrackNavigationInputs.cs",
    """        if (assets.MapId == NorthbayFreeDrive98.MapId)""",
    """        if (assets.MapId == HighlandProfile4Placement98.Map)
        {
            var highland = HighlandTrackNavigation98.Read(mapDirectory, route, root, map);
            return new(highland.Markers, highland.Placements);
        }
        if (assets.MapId == NorthbayFreeDrive98.MapId)""")
