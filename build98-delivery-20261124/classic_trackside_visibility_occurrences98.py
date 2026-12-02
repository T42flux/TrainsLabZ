"""Preserve the scene occurrence registration for hidden Classic Track Objects."""

owner = "Scene.cs"
edit(owner, '''        // ANG1 0x4dd9e4 checks visibility before attaching the actor's drawable.
        // Keep the source placement available to native track and checkpoint readers.
        bool surveyor = EditorLoad94;
        bool SkipSceneryPlacement(int index) => gateIndices.Contains(index) ||
            !surveyor && assets.Placements[index].SurveyorOnly98;
        var counts = new int[assets.Meshes.Count];''',
     '''        // ANG1 0x4dd9e4 checks Surveyor mode independently of track traversal.
        // The scene still registers each source occurrence for editor and save readback.
        bool driver = !EditorLoad94;
        var counts = new int[assets.Meshes.Count];''')
edit(owner, '''            if (SkipSceneryPlacement(i) || NightPlacement(i))
                continue;
            counts[assets.Placements[i].MeshId]++;''',
     '''            if (gateIndices.Contains(i) || NightPlacement(i))
                continue;
            counts[assets.Placements[i].MeshId]++;''')
edit(owner, '''            if (SkipSceneryPlacement(i) || NightPlacement(i))
                continue;
            SceneryPlacementData p = assets.Placements[i];''',
     '''            if (gateIndices.Contains(i) || NightPlacement(i))
                continue;
            SceneryPlacementData p = assets.Placements[i];''')
edit(owner, '''            if (localPointMotors98?.Contains(i) == true)
            {
                batch.HiddenSlots89 ??= new bool[batch.Count];''',
     '''            if (driver && p.SurveyorOnly98 || localPointMotors98?.Contains(i) == true)
            {
                batch.HiddenSlots89 ??= new bool[batch.Count];''')
edit(owner, '''            if (SkipSceneryPlacement(i) || !NightPlacement(i))
                continue;
            nightCounts''',
     '''            if (gateIndices.Contains(i) || !NightPlacement(i))
                continue;
            nightCounts''')
edit(owner, '''            if (SkipSceneryPlacement(i) || !NightPlacement(i))
                continue;
            MeshData src = assets.Meshes[p.MeshId];
            SceneryBatch batch = nightBatchById[p.MeshId]!;
            int slot = nightFill[p.MeshId]++;''',
     '''            if (gateIndices.Contains(i) || !NightPlacement(i))
                continue;
            MeshData src = assets.Meshes[p.MeshId];
            SceneryBatch batch = nightBatchById[p.MeshId]!;
            int slot = nightFill[p.MeshId]++;
            if (driver && p.SurveyorOnly98)
            {
                batch.HiddenSlots89 ??= new bool[batch.Count];
                batch.HiddenSlots89[slot] = true;
            }''')
