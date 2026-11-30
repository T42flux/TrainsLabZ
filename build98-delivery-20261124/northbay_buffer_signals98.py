"""Use the private Northbay original buffers in the normal typed signal path."""

add("NorthbayBufferSignals98.cs")

edit("NativeRouteContent111.cs",
    '    public static string SignalFile(string map)=>map==NewRoute97f1?',
    '    public static string SignalFile(string map)=>map==NorthbayFreeDrive98.MapId?NorthbayBufferSignals98.FileName:map==NewRoute97f1?')
edit("NativeRouteContent111.cs",
    '    public static string SignalHash(string map)=>map==NewRoute97f1?',
    '    public static string SignalHash(string map)=>map==NorthbayFreeDrive98.MapId?NorthbayBufferSignals98.ManifestSha256:map==NewRoute97f1?')
edit("NativeRouteContent111.cs",
    '''    public static (string File,string Sha256) SignalSource(string map,string mapDirectory)
    {''',
    '''    public static (string File,string Sha256) SignalSource(string map,string mapDirectory)
    {
        if (map == NorthbayFreeDrive98.MapId) return NorthbayBufferSignals98.Source(mapDirectory);''')

edit("NativeAuthoredClassification.cs",
    '    private readonly Func<string, IReadOnlyList<string>> assetMeshes;',
    '''    private readonly Func<string, IReadOnlyList<string>> assetMeshes;
    private readonly IReadOnlyDictionary<string, float>? bufferSpeeds;''')
edit("NativeAuthoredClassification.cs",
    '''    public NativeAuthoredClassification(Func<string, IReadOnlyList<string>> assetMeshes)
    {
        this.assetMeshes = assetMeshes ?? throw new ArgumentNullException(nameof(assetMeshes));
    }''',
    '''    public NativeAuthoredClassification(Func<string, IReadOnlyList<string>> assetMeshes)
        : this(assetMeshes, null) { }

    internal NativeAuthoredClassification(Func<string, IReadOnlyList<string>> assetMeshes,
        IReadOnlyDictionary<string, float>? bufferSpeeds)
    {
        this.assetMeshes = assetMeshes ?? throw new ArgumentNullException(nameof(assetMeshes));
        this.bufferSpeeds = bufferSpeeds;
    }''')
edit("NativeAuthoredClassification.cs",
    '''        ArgumentNullException.ThrowIfNull(assetKuid);
        var meshes=assetMeshes(assetKuid);''',
    '''        ArgumentNullException.ThrowIfNull(assetKuid);
        // ANG1 0x4bcb64 tests tag presence before setting 0x8000.
        if (bufferSpeeds?.ContainsKey(assetKuid) == true) return true;
        var meshes=assetMeshes(assetKuid);''')
edit("NativeAuthoredClassification.cs",
    '''    /// <summary>The classification word for a MOSignal object of the given asset.</summary>''',
    '''    internal float? BufferSpeed98(string assetKuid)
        => bufferSpeeds?.TryGetValue(assetKuid, out float speed) == true ? speed : null;

    /// <summary>The classification word for a MOSignal object of the given asset.</summary>''')

edit("NativeNormalSession.cs",
    '''        var original = AuthoredAssetMeshes.Load(mapDir);
#if TRAINZLAB_SURVEYOR_90S1''',
    '''        var original = AuthoredAssetMeshes.Load(mapDir);
        if (assets.MapId == NorthbayFreeDrive98.MapId)
            return new(original, NorthbayBufferSignals98.LoadBufferSpeeds(mapDir));
#if TRAINZLAB_SURVEYOR_90S1''')

edit("NativeManagerSourceServices.cs",
    '''        public required Func<string,float> Speed { get; init; }''',
    '''        public required Func<string,float> Speed { get; init; }
        internal Func<string,float?>? BufferSpeed98 { get; set; }''')
edit("NativeManagerSourceServices.cs",
    '''            NativeMovementLimitProducer.Consider(selected.Limits,distance,objects.Flags(id),
                objects.Speed(id),tip,selected.Reversed()!=0);''',
    '''            // ANG1 0x56d468 publishes the buffer's own threshold in the directional
            // cache. The 0x53aa78 movement filter compares signed speed against that float.
            NativeMovementLimitProducer.Consider(selected.Limits,distance,objects.Flags(id),
                objects.BufferSpeed98?.Invoke(id) ?? objects.Speed(id),tip,selected.Reversed()!=0);''')
edit("NativeNormalSession.cs",
    '''            id=>CurrentCar(id)is {} car?(NativeAuthoredClassification.VehicleWord,car.NativeIdentity):null);
        using (new LoadTiming("native source junction owners"))''',
    '''            id=>CurrentCar(id)is {} car?(NativeAuthoredClassification.VehicleWord,car.NativeIdentity):null);
        if (assets.MapId == NorthbayFreeDrive98.MapId)
            assembled.Services.BufferSpeed98 = id =>
                placed.TryGetValue(id, out var actor) ? classification.BufferSpeed98(actor.AssetKuid) : null;
        using (new LoadTiming("native source junction owners"))''')
