using System.Text.Json;
using OpenTK.Audio.OpenAL;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private void BuildDirectColdRefusalChecks83()
    {
        void Step(string name,Action? run=null,Func<bool>? done=null,int max=4800)
            =>_shellSteps.Enqueue(new(){Name=name,Run=run,Done=done,MaxFrames=max});
        string route=_options.MapId??"usa-city-and-country",goodPath="",badPath="",goodSha="",badSha="";
        string Sha(string path)=>Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(path)));
        Step("load original route for isolated refusal case",()=>BeginShellLoad(_shellMenu!.Sessions(route).First()));
        Step("wait actual native world",done:()=>_shellState==ShellStateKind.Driver);
        Step("retain valid save and separate invalid-clock copy",()=>
        {
            PauseShell("cold refusal acceptance");
            if(!SaveShellSession())throw new InvalidDataException(_shellMessage);
            goodPath=ShellSavePath;goodSha=Sha(goodPath);
            var invalid=SnapshotStore.Load(goodPath,out string reason)??throw new InvalidDataException(reason);
            invalid.SimClock=-1;
            badPath=Path.Combine(Path.GetDirectoryName(goodPath)!,"refusal-clock83.json");
            File.WriteAllText(badPath,JsonSerializer.Serialize(invalid,SessionSnapshotDoc.Json));badSha=Sha(badPath);
        });
        Step("unload valid source world",ReturnToMenu);
        Step("request invalid cold restore through normal pending-load entry",()=>
        {_browserPendingRestore=badPath;BeginShellLoad(_shellMenu!.Sessions(route).First());});
        Step("wait for refusal in saved browser",done:()=>_shellState==ShellStateKind.MainMenu&&_browserSaved);
        Step("check refusal cannot masquerade as a resumed fresh game",()=>
        {
            RecordShellCheck("cold-refusal83 exact failed restore is retained",!_lastShellRestoreSucceeded83&&_shellMessage.StartsWith("Load refused:",StringComparison.Ordinal),_shellMessage);
            RecordShellCheck("cold-refusal83 no fresh world remains installed",_scene is null&&_sim is null&&_gslHost is null&&_nativeSession is null,null);
            RecordShellCheck("cold-refusal83 valid original save unchanged",Sha(goodPath)==goodSha,null);
            RecordShellCheck("cold-refusal83 failing copy retained unchanged",Sha(badPath)==badSha,null);
        });
    }

    private void BuildDirectControlsSaveChecks83()
    {
        void Step(string name,Action? run=null,Func<bool>? done=null,int max=4800)
            =>_shellSteps.Enqueue(new(){Name=name,Run=run,Done=done,MaxFrames=max});
        void Check(string label,bool ok,string? detail=null)=>RecordShellCheck("direct-controls83 "+label,ok,detail);
        TrainVehicle? first=null,second=null,hopper=null;uint firstId=0,secondId=0;long emitted=0;
        float savedCurrentLimit=0;
        void Tool(string operation,TrainVehicle car)=>ApplyDirectMiscNativeEffect83(JsonSerializer.SerializeToElement(new{operation,vehicle=car.SourceKey}));
        void Pfx(string minor)
        {
            if(hopper is null)throw new InvalidOperationException("No genuine Hopper effects receiver.");
            if(!_sim!.SourcePostedRouter!.Post(hopper.NativeIdentity,hopper.NativeIdentity,"pfx",minor))
                throw new InvalidOperationException("Actual PFX self packet was refused.");
        }
        void AdmitHopper()
        {
            hopper=_sim!.NativeWorld!.MovementWorldOrder.FirstOrDefault(c=>c.Spec.Traincar is "-1:101032" or "-1:101254");
            if(hopper is null)
            {
                EnsureQuickDriveSavedConsists();
                // Explicit single-car acceptance list, using the genuine
                // original Hopper template and the real placement admission.
                var source=new QuickDriveSavedConsist("fixture:direct-controls83-hopper","Source Hopper effects acceptance",
                    [new QuickDriveSavedVehicle("-1:101032",true)],new string('0',64));
                var route=_sim.AuthoredGeometry!.Route;NativeQuickDrivePlacementPlan? plan=null;
                foreach(var key in route.Source.Links.Keys.OrderByDescending(key=>route.Route.TryLength((int)key,out float length)?length:0))
                {
                    if(!route.Route.TryLength((int)key,out float length))continue;
                    try{plan=NativeQuickDrivePlacement.Prepare(_sim,_scene!.Assets,source,_quickDriveVehicleTemplates!,new((int)key,length*.75f,false));break;}
                    catch(InvalidDataException){}
                }
                if(plan is null||!_sim.TryAdmitQuickDrivePlacement(plan,out _))throw new InvalidDataException("Actual source Hopper admission failed.");
                _nativeSession!.Readback.PublishControlInputs();_nativeSession.Readback.Publish(0);
                hopper=plan.Train.Vehicles.Single();
            }
            Check("genuine source Hopper effects receiver",hopper.Spec.Traincar is "-1:101032" or "-1:101254");
        }
        Step("load actual direct-control route",()=>BeginShellLoad(_shellMenu!.Sessions(_options.MapId??"usa-city-and-country").First()));
        Step("wait for real direct world",done:()=>_shellState==ShellStateKind.Driver);
        Step("check backend and source drivers",()=>
        {
            Check("no interpreter transport",_gslHost is{IsInProcess83:true,Available:true,FramesSent:0});
            Check("actual default source crews",_sim!.NativeDrivers.Drivers.Any(d=>d.SourceVmOwned&&d.VehicleKey is not null));
            var trains=_sim.Trains.Where(t=>!t.Consumed&&t.Vehicles.Any(c=>c.Spec.Powered)).Take(2).ToArray();
            if(trains.Length!=2)throw new InvalidOperationException("Controls test needs two actual locomotive managers.");
            first=trains[0].Vehicles.First(c=>c.Spec.Powered);second=trains[1].Vehicles.First(c=>c.Spec.Powered);
            firstId=_sim.NativeManagerIdentityOf(first);secondId=_sim.NativeManagerIdentityOf(second);
            SelectActiveTrain(_sim.Trains.IndexOf(trains[0]),first.SourceKey);
            savedCurrentLimit=_sim.ResolveNativePriorityManager(firstId).ManagerGraph.State.Limit;
            var telemetry=ReadDriverTelemetry(true);
            Check("selected HUD uses actual native current limit",telemetry.LimitKmh is{}limit&&
                MathF.Abs(limit-savedCurrentLimit*3.6f)<.001f,
                $"native={savedCurrentLimit:R}m/s HUD={telemetry.LimitKmh:R}km/h");
        });
        Step("apply actual source engine and sound controls",()=>
        {
            Tool("HeadlightBright",first!);Tool("SanderOn",first!);
            var manager=_sim!.ResolveNativePriorityManager(firstId).ManagerGraph.State;
            Check("native headlight and highbeam bytes",manager.MemberFlag==1&&manager.Highbeam==1);
            Check("native sanding byte",manager.Sanding==1);
            var actualTrain=_sim.Trains.Single(train=>train.Vehicles.Contains(first!));
            int originalMode=(int)manager.ControlType;
            ApplyCompiledControlEffect(actualTrain,new(.25f,null,null,null,4,null,null,false));
            Check("actual M3 setter writes native mode and DCC immediately",manager.ControlType==4&&manager.Demand==.25f&&manager.Reverser==2&&manager.Hold==0);
            ApplyCompiledControlEffect(actualTrain,new(0,null,null,null,originalMode,null,null,false));
            Check("actual M3 zero setter restores neutral native demand",manager.ControlType==(uint)originalMode&&manager.Demand==0&&manager.Reverser==1);
            Tool("BellOn",first!);Tool("BellOn",second!);Tool("BellOff",first!);
            Check("per-manager bell state",!_gslHost!.InProcessBellState83(firstId)&&_gslHost.InProcessBellState83(secondId));
            Check("per-emitter bell voices",_audio is{}audio&&!audio.IsPlaying(NativeBellTag83(first!))&&audio.IsPlaying(NativeBellTag83(second!)));
            Check("authored bell resource and native gain",_audio?.ResolveBellForTraincar83(second!.Spec.Traincar)is not null&&
                _audio.ReadVoice(NativeBellTag83(second))is{Gain:1,Pitch:1,ReferenceDistance:25,MaxDistance:10000});
            ShellSyntheticClick("hud-horn");
            Check("actual source one-second horn pulse",manager.Pulse==1&&manager.PulseRemaining>=1);
            Check("HUD click does not become held-key ownership",!_hornHeldActive&&!_nativeHornRequested);
        });
        int frames=0;Step("allow genuine pulse consumer",()=>frames=_shellFrame,()=>_shellFrame>=frames+90);
        Step("save actual admitted source world",()=>
        {
            PauseShell("direct controls and active-effects save");
            Check("active state save commits",SaveShellSession(),_shellMessage);
        });
        Step("unload saved world",ReturnToMenu);
        Step("open saved browser",()=>ShellSyntheticClick("main-saved"));
        Step("select actual saved row",()=>ShellSyntheticClick("saved-row-0"));
        Step("cold restore actual saved effects",()=>ShellSyntheticClick("saved-resume"));
        Step("wait saved world",done:()=>_shellState==ShellStateKind.Paused);
        Step("check actual adopted owner/audio state",()=>
        {
            Check("actual restored native origin",_nativeSession is{Origin:NativeNormalSessionOrigin.Restored,Suspended:false});
            var restoredLimit=_sim!.ResolveNativePriorityManager(firstId).ManagerGraph.State.Limit;
            Check("current restriction survives real menu save and adoption",
                BitConverter.SingleToUInt32Bits(restoredLimit)==BitConverter.SingleToUInt32Bits(savedCurrentLimit),
                $"before={savedCurrentLimit:R} after={restoredLimit:R}");
            Check("active bell restored",_gslHost!.InProcessBellState83(secondId));
            var voice=_audio?.ReadVoice(NativeBellTag83(second!));
            Check("actual bell loop restored and paused",voice?.State==(int)ALSourceState.Paused,voice?.ToString());
        });
        Step("resume actual saved effects",()=>ResumeShell("direct controls acceptance resume"));
        Step("check actual resumed bell",()=>Check("actual bell loop resumes after adoption",_audio?.IsPlaying(NativeBellTag83(second!))==true));
        // This explicit list is not an installed original consist asset. Keep
        // its packet/render test separate from original-list save provenance.
        // Source per-car PFX continuation is covered by its strict checkpoint
        // component, not falsely claimed by saving this acceptance-only list.
        Step("admit genuine original Hopper model",AdmitHopper);
        Step("post actual source effect packet",()=>
        {emitted=_engineSmokeSystem?.EmittedByActor83(hopper!.SourceKey)??0;Pfx("+0+1");});
        Step("allow genuine packet and particle consumers",()=>frames=_shellFrame,()=>_shellFrame>=frames+30);
        Step("check source packet to particle consumer",()=>
        {
            var state=_gslHost!.InProcessVehiclePfx83(hopper!.SourceKey);
            Check("actual PFX self packet switches",state?.GetValueOrDefault(0)==true&&state.GetValueOrDefault(1));
            Check("actual particle adapter consumes source switch",_engineSmokeSystem?.EmittedByActor83(hopper.SourceKey)>emitted);
            Check("native simulation stays live after dynamic vehicle admission",_nativeSession is{Suspended:false}&&_sim!.NativeWorld is not null,_nativeSession?.SuspensionReason);
        });
    }
}
