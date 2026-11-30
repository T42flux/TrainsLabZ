"""Admit the original Highland MOSignal source actors through normal Driver registration."""

add("HighlandSignalRegistry98.cs")

edit("NativeRouteContent111.cs",
    "    public static string SignalFile(string map)=>map==NorthbayFreeDrive98.MapId?",
    "    public static string SignalFile(string map)=>map==HighlandCompoundDriver98.Map?HighlandSignalRegistry98.File:map==NorthbayFreeDrive98.MapId?")
edit("NativeRouteContent111.cs",
    "    public static string SignalHash(string map)=>map==NorthbayFreeDrive98.MapId?",
    "    public static string SignalHash(string map)=>map==HighlandCompoundDriver98.Map?HighlandSignalRegistry98.Sha:map==NorthbayFreeDrive98.MapId?")
edit("NativeRouteContent111.cs",
    "        if (map == NorthbayFreeDrive98.MapId) return NorthbayBufferSignals98.Source(mapDirectory);",
    """        if (map == HighlandCompoundDriver98.Map) return HighlandSignalRegistry98.Source(mapDirectory);
        if (map == NorthbayFreeDrive98.MapId) return NorthbayBufferSignals98.Source(mapDirectory);""")

edit("NativeDefaultSignalBindings83.cs",
    '                aliases.Length!=row.GetProperty("placementIndices").GetArrayLength())',
    '                aliases.Length!=HighlandSignalRegistry98.AliasCount(mapId,row))')

edit("InProcessRouteRegistry83.cs",
    '            if (group.Count + inactive == 0 || group.Count + inactive != source.GetProperty("placementIndices").GetArrayLength())',
    '            if (group.Count + inactive == 0 || group.Count + inactive != HighlandSignalRegistry98.AliasCount(mapId, source))')
edit("InProcessRouteRegistry83.cs",
    '''            int edge = currentCoordinate93?.Edge??Integer(host, "edge") ?? throw new InvalidDataException("Signal lacks a source edge.");
            double t = currentCoordinate93?.T??Number(host, "t", .5); graph.ValidateCoordinate(edge, t);''',
    '''            (int Edge, double T)? highlandCoordinate = currentCoordinate93 is null && mapId == HighlandCompoundDriver98.Map
                ? HighlandSignalRegistry98.FittedCoordinate(admission.RootElement, Text(row, "id"), hashes["track.bin"]) : null;
            int edge = currentCoordinate93?.Edge ?? highlandCoordinate?.Edge ?? Integer(host, "edge") ??
                throw new InvalidDataException("Signal lacks a source edge.");
            double t = currentCoordinate93?.T ?? highlandCoordinate?.T ?? Number(host, "t", .5);
            graph.ValidateCoordinate(edge, t);''')
