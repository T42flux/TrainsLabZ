"""Admit the private imported Northbay and Highland Source64 Map board banks."""

edit("NativeMapTerrainSource.cs",
    '''            _=>throw new NotSupportedException("Original Map terrain source has not been reviewed: "+mapId)''',
    '''            "northbay-county-ts10"=>("40d36ad56c90dad63f46cbee2e7460b6bec8a739003f9db9f004bae5c2afe456","557dcfd4e957fd5f9bffeb43f5762f5dda9457df9fbce670ba1826d4bfc0029a",30),
            "highland-valley-industries-trs22"=>("9549b032e0e7b05c91a03535158786cad84e05b8269d0f60df9697d51f26b87f","ccf77a0c2bcb3ee9182ee6501d0b4e2cdc3b099321288d4bd3f1a513e427ed34",4),
            _=>throw new NotSupportedException("Original Map terrain source has not been reviewed: "+mapId)''')

edit("NativeMapTerrainSource.cs",
    '''        return LoadPinned(mapDirectory,mapId,manifestPin,gndPin,boardCount);''',
    '''        if ((mapId is "northbay-county-ts10" or "highland-valley-industries-trs22") &&
            originalGround is not null && originalGround != gndPin)
            throw new InvalidDataException("Imported Map terrain cannot borrow another original ground identity: " + mapId);
        return LoadPinned(mapDirectory,mapId,manifestPin,gndPin,boardCount);''')

edit("NativeMapTerrainSource.cs",
    '''        var boards=new List<Board>();var identities=new HashSet<(int,int)>();''',
    '''        if (mapId is "northbay-county-ts10" or "highland-valley-industries-trs22")
            VerifyImportedGround98(mapDirectory, mapId, root);
        var boards=new List<Board>();var identities=new HashSet<(int,int)>();''')

edit("NativeMapTerrainSource.cs",
    '''    /// <summary>build97-fix1: a blank route's own boards (minimap tiles of its GND).</summary>''',
    '''    private static void VerifyImportedGround98(string directory, string mapId, JsonElement source)
    {
        string route = mapId == "northbay-county-ts10" ? "44700:829045:1" : "852338:100184:0";
        int version = mapId == "northbay-county-ts10" ? 13 : 28;
        using var manifest = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(directory, "manifest.json")));
        string? bank = source.GetProperty("sourceGroundBankSha256").GetString();
        var authority = manifest.RootElement;
        if (source.GetProperty("routeKuid").GetString() != route || source.GetProperty("sourceGndVersion").GetInt32() != version ||
            authority.GetProperty("id").GetString() != mapId || authority.GetProperty("sourceRoute").GetProperty("kuid").GetString() != route ||
            authority.GetProperty("externalGroundCatalogue98").GetProperty("manifestSha256").GetString() != bank ||
            UserSessionSourceCoordinator93.HashFile(Path.Combine(directory, "external-ground-catalogue", "manifest.json"), 1024 * 1024) != bank)
            throw new InvalidDataException("Imported Map terrain and its exact route palette differ: " + mapId);
        foreach (var member in source.GetProperty("sourceHashes").EnumerateObject())
        {
            if (Path.GetFileName(member.Name) != member.Name || Path.GetExtension(member.Name) != ".gnd" ||
                UserSessionSourceCoordinator93.HashFile(Path.Combine(directory, "native-source", "route", member.Name), 8 * 1024 * 1024) != member.Value.GetString())
                throw new InvalidDataException("Imported Map terrain Classic ground member changed: " + member.Name);
        }
    }

    /// <summary>build97-fix1: a blank route's own boards (minimap tiles of its GND).</summary>''')
