"""Use verified prepared source banks with the numbered steam voice owner."""

add("PreparedSteamRpmAudio98.cs")
add("NativeNumberedSteamSound98.cs")

edit("TrainPhysicsCatalog.cs", "    internal PreparedGarrattSteam98? PreparedSteam98 { get; init; }",
     """    internal PreparedGarrattSteam98? PreparedSteam98 { get; init; }
    internal PreparedSteamRpmAudio98? NumberedSteamAudio98 { get; init; }""")

edit("PreparedLocalVehicles98.cs", '''        var hornAudio = diesel ? PreparedHornAudio98.Read(directory, row, config, key) : null;
        var spec = new VehiclePhysicsSpec { Name = name, Traincar = key, EngineKuid = engineKey,''',
     '''        var hornAudio = diesel ? PreparedHornAudio98.Read(directory, row, config, key) : null;
        var numberedSteam = PreparedSteamRpmAudio98.Read(directory, row, config, engine?.Kind == "steam-engine");
        var spec = new VehiclePhysicsSpec { Name = name, Traincar = key, EngineKuid = engineKey,
            NumberedSteamAudio98 = numberedSteam,''')

edit("PreparedElectricAudio98.cs", '''            if (vehicle.HornAudio is { } horn) BindPreparedHorn98(horn);
            if (vehicle.ElectricAudio is not { } audio''',
     '''            if (vehicle.HornAudio is { } horn) BindPreparedHorn98(horn);
            if (vehicle.Template.Spec.NumberedSteamAudio98 is { } steam) BindPreparedSteamRpm98(steam);
            if (vehicle.ElectricAudio is not { } audio''')

edit("PreparedElectricAudio98.cs", "    internal void BindPreparedVehicleAudio98(IEnumerable<Assets.PreparedLocalVehicle98> vehicles)",
     '''    internal void BindPreparedSteamRpm98(PreparedSteamRpmAudio98 audio)
    {
        // Preflight the complete bank before registering any clips. Different traincars can share a provider.
        foreach (var (name, bytes) in audio.Samples)
        {
            string voice = audio.Voice(name);
            if (_preparedWaves98.TryGetValue(voice, out var existing))
            {
                if (!bytes.AsSpan().SequenceEqual(existing))
                    throw new InvalidDataException("Conflicting numbered steam sample from " + audio.Provider + ": " + name);
            }
            else if (_files.ContainsKey(voice) || _gains.ContainsKey(voice) || _logical.ContainsKey(voice))
                throw new InvalidDataException("Numbered steam sample conflicts with a registered clip: " + voice);
        }
        foreach (var (name, bytes) in audio.Samples)
        {
            string voice = audio.Voice(name);
            if (!_preparedWaves98.ContainsKey(voice)) BindPreparedSample98(voice, bytes);
        }
        Prewarm(audio.Samples.Keys.Select(audio.Voice));
    }

    internal void BindPreparedVehicleAudio98(IEnumerable<Assets.PreparedLocalVehicle98> vehicles)''')

edit("NativeSteamRuntimeCatalog.cs", "            vehicle.HighlandC41Audio98 is not null))",
     "            vehicle.HighlandC41Audio98 is not null || vehicle.Template.Spec.NumberedSteamAudio98 is not null))")

edit("NativeNormalSession.cs", '''        NativeSoundSpecification.MemberFlags SoundFlags(TrainVehicle car)
        {
            if (soundSpecifications.TryGetPreparedDiesel98''',
     '''        NativeSoundSpecification.MemberFlags SoundFlags(TrainVehicle car)
        {
            if (car.Spec.NumberedSteamAudio98 is { } steam)
                return NativeSoundSpecification.Initialize(steam.Profile, 0);
            if (soundSpecifications.TryGetPreparedDiesel98''')

edit("NativeAudioSeam.cs", "    public Action<TrainVehicle,string,string,float,bool,uint>? StartSteamVoice { get; init; }",
     '''    public Action<TrainVehicle,string,string,float,bool,uint>? StartSteamVoice { get; init; }
    internal Action<TrainVehicle, string, string, float, float, bool, uint, float>? StartNumberedSteamVoice98 { get; init; }''')

edit("NativeProductionAudio.cs", '''            StartSteamVoice = StartSteamVoice,
            SetSteamRate = SetSteamRate,''',
     '''            StartSteamVoice = StartSteamVoice,
            StartNumberedSteamVoice98 = StartSteamVoiceCore,
            SetSteamRate = SetSteamRate,''')

