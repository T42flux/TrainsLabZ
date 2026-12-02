"""Bind original shared sound actors to the authenticated Surveyor placement sets."""

edit("ScenerySoundSystem.EditorLayers26.cs", '''        string originalHash = NativeBytes.Hash(originalBytes);
        if (originalHash != "754c3db3b134aaf439f31937ba76f3ab0a440805e4b64b541069aa311c04ccbc" &&
            (RouteCatalogues98.DeclaredFile(source.MapId, "scenerySounds") is null ||''', '''        string originalHash = NativeBytes.Hash(originalBytes);
        bool shared = RouteCatalogues98.DeclaredFile(source.MapId, "scenerySounds") is not null;
        if (originalHash != "754c3db3b134aaf439f31937ba76f3ab0a440805e4b64b541069aa311c04ccbc" &&
            (!shared ||''')
edit("ScenerySoundSystem.EditorLayers26.cs", '''        return AdoptEditorSidecar26(actualSidecar, null, originalOwners);
    }

    private int AdoptEditorSidecar26(byte[] actualSidecar, IReadOnlyDictionary<uint, SurveyorNativeRecord>? highlandOwners,
        IReadOnlyDictionary<uint, JsonElement>? originalOwners = null)''', '''        return AdoptEditorSidecar26(actualSidecar, null, originalOwners, remapEditorPlacements: shared);
    }

    private int AdoptEditorSidecar26(byte[] actualSidecar, IReadOnlyDictionary<uint, SurveyorNativeRecord>? highlandOwners,
        IReadOnlyDictionary<uint, JsonElement>? originalOwners = null, bool remapEditorPlacements = false)''')
edit("ScenerySoundSystem.EditorLayers26.cs", '''                    !original.GetProperty("placementIndices").EnumerateArray().Select(value => value.GetInt32()).SequenceEqual(instance.Indices) ||
                    !sidecar.GetProperty("placementIndices").EnumerateArray().Select(value => value.GetInt32()).SequenceEqual(instance.Indices))
                    throw new InvalidDataException("Northbay sound has a different original or editor actor: " + id);
                instance.OriginalRow26 = sidecar;''', '''                    !original.GetProperty("placementIndices").EnumerateArray().Select(value => value.GetInt32()).SequenceEqual(instance.Indices))
                    throw new InvalidDataException("Northbay sound has a different original or editor actor: " + id);
                int[] editorPlacements = sidecar.GetProperty("placementIndices").EnumerateArray().Select(value => value.GetInt32()).ToArray();
                if (!editorPlacements.SequenceEqual(instance.Indices))
                {
                    if (!remapEditorPlacements)
                        throw new InvalidDataException("Northbay sound has a different editor occurrence set: " + id);
                    instance.Indices = editorPlacements;
                    changed++;
                }
                instance.OriginalRow26 = sidecar;''')
