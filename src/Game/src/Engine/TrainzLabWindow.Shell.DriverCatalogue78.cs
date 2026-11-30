using System.Security.Cryptography;
using System.Text.Json;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private sealed record DriverCatalogue78Receipt(string Map,string Profile,string Driver,
        string Kuid,string Vehicle,uint Manager,string SaveSha256);

    /// <summary>Production UI catalogue -> actual source actor -> ordinary
    /// save/restore. The cold variant consumes the same untouched saved bytes.</summary>
    private void BuildDriverCatalogue78Scenario(bool cold)
    {
        void Step(string name,Action? run=null,Func<bool>? done=null,int max=1800)
            =>_shellSteps.Enqueue(new(){Name=name,Run=run,Done=done,MaxFrames=max});
        void Check(string name,bool pass,string? detail=null)=>RecordShellCheck(name,pass,detail);
        string HashSave()=>Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(ShellSavePath))).ToLowerInvariant();
        foreach(var profile in new[]{("outback-australia","447264-100021",7),
            ("british-midlands","447264-100011",5),("usa-city-and-country","447264-100007",5)})
        {
            string map=profile.Item1,id=profile.Item2;
            int expected=profile.Item3;
            DriverCatalogue78Receipt? receipt=null;
            DriverAssignment? actor=null;
            Train? target=null;
            int count=0;
            string receiptPath=Path.Combine(_options.StateDir??".","driver-catalogue78-"+map+".json");
            Step("load catalogue actor profile "+map,()=>
                BeginShellLoad(_shellMenu!.Sessions(map).Single(s=>s.AuthoredProfileId==id)));
            Step("wait actual source drivers "+map,done:()=>_shellState==ShellStateKind.Driver&&
                _sim?.NativeDrivers.Drivers.Count(d=>d.SourceVmOwned&&d.VehicleKey is not null)==expected,
                max:4800);
            Step((cold?"cold restore":"move source actor through catalogue")+" "+map,()=>
            {
                PauseShell("driver catalogue ownership acceptance");
                var world=_sim!;
                if(cold)
                {
                    receipt=JsonSerializer.Deserialize<DriverCatalogue78Receipt>(File.ReadAllText(receiptPath))
                        ??throw new InvalidDataException("Missing driver catalogue receipt.");
                    if(receipt.Map!=map||receipt.Profile!=id||HashSave()!=receipt.SaveSha256)
                        throw new InvalidDataException("Cold driver catalogue input identity differs.");
                    LoadShellSession();
                    Check("fresh process restores exact source actor "+map,!ReferenceEquals(world,_sim)&&
                        _sim!.Trains.Single(t=>t.NativeIdentity==receipt.Manager).Driver is {} driver&&
                        driver.SourceVmOwned&&driver.IdentityKey==receipt.Driver&&driver.VehicleKey==receipt.Vehicle,
                        _shellMessage);
                    Check("cold restore preserves original saved bytes "+map,HashSave()==receipt.SaveSha256);
                    return;
                }
                actor=world.NativeDrivers.Drivers.First(d=>d.SourceVmOwned&&d.VehicleKey is not null);
                target=world.Trains.First(t=>!t.Consumed&&!ReferenceEquals(t.Driver,actor)&&
                    t.Vehicles.Any(v=>v.Spec.OriginalDccDisabledByte==0));
                count=world.NativeDrivers.Drivers.Count;
                var definition=_driverCatalog.Single(d=>d.Kuid==actor.Kuid);
                SelectActiveTrain(world.Trains.IndexOf(target));
                Check("catalogue input is an asset, actual actor is an instance "+map,
                    !definition.SourceVmOwned&&actor.SourceVmOwned&&definition.IdentityKey!=actor.IdentityKey);
                AssignDriver(definition);
                Check("catalogue moves the same source actor without a shadow "+map,
                    ReferenceEquals(target.Driver,actor)&&world.NativeDrivers.Drivers.Count==count&&
                    actor.VehicleKey==target.Vehicles.First(v=>v.Spec.OriginalDccDisabledByte==0).SourceKey&&
                    world.Trains.Count(t=>ReferenceEquals(t.Driver,actor))==1);
                var rows=BuildDriverPageRows();
                Check("Available Drivers joins the source instance and train "+map,
                    rows.Count(r=>ReferenceEquals(r.Driver,actor)&&ReferenceEquals(r.AssignedTrain,target))==1);
                if(!SaveShellSession())throw new InvalidDataException(_shellMessage);
                string key=actor.IdentityKey,vehicle=actor.VehicleKey!;
                uint manager=target.NativeIdentity;
                LoadShellSession();
                Check("catalogue move survives normal restore with VM validation "+map,
                    !ReferenceEquals(world,_sim)&&_sim!.Trains.Single(t=>t.NativeIdentity==manager).Driver is {} restored&&
                    restored.SourceVmOwned&&restored.IdentityKey==key&&restored.VehicleKey==vehicle,_shellMessage);
                target=_sim!.Trains.Single(t=>t.NativeIdentity==manager);
                actor=target.Driver!;
                SelectActiveTrain(_sim.Trains.IndexOf(target));
                UnassignDriver();
                Check("unassign uses the source location producer "+map,target.Driver is null&&actor.VehicleKey is null&&
                    _sim.NativeDrivers.Drivers.Count==count);
                if(!SaveShellSession())throw new InvalidDataException(_shellMessage);
                world=_sim;LoadShellSession();
                Check("unassigned actor survives VM-validated restore "+map,!ReferenceEquals(world,_sim)&&
                    _sim!.NativeDrivers.Drivers.Single(d=>d.IdentityKey==key) is {SourceVmOwned:true,VehicleKey:null}&&
                    _sim.Trains.Single(t=>t.NativeIdentity==manager).Driver is null,_shellMessage);
                target=_sim!.Trains.Single(t=>t.NativeIdentity==manager);
                SelectActiveTrain(_sim.Trains.IndexOf(target));
                AssignDriver(definition);
                Check("catalogue reuses the same unassigned source instance "+map,
                    target.Driver is {} assigned&&assigned.IdentityKey==key&&assigned.SourceVmOwned&&
                    _sim.NativeDrivers.Drivers.Count==count);
                if(!SaveShellSession())throw new InvalidDataException(_shellMessage);
                receipt=new(map,id,key,actor.Kuid,target.Driver!.VehicleKey!,manager,HashSave());
                File.WriteAllText(receiptPath,JsonSerializer.Serialize(receipt,new JsonSerializerOptions{WriteIndented=true}));
            });
        }
    }
}
