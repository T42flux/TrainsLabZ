using System.Reflection;
using System.Text.Json;
using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    // Acceptance-only entry. The artifact sidecar declares a bounded compiled
    // API caller; normal source scripts, callback dispatch and audio stay intact.
    private void BuildWorldRawCompiledScenario()
    {
        void Step(string name,Action? run=null,Func<bool>? done=null,int max=1800)
            =>_shellSteps.Enqueue(new(){Name=name,Run=run,Done=done,MaxFrames=max});
        TrainVehicle[] cars=[];GslHost? probe=null;double probeClock=.001;
        var receipts=new List<JsonElement>();var tags=new Dictionary<string,string>();
        JsonElement Call(TrainVehicle car,string operation,string sample="load")
        {
            var type=typeof(GslHost);
            int id=(int)type.GetMethod("NextId",BindingFlags.NonPublic|BindingFlags.Instance)!.Invoke(probe,null)!;
            string message=JsonSerializer.Serialize(new{id,cmd="vehicle-control",rawProbe=true,key=car.SourceKey,operation,sample});
            string reply=(string)type.GetMethod("RequestSync",BindingFlags.NonPublic|BindingFlags.Instance)!
                .Invoke(probe,[message,"bounded actual compiled raw caller",30d])!;
            using var doc=JsonDocument.Parse(reply);var result=doc.RootElement.Clone();receipts.Add(result);return result;
        }
        void Feed()
        {
            if(!probe!.SynchronizeFrame(probeClock,_gslState,out string? error))throw new InvalidDataException(error);
            probeClock+=.001;
        }
        void Play(TrainVehicle car,string sample)
        {
            var owner=_worldRawSounds!;int before=owner.Observations.Count;long callbacks=probe!.NativeDriverCallsAccepted;
            var result=Call(car,"world7",sample);
            bool success=result.GetProperty("ok").GetBoolean();
            RecordShellCheck("compiled World7 returns original float10 for "+car.Spec.Traincar,success&&result.GetProperty("returnWord").GetUInt32()==0x41200000,result.ToString());
            RecordShellCheck("compiled caller crosses one real synchronous C# voice callback "+car.Spec.Traincar,
                success&&owner.Observations.Count==before+1&&probe.NativeDriverCallsAccepted==callbacks+1&&
                result.GetProperty("newStubs").GetArrayLength()==0&&result.GetProperty("nativeCalls").EnumerateArray().Any(c=>
                    c.GetProperty("signature").GetString()=="$float@World::PlaySound(Asset,string,float,float,float,GameObject,string,bool)"),null);
            if(!success||owner.Observations.Count!=before+1)throw new InvalidDataException("Actual compiled raw sound did not reach its voice owner.");
            var observed=owner.Observations[^1];var voice=_audio!.ReadVoice(observed.Tag)!.Value;
            tags[car.SourceKey]=observed.Tag;
            if(!_scene!.TryVehicleBodyFrame(car.SourceConsistIndex,car.SourceVehicleIndex,out var body))throw new InvalidDataException("Missing actual Hopper body frame.");
            string sha=sample=="load"?"df0bdd8108f2c4d66ce7d917c9b5729680f9fc3fa3a5fa17ed7c73b958540713":"9eb3cc675ed3f0a184011e2cfac15bf807d3880a2f4988cbedf357b1c3532288";
            RecordShellCheck("compiled packet uses own source Asset and exact actual recording "+car.Spec.Traincar,
                observed.Request.AssetKuid==car.Spec.Traincar&&observed.Request.SourceKey=="vehicle:"+car.SourceKey&&
                observed.Request.Filename==(sample=="load"?"coal_load1.wav":"coal_dump1.wav")&&observed.SampleSha256==sha,null);
            RecordShellCheck("compiled source scalar words and empty attachment reach actual Scene OpenAL "+car.Spec.Traincar,
                observed.Request.GainWord==0x447a0000&&observed.Request.ReferenceWord==0x41a00000&&
                observed.Request.SecondDistanceWord==0x447a0000&&observed.Request.BoolWord==0&&observed.Request.Attachment==""&&
                observed.ResolvedAttachment is null&&voice.Gain==1&&voice.ReferenceDistance==20&&voice.MaxDistance==10000&&
                (voice.Position-body.Position).Length<.0001f,voice.ToString());
        }
        Step("load normal source world for compiled raw sound integration",()=>BeginShellLoad(_shellMenu!.Sessions("outback-australia").First()));
        Step("wait for actual normal compiled raw world",done:()=>_shellState==ShellStateKind.Driver,max:4800);
        Step("admit genuine original Hopper models for the compiled API caller",()=>
        {
            PauseShell("compiled World raw sound acceptance");EnsureQuickDriveSavedConsists();_audio!.SetMasterVolume(0);
            var fixture=new QuickDriveSavedConsist("fixture:source-hopper-raw78","Source Hopper compiled raw fixture",
                new[]{new QuickDriveSavedVehicle("-1:101032",true),new QuickDriveSavedVehicle("-1:101254",true)},new string('0',64));
            var route=_sim!.AuthoredGeometry!.Route;NativeQuickDrivePlacementPlan? plan=null;
            foreach(var key in route.Source.Links.Keys.OrderByDescending(key=>route.Route.TryLength((int)key,out float length)?length:0))
            {
                if(!route.Route.TryLength((int)key,out float length))continue;
                try{plan=NativeQuickDrivePlacement.Prepare(_sim,_scene!.Assets,fixture,_quickDriveVehicleTemplates!,new((int)key,length*.75f,false),true);break;}
                catch(InvalidDataException){}
            }
            if(plan is null||!_sim.TryAdmitQuickDrivePlacement(plan,out string reason))throw new InvalidDataException("Cannot admit genuine original Hopper fixture.");
            _nativeSession!.Readback.PublishControlInputs();_nativeSession.Readback.Publish(0);cars=plan.Train.Vehicles.ToArray();
            RecordShellCheck("compiled raw fixture owns both genuine source Hopper templates",cars.Select(c=>c.Spec.Traincar).SequenceEqual(new[]{"-1:101032","-1:101254"}),null);
        });
        Step("wait for actual Hopper model modifiers",done:()=>cars.All(c=>_sim!.VehicleAnimation(c)is{Ready:true}),max:600);
        Step("execute unchanged original World wrappers through real C# callback and voice owner",()=>
        {
            string artifact=Environment.GetEnvironmentVariable("TRAINZLAB_RAW_PROBE")??throw new InvalidDataException("The explicit artifact compiled caller path is required.");
            string selected=_options.VmSidecarPath??RuntimePaths.Sidecar(_options.AssetsDir);
            string? previous=Environment.GetEnvironmentVariable("TRAINZLAB_PROBE_VM");
            try
            {
                Environment.SetEnvironmentVariable("TRAINZLAB_PROBE_VM",Path.GetDirectoryName(Path.GetFullPath(selected)));
                probe=GslHost.TryStart(artifact,Path.Combine(_options.AssetsDir,"maps",_scene!.Assets.MapId),RuntimePaths.Bridge(selected),null,10,
                    Path.Combine(_options.StateDir??".","raw-compiled-probe.log"))??throw new InvalidDataException("No actual compiled raw caller sidecar.");
            }
            finally{Environment.SetEnvironmentVariable("TRAINZLAB_PROBE_VM",previous);}
            probe.NativeWorldService=ApplyNativeWorldService;probe.BindNativeWorld(_sim!);Feed();
            RecordShellCheck("compiled raw integration uses actual enabled OpenAL",_audio!.Enabled,_audio.Status);
            foreach(var car in cars)
            {
                Play(car,"load");
                var actor=Call(car,"observe");
                RecordShellCheck("ordinary feed chooses genuine configured Hopper class "+car.Spec.Traincar,
                    actor.TryGetProperty("className",out var cls)&&cls.GetString()=="Hopper"&&actor.GetProperty("binding").ValueKind==JsonValueKind.Object,actor.ToString());
                int before=_worldRawSounds!.Observations.Count;long callbacks=probe.NativeDriverCallsAccepted;
                var loaded=Call(car,"BeginLoad");
                RecordShellCheck("natural compiled Hopper BeginLoad creates original source voice "+car.Spec.Traincar,
                    loaded.GetProperty("ok").GetBoolean()&&loaded.GetProperty("returnWord").GetUInt32()==0&&
                    loaded.GetProperty("className").GetString()=="Hopper"&&loaded.GetProperty("newStubs").GetArrayLength()==0&&
                    _worldRawSounds.Observations.Count==before+1&&probe.NativeDriverCallsAccepted==callbacks+1,loaded.ToString());
            }
            _audio.PauseAll();
        });
        Step("actual clone-only member keeps its compiled canonical caller and source voice",()=>
        {
            var world=_sim!;bool split=NativeManagerSplit.Split(cars[0],cars[1],false,world.SplitServices!);int flushed=world.FlushDeferredSplits();
            var clone=world.ActiveCloneManagers.Last();var moved=clone.Members.First();string old=tags[moved.SourceKey];
            RecordShellCheck("compiled regression uses actual native clone-only membership",split&&flushed>0&&!world.Trains.SelectMany(t=>t.Vehicles).Contains(moved),null);
            RecordShellCheck("fresh trigger resolver includes actual clone-only member identity",NativeTriggerIdentityKeys()(moved.NativeIdentity)=="vehicle:"+moved.SourceKey,null);
            Feed();var observed=Call(moved,"observe");
            RecordShellCheck("actual VM feed retains live canonical clone manager and vehicle",observed.GetProperty("live").GetBoolean()&&
                observed.GetProperty("trainKey").GetString()=="native-train:"+clone.ManagerIdentity,observed.ToString());
            _worldRawSounds!.Tick();
            RecordShellCheck("original compiled voice survives native transfer on its same Scene model",_audio!.ReadVoice(old)is{} retained&&retained.State==(int)OpenTK.Audio.OpenAL.ALSourceState.Paused,null);
            Play(moved,"dump");_audio!.PauseAll();
            RecordShellCheck("compiled clone integration has no refused callbacks or VM errors",probe!.NativeDriverCallsRefused==0&&probe.VmErrors.Count==0,null);
            File.WriteAllText(Path.Combine(_options.StateDir??".","raw-compiled-integration.json"),JsonSerializer.Serialize(new{
                schema="actual-scene-compiled-world-raw/1",receipts,clone=clone.ManagerIdentity,member=moved.SourceKey,
                callbackAccepted=probe.NativeDriverCallsAccepted,callbackRefused=probe.NativeDriverCallsRefused,
                boundary="Actual source-template physical admission, original compiled World7 wrapper/native8, canonical VM feed, existing synchronous C# callback, real Scene body and muted OpenAL. The request entry is an artifact API caller. Full Hopper loading/product/report/particles, original PCM decoder, raw voice cold policy and audible equivalence remain separate."},new JsonSerializerOptions{WriteIndented=true}));
            probe.Dispose();probe=null;
        });
    }
}
