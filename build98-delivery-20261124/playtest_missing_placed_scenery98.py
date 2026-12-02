"""Visualize unresolved ordinary OBS occurrences without rewriting their source records."""

add('PlaytestMissingScenery98.cs')

edit('NativeRuntimeSceneryTemplates93.cs', r'''                throw new InvalidDataException("Current native simple actor resource is absent from original assembly: "+key);''',
    r'''#if TRAINZLAB_SURVEYOR_90S1
                if (MissingSceneryOccurrence98.IsOrdinary(0x6d4f424a, key)) continue;
#endif
                throw new InvalidDataException("Current native simple actor resource is absent from original assembly: "+key);''')

edit('NativeObsSceneProjection93.cs', r'''                    throw new InvalidDataException("Added native actor has no original resource/class blueprint: "+actor.Key+" / "+actor.Resource);''',
    r'''#if TRAINZLAB_SURVEYOR_90S1
                    var missingPosition = World(actor.Position);
                    if (MissingSceneryOccurrence98.IsOrdinary(actor.Tag, actor.Resource) && actor.Coordinate is null &&
                        MissingSceneryOccurrence98.IsFinite(missingPosition))
                    {
                        projected.Add(actor.Key, new(actor, missingPosition, Degrees(actor.YawBits), null,
                            System.Array.Empty<int>(), bundle.Layers.Hidden(actor.Layer)));
                        continue;
                    }
#endif
                    throw new InvalidDataException("Added native actor has no original resource/class blueprint: "+actor.Key+" / "+actor.Resource);''')

edit('SurveyorEditorScene.cs', r'''        _originalLayers26=scene.PrepareSurveyorOriginalLayers26(originalRouteBindings,route,session,_occurrences21,sceneOriginalRouteObs,retainedLayers);
        if (scene.Assets.LocalAddons98.Trackside.Values.Any(entry => entry.LocalSignal98?.WorldName98 is not null))''',
    r'''        _originalLayers26=scene.PrepareSurveyorOriginalLayers26(originalRouteBindings,route,session,_occurrences21,sceneOriginalRouteObs,retainedLayers);
        _originalDrawnScenery98.UnionWith(originalRouteBindings.Actors
            .Where(actor => actor.PlacementIndices.Length > 0).Select(actor => actor.Key.Id));
        if (retainedLayers is not null)
            foreach (var entry in retainedLayers.Where(entry => entry.Occurrence.PlacementIndices.Length > 0))
                (entry.Occurrence.Key.Session ? _originalProfileDrawnScenery98 : _originalDrawnScenery98)
                    .Add(entry.Occurrence.Key.Id);
        scene.SurveyorMissingScenery98 = ReadMissingScenery98;
        if (scene.Assets.LocalAddons98.Trackside.Values.Any(entry => entry.LocalSignal98?.WorldName98 is not null))''')

edit('SurveyorEditorScene.cs', r'''            if (ReferenceEquals(_scene.SurveyorWorldSignalNames98?.Target, this)) _scene.SurveyorWorldSignalNames98 = null;
            _plainPoseSlots98.Clear();''',
    r'''            if (ReferenceEquals(_scene.SurveyorWorldSignalNames98?.Target, this)) _scene.SurveyorWorldSignalNames98 = null;
            if (ReferenceEquals(_scene.SurveyorMissingScenery98?.Target, this)) _scene.SurveyorMissingScenery98 = null;
            _plainPoseSlots98.Clear();''')

edit('Renderer.cs', r'''        if (!StructuresOnly) DrawWorldSignalNames98(scene, viewProj, frustum);''',
    r'''        if (!StructuresOnly)
        {
            DrawWorldSignalNames98(scene, viewProj, frustum);
            DrawMissingScenery98(scene, camera, viewProj, frustum);
        }''')

edit('Renderer.cs', r'''        ClearWorldSignalNameMeshes98();''',
    r'''        ClearWorldSignalNameMeshes98();
        _missingSceneryBox98?.Dispose();
        _missingSceneryLabel98?.Dispose();''')
