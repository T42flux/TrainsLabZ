using System.Text.Json;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private sealed record DriverOwnershipReceipt(string Map,string Profile,string Driver,
        string Vehicle,uint Manager);
    private void BuildDriverOwnershipScenario()=>BuildDriverOwnershipAcceptance(false);
    private void BuildDriverOwnershipColdScenario()=>BuildDriverOwnershipAcceptance(true);
    private void BuildDriverOwnershipAcceptance(bool cold)
    {
        void Step(string name,Action? run=null,Func<bool>? done=null,int max=1800)
            =>_shellSteps.Enqueue(new(){Name=name,Run=run,Done=done,MaxFrames=max});
        foreach(var profile in new[]{("outback-australia","447264-100021",7),
            ("british-midlands","447264-100011",5),("usa-city-and-country","447264-100007",5)})
        {
            string map=profile.Item1,id=profile.Item2;int count=profile.Item3;
            DriverOwnershipReceipt? receipt=null;DriverAssignment? driver=null;Train? train=null;
            string receiptPath=Path.Combine(_options.StateDir??".","driver-ownership-"+map+".json");
            Step("load original local-driver profile "+map,()=>
                BeginShellLoad(_shellMenu!.Sessions(map).Single(s=>s.AuthoredProfileId==id)));
            Step("wait native driver world "+map,done:()=>_shellState==ShellStateKind.Driver,max:4800);
            Step("resume original driver registration "+map,()=>ResumeShell("driver ownership acceptance"));
            Step("wait local driver acquisition "+map,done:()=>_sim is{} world&&
                world.NativeDrivers.Drivers.Count(d=>d.SourceVmOwned&&d.VehicleKey is not null)==count&&
                world.Trains.Where(t=>t.Driver is{SourceVmOwned:true}).All(t=>world.DriverOwnerFor(t).IsLive()),max:2400);
            Step((cold?"restore":"save")+" pending native driver release "+map,()=>
            {
                PauseShell("native driver pending-reference acceptance");
                var world=_sim!;var host=_gslHost??throw new InvalidDataException("No actual source runtime.");
                RecordShellCheck("original local driver acquisition "+map,world.HasSourceDriverOwnership&&
                    world.NativeDrivers.Drivers.Count(d=>d.SourceVmOwned&&d.VehicleKey is not null)==count,null);
                RecordShellCheck("wagon-only managers have no local driver reference "+map,
                    world.Trains.Where(t=>t.Vehicles.All(v=>!v.Spec.Powered)).All(t=>!world.DriverOwnerFor(t).IsLive()),null);
                if(cold)
                    receipt=JsonSerializer.Deserialize<DriverOwnershipReceipt>(File.ReadAllText(receiptPath))
                        ??throw new InvalidDataException("No saved driver ownership receipt.");
                else
                {
                    train=world.Trains.First(t=>t.Driver is{SourceVmOwned:true});driver=train.Driver!;
                    receipt=new(map,id,driver.IdentityKey,driver.VehicleKey!,train.NativeIdentity);
                    if(!host.SetDriverLocation(driver,null,out string? error))throw new InvalidDataException(error);
                    RecordShellCheck("source release retains old token before native post "+map,
                        driver.VehicleKey is null&&world.DriverOwnerFor(train).IsLive(),null);
                    if(!SaveShellSession())throw new InvalidDataException(_shellMessage);
                    File.WriteAllText(receiptPath,JsonSerializer.Serialize(receipt,new JsonSerializerOptions{WriteIndented=true}));
                }
                if(receipt.Map!=map||receipt.Profile!=id)throw new InvalidDataException("Driver ownership receipt is for a different source profile.");
                var saved=SnapshotStore.Load(ShellSavePath,out string loadError)??throw new InvalidDataException(loadError);
                var ownership=saved.Native?.World.DriverOwnership??throw new InvalidDataException("No native driver reference continuation.");
                RecordShellCheck("ordinary save retains pending native release "+map,
                    ownership.Drivers.Single(d=>d.Key==receipt.Driver).Manager==0&&
                    ownership.Managers.Single(m=>m.Identity==receipt.Manager).Observed==1,null);
                var before=_sim;LoadShellSession();
                if(ReferenceEquals(before,_sim))throw new InvalidDataException(_shellMessage);
                train=_sim!.Trains.Single(t=>t.NativeIdentity==receipt.Manager);
                driver=_sim.NativeDrivers.Drivers.Single(d=>d.IdentityKey==receipt.Driver);
                RecordShellCheck("ordinary "+(cold?"fresh-process ":"")+"restore preserves old observed token "+map,
                    driver.VehicleKey is null&&_sim.DriverOwnerFor(train).IsLive(),null);
                ResumeShell("execute source deferred driver release");
            });
            Step("wait original deferred release "+map,done:()=>train is not null&&
                !_sim!.DriverOwnerFor(train).IsLive(),max:900);
            Step("prove actual driver release and reacquire "+map,()=>
            {
                PauseShell("source driver release complete");
                var world=_sim!;var actual=train??throw new InvalidDataException("No restored driver manager.");
                RecordShellCheck("normal "+(cold?"cold ":"")+"native post releases local manager "+map,
                    !world.DriverOwnerFor(actual).IsLive()&&driver!.VehicleKey is null,null);
                if(!_gslHost!.SetDriverLocation(driver!,receipt!.Vehicle,out string? error))throw new InvalidDataException(error);
                RecordShellCheck("normal reacquisition waits for native post "+map,
                    !world.DriverOwnerFor(actual).IsLive()&&driver!.VehicleKey==receipt.Vehicle,null);
                ResumeShell("execute source deferred driver reacquisition");
            });
            Step("wait original deferred acquisition "+map,done:()=>train is not null&&
                _sim!.DriverOwnerFor(train).IsLive(),max:900);
            Step("prove native owner and current source queues "+map,()=>
            {
                PauseShell("native owner reacquired");
                RecordShellCheck("normal "+(cold?"cold ":"")+"native post reacquires exact manager "+map,
                    _sim!.DriverOwnerFor(train!).IsLive()&&driver!.VehicleKey==receipt!.Vehicle,null);
                RecordShellCheck("live native driver bridge has no refused callbacks "+map,
                    _nativeSession is{Suspended:false}&&_gslHost is{Available:true,NativeDriverCallsRefused:0}&&
                    _gslHost.VmErrors.Count==0,string.Join(";",_gslHost!.VmErrors));
                if(cold)return;
                if(!train!.TryManualCommand(0,false,out string error)||
                   !train.TrySetTrainBrake(TrainBrakeLevel.Release,out error)||
                   !train.TrySetIndependentBrake(0,out error)||
                   !train.TrySetHandbrake(false,out error)||
                   !train.TryManualCommand(.8f,false,out error))throw new InvalidDataException(error);
                ResumeShell("ordinary player DCC command for moving ownership release");
            });
            if(!cold)
            {
                Step("wait actual native controlled movement "+map,done:()=>train is not null&&
                    MathF.Abs(train.Speed)>.2f&&train.Physics.EngineControls.Graph.State.Stop==0,max:2400);
                Step("release original driver while physically moving "+map,()=>
                {
                    PauseShell("moving source driver release");
                    var state=train!.Physics.EngineControls.Graph.State;
                    RecordShellCheck("new local owner drives actual native train "+map,
                        MathF.Abs(train.Speed)>.2f&&state.Stop==0&&state.Demand>.1f,
                        JsonSerializer.Serialize(new{train.Speed,state.Stop,state.Mode,state.Demand}));
                    if(!_gslHost!.SetDriverLocation(driver!,null,out string? error))throw new InvalidDataException(error);
                    RecordShellCheck("moving driver release remains phase-correct "+map,
                        _sim!.DriverOwnerFor(train).IsLive()&&state.Hold==0,null);
                    ResumeShell("native ownership-loss callback while moving");
                });
                Step("wait moving reference-loss hold "+map,done:()=>train is not null&&
                    !_sim!.DriverOwnerFor(train).IsLive()&&train.Physics.EngineControls.Graph.State.Hold==1,max:900);
                Step("prove moving original ownership-loss policy "+map,()=>
                {
                    PauseShell("moving ownership release proved");
                    RecordShellCheck("actual moving release publishes original manager Hold "+map,
                        !_sim!.DriverOwnerFor(train!).IsLive()&&train!.Physics.EngineControls.Graph.State.Hold==1,null);
                    RecordShellCheck("moving native driver release keeps world and source active "+map,
                        _nativeSession is{Suspended:false}&&_gslHost is{Available:true,NativeDriverCallsRefused:0}&&
                        _gslHost.VmErrors.Count==0,string.Join(";",_gslHost!.VmErrors));
                });
            }
        }
    }
}
