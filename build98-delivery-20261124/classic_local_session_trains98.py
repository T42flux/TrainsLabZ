"""Carry player-owned TrainControls in the existing Classic authoring envelope."""

edit("NativeTrainAuthoringBank93.cs", """    private readonly bool absentProfile98;
    public NativeTrainAuthoringBank93(byte[] native,bool session) : this(native, session, false) { }
    internal NativeTrainAuthoringBank93(byte[] native,bool session,bool absentProfile98)
    {
        this.absentProfile98 = absentProfile98;""", """    private readonly bool absentProfile98;
    private readonly bool localSessionTrains98;
    public NativeTrainAuthoringBank93(byte[] native,bool session) : this(native, session, false) { }
    internal NativeTrainAuthoringBank93(byte[] native,bool session,bool absentProfile98,bool localSessionTrains98=false)
    {
        if (localSessionTrains98 && (!session || absentProfile98))
            throw new InvalidDataException("A local train container requires its own session bank.");
        this.localSessionTrains98 = localSessionTrains98;
        this.absentProfile98 = absentProfile98;""")
edit("NativeTrainAuthoringBank93.cs", "if(!Session)return(0,bytes.Length);", "if(!Session || localSessionTrains98)return(0,bytes.Length);")
edit("NativeTrainAuthoringBank93.cs", "if(!Session){current=(byte[])block.Clone();return;}",
     "if(!Session || localSessionTrains98){current=(byte[])block.Clone();return;}")
edit("NativeTrainAuthoringBank93.cs", """        using var output=new MemoryStream();output.Write(block,0,8);foreach(var row in container.Records.Where""",
     """        if (localSessionTrains98 && rows.Count == 0)
        {
            PublishBlock(Array.Empty<byte>());
            return;
        }
        using var output=new MemoryStream();output.Write(block,0,8);foreach(var row in container.Records.Where""")

edit("NativeTrainAuthoring93.cs", "NativeTrainConstruction93[] Constructions);", """NativeTrainConstruction93[] Constructions,
    [property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    byte[]? LocalSessionTrainBank98=null);""")
edit("NativeTrainAuthoring93.cs", "    private readonly bool absentProfile98;", """    private readonly bool absentProfile98;
    private readonly bool localSessionTrains98;""")
edit("NativeTrainAuthoring93.cs", """    internal NativeTrainAuthoring93(byte[] routeTrc,byte[] profileDat,bool absentProfile98)
    {
        originalRoute=(byte[])routeTrc.Clone();originalProfile=(byte[])profileDat.Clone();route=new(routeTrc,false);
        this.absentProfile98 = absentProfile98;
        profile=new(profileDat,true,absentProfile98);""", """    internal NativeTrainAuthoring93(byte[] routeTrc,byte[] profileDat,bool absentProfile98,bool localSessionTrains98=false)
    {
        if (localSessionTrains98 && (!absentProfile98 || profileDat.Length != 0))
            throw new InvalidDataException("Local TrainControls start from an empty bank on a map-only source.");
        originalRoute=(byte[])routeTrc.Clone();originalProfile=(byte[])profileDat.Clone();route=new(routeTrc,false);
        this.localSessionTrains98 = localSessionTrains98;
        this.absentProfile98 = absentProfile98 && !localSessionTrains98;
        profile=new(profileDat,true,this.absentProfile98,localSessionTrains98);""")
edit("NativeTrainAuthoring93.cs", """        return new(schema, NativeTrainAuthoringBank93.Hash(originalRoute), NativeTrainAuthoringBank93.Hash(originalProfile),
            NativeTrainAuthoringBank93.Hash(route.Capture()), NativeTrainAuthoringBank93.Hash(profile.Capture()),
            edits.Values.OrderBy(recipe => recipe.Target.Session).ThenBy(recipe => recipe.Target.Id).ToArray());""", """        byte[] profileBytes = profile.Capture();
        return new(schema, NativeTrainAuthoringBank93.Hash(originalRoute), NativeTrainAuthoringBank93.Hash(originalProfile),
            NativeTrainAuthoringBank93.Hash(route.Capture()), NativeTrainAuthoringBank93.Hash(profileBytes),
            edits.Values.OrderBy(recipe => recipe.Target.Session).ThenBy(recipe => recipe.Target.Id).ToArray(),
            localSessionTrains98 && profileBytes.Length != 0 ? profileBytes : null);""")
