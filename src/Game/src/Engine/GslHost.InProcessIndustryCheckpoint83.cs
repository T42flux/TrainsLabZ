using System.Text.Json;

namespace TrainzLab.Engine;

public sealed partial class GslHost
{
    private sealed record DirectIndustryCheckpoint83(string SourceSha256,Dictionary<int,uint> Actors,
        NativeIndustryTriggers83.Saved Triggers,Dictionary<uint,string> LastVisited,NativeIndustryLoading83.Saved Loading,
        Dictionary<string,DirectIndustryCommand83> Commands,ulong Observed);
    private sealed record DirectIndustryPrepared83(NativeIndustryTriggers83 Triggers,Dictionary<uint,string> LastVisited,
        NativeIndustryLoading83 Loading,Dictionary<string,DirectIndustryCommand83> Commands,ulong Observed,
        IReadOnlyDictionary<int,uint> Actors,TrainSim? PreparedWorld);
    private void BindInProcessIndustryCheckpoint83()
    {
        EnsureDirectIndustryLoading83();
        BindCheckpointOwner83("industries","direct-original-industries83/1",()=>new DirectIndustryCheckpoint83(
            NativeServiceWorld!.IndustrySource83!.SourceSha256,new(directIndustryActors83!),directIndustryTriggers83!.Capture(),
            new(directLastVisitedIndustries83),directIndustryLoading83!.Capture(),new(directIndustryCommands83,StringComparer.Ordinal),directIndustryPostedObserved83),
            PrepareDirectIndustryCheckpoint83,()=>new DirectIndustryPrepared83(directIndustryTriggers83!,directLastVisitedIndustries83,directIndustryLoading83!,directIndustryCommands83,directIndustryPostedObserved83,directIndustryActors83!,directIndustryRestoredWorld83),
            prepared=>
            {
                directIndustryTriggers83=prepared.Triggers;directLastVisitedIndustries83=prepared.LastVisited;directIndustryLoading83=prepared.Loading;
                directIndustryCommands83=prepared.Commands;directIndustryPostedObserved83=prepared.Observed;
                directIndustryActors83=prepared.Actors;directIndustryRestoredWorld83=prepared.PreparedWorld;
            });
    }
    private DirectIndustryPrepared83 PrepareDirectIndustryCheckpoint83(DirectIndustryCheckpoint83 saved)
    {
        var world=NativeServiceWorld??throw new InvalidOperationException("Industry checkpoint has no actual current world.");
        var context=ActiveInProcessRestoreContext83;
        var candidate=context?.Candidate;
        if(context is not null&&candidate is null)throw new InvalidOperationException("Industry restore requires the actual detached application candidate.");
        var native=context?.Document.Native;
#if TRAINZLAB_SURVEYOR_90S1
        var sources = context is null ? (world.IndustrySource83, world.PortalSource83) :
            DriverIndustryRuntimeSource98.ForScene(context.Assets);
        var source = sources.Item1 ?? throw new InvalidOperationException("Original industry definitions are absent.");
#else
        var source=context is null?world.IndustrySource83??throw new InvalidOperationException("Original industry definitions are absent."):
            NativeIndustrySource83.Load(Path.Combine(context.Assets.AssetsDir,"maps",context.Assets.MapId));
#endif
        var map=world.MapObjectIdentities;
        var router=native?.World.SourceScriptRouter??(context is null?world.SourcePostedRouter?.Capture():null)
            ??throw new InvalidOperationException("Original industry restore has no actual native packet continuation.");
        if(saved is null||saved.SourceSha256!=source.SourceSha256||saved.Actors is null||saved.Actors.Count!=source.Industries.Count||saved.LastVisited is null||saved.Commands is null||
            saved.Observed>router.Sequence||saved.Observed<router.Acknowledged)
            throw new InvalidDataException("Industry checkpoint source/owner/cursor inventory changed.");
        foreach(var industry in source.Industries)
        {
            string key=industry.RecordOffset.ToString(System.Globalization.CultureInfo.InvariantCulture);
            if(!saved.Actors.TryGetValue(industry.RecordOffset,out uint id)||
                (native is not null?!native.World.ObjectIdentities.TryGetValue(key,out uint actual)||id!=actual:
                    map is null||!map.Live.TryGetValue(key,out var entry)||id!=entry.NativeId||entry.Pose!=industry.Position||entry.NativeClass is not("MOIndustry" or "MOBuildable")))
                throw new InvalidDataException("Industry checkpoint aliases another canonical native map actor.");
        }
        Dictionary<uint,TrainVehicle[]> managers;
        if(native is not null)
        {
            var cars=candidate!.Trains.SelectMany(t=>t.Vehicles).ToDictionary(c=>c.SourceKey,StringComparer.Ordinal);
            var physical=native.Vehicles.ToDictionary(c=>c.Id,StringComparer.Ordinal);
            TrainVehicle[] Members(IEnumerable<string> keys)=>keys.Select(key=>
                cars.TryGetValue(key,out var car)&&physical.TryGetValue(key,out var row)&&car.NativeIdentity==row.NativeIdentity?car:
                    throw new InvalidDataException("Industry candidate member differs from its saved native actor.")).ToArray();
            managers=native.Trains.Where(t=>t.NativeIdentity!=0).ToDictionary(t=>t.NativeIdentity,t=>Members(t.Members));
            foreach(var clone in native.Clones)managers.Add(clone.ManagerIdentity,Members(clone.Members));
        }
        else managers=world.NativeWorld!.Managers.ToDictionary(m=>m.Clone?.ManagerIdentity??m.Train.NativeIdentity,m=>m.Members.ToArray());
#if TRAINZLAB_SURVEYOR_90S1
        var portalSource = sources.Item2;
#else
        var portalSource=context is null?world.PortalSource83:
            NativeIndustrySource83.LoadPortals(Path.Combine(context.Assets.AssetsDir,"maps",context.Assets.MapId));
#endif
        if(saved.LastVisited.Any(p=>!managers.ContainsKey(p.Key)||!source.Industries.Concat(portalSource?.Industries??[]).Any(i=>p.Value=="route:"+i.RecordOffset)))
            throw new InvalidDataException("Saved industry visit has a foreign native manager/source record.");
        var drivers=(_restoringPlayerDriverOwner78??DriversInProcess83).Drivers.ToDictionary(d=>d.IdentityKey,StringComparer.Ordinal);
        var commands=new Dictionary<string,DirectIndustryCommand83>(StringComparer.Ordinal);
        IReadOnlyDictionary<string,DirectDriveSchedule83>? scheduled = null;

        bool OwnsCargoCommand(DriverAssignment driver, DirectIndustryCommand83 cargo)
        {
            if (driver.Index < 0 || driver.Index >= driver.Commands.Count) return false;
            string head = driver.Commands[driver.Index].Kuid;
            if (head == cargo.Kuid) return true;
            if (head != "-3:10186" || !driver.Running || driver.Index != 0) return false;
            if (scheduled is null)
            {
                if (context is null) scheduled = directDriveSchedules83;
                else
                {
                    var checkpoint = InProcessCheckpoint83.ReadVerifiedDocument(context.Document.VmStatics!);
                    scheduled = checkpoint.Sections.TryGetValue("train-schedules",out var section)
                        ? (section.State.GetProperty("commands").Deserialize<DirectDriveSchedule83[]>(
                            new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? [])
                            .ToDictionary(schedule => schedule.Driver,StringComparer.Ordinal)
                        : new Dictionary<string,DirectDriveSchedule83>(StringComparer.Ordinal);
                }
            }
            return scheduled.TryGetValue(driver.IdentityKey,out var parent) &&
                parent.Manager == cargo.Manager && parent.Child?.Kuid == cargo.Kuid;
        }

        foreach(var pair in saved.Commands)
        {
            var c=pair.Value;
            if(c is null||pair.Key!=c.Driver||!drivers.TryGetValue(pair.Key,out var driver)||c.Kuid is not("-3:10076" or "-3:10077")||
                !OwnsCargoCommand(driver,c)||!managers.TryGetValue(c.Manager,out var manager)||
                source.Industries.Any(industry=>industry.RecordOffset==c.Industry&&industry.NorthbayScriptUnavailable98 is not null)||
                !manager.Any(car=>car.SourceKey==driver.VehicleKey)||!saved.Actors.ContainsKey(c.Industry)||c.Loading!=(c.Kuid=="-3:10076")||
                c.Phase is <1 or >3||c.Reverser>2||!float.IsFinite(c.Advisory)||c.StartedAfter>router.Sequence||c.Remaining is null||
                c.Remaining.Any(id=>!manager.Any(car=>car.NativeIdentity==id)))
                throw new InvalidDataException("Saved industrial command has a foreign driver/native train/queue continuation.");
            commands.Add(pair.Key,new(){Driver=c.Driver,Kuid=c.Kuid,Manager=c.Manager,Industry=c.Industry,Loading=c.Loading,Phase=c.Phase,
                StartedAfter=c.StartedAfter,ReleasePosted=c.ReleasePosted,Reverser=c.Reverser,Advisory=c.Advisory,Remaining=new(c.Remaining)});
        }
        var triggers=new NativeIndustryTriggers83(source,saved.Actors,
            ()=>(NativeServiceWorld??throw new InvalidOperationException("Industry trigger has no adopted world.")).IndustryVehicleObservations83(),
            (src,dst,major,minor)=>PostDirectIndustry83(src,dst,major,minor));
        triggers.Restore(saved.Triggers);var loading=CreateDirectIndustryLoading83(source);loading.Restore(saved.Loading);
        return new(triggers,new(saved.LastVisited),loading,commands,saved.Observed,new Dictionary<int,uint>(saved.Actors),candidate??world);
    }
}
