"""Bind the eight exact Northbay Log Decks to their stopped-load and process owners."""

add("NorthbayLogDeck98.cs")
edit("NativeIndustrySource83.cs",
    '''        internal bool NorthbayWaterFilling98 {get;init;}''',
    '''        internal bool NorthbayWaterFilling98 {get;init;}
        internal bool NorthbayLogDeck98 {get;init;}''')
edit("NativeIndustrySource83.Northbay98.cs",
    '''        return new(NorthbayIndustrySha98, rows);''',
    '''        if (!portals && rows.Count(row => row.NorthbayLogDeck98) != NorthbayLogDeck98.ActorIds.Length)
            throw new InvalidDataException("Northbay Log Deck source actor population changed.");
        return new(NorthbayIndustrySha98, rows);''')
edit("NativeIndustrySource83.Northbay98.cs",
    '''        string? unavailable = portal || filling ? null : $"Original Northbay {className} script {script} needs its compatible runtime";''',
    '''        bool logDeck = !portal && NorthbayLogDeck98.Bind(id,wireKuid,candidate,className,script,asset,row,config);
        string? unavailable = portal || filling || logDeck ? null : $"Original Northbay {className} script {script} needs its compatible runtime";''')
edit("NativeIndustrySource83.Northbay98.cs",
    '''NorthbayWaterProcess98 = water, NorthbayWaterFilling98 = filling''',
    '''NorthbayWaterProcess98 = water, NorthbayWaterFilling98 = filling, NorthbayLogDeck98 = logDeck''')
edit("GslHost.InProcessIndustry83.cs",
    '''Any(owner => owner.NorthbayWaterProcess98) == true''',
    '''Any(owner => owner.NorthbayWaterProcess98 || owner.NorthbayLogDeck98) == true''')
edit("GslHost.InProcessIndustryLoading83.cs",
    '''foreach(var owner in source.Industries.Where(i=>i.NorthbayWaterProcess98 || i.RuntimeUnavailable98 is null &&''',
    '''foreach(var owner in source.Industries.Where(i=>i.NorthbayWaterProcess98 || i.NorthbayLogDeck98 || i.RuntimeUnavailable98 is null &&''')
edit("GslHost.InProcessIndustryLoading83.cs",
    '''if(ActiveInProcessRestoreContext83 is null && !owner.NorthbayWaterProcess98)''',
    '''if(ActiveInProcessRestoreContext83 is null && !owner.NorthbayWaterProcess98 && !owner.NorthbayLogDeck98)''')
edit("GslHost.InProcessIndustryLoading83.cs",
    '''        else if(loadingRuntimeClass922(industry.ClassName))
        {
            string? trigger=directIndustryTriggers83!.InnerTriggerContaining(command.Industry,identity);if(trigger is null)return;
            bool moving=IndustryPolicies922.SupportsMoving(industry.ClassName,IndustryContext922(command,car,industry,trigger,true));''',
    '''        else if(industry.NorthbayLogDeck98 || loadingRuntimeClass922(industry.ClassName))
        {
            string? trigger=directIndustryTriggers83!.InnerTriggerContaining(command.Industry,identity);if(trigger is null)return;
            bool moving=!industry.NorthbayLogDeck98 &&
                IndustryPolicies922.SupportsMoving(industry.ClassName,IndustryContext922(command,car,industry,trigger,true));''')
edit("GslHost.InProcessIndustryLoading83.cs",
    '''            if(!IndustryPolicies922.SupportsStopped(industry.ClassName,stopped))return;''',
    '''            if(!(industry.NorthbayLogDeck98 ? NorthbayLogDeck98.SupportsStopped(stopped) :
                IndustryPolicies922.SupportsStopped(industry.ClassName,stopped)))return;''')
edit("GslHost.InProcessIndustryLoading83.cs",
    '''            var reports=IndustryPolicies922.Reports(industry.ClassName,stopped,false,runtime.Script.Enabled,runtime.Processes.HasAmount);''',
    '''            var reports=industry.NorthbayLogDeck98 ? NorthbayLogDeck98.Reports(stopped) :
                IndustryPolicies922.Reports(industry.ClassName,stopped,false,runtime.Script.Enabled,runtime.Processes.HasAmount);''')
edit("GslHost.InProcessIndustryLoading83.cs",
    '''        string track=IndustryPolicies922.RelationTrack(owner.ClassName,moving);''',
    '''        string track=owner.NorthbayLogDeck98 ? "" : IndustryPolicies922.RelationTrack(owner.ClassName,moving);''')