edit("NativeTrainAuthoring93.cs", "new NativeTrainAuthoring93(originalRoute, originalProfile, absentProfile98);",
     "new NativeTrainAuthoring93(originalRoute, originalProfile, absentProfile98 || localSessionTrains98, localSessionTrains98);")
edit("NativeTrainAuthoring93.cs", "SurveyorProfileTrains20(beforeProfile, absentProfile98)",
     "SurveyorProfileTrains20(beforeProfile, absentProfile98, localSessionTrains98)")
edit("NativeTrainAuthoring93.cs", """        var constructions = authority.Constructions.ToDictionary(recipe => recipe.Target);
        if (absentProfile98""", """        var constructions = authority.Constructions.ToDictionary(recipe => recipe.Target);
        if (localSessionTrains98)
        {
            if (!actualRoute.AsSpan().SequenceEqual(originalRoute) || constructions.Keys.Any(key => !key.Session) ||
                !actualProfile.AsSpan().SequenceEqual(authority.LocalSessionTrainBank98 ?? []))
                throw new InvalidDataException("Local TrainControls must retain the original route and own only the saved session bank.");
        }
        else if (authority.LocalSessionTrainBank98 is not null)
            throw new InvalidDataException("A local TrainControls bank belongs to a player-created Classic session.");
        if (absentProfile98""")

edit("SurveyorProfileTrains20.cs", """    internal SurveyorProfileTrains20(byte[] actualProfile, bool absentProfile98)
    {
        _original=(byte[])actualProfile.Clone();
        if (absentProfile98)""", """    internal SurveyorProfileTrains20(byte[] actualProfile, bool absentProfile98, bool localSessionTrains98=false)
    {
        _original=(byte[])actualProfile.Clone();
        if (localSessionTrains98)
        {
            _length = _original.Length;
            _trains = new(_original, profileBlock: true);
            return;
        }
        if (absentProfile98)""")

edit("NativeVehiclePopulation93.cs", """    internal NativeVehiclePopulation93(IReadOnlyDictionary<string,byte[]> current,bool routeOnly98)
    {
        if (routeOnly98 && current.ContainsKey("session/profile.dat"))""", """    internal const string LocalSessionMember98 = "port/classic-session-train-controls";
    internal NativeVehiclePopulation93(IReadOnlyDictionary<string,byte[]> current,bool routeOnly98,byte[]? localSessionTrains98=null)
    {
        if (localSessionTrains98 is not null && !routeOnly98)
            throw new InvalidDataException("Local TrainControls require a map-only source.");
        if (routeOnly98 && current.ContainsKey("session/profile.dat"))""")
edit("NativeVehiclePopulation93.cs", """            ? Array.Empty<byte>() : current["session/profile.dat"];""",
     """            ? localSessionTrains98 ?? Array.Empty<byte>() : current["session/profile.dat"];""")
edit("NativeVehiclePopulation93.cs", """        Trains=trains.AsReadOnly();Vehicles=""", """        else if (profile.Length != 0)
            Decode(LocalSessionMember98,profile,0,profile.Length,new SurveyorTrainLayers20(profile,profileBlock:true).Members,trains);
        Trains=trains.AsReadOnly();Vehicles=""")

edit("NativeDomainBundle93.cs", """    private readonly Dictionary<string,byte[]> files;""", """    private readonly Dictionary<string,byte[]> files;
    private readonly byte[]? localSessionTrains98;
    private readonly string? localSessionTrainsSha256;
    internal string VehicleMemberSha256(string member) => member == NativeVehiclePopulation93.LocalSessionMember98
        ? localSessionTrainsSha256 ?? throw new InvalidDataException("Missing local TrainControls source.") : Hashes[member];""")
edit("NativeDomainBundle93.cs", """    internal NativeDomainBundle93(IReadOnlyDictionary<string,byte[]> original,IReadOnlyDictionary<string,byte[]> current,bool allowNewBookmark98,bool routeOnly98)
    {""", """    internal NativeDomainBundle93(IReadOnlyDictionary<string,byte[]> original,IReadOnlyDictionary<string,byte[]> current,bool allowNewBookmark98,bool routeOnly98)
        : this(original,current,allowNewBookmark98,routeOnly98,null) { }
    internal NativeDomainBundle93(IReadOnlyDictionary<string,byte[]> original,IReadOnlyDictionary<string,byte[]> current,
        bool allowNewBookmark98,bool routeOnly98,byte[]? localSessionTrains98)
    {""")
