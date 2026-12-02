"""Bind the exact monolithic Classic Trackside direction catalogue."""

add("ClassicTrackNavigation98.cs")
edit("NativeRouteContent111.cs", '''    public static (string File,string Sha256) DirectionSource(string map,string mapDirectory)
    {
        if (map == HighlandProfile4Placement98.Map)''', '''    public static (string File,string Sha256) DirectionSource(string map,string mapDirectory)
    {
        if (map == ClassicTrackNavigation98.OlderHighlandMap)
            return (ClassicTrackNavigation98.OlderHighlandFile, ClassicTrackNavigation98.OlderHighlandSha);
        if (map == HighlandProfile4Placement98.Map)''')
edit("NativeTrackNavigationInputs.cs", '''        if (assets.MapId == NorthbayFreeDrive98.MapId)
        {''', '''        if (assets.MapId == ClassicTrackNavigation98.OlderHighlandMap)
        {
            var classic = ClassicTrackNavigation98.Read(assets, route, root, map);
            return new(classic.Markers, classic.Placements);
        }
        if (assets.MapId == NorthbayFreeDrive98.MapId)
        {''')
