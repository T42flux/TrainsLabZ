using System.Text.Json;
using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private void BuildSteamSmokeScenario()
    {
        void Step(string name,Action? run=null,Func<bool>? done=null,int max=1800)
            =>_shellSteps.Enqueue(new(){Name=name,Run=run,Done=done,MaxFrames=max});
        Train? steamTrain=null;
        string? steamKey=null,tenderKey=null;
        string? savedSteamState=null;
        NativeVehicleTractionState.Snapshot? savedSteamTraction=null;
        uint sourceCoal=0;
        var evidence=new Dictionary<string,object>();
        Step("load actual steam smoke route",()=>BeginShellLoad(_shellMenu!.Sessions("usa-city-and-country").Single(s=>s.AuthoredProfileId=="447264-100028")));
        Step("wait for actual steam smoke world",done:()=>_shellState==ShellStateKind.Driver,max:4800);
        Step("source steam and smoke CPU positives",()=>
        {
            PauseShell("steam smoke regression");EnsureQuickDriveSavedConsists();
            var template=_quickDriveVehicleTemplates!["523:10070"];
            var engine=template.Spec.Engine!;var tuple=NativeSteamRuntimeCatalog.EngineTuple(engine);
            RecordShellCheck("steam uses original kind, authored build and parsed beat tuple",
                engine.Kind=="steam-engine"&&engine.TrainzBuild==2.8f&&tuple==new NativeMemberSteamSound.Engine(2,2,0),null);
            var catalog=new EngineSmokeCatalog(_scene!.Assets.AssetsDir);
            RecordShellCheck("source steam has all8 original emitters and real texture",
                catalog.Vehicles["523:10070"].Count==8&&File.Exists(catalog.TexturePath),catalog.TexturePath);
            RecordShellCheck("authored animation smoke waits for start and emits over period",
                EngineSmokeSystem.AnimationCredits(new[]{.6f},new[]{1f},.353f,0,.59)==0&&
                Math.Abs(EngineSmokeSystem.AnimationCredits(new[]{.6f},new[]{1f},.353f,.59,.96)-1)<.00001&&
                Math.Abs(EngineSmokeSystem.AnimationCredits(new[]{.6f},new[]{1f},.353f,.1,3.1)-3)<.00001,null);
            var smoke=new EngineSmokeSystem(catalog);var actors=new[]{new EngineSmokeActor("source-test","523:10070",Matrix4.Identity,5,1,0)};
            for(int i=0;i<40;i++)smoke.Advance(actors,.025f);
            var paused=smoke.Particles.ToArray();long emitted=smoke.Emitted;
            smoke.Advance(actors,0);
            RecordShellCheck("CPU particles emit, remain finite and pause exactly",
                smoke.Count>0&&smoke.Emitted==emitted&&paused.SequenceEqual(smoke.Particles)&&
                paused.All(p=>float.IsFinite(p.Position.X)&&float.IsFinite(p.Position.Y)&&p.Size>0),"count="+smoke.Count);
            smoke.Advance(actors,0,false);
            RecordShellCheck("disabled particles clear emission and ownership",smoke.Count==0&&smoke.Particles.Count==0,null);
            steamTrain=_sim!.Trains.Single(t=>t.Vehicles.Any(v=>v.Spec.Traincar=="523:10070"));
            _nativeSession!.Readback.PublishControlInputs();_nativeSession.Readback.Publish(0);
            var car=steamTrain.Vehicles.Single(v=>v.Spec.Traincar=="523:10070");var list=_sim.BogeyList(car);
            var tender=steamTrain.Vehicles.Single(v=>v.Spec.Traincar=="523:10114");
            steamKey=car.SourceKey;tenderKey=tender.SourceKey;
            sourceCoal=tender.Dynamics!.Products!.Queues.Single(q=>q.Name=="load-coal").Quantity;
            RecordShellCheck("actual source tender retains loaded inventory after initial live tick",sourceCoal>0&&sourceCoal<=26000&&
                tender.Dynamics!.Products!.Queues.Single(q=>q.Name=="load-water").Quantity is >0 and <=108000,"coal="+sourceCoal);
            _consistIndex=_sim.Trains.IndexOf(steamTrain);_activeSelectionSim=_sim;_activeSelectedVehicleKey=car.SourceKey;
            SelectDriverCamera("Chase view");ResetDriverChase();
            RecordShellCheck("actual admitted Big Boy retains distinct source bogie animation distances",
                list.Items.Count>0&&list.Items.All(b=>b.SteamChuff==1)&&
                list.Items.Select(b=>b.AnimationDistance).Distinct().Order().SequenceEqual(new[]{4.51f,4.54f}),null);
            evidence["bogieChunks"]=list.Items.Count;evidence["tuple"]=tuple;
        });
        Step("exercise real steam owner and actor smoke",()=>
        {
            ResumeShell("steam smoke fixed-step fixture");
            for(int i=0;i<40;i++)
            {
                _clock+=.025;
                _nativeSession!.BeforeFrame(.025f,_gslHost is {Available:true}?_gslHost.States:null);
                _sim!.Advance(.025f);_nativeSession.AfterFrame(.025f);
                UpdateEngineSmoke();
            }
            PauseShell("steam smoke GPU snapshot");
            var owner=_sim!.SteamSound(steamTrain!.Vehicles.Single(v=>v.SourceKey==steamKey));
            RecordShellCheck("actual normal-session steam sound updater has live source producer",
                owner.Updates>0&&owner.SmokeKey is not null,"updates="+owner.Updates+" hiss="+owner.SmokeKey);
            RecordShellCheck("actual scene steam smoke emits into renderer",_engineSmokeSystem!.Count>0&&_renderer!.SmokeParticles.Count>0,
                "particles="+_engineSmokeSystem.Count);
            evidence["steamSoundUpdates"]=owner.Updates;evidence["steamHiss"]=owner.SmokeKey!;
        });
        Step("capture actual engine particles",()=>_shellPendingCapture="steam-smoke-original-bigboy",()=>_shellPendingCapture is null);
        Step("check actual GPU smoke draw",()=>
        {
            RecordShellCheck("actual GPU submits smoke billboards in one draw",_renderer!.SmokeDrawCalls==1&&_renderer.SmokeInstancesDrawn>0,
                "draws="+_renderer.SmokeDrawCalls+" instances="+_renderer.SmokeInstancesDrawn);
            evidence["gpuDraws"]=_renderer.SmokeDrawCalls;evidence["gpuInstances"]=_renderer.SmokeInstancesDrawn;
            string path=Path.Combine(_options.StateDir??".","steam-smoke-checks.json");Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
            File.WriteAllText(path,JsonSerializer.Serialize(new{schema="steam-smoke-source-runtime-check/1",evidence,
                unproven=new[]{"native Animation.Update phase scheduling","original live asynchronous resource lifecycle","audible and matched-frame smoke visual parity"}},new JsonSerializerOptions{WriteIndented=true}));
        });
        Step("drive source steam with its real coupled tender and physicalMode2",()=>
        {
            var train=steamTrain!;var car=train.Vehicles.Single(v=>v.SourceKey==steamKey);var tender=train.Vehicles.Single(v=>v.SourceKey==tenderKey);
            var owner=_sim!.SteamControl(car)??throw new InvalidDataException("No actual Steam parent.");
            var traction=_sim.TractionControl(car)??throw new InvalidDataException("No source Steam traction owner.");
            bool commands=true;
            foreach(var setting in new[]{("SetWheelslipMomentumMultiplier",.15f),("SetTractionMultiplier",1.05f),
                ("SetSandingTractionMultiplier",1.2f),("SetWheelslipTractionMultiplier",.3f),
                ("SetMaximumTractiveEffort",traction.DefaultMaximum*.9f)})
                commands&=_sim.ApplyVehicleCommand(new(car.SourceKey,setting.Item1,setting.Item2,false));
            RecordShellCheck("actual Steam wheel and physical phases share the five Vehicle traction stores",
                commands&&ReferenceEquals(owner.Traction,traction)&&owner.ContactNormal==traction.Normal&&
                owner.ContactSanded==1.2f&&owner.SlipFriction==.3f&&owner.SlipRecovery==.15f&&
                traction.Maximum==traction.DefaultMaximum*.9f,null);
            var inventory=tender.Dynamics!.Products??throw new InvalidDataException("No source tender queues.");
            sourceCoal=inventory.Queues.Single(q=>q.Name=="load-coal").Quantity;
            train.Physics.Handbrake=false;train.Physics.StartupParkingBrake=false;
            train.Physics.TrainBrake=TrainBrakeLevel.Release;train.Physics.IndependentBrake=0;
            train.Brake=false;train.RestoreNativeControl(NativeTrainControl.Manual,null);
            _sim.NativeDriverMode=1;train.Physics.EngineControls.Graph.State.Mode=2;owner.Automatic=true;
            // Declared cab regulator/cutoff inputs; the original physical and
            // thermal update bodies derive all output force and motion.
            bool cabSettings=true;
            foreach(var setting in new[]{("regulator",.75f),("reverser",.87f),("injector",.125f),("injector2",.25f),("steam-blower",.375f)})
                cabSettings&=_sim.SetNativeEngineSetting(car,setting.Item1,setting.Item2)==NativeEngineQueryStatus.Success;
            owner.CutoffDemand=.65;
            RecordShellCheck("actual source Steam Cab API writes thermal gear and duplicate request owners",
                cabSettings&&owner.RegulatorDemand==.75&&owner.Thermal.Regulator[4]==.75&&owner.Mechanical.Cutoff==.65f&&
                owner.Injector1==.125&&owner.Injector2==.25&&owner.BlowerDemand==.375&&owner.Thermal.Firebox[2]==.375,null);
            owner.Thermal.Firebox[0]=owner.Thermal.Firebox[10]*.5;
            var supplyInput=owner.Capture();supplyInput.Controls[5]=0;owner.Restore(supplyInput);
            double beforeDistance=train.Distance;long beforeUpdates=owner.Updates;
            ResumeShell("source realistic steam positive");
            double maximumMomentum=0;
            var samples=new List<object>();
            for(int i=0;i<180;i++)
            {
                _clock+=1d/60;_nativeSession!.BeforeFrame(1f/60,_gslHost is {Available:true}?_gslHost.States:null);
                _sim.Advance(1f/60);_nativeSession.AfterFrame(1f/60);
                maximumMomentum=Math.Max(maximumMomentum,Math.Abs(car.Dynamics!.NativeForce.Pipeline.Motion.Momentum));
                if(i%30==0)samples.Add(new{frame=i,mode=train.Physics.EngineControls.Graph.State.Mode,
                    owner.RegulatorDemand,owner.CutoffDemand,chest=owner.Thermal.ChestPressure(),wheel=owner.Wheels.State.ToArray(),
                    forceMomentum=car.Dynamics!.NativeForce.Pipeline.Motion.Momentum,manager=train.Physics.EngineControls.Capture()});
            }
            PauseShell("source steam ordinary save");
            File.WriteAllText(Path.Combine(_options.StateDir??".","steam-motion-samples.json"),JsonSerializer.Serialize(samples,new JsonSerializerOptions{WriteIndented=true}));
            RecordShellCheck("actual source realistic parent produces committed train motion",owner.Updates>beforeUpdates&&maximumMomentum>1&&Math.Abs(train.Distance-beforeDistance)>0,
                "updates="+(owner.Updates-beforeUpdates)+" momentum="+maximumMomentum+" distance="+(train.Distance-beforeDistance));
            uint coal=inventory.Queues.Single(q=>q.Name=="load-coal").Quantity;
            RecordShellCheck("actual coupled source tender fuel is consumed by live Steam parent",coal<sourceCoal,"before="+sourceCoal+" after="+coal);
            double tenderMass=(double)(tender.Spec.MassKg+(float)inventory.Mass());
            double engineMass=(double)(car.Spec.MassKg+(float)car.Dynamics!.Products!.Mass())+owner.PhysicalMassOffset();
            var tenderMotion=tender.SourceGeometry?.Motion??throw new InvalidDataException("No source tender motion owner.");
            var engineMotion=car.SourceGeometry?.Motion??throw new InvalidDataException("No source steam motion owner.");
            RecordShellCheck("actual consumed tender and internal steam masses reach physical constraints",
                tenderMotion.MassKg==tenderMass&&engineMotion.MassKg==engineMass,
                "tender="+tenderMotion.MassKg+" engine="+engineMotion.MassKg);
            var sourceGauges=new[]{"steam-boiler-liquid-percent","fire-temperature","steam-piston-cycle","max-fire-temperature","coal-mass","max-coal-mass","coal-level","steam-boiler-pressure","steam-chest-pressure"}
                .ToDictionary(key=>key,key=>_sim.GetNativeEngineParam(car,key));
            RecordShellCheck("actual Steam gauges use the complete source virtual dispatch",
                sourceGauges.Values.All(v=>v.HasValue&&float.IsFinite(v.Value))&&sourceGauges["steam-boiler-liquid-percent"].Value is >=0 and <=100&&
                sourceGauges["steam-boiler-pressure"].Value>0&&sourceGauges["steam-chest-pressure"].Value>0,null);
            RecordShellCheck("actual Steam controller does not fabricate generic-only setting support",
                _sim.GetNativeEngineSetting(car,"script-brake-pressure").Status==NativeEngineQueryStatus.UnknownKey&&
                _sim.GetNativeEngineParam(car,"min-fire-temperature").Status==NativeEngineQueryStatus.UnknownKey,null);
            savedSteamState=JsonSerializer.Serialize(owner.Capture());
            savedSteamTraction=traction.Capture();
            RecordShellCheck("ordinary source steam save writes full continuation",SaveShellSession(),_shellMessage);
            evidence["movingSteamMomentum"]=maximumMomentum;evidence["sourceTenderCoalRemaining"]=coal;
        });
        Step("ordinary load preserves complete moving steam parent and tender",()=>
        {
            var old=_sim;LoadShellSession();
            RecordShellCheck("ordinary steam load replaces world",!ReferenceEquals(old,_sim),_shellMessage);
            if(ReferenceEquals(old,_sim))
            {
                var failures=DebugLog.Snapshot().Where(e=>e.Source=="session-load").ToArray();
                File.WriteAllText(Path.Combine(_options.StateDir??".","steam-restore-failure.json"),JsonSerializer.Serialize(failures,new JsonSerializerOptions{WriteIndented=true}));
                throw new InvalidDataException("Ordinary steam restore failed; retained precise session-load diagnostic.");
            }
            var car=_sim!.Trains.SelectMany(t=>t.Vehicles).Single(v=>v.SourceKey==steamKey);
            var tender=_sim.Trains.SelectMany(t=>t.Vehicles).Single(v=>v.SourceKey==tenderKey);
            var owner=_sim.SteamControl(car)??throw new InvalidDataException("No restored source steam owner.");
            RecordShellCheck("ordinary source steam load retains actual world driver-mode byte",_sim.NativeDriverMode==1,null);
            RecordShellCheck("ordinary load preserves every saved steam scalar and array",savedSteamState==JsonSerializer.Serialize(owner.Capture()),null);
            RecordShellCheck("ordinary Steam restore retains the shared source Vehicle traction owner",
                _sim.TractionControl(car)?.Capture()==savedSteamTraction&&ReferenceEquals(owner.Traction,_sim.TractionControl(car)),null);
            RecordShellCheck("ordinary load retains consumed tender queue rather than source refill",
                tender.Dynamics!.Products!.Queues.Single(q=>q.Name=="load-coal").Quantity<(uint)sourceCoal,null);
            string path=Path.Combine(_options.StateDir??".","steam-live-parent-checks.json");
            File.WriteAllText(path,JsonSerializer.Serialize(new{schema="source-steam-live-parent/1",evidence,
                boundary="Real ordinary source world/admission/physicalMode2 and ordinary save/load. Cab regulator/cutoff and reduced firebox input are declared branch inputs; original output force/motion/inventory are derived. Matched original visuals/audible fidelity and live asynchronous lifecycle remain separate."},new JsonSerializerOptions{WriteIndented=true}));
        });
        int cabFrames=0;
        Step("select actual source BigBoy interior",()=>
        {
            int index=_sim!.Trains.FindIndex(t=>t.Vehicles.Any(v=>v.SourceKey==steamKey));
            SelectActiveTrain(index,steamKey);SelectDriverCamera("Internal View");
        });
        Step("settle actual source BigBoy interior",done:()=>++cabFrames>=4);
        Step("verify source BigBoy cockpit integration",()=>
        {
            var car=_sim!.Trains.SelectMany(t=>t.Vehicles).Single(v=>v.SourceKey==steamKey);
            RecordShellCheck("actual source BigBoy interior camera uses declared523:55901",InteriorCameraActive&&InteriorCameraKuid=="523:55901",InteriorCameraKuid);
            RecordShellCheck("actual source BigBoy cockpit binds exact selected vehicle",
                _renderer!.CabBoundKuid=="523:55901"&&_renderer.CabBoundVehicle==car.Name,_renderer.CabBoundVehicle);
            RecordShellCheck("actual source BigBoy cockpit includes all80 imported source parts",
                _scene!.Cabs!.CatalogueFor("523:55901")?.PartCount==80,null);
            RecordShellCheck("actual source BigBoy cockpit submits triangles",_renderer!.CabDrawCalls>0&&_renderer.CabTrianglesDrawn>0,
                "draws="+_renderer.CabDrawCalls+" triangles="+_renderer.CabTrianglesDrawn);
            File.WriteAllText(Path.Combine(_options.StateDir??".","steam-cab-checks.json"),JsonSerializer.Serialize(new{
                viewport=new[]{ClientSize.X,ClientSize.Y},InteriorCameraActive,InteriorCameraKuid,
                _renderer.CabBoundVehicle,_renderer.CabDrawCalls,_renderer.CabTrianglesDrawn,
                boundary="Actual originalUSA BigBoy profile/camera/interior render integration. This viewport is not a matched3020x1440 original-frame visual parity claim."
            },new JsonSerializerOptions{WriteIndented=true}));
        });
        Step("capture actual source BigBoy interior",()=>_shellPendingCapture="steam-bigboy-source-interior",()=>_shellPendingCapture is null);
        Step("actual source Steam stops through its DCC command before native detach",()=>
        {
            var train=_sim!.Trains.Single(t=>t.Vehicles.Any(v=>v.SourceKey==steamKey));
            var car=train.Vehicles.Single(v=>v.SourceKey==steamKey);
            var owner=_sim.SteamControl(car)!;
            _sim.NativeDriverMode=0;
            if(!train.TryManualCommand(0,false,out string reason))throw new InvalidDataException(reason);
            owner.RegulatorDemand=0;owner.Thermal.Regulator[4]=0;
            ResumeShell("source Steam actual stop command");
            int ticks=0;
            while(train.Speed>.01f&&ticks++<1800)
            {
                _clock+=1d/60;_nativeSession!.BeforeFrame(1f/60,_gslHost is {Available:true}?_gslHost.States:null);
                _sim.Advance(1f/60);_nativeSession.AfterFrame(1f/60);
            }
            PauseShell("source Steam actual native detach");
            RecordShellCheck("source Steam actual stop command reaches uncoupling speed",train.Speed<=.01f,
                "ticks="+ticks+" speed="+train.Speed);
            if(train.Speed>.01f)throw new InvalidDataException("Source stop command did not reach native uncoupling admission.");
        });
        Step("native Steam split and source contact rejoin preserve physical owners",()=>
        {
            var train=_sim!.Trains.Single(t=>t.Vehicles.Any(v=>v.SourceKey==steamKey));
            var car=train.Vehicles.Single(v=>v.SourceKey==steamKey);
            var tender=train.Vehicles.Single(v=>v.SourceKey==tenderKey);
            int engineIndex=train.Vehicles.IndexOf(car),tenderIndex=train.Vehicles.IndexOf(tender);
            if(Math.Abs(engineIndex-tenderIndex)!=1)throw new InvalidDataException("Source engine and tender are not adjacent.");
            var steamOwner=_sim.SteamControl(car)!;var inventory=tender.Dynamics!.Products!;
            var tractionOwner=_sim.TractionControl(car)!;var tractionBefore=tractionOwner.Capture();
            string steamBefore=JsonSerializer.Serialize(steamOwner.Capture()),productsBefore=JsonSerializer.Serialize(inventory.Capture());
            int countBefore=_sim.Trains.Count,liveBefore=_sim.Trains.Count(t=>!t.Consumed&&t.Vehicles.Count>0),cut=Math.Max(engineIndex,tenderIndex);
            bool split=_sim.TryNativeSplit(train,cut,out var detached,out string splitReason);
            RecordShellCheck("actual source Steam and tender admit native split",split&&detached is not null,splitReason);
            if(!split||detached is null)throw new InvalidDataException(splitReason);
            RecordShellCheck("native split preserves Steam parent and source tender inventory identity",
                ReferenceEquals(steamOwner,_sim.SteamControl(car))&&ReferenceEquals(inventory,tender.Dynamics.Products)&&
                steamBefore==JsonSerializer.Serialize(steamOwner.Capture())&&productsBefore==JsonSerializer.Serialize(inventory.Capture())&&
                _sim.Trains.Count==countBefore+1,null);
            // Explicit break clears peer pointers. Let the actual production
            // contact search rediscover the touching ends before Couple; do
            // not synthesize a retained physical link for the test.
            _sim.LiveVehicleContacts!.Refresh(1f/60);
            var motion=car.SourceGeometry!.Motion;
            int end=ReferenceEquals(motion.Front,tender.SourceGeometry!.Motion)?1:
                ReferenceEquals(motion.Rear,tender.SourceGeometry.Motion)?2:0;
            if(end==0)throw new InvalidDataException("Source contact search did not rediscover the touching engine/tender ends.");
            bool joined=_sim.TryNativeCoupleEnd(car,end,out string joinReason);
            RecordShellCheck("source Steam and tender admit original retained-end Couple",joined,joinReason);
            if(!joined)throw new InvalidDataException(joinReason);
            RecordShellCheck("native rejoin retains consumed products and persistent Steam parent",
                ReferenceEquals(steamOwner,_sim.SteamControl(car))&&ReferenceEquals(inventory,tender.Dynamics.Products)&&
                steamBefore==JsonSerializer.Serialize(steamOwner.Capture())&&productsBefore==JsonSerializer.Serialize(inventory.Capture())&&
                _sim.Trains.Count(t=>!t.Consumed&&t.Vehicles.Count>0)==liveBefore&&
                _sim.Trains.Any(t=>t.Vehicles.Contains(car)&&t.Vehicles.Contains(tender)),null);
            RecordShellCheck("actual Steam split and contact rejoin retain the same source traction object",
                ReferenceEquals(tractionOwner,_sim.TractionControl(car))&&ReferenceEquals(tractionOwner,steamOwner.Traction)&&
                tractionOwner.Capture()==tractionBefore,null);
            File.WriteAllText(Path.Combine(_options.StateDir??".","steam-live-detach.json"),JsonSerializer.Serialize(new{
                schema="source-steam-live-native-detach-rejoin/1",engine=car.SourceKey,tender=tender.SourceKey,cut,end,
                splitReason,joinReason,steamUnchanged=steamBefore==JsonSerializer.Serialize(steamOwner.Capture()),
                inventoryUnchanged=productsBefore==JsonSerializer.Serialize(inventory.Capture()),
                countBefore,countAfter=_sim.Trains.Count,liveBefore,liveAfter=_sim.Trains.Count(t=>!t.Consumed&&t.Vehicles.Count>0),
                boundary="Actual UI native split, production contact search and original retained-end Couple. Explicit break clears peer pointers; contact search restores eligible touching peers, with no fabricated links or inventory/Steam state reset."
            },new JsonSerializerOptions{WriteIndented=true}));
        });
    }
    private void BuildSteamColdRestoreScenario()
    {
        void Step(string name,Action? run=null,Func<bool>? done=null,int max=1800)
            =>_shellSteps.Enqueue(new(){Name=name,Run=run,Done=done,MaxFrames=max});
        TrainVehicle? car=null;long restoredUpdates=0;double restoredDistance=0;
        Step("load actual source USA BigBoy profile before cold restore",()=>
            BeginShellLoad(_shellMenu!.Sessions("usa-city-and-country").Single(s=>s.AuthoredProfileId=="447264-100028")));
        Step("wait for actual source USA world",done:()=>_shellState==ShellStateKind.Driver,max:4800);
        Step("fresh process restores real moving Steam save",()=>
        {
            PauseShell("source steam cold restore");
            var saved=SnapshotStore.Load(ShellSavePath,out string error)??throw new InvalidDataException(error);
            var steamRows=saved.Trains.SelectMany(t=>t.VehicleDynamics??[]).Where(v=>v.EngineTick?.Steam is not null).ToArray();
            if(steamRows.Length!=1)throw new InvalidDataException("Expected one actual sourceSteam saved owner.");
            var old=_sim;LoadShellSession();
            RecordShellCheck("fresh process ordinary Steam restore replaces world",!ReferenceEquals(old,_sim),_shellMessage);
            if(ReferenceEquals(old,_sim))throw new InvalidDataException("Fresh sourceSteam save restore refused.");
            car=_sim!.Trains.SelectMany(t=>t.Vehicles).Single(v=>v.Spec.Traincar=="523:10070");
            var owner=_sim.SteamControl(car)??throw new InvalidDataException("No cold restored sourceSteam owner.");
            RecordShellCheck("fresh process retains complete saved Steam state exactly",
                JsonSerializer.Serialize(owner.Capture())==JsonSerializer.Serialize(steamRows[0].EngineTick!.Steam),null);
            RecordShellCheck("fresh process retains source Steam Cab injector and duplicate blower stores",
                owner.Injector1==.125&&owner.Injector2==.25&&owner.BlowerDemand==.375&&owner.Thermal.Firebox[2]==.375&&
                _sim.GetNativeEngineSetting(car,"steam-blower")==NativeEngineQueryResult.Success(.375f),null);
            RecordShellCheck("fresh process retains exact shared Steam Vehicle traction state",
                steamRows[0].EngineTick!.Traction is {} expectedTraction&&_sim.TractionControl(car)?.Capture()==expectedTraction&&
                ReferenceEquals(owner.Traction,_sim.TractionControl(car)),null);
            RecordShellCheck("fresh process retains actual saved global driver-mode byte",
                _sim.NativeDriverMode==1&&saved.Native!.World.DriverMode==1,null);
            var tender=_sim.Trains.SelectMany(t=>t.Vehicles).Single(v=>v.Spec.Traincar=="523:10114");
            var savedTrain=saved.Trains.Single(t=>t.Vehicles.Any(v=>v.SourceConsistIndex==tender.SourceConsistIndex&&v.SourceVehicleIndex==tender.SourceVehicleIndex));
            int savedIndex=savedTrain.Vehicles.FindIndex(v=>v.SourceConsistIndex==tender.SourceConsistIndex&&v.SourceVehicleIndex==tender.SourceVehicleIndex);
            RecordShellCheck("fresh process retains every consumed sourceTender queue",
                JsonSerializer.Serialize(tender.Dynamics!.Products!.Capture())==JsonSerializer.Serialize(savedTrain.VehicleDynamics![savedIndex].Products),null);
            restoredUpdates=owner.Updates;restoredDistance=car.SourceGeometry!.State.TotalRequestedDistance;
        });
        Step("fresh process continues actual source Steam physical motion",()=>
        {
            ResumeShell("cold sourceSteam continuation");
            for(int i=0;i<30;i++)
            {
                _clock+=1d/60;_nativeSession!.BeforeFrame(1f/60,_gslHost is {Available:true}?_gslHost.States:null);
                _sim!.Advance(1f/60);_nativeSession.AfterFrame(1f/60);
            }
            PauseShell("cold sourceSteam continuation proof");
            var owner=_sim!.SteamControl(car!)!;double distance=car!.SourceGeometry!.State.TotalRequestedDistance;
            RecordShellCheck("cold restored Steam continues without resetting parent or motion",owner.Updates>restoredUpdates&&distance!=restoredDistance,
                "updates="+(owner.Updates-restoredUpdates)+" distance="+(distance-restoredDistance));
            File.WriteAllText(Path.Combine(_options.StateDir??".","steam-cold-continuation.json"),JsonSerializer.Serialize(new{
                schema="source-steam-cold-process-continuation/1",owner.Updates,restoredUpdates,distance,restoredDistance,_sim.NativeDriverMode,
                boundary="Fresh EXE ordinary save load, real sourceUSA447264-100028 Steam/tender and native physical movement. This is port continuation evidence, not original-format save compatibility or matched audible/visual parity."
            },new JsonSerializerOptions{WriteIndented=true}));
        });
    }
}
