"""Bind original Northbay SoundScripts through the authenticated editor OBS conversion."""

edit("ScenerySoundSystem.EditorLayers26.cs",
    "    private int AdoptEditorSidecar26(byte[] actualSidecar, IReadOnlyDictionary<uint, SurveyorNativeRecord>? highlandOwners)",
    """    internal int AdoptNorthbayEditorSidecar98(byte[] actualSidecar)
    {
        if (_sourceAssets is not { MapId: NorthbayFreeDrive98.MapId } source ||
            NativeBytes.Hash(actualSidecar) != "013b30f6cef41ad5496c9651d3a9b3ca56e88857ff53bdb816d424f17140a08f")
            throw new InvalidDataException("Northbay sounds require the exact migrated editor mapping.");
        string originalMap = Path.Combine(source.AssetsDir, "maps", source.MapId, "source_scenery.json");
        UserSessionRegistry93.NoLinks(originalMap);
        byte[] originalBytes = File.ReadAllBytes(originalMap);
        if (NativeBytes.Hash(originalBytes) != "754c3db3b134aaf439f31937ba76f3ab0a440805e4b64b541069aa311c04ccbc")
            throw new InvalidDataException("Northbay sounds require the exact original OBS8 placement mapping.");
        using var original = JsonDocument.Parse(originalBytes);
        var originalOwners = original.RootElement.GetProperty("records").EnumerateArray()
            .ToDictionary(row => row.GetProperty("recordId").GetUInt32());
        return AdoptEditorSidecar26(actualSidecar, null, originalOwners);
    }

    private int AdoptEditorSidecar26(byte[] actualSidecar, IReadOnlyDictionary<uint, SurveyorNativeRecord>? highlandOwners,
        IReadOnlyDictionary<uint, JsonElement>? originalOwners = null)""")

edit("ScenerySoundSystem.EditorLayers26.cs",
    """            if (!rows.TryGetValue(id, out var sidecar)) continue;
            bool legacyRosworth""",
    """            if (!rows.TryGetValue(id, out var sidecar)) continue;
            if (originalOwners is not null)
            {
                if (!originalOwners.TryGetValue(id, out var original) ||
                    original.GetProperty("recordOffset").GetInt32() != catalogue.GetProperty("recordOffset").GetInt32() ||
                    original.GetProperty("tag").GetString() != catalogue.GetProperty("tag").GetString() ||
                    original.GetProperty("kuid").GetString() != catalogue.GetProperty("kuid").GetString() ||
                    original.GetProperty("tag").GetString() != sidecar.GetProperty("tag").GetString() ||
                    original.GetProperty("kuid").GetString() != sidecar.GetProperty("kuid").GetString() ||
                    !original.GetProperty("placementIndices").EnumerateArray().Select(value => value.GetInt32()).SequenceEqual(instance.Indices) ||
                    !sidecar.GetProperty("placementIndices").EnumerateArray().Select(value => value.GetInt32()).SequenceEqual(instance.Indices))
                    throw new InvalidDataException("Northbay sound has a different original or editor actor: " + id);
                instance.OriginalRow26 = sidecar;
                continue;
            }
            bool legacyRosworth""")

edit("SurveyorEnvironmentHost28.cs",
    """            int adopted = _scene.Assets.MapId == HighlandProfile4Placement98.Map
                ? sounds.AdoptHighlandEditorSidecar98(Mapping, OriginalObs)
                : sounds.AdoptEditorSidecar26(Mapping);""",
    """            int adopted = _scene.Assets.MapId switch
            {
                HighlandProfile4Placement98.Map => sounds.AdoptHighlandEditorSidecar98(Mapping, OriginalObs),
                NorthbayFreeDrive98.MapId => sounds.AdoptNorthbayEditorSidecar98(Mapping),
                _ => sounds.AdoptEditorSidecar26(Mapping),
            };""")
