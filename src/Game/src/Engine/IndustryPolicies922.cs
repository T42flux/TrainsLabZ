namespace TrainzLab.Engine;

internal enum IndustryCommand922 { None, Load, Unload }
internal enum IndustrySide922 { Default, Left, Right }
internal readonly record struct IndustryVehicleContext922(IndustryCommand922 Command,string Trigger,
    int Relation,bool FacingRelativeToTrain,bool DirectionRelativeToTrain,bool Stopped,float Speed);
internal sealed record IndustryTransfer922(string Queue,bool Loading,string Track,IndustrySide922 Side,
    string? ParticleOn=null,string? ParticleOff=null);
internal sealed record IndustryDestination922(string StringKey,string Track);

/// <summary>Direct C# ports of the selected assets' original GS predicates and
/// report construction. Facing and direction are deliberately distinct inputs;
/// the classic MultipleIndustry uses GetDirectionRelativeToTrain, unlike Coal/
/// Pulp and the newer MultipleIndustryNew. No script interpreter is involved.</summary>
internal static class IndustryPolicies922
{
    internal static readonly string[] ClassicQueues=["crude_oil_q","diesel_q","petrol_q","coal_q",
        "20ft_cont_q","40ft_cont_q","gen_goods_q","logs_q","lumber_q","woodchips_q","water_q","av_in_q"];
    internal static bool HasSourcePolicy(string cls)=>cls is "PulpMill" or "lumber_mill" or "forestry" or
        "steam_filling_station" or "CoalMine" or "MultipleIndustry" or "PowerStation" or "MultipleIndustryNew";
    internal static string Process(string cls)=>cls switch
    {
        "PulpMill"=>"pulpmill_consumer","lumber_mill"=>"logs_consumer","forestry"=>"tree_lopping",
        "steam_filling_station" or "watertank"=>"water_gathering","CoalMine" or "PowerStation"=>"coal_consumer",
        "MultipleIndustry"=>"multi_consumer_producer",
        _=>throw new InvalidDataException("No source process policy for "+cls)
    };
    private static bool IsOne(string value,params string[] names)=>names.Contains(value,StringComparer.Ordinal);
    private static int Oriented(IndustryVehicleContext922 c,bool useDirection)
        =>(useDirection?c.DirectionRelativeToTrain:c.FacingRelativeToTrain)?c.Relation:-c.Relation;
    internal static bool SupportsMoving(string cls,IndustryVehicleContext922 c)=>cls switch
    {
        "PowerStation"=>c.Command==IndustryCommand922.Unload,
        "PulpMill"=>c.Command==IndustryCommand922.Unload&&c.Trigger=="woodchips_in",
        "lumber_mill"=>c.Command==IndustryCommand922.Load&&c.Trigger=="woodchips_t",
        "CoalMine"=>c.Command==IndustryCommand922.Load&&IsOne(c.Trigger,"out_load0","out_load1","out_load2","out_load3"),
        "steam_filling_station"=>c.Command==IndustryCommand922.Unload&&c.Trigger=="in_load0",
        "forestry" or "MultipleIndustry" or "MultipleIndustryNew" or "watertank"=>false,
        _=>throw new InvalidDataException("No moving-load source policy for "+cls)
    };
    internal static bool SupportsStopped(string cls,IndustryVehicleContext922 c)
    {
        if(c.Relation is <-1 or >1)throw new InvalidDataException("Invalid original vehicle/track relation.");
        int facing=Oriented(c,false),direction=Oriented(c,true);
        return cls switch
        {
            "PulpMill"=>c.Command==IndustryCommand922.Load&&
                (facing==-1&&c.Trigger=="goods_out_t0"||facing==1&&c.Trigger=="goods_out_t3"||
                 c.Stopped&&IsOne(c.Trigger,"goods_out_t0","goods_out_t1","goods_out_t2","goods_out_t3")),
            "CoalMine"=>c.Command==IndustryCommand922.Unload&&
                (facing==-1&&c.Trigger=="in_load0"||facing==1&&c.Trigger=="in_load3"||
                 c.Stopped&&IsOne(c.Trigger,"in_load0","in_load1","in_load2","in_load3")),
            "lumber_mill"=>c.Command==IndustryCommand922.Load&&c.Trigger=="lumber_t"||
                c.Command==IndustryCommand922.Unload&&c.Trigger=="logs_t",
            "forestry"=>c.Command==IndustryCommand922.Load&&c.Trigger=="out_load0",
            "steam_filling_station" or "watertank"=>c.Command==IndustryCommand922.Load&&c.Trigger=="out_load0",
            "MultipleIndustry"=>direction==-1&&c.Trigger=="trig3"||direction==1&&c.Trigger=="trig0"||
                c.Stopped&&IsOne(c.Trigger,"trig0","trig1","trig2","trig3"),
            "MultipleIndustryNew"=>GeneratedIndustryStopPolicy83.Evaluate(c.FacingRelativeToTrain,c.Relation,c.Trigger,c.Stopped),
            "PowerStation"=>false,
            _=>throw new InvalidDataException("No stopped-load source policy for "+cls)
        };
    }
    internal static string RelationTrack(string cls,bool moving)=>cls switch
    {
        "PulpMill"=>moving?"in_track":"out_track","CoalMine"=>moving?"":"in_track0",
        "steam_filling_station" or "MultipleIndustry" or "MultipleIndustryNew" or "forestry" or "watertank"=>"out_track0",
        "PowerStation"=>"in_track","lumber_mill"=>"",
        _=>throw new InvalidDataException("No original relation-track policy for "+cls)
    };
    internal static IndustryTransfer922[] Reports(string cls,IndustryVehicleContext922 c,bool moving,
        bool scriptletEnabled,Func<string,bool,bool>? processHasProduct=null)
    {
        if(moving)
        {
            if(!SupportsMoving(cls,c)||!(c.Speed>-5f&&c.Speed<5f))return [];
            return cls switch
            {
                "PowerStation"=>[new("coal_in",false,"in_track",IndustrySide922.Default)],
                "PulpMill"=>[new("woodchips_q",false,"in_track",IndustrySide922.Default)],
                "steam_filling_station"=>[new("coal_in_out",false,"in_track0",IndustrySide922.Default)],
                "lumber_mill" when scriptletEnabled=>[new("woodchips_q",true,"woodchips_depot",IndustrySide922.Default,"+1+2","-1-2")],
                "lumber_mill"=>[],
                "CoalMine"=>[new("coal_out",true,"out_track"+c.Trigger[^1],IndustrySide922.Default,
                    "+"+(c.Trigger[^1]-'0'+2),"-"+(c.Trigger[^1]-'0'+2))],
                _=>throw new InvalidDataException("Missing original moving report body for "+cls)
            };
        }
        // This is PerformStoppedLoad, reached only after the separate source
        // predicate/stop controller has completed. Do not re-evaluate approach
        // facing here: that would change an already accepted source callback.
        IndustrySide922 side=c.Relation==1?IndustrySide922.Left:c.Relation==-1?IndustrySide922.Right:IndustrySide922.Default;
        switch(cls)
        {
            case "PulpMill":return IsOne(c.Trigger,"goods_out_t0","goods_out_t1","goods_out_t2","goods_out_t3")?
                [new("gen_goods_q",true,"out_track",IndustrySide922.Default)]:[];
            case "CoalMine":return [new("diesel_in",false,"in_track0",side)];
            case "forestry":return [new("logs_out",true,"out_track0",IndustrySide922.Default)];
            case "lumber_mill":return c.Trigger=="lumber_t"?[new("lumber_q",true,"lumber_depot",IndustrySide922.Default)]:
                c.Trigger=="logs_t"?[new("logs_q",false,"log_depot",IndustrySide922.Default)]:[];
            case "watertank":
                return c.Command==IndustryCommand922.Load&&c.Trigger=="out_load0"
                    ? [new("water_out",true,"out_track0",IndustrySide922.Default)] : [];
            case "steam_filling_station":
                side=c.Relation==1?IndustrySide922.Right:c.Relation==-1?IndustrySide922.Left:IndustrySide922.Default;
                return [new("coal_in_out",true,"out_track0",side),new("water_out",true,"out_track0",side)];
            case "MultipleIndustry":
                if(!IsOne(c.Trigger,"trig0","trig1","trig2","trig3")||c.Command==IndustryCommand922.None)return [];
                if(processHasProduct is null)throw new InvalidOperationException("Classic multi-industry report requires the actual source recipe/product direction.");
                bool loading=c.Command==IndustryCommand922.Load;
                return ClassicQueues.Where(q=>processHasProduct(q,loading)).Select(q=>new IndustryTransfer922(q,loading,"out_track0",side)).ToArray();
            case "MultipleIndustryNew":return []; // Installed empty IPIC: preserved existing typed path.
            default:throw new InvalidDataException("No stopped report source body for "+cls);
        }
    }
    internal static IndustryDestination922[] Destinations(string cls) => DestinationsOrNull(cls) ??
        throw new InvalidDataException("No original industry destination policy for " + cls);

