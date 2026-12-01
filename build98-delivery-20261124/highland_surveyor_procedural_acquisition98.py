"""Verify the exact Highland procedural owner without a compound-shape lease."""

edit("SurveyorSourceGeometry20.cs", '''            foreach(uint id in _external)if(!source.Links.ContainsKey(id)||!resources.Snapshot(id).ResourceLoaded)throw new InvalidDataException("External render owner is not the actual loaded source shape.");''',
    '''            foreach (uint id in _external)
            {
                // Compound decks have a shape lease. The installed Highland
                // plan instead owns the authored curve and the rendered layout.
                bool procedural = id == HighlandProceduralTrackPlan98.Handle &&
                    _actual.HighlandProceduralTrack98 is not null &&
                    source.Links.TryGetValue(id, out var link) && link.Kuid == HighlandProceduralTrackPlan98.Wire &&
                    source.HighlandCurves98?.ContainsKey(id) == true;
                if (!procedural && (!source.Links.ContainsKey(id) || !resources.Snapshot(id).ResourceLoaded))
                    throw new InvalidDataException("External render owner is not the actual loaded source shape: " + id);
            }''')
