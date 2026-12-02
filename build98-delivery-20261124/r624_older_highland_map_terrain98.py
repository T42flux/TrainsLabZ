"""Bind the legacy Highland Map view to its pinned Classic ground and RGB board set."""

edit("NativeMapTerrainSource.cs", '''            "highland-valley-industries-trs22"=>("9549b032e0e7b05c91a03535158786cad84e05b8269d0f60df9697d51f26b87f","ccf77a0c2bcb3ee9182ee6501d0b4e2cdc3b099321288d4bd3f1a513e427ed34",4),''', '''            "highland-valley-industries-trs22"=>("9549b032e0e7b05c91a03535158786cad84e05b8269d0f60df9697d51f26b87f","ccf77a0c2bcb3ee9182ee6501d0b4e2cdc3b099321288d4bd3f1a513e427ed34",4),
            "highland-valley-industries-legacy"=>("d11bb4c2856e2565561cb543cafd4f203a0662bb2127b8f46b174b4c113f2e6f","a8d5ab843e0ed5c62f9781334625b93b7be18fcad3cf6c260a78db72ddd7db71",18),''')

edit("NativeMapTerrainSource.cs", '''        if ((mapId is "northbay-county-ts10" or "highland-valley-industries-trs22") &&''',
    '''        if (ImportedGroundIdentity98(mapId) is not null &&''')

edit("NativeMapTerrainSource.cs", '''        if (mapId is "northbay-county-ts10" or "highland-valley-industries-trs22")
            VerifyImportedGround98(mapDirectory, mapId, root);''',
    '''        if (ImportedGroundIdentity98(mapId) is { } imported)
            VerifyImportedGround98(mapDirectory, mapId, root, imported.Route, imported.Version);''')

edit("NativeMapTerrainSource.cs", '''    private static void VerifyImportedGround98(string directory, string mapId, JsonElement source)
    {
        string route = mapId == "northbay-county-ts10" ? "44700:829045:1" : "852338:100184:0";
        int version = mapId == "northbay-county-ts10" ? 13 : 28;''',
    '''    private static (string Route, int Version)? ImportedGroundIdentity98(string mapId) => mapId switch
    {
        "northbay-county-ts10" => ("44700:829045:1", 13),
        "highland-valley-industries-trs22" => ("852338:100184:0", 28),
        "highland-valley-industries-legacy" => ("946830:100004:0", 14),
        _ => null
    };

    private static void VerifyImportedGround98(string directory, string mapId, JsonElement source, string route, int version)
    {''')
