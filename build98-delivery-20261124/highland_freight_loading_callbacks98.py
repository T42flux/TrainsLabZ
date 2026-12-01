"""Adopt the pinned Steaming Chips wagon callback variants and raw loading recordings."""

add("HighlandFreightCallbacks98.cs")

edit("NativeIndustryLoading83.cs",
    '''    private readonly Dictionary<string,string> profiles;
    private readonly string callbacksSha;''',
    '''    private readonly Dictionary<string,string> profiles;
    private readonly string? mapDirectory98;
    private HighlandFreightCallbacks98? highlandCallbacks98;
    private readonly string callbacksSha;''')
edit("NativeIndustryLoading83.cs",
    '''        Func<TrainVehicle,string,bool> accepts,Action<Effect> effect,Action<uint,uint,string,string> post)
    {
        this.source=source;this.vehicle=vehicle;this.accepts=accepts;this.effect=effect;this.post=post;''',
    '''        Func<TrainVehicle,string,bool> accepts,Action<Effect> effect,Action<uint,uint,string,string> post,
        string? mapDirectory98 = null)
    {
        this.source=source;this.vehicle=vehicle;this.accepts=accepts;this.effect=effect;this.post=post;
        this.mapDirectory98 = mapDirectory98;''')
edit("NativeIndustryLoading83.cs",
    '''    internal bool StartReport922(int industryOffset,uint carId,IndustryTransfer922 request,float clock,int frame)''',
    '''    private HighlandFreightCallbacks98.Callback? HighlandCallback(TrainVehicle car)
    {
        if (!HighlandFreightCallbacks98.Owns(car)) return null;
        var source = highlandCallbacks98 ??= HighlandFreightCallbacks98.Read(
            mapDirectory98 ?? throw new InvalidDataException("Steaming Chips freight callback has no original route directory."));
        return source.Callbacks[car.Spec.Traincar];
    }

    internal bool StartReport922(int industryOffset,uint carId,IndustryTransfer922 request,float clock,int frame)''')
edit("NativeIndustryLoading83.cs",
    '''        if(!profiles.TryGetValue(car.Spec.Traincar,out string? profile))throw new InvalidDataException("Vehicle has no original loading callback source: "+car.Spec.Traincar);''',
    '''        var highland = HighlandCallback(car);
        string profile = highland?.Class ?? profiles.GetValueOrDefault(car.Spec.Traincar) ??
            throw new InvalidDataException("Vehicle has no original loading callback source: " + car.Spec.Traincar);''')
edit("NativeIndustryLoading83.cs",
    '''        if(!request.Loading&&profile is "Hopper" or "Gondola")effect(new(carId,"sound","coal_dump1.wav"));''',
    '''        if (request.Loading && highland is not null) effect(new(carId, "sound", "coal_load1.wav"));
        if(!request.Loading&&profile is "Hopper" or "Gondola")effect(new(carId,"sound","coal_dump1.wav"));''')
edit("NativeIndustryLoading83.cs",
    '''                car is null||car.NativeIdentity!=r.Vehicle||!profiles.TryGetValue(car.Spec.Traincar,out var profile)||profile!=r.Profile||''',
    '''                car is null||car.NativeIdentity!=r.Vehicle||
                (HighlandCallback(car)?.Class ?? profiles.GetValueOrDefault(car.Spec.Traincar)) != r.Profile||''')

edit("GslHost.InProcessIndustryLoading83.cs",
    '''            (src,dst,major,minor)=>PostDirectIndustry83(src,dst,major,minor));''',
    '''            (src,dst,major,minor)=>PostDirectIndustry83(src,dst,major,minor), compiledSignalMapDir83);''')

edit("WorldRawSoundSystem.cs",
    '''    private sealed record Sample(string Id,string RelativePath,string Sha256,string PlaybackSha256,byte[]? Prepared=null);''',
    '''    private sealed record Sample(string Id,string RelativePath,string Sha256,string PlaybackSha256,
        byte[]? Prepared=null,string? RequiredAttachment=null);''')
edit("WorldRawSoundSystem.cs",
    '''            _samples.Add(key, new(id, key.Item2, sample.Sha256, sample.Sha256, sample.Bytes));''',
    '''            _samples.Add(key, new(id, key.Item2, sample.Sha256, sample.Sha256, sample.Bytes, "a.limback"));''')
edit("WorldRawSoundSystem.cs",
    '''    internal void RequireGarrattCab98(CabControlRuntime owner)''',
    '''    internal void IncludeHighlandFreight98(HighlandFreightCallbacks98 source)
    {
        foreach (var (kuid, callback) in source.Callbacks)
            foreach (var sample in callback.Samples)
            {
                var key = (kuid, Filename(sample.Filename));
                _samples.Add(key, new("world-raw:" + kuid + ":" + key.Item2, key.Item2,
                    sample.Sha256, sample.Sha256, sample.Bytes));
            }
    }

    internal void RequireGarrattCab98(CabControlRuntime owner)''')
edit("WorldRawSoundSystem.cs",
    '''        if (sample.Prepared is not null && binding?.ResolvedAttachment != "a.limback")
            throw new InvalidDataException("Garratt cab sound has no exact source a.limback attachment.");''',
    '''        if (sample.RequiredAttachment is { } required && binding?.ResolvedAttachment != required)
            throw new InvalidDataException("The prepared sound has no exact source attachment: " + required);''')

edit("TrainzLabWindow.SceneryAudio.cs",
    '''        _worldRawSounds=new(_scene.Assets.AssetsDir,_audio,ResolveRawSoundNode,PlayWaveRule98.CataloguePath(_options.AssetsDir));
        foreach (var vehicle in _scene.Assets.PreparedVehicles98)''',
    '''        _worldRawSounds=new(_scene.Assets.AssetsDir,_audio,ResolveRawSoundNode,PlayWaveRule98.CataloguePath(_options.AssetsDir));
        if (_scene.Assets.HighlandProfile498 is not null)
            _worldRawSounds.IncludeHighlandFreight98(HighlandFreightCallbacks98.Read(
                Path.Combine(_scene.Assets.AssetsDir, "maps", _scene.Assets.MapId)));
        foreach (var vehicle in _scene.Assets.PreparedVehicles98)''')
