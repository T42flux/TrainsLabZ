"""Bind verified Classic ramped diesel sound to the shared prepared-wave and train-audio owners."""

add("PreparedDieselAudio98.cs")

edit("PreparedPassiveEngine98.cs", '''            field.Name is "class" or "engine-sound" or "enginesound" or "hornsound" or "interior" or "light"''',
     '''            field.Name is "class" or "engine-sound" or "hornsound" or "interior" or "light"''')
edit("PreparedPassiveEngine98.cs", '''            throw new InvalidDataException("Basic diesel requires a separate receiver for " + unsupported.Name + ".");''',
     '''            throw new InvalidDataException("Basic diesel requires a separate receiver for " + unsupported.Name + ".");
        PreparedDieselAudio98.VerifyDeclaration(row, body);''')

edit("PreparedLocalVehicles98.cs", '''    internal PreparedElectricAudio98? ElectricAudio { get; init; }''',
     '''    internal PreparedElectricAudio98? ElectricAudio { get; init; }
    internal PreparedDieselAudio98? DieselAudio { get; init; }''')
edit("PreparedLocalVehicles98.cs", '''        var spec = new VehiclePhysicsSpec { Name = name, Traincar = key, EngineKuid = engineKey,''',
     '''        var dieselAudio = diesel ? PreparedDieselAudio98.Read(directory, row, config, key) : null;
        var spec = new VehiclePhysicsSpec { Name = name, Traincar = key, EngineKuid = engineKey,''')
edit("PreparedLocalVehicles98.cs", '''            VerifiedNoEngineSoundSpec98 = diesel,''',
     '''            VerifiedNoEngineSoundSpec98 = diesel && dieselAudio is null,''')
edit("PreparedLocalVehicles98.cs", '''            ElectricAudio = electric ? PreparedElectricAudio98.Read(directory, row, config) : null,''',
     '''            ElectricAudio = electric ? PreparedElectricAudio98.Read(directory, row, config) : null,
            DieselAudio = dieselAudio,''')

edit("PreparedElectricAudio98.cs", '''            string path = Assets.PreparedLocalVehicleStore98.Text(sample, "file");
            if (path != $"original/{root}/{member}")
                throw new InvalidDataException("Prepared audio has an unexpected original filename.");
            byte[] bytes = Assets.PreparedElectricVehicle98.ReadMember(directory, row, root, member, 16 * 1024 * 1024);
            if (Assets.PreparedLocalVehicleStore98.Hash(bytes) != Assets.PreparedLocalVehicleStore98.Text(sample, "sha256") ||
                !AudioEngine.MatchesPreparedPcm98(bytes, sample.GetProperty("frames").GetInt32(),
                    sample.GetProperty("channels").GetInt32(), sample.GetProperty("sampleRate").GetInt32()))
                throw new InvalidDataException("Prepared audio bytes or PCM extent differ from the source.");
            destination.Add(role, bytes);
        }
    }''',
     '''            destination.Add(role, ReadSample98(directory, row, sample, root, member, 16 * 1024 * 1024));
        }
    }

    internal static byte[] ReadSample98(string directory, JsonElement row, JsonElement sample, string root, string member,
        int maxBytes, bool pcm16 = false)
    {
        string path = Assets.PreparedLocalVehicleStore98.Text(sample, "file");
        if (path != $"original/{root}/{member}")
            throw new InvalidDataException("Prepared audio has an unexpected original filename.");
        byte[] bytes = Assets.PreparedElectricVehicle98.ReadMember(directory, row, root, member, maxBytes);
        int frames = sample.GetProperty("frames").GetInt32();
        int channels = sample.GetProperty("channels").GetInt32();
        int rate = sample.GetProperty("sampleRate").GetInt32();
        if (Assets.PreparedLocalVehicleStore98.Hash(bytes) != Assets.PreparedLocalVehicleStore98.Text(sample, "sha256") ||
            !AudioEngine.MatchesPreparedPcmData98(bytes, frames, channels, rate, pcm16))
            throw new InvalidDataException("Prepared audio bytes or PCM extent differ from the source.");
        return bytes;
    }''')

