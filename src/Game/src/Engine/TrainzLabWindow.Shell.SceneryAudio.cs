using System.Text.Json;
using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private void BuildSceneryAudioSaveScenario(bool cold)
    {
        void Step(string name,Action? run=null,Func<bool>? done=null,int max=1800)
            =>_shellSteps.Enqueue(new(){Name=name,Run=run,Done=done,MaxFrames=max});
        Step("load actual source Outback Free Drive",()=>BeginShellLoad(_shellMenu!.Sessions("outback-australia")
            .Single(s=>s.AuthoredProfileId=="447264-100021")));
        Step("wait for source Outback world",done:()=>_shellState==ShellStateKind.Driver,max:4800);
        Step(cold?"fresh process restores active original scenery owners":"ordinary save captures active original scenery owners",()=>
        {
            PauseShell("scenery audio normal save acceptance");
            if(!cold)
            {
                var scenery=_sceneryAudio??throw new InvalidDataException("No actual scenery audio owner.");
                var source=scenery.Sources.First(s=>s.Groups.Any(g=>g.Trigger.Length==0&&
                    NativeSoundScriptValue.Scale(1,g.ValueMinimum,g.ValueMaximum)>0&&
                    g.Samples.Any(sample=>_audio!.HasSound("scenery:"+s.Kuid+":"+sample))));
                _camera!.Position=source.Position+new Vector3(0,2,0);
                SetEnvironmentTimeOfDay(12,"scenery audio normal save acceptance");
                TickScenerySounds();_audio!.Tick(0);_audio.PauseAll();
                RecordShellCheck("actual source scenery voices are active before save",scenery.CaptureContinuation().Voices.Count>0,null);
                bool saved=SaveShellSession();
                RecordShellCheck("ordinary save accepts active source scenery and live VM",saved,_shellMessage);
                if(!saved)throw new InvalidDataException(_shellMessage);
            }
            var doc=SnapshotStore.Load(ShellSavePath,out string error)??throw new InvalidDataException(error);
            var expected=doc.SceneryAudio??throw new InvalidDataException("Ordinary saved scenery owner block is missing.");
            string groups=JsonSerializer.Serialize(expected.Owners);
            string random=JsonSerializer.Serialize(doc.Native!.World.OriginalRandom);
            var oldWorld=_sim;LoadShellSession();
            RecordShellCheck("ordinary load replaces actual world",!ReferenceEquals(oldWorld,_sim),_shellMessage);
            if(ReferenceEquals(oldWorld,_sim))throw new InvalidDataException(_shellMessage);
            var restored=_sceneryAudio??throw new InvalidDataException("No recreated source scenery owner.");
            var after=restored.CaptureContinuation();
            RecordShellCheck("ordinary load retains all original owner and group state",JsonSerializer.Serialize(after.Owners)==groups,null);
            RecordShellCheck("ordinary load retains source admission and receiver aliases",after.Admitted.SequenceEqual(expected.Admitted)&&
                JsonSerializer.Serialize(after.Events)==JsonSerializer.Serialize(expected.Events),null);
            RecordShellCheck("ordinary load retains real source playback recipes",after.Voices.Count==expected.Voices.Count&&
                after.Voices.All(v=>expected.Voices.Any(s=>s.Tag==v.Tag&&s.Sample==v.Sample&&
                    s.Playback.DelayRemaining==v.Playback.DelayRemaining&&Math.Abs(s.Playback.SecOffset-v.Playback.SecOffset)<.03)),null);
            RecordShellCheck("ordinary restored source voices are paused",_audio!.LiveVoices().Where(v=>
                v.Tag?.StartsWith("scenery-owner:",StringComparison.Ordinal)==true).All(v=>!v.IsPlaying),null);
            string Random()=>JsonSerializer.Serialize(_nativeSession!.CaptureContinuation("").World.OriginalRandom);
            RecordShellCheck("ordinary load retains shared original RNG",Random()==random,null);
            TickScenerySounds();_audio.Tick(0);
            RecordShellCheck("same-clock source continuation does not reselect samples",Random()==random,null);
            RecordShellCheck("same-clock continuation retains all source group state",
                JsonSerializer.Serialize(restored.CaptureContinuation().Owners)==groups,null);
            var directory=_options.StateDir??".";
            File.WriteAllText(Path.Combine(directory,cold?"scenery-audio-cold-continuation.json":"scenery-audio-normal-save.json"),
                JsonSerializer.Serialize(new{schema="source-scenery-normal-save-continuation/1",cold,
                    sourceOwners=after.Owners.Count,voices=after.Voices.Count,sourceCatalog=after.CatalogSha256,
                    boundary="Ordinary window save/load, live VM and actual OpenAL source voices. Optional desktop playback snapshot; original ssn serialization and matched audible parity are not inferred."},
                    new JsonSerializerOptions{WriteIndented=true}));
        });
    }
}
