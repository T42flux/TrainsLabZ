"""Admit passive local Track Objects through the shared Trackside catalogue."""

add("LocalTrackside98.cs")

edit('LocalKuidAddons98.cs', r'''    internal readonly Dictionary<SurveyorNativeKuid, SurveyorS1Resource> NightScenery98 = new();''',
    r'''    internal readonly Dictionary<SurveyorNativeKuid, SurveyorS1Resource> NightScenery98 = new();
    internal readonly Dictionary<SurveyorNativeKuid, TrainzLab.Engine.InstalledSignals98.Entry> Trackside = new();''')

edit('LocalKuidAddons98.cs', r'''        if (kind is not ("scenery" or "track" or "groundtexture"))''',
    r'''        if (kind is not ("scenery" or "track" or "trackside" or "groundtexture"))''')

edit('LocalKuidAddons98.cs', r'''            else
            {
                var info = ReadLocalSpline98''',
    r'''#if TRAINZLAB_SURVEYOR_90S1
            else if (kind == "trackside")
                loaded.Trackside.Add(key, ReadLocalTrackside98(row.GetProperty("trackside"), key, name,
                    meshes.Count, localMeshes.Count));
#endif
            else
            {
                var info = ReadLocalSpline98''')

edit('LocalKuidPackages98.cs', r'''kind is not ("scenery" or "track" or "groundtexture" or "traincar" or "consist" or "stockdonor")''',
    r'''kind is not ("scenery" or "track" or "trackside" or "groundtexture" or "traincar" or "consist" or "stockdonor")''')

edit('InstalledTrackObjects98.cs', r'''            assets.LocalAddons98.FreshDecorationMeshOffset98);
        return entries;''',
    r'''            assets.LocalAddons98.FreshDecorationMeshOffset98);
        foreach (var (key, entry) in assets.LocalAddons98.Trackside)
            entries.TryAdd(key, entry);
        return entries;''')

edit('SurveyorSplineInsertion98.cs', r'''    private bool TryOriginalTracksideOffset98(SurveyorNativeKuid asset,out float offset)
    {
        if(asset==''',
    r'''    private bool TryOriginalTracksideOffset98(SurveyorNativeKuid asset,out float offset)
    {
        if (_actualScene18.Assets.LocalAddons98.Trackside.TryGetValue(asset, out var local) &&
            local.Template.InstalledOffset98 is float authored)
        {
            offset = authored;
            return true;
        }
        if(asset==''')

edit('ImportedContentInventory98.cs', r'''"track" => "Splines", "scenery" => "Objects", _ => "Assets"''',
    r'''"track" => "Splines", "scenery" or "trackside" => "Objects", _ => "Assets"''')

edit('ImportedContentInventory98.cs', r'''if (kind is not ("scenery" or "track" or "groundtexture" or "consist")) return;''',
    r'''if (kind is not ("scenery" or "track" or "trackside" or "groundtexture" or "consist")) return;''')

edit('ImportedContentInventory98.cs', r'''        "groundtexture" => "textureenv",''',
    r'''        "groundtexture" => "textureenv",
        "trackside" => "trackobjects",''')

edit('AndroidLocalContentRestart98.cs', r'''if (kind is not ("scenery" or "track" or "groundtexture" or "consist"))''',
    r'''if (kind is not ("scenery" or "track" or "trackside" or "groundtexture" or "consist"))''')

edit('AndroidLocalContentRestart98.cs', r'''("scenery", ".obs") => ObjectsUse(member),''',
    r'''("scenery" or "trackside", ".obs") => ObjectsUse(member),''')

edit('TrainzLabWindow.ImportedContent98.cs', r'''{ Kind: "scenery" or "track" or "groundtexture" or "consist" } portable''',
    r'''{ Kind: "scenery" or "track" or "trackside" or "groundtexture" or "consist" } portable''')
