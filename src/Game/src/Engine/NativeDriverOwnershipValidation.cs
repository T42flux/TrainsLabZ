using System.Text.Json;

namespace TrainzLab.Engine;

/// <summary>Read-only joins between the native reference lists, the detached
/// application driver pool and the actual saved VM host registry. A stale
/// observed token is allowed; a nonexistent driver in a producer list is not.</summary>
public static class NativeDriverOwnershipValidation
{
    public static void ValidateLocations(NativeDriverOwnership.State state,TrainSim world,
        SnapshotNativeContinuation snapshot)
    {
        NativeDriverOwnership.Validate(state);
        var drivers=world.NativeDrivers.Drivers.Where(d=>d.SourceVmOwned)
            .ToDictionary(d=>d.IdentityKey,StringComparer.Ordinal);
        if(!drivers.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(state.Drivers.Select(d=>d.Key)))
            throw new InvalidDataException("Native peer-token drivers differ from the actual restored source driver pool.");
        var cars=world.Trains.SelectMany(t=>t.Vehicles).ToDictionary(c=>c.SourceKey,StringComparer.Ordinal);
        var physical=snapshot.Vehicles.ToDictionary(v=>v.Id,StringComparer.Ordinal);
        var occupied=snapshot.Vehicles.Select(v=>v.NativeIdentity).Concat(snapshot.Managers.Select(m=>m.ManagerId))
            .Concat(snapshot.Clones.Select(c=>c.ManagerIdentity)).Concat(snapshot.World.ObjectIdentities.Values).ToHashSet();
        if(snapshot.World.TrackGraph is {} graph)
        {
            occupied.Add(graph.WorldIdentity);
            foreach(var line in graph.Lines)
            {occupied.Add(line.Identity);occupied.Add(line.RecordIdentity);foreach(var p in line.Permits)occupied.Add(p.Identity);}
            foreach(var p in graph.ReleasedPermits)occupied.Add(p.Identity);
        }
        foreach(var row in state.Drivers)
        {
            var driver=drivers[row.Key];uint manager=0;bool primary=false;
            if(row.NativeScriptIdentity!=driver.NativeScriptIdentity||row.NativeScriptIdentity is {} actor&&
                (actor>=snapshot.IdentityCeiling||occupied.Contains(actor)))
                throw new InvalidDataException("Source driver script-group actor differs from its saved pool or overlaps another native owner.");
            if(driver.VehicleKey is {} key)
            {
                if(!cars.TryGetValue(key,out var car)||!physical.TryGetValue(key,out var location))
                    throw new InvalidDataException("Native peer-token driver location is not an actual saved vehicle.");
                // A released native clone retains its blocked physical cars
                // and the source actor's actual location reference. Its old
                // manager-link bytes are not a live ManagerOfCar result.
                var retired=snapshot.Clones.Where(c=>c.Retired&&c.Members.Contains(key)).ToArray();
                bool retiredLocation=retired.Length!=0;
                if(retiredLocation&&(retired.Length!=1||retired[0].ManagerIdentity==0||location.MotionBlockerWord<1||
                    location.ManagerLinkWord!=retired[0].ManagerIdentity||
                    snapshot.Clones.Count(c=>c.Members.Contains(key))!=1||snapshot.Trains.Any(t=>t.Members.Contains(key))))
                    throw new InvalidDataException("Retained source driver location has no unique released clone owner.");
                if(car.Spec.Powered&&!retiredLocation)
                {
                    if(car.Spec.OriginalDccDisabledByte is not byte disabled)
                        throw new InvalidDataException("Restored source driver has no original+2cc partition byte.");
                    manager=location.ManagerLinkWord;primary=(disabled^1)!=0;
                }
            }
            if(row.Manager!=manager||row.Primary!=primary)
                throw new InvalidDataException("Native driver list differs from its saved physical location or source partition.");
        }
    }

