using System.Text.Json;
namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private void BuildSteamSafetyScenario()
    {
        void Step(string name,Action? run=null,Func<bool>? done=null,int max=1800)
            =>_shellSteps.Enqueue(new(){Name=name,Run=run,Done=done,MaxFrames=max});
        string? carKey=null,voiceTag=null;string? savedOwner=null;
        Step("load actual original USA BigBoy safety owner",()=>BeginShellLoad(_shellMenu!.Sessions("usa-city-and-country").Single(s=>s.AuthoredProfileId=="447264-100028")));
        Step("wait for actual source safety world",done:()=>_shellState==ShellStateKind.Driver,max:4800);
        Step("exercise exact secondary safety transitions on actual normal backend",()=>
        {
            PauseShell("source safety receiver acceptance");
            var sim=_sim??throw new InvalidDataException("No normal source world.");
            var car=sim.Trains.SelectMany(t=>t.Vehicles).Single(v=>v.Spec.Traincar=="523:10070");carKey=car.SourceKey;
            var owner=sim.SteamControl(car)??throw new InvalidDataException("No source Steam controls.");
            var safety=owner.SafetySound??throw new InvalidDataException("No composed safety receiver.");
            var audio=_audio??throw new InvalidDataException("No normal audio host.");
            RecordShellCheck("normal safety host is the real muted OpenAL backend",audio.Enabled,audio.Status);
            RecordShellCheck("source absent safety effect owners remain absent",safety.LowEffect is null&&safety.HighEffect is null,null);
            // These are declared secondary input transitions. This acceptance
            // does not enable the still separate model-ready/task gate.
            owner.LowValvePublished=0;owner.HighValvePublished=0;
            var calls=new List<string>();
            void Publish(bool low,bool high)
            {
                owner.Thermal.LowValve.Open=low;owner.Thermal.HighValve.Open=high;calls.Clear();
                double mass=car.SourceGeometry?.Motion.MassKg??throw new InvalidDataException("No source safety physical mass owner.");
                double momentum=car.Dynamics!.NativeForce.Pipeline.Motion.Momentum;
                NativeSteamSecondaryControl.Publish(owner,new(momentum,0),mass,
                    (a,s)=>calls.Add("animation-observed"),b=>{calls.Add("low"+b);safety.Low(b);},b=>{calls.Add("high"+b);safety.High(b);});
            }
            Publish(true,false);var first=audio.SteamSafetyVoices().Single();voiceTag=first.Tag;
            RecordShellCheck("source low callback follows animation and stores cache first",calls.SequenceEqual(new[]{"animation-observed","low1"})&&owner.LowValvePublished==1,null);
            RecordShellCheck("normal low valve starts exact source looping voice",first.Live&&first.Looping&&first.BackendReference==25&&first.BackendMaximum==10000&&first.Attachment=="a.limfront",first.ToString());
            RecordShellCheck("normal safety uses actual Scene body frame",_scene!.TryVehicleBodyFrame(car.SourceConsistIndex,car.SourceVehicleIndex,out var frame)&&float.IsFinite(frame.Position.X),null);
            Publish(true,true);var high=audio.SteamSafetyVoices().Single();
            RecordShellCheck("source high callback changes the same actual voice",calls.SequenceEqual(new[]{"animation-observed","high1"})&&owner.HighValvePublished==1&&high.Tag==voiceTag&&high.BackendReference==50&&high.BackendMaximum==10000,high.ToString());
            Publish(true,false);var low=audio.SteamSafetyVoices().Single();
            RecordShellCheck("source high close restores original low range",calls.SequenceEqual(new[]{"animation-observed","high0"})&&low.Tag==voiceTag&&low.BackendReference==25,low.ToString());
            Publish(false,false);
            RecordShellCheck("source low close stops and releases its only envelope",calls.SequenceEqual(new[]{"animation-observed","low0"})&&!safety.VoicePresent&&audio.SteamSafetyVoices().Count==0,null);
            Publish(true,true);savedOwner=JsonSerializer.Serialize(owner.Capture());
            RecordShellCheck("source safety ordinary save succeeds",SaveShellSession(),_shellMessage);
            File.WriteAllText(Path.Combine(_options.StateDir??".","steam-safety-live.json"),JsonSerializer.Serialize(new{carKey,owner=owner.Capture(),
                boundary="Actual original USA BigBoy normal world, strict original clip, actual Scene attachment and muted OpenAL. Valve/secondary transitions are declared inputs; model/task gate and original audible/PFX parity remain separate."},new JsonSerializerOptions{WriteIndented=true}));
        });
        Step("ordinary safety restore commits before audio rehydration",()=>
        {
            var previous=_sim;LoadShellSession();
            RecordShellCheck("ordinary safety restore replaces world",!ReferenceEquals(previous,_sim),_shellMessage);
            if(ReferenceEquals(previous,_sim))throw new InvalidDataException("Safety restore refused.");
            var car=_sim!.Trains.SelectMany(t=>t.Vehicles).Single(v=>v.SourceKey==carKey);var owner=_sim.SteamControl(car)!;
            RecordShellCheck("committed safety snapshot preserves exact source caches and logical voice",JsonSerializer.Serialize(owner.Capture())==savedOwner,null);
            RecordShellCheck("candidate restoration did not start backend safety voices",_audio!.SteamSafetyVoices().Count==0,null);
            owner.RehydrateSafetySound();var live=_audio.SteamSafetyVoices().Single();
            RecordShellCheck("committed source logical safety voice reacquires exact backend range",live.Live&&live.Looping&&live.BackendReference==50&&live.BackendMaximum==10000&&live.Attachment=="a.limfront",live.ToString());
            RecordShellCheck("rehydration leaves source owner state exact",JsonSerializer.Serialize(owner.Capture())==savedOwner,null);
            owner.SafetySound!.Low(0);RecordShellCheck("restored safety voice releases cleanly",_audio.SteamSafetyVoices().Count==0,null);
        });
    }

    private void BuildSteamSafetyColdScenario()
    {
        void Step(string name,Action? run=null,Func<bool>? done=null,int max=1800)
            =>_shellSteps.Enqueue(new(){Name=name,Run=run,Done=done,MaxFrames=max});
        Step("load original USA profile before fresh safety restore",()=>BeginShellLoad(_shellMenu!.Sessions("usa-city-and-country").Single(s=>s.AuthoredProfileId=="447264-100028")));
        Step("wait for fresh source safety world",done:()=>_shellState==ShellStateKind.Driver,max:4800);
        Step("fresh process ordinary safety continuation",()=>
        {
            PauseShell("source safety fresh process");
            var snapshot=SnapshotStore.Load(ShellSavePath,out string error)??throw new InvalidDataException(error);
            var expected=snapshot.Trains.SelectMany(t=>t.VehicleDynamics??[]).Single(v=>v.EngineTick?.Steam?.SafetySound?.VoicePresent==true).EngineTick!.Steam!;
            var previous=_sim;LoadShellSession();
            RecordShellCheck("fresh safety restore replaces world",!ReferenceEquals(previous,_sim),_shellMessage);
            if(ReferenceEquals(previous,_sim))throw new InvalidDataException("Fresh safety restore refused.");
            var car=_sim!.Trains.SelectMany(t=>t.Vehicles).Single(v=>v.Spec.Traincar=="523:10070");var owner=_sim.SteamControl(car)!;
            RecordShellCheck("fresh safety source owner restores exact snapshot",JsonSerializer.Serialize(owner.Capture())==JsonSerializer.Serialize(expected),null);
            RecordShellCheck("fresh safety candidate has no premature OpenAL effect",_audio!.SteamSafetyVoices().Count==0,null);
            owner.RehydrateSafetySound();var voice=_audio.SteamSafetyVoices().Single();
            RecordShellCheck("fresh committed safety voice restarts original source clip at saved range",voice.Live&&voice.Looping&&voice.BackendReference==50&&voice.BackendMaximum==10000&&voice.Attachment=="a.limfront",voice.ToString());
            RecordShellCheck("fresh safety rehydration preserves source cache and thermal state",JsonSerializer.Serialize(owner.Capture())==JsonSerializer.Serialize(expected),null);
            owner.SafetySound!.Low(0);RecordShellCheck("fresh safety stop releases backend envelope",_audio.SteamSafetyVoices().Count==0,null);
        });
    }
}
