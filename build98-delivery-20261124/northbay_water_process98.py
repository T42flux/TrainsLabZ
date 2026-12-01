"""Admit the exact Northbay water tank's inherited process and idle animation."""

owner = "NativeIndustrySource83.Northbay98.cs"
edit(owner,
     '''    internal const string NorthbayIndustryFile98 = "northbay-industry-source.json";''',
     '''    internal const string NorthbayIndustryFile98 = "northbay-industry-source.json";
    internal const string NorthbayWaterAnimationFile98 = "northbay-water-runtime/anim.kin";
    internal const string NorthbayWaterAnimationSha98 = "8acb327ae3ad6437d6ac1e6cd457b15c01610a1a55548697aa975ed42c139556";
    private static readonly HashSet<int> NorthbayWaterIds98 = [5392,5434,5456,5460,5461,5462,5464,5483,5485,5497];''')
edit(owner,
     '''        var records = root.GetProperty("records").EnumerateArray().ToArray();''',
     '''        string waterFile = Path.Combine(mapDirectory, NorthbayWaterAnimationFile98);
        bool waterProcess = !portals && File.Exists(waterFile);
        if (waterProcess)
            _ = PreparedLocalVehicleStore98.Read(waterFile, 1024 * 1024, NorthbayWaterAnimationSha98);
        var records = root.GetProperty("records").EnumerateArray().ToArray();''')
edit(owner,
     '''                rows.Add(ReadNorthbayIndustry98(row, asset, spans, id, offset, portals));''',
     '''                rows.Add(ReadNorthbayIndustry98(row, asset, spans, id, offset, portals, waterProcess));''')
edit(owner,
     '''        return new(NorthbayIndustrySha98, rows);''',
     '''        if (waterProcess && rows.Count(row => row.NorthbayWaterProcess98) != NorthbayWaterIds98.Count)
            throw new InvalidDataException("Northbay water tank runtime has a different source actor population.");
        return new(NorthbayIndustrySha98, rows);''')
edit(owner,
     '''IReadOnlyDictionary<uint,(uint Start,uint End)> spans, int id, int offset, bool portal)''',
     '''IReadOnlyDictionary<uint,(uint Start,uint End)> spans, int id, int offset, bool portal, bool waterProcess)''')
edit(owner,
     '''        var byName = asset.GetProperty("attachments").EnumerateArray().ToDictionary(''',
     '''        bool water = waterProcess && candidate == "86661:144043:4" &&
            wireKuid == "86661:144013:0" && className == "watertank" && script == "watertank" &&
            NorthbayWaterIds98.Contains(id);
        var byName = asset.GetProperty("attachments").EnumerateArray().ToDictionary(''')
edit(owner,
     '''            Tracks922 = tracks.AsReadOnly(), NorthbayScriptUnavailable98 = unavailable''',
     '''            Tracks922 = tracks.AsReadOnly(), NorthbayScriptUnavailable98 = unavailable, NorthbayWaterProcess98 = water''')

edit("NativeIndustrySource83.cs",
     '''        internal string? NorthbayScriptUnavailable98 {get;init;}''',
     '''        internal string? NorthbayScriptUnavailable98 {get;init;}
        internal bool NorthbayWaterProcess98 {get;init;}''')

edit("GslHost.InProcessIndustry83.cs",
     '''        EnsureDirectIndustryActors83();
        EnsureDirectPortalActors83();
    }''',
     '''        EnsureDirectIndustryActors83();
        EnsureDirectPortalActors83();
        if (NativeServiceWorld?.IndustrySource83?.Industries.Any(owner => owner.NorthbayWaterProcess98) == true)
            EnsureDirectIndustryLoading83();
    }''')

edit("GslHost.InProcessIndustryLoading83.cs",
     '''        foreach(var owner in source.Industries.Where(i=>i.RuntimeUnavailable98 is null &&
            (loadingRuntimeClass922(i.ClassName)||rosworth&&i.ClassName=="PowerStation"||IndustryRuntime922.IsUsaCoalUnloader98(i))))''',
     '''        foreach(var owner in source.Industries.Where(i=>i.NorthbayWaterProcess98 || i.RuntimeUnavailable98 is null &&
            (loadingRuntimeClass922(i.ClassName)||rosworth&&i.ClassName=="PowerStation"||IndustryRuntime922.IsUsaCoalUnloader98(i))))''')
edit("GslHost.InProcessIndustryLoading83.cs",
     '''            if(ActiveInProcessRestoreContext83 is null)ApplyIndustryRuntimeEffect922(offset,new("sound-initialize","",0));''',
     '''            // The exact water tank sound bindings are triggered by the loading animation.
            if(ActiveInProcessRestoreContext83 is null && !owner.NorthbayWaterProcess98)
                ApplyIndustryRuntimeEffect922(offset,new("sound-initialize","",0));''')

