using System.Text.Json;

namespace TrainzLab.Engine;

public sealed partial class GslHost
{
    private sealed record DirectRuleActor83(string SessionId,int RuleIndex,string ClassName,string LibrarySha256,uint Identity);
    private sealed record DirectDriverDefinition83(string Name,string Kuid,string? Vehicle,int Owner,JsonElement Commands,
        [property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        string? RouterVehicle98=null);
    private sealed record DirectDriverSetup83(string Key,uint Actor,DirectDriverDefinition83[] Drivers,bool TimerDelivered=false,string? Result=null);
    private Dictionary<string,DirectRuleActor83> directRuleActors83=new(StringComparer.Ordinal);
    private Dictionary<string,DirectDriverSetup83> directDriverSetups83=new(StringComparer.Ordinal);
    public IReadOnlyCollection<uint> DirectSessionActorIdentities83=>directRuleActors83.Values.Select(a=>a.Identity).ToArray();
    public string? DirectSessionActorKey83(uint identity)=>directRuleActors83.SingleOrDefault(p=>p.Value.Identity==identity).Key;
    public Action<string,float,float,float>? CompiledDriverSetupCamera83 {get;set;}

    private uint AdmitDirectRuleActor83(string sessionId,int index,string className)
    {
        var runtime=EnsureCompiledSessions()??throw new InvalidOperationException("No actual authored session runtime.");
        if(!runtime.Catalog.SessionMap.TryGetValue(sessionId,out var session)||session.Rule(index)is not{}rule||rule.ScriptClass!=className||
            rule.LibrarySha256 is not{Length:64} sha)throw new InvalidDataException("No exact authored rule source for native endpoint admission.");
        string key=rule.InstanceId(sessionId);
        if(directRuleActors83.TryGetValue(key,out var existing))return existing.Identity;
        uint identity=(NativeServiceWorld?.IdentityPool??throw new InvalidOperationException("Rule admission needs the native identity allocator.")).Allocate();
        if(identity is 0 or uint.MaxValue)throw new InvalidDataException("Reserved authored rule identity.");
        directRuleActors83.Add(key,new(sessionId,index,className,sha,identity));return identity;
    }

    private CompiledSessionEffectResult83 BeginDirectDriverSetup83(CompiledSessionEffectRequest83 request)
    {
        var world=NativeServiceWorld??throw new InvalidOperationException("No actual DriverSetup world.");
        string path=_driverLifecycleCatalog??throw new InvalidOperationException("No original driver catalogue.");
        DriversInProcess83.LoadCatalog(path); // Independently pins the original ordered source catalogue.
        using var assets=JsonDocument.Parse(File.ReadAllBytes(path));
        var definitions=new List<DirectDriverDefinition83>();
        if(CompiledSessionProperties83.Find(request.Properties,"drivers")is{}rows)
            foreach(var row in rows.EnumerateObject().Where(x=>int.TryParse(x.Name,out _)).OrderBy(x=>int.Parse(x.Name)))
            {
                var p=row.Value;string name=CompiledSessionProperties83.Text(p,"name"),kuid=CompiledSessionProperties83.Text(p,"driver");
                string vehicleName=CompiledSessionProperties83.Text(p,"vehicle");
                var commands=CompiledSessionProperties83.Find(p,"driver-commands")??JsonSerializer.SerializeToElement(new{});
                if(DecodeInProcessQueue83(commands).Any(c=>!world.DriverCommandAssets.IsInstalled(c.Kuid)))throw new InvalidDataException("DriverSetup references an absent command asset.");
                definitions.Add(new(name,kuid,null,checked((int)CompiledSessionProperties83.Number(p,"owner",-1)),commands,vehicleName));
            }
        // Original SetProperties: no rows AND no modified flag means FillDefaults,
        // including a missing `drivers` tag in every shipped FreeDrive profile.
        if(definitions.Count==0&&!CompiledSessionProperties83.Flag(request.Properties,"DriverSetupRule.modified"))
        {
            var drivers=assets.RootElement.GetProperty("drivers").EnumerateArray().ToArray();int driverIndex=0;bool usedAll=false;
            foreach(var manager in world.NativeWorld?.Managers??throw new InvalidOperationException("No actual World.GetTrainList owner."))
            {
                // Native568cf4 GetFrontmostLocomotive tests the exact spec+2cc byte;
                // unresolved classifications never acquire a substitute driver.
                var loco=manager.Members.FirstOrDefault(c=>c.Spec.OriginalDccDisabledByte==0);if(loco is null)continue;
                if(drivers.Length==0)break;
                int reuse=1;var asset=drivers[driverIndex];
                for(int j=0;j<definitions.Count;j++)
                    if(definitions[j].Kuid==asset.GetProperty("kuid").GetString())
                    {
                        if(driverIndex==0)usedAll=true;
                        if(!usedAll){j=-1;driverIndex=(driverIndex+1)%drivers.Length;asset=drivers[driverIndex];}
                        else reuse++;
                    }
                string name=asset.GetProperty("name").GetString()!;if(reuse>1)name+=" "+reuse;
                definitions.Add(new(name,asset.GetProperty("kuid").GetString()!,loco.SourceKey,-1,JsonSerializer.SerializeToElement(new{})));
                driverIndex=(driverIndex+1)%drivers.Length;
            }
        }
        uint actor=AdmitDirectRuleActor83(request.SessionId,request.RuleIndex,"DriverSetupRule");
        string key="driver-setup83:"+request.SessionId+":"+request.RuleIndex;
        if(directDriverSetups83.ContainsKey(key))throw new InvalidOperationException("DriverSetup is already awaiting its original Timer tick.");
        directDriverSetups83.Add(key,new(key,actor,definitions.ToArray()));
        if(!(NativePostedRouter??throw new InvalidOperationException("No actual source Timer router.")).Post(actor,actor,"DriverSetupRule.Timer","Tick",0))
            throw new InvalidOperationException("Original DriverSetup Timer was refused.");
        compiledSessionsBaseCalls83++;return new(true,AwaitCheckpoint:key);
    }

    private void ObserveDirectDriverSetup83(CompiledRuleEvent83 message)
    {
        if(message.Major!="DriverSetupRule.Timer"||message.Minor!="Tick"||message.Source!=message.Destination)return;
        foreach(var pair in directDriverSetups83.Where(p=>p.Value.Actor==message.Destination&&p.Value.Result is null).ToArray())
            directDriverSetups83[pair.Key]=pair.Value with{TimerDelivered=true};
    }
    private string? ObserveDirectDriverSetupCheckpoint83(string key)=>directDriverSetups83.TryGetValue(key,out var state)?state.Result??"waiting":null;
    private void TickDirectDriverSetups83()
    {
        foreach(var pair in directDriverSetups83.Where(p=>p.Value.TimerDelivered&&p.Value.Result is null).ToArray())
        {
            var pending=pair.Value;
            try
            {
                foreach(var old in DriversInProcess83.Drivers.ToArray())ApplyInProcessDriverLifecycle83(JsonSerializer.SerializeToElement(new{action="remove",driver=old.IdentityKey}));
                bool first=true;
                var world=NativeServiceWorld??throw new InvalidOperationException("No actual DriverSetup world.");
                foreach(var definition in pending.Drivers)
                {
                    var car=ResolveDriverSetupVehicle98(world,definition);
                    // Source FindAsset(null/unknown) produces no actor, but the
                    // first valid vehicle still establishes the external camera.
                    using var catalog=JsonDocument.Parse(File.ReadAllBytes(_driverLifecycleCatalog!));
                    if(catalog.RootElement.GetProperty("drivers").EnumerateArray().Any(d=>d.GetProperty("kuid").GetString()==definition.Kuid))
                    {
                        var made=JsonSerializer.SerializeToElement(ApplyInProcessDriverLifecycle83(JsonSerializer.SerializeToElement(new{action="create",kuid=definition.Kuid})));
                        string driver=made.GetProperty("driver").GetString()!;
                        if(car is not null)ApplyInProcessDriverLifecycle83(JsonSerializer.SerializeToElement(new{action="location",driver,vehicle=car.SourceKey}));
                        if(definition.Name.Length>0)ApplyInProcessDriverLifecycle83(JsonSerializer.SerializeToElement(new{action="name",driver,name=definition.Name}));
                        if(definition.Owner is 1 or 2)ApplyInProcessDriverPlayer83(JsonSerializer.SerializeToElement(new{action="set",driver,player=definition.Owner==1?NativeDriverPlayerOwner78.AiPlayer98:""}));
                        ApplyInProcessDriverLifecycle83(JsonSerializer.SerializeToElement(new{action="queue",driver,properties=definition.Commands}));
                        ApplyInProcessDriverLifecycle83(JsonSerializer.SerializeToElement(new{action="running",driver,running=true}));
                    }
                    if(first&&car is not null)
                    {
                        first=false;
                        var manager=world.ResolveNativePriorityManager(world.NativeManagerIdentityOf(car));
                        var front=manager.Members.FirstOrDefault(c=>c.Spec.OriginalDccDisabledByte==0||c.Spec.OriginalRealEngineByte==0);
                        if(front is not null)(CompiledDriverSetupCamera83??throw new InvalidOperationException("Original DriverSetup camera owner is not bound."))(front.SourceKey,78,-17,142);
                    }
                }
                if(!(NativePostedRouter??throw new InvalidOperationException("No DriverSetup completion router.")).Post(pending.Actor,0,"DriverSetup","CharactersDone",0))
                    throw new InvalidOperationException("Original DriverSetup completion broadcast was refused.");
                directDriverSetups83[pair.Key]=pending with{Result="completed"};
            }
            catch(Exception error)when(error is InvalidDataException or InvalidOperationException or ArgumentException)
            {directDriverSetups83[pair.Key]=pending with{Result="failed"};Console.Error.WriteLine("DriverSetup: "+error.Message);}
        }
    }
}
