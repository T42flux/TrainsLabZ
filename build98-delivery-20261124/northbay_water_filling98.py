"""Attach the original Northbay tank's stopped water report and presentation."""

add("NorthbayWaterFilling98.cs")
add("AssetLoader.NorthbayWaterFilling98.cs")

source = "NativeIndustrySource83.Northbay98.cs"
edit(source, '''        var records = root.GetProperty("records").EnumerateArray().ToArray();''',
     '''        using var waterFilling = waterProcess ? NorthbayWaterFilling98.Open(mapDirectory) : null;
        var records = root.GetProperty("records").EnumerateArray().ToArray();''')
edit(source, '''ReadNorthbayIndustry98(row, asset, spans, id, offset, portals, waterProcess)''',
     '''ReadNorthbayIndustry98(row, asset, spans, id, offset, portals, waterProcess, waterFilling)''')
edit(source, '''int id, int offset, bool portal, bool waterProcess)''',
     '''int id, int offset, bool portal, bool waterProcess, JsonDocument? waterFilling)''')
edit(source, '''            StringComparer.Ordinal);
        var expected = config.GetProperty("attached-trigger")''',
     '''            StringComparer.Ordinal);
        bool filling = water && waterFilling is not null;
        if (filling)
        {
            var sound = NorthbayWaterFilling98.SoundAttachment(waterFilling!.RootElement);
            byName.Add(sound.Name, sound);
        }
        var expected = config.GetProperty("attached-trigger")''')
edit(source, '''string? unavailable = portal ? null :''', '''string? unavailable = portal || filling ? null :''')
edit(source, '''NorthbayWaterProcess98 = water''', '''NorthbayWaterProcess98 = water, NorthbayWaterFilling98 = filling''')
edit("NativeIndustrySource83.cs", '''        internal bool NorthbayWaterProcess98 {get;init;}''',
     '''        internal bool NorthbayWaterProcess98 {get;init;}
        internal bool NorthbayWaterFilling98 {get;init;}''')

policies = "IndustryPolicies922.cs"
edit(policies, '''        "forestry" or "MultipleIndustry" or "MultipleIndustryNew"=>false,''',
     '''        "forestry" or "MultipleIndustry" or "MultipleIndustryNew" or "watertank"=>false,''')
edit(policies, '''            "steam_filling_station"=>c.Command==IndustryCommand922.Load&&c.Trigger=="out_load0",''',
     '''            "steam_filling_station" or "watertank"=>c.Command==IndustryCommand922.Load&&c.Trigger=="out_load0",''')
edit(policies, '''        "steam_filling_station" or "MultipleIndustry" or "MultipleIndustryNew" or "forestry"=>"out_track0",''',
     '''        "steam_filling_station" or "MultipleIndustry" or "MultipleIndustryNew" or "forestry" or "watertank"=>"out_track0",''')
edit(policies, '''            case "steam_filling_station":
                side=''', '''            case "watertank":
                return c.Command==IndustryCommand922.Load&&c.Trigger=="out_load0"
                    ? [new("water_out",true,"out_track0",IndustrySide922.Default)] : [];
            case "steam_filling_station":
                side=''')
edit(policies, '''        Processing=false;
        if(!Animating){host.Output(process);host.Finished(process);host.Post("GenericIndustry","ProcessComplete");}''',
     '''        Processing=false;
        if(!Animating)
        {
            host.Output(process);
            host.Finished(process);
            // The retained GenericIndustry derives directly from Industry, not BaseIndustry.
            if(ClassName!="watertank")host.Post("GenericIndustry","ProcessComplete");
        }''')

host = "GslHost.InProcessIndustryLoading83.cs"
edit(host, '''or "steam_filling_station" or "MultipleIndustry";''',
     '''or "steam_filling_station" or "MultipleIndustry" or "watertank";''')
edit(host, '''            if (owner.RuntimeUnavailable98 is { } reason)
                return new(InProcessDriverEffectState83.Failed, reason);''',
     '''            if (owner.RuntimeUnavailable98 is { } reason)
                return new(InProcessDriverEffectState83.Failed, reason);
            if (owner.NorthbayWaterFilling98 && (command.Kuid != "-3:10076" || !manager.Members.Any(NorthbayWaterFilling98.CanFill)))
                return new(InProcessDriverEffectState83.Failed,"This tank loads water into the original Northbay Garratt.");''')

ledger = "NativeIndustryLoading83.cs"
edit(ledger, '''        if(!accepts(car,product)||!products.Queues.Any''',
     '''        var owner=source.Industries.Single(i=>i.RecordOffset==industryOffset);
        var waterProfile=NorthbayWaterFilling98.ValidateReport(owner,car,request.Loading,request.Queue,request.Side);
        if(owner.NorthbayWaterFilling98 && (waterProfile is null || product!=NorthbayWaterFilling98.Water))return false;
        if((waterProfile is null&&!accepts(car,product))||!products.Queues.Any''')
