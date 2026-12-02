"""Keep Northbay’s original editor sound actors with the shared scene catalogue."""

edit("ScenerySoundSystem.EditorLayers26.cs", '''        string originalMap = Path.Combine(source.AssetsDir, "maps", source.MapId, "source_scenery.json");
        UserSessionRegistry93.NoLinks(originalMap);
        byte[] originalBytes = File.ReadAllBytes(originalMap);
        if (NativeBytes.Hash(originalBytes) != "754c3db3b134aaf439f31937ba76f3ab0a440805e4b64b541069aa311c04ccbc")
            throw new InvalidDataException("Northbay sounds require the exact original OBS8 placement mapping.");''', '''        string map = Path.Combine(source.AssetsDir, "maps", source.MapId);
        string originalMap = Path.Combine(map, "source_scenery.json");
        UserSessionRegistry93.NoLinks(originalMap);
        byte[] originalBytes = File.ReadAllBytes(originalMap);
        string originalHash = NativeBytes.Hash(originalBytes);
        if (originalHash != "754c3db3b134aaf439f31937ba76f3ab0a440805e4b64b541069aa311c04ccbc" &&
            (RouteCatalogues98.DeclaredFile(source.MapId, "scenerySounds") is null ||
             !NativeMapNameSource.Load(map).SourceHashes.TryGetValue("source_scenery.json", out var verified) ||
             originalHash != verified))
            throw new InvalidDataException("Northbay sounds require the exact original OBS8 placement mapping.");''')
