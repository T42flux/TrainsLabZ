using System.Reflection;
using System.Text.Json;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    // Normal selected-profile startup and real time. No accelerated mission
    // pump, injected arrivals, changed physics or headless presentation leaves.
    private void BuildNaturalRunaround83Scenario()
    {
        const string sid="447264-100021";
        double started=0,lastSample=-1;
        string driverKey="",locomotive="",target="";uint? scriptIdentity=null;
        string[] original=[],locomotives=[];var samples=new List<object>();
        DriverAssignment Driver()=>_sim!.NativeDrivers.Drivers.Single(d=>d.IdentityKey==driverKey);
        TrainVehicle Car(string key)=>_sim!.NativeWorld!.MovementWorldOrder.Single(c=>c.SourceKey==key);
        NativeProductionWorld.Manager Manager()=>_sim!.NativeWorld!.Managers.Single(m=>m.Members.Contains(Car(locomotive)));
        object? Domains()=>typeof(GslHost).GetMethod("CaptureDirectDriverDomains83",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(_gslHost,null);
        void Evidence(string phase)
        {
            Directory.CreateDirectory(_options.StateDir!);
            File.WriteAllText(Path.Combine(_options.StateDir!,"runaround-"+phase+".json"),JsonSerializer.Serialize(new{
                clock=_clock,started,driverKey,locomotive,target,original,locomotives,samples,
                driver=driverKey==""?null:new{Driver().Running,Driver().Refusal,Driver().VehicleKey,Driver().Index,count=Driver().Commands.Count},
                session=JsonSerializer.Deserialize<JsonElement>(_gslHost!.CaptureSessionRuntime()),domains=Domains(),
                native=_sim!.NativeWorld!.Managers.Select(m=>new{identity=m.Clone?.ManagerIdentity??m.Train.NativeIdentity,
                    members=m.Members.Select(c=>new{c.SourceKey,c.Name,coordinate=c.SourceGeometry!.Coordinate}),
                    m.ManagerGraph.State.ControlType,m.ManagerGraph.State.Hold,m.ManagerGraph.State.Stop,
                    m.ManagerGraph.State.TargetObject,m.ManagerGraph.State.LimitingObject})
            },new JsonSerializerOptions{WriteIndented=true}));
        }
        void Step(string name,Action? run=null,Func<bool>? done=null,int max=120000)
            =>_shellSteps.Enqueue(new(){Name=name,Run=run,Done=done,MaxFrames=max});
        Step("load actual Free Drive for Run Around",()=>
        {
            _shellSettings.AutoPauseOnFocusLoss=false;_shellFocus=true;
            BeginShellLoad(_shellMenu!.Sessions("outback-australia").Single(s=>s.AuthoredProfileId==sid));
        });
        Step("wait actual selected-profile DriverSetup",done:()=>
        {
            if(_shellState==ShellStateKind.Error)throw new InvalidDataException(_shellMessage);
            if(_shellState!=ShellStateKind.Driver||_gslHost?.DirectSessionRuntime83 is not{}runtime||!runtime.Sessions.TryGetValue(sid,out var session))return false;
            var setup=session.Rules.Values.Single(r=>r.ClassName=="DriverSetupRule");
            if(setup.State is CompiledSessionRuleState83.Faulted or CompiledSessionRuleState83.Refused)throw new InvalidDataException(setup.LastError);
            return setup.State==CompiledSessionRuleState83.Ended;
        });
        Step("request Run Around on actual source train",()=>
        {
            PauseShell("natural Run Around setup");
            var train=_sim!.Trains.Single(t=>!t.Consumed&&t.Name=="VR S blue 1");
            var car=train.Vehicles.First(c=>c.Spec.OriginalDccDisabledByte==0);locomotive=car.SourceKey;
            var driver=train.Driver;string? error=null;
            if(driver is not{SourceVmOwned:true})
            {
                if(!_gslHost!.CreateDriver("-3:10229",out driver,out error)||driver is null)throw new InvalidDataException(error);
                if(!_gslHost.SetDriverLocation(driver,car.SourceKey,out error))throw new InvalidDataException(error);
            }
            driverKey=driver.IdentityKey;scriptIdentity=driver.NativeScriptIdentity;
            var owner=Manager();original=owner.Members.Select(c=>c.SourceKey).ToArray();
            target=owner.Members[0].SourceKey==locomotive?original[^1]:original[0];
            locomotives=owner.Members.Where(c=>typeof(GslHost).GetMethod("DirectPartOfLocomotive83",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(_gslHost,new object[]{c})is true).Select(c=>c.SourceKey).ToArray();
            if(!_gslHost!.SetDriverQueue(driver,new[]{new DriverCommandState{Kuid="-3:10083",Label="Run Around",Properties=JsonSerializer.SerializeToElement(new{})}},false,out error)||
                !_gslHost.SetDriverRunning(driver,true,out error))throw new InvalidDataException(error);
            var row=CurrentDriverRosterRows().Single(r=>r.Driver.IdentityKey==driverKey);
            SelectRosterTarget(row.Target);SelectDriverCamera("Chase view");started=_clock;
            Evidence("started");ResumeShell("natural Run Around driving");
        });
        Step("observe natural Run Around without acceleration",done:()=>
        {
            if(_nativeSession is not{Suspended:false}||_sim?.NativeWorld is null)throw new InvalidDataException("Natural Run Around lost its native world.");
            if(_clock-lastSample>=1)
            {
                var manager=Manager();var state=manager.ManagerGraph.State;lastSample=_clock;
                samples.Add(new{clock=_clock,driver=Driver().Running,Driver().Refusal,coordinate=Car(locomotive).SourceGeometry!.Coordinate,
                    manager=manager.Clone?.ManagerIdentity??manager.Train.NativeIdentity,count=manager.Members.Count,
                    state.ControlType,state.Demand,state.Stop,state.Hold,state.TargetObject,state.LimitingObject,domains=Domains()});
            }
            return !Driver().Running||_clock-started>=420;
        });
        Step("record physical Run Around result",()=>
        {
            Evidence("finished");var driver=Driver();var manager=Manager();var targetMotion=Car(target).SourceGeometry!.Motion;
            bool opposite=locomotives.Select(Car).Any(c=>c.SourceGeometry is{}g&&
                (g.Motion.FrontConnected&&ReferenceEquals(g.Motion.Front,targetMotion)||g.Motion.RearConnected&&ReferenceEquals(g.Motion.Rear,targetMotion)));
            RecordShellCheck("actual selected Free Drive lifecycle is active",_gslHost!.CurrentSession is{Active:true,LifecycleStarted:true},null);
            RecordShellCheck("Run Around keeps actual source driver identity",driver.NativeScriptIdentity==scriptIdentity&&driver.VehicleKey==locomotive,null);
            RecordShellCheck("Run Around consumes source queue after native completion",!driver.Running&&driver.Commands.Count==0&&driver.Refusal is null,driver.Refusal);
            RecordShellCheck("Run Around rejoins exactly its original vehicles",manager.Members.Select(c=>c.SourceKey).Order().SequenceEqual(original.Order()),null);
            RecordShellCheck("Run Around joins its source opposite-end vehicle",opposite,target);
            RecordShellCheck("ordinary Run Around retains installed native simulation",_nativeSession is{Suspended:false}&&_sim!.NativeWorld is not null,null);
        });
    }
}
