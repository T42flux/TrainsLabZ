using System.Text.Json;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private void BuildAuthoredLifecycleScenario()=>BuildAuthoredLifecycleAcceptance(false);
    private void BuildAuthoredLifecycleColdRestoreScenario()=>BuildAuthoredLifecycleAcceptance(true);
    private void BuildAuthoredLifecycleAcceptance(bool cold)
    {
        void Step(string name,Action? run=null,Func<bool>? done=null,int max=1800)
            =>_shellSteps.Enqueue(new(){Name=name,Run=run,Done=done,MaxFrames=max});
        foreach(var source in new[]{("outback-australia","447264-100021",7),("british-midlands","447264-100011",5),("usa-city-and-country","447264-100007",5)})
        {
            string map=source.Item1,id=source.Item2;int expected=source.Item3;
            string? driverKey=null;SessionSnapshotDoc? saved=null;double resumeClock=0;
            Step("load selected original Free Drive "+map,()=>BeginShellLoad(_shellMenu!.Sessions(map).Single(s=>s.AuthoredProfileId==id)));
            Step("wait for selected authored native world "+map,done:()=>_shellState==ShellStateKind.Driver,max:4800);
            Step("resume original child startup "+map,()=>ResumeShell("source lifecycle acceptance"));
            Step("wait for original powered-driver creation "+map,done:()=>_clock>=1&&_sim!.Trains.Count(t=>t.Driver is{SourceVmOwned:true})==expected,max:2400);
            Step((cold?"restore":"save")+" original active driver graph "+map,()=>
            {
                PauseShell("source lifecycle ordinary save acceptance");
                var world=_sim!;var host=_gslHost??throw new InvalidDataException("No live authored VM.");
                RecordShellCheck("normal window resumes exact selected source lifecycle "+map,host.CurrentSession is{Success:true,LifecycleStarted:true} p&&p.Id==id,null);
                RecordShellCheck("normal source startup assigns all original powered trains "+map,
                    world.Trains.Count(t=>t.Driver is{SourceVmOwned:true})==expected&&
                    world.Trains.Where(t=>t.Vehicles.All(v=>v.Spec.OriginalDccDisabledByte!=0)).All(t=>t.Driver is null),"drivers="+expected);
                RecordShellCheck("normal driver instances remain independent "+map,
                    world.Trains.Where(t=>t.Driver is not null).Select(t=>t.Driver!.IdentityKey).Distinct().Count()==expected,null);
                using(var runtime=JsonDocument.Parse(host.CaptureSessionRuntime()))
                {
                    var gaps=runtime.RootElement.GetProperty("unprovenHosts").EnumerateArray().Where(x=>
                        x.GetProperty("className").GetString() is "World" or "World1"&&
                        x.GetProperty("method").GetString() is "SetGameTime" or "SetGameTimeRate" or "SetWeather" or "SetDCCMode" or "SetDerailLevel").ToArray();
                    RecordShellCheck("reached original world setters have authoritative owners "+map,gaps.Length==0,JsonSerializer.Serialize(gaps));
                    File.WriteAllText(Path.Combine(_options.StateDir??".","authored-runtime-"+id+(cold?"-cold":"")+".json"),runtime.RootElement.GetRawText());
                }
                if(!cold)
                {
                    var driver=world.Trains.First(t=>t.Driver is{SourceVmOwned:true}).Driver!;driverKey=driver.IdentityKey;
                    var commands=new[]{new DriverCommandState{Kuid="-3:10090",Label="Wait",Properties=JsonSerializer.SerializeToElement(new{timeToWait=2.0})},
                        new DriverCommandState{Kuid="-3:10090",Label="Wait",Properties=JsonSerializer.SerializeToElement(new{timeToWait=3.0})}};
                    if(!host.SetDriverQueue(driver,commands,false,out string? error)||!host.SetDriverRunning(driver,true,out error))throw new InvalidDataException(error);
                    RecordShellCheck("normal compiled source schedule starts before save "+map,driver.Running&&driver.Commands.Count==2,null);
                    if(!SaveShellSession())throw new InvalidDataException(_shellMessage);
                }
                saved=SnapshotStore.Load(ShellSavePath,out string loadError)??throw new InvalidDataException(loadError);
                using(var checkpoint=JsonDocument.Parse(saved.VmStatics??throw new InvalidDataException("No saved source graph.")))
                    RecordShellCheck("ordinary save captures the current authoritative source clock "+map,
                        Math.Abs(checkpoint.RootElement.GetProperty("clock").GetDouble()-saved.SimClock)<1e-8,
                        "world="+saved.SimClock.ToString("R")+" vm="+checkpoint.RootElement.GetProperty("clock").GetRawText());
                driverKey??=saved.Trains.First(t=>t.Driver is{SourceVmOwned:true,Running:true}).Driver!.IdentityKey;
                var old=world;LoadShellSession();
                RecordShellCheck("ordinary "+(cold?"fresh-process ":"")+"load replaces actual authored world "+map,!ReferenceEquals(old,_sim),_shellMessage);
                if(ReferenceEquals(old,_sim))throw new InvalidDataException(_shellMessage);
                var now=_sim!.Trains.Where(t=>t.Driver is not null).ToDictionary(t=>t.Driver!.IdentityKey,t=>t.Driver!);
                RecordShellCheck("ordinary save retains exact driver identity and active source queue "+map,
                    saved.Trains.Where(t=>t.Driver is not null).All(t=>now.TryGetValue(t.Driver!.IdentityKey,out var d)&&
                        JsonSerializer.Serialize(d)==JsonSerializer.Serialize(t.Driver)),null);
                RecordShellCheck("ordinary load binds current native owners "+map,_nativeSession is{Suspended:false,Origin:NativeNormalSessionOrigin.Restored}&&
                    ReferenceEquals(_nativeSession.World,_sim)&&_sim.NativeDrivers.Drivers.Any(d=>d.IdentityKey==driverKey),null);
                RecordShellCheck("ordinary load retains current native identity population "+map,
                    saved.Native is not null&&_nativeSession!.CaptureContinuation("").World.ObjectIdentities.OrderBy(x=>x.Key).SequenceEqual(saved.Native.World.ObjectIdentities.OrderBy(x=>x.Key)),null);
                resumeClock=_clock;ResumeShell("source lifecycle cold queue continuation");
            });
            Step("wait for saved original queue continuation "+map,done:()=>_sim!.Trains.Any(t=>t.Driver is{} d&&d.IdentityKey==driverKey&&d.Commands.Count==0&&!d.Running),max:2400);
            Step("prove saved original queue completion "+map,()=>
            {
                PauseShell("source lifecycle continuation proved");
                var driver=_sim!.Trains.Single(t=>t.Driver?.IdentityKey==driverKey).Driver!;
                RecordShellCheck("normal "+(cold?"fresh-process ":"")+"source queue continues to completion "+map,
                    driver.Commands.Count==0&&!driver.Running&&_clock-resumeClock>=5,null);
                RecordShellCheck("normal source callback channel has no refusals "+map,_gslHost!.Available&&_gslHost.NativeDriverCallsRefused==0&&_gslHost.VmErrors.Count==0,
                    string.Join(";",_gslHost.VmErrors));
                File.WriteAllText(Path.Combine(_options.StateDir??".","authored-lifecycle-"+id+(cold?"-cold":"")+".json"),JsonSerializer.Serialize(new{
                    schema="source-authored-normal-lifecycle/1",map,id,cold,drivers=expected,driverKey,clock=_clock,resumeClock,
                    boundary="Normal window load, original compiled FreeDrive startup/driver queue, ordinary full VM+native save/load and continued source scheduling. Full scenario objectives, native mobile ACS import, navigation and visual/audio parity are separate."},new JsonSerializerOptions{WriteIndented=true}));
            });
        }
    }
}
