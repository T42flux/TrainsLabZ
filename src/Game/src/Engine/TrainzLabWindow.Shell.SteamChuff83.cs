using System.Text.Json;
using OpenTK.Audio.OpenAL;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private void BuildSteamChuff83Scenario()
    {
        void Step(string name,Action? run=null,Func<bool>? done=null,int max=2400)=>
            _shellSteps.Enqueue(new(){Name=name,Run=run,Done=done,MaxFrames=max});
        TrainVehicle? car=null;double began=0;float distance=0;var samples=new List<object>();bool sounding=false;
        Step("load original Big Boy authored session",()=>BeginShellLoad(_shellMenu!.Sessions("usa-city-and-country").Single(s=>s.AuthoredProfileId=="447264-100028")));
        Step("wait for actual Big Boy Driver",done:()=>_shellState==ShellStateKind.Driver,max:24000);
        Step("start ordinary Big Boy driving",()=>
        {
            _shellSettings.AutoPauseOnFocusLoss=false;
            car=_sim!.Trains.SelectMany(t=>t.Vehicles).Single(c=>c.Spec.Traincar=="523:10070");
            var train=_sim.Trains.Single(t=>t.Vehicles.Contains(car));
            SelectActiveTrain(_sim.Trains.IndexOf(train),car.SourceKey);SelectDriverCamera("Chase view");ResetDriverChase();
            ShellFocusChanged(true);SetDriverDcc(.7f);began=_shellWall.Elapsed.TotalSeconds;distance=car.SourceGeometry!.Coordinate.Distance;
        },()=>
        {
            var owner=_sim!.SteamSound(car!);var tags=NativeAudioOwner!.SteamPlayingTags83.Where(t=>t.Contains(":piston:",StringComparison.Ordinal)).ToArray();
            sounding|=tags.Length>0;
            if(samples.Count==0||_shellWall.Elapsed.TotalSeconds-began>samples.Count*.25)
                samples.Add(new{seconds=_shellWall.Elapsed.TotalSeconds-began,owner.Updates,owner.BeatTests,pistons=owner.Created.Count(c=>c.Kind=="piston"),tags,
                    voices=tags.Select(t=>_audio!.ReadVoice(t)?.ToString()).ToArray()});
            return _shellWall.Elapsed.TotalSeconds-began>=8;
        });
        Step("verify natural rendered wheel-driven chuffs",()=>
        {
            var owner=_sim!.SteamSound(car!);
            RecordShellCheck("actual Big Boy moves under ordinary DCC",ActiveShellTrain()!.Speed>.05f&&Math.Abs(car!.SourceGeometry!.Coordinate.Distance-distance)>.1,null);
            RecordShellCheck("real rendered bogie clock emits original piston strokes",owner.Updates>60&&owner.Created.Count(c=>c.Kind=="piston")>=3,"updates="+owner.Updates+" piston="+owner.Created.Count(c=>c.Kind=="piston"));
            RecordShellCheck("actual OpenAL plays wheel-triggered chuffs",_audio!.Enabled&&sounding,null);
            RecordShellCheck("native world remains active",_nativeSession is{Suspended:false},null);
            File.WriteAllText(Path.Combine(_options.StateDir!,"steam-chuff83.json"),JsonSerializer.Serialize(new{samples,qualification="Actual normal-clock Big Boy DCC travel, Scene bogie animation, production exhaust owner and real OpenAL source observations. No supplied animation phase, forced result, accelerated simulation or original-device listening claim."},new JsonSerializerOptions{WriteIndented=true}));
        });
    }
}
