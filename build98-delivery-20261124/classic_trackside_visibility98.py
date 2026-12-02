"""Carry the native surveyor-only flag for scriptless Classic Track Objects."""

owner = "ClassicSourceTrackside98.cs"
edit(owner, '''        internal sealed record Owner(float Offset, float? Speed, float? BufferSpeed, Signal? Signal);''',
     '''        internal sealed record Owner(float Offset, float? Speed, float? BufferSpeed, bool SurveyorOnly, Signal? Signal);''')
edit(owner, '''                    hasSpeed && field == "speedlimit" || buffer && field == "buffer-speed" ||''',
     '''                    hasSpeed && field == "speedlimit" || buffer && field == "buffer-speed" ||
                    !isSignal && field == "surveyor-only" ||''')
edit(owner, '''                // Keep it in the original config. Explicit crossing triggers and visibility flags still need their owners.''',
     '''                // Keep it in the original config. Explicit crossing triggers have a separate runtime owner.''')
edit(owner, '''            return new(offset, speed, bufferSpeed, isSignal ? ReadSignal(config, binary, buffer) : null);''',
     '''            bool surveyorOnly = false;
            if (config.TryGetValue("surveyor-only", out var visibility))
            {
                // ANG1 0x4da7d8 reads an independent Boolean with false as its default.
                float value = Number(visibility, "surveyor-only");
                if (value is not (0 or 1))
                    throw new InvalidDataException("Classic Track Object surveyor-only must be 0 or 1.");
                surveyorOnly = value == 1;
            }
            return new(offset, speed, bufferSpeed, surveyorOnly, isSignal ? ReadSignal(config, binary, buffer) : null);''')
edit(owner, '''            if (owner.BufferSpeed is { } buffer) result.Add("bufferSpeedMps", buffer);''',
     '''            if (owner.BufferSpeed is { } buffer) result.Add("bufferSpeedMps", buffer);
            if (owner.SurveyorOnly) result.Add("surveyorOnly", true);''')

edit("LocalTrackside98.cs", '''        float? bufferSpeed = null;''', '''        bool surveyorOnly = false;
        if (row.TryGetProperty("surveyorOnly", out var declaredVisibility))
        {
            if (declaredVisibility.ValueKind is not (JsonValueKind.True or JsonValueKind.False) || signal is not null)
                throw new InvalidDataException("A local Track Object needs a Boolean visibility flag and no Signal.");
            surveyorOnly = declaredVisibility.GetBoolean();
        }
        float? bufferSpeed = null;''')
edit("LocalTrackside98.cs", '''            MeshFiles98 = files, Speedboard98 = speedboard, LocalSignal98 = signal, BufferSpeed98 = bufferSpeed''',
     '''            MeshFiles98 = files, Speedboard98 = speedboard, LocalSignal98 = signal,
            BufferSpeed98 = bufferSpeed, SurveyorOnly98 = surveyorOnly''')
edit("InstalledSignals98.cs", '''        internal float? BufferSpeed98 { get; init; }''',
     '''        internal float? BufferSpeed98 { get; init; }
        internal bool SurveyorOnly98 { get; init; }''')

edit("NativeObsSceneProjection93.InstalledSignals98.cs", '''                Name = installed.Template.Name, SourceAttached = true''',
     '''                Name = installed.Template.Name, SourceAttached = true,
                SurveyorOnly98 = installed.SurveyorOnly98''')
edit("SceneData.cs", '''    internal Quaternion? NativeSceneryOrientation98 { get; init; }''',
     '''    internal bool SurveyorOnly98 { get; init; }
    internal Quaternion? NativeSceneryOrientation98 { get; init; }''')

edit("Scene.cs", '''        var counts = new int[assets.Meshes.Count];
        var assembly = LoadSceneryAssembly(assets, assemblySource);
        for (int i = 0; i < assets.Placements.Count; i++)
        {
            if (gateIndices.Contains(i) || NightPlacement(i))''',
     '''        // ANG1 0x4dd9e4 checks visibility before attaching the actor's drawable.
        // Keep the source placement available to native track and checkpoint readers.
        bool surveyor = EditorLoad94;
        bool SkipSceneryPlacement(int index) => gateIndices.Contains(index) ||
            !surveyor && assets.Placements[index].SurveyorOnly98;
        var counts = new int[assets.Meshes.Count];
        var assembly = LoadSceneryAssembly(assets, assemblySource);
        for (int i = 0; i < assets.Placements.Count; i++)
        {
            if (SkipSceneryPlacement(i) || NightPlacement(i))''')
edit("Scene.cs", '''            if (gateIndices.Contains(i) || NightPlacement(i))
                continue;
            SceneryPlacementData p = assets.Placements[i];''',
     '''            if (SkipSceneryPlacement(i) || NightPlacement(i))
                continue;
            SceneryPlacementData p = assets.Placements[i];''')
edit("Scene.cs", '''            if (gateIndices.Contains(i) || !NightPlacement(i))
                continue;
            nightCounts''',
     '''            if (SkipSceneryPlacement(i) || !NightPlacement(i))
                continue;
            nightCounts''')
edit("Scene.cs", '''            SceneryPlacementData p = assets.Placements[i];
            if (gateIndices.Contains(i) || !NightPlacement(i))
                continue;''',
     '''            SceneryPlacementData p = assets.Placements[i];
            if (SkipSceneryPlacement(i) || !NightPlacement(i))
                continue;''')
