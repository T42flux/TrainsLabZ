"""Fill Highland's layer masks from the authenticated retained occurrence owners."""

edit("SurveyorHighlandObsEditor98.SceneInputs.cs",
    """    internal IReadOnlySet<uint>? MovableActorIds98 { get; private set; }""",
    """    internal IReadOnlySet<uint>? MovableActorIds98 { get; private set; }
    internal IReadOnlyList<RetainedSurveyorLayerOccurrence98> RetainedLayers98 { get; private set; } =
        Array.Empty<RetainedSurveyorLayerOccurrence98>();""")
edit("SurveyorHighlandObsEditor98.SceneInputs.cs",
    """        var allPlacements = new HashSet<int>();
        int placedActors = 0;""",
    """        var allPlacements = new HashSet<int>();
        var retainedLayers = new List<RetainedSurveyorLayerOccurrence98>();
        int placedActors = 0;""")
edit("SurveyorHighlandObsEditor98.SceneInputs.cs",
    """            if (!typed.Remove(id, out var binding)) continue;""",
    """            if (!typed.Remove(id, out var binding))
            {
                if (indices.Length != 0)
                {
                    byte[] sourceRecord = _members[origin.Member];
                    int offset = record.PayloadOffset;
                    bool compact = record.Tag == 0x6d6f6273; // sbom
                    if (!compact && (record.Tag is not (MapObject or 0x73674f62 or 0x74734f32 or 0x74744f62) ||
                        NativeBytes.U32(sourceRecord, offset) != 5))
                        throw new InvalidDataException("Highland layer occurrence lacks a proven MapObject5 owner: " + id);
                    int actorOffset = offset + (compact ? 0 : 10);
                    if (actorOffset + 33 >= offset + record.PayloadLength || sourceRecord[actorOffset] != 3)
                        throw new InvalidDataException("Highland layer occurrence lacks a proven Actor3 layer field: " + id);
                    var occurrence = new SurveyorLayerOccurrence26(new(false, id), record.Tag, record.Asset, indices);
                    retainedLayers.Add(new(occurrence, sourceRecord[actorOffset + 33]));
                }
                continue;
            }""")
edit("SurveyorHighlandObsEditor98.SceneInputs.cs",
    """        SceneBindings98 = bindings;
        return (view, scenery.ToFrozenDictionary());""",
    """        SceneBindings98 = bindings;
        RetainedLayers98 = retainedLayers.AsReadOnly();
        return (view, scenery.ToFrozenDictionary());""")

edit("Scene.SurveyorOriginalLayers26.cs",
    """        SurveyorOccurrenceClaims21 claims,byte[] originalObs)
        =>new(this,originalBindings,currentRoute,currentProfile,claims,originalObs);""",
    """        SurveyorOccurrenceClaims21 claims,byte[] originalObs,
        IReadOnlyList<RetainedSurveyorLayerOccurrence98>? retainedLayers = null)
        =>new(this,originalBindings,currentRoute,currentProfile,claims,originalObs,retainedLayers);

    internal sealed record RetainedSurveyorLayerOccurrence98(SurveyorLayerOccurrence26 Occurrence, byte Layer);""")
edit("Scene.SurveyorOriginalLayers26.cs",
    """        private readonly SurveyorLayerOccurrence26[] _bindings;""",
    """        private readonly SurveyorLayerOccurrence26[] _bindings;
        private readonly IReadOnlyDictionary<uint, byte> _retainedLayers98;""")
edit("Scene.SurveyorOriginalLayers26.cs",
    """            SurveyorS1Source source,SurveyorS1Source profile,SurveyorOccurrenceClaims21 claims,byte[] originalObs)""",
    """            SurveyorS1Source source,SurveyorS1Source profile,SurveyorOccurrenceClaims21 claims,byte[] originalObs,
            IReadOnlyList<RetainedSurveyorLayerOccurrence98>? retainedLayers)""")
edit("Scene.SurveyorOriginalLayers26.cs",
    """            _bindings=bindings.LayerOccurrences26.ToArray();var placed=new HashSet<int>();""",
    """            var original = bindings.LayerOccurrences26;
            var retained = retainedLayers ?? Array.Empty<RetainedSurveyorLayerOccurrence98>();
            _retainedLayers98 = retained.ToDictionary(row => row.Occurrence.Key.Id, row => row.Layer);
            if (original.Any(row => _retainedLayers98.ContainsKey(row.Key.Id)))
                throw new InvalidDataException("An original actor is registered with two layer owners.");
            _bindings=original.Concat(retained.Select(row => row.Occurrence)).ToArray();
            var placed=new HashSet<int>();""")
edit("Scene.SurveyorOriginalLayers26.cs",
    """                else
                {
                    // Typed trackside deletion keeps original batch ownership but masks its slots.""",
    """                else if (_retainedLayers98.TryGetValue(binding.Key.Id, out byte retainedLayer))
                    hidden = (layers.EffectiveFlags(retainedLayer)&4)!=0;
                else
                {
                    // Typed trackside deletion keeps original batch ownership but masks its slots.""")

edit("SurveyorEditorScene.cs",
    """        Func<uint,uint,bool?>? bridgeSplitProof = null, byte[]? originalSessionObs = null)""",
    """        Func<uint,uint,bool?>? bridgeSplitProof = null, byte[]? originalSessionObs = null,
        IReadOnlyList<Scene.RetainedSurveyorLayerOccurrence98>? retainedLayers = null)""")
edit("SurveyorEditorScene.cs",
    """scene.PrepareSurveyorOriginalLayers26(originalRouteBindings,route,session,_occurrences21,sceneOriginalRouteObs);""",
    """scene.PrepareSurveyorOriginalLayers26(originalRouteBindings,route,session,_occurrences21,sceneOriginalRouteObs,retainedLayers);""")
edit("SurveyorEditorSession.cs",
    """_terrainGpu21,_junctionRecovery28,bridgeSplitProof,originalSessionObs28));""",
    """_terrainGpu21,_junctionRecovery28,bridgeSplitProof,originalSessionObs28,_highlandObs98?.RetainedLayers98));""")

edit("SurveyorHighlandObsEditor98.SceneInputs.cs",
    """using TrainzLab.Engine.Surveyor.SceneIntegration;""",
    """using TrainzLab.Engine.Surveyor.SceneIntegration;
using RetainedSurveyorLayerOccurrence98 = TrainzLab.Engine.Scene.RetainedSurveyorLayerOccurrence98;""")