edit("NativeDomainBundle93.cs", """        Fingerprint=NativeDomainBytes93.Hash(JsonSerializer.SerializeToUtf8Bytes(Hashes.OrderBy(p=>p.Key,StringComparer.Ordinal).ToArray()));
        Obs=new(original,files);Vehicles=new(files,routeOnly98);
        if (routeOnly98)
            OriginalMapVehicles98 = OriginalHashes["route/mapfile.trc"] == Hashes["route/mapfile.trc"]
                ? Vehicles : new NativeVehiclePopulation93(original, routeOnly98: true);""", """        IEnumerable<KeyValuePair<string,string>> fingerprintMembers = Hashes;
        if (localSessionTrains98 is { Length: > 0 })
        {
            this.localSessionTrains98 = (byte[])localSessionTrains98.Clone();
            localSessionTrainsSha256 = NativeDomainBytes93.Hash(this.localSessionTrains98);
            fingerprintMembers = fingerprintMembers.Append(new(NativeVehiclePopulation93.LocalSessionMember98, localSessionTrainsSha256));
        }
        Fingerprint=NativeDomainBytes93.Hash(JsonSerializer.SerializeToUtf8Bytes(fingerprintMembers.OrderBy(p=>p.Key,StringComparer.Ordinal).ToArray()));
        Obs=new(original,files);Vehicles=new(files,routeOnly98,localSessionTrains98);
        if (routeOnly98)
            OriginalMapVehicles98 = localSessionTrainsSha256 is null && OriginalHashes["route/mapfile.trc"] == Hashes["route/mapfile.trc"]
                ? Vehicles : new NativeVehiclePopulation93(original, routeOnly98: true);""")
edit("NativeDomainBundle93.cs", """    internal void RequireHydration97f11(NativeEditorHydrationContract93 hydration)
        => hydration.RequireCurrent(files);""", """    internal void RequireHydration97f11(NativeEditorHydrationContract93 hydration)
    {
        hydration.RequireCurrent(files);
        hydration.RequireLocalSessionTrains98(localSessionTrains98);
    }""")
edit("NativeVehicleSceneProjection93.cs", "source.Hashes[car.Member]", "source.VehicleMemberSha256(car.Member)")

edit("NativeEditorTrainHydration93.cs", "    private readonly bool routeOnly98;", """    private readonly bool routeOnly98;
    private readonly bool localSessionTrains98;""")
edit("NativeEditorTrainHydration93.cs", """        IReadOnlyList<EditorIntegration.SurveyorProfileJunctionEdit98>? profilePoints98,bool routeOnly98=false)
    {
        this.routeOnly98=routeOnly98;
        if (routeOnly98 && (originalProfile.Length != 0 || actualProfile.Length != 0 || profilePoints98 is { Count: > 0 }))
            throw new InvalidDataException("Map-only train hydration cannot supply a session state.");
        var replay=new NativeTrainAuthoring93(originalRoute,originalProfile,routeOnly98);""", """        IReadOnlyList<EditorIntegration.SurveyorProfileJunctionEdit98>? profilePoints98,bool routeOnly98=false,
        bool localSessionTrains98=false)
    {
        this.routeOnly98=routeOnly98;
        this.localSessionTrains98=localSessionTrains98;
        if (routeOnly98 && (originalProfile.Length != 0 || (!localSessionTrains98 && actualProfile.Length != 0) ||
                            profilePoints98 is { Count: > 0 }))
            throw new InvalidDataException("Map-only train hydration cannot supply an original session state.");
        var replay=new NativeTrainAuthoring93(originalRoute,originalProfile,routeOnly98,localSessionTrains98);""")
edit("NativeEditorTrainHydration93.cs", """        var inputs=new Dictionary<(string,uint,int),NativeEditorVehicle93>();foreach(var bank in new[]{new NativeTrainAuthoringBank93(route,false),new NativeTrainAuthoringBank93(profile,true,routeOnly98)})foreach(var train in bank.Read())foreach(var v in train.Vehicles)inputs.Add((train.Key.Session?"session/profile.dat":"route/mapfile.trc",train.Key.Id,v.Ordinal),v);""", """        string profileMember = localSessionTrains98 ? NativeVehiclePopulation93.LocalSessionMember98 : "session/profile.dat";
        var inputs = new Dictionary<(string,uint,int),NativeEditorVehicle93>();
        var session = new NativeTrainAuthoringBank93(profile,true,routeOnly98 && !localSessionTrains98,localSessionTrains98);
        foreach (var bank in new[] { new NativeTrainAuthoringBank93(route,false), session })
            foreach (var train in bank.Read())
                foreach (var vehicle in train.Vehicles)
                    inputs.Add((train.Key.Session ? profileMember : "route/mapfile.trc",train.Key.Id,vehicle.Ordinal),vehicle);""")

