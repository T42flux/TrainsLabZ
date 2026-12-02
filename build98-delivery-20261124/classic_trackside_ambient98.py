"""Apply the original light=0 ambient-only semantics to Classic Track Objects."""

source = "ClassicSourceTrackside98.cs"
edit(source, '''            internal bool Unlit98 { get; init; }''',
     '''            internal bool AmbientOnly98 { get; init; }''')
edit(source, '''            bool unlit = false;''', '''            bool ambientOnly = false;''')
edit(source, '''                unlit = value == 0;''', '''                ambientOnly = value == 0;''')
edit(source, '''                Unlit98 = unlit''', '''                AmbientOnly98 = ambientOnly''')
edit(source, '''            if (owner.Unlit98) result.Add("unlit", true);''',
     '''            if (owner.AmbientOnly98) result.Add("ambientOnly", true);''')
edit("SceneData.cs", '''    internal bool UnlitTrackside98 { get; init; }''',
     '''    internal bool AmbientOnly98 { get; init; }''')
edit("Scene.cs", '''    internal bool Unlit98 { get; init; }''',
     '''    internal bool Unlit98 { get; init; }
    internal bool AmbientOnly98 { get; init; }''')
edit("Scene.cs", '''                Unlit98 = m.UnlitAlphaSurface98 || m.UnlitTrackside98,''',
     '''                Unlit98 = m.UnlitAlphaSurface98,
                AmbientOnly98 = m.AmbientOnly98,''')
edit("Renderer.cs", '''    // Signal lens paint stays paint: only the selected source ATCH corona''',
     '''    else if (uShaded == 2 && uDebugFlat == 0)
    {
        // Classic light=0 uses ambient lighting with uniform colouring.
        if (uClassicMaterialAmbient98.a != 0.0)
            c = materialTexture * uAmbientSky * uClassicMaterialAmbient98.rgb;
        else
            c = base * uAmbientSky * uMaterialAmbientRatio;
        c += materialTexture * uMaterialEmissive;
    }
    // Signal lens paint stays paint: only the selected source ATCH corona''')
edit("Renderer.cs", '''        MaterialInt89(ref submission,2,"uShaded", material.AdditiveGlow || material.Unlit98 ? 0 : 1);''',
     '''        int shading = material.AdditiveGlow || material.Unlit98 ? 0 : material.AmbientOnly98 ? 2 : 1;
        MaterialInt89(ref submission,2,"uShaded", shading);''')
edit("LocalKuidAddons98.cs", '''        bool unlitTrackside = false;''',
     '''        bool ambientTrackside = false;''')
edit("LocalKuidAddons98.cs", '''            if (trackside.TryGetProperty("unlit", out var light))
            {
                if (light.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
                    throw new InvalidDataException("A local Track Object needs a Boolean unlit value.");
                unlitTrackside = light.GetBoolean();
            }''',
     '''            if (trackside.TryGetProperty("ambientOnly", out var light) || trackside.TryGetProperty("unlit", out light))
            {
                if (light.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
                    throw new InvalidDataException("A local Track Object needs a Boolean ambient-only lighting value.");
                ambientTrackside = light.GetBoolean();
            }''')
edit("LocalKuidAddons98.cs", '''                UnlitTrackside98 = unlitTrackside,''',
     '''                AmbientOnly98 = ambientTrackside,''')
