namespace TrainzLab.Engine;

public sealed partial class TrainSim
{
    private NativeWorldRequesterKeyOwner.Key SourcePermitRequesterKey(uint actor)
    {
        var graph=SourceTrackGraph??throw new InvalidOperationException("Requester key requires the current source graph.");
        var registry=NativeWorld??throw new InvalidOperationException("Requester key requires the actual live world script registry.");
        bool admitted=graph.ActorKey(actor)is not null||
            registry.Managers.Any(m=>DriverManagerIdentity(m.Key)==actor)||
            registry.Managers.SelectMany(m=>m.Members).Any(c=>c.NativeIdentity==actor)||
            NativeDrivers.Drivers.Any(d=>d.SourceVmOwned&&d.NativeScriptIdentity==actor)||
            MapObjectIdentities?.TryFromNativeId(actor,out _)==true;
        if(!admitted)throw new InvalidDataException("Requester key owner has no canonical live native script admission.");
        var keys=_worldPermission.RequesterKeys??throw new InvalidOperationException("This legacy client has no original requester-key owner.");
        // 1a8f1c either finds a source reference or returns null. In this
        // actual local client (+4==0),1a8e80 and1a8ed0 each return1 for every
        // such reference; a null reference is also admitted by2ec08c. These
        // queries are read-only, so the local reduction calls140a38 once.
        if(_worldPermission.Active!=0)
            throw new NotSupportedException("Remote requester-key admission requires the original peer reference/client owner.");
        return keys.Next();
    }
    internal NativeAuthoredPlacement SourceTrackside(string key)
    {
        string id=key.StartsWith("route:",StringComparison.Ordinal)?key[6..]:
            key.StartsWith("signal:",StringComparison.Ordinal)?key[7..]:
            throw new InvalidDataException("Trackside service requires an actual authored route object key.");
        var ledger=MapObjectIdentities??throw new InvalidOperationException("No current map identity ledger.");
        if(!ledger.TryEntry(id,out var entry)||!entry.IsTracksideFamily)
            throw new InvalidDataException("Trackside service receiver is not a live original trackside object.");
        var matches=_authoredTrackObjects.Where(p=>p.Id==id).ToArray();
        if(matches.Length==0&&sourceTrackNavigationInputs?.TryTrackside(id,out var original)==true)return original;
        if(matches.Length!=1)throw new InvalidDataException("Trackside service requires its own exact original rail coordinate.");
        return matches[0];
    }
    /// <summary>Exact same-wrapper Permit.SetOwnerObject game service. Deferred
    /// extraction preserves the original receiver-lifetime-before-argument order.
    /// SourcePermitOwner supplies canonical current GameObject identities; the
    /// retained graph/client/requester registration is never replaced.</summary>
    public void SetNativePermitOwnerObject132(NativeTrackPermitOwner.Permit permit,Func<string?> extractOwner)
    {
        var graph=SourceTrackGraph??throw new InvalidOperationException("No current Permit script registry.");
        graph.SetPermitOwnerObject(permit,()=>
        {
            string? key=extractOwner();
            return key is null?uint.MaxValue:SourcePermitOwner(key);
        });
    }
    internal uint SourcePermitOwner(string key)
    {
        var graph=SourceTrackGraph??throw new InvalidOperationException("No source track graph owner.");
        if(graph.TryJunction(key,out var junction))return junction.Identity;
        if(key.StartsWith("native-train:",StringComparison.Ordinal)&&uint.TryParse(key[13..],out uint manager))
        {_=ResolveNativePriorityManager(manager);return manager;}
        if(key.StartsWith("native-track:",StringComparison.Ordinal)&&uint.TryParse(key[13..],out uint track)&&graph.TryLine(track,out _))return track;
        if(key.StartsWith("driver:",StringComparison.Ordinal))
        {
            var driver=NativeDrivers.Drivers.SingleOrDefault(d=>d.IdentityKey==key[7..]&&d.SourceVmOwned);
            if(driver?.NativeScriptIdentity is {} actor)return actor;
        }
        if(key.StartsWith("vehicle:",StringComparison.Ordinal)&&NativeWorld is {} world)
        {
            var matches=world.Managers.SelectMany(m=>m.Members).Distinct().Where(car=>car.SourceKey==key[8..]).ToArray();
            if(matches.Length==1&&matches[0].NativeIdentity!=0)return matches[0].NativeIdentity;
        }
        if(key.StartsWith("route:",StringComparison.Ordinal)||key.StartsWith("signal:",StringComparison.Ordinal))
        {
            string id=key[(key.StartsWith("route:",StringComparison.Ordinal)?6:7)..];
            if(MapObjectIdentities?.TryEntry(id,out var entry)==true)return entry.NativeId;
        }
        throw new InvalidDataException("Permit owner has no canonical current native GameObject identity: "+key);
    }
}