edit("NativeProductionAudio.cs", '''                _poweredCars.Add(car);
                if (!car.Spec.VerifiedNoEngineSoundSpec98 && !_host.Engine.HasPreparedEngineTransitions98(car.Spec.Traincar))
                    ReportEngineLoopMissing(car);''',
     '''                _poweredCars.Add(car);
                if (car.Spec.NumberedSteamAudio98 is { } steam)
                    Report("steam-numbered-owner", car.SourceKey, steam.Provider + " loops=" + steam.Loops.Length);
                else if (!car.Spec.VerifiedNoEngineSoundSpec98 && !_host.Engine.HasPreparedEngineTransitions98(car.Spec.Traincar))
                    ReportEngineLoopMissing(car);''')

edit("NativeProductionAudio.cs", '''    private void StartSteamVoice(TrainVehicle car,string kind,string clip,
        float referenceDistance,bool loop,uint rate)
    {
        string tag = "native:"+car.SourceKey+":"+kind+":"+(++_steamVoiceSerial83);
        _steamTags[(car,kind)]=tag;
        _steamVoices83[tag]=car;
        bool played = _host.Engine.PlayDrivingLoop(clip,tag,PositionOf(car),1f,1f,
            referenceDistance,AudioEngine.HornMaximumDistance,1f,AudioEngine.VoiceClass.Engine,true,loop);''',
     '''    private void StartSteamVoice(TrainVehicle car,string kind,string clip,
        float referenceDistance,bool loop,uint rate) =>
        StartSteamVoiceCore(car, kind, clip, referenceDistance, AudioEngine.HornMaximumDistance, loop, rate, 1f);

    private void StartSteamVoiceCore(TrainVehicle car, string kind, string clip,
        float referenceDistance, float maximumDistance, bool loop, uint rate, float gain)
    {
        string tag = "native:"+car.SourceKey+":"+kind+":"+(++_steamVoiceSerial83);
        _steamTags[(car,kind)]=tag;
        _steamVoices83[tag]=car;
        bool played = _host.Engine.PlayDrivingLoop(clip,tag,PositionOf(car),gain,1f,
            referenceDistance,maximumDistance,1f,AudioEngine.VoiceClass.Engine,true,loop);''')

edit("NativeMemberSteamSound.cs", "    public readonly record struct Engine(int F1f8,int F1fc,int F200);",
     '''    public readonly record struct Engine(int F1f8,int F1fc,int F200);

    private NativeNumberedSteamSound98? _numbered;

    internal bool TriggerNumbered98(byte soundActive, double fuel, float speed,
        Engine? engine, IReadOnlyList<NativeMemberBogeyList.Item> bogeys, NativeAudioSeam? seam,
        TrainVehicle car, NativeSteamControlOwner? controls)
    {
        if (car.Spec.NumberedSteamAudio98 is not { } bank) return false;
        if (soundActive == 0 || !(fuel > 0d)) return true;
        var bogie = bogeys.FirstOrDefault(item => item.SteamChuff != 0) ??
            bogeys.FirstOrDefault(item => item.Animation is not null);
        if (bogie is null) return true;
        if (engine is not { } spec || controls is null || seam is null)
            throw new InvalidDataException("Numbered steam sound is missing its native steam control owner.");
        int strokes = checked(spec.F1f8 * spec.F1fc - spec.F200);
        float rpm = NativeNumberedSteamSound98.WheelRpm(speed, bogie.AnimationDistance, controls.Wheels.State[2]);
        float strength = NativeNumberedSteamSound98.ExhaustStrength(controls.Mechanical.Cutoff,
            controls.Thermal.ChestPressure(), controls.Specification[0x288]);
        (_numbered ??= new(bank)).Update(rpm, bogie.AnimationPhase, strokes, strength, seam, car);
        return true;
    }''')

edit("NativeMemberSteamSound.cs", '''    public void ReleaseLoop(NativeAudioSeam? seam,TrainVehicle car)
    {
        ArgumentNullException.ThrowIfNull(car);
        if(SteamKey is null)return;''',
     '''    public void ReleaseLoop(NativeAudioSeam? seam,TrainVehicle car)
    {
        ArgumentNullException.ThrowIfNull(car);
        if (_numbered is not null && seam is not null) _numbered.ReleaseLoop(seam, car, 1000f);
        if(SteamKey is null)return;''')

edit("NativeProductionComposition.cs", '''            bool steamTriggered=_steam[member].Trigger(active,engineControls.Fuel,speed,dt,
                (int)graphState.Mode,steamDemandOwner is not null,steamDemandOwner?.Thermal.Regulator[4]??0d,
                steamEngine,_bogeyLists[member].Items,_audioSeam,member);''',
     '''            bool steamTriggered = _steam[member].TriggerNumbered98(active, engineControls.Fuel, speed,
                steamEngine, _bogeyLists[member].Items, _audioSeam, member, steamDemandOwner) ||
                _steam[member].Trigger(active, engineControls.Fuel, speed, dt,
                    (int)graphState.Mode, steamDemandOwner is not null, steamDemandOwner?.Thermal.Regulator[4] ?? 0d,
                    steamEngine, _bogeyLists[member].Items, _audioSeam, member);''')
