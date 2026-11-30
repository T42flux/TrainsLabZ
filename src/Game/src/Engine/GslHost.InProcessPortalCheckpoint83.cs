namespace TrainzLab.Engine;

public sealed partial class GslHost
{
    private sealed record DirectPortalCheckpoint83(string SourceSha256,Dictionary<int,uint> Actors,
        NativeIndustryTriggers83.Saved Triggers,Dictionary<int,NativePortalRuntime83.Saved> Owners,ulong Observed);
    private sealed record DirectPortalPrepared83(IReadOnlyDictionary<int,uint> Actors,NativeIndustryTriggers83 Triggers,
        Dictionary<int,NativePortalRuntime83> Owners,ulong Observed,TrainSim? PreparedWorld);
    private void BindInProcessPortalCheckpoint83()
    {
        EnsureDirectPortalActors83();
        BindCheckpointOwner83("portals","direct-original-portals83/1",()=>new DirectPortalCheckpoint83(
            NativeServiceWorld!.PortalSource83!.SourceSha256,new(directPortalActors83!),directPortalTriggers83!.Capture(),
            directPortals83.ToDictionary(p=>p.Key,p=>p.Value.Capture()),directPortalPostedObserved83),
            PrepareDirectPortalCheckpoint83,()=>new DirectPortalPrepared83(directPortalActors83!,directPortalTriggers83!,directPortals83,directPortalPostedObserved83,directPortalRestoredWorld83),
            saved=>{directPortalActors83=saved.Actors;directPortalTriggers83=saved.Triggers;directPortals83=saved.Owners;
                directPortalPostedObserved83=saved.Observed;directPortalRestoredWorld83=saved.PreparedWorld;});
    }
    private DirectPortalPrepared83 PrepareDirectPortalCheckpoint83(DirectPortalCheckpoint83 saved)
    {
        var world=NativeServiceWorld??throw new InvalidOperationException("Portal restore has no native source world.");
        var context=ActiveInProcessRestoreContext83;
        if(context is not null&&context.Candidate is null)throw new InvalidOperationException("Portal restore requires its real detached candidate.");
#if TRAINZLAB_SURVEYOR_90S1
        var source = context is null ? world.PortalSource83! : DriverIndustryRuntimeSource98.ForScene(context.Assets).Portals;
#else
        var source=context is null?world.PortalSource83!:NativeIndustrySource83.LoadPortals(Path.Combine(context.Assets.AssetsDir,"maps",context.Assets.MapId));
#endif
        var native=context?.Document.Native;
        var router=native?.World.SourceScriptRouter??(context is null?world.SourcePostedRouter?.Capture():null)
            ??throw new InvalidDataException("Portal restore has no native posted-packet continuation.");
        if(saved is null||saved.SourceSha256!=source.SourceSha256||saved.Actors is null||saved.Owners is null||
            saved.Actors.Count!=source.Industries.Count||saved.Owners.Count!=source.Industries.Count||
            saved.Observed<router.Acknowledged||saved.Observed>router.Sequence)
            throw new InvalidDataException("Portal source/actor/posted-cursor inventory differs.");
        var cars=native is not null?native.Vehicles.Select(c=>c.NativeIdentity).ToHashSet():world.NativeWorld!.MovementWorldOrder.Select(c=>c.NativeIdentity).ToHashSet();
        var managers=native is not null?native.Trains.Select(t=>t.NativeIdentity).Concat(native.Clones.Select(t=>t.ManagerIdentity)).Where(id=>id!=0).ToHashSet():
            world.NativeWorld!.Managers.Select(m=>m.Clone?.ManagerIdentity??m.Train.NativeIdentity).ToHashSet();
        if(native is not null)
        {
            var actual=context!.Candidate!.Trains.SelectMany(t=>t.Vehicles).ToDictionary(c=>c.SourceKey,StringComparer.Ordinal);
            foreach(var car in native.Vehicles)
                if(!actual.TryGetValue(car.Id,out var candidate)||candidate.NativeIdentity!=car.NativeIdentity)
                    throw new InvalidDataException("Portal candidate car differs from its canonical native actor.");
        }
        var restored=new Dictionary<int,NativePortalRuntime83>();
        foreach(var portal in source.Industries)
        {
            if(!saved.Actors.TryGetValue(portal.RecordOffset,out uint id)||id==0||!saved.Owners.TryGetValue(portal.RecordOffset,out var state))
                throw new InvalidDataException("Portal checkpoint has a foreign original source definition.");
            string key=portal.RecordOffset.ToString(System.Globalization.CultureInfo.InvariantCulture);
            if(native is not null?!native.World.ObjectIdentities.TryGetValue(key,out uint actual)||id!=actual:
                world.MapObjectIdentities is not{}map||!map.Live.TryGetValue(key,out var entry)||entry.NativeId!=id||entry.Pose!=portal.Position)
                throw new InvalidDataException("Portal checkpoint aliases a different native map-object actor.");
            var owner=CreateDirectPortalRuntime83(portal,id);owner.Restore(state,cars,managers);restored.Add(portal.RecordOffset,owner);
        }
        var triggers=CreateDirectPortalTriggers83(source,saved.Actors);
        triggers.Restore(saved.Triggers);
        if(saved.Triggers.Windows.Any(w=>w.State.Inner.Concat(w.State.Outer).Any(row=>!cars.Contains(row.Actor))))
            throw new InvalidDataException("Portal source trigger contains a foreign native vehicle actor.");
        return new(new Dictionary<int,uint>(saved.Actors),triggers,restored,saved.Observed,context?.Candidate??world);
    }
}