    public static void ValidateCheckpoint(NativeDriverOwnership.State state,
        IReadOnlyDictionary<string,DriverAssignment> drivers,string? checkpoint)
    {
        NativeDriverPlayerOwner78.ValidateCheckpoint(drivers,checkpoint);
        if(string.IsNullOrEmpty(checkpoint))
        {
            if(state.Drivers.Count!=0)throw new InvalidDataException("Native driver tokens require their actual VM registry checkpoint.");
            return;
        }
        using var doc=JsonDocument.Parse(checkpoint);var root=doc.RootElement;
        if(root.GetProperty("schema").GetString()==InProcessCheckpoint83.Schema)
        {
            // The native peer-token list and canonical application driver pool
            // remain the owners. The direct carrier's reciprocal actor ledger
            // replaces only the interpreter-specific graph traversal below.
            NativeDriverOwnership.Validate(state);
            var compiled=InProcessCheckpoint83.ReadVerifiedDocument(checkpoint);
            if(!compiled.Sections.TryGetValue("driver-players",out var section)||section.Schema!="trainzlab-driver-players/1")
                throw new InvalidDataException("Compiled native driver tokens have no typed source-driver ledger.");
            var players=JsonSerializer.Deserialize<InProcessDriverPlayerState83[]>(section.State.GetRawText(),
                new JsonSerializerOptions{PropertyNameCaseInsensitive=true})??
                throw new InvalidDataException("Compiled native driver ledger is null.");
            NativeDriverPlayerOwner78.ValidateCompiledCheckpoint(drivers,players);
            var source=players.Where(d=>d.SourceOwned).ToDictionary(d=>d.Key,StringComparer.Ordinal);
            var canonical=drivers.Where(d=>d.Value.SourceVmOwned).ToDictionary(d=>d.Key,d=>d.Value,StringComparer.Ordinal);
            var keys=state.Drivers.Select(d=>d.Key).ToHashSet(StringComparer.Ordinal);
            if(!keys.SetEquals(source.Keys)||!keys.SetEquals(canonical.Keys))
                throw new InvalidDataException("Native driver tokens differ from the actual compiled source-driver pool.");
            foreach(var token in state.Drivers)
            {
                var actor=source[token.Key];var driver=canonical[token.Key];
                if(driver.IdentityKey!=token.Key||actor.ScriptIdentity!=token.NativeScriptIdentity||
                    actor.ScriptIdentity!=driver.NativeScriptIdentity||actor.VehicleKey!=driver.VehicleKey||
                    actor.OwnerPlayer!=driver.OwnerPlayer||actor.Kuid!=driver.Kuid)
                    throw new InvalidDataException("Native driver token differs from its canonical compiled actor, player or location.");
            }
            return;
        }
        if(root.GetProperty("schema").GetString()!="gsl-vm-statics/v2")
            throw new InvalidDataException("Native driver tokens require a v2 VM graph.");
        var nodes=root.GetProperty("nodes");
        JsonElement Node(JsonElement value)
        {
            if(value.ValueKind!=JsonValueKind.Object||!value.TryGetProperty("ref",out var index)||
               !index.TryGetInt32(out int i)||i<0||i>=nodes.GetArrayLength())
                throw new InvalidDataException("Invalid native driver checkpoint graph reference.");
            return nodes[i];
        }
        JsonElement? Value(JsonElement encoded,string key)
        {
            var map=Node(encoded);
            if(map.GetProperty("type").GetString()!="dict")
                throw new InvalidDataException("Native driver checkpoint field is not a dictionary.");
            JsonElement? found=null;
            foreach(var pair in map.GetProperty("items").EnumerateArray())
                if(pair[0].ValueKind==JsonValueKind.String&&pair[0].GetString()==key)
                {if(found is not null)throw new InvalidDataException("Duplicate native driver checkpoint field.");found=pair[1];}
            return found;
        }
        JsonElement Data(JsonElement encoded)
        {
            var obj=Node(encoded);
            if(obj.GetProperty("type").GetString()!="GSObject")
                throw new InvalidDataException("Native driver checkpoint registry entry is not a GSObject.");
            return obj.GetProperty("fields").GetProperty("data");
        }
        var host=Value(root.GetProperty("root"),"host")??throw new InvalidDataException("VM checkpoint has no host roots.");
        var registry=Value(host,"driver_objs");
        var actual=new Dictionary<string,string?>(StringComparer.Ordinal);
        if(registry is {} encoded)
        foreach(var item in Node(encoded).GetProperty("items").EnumerateArray())
        {
            var data=Data(item[1]);
            if(Value(data,"source_vm_owner") is not {} source||source.ValueKind!=JsonValueKind.True)continue;
            if(Value(data,"removed") is {} removed&&removed.ValueKind==JsonValueKind.True)continue;
            string key=Value(data,"instance_key")?.GetString()??
                Value(data,"kuid")?.GetString()??throw new InvalidDataException("Source VM driver lacks a durable instance identity.");
            if(item[0].GetString()!="driver:"+key||Value(data,"host_key")?.GetString()!="driver:"+key)
                throw new InvalidDataException("Source VM driver registry identity differs from its instance.");
            var nativeIdentity=Value(data,"native_driver_identity");
            var expected=state.Drivers.SingleOrDefault(d=>d.Key==key)?.NativeScriptIdentity;
            if(expected is {} identity?nativeIdentity is not {} value||value.ValueKind!=JsonValueKind.Number||value.GetUInt32()!=identity:
                nativeIdentity is {} unknown&&unknown.ValueKind!=JsonValueKind.Null)
                throw new InvalidDataException("Source VM driver script actor differs from its actual source-group admission.");
            string? vehicle=null;
            if(Value(data,"location") is {} location&&location.ValueKind!=JsonValueKind.Null)
            {
                var car=Data(location);string? hostKey=Value(car,"host_key")?.GetString();
                if(hostKey?.StartsWith("vehicle:",StringComparison.Ordinal)!=true)
                    throw new InvalidDataException("Source VM driver location is not a canonical vehicle.");
                vehicle=hostKey[8..];
            }
            if(!actual.TryAdd(key,vehicle))throw new InvalidDataException("Duplicate source VM driver instance.");
        }
        if(!actual.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(state.Drivers.Select(d=>d.Key)))
            throw new InvalidDataException("Native driver tokens differ from the actual saved VM registry.");
        foreach(var entry in actual)
            if(!drivers.TryGetValue(entry.Key,out var driver)||!driver.SourceVmOwned||driver.VehicleKey!=entry.Value)
                throw new InvalidDataException("Source VM driver location differs from the restored native driver pool.");
    }
}
