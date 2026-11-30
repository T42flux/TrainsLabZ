using System.Text.Json;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private void BuildVehicleSoundScriptsScenario(bool cold)
    {
        void Step(string name,Action? run=null,Func<bool>? done=null,int max=1800)
            =>_shellSteps.Enqueue(new(){Name=name,Run=run,Done=done,MaxFrames=max});
        TrainVehicle[] cars=[];
        Step("load normal source world for physical hopper sound fixture",()=>BeginShellLoad(_shellMenu!.Sessions("outback-australia").First()));
        Step("wait for normal vehicle audio world",done:()=>_shellState==ShellStateKind.Driver,max:4800);
        Step("admit two actual source hopper models through normal factory",()=>
        {
            PauseShell("source vehicle SoundScript acceptance");EnsureQuickDriveSavedConsists();
            var descriptors=new[]{new QuickDriveSavedVehicle("-1:101032",true),new QuickDriveSavedVehicle("-1:101254",true)};
            var fixture=new QuickDriveSavedConsist("fixture:source-hopper-sounds","Source hopper audio fixture",descriptors,new string('0',64));
            var route=_sim!.AuthoredGeometry!.Route;NativeQuickDrivePlacementPlan? plan=null;
            foreach(var key in route.Source.Links.Keys.OrderByDescending(key=>route.Route.TryLength((int)key,out float length)?length:0))
            {
                if(!route.Route.TryLength((int)key,out float length))continue;
                try{plan=NativeQuickDrivePlacement.Prepare(_sim,_scene!.Assets,fixture,_quickDriveVehicleTemplates!,new((int)key,length*.75f,false),true);break;}
                catch(InvalidDataException){ }
            }
            if(plan is null||!_sim.TryAdmitQuickDrivePlacement(plan,out string reason))throw new InvalidDataException("Cannot admit original hopper model fixture.");
            _nativeSession!.Readback.PublishControlInputs();_nativeSession.Readback.Publish(0);
            cars=plan.Train.Vehicles.ToArray();_vehicleSoundScripts!.Tick();
            RecordShellCheck("physical hopper asset owners bind without substituting a physics coupler sound",cars.Length==2&&_vehicleSoundScripts.Owners>=2,null);
        });
        Step("wait for real original hopper GPU modifiers",done:()=>cars.All(c=>_sim!.VehicleAnimation(c)is {Ready:true}),max:600);
        Step(cold?"fresh physical audio continuation restore":"source door animation emits its actual recording",()=>
        {
            string file=Path.Combine(_options.StateDir??".","vehicle-sound-script-continuation.json");
            if(!cold)
            {
                int started=_vehicleSoundScripts!.Started,events=_vehicleSoundScripts.ModelEvents;
                foreach(var car in cars)
                {
                    var slot=_sim!.VehicleAnimation(car)!.MeshSlots.Values.First(s=>s.Resource.Events.Any(e=>e.Type==0&&e.Name=="door_close"));
                    slot.Holder.SetFrame(130,0);slot.Holder.SetFrame(160,.5f);
                }
                AdvanceCargoScenarioFrames(15);_audio!.Tick(0);_audio.PauseAll();
                RecordShellCheck("two physical models publish exact type0 events through source KIN",_vehicleSoundScripts.ModelEvents-events==2,null);
                RecordShellCheck("actual typed model events create two original asset-scoped OpenAL voices",_vehicleSoundScripts.Started-started==2,null);
                int before=_vehicleSoundScripts.Started;
                _nativeSession!.Audio!.PlayAssetSoundScript(cars[0],"door_close");
                RecordShellCheck("repeated trigger retains current source voice instead of cutting its tail",_vehicleSoundScripts.Started==before,null);
                RecordShellCheck("nonexistent asset trigger creates no fallback voice",!_nativeSession.Audio.PlayAssetSoundScript(cars[0],"not-an-original-event")&&_vehicleSoundScripts.Started==before,null);
                var saved=_vehicleSoundScripts.CaptureContinuation();
                RecordShellCheck("source model/voice continuation contains both physical owners and exact sample",saved.Owners.Count==2&&saved.Voices.Count==2&&saved.Voices.All(v=>v.Sample=="coupling_1.wav"&&!v.Playback.Looping&&v.Playback.DelayRemaining==0),null);
                File.WriteAllText(file,JsonSerializer.Serialize(saved,SessionSnapshotDoc.Json));
                var tampered=JsonSerializer.Deserialize<ScenerySoundContinuation>(JsonSerializer.Serialize(saved))!;
                tampered.Owners[0].Key="foreign:car";bool refused=false;
                try{VehicleSoundScriptSystem.ValidateContinuation(_scene!.Assets,tampered,_clock,_sim!);}catch(InvalidDataException){refused=true;}
                RecordShellCheck("detached audio validation refuses a foreign physical car before publication",refused,null);
            }
            var expected=JsonSerializer.Deserialize<ScenerySoundContinuation>(File.ReadAllText(file),SessionSnapshotDoc.Json)
                ??throw new InvalidDataException("No source vehicle audio continuation fixture.");
            if(_clock<expected.Clock)AdvanceCargoScenarioFrames((int)Math.Ceiling((expected.Clock-_clock)*60));
            string random=JsonSerializer.Serialize(_nativeSession!.CaptureContinuation("").World.OriginalRandom);
            _vehicleSoundScripts!.Dispose();_vehicleSoundScripts=new(_scene!.Assets,_audio!,_nativeSession,car=>_network!.PositionAt(car.Pose),()=>(float)_clock);
            _vehicleSoundScripts.RestoreContinuation(expected);_audio!.PauseAll();
            var after=_vehicleSoundScripts.CaptureContinuation();
            RecordShellCheck("physical audio restore preserves exact logical source groups",after.Owners.Select(o=>JsonSerializer.Serialize(new{o.Key,o.Kuid,o.Generation,o.Value,o.Groups})).SequenceEqual(
                expected.Owners.Select(o=>JsonSerializer.Serialize(new{o.Key,o.Kuid,o.Generation,o.Value,o.Groups}))),null);
            RecordShellCheck("physical audio restore retains original sample/offset and paused actual voice",after.Voices.Count==2&&after.Voices.All(v=>expected.Voices.Any(e=>e.Tag==v.Tag&&e.Sample==v.Sample&&Math.Abs(e.Playback.SecOffset-v.Playback.SecOffset)<.03))&&
                _audio.LiveVoices().Where(v=>v.Tag?.StartsWith("vehicle-owner:",StringComparison.Ordinal)==true).All(v=>!v.IsPlaying),null);
            RecordShellCheck("restoring source voice state does not consume the shared original RNG",JsonSerializer.Serialize(_nativeSession.CaptureContinuation("").World.OriginalRandom)==random,null);
            // The two-model list is a declared fixture rather than an authored
            // saved consist. Do not bypass the real world's source-list validator.
            File.WriteAllText(Path.Combine(_options.StateDir??".",cold?"vehicle-sounds-cold-receipt.json":"vehicle-sounds-warm-receipt.json"),JsonSerializer.Serialize(new{cold,owners=after.Owners.Count,voices=after.Voices.Count,
                boundary="Actual source model factory, admitted GPU modifier events and OpenAL voices; separate typed desktop audio restore. The fixture list is not an original saved consist. Ordinary production save field/validator and matched audible equivalence require separate acceptance."},new JsonSerializerOptions{WriteIndented=true}));
        });
    }
}