edit("NativeIndustryLoading83.cs",
     '''                saved.Runtime922?.ContainsKey(owner.RecordOffset) != true && !IndustryRuntime922.IsUsaCoalUnloader98(owner)))''',
     '''                saved.Runtime922?.ContainsKey(owner.RecordOffset) != true && !IndustryRuntime922.IsUsaCoalUnloader98(owner) &&
                !(owner.NorthbayWaterProcess98 && saved.Runtime922 is null &&
                    candidate[(owner.RecordOffset,"water_out")] is { Quantity: 18000, Capacity: 18000 })))''')

policy = "IndustryPolicies922.cs"
edit(policy, '''        "steam_filling_station"=>"water_gathering","CoalMine" or "PowerStation"=>"coal_consumer",''',
     '''        "steam_filling_station" or "watertank"=>"water_gathering","CoalMine" or "PowerStation"=>"coal_consumer",''')
edit(policy, '''        "steam_filling_station"=>[new("steamFill_waterCoalPickup","out_track0"),new("steamFill_coalDropoff","in_track0")],''',
     '''        "steam_filling_station"=>[new("steamFill_waterCoalPickup","out_track0"),new("steamFill_coalDropoff","in_track0")],
        "watertank"=>[new("steamFill_waterCoalPickup","out_track0")],''')
edit(policy, '''    internal IndustryScriptState922(string className,bool usaCoalUnloader = false)
    {
        usaCoalUnloader98 = usaCoalUnloader;
        if(!IndustryPolicies922.HasSourcePolicy(className)||className=="MultipleIndustryNew")''',
     '''    internal IndustryScriptState922(string className,bool usaCoalUnloader = false)
        : this(className,usaCoalUnloader,false) {}
    internal IndustryScriptState922(string className,bool usaCoalUnloader,bool northbayWater)
    {
        usaCoalUnloader98 = usaCoalUnloader;
        if((!IndustryPolicies922.HasSourcePolicy(className) && !(northbayWater && className=="watertank"))||className=="MultipleIndustryNew")''')
edit(policy, '''        if(major!="Animation-Event")return;
        if(ClassName is "lumber_mill" or "CoalMine"&&minor=="animstop")''',
     '''        if(major!="Animation-Event")return;
        if(ClassName=="watertank")
        {
            switch(minor)
            {
                case "animstop":host.Stop("default");break;
                case "pfx_start":host.Post("pfx","+0");break;
                case "pfx_stop":host.Post("pfx","-0");break;
            }
            return;
        }
        if(ClassName is "lumber_mill" or "CoalMine"&&minor=="animstop")''')
edit(policy, '''            "forestry"=>[],_=>throw new InvalidDataException("No original waybill source for "+ClassName)''',
     '''            "forestry" or "watertank"=>[],_=>throw new InvalidDataException("No original waybill source for "+ClassName)''')

animation = "IndustryAnimationClock922.cs"
edit(animation, '''    internal IndustryAnimationClock922(string assetsDirectory,string kuid)
    {
        this.kuid=kuid;string folder=Path.Combine(assetsDirectory,"catalog");''',
     '''    internal IndustryAnimationClock922(string assetsDirectory,string kuid)
        : this(assetsDirectory,kuid,false) {}
    internal IndustryAnimationClock922(string assetsDirectory,string kuid,bool northbayWaterProcess)
    {
        this.kuid=kuid;
        if (northbayWaterProcess)
        {
            sha=NativeIndustrySource83.NorthbayWaterAnimationSha98;
            string file=Path.Combine(assetsDirectory,"maps",NorthbayFreeDrive98.MapId,NativeIndustrySource83.NorthbayWaterAnimationFile98);
            var resource=NativeKinAnimation.Read(PreparedLocalVehicleStore98.Read(file,1024*1024,sha),sha);
            AddSlot("default",resource,1);
            // Child Init stops the default mesh. Seed its actual logical slot
            // on both fresh and detached adoption without firing a live scene effect.
            Apply("stop","default");
            return;
        }
        string folder=Path.Combine(assetsDirectory,"catalog");''')
edit(animation, '''            var animation=new NativeAnimationState{FrameCount=(uint)resource.FrameCount,Fps=resource.FramesPerSecond,Duration=resource.Duration,Rate=speed};animation.Interpolate();
            slots.Add(name,new(name,resource,speed,animation));
        }
    }''',
     '''            AddSlot(name,resource,speed);
        }
    }
    private void AddSlot(string name,NativeKinAnimation resource,float speed)
    {
        var animation=new NativeAnimationState{FrameCount=(uint)resource.FrameCount,Fps=resource.FramesPerSecond,Duration=resource.Duration,Rate=speed};
        animation.Interpolate();
        slots.Add(name,new(name,resource,speed,animation));
    }''')
edit(animation, '''Script=new(source.ClassName,IsUsaCoalUnloader98(source));Animations=new(assetsDirectory,source.HighlandPresentationKuid98??source.Kuid);''',
     '''Script=new(source.ClassName,IsUsaCoalUnloader98(source),source.NorthbayWaterProcess98);Animations=new(assetsDirectory,source.HighlandPresentationKuid98??source.Kuid,source.NorthbayWaterProcess98);''')
