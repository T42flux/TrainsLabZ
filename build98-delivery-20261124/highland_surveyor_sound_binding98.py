"""Bind the original Highland sound owners to the editor's verified OBS view."""

edit("ScenerySoundSystem.EditorLayers26.cs",
    "using TrainzLab.Engine.Surveyor.Backend26;",
    "using TrainzLab.Engine.Surveyor.Backend26;\nusing TrainzLab.Engine.Surveyor.Native;")
edit("ScenerySoundSystem.EditorLayers26.cs",
    """    public int AdoptEditorSidecar26(byte[] actualSidecar)
    {
        if(_editorOwnerRetired26)""",
    """    public int AdoptEditorSidecar26(byte[] actualSidecar) => AdoptEditorSidecar26(actualSidecar, null);

    internal int AdoptHighlandEditorSidecar98(byte[] actualSidecar, byte[] originalEditorObs)
    {
        if (_sourceAssets is not { MapId: HighlandProfile4Placement98.Map, HighlandStaticExpansion98: not null })
            throw new InvalidDataException("Highland sound binding requires the loaded original sound bank.");
        var owners = new SurveyorNativeRecords(originalEditorObs, 0, 9);
        if (owners.EndOffset != originalEditorObs.Length)
            throw new InvalidDataException("Highland sound binding has an unowned OBS suffix.");
        return AdoptEditorSidecar26(actualSidecar, owners.Records.ToDictionary(owner => owner.Id));
    }

    private int AdoptEditorSidecar26(byte[] actualSidecar, IReadOnlyDictionary<uint, SurveyorNativeRecord>? highlandOwners)
    {
        if(_editorOwnerRetired26)""")
edit("ScenerySoundSystem.EditorLayers26.cs",
    """            if(instance.OriginalRow26 is not{}catalogue||!rows.TryGetValue(catalogue.GetProperty("recordId").GetUInt32(),out var sidecar))continue;
            bool legacyRosworth""",
    """            if(instance.OriginalRow26 is not{}catalogue)continue;
            uint id = catalogue.GetProperty("recordId").GetUInt32();
            if (highlandOwners is not null && !catalogue.TryGetProperty("recordOffset", out _))
            {
                // The source sound row has the full KUID and render occurrences.
                // Bind through the exact converted OBS record for its tag and offset.
                if (!highlandOwners.TryGetValue(id, out var owner) || !rows.TryGetValue(id, out var highland) ||
                    owner.Asset.ToString() != catalogue.GetProperty("kuid").GetString() ||
                    !highland.GetProperty("placementIndices").EnumerateArray().Select(value => value.GetInt32())
                        .SequenceEqual(instance.Indices))
                    throw new InvalidDataException("Highland sound has a different original actor or placement owner: " + id);
                instance.OriginalRow26 = highland;
                continue;
            }
            if (!rows.TryGetValue(id, out var sidecar)) continue;
            bool legacyRosworth""")
edit("SurveyorEnvironmentHost28.cs",
    """            int adopted=sounds.AdoptEditorSidecar26(Mapping);""",
    """            int adopted = _scene.Assets.MapId == HighlandProfile4Placement98.Map
                ? sounds.AdoptHighlandEditorSidecar98(Mapping, OriginalObs)
                : sounds.AdoptEditorSidecar26(Mapping);""")