edit("NativeEditorHydrationContract93.cs", """    private readonly bool routeOnly98;""", """    private readonly bool routeOnly98;
    private readonly byte[]? localSessionTrains98;""")
edit("NativeEditorHydrationContract93.cs", """        bool routeOnly98=false)
    {
        this.routeOnly98 = routeOnly98;""", """        bool routeOnly98=false)
        : this(original,current,trainAuthority,installedStock,points98,routeOnly98,false) { }

    internal NativeEditorHydrationContract93(IReadOnlyDictionary<string,byte[]> original,IReadOnlyDictionary<string,byte[]> current,
        NativeTrainAuthoringSave93? trainAuthority,IReadOnlyList<NativeTrainStockSource93>? installedStock,
        IReadOnlyList<TrainzLab.Engine.Surveyor.EditorIntegration.SurveyorProfileJunctionEdit98>? points98,
        bool routeOnly98,bool localSessionTrains98)
    {
        this.routeOnly98 = routeOnly98;
        this.localSessionTrains98 = localSessionTrains98 ? trainAuthority?.LocalSessionTrainBank98?.ToArray() : null;""")
edit("NativeEditorHydrationContract93.cs", """            byte[] currentProfile = routeOnly98 ? [] : current["session/profile.dat"];
            trainConstruction=new NativeEditorTrainHydration93(original["route/mapfile.trc"],originalProfile,trainAuthority,current["route/mapfile.trc"],currentProfile,installedStock,points98,routeOnly98);
            trainConstruction.RequireNative(current["route/mapfile.trc"],currentProfile);
            var population=new NativeVehiclePopulation93(current,routeOnly98);""", """            byte[] currentProfile = CurrentTrainProfile98(current);
            trainConstruction=new NativeEditorTrainHydration93(original["route/mapfile.trc"],originalProfile,trainAuthority,current["route/mapfile.trc"],currentProfile,installedStock,points98,routeOnly98,localSessionTrains98);
            trainConstruction.RequireNative(current["route/mapfile.trc"],currentProfile);
            var population=new NativeVehiclePopulation93(current,routeOnly98,this.localSessionTrains98);""")
edit("NativeEditorHydrationContract93.cs", """        trainConstruction?.RequireNative(current["route/mapfile.trc"],routeOnly98 ? [] : current["session/profile.dat"]);
    }
    public void RequireLayerConsumers93""", """        trainConstruction?.RequireNative(current["route/mapfile.trc"],CurrentTrainProfile98(current));
    }
    private byte[] CurrentTrainProfile98(IReadOnlyDictionary<string,byte[]> current)
        => routeOnly98 ? localSessionTrains98 ?? [] : current["session/profile.dat"];
    internal void RequireLocalSessionTrains98(byte[]? current)
    {
        if (!(localSessionTrains98 ?? []).AsSpan().SequenceEqual(current ?? []))
            throw new InvalidDataException("Local TrainControls differ from their exact editor replay.");
    }
    public void RequireLayerConsumers93""")

edit("NativeRemainingSourceInput93.cs", "        bool routeOnly98=false)", "        bool routeOnly98=false, bool localSessionTrains98=false)")
edit("NativeRemainingSourceInput93.cs", "Source=new(baseline,current,map==NativeRouteContent111.NewRoute97f1,routeOnly98);",
     "Source=new(baseline,current,map==NativeRouteContent111.NewRoute97f1,routeOnly98,\n            localSessionTrains98 ? trainAuthority?.LocalSessionTrainBank98 : null);")
edit("NativeRemainingSourceInput93.cs", "trainAuthority,authenticatedStock,profilePoints98,routeOnly98);",
     "trainAuthority,authenticatedStock,profilePoints98,routeOnly98,localSessionTrains98);")