edit(ledger, '''        string profile = highland?.Class ?? profiles.GetValueOrDefault(car.Spec.Traincar) ??''',
     '''        string profile = waterProfile ?? highland?.Class ?? profiles.GetValueOrDefault(car.Spec.Traincar) ??''')
edit(ledger, '''        float delay=!request.Loading&&profile is "Hopper" or "Gondola"?1:0;''',
     '''        float delay=!request.Loading&&profile is "Hopper" or "Gondola"?1:0;
        if(waterProfile is not null)
        {
            var tank=Runtime(industryOffset) ?? throw new InvalidOperationException("Water report lost its animation owner.");
            tank.Frame("default",1);
            tank.Loop("default");
            delay=0.1f;
        }''')
edit(ledger, '''                    if(physical.ProductKuid!=q.Product||!accepts(car,q.Product!))continue;''',
     '''                    if(physical.ProductKuid!=q.Product||(r.Profile!=NorthbayWaterFilling98.Profile&&!accepts(car,q.Product!)))continue;''')
edit(ledger, '''                reports[r.Id]=r with{Stage=3,Due=clock+(scripted?1:0),EarliestFrame=checked(frame+1)};''',
     '''                // The sourced tank and Garratt both inherit EndLoad with zero delay.
                // Their max(EndLoad) sleep is represented by the next-frame release.
                reports[r.Id]=r with{Stage=r.Profile==NorthbayWaterFilling98.Profile?4:3,
                    Due=clock+(scripted?1:0),EarliestFrame=checked(frame+1)};''')
edit(ledger, '''            var car=vehicle(r.Vehicle);
            if(r.Id==0''',
     '''            var car=vehicle(r.Vehicle);
            var owner=source.Industries.SingleOrDefault(i=>i.RecordOffset==r.Industry);
            string? expectedProfile=car is null||owner is null ? null : owner.NorthbayWaterFilling98
                ? NorthbayWaterFilling98.ValidateReport(owner,car,r.Loading,r.QueueName,r.Side)
                : HighlandCallback(car)?.Class ?? profiles.GetValueOrDefault(car.Spec.Traincar);
            if(r.Id==0''')
edit(ledger, '''                (HighlandCallback(car)?.Class ?? profiles.GetValueOrDefault(car.Spec.Traincar)) != r.Profile||
                source.Industries.Any(industry=>industry.RecordOffset==r.Industry&&industry.RuntimeUnavailable98 is not null)||''',
     '''                expectedProfile is null||expectedProfile!=r.Profile||owner is null||owner.RuntimeUnavailable98 is not null||
                r.Profile==NorthbayWaterFilling98.Profile&&(r.Stage==3||r.Following922?.Length!=0)||''')

edit("AssetLoader.cs",
     '''        Snapshot(Contract.SceneryPlacements, placements.Count, "contract scenery placements");''',
     '''        AppendNorthbayWaterFilling98(assetsDir, mapDir, catalogDir, materials, meshes, textures, placements);
        Snapshot(Contract.SceneryPlacements, placements.Count, "contract scenery placements");''')
edit("SceneData.cs", '''    internal Quaternion? NativeSceneryOrientation98 { get; init; }''',
     '''    internal Quaternion? NativeSceneryOrientation98 { get; init; }
    internal int? IndustryRecordOffset98 { get; init; }
    internal string? IndustryBone98 { get; init; }
    internal Matrix4? IndustryIdlePose98 { get; init; }''')
edit("Scene.Industries922.cs", '''        if(industryParts922 is null)''',
     '''        if(assets.Placements[index] is { IndustryRecordOffset98: int offset, IndustryBone98: string bone })
        {
            industryDraws922.Add(new(new(offset,"default",bone,Matrix4.Identity),batch,slot,source,placement));
            return;
        }
        if(industryParts922 is null)''')
edit("Scene.cs", '''            BindIndustryVisual922(assets,i,batch,slot,src,model);''',
     '''            BindIndustryVisual922(assets,i,batch,slot,src,model);
            if (p.IndustryIdlePose98 is { } idle)
            {
                model = idle * model;
                usePrepared = false;
            }''')
edit("TrainzLabWindow.Industries922.cs",
     '''        if(op!="sound"&&op!="sound-initialize")throw new InvalidDataException("Unknown original industry effect operation.");''',
     '''        if(op!="sound"&&op!="sound-initialize")throw new InvalidDataException("Unknown original industry effect operation.");
        if (source.NorthbayWaterFilling98)
            return new{played=op=="sound"?ApplyNorthbayTankSound98(source,payload):0,sourceKuid=source.Kuid};''')
edit("TrainzLabWindow.cs", '''                directHost.InitializeInProcessIndustries83();''',
     '''                directHost.InitializeInProcessIndustries83();
                if (_scene is { } scene && _sim?.IndustrySource83?.Industries.Any(row => row.NorthbayWaterFilling98) == true)
                    scene.IndustryRuntimeProvider922 = directHost.IndustryRuntimeFor922;''')
