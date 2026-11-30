using System.Text.Json;
using System.Text.Json.Nodes;

namespace TrainzLab.Engine;

public sealed partial class GslHost
{
    // Finite migration of the actual historical driver adapters. The source
    // graph remains read-only data; no old coroutine/frame is executed.
    internal Action PrepareLegacyDriverSession83(LegacyVmData83 data,SessionSnapshotDoc document,TrainSim candidate)
    {
        if(!IsInProcess83||CurrentSession is not null||compiledSessions83 is{}runtime&&runtime.Sessions.Values.Any(s=>s.State!=CompiledSessionState83.Registered))
            throw new InvalidDataException("Legacy route lifecycle import requires a fresh staged direct host.");
        foreach(var node in data.Nodes)
            if(node.GetProperty("type").GetString()=="GSObject"&&CompiledAuthoredClassContracts83.TryGet(data.ClassName(node),out _))
                throw new InvalidDataException("Historical save contains an authored rule instance; it cannot be replaced by route defaults.");
        var actual=candidate.Trains.Where(t=>t.Driver is not null).Select(t=>t.Driver!).Concat(document.UnassignedDrivers).Distinct().ToArray();
        var pool=actual.ToDictionary(d=>d.IdentityKey,StringComparer.Ordinal);
        var registry=data.Host.TryGetValue("driver_objs",out var encoded)?data.Map(encoded):new Dictionary<string,JsonElement>(StringComparer.Ordinal);
        var seen=new HashSet<string>(StringComparer.Ordinal);
        foreach(var pair in registry)
        {
            var obj=pair.Value;
            if(data.ClassName(obj)!="DriverCharacter"||data.HostKey(obj)!=pair.Key)throw new InvalidDataException("Legacy driver registry has a foreign source receiver.");
            var fields=data.ObjectData(obj);
            string Text(string key)=>data.Text(fields.TryGetValue(key,out var v)?v:throw new InvalidDataException("Missing old driver field "+key));
            if(Text("host_kind")!="driver"||Text("host_key")!=pair.Key||!pair.Key.StartsWith("driver:",StringComparison.Ordinal))throw new InvalidDataException("Legacy driver host identity differs.");
            var queue=fields.TryGetValue("queue",out var q)?q:throw new InvalidDataException("Legacy driver has no actual queue.");
            var commands=fields.TryGetValue("commands",out var c)?c:throw new InvalidDataException("Legacy driver has no command owner.");
            if(data.ClassName(commands)!="DriverCommands"||data.HostKey(commands)!=pair.Key+":commands")throw new InvalidDataException("Legacy command receiver is not its canonical driver owner.");
            var commandData=data.ObjectData(commands);
            if(data.Text(commandData["host_kind"])!="driver-commands"||data.Text(commandData["host_key"])!=pair.Key+":commands"||
                !commandData.TryGetValue("queue",out var secondQueue)||LegacyReferenceId83(queue)!=LegacyReferenceId83(secondQueue))
                throw new InvalidDataException("Legacy DriverCharacter and DriverCommands do not alias the same queue.");
            string json=LegacyPlainValue83(data,queue,new()).ToJsonString();
            var saved=JsonSerializer.Deserialize<DriverAssignment>(json,new JsonSerializerOptions{PropertyNameCaseInsensitive=true})??throw new InvalidDataException("Legacy source driver queue is null.");
            saved.Validate();string key=pair.Key[7..];
            if(saved.IdentityKey!=key||!seen.Add(key)||!pool.TryGetValue(key,out var driver)||!SameLegacyDriverQueue83(driver,saved))
                throw new InvalidDataException("Legacy source queue differs from its actual detached engine driver.");
            bool source=fields.TryGetValue("source_vm_owner",out var owned)&&owned.ValueKind==JsonValueKind.True;
            string? instance=fields.TryGetValue("instance_key",out var instanceValue)&&instanceValue.ValueKind!=JsonValueKind.Null?data.Text(instanceValue):null;
            uint? actor=fields.TryGetValue("native_driver_identity",out var actorValue)&&actorValue.ValueKind!=JsonValueKind.Null?checked((uint)LegacyVmData83.Number(actorValue)):null;
            string? player=fields.TryGetValue("owner_player",out var playerValue)&&playerValue.ValueKind!=JsonValueKind.Null?data.Text(playerValue):null;
            if(driver.SourceVmOwned!=source||driver.InstanceKey!=instance||driver.NativeScriptIdentity!=actor||driver.OwnerPlayer!=player)
                throw new InvalidDataException("Legacy source driver actor/player absence differs from its engine candidate.");
            NativeDriverPlayerOwner78.ValidateOwner(player);
            if(saved.Running||saved.Index!=0||saved.WaitUntil is not null||fields.TryGetValue("thread",out var thread)&&thread.ValueKind!=JsonValueKind.Null)
                throw new InvalidDataException("Legacy driver has an active source command continuation outside these three stopped saves.");
            var members=data.Map(data.Fields(obj).GetProperty("members"));
            if(!members.TryGetValue("7",out var asset)||data.ClassName(asset)!="Asset"||data.Text(data.ObjectData(asset)["kuid"])!=driver.Kuid||
                members.TryGetValue("name",out var sourceName)&&data.Text(sourceName)!=driver.Name||
                data.Map(data.Fields(obj).GetProperty("handlers")).Count!=0||data.Items(data.Fields(obj).GetProperty("sniffs")).Count!=0||
                data.Map(data.Fields(commands).GetProperty("members")).Count!=0||data.Map(data.Fields(commands).GetProperty("handlers")).Count!=0||data.Items(data.Fields(commands).GetProperty("sniffs")).Count!=0)
                throw new InvalidDataException("Legacy driver has a foreign asset/name or active source subscription.");
            foreach(string slot in new[]{"15","16","17"})if(members.TryGetValue(slot,out var v)&&LegacyVmData83.Number(v)!=0)
                throw new InvalidDataException("Legacy driver has an active source constructor/member continuation.");
            if(driver.VehicleKey is{}vehicle)
            {
                var matches=candidate.Trains.SelectMany(t=>t.Vehicles).Where(car=>car.SourceKey==vehicle).ToArray();
                if(matches.Length!=1||!fields.TryGetValue("train",out var train)||data.ClassName(train)!="Train")throw new InvalidDataException("Legacy driver location has no canonical saved vehicle/train.");
                var sourceTrain=document.Trains.Single(t=>t.Driver?.IdentityKey==key);
                if(data.HostKey(train)!="train:"+sourceTrain.ConsistIndex)throw new InvalidDataException("Legacy driver Train reference differs from its saved manager.");
            }
        }
        if(!seen.SetEquals(pool.Keys))throw new InvalidDataException("A saved engine driver is absent from the original source registry.");
        // Reconciliation touches only the unpublished physical candidate. With
        // the actual legacy ownership context absent it allocates no GS actor.
        uint? ceiling=candidate.IdentityPool?.Ceiling;
        candidate.NativeDrivers.LoadCatalog(_driverLifecycleCatalog??Path.GetFullPath(Path.Combine(compiledSignalMapDir83,"..","..","catalog","quickdrive_driver_assets.json")));
        candidate.NativeDrivers.BindPool(pool);
        if(candidate.IdentityPool?.Ceiling!=ceiling)throw new InvalidDataException("Legacy driver import invented a missing native script actor.");
        var objects=new Dictionary<string,GslProfileObjectFeed>(StringComparer.Ordinal);
        double physicalClock=data.PhysicalClock;
        return ()=>{_nativeDriverOwner=candidate.NativeDrivers;NativeServiceWorld=candidate;CurrentSession=null;
            compiledProfileClock83=physicalClock;compiledProfileObjects83=objects;};
    }
    private static int LegacyReferenceId83(JsonElement value)=>value.ValueKind==JsonValueKind.Object&&value.TryGetProperty("ref",out var r)?r.GetInt32():
        throw new InvalidDataException("Legacy queue alias is not an actual graph reference.");
    private static JsonNode LegacyPlainValue83(LegacyVmData83 data,JsonElement encoded,HashSet<int> path)
    {
        int? reference=encoded.ValueKind==JsonValueKind.Object&&encoded.TryGetProperty("ref",out var r)?r.GetInt32():null;
        if(reference is{}id&&!path.Add(id))throw new InvalidDataException("Legacy queue contains a cyclic value.");
        try
        {
            var value=data.Resolve(encoded);
            if(value.ValueKind!=JsonValueKind.Object)return JsonNode.Parse(value.GetRawText())!;
            string type=value.GetProperty("type").GetString()??"";
            if(type=="GSString")return JsonValue.Create(data.Text(encoded))!;
            if(type=="dict")
            {var result=new JsonObject();foreach(var p in data.Map(encoded))result.Add(p.Key,LegacyPlainValue83(data,p.Value,path));return result;}
            if(type is "list" or "tuple" or "GSArray")
            {var result=new JsonArray();foreach(var p in data.Items(encoded))result.Add(LegacyPlainValue83(data,p,path));return result;}
            throw new InvalidDataException("Legacy queue contains a non-data source object: "+type);
        }
        finally{if(reference is{}finished)path.Remove(finished);}
    }
    private static bool SameLegacyDriverQueue83(DriverAssignment a,DriverAssignment b)=>a.Name==b.Name&&a.Kuid==b.Kuid&&a.Portrait==b.Portrait&&a.VehicleKey==b.VehicleKey&&
        a.Index==b.Index&&a.Repeat==b.Repeat&&a.Running==b.Running&&a.WaitUntil==b.WaitUntil&&a.Refusal==b.Refusal&&a.Commands.Count==b.Commands.Count&&
        a.Commands.Zip(b.Commands).All(p=>p.First.Kuid==p.Second.Kuid&&p.First.Label==p.Second.Label&&p.First.Icon==p.Second.Icon&&LegacyJsonEqual83(p.First.Properties,p.Second.Properties));
    private static bool LegacyJsonEqual83(JsonElement a,JsonElement b)
    {
        if(a.ValueKind!=b.ValueKind)return false;
        if(a.ValueKind==JsonValueKind.Number)return a.GetDouble()==b.GetDouble();
        if(a.ValueKind==JsonValueKind.String)return a.GetString()==b.GetString();
        if(a.ValueKind==JsonValueKind.Object){var left=a.EnumerateObject().ToArray();var right=b.EnumerateObject().ToArray();return left.Length==right.Length&&left.All(p=>b.TryGetProperty(p.Name,out var v)&&LegacyJsonEqual83(p.Value,v));}
        if(a.ValueKind==JsonValueKind.Array){var left=a.EnumerateArray().ToArray();var right=b.EnumerateArray().ToArray();return left.Length==right.Length&&left.Zip(right).All(p=>LegacyJsonEqual83(p.First,p.Second));}
        return a.GetRawText()==b.GetRawText();
    }
}
