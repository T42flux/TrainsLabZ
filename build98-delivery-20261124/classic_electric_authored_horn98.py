"""Bind the shared authored HornSoundSpec owner for prepared electric traincars."""

edit("PreparedElectricAudio98.cs", '''internal sealed record PreparedElectricAudio98(string Key, string HornKuid,
''', '''internal sealed record PreparedElectricAudio98(string Key, string? HornKuid,
''')

edit("PreparedElectricAudio98.cs", '''        var horn = description.GetProperty("horn");
        var engine = description.GetProperty("engine");
        var hornKuid = Check(horn, "hornsound");
        _ = Check(engine, "enginesound");
        var samples = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        foreach (string role in new[] { "horn", "idle" })
            Add(samples, horn.GetProperty("samples").GetProperty(role), "hornsound", role + ".wav", role);
''', '''        bool legacyHorn = description.TryGetProperty("horn", out var horn);
        if (legacyHorn == row.TryGetProperty("hornSound", out _))
            throw new InvalidDataException("Prepared electric requires one original horn source recipe.");
        var engine = description.GetProperty("engine");
        string? hornKuid = legacyHorn ? Check(horn, "hornsound").ToString() : null;
        _ = Check(engine, "enginesound");
        var samples = new Dictionary<string, byte[]>(StringComparer.Ordinal);
        if (legacyHorn)
            foreach (string role in new[] { "horn", "idle" })
                Add(samples, horn.GetProperty("samples").GetProperty(role), "hornsound", role + ".wav", role);
''')

edit("PreparedElectricAudio98.cs", '''        return new(FormattableString.Invariant($"{traincar.User}:{traincar.Content}"), hornKuid.ToString(), samples);
''', '''        return new(FormattableString.Invariant($"{traincar.User}:{traincar.Content}"), hornKuid, samples);
''')

edit("PreparedElectricAudio98.cs", '''            if (vehicle.ElectricAudio is not { } audio || _horns.ContainsKey(audio.HornId)) continue;
            foreach (var (role, bytes) in audio.Samples)
                BindPreparedSample98(audio.Voice(role), bytes);
            string start = audio.Voice("horn");
            string idle = audio.Voice("idle");
            _horns.Add(audio.HornId, new(audio.HornId, start, idle, null, 1, "start-loop", false,
                null, audio.HornKuid, "horn.wav", NativePlayback: "two-part"));
            _hornClipToMain.Add(start, audio.HornId);
            _traincarHorn.Add(audio.Key, audio.HornId);
            _traincarEngine.Add(audio.Key, audio.EngineTag);
''', '''            if (vehicle.ElectricAudio is not { } audio || _traincarEngine.GetValueOrDefault(audio.Key) == audio.EngineTag)
                continue;
            foreach (var (role, bytes) in audio.Samples)
                BindPreparedSample98(audio.Voice(role), bytes);
            if (audio.HornKuid is { } originalHorn)
            {
                string start = audio.Voice("horn");
                string idle = audio.Voice("idle");
                _horns.Add(audio.HornId, new(audio.HornId, start, idle, null, 1, "start-loop", false,
                    null, originalHorn, "horn.wav", NativePlayback: "two-part"));
                _hornClipToMain.Add(start, audio.HornId);
                _traincarHorn.Add(audio.Key, audio.HornId);
            }
            _traincarEngine.Add(audio.Key, audio.EngineTag);
''')

edit("PreparedLocalVehicles98.cs", '''        var hornAudio = diesel ? PreparedHornAudio98.Read(directory, row, config, key) : null;
''', '''        var hornAudio = diesel || electric && row.TryGetProperty("hornSound", out _)
            ? PreparedHornAudio98.Read(directory, row, config, key) : null;
''')

edit("NativeRailyardVehicleControls78.cs", '''                { Horn = audio.HornId, HasPantograph = vehicle.MeshSlots.Length != 0 });
''', '''                { Horn = vehicle.HornAudio?.HornId ?? audio.HornId, HasPantograph = vehicle.MeshSlots.Length != 0 });
''')
