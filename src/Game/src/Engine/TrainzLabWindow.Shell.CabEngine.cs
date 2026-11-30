using System.Text.Json;
namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private void SaveCabEngineInputDiagnostic(TrainVehicle car,string name)
    {
        var sim=_sim??throw new InvalidOperationException("No live source world.");
        var train=sim.Trains.Single(t=>t.Vehicles.Contains(car));var state=train.Physics.EngineControls.Graph.State;
        File.WriteAllText(Path.Combine(_options.StateDir??".",name+".json"),JsonSerializer.Serialize(new{
            car=car.SourceKey,throttle=sim.GetNativeEngineSetting(car,"throttle"),state.Demand,state.Reverser,state.Stop,state.ControlType,state.Mode,
            state.DynamicMode,state.TrainMode,state.Hold,state.GraceEnabled,state.GraceTimer,state.ForceEnabled,
            pc=NativeDesktopControlInputs.Sample(train),baseline=state.DesktopInputs,
            train.Physics.ThrottleNotch,train.Physics.TrainBrake,train.Physics.Handbrake,train.Brake,train.VmDccThrottle,
            boundary="Actual normal source manager and current PC adapter before/after each physical phase; diagnostics do not alter input or expected output."
        },new JsonSerializerOptions{WriteIndented=true}));
    }

    private void BuildCabEngineScenario()
    {
        void Step(string name,Action? run=null,Func<bool>? done=null,int max=1800)
            =>_shellSteps.Enqueue(new(){Name=name,Run=run,Done=done,MaxFrames=max});
        string? engineKey=null,otherKey=null;Dictionary<string,float>? settings=null;
        Step("load original USA source profile for real Cab engine APIs",()=>BeginShellLoad(_shellMenu!.Sessions("usa-city-and-country").Single(s=>s.AuthoredProfileId=="447264-100028")));
        Step("wait for original USA Cab engine owner world",done:()=>_shellState==ShellStateKind.Driver,max:4800);
        Step("exercise original engine API on actual diesel, cloned manager and two horn owners",()=>
        {
            PauseShell("native Cab engine API positive");
            var sim=_sim??throw new InvalidDataException("No source world.");
            var train=sim.Trains.First(t=>t.Vehicles.Any(v=>v.Spec.Powered&&v.Spec.Engine is {Kind:not "steam-engine",MotorResistance:>0})&&t.Vehicles.Any(v=>!v.Spec.Powered));
            var car=train.Vehicles.First(v=>v.Spec.Powered);engineKey=car.SourceKey;
            var other=sim.Trains.Where(t=>!ReferenceEquals(t,train)).SelectMany(t=>t.Vehicles).First(v=>v.Spec.Powered);otherKey=other.SourceKey;
            var state=train.Physics.EngineControls.Graph.State;
            var old=(state.AuxiliaryInput,state.TrainMode,state.Damping,state.Thrashing,state.Sanding,state.FloatingOffset,state.FloatingEnabled,state.AverageMemberValue,state.Hold,state.Scale,state.MemberFlag,state.DitchFlag,state.Highbeam);
            state.AuxiliaryInput=27;state.TrainMode=4;state.Damping=.625f;state.Thrashing=1.75f;state.Sanding=1;state.FloatingOffset=77;state.FloatingEnabled=1;state.AverageMemberValue=9;state.Hold=1;state.Scale=8;state.MemberFlag=1;state.DitchFlag=1;state.Highbeam=0;
            var clone=sim.CreateManagerClone(train);
            RecordShellCheck("actual composed factory copies original three light bytes",clone.State.MemberFlag==1&&clone.State.DitchFlag==1&&clone.State.Highbeam==0,null);
            RecordShellCheck("actual composed factory retains source constructor brake/slip/sanding stores",clone.State.AuxiliaryInput==0&&clone.State.TrainMode==1&&clone.State.Damping==0&&clone.State.Thrashing==0&&clone.State.Sanding==0,null);
            RecordShellCheck("actual composed factory retains source floating/aggregate/scale defaults",clone.State.FloatingOffset==5&&clone.State.FloatingEnabled==0&&clone.State.AverageMemberValue==50&&clone.State.Hold==0&&clone.State.Scale==50,null);
            (state.AuxiliaryInput,state.TrainMode,state.Damping,state.Thrashing,state.Sanding,state.FloatingOffset,state.FloatingEnabled,state.AverageMemberValue,state.Hold,state.Scale,state.MemberFlag,state.DitchFlag,state.Highbeam)=old;
            train.RestoreNativeControl(NativeTrainControl.Manual,null);train.Physics.Handbrake=false;train.Physics.StartupParkingBrake=false;train.TrySetTrainBrake(TrainBrakeLevel.Release,out _);train.TrySetReverser(1,out _);
            if(!train.TrySetCabNotch(8,out string error))throw new InvalidDataException(error);
            sim.NativeDriverMode=1;
            void Set(string key,float value)=>RecordShellCheck("actual source Cab setter "+key,sim.SetNativeEngineSetting(car,key,value)==NativeEngineQueryStatus.Success,null);
            var pendingPc=state.DesktopInputs;
            Set("script-brake-pressure",12.5f);
            RecordShellCheck("unrelated source setting preserves pending PC demand and reverser",state.DesktopInputs==pendingPc,null);
            Set("throttle",3.125f);
            RecordShellCheck("source throttle acknowledges only its current PC demand",state.DesktopInputs?.DemandWord==NativeDesktopControlInputs.Sample(train).DemandWord&&state.DesktopInputs?.Reverser==pendingPc?.Reverser,null);
            Set("pantograph",2.75f);Set("headlight",.5f);Set("sanding",1);
            RecordShellCheck("actual Cab input aliases manager and physical sanding owner",train.Headlight&&!train.Highbeam&&train.Physics.Sanding&&state.Sanding==1,null);
            car.Highbeam=true;
            Set("headlight",.5f);
            RecordShellCheck("equal original light request retains per-car override",car.Highbeam&&!train.Highbeam,null);
            ResumeShell("native Cab unchanged input tick");
            SaveCabEngineInputDiagnostic(car,"cab-input-before");
            _clock+=1d/60;_nativeSession!.BeforeFrame(1f/60,_gslHost is {Available:true}?_gslHost.States:null);
            SaveCabEngineInputDiagnostic(car,"cab-input-after-beforeframe");sim.Advance(1f/60);
            SaveCabEngineInputDiagnostic(car,"cab-input-after-advance");_nativeSession.AfterFrame(1f/60);
            SaveCabEngineInputDiagnostic(car,"cab-input-after-afterframe");
            PauseShell("native Cab unchanged application input proof");
            RecordShellCheck("next ordinary native frame preserves fractional Cab throttle",sim.GetNativeEngineSetting(car,"throttle")==NativeEngineQueryResult.Success(3.125f),null);
            RecordShellCheck("actual physical force and current gauges use source mode2 owners",sim.GetNativeEngineParam(car,"current-force").Value==(float)sim.MotorControl(car)!.Physics.RequestedForce&&sim.GetNativeEngineParam(car,"applied-force").Value==(float)sim.MotorControl(car)!.Physics.PublishedForce&&sim.GetNativeEngineParam(car,"current-drawn").HasValue,null);
            if(!train.TrySetCabNotch(4,out error))throw new InvalidDataException(error);
            ResumeShell("native Cab actual PC dial change");
            _clock+=1d/60;_nativeSession.BeforeFrame(1f/60,_gslHost is {Available:true}?_gslHost.States:null);sim.Advance(1f/60);_nativeSession.AfterFrame(1f/60);
            PauseShell("native Cab changed application input proof");
            RecordShellCheck("actual changed PC dial overrides previous native throttle",sim.GetNativeEngineSetting(car,"throttle")==NativeEngineQueryResult.Success(4),null);
            var beforeReverse=state.DesktopInputs;
            if(!train.TrySetCabNotch(6,out error))throw new InvalidDataException(error);
            Set("reverser",1);
            RecordShellCheck("source reverser acknowledges only its current PC axis",state.DesktopInputs?.DemandWord==beforeReverse?.DemandWord&&state.DesktopInputs?.Reverser==NativeDesktopControlInputs.Sample(train).Reverser,null);
            ResumeShell("native Cab pending demand after source reverser");
            _clock+=1d/60;_nativeSession.BeforeFrame(1f/60,_gslHost is {Available:true}?_gslHost.States:null);
            RecordShellCheck("next real PC demand is retained across unrelated source reverser commit",sim.GetNativeEngineSetting(car,"throttle")==NativeEngineQueryResult.Success(6)&&sim.GetNativeEngineSetting(car,"reverser")==NativeEngineQueryResult.Success(1),null);
            Set("reverser",2);sim.Advance(1f/60);_nativeSession.AfterFrame(1f/60);
            PauseShell("native Cab pending axis proof complete");
            if(!train.TrySetCabNotch(4,out error))throw new InvalidDataException(error);
            Set("throttle",3.375f);
            Set("horn",1);
            RecordShellCheck("first actual source car horn starts immediately",sim.MemberVoices(car).HornSounding==1&&sim.GetNativeEngineParam(car,"horn")==NativeEngineQueryResult.Success(1),null);
            RecordShellCheck("second actual source car horn starts independently",sim.SetNativeEngineSetting(other,"horn",1)==NativeEngineQueryStatus.Success&&sim.MemberVoices(other).HornSounding==1,null);
            Set("horn",.5f);
            RecordShellCheck("non-one horn request stops only its own car",sim.MemberVoices(car).HornSounding==0&&sim.MemberVoices(other).HornSounding==1&&other.NativeHornDemand==1&&car.NativeHornDemand==.5f&&NativeAudioOwner?.HornSounding==true,null);
            settings=new[]{"throttle","script-brake-pressure","pantograph","headlight","sanding"}.ToDictionary(k=>k,k=>sim.GetNativeEngineSetting(car,k).Value);
            RecordShellCheck("ordinary source Cab API save succeeds",SaveShellSession(),_shellMessage);
            File.WriteAllText(Path.Combine(_options.StateDir??".","cab-engine-live.json"),JsonSerializer.Serialize(new{engineKey,otherKey,settings,boundary="Actual normal original USA profile and source engine settings, physical frame, PC input change, light overrides and two real muted-OpenAL horn owners. No audio sample cursor/original mobile audible parity claim."},new JsonSerializerOptions{WriteIndented=true}));
        });
        Step("ordinary Cab API restore preserves all current source settings",()=>
        {
            var before=_sim;LoadShellSession();
            RecordShellCheck("ordinary Cab API restore replaces world",!ReferenceEquals(before,_sim),_shellMessage);
            if(ReferenceEquals(before,_sim))throw new InvalidDataException("Cab API ordinary restore refused.");
            var sim=_sim!;var car=sim.Trains.SelectMany(t=>t.Vehicles).Single(v=>v.SourceKey==engineKey);var other=sim.Trains.SelectMany(t=>t.Vehicles).Single(v=>v.SourceKey==otherKey);
            foreach(var pair in settings!)RecordShellCheck("ordinary Cab API setting survives "+pair.Key,sim.GetNativeEngineSetting(car,pair.Key)==NativeEngineQueryResult.Success(pair.Value),null);
            RecordShellCheck("ordinary Cab restore preserves independent per-car light override",car.Highbeam&&sim.GetNativeEngineSetting(car,"headlight").Value==.5f,null);
            RecordShellCheck("ordinary Cab restore reacquires only saved sounding horn",sim.MemberVoices(car).HornSounding==0&&sim.MemberVoices(other).HornSounding==1&&car.NativeHornDemand==.5f&&other.NativeHornDemand==1&&NativeAudioOwner?.HornSounding==true,null);
        });
    }

    private void BuildCabEngineColdRestoreScenario()
    {
        void Step(string name,Action? run=null,Func<bool>? done=null,int max=1800)
            =>_shellSteps.Enqueue(new(){Name=name,Run=run,Done=done,MaxFrames=max});
        Step("load original source USA before fresh Cab API restore",()=>BeginShellLoad(_shellMenu!.Sessions("usa-city-and-country").Single(s=>s.AuthoredProfileId=="447264-100028")));
        Step("wait for fresh source Cab API world",done:()=>_shellState==ShellStateKind.Driver,max:4800);
        Step("fresh EXE restores source Cab inputs and independent horn owners",()=>
        {
            PauseShell("source Cab cold save restore");var before=_sim;LoadShellSession();
            RecordShellCheck("fresh Cab API restore replaces world",!ReferenceEquals(before,_sim),_shellMessage);
            if(ReferenceEquals(before,_sim))throw new InvalidDataException("Cab API cold restore refused.");
            using var doc=JsonDocument.Parse(File.ReadAllText(Path.Combine(_options.StateDir??".","cab-engine-live.json")));var root=doc.RootElement;
            var sim=_sim!;var car=sim.Trains.SelectMany(t=>t.Vehicles).Single(v=>v.SourceKey==root.GetProperty("engineKey").GetString());var other=sim.Trains.SelectMany(t=>t.Vehicles).Single(v=>v.SourceKey==root.GetProperty("otherKey").GetString());
            foreach(var pair in root.GetProperty("settings").EnumerateObject())RecordShellCheck("fresh Cab setting exact "+pair.Name,sim.GetNativeEngineSetting(car,pair.Name)==NativeEngineQueryResult.Success(pair.Value.GetSingle()),null);
            RecordShellCheck("fresh Cab source lighting flags retain per-car override",car.Highbeam&&sim.GetNativeEngineSetting(car,"headlight").Value==.5f,null);
            RecordShellCheck("fresh Cab reopens only saved sounding source horn",sim.MemberVoices(car).HornSounding==0&&sim.MemberVoices(other).HornSounding==1&&other.NativeHornDemand==1&&car.NativeHornDemand==.5f&&NativeAudioOwner?.HornSounding==true,null);
            ResumeShell("fresh Cab unchanged PC inputs");SaveCabEngineInputDiagnostic(car,"cab-cold-input-before");
            _clock+=1d/60;_nativeSession!.BeforeFrame(1f/60,_gslHost is {Available:true}?_gslHost.States:null);
            SaveCabEngineInputDiagnostic(car,"cab-cold-input-after-beforeframe");sim.Advance(1f/60);
            SaveCabEngineInputDiagnostic(car,"cab-cold-input-after-advance");_nativeSession.AfterFrame(1f/60);
            SaveCabEngineInputDiagnostic(car,"cab-cold-input-after-afterframe");PauseShell("fresh Cab native settings proof");
            RecordShellCheck("fresh next ordinary frame retains fractional native throttle",sim.GetNativeEngineSetting(car,"throttle")==NativeEngineQueryResult.Success(root.GetProperty("settings").GetProperty("throttle").GetSingle()),null);
            RecordShellCheck("fresh non-one horn release leaves no sounding source car",sim.SetNativeEngineSetting(other,"horn",.5f)==NativeEngineQueryStatus.Success&&sim.MemberVoices(other).HornSounding==0&&NativeAudioOwner?.HornSounding==false,null);
        });
    }
}
