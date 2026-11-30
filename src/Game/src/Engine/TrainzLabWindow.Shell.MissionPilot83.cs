using System.Reflection;
using System.Text.Json;
using TrainzLab.Assets;
using OpenTK.Windowing.Common;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    // The fixture changes real native positions/membership, never rule score,
    // condition flags or terminal results. Ordinary save/load owns continuation.
    private bool _missionScenarioPumping83;
    private bool _missionFastLabel83;
    private void PumpMissionAcceptance83(Func<bool> done)
    {
        // Explicit automation only. Ordinary gameplay and unflagged visible
        // tests retain wall-clock cadence, with no extra update recursion.
        if(_missionScenarioPumping83||Environment.GetEnvironmentVariable("TRAINZLAB_MISSION_FAST83")!="1"||
            _shellScenario?.StartsWith("mission-",StringComparison.Ordinal)!=true)return;
        if(!_missionFastLabel83){Title="TrainzLab build-83 — ACCELERATED MISSION TEST";_missionFastLabel83=true;}
        _missionScenarioPumping83=true;
        try
        {
            for(int n=0;n<12&&!done()&&_shellState==ShellStateKind.Driver;n++)
                OnUpdateFrame(new FrameEventArgs(SimulationCadence.SecondsPerStep));
        }
        finally{_missionScenarioPumping83=false;}
    }

    private void BuildMissionPilot83Scenario(bool cold=false)
    {
        const string sid="447264-100006";string? driverKey=null;double started=0,savedScore=0;
        void Step(string name,Action? run=null,Func<bool>? done=null,int max=3000)=>_shellSteps.Enqueue(new(){Name=name,Run=run,Done=done is null?null:()=>
        {
            PumpMissionAcceptance83(done);return done();
        },MaxFrames=max});
        CompiledSessionInstance83? lastSession=null;
        CompiledSessionInstance83 Session()
        {
            var current=_gslHost?.DirectSessionRuntime83?.Sessions.GetValueOrDefault(sid);
            return lastSession=current??lastSession??throw new InvalidDataException("No actual Shunt session exists.");
        }
        double Score()=>Session().Statics.TryGetValue("variable:score",out var v)?Convert.ToDouble(v):0;
        void Evidence(string phase)
        {
            var s=Session();string dir=_options.StateDir!;Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir,"mission-pilot-"+phase+".json"),JsonSerializer.Serialize(new{sid,_clock,s.State,s.Result,score=Score(),s.FaultCode,s.ActivationOrder,
                native=_sim?.NativeWorld?.Managers.Select(m=>new{names=m.Members.Select(c=>c.Name),coordinates=m.Members.Select(c=>c.SourceGeometry!.Coordinate)}),triggers=_nativeSession?.TrackTriggers.Capture(),ai=_gslHost?.EnsureCompiledAi()?.Capture(),rules=s.Rules.Values.Select(r=>new{r.RuleIndex,r.ClassName,r.State,r.Pc,r.LastError}),drivers=_sim?.NativeDrivers.Drivers.Select(d=>new{d.IdentityKey,d.VehicleKey,d.Running,d.Refusal,commands=d.Commands.Select(c=>c.Kuid)})},new JsonSerializerOptions{WriteIndented=true}));
        }
        void Check(string label,bool ok)=>RecordShellCheck(label,ok,"score="+Score()+" clock="+_clock);
        Step("load original Shunt objective population",()=>
        {
            if(cold)
            {
                string file=Environment.GetEnvironmentVariable("TRAINZLAB_MISSION_SAVE83")??throw new InvalidDataException("Cold mission test requires the retained checkpoint path.");
                if(!File.Exists(file))throw new FileNotFoundException("Cold mission checkpoint is absent.",file);
                _browserPendingRestore=Path.GetFullPath(file);
            }
            _shellSettings.AutoPauseOnFocusLoss=false;_shellSettings.VSync=false;ApplyShellSettings();
            BeginShellLoad(_shellMenu!.Sessions("outback-australia").Single(s=>s.AuthoredProfileId==sid));
        });
        Step("wait for actual Shunt world",done:()=>
        {
            if(_shellState==ShellStateKind.Error)throw new InvalidDataException("Shunt startup: "+_shellMessage);
            if(cold&&_shellMessage.StartsWith("Load refused:"))throw new InvalidDataException(_shellMessage);
            return _shellState==ShellStateKind.Driver||cold&&_shellState==ShellStateKind.Paused;
        },max:4800);
        if(!cold)
        {
        Step("start original mission roots",()=>{_shellSettings.AutoPauseOnFocusLoss=false;_shellSettings.VSync=false;ApplyShellSettings();ResumeShell("mission pilot");started=_clock;});
        Step("wait for source crew initialization",done:()=>_clock-started>=1.2&&_sim!.NativeDrivers.Drivers.Count>0,max:2400);
        Step("inspect real mission start",()=>{Evidence("startup");Check("Shunt original roots remain active before objectives",Session().State==CompiledSessionState83.Active&&Score()==0);});
        Step("prepare all four native objective groups",()=>
        {
            PauseShell("native objective input fixture");
            // Park the original schedules through their real stop API while
            // preparing physical input. This fixture is not a natural drive.
            foreach(var d in _sim!.NativeDrivers.Drivers.Where(d=>d.Running).ToArray())
                if(!_gslHost!.SetDriverRunning(d,false,out string? error))throw new InvalidDataException(error);
            foreach(var t in _sim.Trains.Where(t=>!t.Consumed))
            {
                if(!t.TryManualCommand(0,false,out string error))throw new InvalidDataException(error);
                t.RestoreSnapshot(t.Direction,0,t.Distance,false,true,false);
                _sim.SetOriginalPortalVelocity83(t.NativeIdentity,0);
            }
            var groups=new List<TrainVehicle[]>();
            int[] triggers=[38,41,44,47],conditions=[39,42,45,48];
            for(int n=0;n<conditions.Length;n++)
            {
                var p=CompiledSessionProperties83.Object(Session().Entry.Rule(conditions[n])!);
                var required=SourceAuthoredTrainFilter83.Parse(CompiledSessionProperties83.Find(p,"traindef/")!.Value,"traindef/").Vehicles;
                var tp=CompiledSessionProperties83.Object(Session().Entry.Rule(triggers[n])!);
                var names=CompiledSessionProperties83.Find(CompiledSessionProperties83.Find(tp,"triggerslist/")!.Value,"triggerslist/triggerslist")!.Value.EnumerateObject().Select(x=>CompiledSessionProperties83.Scalar(x.Value)).ToArray();
                var target=_scene!.Assets.AuthoredObjects.First(o=>names.Contains(o.Name));
                var cars=required.Select(name=>_sim.Trains.Where(t=>!t.Consumed).SelectMany(t=>t.Vehicles).Single(v=>v.Name==name)).ToArray();
                MissionAssembleGroup83(cars,target.Coordinate);groups.Add(cars);
            }
            // Discover actual physical peers, then invoke the original retained
            // Vehicle.Couple endpoint on peers from the same requested group.
            // Explicit Couple is permitted after Decouple without the automatic
            // contact owner's drive-away arming requirement.
            _sim.LiveVehicleContacts!.Refresh(0);
            var byMotion=_sim.NativeWorld!.MovementWorldOrder.ToDictionary(c=>c.SourceGeometry!.Motion);
            foreach(var group in groups)
            foreach(var car in group)
            foreach(int end in new[]{1,2})
            {
                var motion=car.SourceGeometry!.Motion;var peer=end==1?motion.Front:motion.Rear;
                if(peer is null||(end==1?motion.FrontConnected:motion.RearConnected)||!byMotion.TryGetValue(peer,out var other)||!group.Contains(other))continue;
                if(!_sim.TryNativeCoupleEnd(car,end,out string reason))throw new InvalidDataException(reason);
            }
            foreach(var group in groups)
                Check("source Couple assembles exact objective members",_sim.NativeWorld.Managers.Any(m=>m.Members.Count==group.Length&&m.Members.ToHashSet().SetEquals(group)));
            ResumeShell("observe actual objective inputs");started=_clock;
        });
        Step("wait for all four actual authored scores",done:()=>
        {
            if(Session().Rules.Values.Any(r=>r.State==CompiledSessionRuleState83.Faulted)||_clock-started>5)
            {Evidence("score-failure");throw new InvalidDataException("Native objective inputs did not produce100 points, score="+Score());}
            return Score()==100;
        });
        Step("inspect all actual scoring children",()=>
        {
            Evidence("scored");Check("Shunt all four original score children contribute100",Score()==100&&new[]{40,43,46,49}.All(n=>Session().Rules.Values.Any(r=>r.RuleIndex==n&&r.State==CompiledSessionRuleState83.Waiting)));
        });
        Step("start real player AI queue before save",()=>
        {
            var driver=_sim!.NativeDrivers.Drivers.Single(d=>d.Name=="Andrew");driverKey=driver.IdentityKey;
            var queue=new[]{new DriverCommandState{Kuid="-3:10090",Label="Wait",Properties=JsonSerializer.SerializeToElement(new{timeToWait=4f})},new DriverCommandState{Kuid="-3:10090",Label="Wait",Properties=JsonSerializer.SerializeToElement(new{timeToWait=5f})}};
            if(!_gslHost!.SetDriverQueue(driver,queue,false,out string? error)||!_gslHost.SetDriverRunning(driver,true,out error))throw new InvalidDataException(error);started=_clock;
        });
        Step("let the real AI queue reach its wait",done:()=>_clock-started>=.5&&_sim!.NativeDrivers.Drivers.Single(d=>d.IdentityKey==driverKey).WaitUntil is not null);
        Step("ordinary save and warm resume mid objective",()=>
        {
            PauseShell("mission save checkpoint");Evidence("before-save");savedScore=Score();
            _browserSaveOverride=Path.Combine(_options.StateDir!,"mission-saves","shunt-active.json");
            if(!SaveShellSession())throw new InvalidDataException(_shellMessage);
            var old=_sim;LoadShellSession();Check("Shunt active mission save adopts a fresh native world",!ReferenceEquals(old,_sim));
            if(ReferenceEquals(old,_sim))throw new InvalidDataException(_shellMessage);
            Check("Shunt score and mission remain active through load",Score()==savedScore&&Session().State==CompiledSessionState83.Active);
            var driver=_sim!.NativeDrivers.Drivers.Single(d=>d.IdentityKey==driverKey);
            Check("Shunt executing AI queue retains canonical driver and head",driver.Running&&driver.Commands.Count==2&&driver.WaitUntil is not null);
            Evidence("warm-resumed");started=_clock;ResumeShell("continue saved source queue");
        });
        }
        else
        {
            Step("inspect ordinary fresh-process mission resume",()=>
            {
                Check("cold browser restore retains all100 points and active mission",_lastShellRestoreSucceeded83&&Score()==100&&Session().State==CompiledSessionState83.Active);
                var driver=_sim!.NativeDrivers.Drivers.Single(d=>d.Name=="Andrew");driverKey=driver.IdentityKey;
                Check("cold browser restore retains executing source queue deadline",driver.Running&&driver.Commands.Count==2&&driver.WaitUntil is not null);
                Evidence("cold-resumed");started=_clock;ResumeShell("continue cold saved source queue");
            });
        }
        Step("saved AI queue really completes",done:()=>_sim!.NativeDrivers.Drivers.Single(d=>d.IdentityKey==driverKey)is{Running:false,Commands.Count:0},max:3000);
        Step("inspect completed saved AI queue",()=>Check("Shunt saved queue continues rather than restarting mission",_clock-started>5&&Score()==100));
        Step("finish train at original final detector",()=>
        {
            PauseShell("place native final stop");var target=_scene!.Assets.AuthoredObjects.Single(o=>o.Name=="T4S Detector");
            var car=_sim!.Trains.Where(t=>!t.Consumed).SelectMany(t=>t.Vehicles).Single(c=>c.Name=="QR 2100 Class 1");
            var train=_sim.Trains.Single(t=>!t.Consumed&&t.Vehicles.Contains(car));MissionPlaceGroup83(train.Vehicles,target.Coordinate);ResumeShell("source final stop");started=_clock;
        });
        Step("wait for original final stop condition",done:()=>Session().ActivationOrder.Any(id=>Session().Rules[id].RuleIndex==51),max:3000);
        Step("produce actual native movement before final stop",()=>
        {
            var train=_sim!.Trains.Single(t=>!t.Consumed&&t.Vehicles.Any(c=>c.Name=="QR 2100 Class 1"));
            _sim.SetOriginalPortalVelocity83(train.NativeIdentity,.5f);
            started=_clock;
        });
        Step("wait for actual native StartedMoving state",done:()=>_sim!.Trains.Single(t=>!t.Consumed&&t.Vehicles.Any(c=>c.Name=="QR 2100 Class 1")).Physics.EngineControls.Graph.State.Started!=0,max:1200);
        Step("request original gentle stop",()=>
        {
            var train=_sim!.Trains.Single(t=>!t.Consumed&&t.Vehicles.Any(c=>c.Name=="QR 2100 Class 1"));
            _sim.NativeDrivers.Apply("gentle-stop",JsonSerializer.SerializeToElement(new{nativeIdentity=train.NativeIdentity}));
        });
        Step("wait for mission completion graph",done:()=>Session().State is CompiledSessionState83.Complete or CompiledSessionState83.Failed,max:12000);
        Step("inspect full source terminal path",()=>
        {
            Evidence("terminal");Check("Shunt finishes through original EndScenario57",Session().State==CompiledSessionState83.Complete&&Session().ActivationOrder.Any(id=>Session().Rules[id].RuleIndex==57));
            Check("Shunt source completion preserves all100 points",Score()==100);
        });
    }

    private void MissionAssembleGroup83(IReadOnlyList<TrainVehicle> cars,NativeTrackCoordinate target)
    {
        var world=_sim!;var singles=new List<Train>();
        foreach(var car in cars)
        {
            var train=world.Trains.Single(t=>!t.Consumed&&t.Vehicles.Contains(car));
            if(train.Driver is {Running:true} driver&&!_gslHost!.SetDriverRunning(driver,false,out string? stopError))throw new InvalidDataException(stopError);
            if(!train.TryManualCommand(0,false,out string stopReason))throw new InvalidDataException(stopReason);
            train.RestoreSnapshot(train.Direction,0,train.Distance,false,true,false);
            int index=train.Vehicles.IndexOf(car);
            if(index>0){if(!world.TryNativeSplit(train,index,out var tail,out string reason)||tail is null)throw new InvalidDataException(reason);train=tail;}
            if(train.Vehicles.Count>1&&!world.TryNativeSplit(train,1,out _,out string reason2))throw new InvalidDataException(reason2);
            singles.Add(train);
        }
        MissionPlaceGroup83(cars,target);
        // Retain separate managers until source peer discovery and the registered
        // Vehicle.Couple calls above perform the real native membership changes.
        RecordShellCheck("mission fixture retains exact native source members",singles.SelectMany(t=>t.Vehicles).Select(c=>c.SourceKey).ToHashSet().SetEquals(cars.Select(c=>c.SourceKey)),null);
    }
    private void MissionPlaceGroup83(IReadOnlyList<TrainVehicle> cars,NativeTrackCoordinate target)
    {
        var world=_sim!;var route=world.AuthoredGeometry!.Route.Route;var geometry=world.AuthoredGeometry.Geometry;
        var spans=cars.Select(c=>c.SourceGeometry!.Offsets).ToArray();
        var slack=cars.Select(c=>c.Spec.MaxCouplerGap).ToArray();
        IReadOnlyList<NativeTrackCoordinate>? coords=null;
        foreach(bool flip in new[]{false,true})try
        {
            var anchor=target;
            if(flip){route.TryLength(anchor.Edge,out float length);anchor=anchor with{Distance=length-anchor.Distance,Flipped=!anchor.Flipped};}
            var front=NativeTrackTraversal.Advance(route,anchor,spans[0].FrontCoupler);
            if(front.Completed)coords=NativeQuickDrivePlacement.FactoryCoordinates(route,front.Coordinate,spans,slack);
            if(coords is not null)break;
        }catch(InvalidDataException){ }
        if(coords is null)throw new InvalidDataException("Original objective group does not fit its target source track.");
        var rail=new NativeRailPoseMap(_scene!.Assets,world.Network,route);
        var publish=typeof(NativeSourceVehicleGeometry).GetMethod("PublishCoordinate",BindingFlags.Instance|BindingFlags.NonPublic)!;
        for(int i=0;i<cars.Count;i++)
        {
            var car=cars[i];var coordinate=coords[i];
            if(world.PhysicalMembership!.ControlOrientation(car)!=0){route.TryLength(coordinate.Edge,out float length);coordinate=coordinate with{Distance=length-coordinate.Distance,Flipped=!coordinate.Flipped};}
            car.SourceGeometry!.Motion.MomentumKgMps=0;
            // Match the normal Move publication boundary: invalidate source
            // lazy point/curve caches before changing a fixture coordinate.
            car.SourceGeometry.State.RefreshFlags=0;
            publish.Invoke(geometry,new object[]{car.SourceGeometry,coordinate});
            if(!rail.TryResolve(coordinate,out var pose)||!rail.TryResolveDirected(coordinate,true,out var axis))throw new InvalidDataException("Objective placement has no rail projection.");
            if(!rail.TryResolveDirected(coords[i],false,out var managerAxis))throw new InvalidDataException("No native manager rail direction.");
            pose.Dir=managerAxis.Dir;car.Pose=pose;car.Reversed=axis.Dir==pose.Dir;
        }
    }
    private void BuildMissionNavigation83Scenario(bool cold=false)
    {
        const string sid="447264-100006";string? driverKey=null;double started=0;
        NativeTrackCoordinate savedCoordinate=default;long savedPlans=0;
        Train Train()=>_sim!.Trains.Single(t=>!t.Consumed&&t.Vehicles.Any(c=>c.Name=="SAR 930 Class 1"));
        DriverAssignment Driver()=>_sim!.NativeDrivers.Drivers.Single(d=>d.IdentityKey==driverKey);
        void Check(string name,bool ok,string? detail=null)=>RecordShellCheck(name,ok,detail);
        void Evidence(string phase)
        {
            var train=Train();var state=train.Physics.EngineControls.Graph.State;
            File.WriteAllText(Path.Combine(_options.StateDir!,"navigation-"+phase+".json"),JsonSerializer.Serialize(new{
                _clock,driverKey,Driver().Running,Driver().Refusal,commands=Driver().Commands.Select(c=>c.Kuid),
                coordinate=train.Vehicles[0].SourceGeometry!.Coordinate,state.TargetObject,state.TargetArea,
                state.Stop,state.Hold,state.Demand,state.ControlType,state.Reverser,state.Limit,state.Scale,state.ExtraBrake,
                train.Speed,targetDistance=_sim!.TargetDistance(train),block=typeof(TrainSim).GetMethod("ReadAutopilotStopObject83",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(_sim,new object[]{train.NativeIdentity}),
                ai=_gslHost!.EnsureCompiledAi()!.Capture(),
                domain=typeof(GslHost).GetMethod("CaptureDirectDriverDomains83",BindingFlags.Instance|BindingFlags.NonPublic)!.Invoke(_gslHost,null)
            },new JsonSerializerOptions{WriteIndented=true}));
        }
        void Step(string name,Action? run=null,Func<bool>? done=null,int max=6000)=>_shellSteps.Enqueue(new(){Name=name,Run=run,Done=done is null?null:()=>{PumpMissionAcceptance83(done);return done();},MaxFrames=max});
        Step("load original native navigation population",()=>
        {
            if(cold)_browserPendingRestore=Path.GetFullPath(Environment.GetEnvironmentVariable("TRAINZLAB_MISSION_SAVE83")??throw new InvalidDataException("Cold navigation test requires its ordinary save."));
            _shellSettings.AutoPauseOnFocusLoss=false;_shellSettings.VSync=false;ApplyShellSettings();
            BeginShellLoad(_shellMenu!.Sessions("outback-australia").Single(s=>s.AuthoredProfileId==sid));
        });
        Step("wait for actual native navigation world",done:()=>
        {
            if(_shellState==ShellStateKind.Error||_shellMessage.StartsWith("Load refused:"))throw new InvalidDataException(_shellMessage);
            return _shellState==ShellStateKind.Driver||cold&&_shellState==ShellStateKind.Paused;
        });
        if(!cold)
        {
            Step("start source mission before navigation",()=>{ResumeShell("navigation acceptance");started=_clock;});
            Step("wait for real source crew",done:()=>_clock-started>=1.2&&_sim!.NativeDrivers.Drivers.Count>0);
            Step("request real three-junction native navigation",()=>
            {
                foreach(var d in _sim!.NativeDrivers.Drivers.Where(d=>d.Running).ToArray())
                    if(!_gslHost!.SetDriverRunning(d,false,out string? error))throw new InvalidDataException(error);
                foreach(var t in _sim.Trains.Where(t=>!t.Consumed))
                    if(!t.TryManualCommand(0,false,out string error))throw new InvalidDataException(error);
                var train=Train();train.TrySetHandbrake(false,out _);train.TrySetTrainBrake(TrainBrakeLevel.Release,out _);
                if(!_gslHost!.CreateDriver("-3:10229",out var driver,out string? reason)||driver is null||
                    !_gslHost.SetDriverLocation(driver,train.Vehicles.First(c=>c.Spec.Powered).SourceKey,out reason))throw new InvalidDataException(reason);
                driverKey=driver.IdentityKey;
                var queue=new[]{new DriverCommandState{Kuid="-3:10149",Label="Navigate to Yard Main Westbound",Properties=JsonSerializer.SerializeToElement(new{trackmarkName="Yard Main Westbound"})}};
                if(!_gslHost.SetDriverQueue(driver,queue,false,out reason)||!_gslHost.SetDriverRunning(driver,true,out reason))throw new InvalidDataException(reason);
                started=_clock;
            });
            Step("wait for genuine AI movement before save",done:()=>Math.Abs(Train().Speed)>.3&&Train().Physics.EngineControls.Graph.State.TargetObject!=0);
            Step("ordinary save and restore during native AI trip",()=>
            {
                PauseShell("active navigation checkpoint");savedCoordinate=Train().Vehicles[0].SourceGeometry!.Coordinate;
                savedPlans=_gslHost!.EnsureCompiledAi()!.Capture().Counters.Plans;Evidence("before-save");
                _browserSaveOverride=Path.Combine(_options.StateDir!,"mission-saves","navigation-active.json");
                if(!SaveShellSession())throw new InvalidDataException(_shellMessage);
                var old=_sim;LoadShellSession();
                Check("active navigation warm load adopts a fresh native world",!ReferenceEquals(old,_sim));
                if(ReferenceEquals(old,_sim))throw new InvalidDataException(_shellMessage);
                Check("active navigation retains exact saved coordinate",Train().Vehicles[0].SourceGeometry!.Coordinate==savedCoordinate);
                Check("active navigation retains current queue and target",Driver().Running&&Driver().Commands.Count==1&&Train().Physics.EngineControls.Graph.State.TargetObject!=0);
                Check("active navigation retains the already committed plan",_gslHost!.EnsureCompiledAi()!.Capture().Counters.Plans==savedPlans);
                Evidence("warm-resumed");ResumeShell("continue saved AI navigation");
            });
        }
        else
        {
            Step("inspect ordinary fresh-process navigation restore",()=>
            {
                var train=Train();driverKey=_sim!.NativeDrivers.Drivers.Single(d=>d.VehicleKey is{} key&&train.Vehicles.Any(c=>c.SourceKey==key)&&d.Running).IdentityKey;
                Check("cold navigation browser restore succeeds",_lastShellRestoreSucceeded83);
                Check("cold navigation retains queue and physical target",Driver().Running&&Driver().Commands.Count==1&&train.Physics.EngineControls.Graph.State.TargetObject!=0);
                savedPlans=_gslHost!.EnsureCompiledAi()!.Capture().Counters.Plans;Evidence("cold-resumed");ResumeShell("continue cold saved AI navigation");
            });
        }
        Step("complete real resumed AI navigation",run:()=>started=_clock,done:()=>
        {
            if(_clock-started>120)
            {Evidence("stalled");throw new InvalidDataException("Actual resumed AI navigation failed to reach its source target within120 native seconds.");}
            return !Driver().Running||Driver().Refusal is not null;
        },max:12000);
        Step("inspect native resumed target arrival",()=>
        {
            Evidence("completed");var ai=_gslHost!.EnsureCompiledAi()!.Capture();
            Check("resumed AI receives native arrival and consumes original queue",!Driver().Running&&Driver().Commands.Count==0&&Driver().Refusal is null,Driver().Refusal);
            Check("resumed navigation avoids duplicate plan execution",ai.Counters.Plans==savedPlans);
            Check("actual native trip remains installed",_nativeSession is{Suspended:false}&&_sim!.NativeWorld is not null);
            Check("mission remains active across moving AI save",_gslHost.DirectSessionRuntime83!.Sessions[sid].State==CompiledSessionState83.Active);
        });
    }

    private void BuildMissionPassenger83Scenario()
    {
        const string sid="447264-100004";double started=0;CompiledSessionInstance83? retained=null;
        CompiledSessionInstance83 Session()=>retained=_gslHost?.DirectSessionRuntime83?.Sessions.GetValueOrDefault(sid)??retained??throw new InvalidDataException("No actual passenger mission.");
        double Variable(string name)=>Session().Statics.TryGetValue("variable:"+name,out var v)?Convert.ToDouble(v):0;
        Train Train()=>_sim!.Trains.Single(t=>!t.Consumed&&t.Vehicles.Any(c=>c.Name=="BR Class 37 yellow 1"));
        void Evidence(string phase)=>File.WriteAllText(Path.Combine(_options.StateDir!,"passenger-"+phase+".json"),JsonSerializer.Serialize(new{_clock,Session().State,Session().Statics,Session().ActivationOrder,rules=Session().Rules.Values.Select(r=>new{r.RuleIndex,r.ClassName,r.State,r.Pc,r.LastError}),triggers=_nativeSession?.TrackTriggers?.Capture(),native=_sim?.NativeWorld?.Managers.Select(m=>new{manager=m.Clone?.ManagerIdentity??m.Train.NativeIdentity,names=m.Members.Select(c=>c.Name),coordinates=m.Members.Select(c=>c.SourceGeometry!.Coordinate),m.ManagerGraph.State.Stop,m.ManagerGraph.State.ControlType,m.ManagerGraph.State.Demand})},new JsonSerializerOptions{WriteIndented=true}));
        void Step(string name,Action? run=null,Func<bool>? done=null,int max=12000)=>_shellSteps.Enqueue(new(){Name=name,Run=run,Done=done is null?null:()=>
        {
            PumpMissionAcceptance83(done);
            if(Session().State is CompiledSessionState83.Failed||Session().Rules.Values.Any(r=>r.State==CompiledSessionRuleState83.Faulted))
            {Evidence("failed");throw new InvalidDataException("Actual passenger mission fault/failure.");}
            return done();
        },MaxFrames=max});
        // This fixture supplies physical arrival/stop inputs, never score or
        // condition results. Source randomized dwell times remain real waits.
        _shellSteps.Enqueue(new(){Name="load original passenger mission",Run=()=>
        {
            _shellSettings.AutoPauseOnFocusLoss=false;_shellSettings.VSync=false;ApplyShellSettings();
            BeginShellLoad(_shellMenu!.Sessions("british-midlands").Single(s=>s.AuthoredProfileId==sid));
        }});
        _shellSteps.Enqueue(new(){Name="wait for original passenger world",Done=()=>_shellState==ShellStateKind.Driver,MaxFrames=6000});
        Step("begin source passenger mission",()=>{ResumeShell("passenger mission acceptance");started=_clock;});
        Step("wait for original passenger crew",done:()=>_clock-started>1.2&&_sim!.NativeDrivers.Drivers.Count>0);
        Step("park original traffic for declared input fixture",()=>
        {
            foreach(var d in _sim!.NativeDrivers.Drivers.Where(d=>d.Running).ToArray())
                if(!_gslHost!.SetDriverRunning(d,false,out string? error))throw new InvalidDataException(error);
            foreach(var t in _sim.Trains.Where(t=>!t.Consumed))
                if(!t.TryManualCommand(0,false,out string reason))throw new InvalidDataException(reason);
            Evidence("startup");
            started=_clock;
        });
        // Clearing throttle does not stop all traffic instantly. Unrelated
        // source stop events can supersede the detector's pending train input.
        Step("wait for unrelated traffic to clear its stop events",done:()=>_clock-started>2&&
            _sim!.Trains.Where(t=>!t.Consumed).All(t=>t.Physics.EngineControls.Graph.State.Started==0));
        int n=0;
        foreach(string station in new[]{"S1 P1","S2 P2","S3 P1","S1 P1 End"})
        {
            int expected=++n*25;int stopRule=new[]{46,62,77,99}[n-1];
            Step("physical source arrival at "+station,()=>
            {
                PauseShell("station input fixture");var train=Train();
                MissionPlaceGroup83(train.Vehicles,_scene!.Assets.AuthoredObjects.Single(o=>o.Name==station).Coordinate);
                ResumeShell("source station arrival");started=_clock;
            });
            Step("wait for original stop observer at "+station,done:()=>Session().Rules.Values.Any(r=>r.RuleIndex==stopRule&&r.State==CompiledSessionRuleState83.Waiting&&r.ClassName=="WaitTrainStopStart"&&r.Pc==2));
            Step("supply native station approach movement "+station,()=>_sim!.SetOriginalPortalVelocity83(Train().NativeIdentity,.5f));
            Step("observe actual moving source train at "+station,done:()=>Train().Physics.EngineControls.Graph.State.Started!=0&&_clock-started>.5);
            Step("request original station stop at "+station,()=>_sim!.NativeDrivers.Apply("gentle-stop",JsonSerializer.SerializeToElement(new{nativeIdentity=Train().NativeIdentity})));
            Step("wait for original dwell/score at "+station,done:()=>
            {
                if(_clock-started>180){Evidence("dwell-failed-"+expected);throw new InvalidDataException("Original station score did not reach "+expected);}
                return Variable("score")>=expected;
            });
            Step("inspect authored station score "+expected,()=>{RecordShellCheck("original station dwell awards score "+expected,Variable("score")==expected,null);Evidence("scored-"+expected);});
        }
        Step("native split and park original coaches",()=>
        {
            PauseShell("native final parking input");var train=Train();
            var names=SourceAuthoredTrainFilter83.Parse(CompiledSessionProperties83.Find(CompiledSessionProperties83.Object(Session().Entry.Rule(111)!),"trainfilter/")!.Value,"trainfilter/").Vehicles;
            var coaches=_sim!.Trains.Where(t=>!t.Consumed).SelectMany(t=>t.Vehicles).Where(c=>names.Contains(c.Name)).ToArray();
            if(coaches.Length!=4)throw new InvalidDataException("Original passenger coach population changed.");
            // The original profile already parks these four coaches at CS2.
            // Keep that real input: teleporting it directly into CS1 delivers
            // Enter(CS1) then Leave(CS2) in the same publisher pass, which the
            // source rule's single train list correctly removes on Leave.
            var parked=_sim.NativeWorld!.Managers.Single(m=>m.Members.Count==coaches.Length&&coaches.All(c=>m.Members.Contains(c)));
            _sim.DirectDriverHandBrake83(parked.Clone?.ManagerIdentity??parked.Train.NativeIdentity,true);
            train=Train();
            MissionPlaceGroup83(train.Vehicles,_scene.Assets.AuthoredObjects.Single(o=>o.Name=="ES1_T").Coordinate);
            ResumeShell("original final parking");started=_clock;
        });
        Step("wait for source final parking stop observer",done:()=>Session().Rules.Values.Any(r=>r.RuleIndex==114&&r.State==CompiledSessionRuleState83.Waiting&&r.ClassName=="WaitTrainStopStart"&&r.Pc==2));
        Step("supply native parking approach movement",()=>_sim!.SetOriginalPortalVelocity83(Train().NativeIdentity,.5f));
        Step("observe actual engine moving at final detector",done:()=>Train().Physics.EngineControls.Graph.State.Started!=0&&_clock-started>.5);
        Step("request original final engine stop",()=>_sim!.NativeDrivers.Apply("gentle-stop",JsonSerializer.SerializeToElement(new{nativeIdentity=Train().NativeIdentity})));
        Step("complete original passenger terminal graph",done:()=>
        {
            if(_clock-started>180){Evidence("terminal-stalled");throw new InvalidDataException("Original passenger parking/terminal graph stalled.");}
            return Session().State==CompiledSessionState83.Complete;
        });
        Step("inspect complete original passenger success",()=>
        {
            Evidence("terminal");RecordShellCheck("passenger original EndScenario123 completes",Session().State==CompiledSessionState83.Complete&&Session().ActivationOrder.Any(id=>Session().Rules[id].RuleIndex==123),null);
            RecordShellCheck("passenger four dwell scores and original parking preserved",Variable("score")==100&&Variable("consists_parked")>=3,null);
        });
    }

    private void MissionCoupleGroup83(IReadOnlyList<TrainVehicle> group)
    {
        var world=_sim!;world.LiveVehicleContacts!.Refresh(0);
        var byMotion=world.NativeWorld!.MovementWorldOrder.ToDictionary(c=>c.SourceGeometry!.Motion);
        foreach(var car in group)
        foreach(int end in new[]{1,2})
        {
            var motion=car.SourceGeometry!.Motion;var peer=end==1?motion.Front:motion.Rear;
            if(peer is null||(end==1?motion.FrontConnected:motion.RearConnected)||!byMotion.TryGetValue(peer,out var other)||!group.Contains(other))continue;
            if(!world.TryNativeCoupleEnd(car,end,out string reason))throw new InvalidDataException(reason);
        }
        if(!world.NativeWorld.Managers.Any(m=>m.Members.Count==group.Count&&m.Members.ToHashSet().SetEquals(group)))
            throw new InvalidDataException("Source native coupling did not assemble the exact declared fixture group.");
    }

}