edit("SurveyorEditorSession.cs", """    _profileTrains20=OpenProfileTrainLayers98(_baseline.RouteOnly98 ? Array.Empty<byte>() :""", """    _profileTrains20=OpenProfileTrainLayers98(_baseline.RouteOnly98 ? _savedTrainAuthority93?.LocalSessionTrainBank98 ?? [] :""")
edit("SurveyorEditorSession.cs", """    private SurveyorProfileTrains20 OpenProfileTrainLayers98(byte[] bytes) => new(bytes, _baseline.RouteOnly98);""", """    private bool LocalSessionTrains98 => _classicLocalSessionId98 is not null;
    private SurveyorProfileTrains20 OpenProfileTrainLayers98(byte[] bytes)
        => new(bytes, _baseline.RouteOnly98 && !LocalSessionTrains98, LocalSessionTrains98);""")
edit("SurveyorEditorSession.cs", 'new SurveyorLayerReference18("session/profile.dat",m.TrainId,m.Layer)',
     'new SurveyorLayerReference18(LocalSessionTrains98 ? NativeVehiclePopulation93.LocalSessionMember98 : "session/profile.dat",m.TrainId,m.Layer)')

edit("SurveyorEditorSession.Trains93.cs", "new NativeTrainAuthoring93(_originalTrainRoute93,_originalTrainProfile93,_baseline.RouteOnly98);",
     "new NativeTrainAuthoring93(_originalTrainRoute93,_originalTrainProfile93,_baseline.RouteOnly98,LocalSessionTrains98);")
edit("SurveyorEditorSession.Trains93.cs", """        var bank=new NativeTrainAuthoringBank93(train.Key.Session?_nativeTrains93!.ProfileBytes():_nativeTrains93!.RouteBytes(),train.Key.Session);byte[] raw=bank.Record(train.Key.Id);""",
     """        var bank=new NativeTrainAuthoringBank93(train.Key.Session?_nativeTrains93!.ProfileBytes():_nativeTrains93!.RouteBytes(),
            train.Key.Session,absentProfile98:false,localSessionTrains98:train.Key.Session && LocalSessionTrains98);
        byte[] raw=bank.Record(train.Key.Id);""")
edit("SurveyorEditorSession.Trains93.cs", "_installedTrainStockUi93,null,_baseline.RouteOnly98);return true;",
     "_installedTrainStockUi93,null,_baseline.RouteOnly98,LocalSessionTrains98);return true;")

edit("SurveyorEditorSession.NativeTrainUi93.cs", "route,profile,_installedTrainStockUi93,null,_baseline.RouteOnly98);",
     "route,profile,_installedTrainStockUi93,null,_baseline.RouteOnly98,LocalSessionTrains98);")
edit("SurveyorEditorSession.NativeTrainUi93.cs", "new NativeDomainBundle93(original,current,_canCreateBookmarkBank98,_baseline.RouteOnly98)",
     "new NativeDomainBundle93(original,current,_canCreateBookmarkBank98,_baseline.RouteOnly98,LocalSessionTrains98 ? profile : null)")
edit("SurveyorEditorSession.NativeTrainUi93.cs", "authority, route, profile, _installedTrainStockUi93, null, _baseline.RouteOnly98);",
     "authority, route, profile, _installedTrainStockUi93, null, _baseline.RouteOnly98, LocalSessionTrains98);")

edit("SurveyorAuthoring93.cs", """        if (value.HighlandEditorSessionScope98 is not null &&""", """        if (value.TrainAuthoring93?.LocalSessionTrainBank98 is { } localTrains &&
            (value.ClassicLocalSessionId98 is null || localTrains.Length == 0 || Hash(localTrains) != value.TrainAuthoring93.ProfileSha256))
            throw new InvalidDataException("The local train bank requires its player session and exact TrainControls checksum.");
        if (value.HighlandEditorSessionScope98 is not null &&""")

edit("TrainzLabWindow.SurveyorSavedContext22.cs", """        byte[] desiredProfile=routeOnly98 ? Array.Empty<byte>() : files["session/profile.dat"];""", """        byte[] desiredProfile=routeOnly98 ? authoring93?.TrainAuthoring93?.LocalSessionTrainBank98 ?? [] : files["session/profile.dat"];""")
edit("TrainzLabWindow.SurveyorSavedContext22.cs", "profilePoints98,routeOnly98);", "profilePoints98,routeOnly98,localSession is not null);")
edit("TrainzLabWindow.RouteOnlyPlaytest98.cs", "stockMoves: document.StockJunctionMoves98, routeOnly98: true);", """stockMoves: document.StockJunctionMoves98, routeOnly98: true,
            localSessionTrains98: document.ClassicLocalSessionId98 is not null);""")
