using System.Text.Json;
using OpenTK.Audio.OpenAL;
using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private void BuildWorldRawSoundScenario()
    {
        Directory.CreateDirectory(_options.StateDir??".");
        void Step(string name,Action? run=null,Func<bool>? done=null,int max=1800)
            =>_shellSteps.Enqueue(new(){Name=name,Run=run,Done=done,MaxFrames=max});
        string? oldTag=null,carKey=null;
        Step("load original normal Outback raw sound model owner",()=>BeginShellLoad(_shellMenu!.Sessions("outback-australia").First()));
        Step("wait for actual normal raw sound world",done:()=>_shellState==ShellStateKind.Driver,max:4800);
        Step("typed original raw sound uses real source recording and scene attachment",()=>
        {
            PauseShell("source raw sound acceptance");
            var car=_sim!.Trains.SelectMany(t=>t.Vehicles).First(c=>c.Spec.Traincar=="-1:100778");carKey=car.SourceKey;
            var audio=_audio!;audio.SetMasterVolume(0);
            var owner=_worldRawSounds??throw new InvalidDataException("Missing actual normal raw sound owner.");
            RecordShellCheck("raw sound uses actual enabled OpenAL backend",audio.Enabled,audio.Status);
            object Play(string? key,string? attachment,string file="coal_load1.wav")=>ApplyNativeWorldService("world-sound-play",JsonSerializer.SerializeToElement(new{
                assetKuid="-1:101032",filename=file,gainWord=0x3e800000u,referenceWord=0x41200000u,
                secondDistanceWord=0x43960000u,sourceKey=key,attachment,boolWord=0u}));
            var result=JsonSerializer.SerializeToElement(Play("vehicle:"+carKey,"a.cabback"));
            var first=owner.Observations[^1];oldTag=first.Tag;
            RecordShellCheck("actual world callback returns original float10 bits",result.GetProperty("returnWord").GetUInt32()==0x41200000&&result.GetProperty("status").GetString()=="Played",result.ToString());
            var frame=_scene!.Cabs!.RenderAttachments!.Vehicles[car.Spec.Traincar].Frames["a.cabback"];
            if(!_scene.TryVehicleBodyFrame(car.SourceConsistIndex,car.SourceVehicleIndex,out var body))throw new InvalidDataException("No actual source body frame.");
            Vector3 expected=body.Position+Vector3.TransformVector(NativeVehicleRenderPlacement.ToRender(frame.NativePosition),body.Rotation);
            var voice=audio.ReadVoice(first.Tag)!.Value;
            RecordShellCheck("original attachment composes through actual current Scene body",(voice.Position-expected).Length<.0001f&&first.ResolvedAttachment=="a.cabback",$"actual={voice.Position} expected={expected}");
            RecordShellCheck("scalar source gain/range are not XYZ",voice.Gain==.25f&&voice.ReferenceDistance==10&&voice.MaxDistance==10000&&voice.Rolloff==1,voice.ToString());
            RecordShellCheck("normal callback retains exact asset and unused raw words",first.Request.AssetKuid=="-1:101032"&&first.Request.SecondDistanceWord==0x43960000u&&first.Request.BoolWord==0&&first.SampleSha256=="df0bdd8108f2c4d66ce7d917c9b5729680f9fc3fa3a5fa17ed7c73b958540713",null);
            Play("vehicle:"+carKey,"missing-source-attachment");var fallback=owner.Observations[^1];
            RecordShellCheck("actual missing attachment falls back to model node",fallback.ResolvedAttachment is null&&(audio.ReadVoice(fallback.Tag)!.Value.Position-body.Position).Length<.0001f,null);
            Play(null,null);var flat=owner.Observations[^1];
            RecordShellCheck("actual null target stays listener relative",flat.ResolvedAttachment is null&&audio.ReadVoice(flat.Tag)!.Value.Position==Vector3.Zero,null);
            foreach(var (filename,expectedHash) in new[]{
                ("squelch_longer.mp3","a6966f72500f42a8e63323bfbe0746148bc7396369009777665c8c1f7439b6ce"),
                ("squelch_short.mp3","2f8b3943e9de9e2f0986858a2df13705c2c74192e33d9965e94c476d96edbc08"),
                ("squelch_shorter.mp3","73b4f5a349be740711275c518996b2d54fed4cfd381e52e53fa0643d6fc00db6")})
            {
                owner.Play(new("-3:10219",filename,0x3f800000,0x41200000,0x43960000,null,null,0));
                var confirmation=owner.Observations[^1];var current=audio.ReadVoice(confirmation.Tag);
                RecordShellCheck("original command recording reaches real raw audio backend "+filename,
                    confirmation.SampleSha256==expectedHash&&current is{State:(int)ALSourceState.Playing}&&
                    current.Value.Position==Vector3.Zero&&audio.LiveVoices().Any(v=>v.Tag==confirmation.Tag&&!v.Looping),confirmation.SampleSha256);
            }
            int before=owner.Observations.Count,played=audio.Played;bool refused=false;
            try{Play("vehicle:foreign-source-key",null);}catch(InvalidDataException){refused=true;}
            RecordShellCheck("foreign current model refuses without fabricated success or voice",refused&&owner.Observations.Count==before&&audio.Played==played,null);
            refused=false;try{Play(null,null,"subdir/coal_load1.wav");}catch(InvalidDataException){refused=true;}
            RecordShellCheck("normal resource lookup does not collapse source path to basename",refused&&owner.Observations.Count==before&&audio.Played==played,null);
            audio.PauseAll();owner.Tick();
            RecordShellCheck("normal paused raw voice retains its attachment",(audio.ReadVoice(first.Tag)!.Value.Position-expected).Length<.0001f,null);
            File.WriteAllText(Path.Combine(_options.StateDir??".","raw-sound-normal-receipt.json"),JsonSerializer.Serialize(new{
                schema="normal-world-raw-sound/1",carKey,first.Request,first.SampleSha256,first.Tag,
                position=new[]{voice.Position.X,voice.Position.Y,voice.Position.Z},voice.Gain,voice.ReferenceDistance,voice.MaxDistance,
                boundary="Actual ordinary Scene/body/catalogue/service/OpenAL consumer; explicit API arguments. Compiled wrapper wire is checked separately. This is not audible, raw-voice save restoration, full Hopper lifecycle or original native PCM decoding parity."},new JsonSerializerOptions{WriteIndented=true}));
        });
        Step("live split-clone model keeps existing and new attached raw voices",()=>
        {
            var sim=_sim!;var audio=_audio!;var owner=_worldRawSounds!;
            var train=sim.Trains.Where(t=>!t.Consumed&&t.Vehicles.Count>=2&&t.Vehicles.Count<=8)
                .OrderBy(t=>t.Vehicles.Count).First();
            var pairs=train.Vehicles.Zip(train.Vehicles.Skip(1)).Where(pair=>
                pair.First.SourceGeometry?.Motion is {} a&&pair.Second.SourceGeometry?.Motion is {} b&&
                (ReferenceEquals(a.Rear,b)&&ReferenceEquals(b.Front,a)||ReferenceEquals(a.Front,b)&&ReferenceEquals(b.Rear,a))).ToArray();
            if(pairs.Length==0)throw new InvalidDataException("No real reciprocal source car pair for raw voice lifetime acceptance.");
            var tags=new Dictionary<string,string>();
            foreach(var car in train.Vehicles)
            {
                owner.Play(new("-1:101032","coal_load1.wav",0x3e800000,0x41200000,0x43960000,"vehicle:"+car.SourceKey,null,0));
                tags.Add(car.SourceKey,owner.Observations[^1].Tag);
            }
            audio.PauseAll();
            bool split=NativeManagerSplit.Split(pairs[0].First,pairs[0].Second,false,
                sim.SplitServices??throw new InvalidOperationException("No actual native split services."));
            int flushed=sim.FlushDeferredSplits();
            var clone=sim.ActiveCloneManagers.LastOrDefault()??throw new InvalidDataException("No actual activated split clone.");
            var moved=clone.Members.First();
            RecordShellCheck("raw sound regression exercises actual clone-only native membership",split&&flushed>0&&
                !sim.Trains.SelectMany(t=>t.Vehicles).Contains(moved)&&clone.Members.Contains(moved),null);
            owner.Tick();
            string existing=tags[moved.SourceKey];
            RecordShellCheck("already playing raw voice follows the still-live split model",audio.ReadVoice(existing) is {} retained&&
                retained.State==(int)OpenTK.Audio.OpenAL.ALSourceState.Paused,null);
            owner.Play(new("-1:101032","coal_dump1.wav",0x3e800000,0x41200000,0x43960000,"vehicle:"+moved.SourceKey,null,0));
            string next=owner.Observations[^1].Tag;
            if(!_scene!.TryVehicleBodyFrame(moved.SourceConsistIndex,moved.SourceVehicleIndex,out var body))
                throw new InvalidDataException("No actual split member Scene body.");
            RecordShellCheck("new raw call resolves same actual current split model node",audio.ReadVoice(next) is {} voice&&
                (voice.Position-body.Position).Length<.0001f,null);
        });
        Step("replace actual source world without leaking raw attachment voices",()=>BeginShellLoad(_shellMenu!.Sessions("outback-australia").First()));
        Step("wait for new normal raw sound owner",done:()=>_shellState==ShellStateKind.Driver,max:4800);
        Step("old raw voice retired and new owner has no reused attachment",()=>
        {
            PauseShell("source raw sound replacement");
            RecordShellCheck("world replacement releases old tagged raw voice",oldTag is not null&&_audio!.ReadVoice(oldTag) is null,null);
            RecordShellCheck("new source raw sound owner is separate and empty",_worldRawSounds is not null&&_worldRawSounds.Observations.Count==0,null);
        });
    }
}