edit("PreparedElectricAudio98.cs", '''    internal static bool MatchesPreparedPcm98(byte[] bytes, int frames, int channels, int sampleRate)
    {
        var wav = DecodeWav(bytes);
        return wav.HasValue && frames > 0 && wav.Value.channels == channels && wav.Value.rate == sampleRate &&
            wav.Value.data.Length == (long)frames * channels * (wav.Value.bits / 8);
    }''',
     '''    internal static bool MatchesPreparedPcm98(byte[] bytes, int frames, int channels, int sampleRate) =>
        MatchesPreparedPcmData98(bytes, frames, channels, sampleRate, pcm16: false);

    internal static bool MatchesPreparedPcmData98(byte[] bytes, int frames, int channels, int sampleRate, bool pcm16)
    {
        var wav = DecodeWav(bytes);
        return wav.HasValue && frames > 0 && wav.Value.channels == channels && wav.Value.rate == sampleRate &&
            (!pcm16 || wav.Value.bits == 16 && channels is 1 or 2 && sampleRate is > 0 and <= 192000) &&
            wav.Value.data.Length == (long)frames * channels * (wav.Value.bits / 8);
    }

    private void BindPreparedSample98(string voice, byte[] bytes)
    {
        _preparedWaves98.Add(voice, bytes);
        _files.Add(voice, voice + ".wav");
        _gains.Add(voice, 1);
        _logical.Add(voice, voice);
    }

    private void BindPreparedDiesel98(PreparedDieselAudio98 audio)
    {
        if (_traincarEngine.TryGetValue(audio.Key, out string? previous))
        {
            if (previous != audio.EngineTag || audio.Samples.Any(row =>
                !_preparedWaves98.TryGetValue(audio.Voice(row.Key), out var oldBytes) ||
                !row.Value.AsSpan().SequenceEqual(oldBytes)))
                throw new InvalidDataException("Prepared diesel sound conflicts with an existing traincar audio owner.");
            return;
        }
        if (audio.Samples.Keys.Select(audio.Voice).Any(voice => _files.ContainsKey(voice) ||
            _preparedWaves98.ContainsKey(voice) || _gains.ContainsKey(voice) || _logical.ContainsKey(voice)))
            throw new InvalidDataException("Prepared diesel sound conflicts with a registered clip.");
        foreach (var (clip, bytes) in audio.Samples)
            BindPreparedSample98(audio.Voice(clip), bytes);
        _traincarEngine.Add(audio.Key, audio.EngineTag);
        Prewarm(audio.Samples.Keys.Select(audio.Voice));
    }''')
edit("PreparedElectricAudio98.cs", '''            if (vehicle.ElectricAudio is not { } audio || _horns.ContainsKey(audio.HornId)) continue;
            foreach (var (role, bytes) in audio.Samples)
            {
                string voice = audio.Voice(role);
                _preparedWaves98.Add(voice, bytes);
                _files.Add(voice, voice + ".wav");
                _gains.Add(voice, 1);
                _logical.Add(voice, voice);
            }''',
     '''            if (vehicle.DieselAudio is { } diesel) BindPreparedDiesel98(diesel);
            if (vehicle.ElectricAudio is not { } audio || _horns.ContainsKey(audio.HornId)) continue;
            foreach (var (role, bytes) in audio.Samples)
                BindPreparedSample98(audio.Voice(role), bytes);''')

edit("NativeSoundSpecification.cs", '''    private readonly Dictionary<string, string?> _traincars = new(StringComparer.Ordinal);''',
     '''    private readonly Dictionary<string, string?> _traincars = new(StringComparer.Ordinal);
    private readonly Dictionary<string, Profile> _preparedDiesel98 = new(StringComparer.Ordinal);''')
edit("NativeSoundSpecification.cs", '''        foreach (var vehicle in prepared.Where(vehicle => vehicle.GarrattAudio is not null))''',
     '''        foreach (var vehicle in prepared)
            if (vehicle.DieselAudio is { } diesel)
                _preparedDiesel98.Add(diesel.Key, diesel.Profile);
        foreach (var vehicle in prepared.Where(vehicle => vehicle.GarrattAudio is not null))''')
edit("NativeSoundSpecification.cs", '''    public bool TryGetForTraincar(string traincarKuid, out Profile? profile)
    {
        profile = null;''',
     '''    internal bool TryGetPreparedDiesel98(string traincarKuid, out Profile? profile) =>
        _preparedDiesel98.TryGetValue(traincarKuid, out profile);

    public bool TryGetForTraincar(string traincarKuid, out Profile? profile)
    {
        if (TryGetPreparedDiesel98(traincarKuid, out profile)) return true;
        profile = null;''')
edit("NativeNormalSession.cs", '''            // Prepared passive stock has a verified source config without an EngineSoundSpec.
            if (preparedProductOwners98.Contains(car.Spec.Traincar) && car.Spec.PreparedSteam98 is null)''',
     '''            if (soundSpecifications.TryGetPreparedDiesel98(car.Spec.Traincar, out var authoredSound))
                return NativeSoundSpecification.Initialize(authoredSound, 0);
            // Prepared stock without a source-resolved EngineSoundSpec retains the existing passive/electric flags.
            if (preparedProductOwners98.Contains(car.Spec.Traincar) && car.Spec.PreparedSteam98 is null)''')
edit("NativeNormalSession.cs", '''            .Where(vehicle => vehicle.ElectricAudio is not null)''',
     '''            .Where(vehicle => vehicle.ElectricAudio is not null || vehicle.DieselAudio is not null)''')