edit("GslHost.IndustryMenus99.cs",
    '''        => IndustryDriverDestinations99(owner.ClassName,owner.HasTrack,owner.Config);''',
    '''        => owner.NorthbayLogDeck98
            ? BindIndustryDestinations99(owner.HasTrack,owner.Config,[new("log_pickup",NorthbayLogDeck98.Track)])
            : IndustryDriverDestinations99(owner.ClassName,owner.HasTrack,owner.Config);''')
edit("GslHost.IndustryMenus99.cs",
    '''string className,Func<string,bool> hasTrack,JsonElement config)''',
    '''string className,Func<string,bool> hasTrack,JsonElement config)
        => BindIndustryDestinations99(hasTrack,config,IndustryPolicies922.Destinations(className));

    private static (string Label,string Track)[] BindIndustryDestinations99(Func<string,bool> hasTrack,
        JsonElement config,IndustryDestination922[] destinations)''')
edit("GslHost.IndustryMenus99.cs",
    '''        var destinations=IndustryPolicies922.Destinations(className);
        if(destinations.Length==0)return [];''',
    '''        if(destinations.Length==0)return [];''')

edit("IndustryAnimationClock922.cs",
    '''    internal IndustryAnimationClock922(string assetsDirectory,string kuid,bool northbayWaterProcess)
    {
        this.kuid=kuid;
        originalMeshFrameSeek98=northbayWaterProcess;''',
    '''    internal IndustryAnimationClock922(string assetsDirectory,string kuid,bool northbayWaterProcess)
        : this(assetsDirectory,kuid,northbayWaterProcess,false) {}
    internal IndustryAnimationClock922(string assetsDirectory,string kuid,bool northbayWaterProcess,bool northbayLogDeck)
    {
        this.kuid=kuid;
        originalMeshFrameSeek98=northbayWaterProcess;
        if (northbayLogDeck)
        {
            // The exact static IM has no configured animation slot.
            sha=NorthbayLogDeck98.ConfigSha;
            return;
        }''')
edit("IndustryAnimationClock922.cs",
    '''Script=new(source.ClassName,IsUsaCoalUnloader98(source),source.NorthbayWaterProcess98);''',
    '''Script=new(source.ClassName,IsUsaCoalUnloader98(source),source.NorthbayWaterProcess98,source.NorthbayLogDeck98);''')
edit("IndustryAnimationClock922.cs",
    '''Animations=new(assetsDirectory,source.HighlandPresentationKuid98??source.Kuid,source.NorthbayWaterProcess98);''',
    '''Animations=new(assetsDirectory,source.HighlandPresentationKuid98??source.Kuid,source.NorthbayWaterProcess98,source.NorthbayLogDeck98);''')
edit("IndustryPolicies922.cs",
    '''    internal IndustryScriptState922(string className,bool usaCoalUnloader,bool northbayWater)
    {''',
    '''    internal IndustryScriptState922(string className,bool usaCoalUnloader,bool northbayWater)
        : this(className,usaCoalUnloader,northbayWater,false) {}
    internal IndustryScriptState922(string className,bool usaCoalUnloader,bool northbayWater,bool northbayLogDeck)
    {''')
edit("IndustryPolicies922.cs",
    '''!(northbayWater && className=="watertank"))''',
    '''!(northbayWater && className=="watertank") && !(northbayLogDeck && className==NorthbayLogDeck98.ClassName))''')
edit("IndustryPolicies922.cs",
    '''    private string Process=>IndustryPolicies922.Process(ClassName);''',
    '''    private string Process=>ClassName==NorthbayLogDeck98.ClassName ? NorthbayLogDeck98.Process : IndustryPolicies922.Process(ClassName);''')
edit("IndustryPolicies922.cs",
    '''            case "MultipleIndustry":host.Stop("fuelling_doors");host.Frame("fuelling_doors",0);break;''',
    '''            case "MultipleIndustry":host.Stop("fuelling_doors");host.Frame("fuelling_doors",0);break;
            case NorthbayLogDeck98.ClassName:host.Stop("default");host.Frame("default",875.5f);break;''')
edit("IndustryPolicies922.cs",
    '''        if(ClassName is "lumber_mill" or "CoalMine" or "forestry")
        {host.Frame("default",ClassName=="CoalMine"?2:0);host.Loop("default");Animating=Processing=true;}''',
    '''        if(ClassName==NorthbayLogDeck98.ClassName)
        {host.Frame("default",0);host.Loop("default");Processing=true;}
        if(ClassName is "lumber_mill" or "CoalMine" or "forestry")
        {host.Frame("default",ClassName=="CoalMine"?2:0);host.Loop("default");Animating=Processing=true;}''')
