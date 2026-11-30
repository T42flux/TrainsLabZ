namespace TrainzLab.Engine;

/// <summary>The existing physical manager+17c input of original565a50.
/// Signal hint/list membership stays with the actual VM Signal owner.</summary>
public static class NativeAutopilotStop83
{
    public static string? RegistryKey(uint identity,IEnumerable<string> authoredKeys,
        Func<string,uint> objectIdentity,IEnumerable<TrainVehicle> currentCars)
    {
        var rows=authoredKeys.Where(key=>objectIdentity(key)==identity)
            .Concat(currentCars.Where(car=>car.NativeIdentity==identity).Select(car=>car.SourceKey)).ToArray();
        if(rows.Length>1)throw new InvalidDataException("Autopilot blocker identity has multiple current source registry owners.");
        return rows.Length==1?rows[0]:null;
    }
    public sealed record Object(uint Manager,uint Limiting,string Kind,string? Key,
        ulong? Flags,uint? Policy,uint? Junction);
    public static Object Read(NativeProductionWorld.Manager manager,NativeMapObjectIdentityMap map,
        NativeTrackGraphContext? graph,Func<string,ulong> flags,Func<string,uint> signalPolicy,
        Func<uint,string?> registryObjectKey)
    {
        uint identity=manager.Clone?.ManagerIdentity??manager.Train.NativeIdentity;
        uint limiting=manager.ManagerGraph.State.LimitingObject;
        if(limiting==0)return new(identity,0,"none",null,null,null,null);
        string key;
        if(map.TryFromNativeId(limiting,out var mapKey))
        {
            key=mapKey;var entry=map.Resolve(key);
            if(entry.IsJunction)
            {
                // MOJunction owns the original0x20000 class predicate. The
                // ledger's source-proved primary is distinct from the
                // embedded JunctionBase/script identity returned to the VM.
                if(graph is null||!graph.TryJunction("route:"+key,out var junction)||
                    junction.Source.Lever is null||junction.Source.CanonicalKey!="route:"+key)
                    throw new InvalidDataException("Autopilot blocker has no canonical source JunctionBase owner.");
                return new(identity,limiting,"junction",key,null,null,junction.Identity);
            }
        }
        // The same scanner also owns raw2Ost restriction entries which have a
        // source registry identity without a scene-load MapObject. Their
        // classification is still read before any class-specific GS lookup.
        else key=registryObjectKey(limiting)??throw new InvalidDataException("Autopilot limiting object is not a current canonical physical object.");
        ulong word=flags(key);
        if((word&0x20000)!=0)
            throw new InvalidDataException("Autopilot junction-class blocker has no admitted primary Junction object.");
        if((word&0x1000)==0)return new(identity,limiting,"other",key,word,null,null);
        // Original565aa8 reads the actual signal driving policy+3e0. This
        // is the same committed owner consumed by the physical scanner.
        return new(identity,limiting,"signal",key,word,signalPolicy(key),null);
    }
}

public sealed partial class TrainSim
{
    internal NativeAutopilotStop83.Object ReadAutopilotStopObject83(uint identity)
    {
        var manager=ResolveNativePriorityManager(identity);
        var objects=_objectServices??throw new InvalidOperationException("Autopilot stop getter has no physical object services.");
        NativeAutopilotStop83.Object source = NativeAutopilotStop83.Read(manager,
            MapObjectIdentities??throw new InvalidOperationException("Autopilot stop getter has no current physical map."),
            SourceTrackGraph,objects.Flags,objects.SignalPolicy,objectIdentity=>
            {
                // Every authored registry key was bound before composition.
                // Identity reads the existing shared table (For never binds or
                // allocates); current cars use their actual physical identity.
                return NativeAutopilotStop83.RegistryKey(objectIdentity,_authoredTrackObjects.Select(p=>p.Id),
                    objects.Identity,NativeWorld!.MovementWorldOrder);
            });
        CompiledAiTrace83.Block(identity, source);
        return source;
    }
}
