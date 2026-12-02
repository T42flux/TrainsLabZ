"""Carry the Classic MapObject light switch separately from visibility and signals."""

source = "ClassicSourceTrackside98.cs"
edit(source, '''        internal sealed record Owner(float Offset, float? Speed, float? BufferSpeed, bool SurveyorOnly, Signal? Signal, NameStyle? Name);''',
     '''        internal sealed record Owner(float Offset, float? Speed, float? BufferSpeed, bool SurveyorOnly, Signal? Signal, NameStyle? Name)
        {
            internal bool Unlit98 { get; init; }
        }''')
edit(source, '''            bool buffer = isSignal && config.ContainsKey("buffer-speed");''',
     '''            bool buffer = isSignal && config.ContainsKey("buffer-speed");
            bool unlit = false;
            if (config.TryGetValue("light", out var light))
            {
                // ANG1 MapObjectSpec reads the light tag at native 0x4d9d1c.
                float value = Number(light, "light");
                if (value is not (0 or 1))
                    throw new InvalidDataException("Classic Track Object light must be 0 or 1.");
                unlit = value == 0;
            }''')
edit(source, '''                if (field == "light" && Number(value, field) == 1 ||
                    isSignal && field == "function" && value is string function &&''',
     '''                if (field == "light" || isSignal && field == "function" && value is string function &&''')
edit(source, '''            return new(offset, speed, bufferSpeed, surveyorOnly, isSignal ? ReadSignal(config, binary, buffer) : null, label);''',
     '''            return new(offset, speed, bufferSpeed, surveyorOnly, isSignal ? ReadSignal(config, binary, buffer) : null, label)
            {
                Unlit98 = unlit
            };''')
edit(source, '''            if (owner.SurveyorOnly) result.Add("surveyorOnly", true);''',
     '''            if (owner.SurveyorOnly) result.Add("surveyorOnly", true);
            if (owner.Unlit98) result.Add("unlit", true);''')

# An object light switch does not also change the texture's alpha policy.
edit("SceneData.cs", '''    internal bool UnlitAlphaSurface98 { get; init; }''',
     '''    internal bool UnlitAlphaSurface98 { get; init; }
    internal bool UnlitTrackside98 { get; init; }''')
edit("Scene.cs", '''                Unlit98 = m.UnlitAlphaSurface98,''',
     '''                Unlit98 = m.UnlitAlphaSurface98 || m.UnlitTrackside98,''')
edit("LocalKuidAddons98.cs", '''        LocalTrackSignal98? localSignal = null;
        if (kind == "trackside" && row.GetProperty("trackside") is var trackside &&
            trackside.TryGetProperty("signal", out var definition))
        {
            localSignal = ReadLocalTrackSignal98(definition, root, trackside.TryGetProperty("bufferSpeedMps", out _));
            missing.AddRange(localSignal.Lamps.Where(lamp => !textures.ContainsKey(lamp.Texture))
                .Select(lamp => new MaterialData { Id = lamp.Index, Name = name, Texture = lamp.Texture }));
        }
#endif''',
     '''        LocalTrackSignal98? localSignal = null;
#endif
        bool unlitTrackside = false;
        if (kind == "trackside")
        {
            var trackside = row.GetProperty("trackside");
            if (trackside.TryGetProperty("unlit", out var light))
            {
                if (light.ValueKind is not (JsonValueKind.True or JsonValueKind.False))
                    throw new InvalidDataException("A local Track Object needs a Boolean unlit value.");
                unlitTrackside = light.GetBoolean();
            }
#if TRAINZLAB_SURVEYOR_90S1
            if (trackside.TryGetProperty("signal", out var definition))
            {
                localSignal = ReadLocalTrackSignal98(definition, root, trackside.TryGetProperty("bufferSpeedMps", out _));
                missing.AddRange(localSignal.Lamps.Where(lamp => !textures.ContainsKey(lamp.Texture))
                    .Select(lamp => new MaterialData { Id = lamp.Index, Name = name, Texture = lamp.Texture }));
            }
#endif
        }''')
edit("LocalKuidAddons98.cs", '''                UnlitAlphaSurface98 = material.UnlitAlphaSurface98,''',
     '''                UnlitAlphaSurface98 = material.UnlitAlphaSurface98,
                UnlitTrackside98 = unlitTrackside,''')