    internal static IndustryDestination922[]? DestinationsOrNull(string cls) => cls switch
    {
        "PulpMill"=>[new("pulpmill_goodsPickup","out_track"),new("pulpmill_woodchipDropoff","in_track")],
        "lumber_mill"=>[new("lumber_logDropoff","Log_Depot"),new("lumber_woodchipsPickup","Woodchips_Depot"),new("lumber_lumberPickup","Lumber_Depot")],
        "forestry"=>[new("forestry_logPickup","out_track0")],
        "steam_filling_station"=>[new("steamFill_waterCoalPickup","out_track0"),new("steamFill_coalDropoff","in_track0")],
        "watertank"=>[new("steamFill_waterCoalPickup","out_track0")],
        "CoalMine"=>[new("coalmine_loadBay1","out_track0"),new("coalmine_loadBay2","out_track1"),new("coalmine_loadBay3","out_track2"),new("coalmine_loadBay4","out_track3"),new("coalmine_dieselUnload","in_track0")],
        "MultipleIndustry" or "MultipleIndustryNew"=>[new("multi_pickupdropoff","out_track0")],
        "PowerStation"=>[new("power_coalDropoff","in_track")],"PortalTunnel"=>[],
        _ => null
    };
}

/// <summary>Actual effects required by the source class callbacks. The owning
/// world supplies queue/process/animation/router operations; tests use a recorded
/// host to independently verify ordering and event guards.</summary>
internal interface IIndustryEffects922
{
    bool Input(string process);
    void Started(string process);void Output(string process);void Finished(string process);void Cancelled(string process);
    void Enable(string process,bool enabled);void Frame(string mesh,float frame);void Loop(string mesh);void Stop(string mesh);
    void Particles(string message);void Post(string major,string minor);void ReplayStopped();void Reenter();
}

