"""Use the admitted editor descriptor's occurrence digest for Northbay sounds."""

edit("TrainzLabWindow.SurveyorEnvironment28.cs",
    "            content.SceneObs,content.Mapping,content.Assembly,dormant26,editor.JunctionRecovery28);",
    "            content.SceneObs,content.Mapping,content.Assembly,content.Pins[content.Mapping],dormant26,editor.JunctionRecovery28);")

edit("SurveyorEnvironmentHost28.cs",
    "    string SceneObs,string Mapping,string Assembly,SurveyorDormantSceneryScope26? Dormant26=null,SurveyorJunctionRecovery28? Junction28=null);",
    "    string SceneObs,string Mapping,string Assembly,string MappingSha256,SurveyorDormantSceneryScope26? Dormant26=null,SurveyorJunctionRecovery28? Junction28=null);")

edit("SurveyorEnvironmentHost28.cs",
    "    private readonly SurveyorJunctionRecovery28? _junction28;",
    """    private readonly SurveyorJunctionRecovery28? _junction28;
    private readonly string _mappingSha256;""")

edit("SurveyorEnvironmentHost28.cs",
    "        OriginalObs=File.ReadAllBytes(content.SceneObs);Mapping=File.ReadAllBytes(content.Mapping);",
    """        OriginalObs=File.ReadAllBytes(content.SceneObs);Mapping=File.ReadAllBytes(content.Mapping);
        _mappingSha256 = content.MappingSha256;""")

edit("SurveyorEnvironmentHost28.cs",
    "                NorthbayFreeDrive98.MapId => sounds.AdoptNorthbayEditorSidecar98(Mapping),",
    "                NorthbayFreeDrive98.MapId => sounds.AdoptNorthbayEditorSidecar98(Mapping, _mappingSha256),")

edit("ScenerySoundSystem.EditorLayers26.cs",
    """    internal int AdoptNorthbayEditorSidecar98(byte[] actualSidecar)
    {
        if (_sourceAssets is not { MapId: NorthbayFreeDrive98.MapId } source ||
            NativeBytes.Hash(actualSidecar) != "013b30f6cef41ad5496c9651d3a9b3ca56e88857ff53bdb816d424f17140a08f")
            throw new InvalidDataException("Northbay sounds require the exact migrated editor mapping.");""",
    """    internal int AdoptNorthbayEditorSidecar98(byte[] actualSidecar, string mappingSha256)
    {
        if (_sourceAssets is not { MapId: NorthbayFreeDrive98.MapId } source ||
            !NativeBytes.Hash(actualSidecar).Equals(mappingSha256, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Northbay sounds require the editor mapping pinned by the admitted descriptor.");""")
