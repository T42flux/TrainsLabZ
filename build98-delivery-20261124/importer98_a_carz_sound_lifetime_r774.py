"""Bind moving Carz positional SoundScripts to the session's live occurrence frame."""

add("ClassicCarzSoundLifetime98.cs")

edit("GarrattCabNamedSound98.cs", '''    internal bool RegisterPreparedWorldSample98(string id, byte[] bytes, string sha, bool classicHtml = false)
    {
        if (_preparedWaves98.TryGetValue(id, out var existing))
        {
            if (!existing.AsSpan().SequenceEqual(bytes))
                throw new InvalidDataException("Prepared world sound ID has different source bytes: " + id);
            return true;
        }
        bool validPcm = classicHtml ? DecodeWav(bytes) is not null : IsPreparedWorldPcm98(bytes);
        if (PreparedLocalVehicleStore98.Hash(bytes) != sha || !validPcm || _files.ContainsKey(id))
            throw new InvalidDataException("Prepared world sound identity or PCM differs: " + id);
        _preparedWaves98.Add(id, bytes);
''', '''    internal bool RegisterPreparedWorldSample98(string id, byte[] bytes, string sha, bool classicHtml = false) =>
        RegisterPreparedSample98(id, bytes, sha, classicHtml ? static wav => DecodeWav(wav) is not null : IsPreparedWorldPcm98);

    internal bool RegisterPreparedPositionalSample98(string id, ReadOnlyMemory<byte> source, string sha) =>
        RegisterPreparedSample98(id, source.ToArray(), sha, static bytes => DecodeWav(bytes) is { channels: 1 });

    private bool RegisterPreparedSample98(string id, byte[] bytes, string sha, Func<byte[], bool> validPcm)
    {
        if (_preparedWaves98.TryGetValue(id, out var existing))
        {
            if (!existing.AsSpan().SequenceEqual(bytes))
                throw new InvalidDataException("Prepared world sound ID has different source bytes: " + id);
            return true;
        }
        if (PreparedLocalVehicleStore98.Hash(bytes) != sha || !validPcm(bytes) || _files.ContainsKey(id))
            throw new InvalidDataException("Prepared world sound identity or PCM differs: " + id);
        _preparedWaves98.Add(id, bytes);
''')

edit("AudioEngine.SoundScripts.cs", '''    private void TickDelayedStarts()
''', '''    internal void DelayOriginalPositionalSound98(string tag, float clock)
    {
        // Native 1e46e8 uses a local clock-seeded generator for the source start delay.
        var random = new NativeOriginalRandom(unchecked((uint)(int)(clock * 1000) + 10));
        float unit = (float)((double)random.NextWord() / uint.MaxValue);
        DelayVoice(tag, (int)(unit * 4000f));
    }

    private void TickDelayedStarts()
''')

edit("ScenerySoundSystem.cs", '''            if(group.Positional&&!group.NoStartDelay)
            {
                // Original1e46e8 creates a LOCAL native generator seeded by
                // the host clock+10, then submits an integer0..4000ms start delay.
                var random=new NativeOriginalRandom(unchecked((uint)(int)(System._clock*1000)+10));
                float unit=(float)((double)random.NextWord()/uint.MaxValue);
                System._audio.DelayVoice(tag,(int)(unit*4000f));
            }
''', '''            if(group.Positional&&!group.NoStartDelay)
                System._audio.DelayOriginalPositionalSound98(tag,System._clock);
''')

edit("TrainzLabWindow.SceneryAudio.cs", '''    private TrainSim? _garrattNamedSoundWorld98;
''', '''    private TrainSim? _garrattNamedSoundWorld98;
    private ClassicRoadTrafficDriver98? _carzSoundFrame98;
    private ClassicCarzSoundLifetime98? _carzSoundLifetime98;
''')

edit("TrainzLabWindow.SceneryAudio.cs", '''        _worldRawSounds?.Tick();
        _vehicleSoundScripts?.Tick();
''', '''        _worldRawSounds?.Tick();
        _vehicleSoundScripts?.Tick();
        TickClassicCarzSound98();
''')

edit("TrainzLabWindow.SceneryAudio.cs", '''    private void StopScenerySounds()
    {
        _weatherSound113?.Dispose();_weatherSound113=null;
''', '''    private void TickClassicCarzSound98()
    {
        var session = _nativeSession;
        var frame = session?.RoadTrafficFrame98;
        if (!ReferenceEquals(frame, _carzSoundFrame98)) StopClassicCarzSound98();
        if (frame is null || session is not { Suspended: false } ||
            _audio is not { Enabled: true } audio || _camera is null) return;
        _carzSoundFrame98 = frame;
        _carzSoundLifetime98 ??= new(audio, session.SoundScriptInteger, session.SoundScriptRange);
        _carzSoundLifetime98.Tick(frame.Draws(), _camera.Position, (float)_clock);
    }

    private void StopClassicCarzSound98()
    {
        _carzSoundLifetime98?.Dispose();
        _carzSoundLifetime98 = null;
        _carzSoundFrame98 = null;
    }

    private void StopScenerySounds()
    {
        StopClassicCarzSound98();
        _weatherSound113?.Dispose();_weatherSound113=null;
''')