internal sealed class IndustryScriptState922
{
    internal sealed record Saved(string ClassName,bool Enabled,bool Animating,bool Processing,bool WaitingForOutput,
        Dictionary<string,int> WaybillRemaining,uint[] StoppedVehicles);
    internal string ClassName {get;}
    internal bool Enabled {get;private set;}=true;
    internal bool Animating {get;private set;}
    internal bool Processing {get;private set;}
    internal bool WaitingForOutput {get;private set;}
    private readonly Dictionary<string,int> waybills=new(StringComparer.Ordinal);
    private readonly HashSet<uint> stopped=[];
    private readonly bool usaCoalUnloader98;
    internal IndustryScriptState922(string className,bool usaCoalUnloader = false)
        : this(className,usaCoalUnloader,false) {}
    internal IndustryScriptState922(string className,bool usaCoalUnloader,bool northbayWater)
        : this(className,usaCoalUnloader,northbayWater,false) {}
    internal IndustryScriptState922(string className,bool usaCoalUnloader,bool northbayWater,bool northbayLogDeck)
    {
        usaCoalUnloader98 = usaCoalUnloader;
        if((!IndustryPolicies922.HasSourcePolicy(className) && !(northbayWater && className=="watertank") && !(northbayLogDeck && className==NorthbayLogDeck98.ClassName))||className=="MultipleIndustryNew")throw new InvalidDataException("No original industry script state for "+className);
        ClassName=className;
    }
    private string Process=>ClassName==NorthbayLogDeck98.ClassName ? NorthbayLogDeck98.Process : IndustryPolicies922.Process(ClassName);
    internal void Initialize(IIndustryEffects922 host)
    {
        switch(ClassName)
        {
            case "PulpMill":host.Frame("default",0);host.Loop("default");break;
            case "lumber_mill":host.Stop("default");host.Frame("default",999);break;
            case "forestry":host.Enable(Process,true);host.Loop("default");Animating=Processing=true;break;
            case "MultipleIndustry":host.Stop("fuelling_doors");host.Frame("fuelling_doors",0);break;
            case NorthbayLogDeck98.ClassName:host.Stop("default");host.Frame("default",875.5f);break;
        }
    }
    internal void NotifyStarted(string process,IIndustryEffects922 host)
    {
        if(process!=Process)throw new InvalidDataException("Original callback names a foreign process.");
        if(ClassName is "lumber_mill" or "CoalMine" or "forestry"&&!Enabled)return;
        if(!host.Input(process)){host.Cancelled(process);if(ClassName=="forestry")Processing=false;return;}
        if(ClassName==NorthbayLogDeck98.ClassName)
        {host.Frame("default",0);host.Loop("default");Processing=true;}
        if(ClassName is "lumber_mill" or "CoalMine" or "forestry")
        {host.Frame("default",ClassName=="CoalMine"?2:0);host.Loop("default");Animating=Processing=true;}
        host.Started(process);
    }
    internal void NotifyFinished(string process,IIndustryEffects922 host)
    {
        if(process!=Process)throw new InvalidDataException("Original callback names a foreign process.");
        if(ClassName=="CoalMine"&&!Enabled)return;
        if(ClassName=="forestry")
        {
            if(Animating){WaitingForOutput=true;return;}
            host.Output(process);host.Finished(process);host.Post("GenericIndustry","ProcessComplete");host.ReplayStopped();return;
        }
        if(ClassName==NorthbayLogDeck98.ClassName)
        {
            // Industry's inherited callback commits output and finishes. The
            // child's processing field is only assigned by NotifyProcessStarted.
            host.Output(process);host.Finished(process);return;
        }
        Processing=false;
        if(!Animating)
        {
            host.Output(process);
            host.Finished(process);
            // The retained GenericIndustry derives directly from Industry, not BaseIndustry.
            if(ClassName!="watertank")host.Post("GenericIndustry","ProcessComplete");
        }
    }
    internal void Message(string major,string minor,IIndustryEffects922 host)
    {
        if(major=="Scriptlet-Enabled"&&minor is "0" or "1")
        {
            if(ClassName==NorthbayLogDeck98.ClassName)return;
            bool enabled=minor=="1";if(Enabled==enabled)return;Enabled=enabled;
            if(ClassName=="forestry")
            {
                if(enabled){host.Enable(Process,true);host.Loop("default");}
                else{Processing=Animating=false;host.Stop("default");host.Enable(Process,false);}
            }
            else host.Enable(Process,enabled);
            return;
        }
        if(major is "Process-Start" or "Process-Stop"&&minor==Process)
        {
            bool start=major=="Process-Start";
            switch(ClassName)
            {
                case NorthbayLogDeck98.ClassName:
                    host.Post("pfx",start?"+0":"-0");if(start)host.Loop("default");else host.Stop("default");break;
                case "PowerStation":
                    if (!usaCoalUnloader98) Enabled=start;
                    host.Particles(start?"+0+1+2+3+4+5+6":"-0-1-2-3-4-5-6");
                    break;
                case "PulpMill":case "lumber_mill":host.Particles(start?"+0":"-0");if(start)host.Loop("default");else host.Stop("default");break;
                case "CoalMine":host.Particles(start?"+0+1":"-0-1");if(start){if(Animating)host.Loop("default");}else host.Stop("default");break;
                case "forestry" when start:Processing=true;if(!Animating)host.Loop("default");Animating=true;break;
            }
            return;
        }
        if(major!="Animation-Event")return;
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
        if(ClassName is "lumber_mill" or "CoalMine"&&minor=="animstop")
        {
            host.Stop("default");host.Frame("default",ClassName=="CoalMine"?2:999.5f);
            if(Animating){Animating=false;if(!Processing){host.Output(Process);host.Finished(Process);if(ClassName=="lumber_mill"){host.Post("GenericIndustry","ProcessComplete");host.Reenter();}}}
        }
        else if(ClassName=="forestry")
        {
            if(minor=="longdrop"&&WaitingForOutput)host.Output(Process);
            if(minor=="animfin")
            {
                if(WaitingForOutput){WaitingForOutput=false;host.Finished(Process);host.Post("GenericIndustry","ProcessComplete");host.ReplayStopped();}
                host.Stop("default");Animating=false;
            }
        }
    }
    internal void MonitorStopped(uint vehicle){if(vehicle==0)throw new InvalidDataException("Stopped industry vehicle has no identity.");stopped.Add(vehicle);}
    internal void StopMonitoring(IEnumerable<uint> vehicles){foreach(uint id in vehicles)stopped.Remove(id);}
    internal IReadOnlyCollection<uint> StoppedVehicles=>stopped;
    internal int Remaining(string queue)=>waybills.GetValueOrDefault(queue);
    internal void NoteUnloaded(string queue,uint amount){if(Remaining(queue)>0)waybills[queue]=unchecked(Remaining(queue)-(int)amount);}
    internal (string Queue,int Amount)[] Requirements(Func<string,uint> quantity,Func<string,bool> consumes)
    {
        (string Queue,int Threshold,int Amount,int StartThreshold,string? OtherZero)[] rules=ClassName switch
        {
            "PulpMill"=>[("woodchips_q",60500,242000,10,null)],"lumber_mill"=>[("logs_q",10,25,10,null)],
            "CoalMine"=>[("diesel_in",77600,232800,77600,null)],"steam_filling_station"=>[("coal_in_out",30000,150000,30000,null)],
            "PowerStation"=>[("coal_in",162900,651600,162900,null)],
            "MultipleIndustry"=>[("20ft_cont_q",30,30,30,null),("40ft_cont_q",30,30,30,null),("gen_goods_q",15,40,15,null),
                ("logs_q",25,50,25,null),("lumber_q",40,30,40,null),("coal_q",271500,814500,271500,null),
                ("woodchips_q",181500,544500,181500,null),("crude_oil_q",27500,543000,27500,null),
                ("diesel_q",232800,776000,232800,null),("petrol_q",77600,116400,77600,null),
                // Original VAUGHAN edit checks petrolWBRemain for this water row.
                ("water_q",77600,116400,77600,"petrol_q"),("av_in_q",145000,465600,145000,null)],
            "forestry" or "watertank" or NorthbayLogDeck98.ClassName=>[],_=>throw new InvalidDataException("No original waybill source for "+ClassName)
        };
        var result=new List<(string,int)>();
        foreach(var r in rules)
        {
            if(ClassName=="MultipleIndustry"&&!consumes(r.Queue))continue;
            uint count=quantity(r.Queue);if(count>=r.Threshold&&Remaining(r.Queue)<=0)continue;
            if(count<r.StartThreshold&&Remaining(r.OtherZero??r.Queue)==0)waybills[r.Queue]=r.Amount;
            result.Add((r.Queue,r.Amount));
        }
        return result.ToArray();
    }
    internal Saved Capture()=>new(ClassName,Enabled,Animating,Processing,WaitingForOutput,new(waybills),stopped.ToArray());
    internal void Restore(Saved saved)
    {
        if(saved is null||saved.ClassName!=ClassName||saved.WaybillRemaining is null||saved.StoppedVehicles is null||
            saved.StoppedVehicles.Any(v=>v==0)||saved.StoppedVehicles.Distinct().Count()!=saved.StoppedVehicles.Length||
            saved.WaybillRemaining.Keys.Any(k=>string.IsNullOrWhiteSpace(k)))throw new InvalidDataException("Foreign original industry script checkpoint.");
        Enabled=saved.Enabled;Animating=saved.Animating;Processing=saved.Processing;WaitingForOutput=saved.WaitingForOutput;
        waybills.Clear();foreach(var row in saved.WaybillRemaining)waybills.Add(row.Key,row.Value);stopped.Clear();stopped.UnionWith(saved.StoppedVehicles);
    }
}
