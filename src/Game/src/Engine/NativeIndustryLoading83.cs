using System.Security.Cryptography;
using System.Text.Json;

namespace TrainzLab.Engine;

/// <summary>Typed original Vehicle.Load/UnloadProduct report continuations.
/// ProductQueue30be68 filters and transfers real per-car inventory quantities;
/// the original callbacks retain their delays, sound and door/PFX requests.</summary>
internal sealed class NativeIndustryLoading83
{
    internal sealed record Effect(uint Vehicle,string Operation,string Name,bool Enabled=false);
    internal sealed record Report(ulong Id,int Industry,uint Vehicle,bool Loading,uint Requested,uint Transferred,
        int Stage,float Due,int EarliestFrame,string Profile)
    {
        public string QueueName {get;init;}="coal_in";
        public IndustrySide922 Side {get;init;}
        public IndustryTransfer922[] Following922 {get;init;}=[];
    }
    internal sealed record QueueState(int Industry,string Name,string? Product,uint Capacity,uint Quantity);
    internal sealed record Saved(string SourceSha256,string CallbacksSha256,ulong Next,QueueState[] Queues,Report[] Reports,
        uint[] LoadedThisStop,uint[] UnloadedThisStop)
    {
        public Dictionary<int,IndustryRuntime922.Saved>? Runtime922 {get;init;}
        [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public bool? NorthbayLogDeckRuntime98 {get;init;}
    }
    private readonly NativeIndustrySource83 source;
    private readonly Dictionary<string,string> profiles;
    private readonly string? mapDirectory98;
    private HighlandFreightCallbacks98? highlandCallbacks98;
    private readonly string callbacksSha;
    private readonly Func<uint,TrainVehicle?> vehicle;
    private readonly Func<TrainVehicle,string,bool> accepts;
    private readonly Action<Effect> effect;
    private readonly Action<uint,uint,string,string> post;
    private readonly Dictionary<(int Industry,string Queue),QueueState> queues=[];
    private readonly Dictionary<ulong,Report> reports=[];
    private readonly Dictionary<int,IndustryRuntime922> runtimes922=[];
    private HashSet<uint> loaded=[],unloaded=[];
    private ulong next;
    internal event Action<Report>? Finished;
    internal IReadOnlyCollection<Report> Reports=>reports.Values;
    internal IndustryRuntime922? Runtime(int offset)=>runtimes922.GetValueOrDefault(offset);
    internal void BindRuntime922(int offset,string assetsDirectory,Action<IndustryRuntime922.Effect> effect,Action replay,Action reenter,bool initialize)
    {
        var owner=source.Industries.Single(i=>i.RecordOffset==offset);
        if(runtimes922.ContainsKey(offset))throw new InvalidOperationException("Original industry runtime already bound.");
        runtimes922.Add(offset,new(owner,assetsDirectory,q=>QueueQuantity(offset,q),q=>QueueCapacity922(offset,q),(q,n)=>WriteQueue922(offset,q,n),effect,replay,reenter,initialize));
    }
    internal void TickIndustry922(int offset,double clock,int frame)=>Runtime(offset)?.Tick(clock,frame);
    internal NativeIndustryLoading83(NativeIndustrySource83 source,string catalogDirectory,Func<uint,TrainVehicle?> vehicle,
        Func<TrainVehicle,string,bool> accepts,Action<Effect> effect,Action<uint,uint,string,string> post,
        string? mapDirectory98 = null)
    {
        this.source=source;this.vehicle=vehicle;this.accepts=accepts;this.effect=effect;this.post=post;
        this.mapDirectory98 = mapDirectory98;
        byte[] bytes=File.ReadAllBytes(Path.Combine(catalogDirectory,"industry-vehicle-callbacks83.json"));
        callbacksSha=Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
        if(callbacksSha!="c3948a4f41ec956d087c073629af8a2b3406b4d5d13f68da8f23f060afc0e83a")
            throw new InvalidDataException("Original vehicle loading callback source changed.");
        using var catalog=JsonDocument.Parse(bytes);
        if(catalog.RootElement.GetProperty("schema").GetString()!="original-industry-vehicle-callbacks83/1")throw new InvalidDataException("Unknown vehicle loading callback source.");
        profiles=catalog.RootElement.GetProperty("vehicles").EnumerateArray().ToDictionary(r=>r.GetProperty("kuid").GetString()!,r=>r.GetProperty("profile").GetString()!,StringComparer.Ordinal);
        foreach(var industry in source.Industries)
            foreach(var q in industry.Config.GetProperty("queues").EnumerateObject())
            {
                uint capacity=checked((uint)Number(q.Value,"size"));
                string? product=q.Value.TryGetProperty("product-kuid",out var k)?k.ValueKind==JsonValueKind.Object?k.GetProperty("kuid").GetString():k.GetString():null;
                uint initial=checked((uint)Number(q.Value,"initial-count"));
                // Original IPIC.SetProperties resets this product's initial amount.
                int count=Number(industry.Properties,"baseindustry.ipiccollectionsize");
                for(int i=0;i<count;i++)
                {
                    var ipic=industry.Properties.GetProperty("baseindustry.ipiccollection"+i);
                    int queueCount=Number(ipic,"queues.size");
                    for(int qi=0;qi<queueCount;qi++)
                    {
                        var placed=ipic.GetProperty("queues"+qi);
                        if(placed.GetProperty("queue.queuename").GetString()==q.Name)
                        {capacity=checked((uint)Number(placed,"queue.queuesize"));initial=checked((uint)Number(placed,"queue.initialamount"));}
                    }
                }
                if(initial>capacity)throw new InvalidDataException("Original industrial quantity exceeds its placed capacity.");
                queues.Add((industry.RecordOffset,q.Name),new(industry.RecordOffset,q.Name,product,capacity,initial));
            }
    }
    private static int Number(JsonElement o,string key)
        =>!o.TryGetProperty(key,out var v)?0:v.ValueKind==JsonValueKind.Array?v[0].GetInt32():v.GetInt32();
    internal uint QueueQuantity(int industry,string name)=>queues[(industry,name)].Quantity;
    internal string? WaybillProduct98(int industry,string name)=>queues[(industry,name)].Product;
    internal uint QueueCapacity922(int industry,string name)=>queues[(industry,name)].Capacity;
    internal void WriteQueue922(int industry,string name,uint value)
    {
        var row=queues[(industry,name)];if(value>row.Capacity)throw new InvalidDataException("Original industrial quantity exceeds capacity.");
        queues[(industry,name)]=row with{Quantity=value};
    }
    private uint QueueSpace922(int industry,string name)
    {
        var q=queues[(industry,name)];uint space=q.Capacity-q.Quantity,reserved=Runtime(industry)?.Processes.ReservedOutput(name)??0;
        return reserved>=space?0:space-reserved;
    }
    internal bool IsBusy(uint car)=>reports.Values.Any(r=>r.Vehicle==car);
    internal bool HasLoaded(uint car)=>loaded.Contains(car);
    internal bool HasUnloaded(uint car)=>unloaded.Contains(car);
    internal void ResetStop(uint car){loaded.Remove(car);unloaded.Remove(car);}
    internal bool Start(int industryOffset,uint carId,bool loading,float clock,int frame)
    {
        if(IsBusy(carId))return false;
        var owner=source.Industries.Single(i=>i.RecordOffset==industryOffset);
        // Installed MultipleIndustryNew has zero IPIC products/tracks. Its source
        // callback does not manufacture a transfer from empty queue definitions.
        if(owner.ClassName!="PowerStation"||loading)return false;
        return StartReport922(industryOffset,carId,new("coal_in",false,"in_track",IndustrySide922.Default),clock,frame);
    }
    private HighlandFreightCallbacks98.Callback? HighlandCallback(TrainVehicle car)
    {
        if (!HighlandFreightCallbacks98.Owns(car)) return null;
        var source = highlandCallbacks98 ??= HighlandFreightCallbacks98.Read(
            mapDirectory98 ?? throw new InvalidDataException("Steaming Chips freight callback has no original route directory."));
        return source.Callbacks[car.Spec.Traincar];
    }

    internal bool StartReport922(int industryOffset,uint carId,IndustryTransfer922 request,float clock,int frame)
    {
        if(IsBusy(carId))return false;
        var car=vehicle(carId)??throw new InvalidDataException("Loading report vehicle was retired.");
        if(car.NativeIdentity!=carId||car.Dynamics?.Products is not{}products)throw new InvalidDataException("Loading report has no canonical physical product inventory.");
        var queue=queues[(industryOffset,request.Queue)];string product=queue.Product??throw new InvalidDataException("Industry queue lost source product identity.");
        var owner=source.Industries.Single(i=>i.RecordOffset==industryOffset);
        var waterProfile=NorthbayWaterFilling98.ValidateReport(owner,car,request.Loading,request.Queue,request.Side);
        if(owner.NorthbayWaterFilling98 && (waterProfile is null || product!=NorthbayWaterFilling98.Water))return false;
        if((waterProfile is null&&!accepts(car,product))||!products.Queues.Any(q=>q.ProductKuid==product&&(request.Loading?q.Quantity<q.Capacity:q.Quantity>0)))return false;
        var highland = HighlandCallback(car);
        string profile = waterProfile ?? highland?.Class ?? profiles.GetValueOrDefault(car.Spec.Traincar) ??
            throw new InvalidDataException("Vehicle has no original loading callback source: " + car.Spec.Traincar);
        uint requested=request.Loading?queue.Quantity:QueueSpace922(industryOffset,queue.Name);
        if(requested==0)return false;
        float delay=!request.Loading&&profile is "Hopper" or "Gondola"?1:0;
        if(waterProfile is not null)
        {
            var tank=Runtime(industryOffset) ?? throw new InvalidOperationException("Water report lost its animation owner.");
            tank.Frame("default",1);
            tank.Loop("default");
            delay=0.1f;
        }
        if(!request.Loading&&profile=="Hopper")
        {effect(new(carId,"animation","left-door",true));post(carId,carId,"pfx","+0+1");effect(new(carId,"animation","right-door",true));post(carId,carId,"pfx","+2+3");}
        if (request.Loading && highland is not null) effect(new(carId, "sound", "coal_load1.wav"));
        if(!request.Loading&&profile is "Hopper" or "Gondola")effect(new(carId,"sound","coal_dump1.wav"));
        ulong id=checked(++next);reports.Add(id,new(id,industryOffset,carId,request.Loading,requested,0,1,clock+delay,checked(frame+1),profile){QueueName=request.Queue,Side=request.Side});return true;
    }
    internal bool StartReports922(int industry,uint car,IndustryTransfer922[] requests,float clock,int frame)
    {
        for(int i=0;i<requests.Length;i++)
            if(StartReport922(industry,car,requests[i],clock,frame))
            {var report=reports.Values.Single(r=>r.Vehicle==car);reports[report.Id]=report with{Following922=requests[(i+1)..]};return true;}
        return false;
    }
    internal void Tick(float clock,int frame)
    {
        foreach(var initial in reports.Values.ToArray())
        {
            var r=initial;if(clock<r.Due||frame<r.EarliestFrame)continue;
            var car=vehicle(r.Vehicle);
            if(car is null){reports.Remove(r.Id);Finished?.Invoke(r);continue;}
            if(car.NativeIdentity!=r.Vehicle||car.Dynamics?.Products is not{}inventory)throw new InvalidDataException("Original report physical identity changed.");
            if(r.Stage==1)
            {
                var q=queues[(r.Industry,r.QueueName)];uint total=0,remaining=Math.Min(r.Requested,r.Loading?q.Quantity:QueueSpace922(r.Industry,q.Name));
                foreach(var physical in inventory.Queues)
                {
                    if(physical.ProductKuid!=q.Product||(r.Profile!=NorthbayWaterFilling98.Profile&&!accepts(car,q.Product!)))continue;
                    if(physical.Quantity>physical.Capacity)throw new InvalidDataException("Vehicle product quantity exceeds its physical capacity.");
                    uint take=Math.Min(r.Loading?physical.Capacity-physical.Quantity:physical.Quantity,remaining);
                    physical.Quantity=r.Loading?checked(physical.Quantity+take):physical.Quantity-take;remaining-=take;total=checked(total+take);
                }
                queues[(r.Industry,q.Name)]=q with{Quantity=r.Loading?q.Quantity-total:checked(q.Quantity+total)};
                reports[r.Id]=r with{Transferred=total,Stage=2,Due=clock+1,EarliestFrame=checked(frame+1)};
            }
            else if(r.Stage==2)
            {
                // Original Gondola/Hopper.EndUnload sleeps1 before its body,
                // then returns1 for Vehicle's final max(callback) sleep.
                bool scripted=!r.Loading&&r.Profile is "Hopper" or "Gondola";
                // The sourced tank and Garratt both inherit EndLoad with zero delay.
                // Their max(EndLoad) sleep is represented by the next-frame release.
                reports[r.Id]=r with{Stage=r.Profile==NorthbayWaterFilling98.Profile?4:3,
                    Due=clock+(scripted?1:0),EarliestFrame=checked(frame+1)};
            }
            else if(r.Stage==3)
            {
                if(!r.Loading&&r.Profile=="Hopper")
                {effect(new(r.Vehicle,"animation","left-door",false));post(r.Vehicle,r.Vehicle,"pfx","-0-1");effect(new(r.Vehicle,"animation","right-door",false));post(r.Vehicle,r.Vehicle,"pfx","-2-3");}
                reports[r.Id]=r with{Stage=4,Due=clock+(!r.Loading&&r.Profile is "Hopper" or "Gondola"?1:0),EarliestFrame=checked(frame+1)};
            }
            else if(r.Stage==4)
            {
                if(r.Transferred>0)post(r.Vehicle,r.Vehicle,"Vehicle","LoadComplete");
                (r.Loading?loaded:unloaded).Add(r.Vehicle);reports.Remove(r.Id);
                if(!r.Loading)Runtime(r.Industry)?.Script.NoteUnloaded(r.QueueName,r.Transferred);
                if(r.Following922.Length==0||!StartReports922(r.Industry,r.Vehicle,r.Following922,clock,frame))Finished?.Invoke(r);
            }
            else throw new InvalidDataException("Original loading report has an unknown continuation.");
        }
    }
    internal Saved Capture()=>new(source.SourceSha256,callbacksSha,next,queues.Values.ToArray(),reports.Values.ToArray(),loaded.Where(id=>vehicle(id)is not null).ToArray(),unloaded.Where(id=>vehicle(id)is not null).ToArray())
    {
        Runtime922=runtimes922.Count==0?null:runtimes922.ToDictionary(p=>p.Key,p=>p.Value.Capture()),
        NorthbayLogDeckRuntime98=source.Industries.Any(owner=>owner.NorthbayLogDeck98 && runtimes922.ContainsKey(owner.RecordOffset)) ? true : null
    };
    internal void Restore(Saved saved)
    {
        if(saved is null||saved.SourceSha256!=source.SourceSha256||saved.CallbacksSha256!=callbacksSha||saved.Queues is null||saved.Reports is null||
            saved.LoadedThisStop is null||saved.UnloadedThisStop is null||saved.Queues.Length!=queues.Count||saved.Reports.Length>100000||
            saved.Queues.Any(q=>q is null)||saved.Reports.Any(r=>r is null)||
            saved.Reports.Select(r=>r.Id).Distinct().Count()!=saved.Reports.Length||saved.Reports.Select(r=>r.Vehicle).Distinct().Count()!=saved.Reports.Length)
            throw new InvalidDataException("Invalid original industrial continuation inventory.");
        var candidate=new Dictionary<(int,string),QueueState>();
        foreach(var q in saved.Queues)
        {
            if(!queues.TryGetValue((q.Industry,q.Name),out var original)||q.Product!=original.Product||q.Capacity!=original.Capacity||q.Quantity>q.Capacity||!candidate.TryAdd((q.Industry,q.Name),q))
                throw new InvalidDataException("Saved industry queue has a foreign product/capacity/source owner.");
        }
        foreach(var r in saved.Reports)
        {
            var car=vehicle(r.Vehicle);
            var owner=source.Industries.SingleOrDefault(i=>i.RecordOffset==r.Industry);
            string? expectedProfile=car is null||owner is null ? null : owner.NorthbayWaterFilling98
                ? NorthbayWaterFilling98.ValidateReport(owner,car,r.Loading,r.QueueName,r.Side)
                : HighlandCallback(car)?.Class ?? profiles.GetValueOrDefault(car.Spec.Traincar);
            if(r.Id==0||r.Id>saved.Next||r.Stage is <1 or >4||!float.IsFinite(r.Due)||r.EarliestFrame<0||r.Transferred>r.Requested||!Enum.IsDefined(r.Side)||
                car is null||car.NativeIdentity!=r.Vehicle||
                expectedProfile is null||expectedProfile!=r.Profile||owner is null||owner.RuntimeUnavailable98 is not null||
                r.Profile==NorthbayWaterFilling98.Profile&&(r.Stage==3||r.Following922?.Length!=0)||
                owner.NorthbayLogDeck98 && (!NorthbayLogDeck98.IsReport(r.QueueName,r.Loading,r.Side) ||
                    r.Following922 is null || !r.Following922.Select(row=>row.Queue).SequenceEqual(
                        NorthbayLogDeck98.Queues.Skip(Array.IndexOf(NorthbayLogDeck98.Queues,r.QueueName)+1)) ||
                    r.Following922.Any(row=>!NorthbayLogDeck98.IsReport(row.Queue,row.Loading,row.Side)||
                        row.Track!=NorthbayLogDeck98.Track||row.ParticleOn is not null||row.ParticleOff is not null)) ||
                !candidate.ContainsKey((r.Industry,r.QueueName)))
                throw new InvalidDataException("Saved loading report has a foreign vehicle/source continuation.");
        }
        foreach(uint id in saved.LoadedThisStop.Concat(saved.UnloadedThisStop))if(vehicle(id)?.NativeIdentity!=id)throw new InvalidDataException("Saved per-stop product flag has a retired vehicle.");
        var logDecks = source.Industries.Where(owner=>owner.NorthbayLogDeck98 && runtimes922.ContainsKey(owner.RecordOffset)).ToArray();
        bool legacyLogDeck = saved.NorthbayLogDeckRuntime98 is null && logDecks.All(owner=>
            saved.Runtime922?.ContainsKey(owner.RecordOffset)!=true && saved.Reports.All(report=>report.Industry!=owner.RecordOffset) &&
            NorthbayLogDeck98.Queues.All(queue=>candidate[(owner.RecordOffset,queue)].Quantity==0));
        if (saved.NorthbayLogDeckRuntime98 is false || saved.NorthbayLogDeckRuntime98 is true && logDecks.Length==0)
            throw new InvalidDataException("Saved Northbay Log Deck runtime has a foreign source owner.");
        if (saved.Runtime922?.Keys.Any(k=>!runtimes922.ContainsKey(k)) == true ||
            source.Industries.Any(owner=>runtimes922.ContainsKey(owner.RecordOffset) &&
                saved.Runtime922?.ContainsKey(owner.RecordOffset) != true && !IndustryRuntime922.IsUsaCoalUnloader98(owner) &&
                !(owner.NorthbayLogDeck98 && legacyLogDeck) &&
                !(owner.NorthbayWaterProcess98 && saved.Runtime922 is null &&
                    candidate[(owner.RecordOffset,"water_out")] is { Quantity: 18000, Capacity: 18000 })))
            throw new InvalidDataException("Saved industry runtime source inventory changed.");
        foreach(var r in saved.Reports)
            if(r.Following922 is null||r.Following922.Any(p=>!candidate.ContainsKey((r.Industry,p.Queue))||!Enum.IsDefined(p.Side)))throw new InvalidDataException("Saved source report sequence has foreign queues.");
        if(saved.Runtime922 is{}states)foreach(var row in states)runtimes922[row.Key].Restore(row.Value);
        queues.Clear();foreach(var q in candidate)queues.Add(q.Key,q.Value);reports.Clear();foreach(var r in saved.Reports)reports.Add(r.Id,r);
        next=saved.Next;loaded=new(saved.LoadedThisStop);unloaded=new(saved.UnloadedThisStop);
    }
}
