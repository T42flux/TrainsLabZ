"""Keep the native route train editor with an explicitly absent session train owner."""

edit("SurveyorProfileTrains20.cs",
    "    public SurveyorProfileTrains20(byte[] actualProfile)",
    """    public SurveyorProfileTrains20(byte[] actualProfile) : this(actualProfile, false) { }
    internal SurveyorProfileTrains20(byte[] actualProfile, bool absentProfile98)""")
edit("SurveyorProfileTrains20.cs", "        _original=(byte[])actualProfile.Clone();\n        try",
    """        _original=(byte[])actualProfile.Clone();
        if (absentProfile98)
        {
            if (_original.Length != 0) throw new InvalidDataException("Map-only working profile must be absent.");
            _trains = new(Array.Empty<byte>(), profileBlock: true);
            return;
        }
        try""")

edit("NativeTrainAuthoringBank93.cs",
    "    public NativeTrainAuthoringBank93(byte[] native,bool session)\n    {Session=session;original=(byte[])native.Clone();current=(byte[])native.Clone();_=Read();}",
    """    private readonly bool absentProfile98;
    public NativeTrainAuthoringBank93(byte[] native,bool session) : this(native, session, false) { }
    internal NativeTrainAuthoringBank93(byte[] native,bool session,bool absentProfile98)
    {
        this.absentProfile98 = absentProfile98;
        if (absentProfile98 && (!session || native.Length != 0))
            throw new InvalidDataException("An absent session bank cannot own train bytes.");
        Session=session;original=(byte[])native.Clone();current=(byte[])native.Clone();_=Read();
    }""")
edit("NativeTrainAuthoringBank93.cs", "        if(!Session)return(0,bytes.Length);",
    """        if (absentProfile98)
        {
            if (bytes.Length != 0) throw new InvalidDataException("Map-only editing cannot restore session train bytes.");
            return (0, 0);
        }
        if(!Session)return(0,bytes.Length);""")
edit("NativeTrainAuthoringBank93.cs", "    internal void Put(uint id,byte[]? record)\n    {",
    """    internal void Put(uint id,byte[]? record)
    {
        if (absentProfile98) throw new InvalidOperationException("The map has no editable session train bank.");""")

edit("NativeTrainAuthoring93.cs",
    """    public NativeTrainAuthoring93(byte[] routeTrc,byte[] profileDat)
    {
        originalRoute=(byte[])routeTrc.Clone();originalProfile=(byte[])profileDat.Clone();route=new(routeTrc,false);profile=new(profileDat,true);
        stock.Admit(new("route/mapfile.trc",false,originalRoute),true);
        stock.Admit(new("session/profile.dat",true,originalProfile),true);""",
    """    public NativeTrainAuthoring93(byte[] routeTrc,byte[] profileDat) : this(routeTrc, profileDat, false) { }
    internal NativeTrainAuthoring93(byte[] routeTrc,byte[] profileDat,bool absentProfile98)
    {
        originalRoute=(byte[])routeTrc.Clone();originalProfile=(byte[])profileDat.Clone();route=new(routeTrc,false);
        profile=new(profileDat,true,absentProfile98);
        stock.Admit(new("route/mapfile.trc",false,originalRoute),true);
        if (!absentProfile98) stock.Admit(new("session/profile.dat",true,originalProfile),true);""")

edit("NativeEditorTrainHydration93.cs", "    private readonly byte[] route,profile;",
    "    private readonly byte[] route,profile;\n    private readonly bool routeOnly98;")
edit("NativeEditorTrainHydration93.cs",
    """        IReadOnlyList<EditorIntegration.SurveyorProfileJunctionEdit98>? profilePoints98)
    {
        var replay=new NativeTrainAuthoring93(originalRoute,originalProfile);""",
    """        IReadOnlyList<EditorIntegration.SurveyorProfileJunctionEdit98>? profilePoints98,bool routeOnly98=false)
    {
        this.routeOnly98=routeOnly98;
        if (routeOnly98 && (originalProfile.Length != 0 || actualProfile.Length != 0 || profilePoints98 is { Count: > 0 }))
            throw new InvalidDataException("Map-only train hydration cannot supply a session state.");
        var replay=new NativeTrainAuthoring93(originalRoute,originalProfile,routeOnly98);""")
edit("NativeEditorTrainHydration93.cs", "new NativeTrainAuthoringBank93(profile,true)",
    "new NativeTrainAuthoringBank93(profile,true,routeOnly98)")

edit("NativeDomainBundle93.cs", "bool allowNewBookmark98=false)", "bool allowNewBookmark98=false,bool routeOnly98=false)")
edit("NativeDomainBundle93.cs", "Obs=new(original,files);Vehicles=new(files);", "Obs=new(original,files);Vehicles=new(files,routeOnly98);")

edit("NativeVehiclePopulation93.cs",
    """    public NativeVehiclePopulation93(IReadOnlyDictionary<string,byte[]> current)
    {
        var trains=new List<NativeTrainSource93>();byte[] route=current["route/mapfile.trc"],profile=current["session/profile.dat"];
        Decode("route/mapfile.trc",route,0,route.Length,new SurveyorTrainLayers20(route).Members,trains);
        var profileOwner=new SurveyorProfileTrains20(profile);profileOwner.RequireRetirementAuthority();
        var blocks=ProfileBlocks(profile);var trainBlock=blocks[2];
        if (trainBlock.Length != 0)
            Decode("session/profile.dat",profile,trainBlock.Offset,trainBlock.Length,profileOwner.Members,trains);""",
    """    public NativeVehiclePopulation93(IReadOnlyDictionary<string,byte[]> current) : this(current, false) { }
    internal NativeVehiclePopulation93(IReadOnlyDictionary<string,byte[]> current,bool routeOnly98)
    {
        if (routeOnly98 && current.ContainsKey("session/profile.dat"))
            throw new InvalidDataException("A map-only source cannot own a session train population.");
        var trains=new List<NativeTrainSource93>();byte[] route=current["route/mapfile.trc"],profile=routeOnly98
            ? Array.Empty<byte>() : current["session/profile.dat"];
        Decode("route/mapfile.trc",route,0,route.Length,new SurveyorTrainLayers20(route).Members,trains);
        if (!routeOnly98)
        {
            var profileOwner=new SurveyorProfileTrains20(profile);profileOwner.RequireRetirementAuthority();
            var blocks=ProfileBlocks(profile);var trainBlock=blocks[2];
            if (trainBlock.Length != 0)
                Decode("session/profile.dat",profile,trainBlock.Offset,trainBlock.Length,profileOwner.Members,trains);
        }""")