edit("IndustryPolicies922.cs",
    '''        Processing=false;
        if(!Animating)
        {''',
    '''        if(ClassName==NorthbayLogDeck98.ClassName)
        {
            // Industry's inherited callback commits output and finishes. The
            // child's processing field is only assigned by NotifyProcessStarted.
            host.Output(process);host.Finished(process);return;
        }
        Processing=false;
        if(!Animating)
        {''')
edit("IndustryPolicies922.cs",
    '''            bool enabled=minor=="1";if(Enabled==enabled)return;Enabled=enabled;''',
    '''            if(ClassName==NorthbayLogDeck98.ClassName)return;
            bool enabled=minor=="1";if(Enabled==enabled)return;Enabled=enabled;''')
edit("IndustryPolicies922.cs",
    '''            switch(ClassName)
            {
                case "PowerStation":''',
    '''            switch(ClassName)
            {
                case NorthbayLogDeck98.ClassName:
                    host.Post("pfx",start?"+0":"-0");if(start)host.Loop("default");else host.Stop("default");break;
                case "PowerStation":''')
edit("IndustryPolicies922.cs",
    '''            "forestry" or "watertank"=>[],_=>throw''',
    '''            "forestry" or "watertank" or NorthbayLogDeck98.ClassName=>[],_=>throw''')
edit("NativeIndustryLoading83.cs",
    '''    {public Dictionary<int,IndustryRuntime922.Saved>? Runtime922 {get;init;}}''',
    '''    {
        public Dictionary<int,IndustryRuntime922.Saved>? Runtime922 {get;init;}
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public bool? NorthbayLogDeckRuntime98 {get;init;}
    }''')
edit("NativeIndustryLoading83.cs",
    '''    {Runtime922=runtimes922.Count==0?null:runtimes922.ToDictionary(p=>p.Key,p=>p.Value.Capture())};''',
    '''    {
        Runtime922=runtimes922.Count==0?null:runtimes922.ToDictionary(p=>p.Key,p=>p.Value.Capture()),
        NorthbayLogDeckRuntime98=source.Industries.Any(owner=>owner.NorthbayLogDeck98 && runtimes922.ContainsKey(owner.RecordOffset)) ? true : null
    };''')
edit("NativeIndustryLoading83.cs",
    '''        if (saved.Runtime922?.Keys.Any(k=>!runtimes922.ContainsKey(k)) == true ||''',
    '''        var logDecks = source.Industries.Where(owner=>owner.NorthbayLogDeck98 && runtimes922.ContainsKey(owner.RecordOffset)).ToArray();
        bool legacyLogDeck = saved.NorthbayLogDeckRuntime98 is null && logDecks.All(owner=>
            saved.Runtime922?.ContainsKey(owner.RecordOffset)!=true && saved.Reports.All(report=>report.Industry!=owner.RecordOffset) &&
            NorthbayLogDeck98.Queues.All(queue=>candidate[(owner.RecordOffset,queue)].Quantity==0));
        if (saved.NorthbayLogDeckRuntime98 is false || saved.NorthbayLogDeckRuntime98 is true && logDecks.Length==0)
            throw new InvalidDataException("Saved Northbay Log Deck runtime has a foreign source owner.");
        if (saved.Runtime922?.Keys.Any(k=>!runtimes922.ContainsKey(k)) == true ||''')
edit("NativeIndustryLoading83.cs",
    '''                !(owner.NorthbayWaterProcess98 && saved.Runtime922 is null &&''',
    '''                !(owner.NorthbayLogDeck98 && legacyLogDeck) &&
                !(owner.NorthbayWaterProcess98 && saved.Runtime922 is null &&''')
edit("NativeIndustryLoading83.cs",
    '''                !candidate.ContainsKey((r.Industry,r.QueueName)))''',
    '''                owner.NorthbayLogDeck98 && (!NorthbayLogDeck98.IsReport(r.QueueName,r.Loading,r.Side) ||
                    r.Following922 is null || !r.Following922.Select(row=>row.Queue).SequenceEqual(
                        NorthbayLogDeck98.Queues.Skip(Array.IndexOf(NorthbayLogDeck98.Queues,r.QueueName)+1)) ||
                    r.Following922.Any(row=>!NorthbayLogDeck98.IsReport(row.Queue,row.Loading,row.Side)||
                        row.Track!=NorthbayLogDeck98.Track||row.ParticleOn is not null||row.ParticleOff is not null)) ||
                !candidate.ContainsKey((r.Industry,r.QueueName)))''')
