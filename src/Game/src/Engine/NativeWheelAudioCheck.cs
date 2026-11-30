using OpenTK.Mathematics;

namespace TrainzLab.Engine;

internal static class NativeWheelAudioCheck
{
    public static void Run(string map,TrainSim sim,Train active,AudioEngine audio,
        TrainAudioSystem sys,List<TrainAudioCheck.CheckResult> checks)
    {
        void Check(string name,bool ok,string detail)=>checks.Add(new(map,"native-wheel",name,ok,detail));
        Check("OpenAL device available for wheel readbacks",audio.Enabled,"backend assertions require an actual device");
        if(!audio.Enabled)return;
        sys.Reset();audio.StopAll();
        int direction=active.Direction;float speed=active.Speed;
        bool throttle=active.Throttle,brake=active.Brake;
        Vector3 listener=sim.Network.PositionAt(active.Vehicles[0].Pose)+new Vector3(0,12,0);
        var bodyBefore=active.Vehicles.Select(v=>v.BodyDynamics.Copy()).ToArray();
        active.RestoreSnapshot(direction,8,active.Distance,false,false,false);
        active.UpdateBodyDynamics(sim.BodyGeometry,.01f);
        sys.Update(.01f,sim,listener);audio.Tick(.5f);
        var sources=sys.WheelSources;
        Check("vehicle wheel sources bounded",sources.Count>0 && sources.Count<=VehicleWheelAudio.MaxSources,$"{sources.Count} sources");
        var actual=sim.Trains.Where(t=>!t.Consumed).SelectMany(t=>t.Vehicles.Select(v=>(t,v)))
            .ToDictionary(p=>p.v.SourceKey);
        Check("each wheel source has its own vehicle position",sources.All(s=>
            actual.TryGetValue(s.Id,out var p) && audio.ReadVoice(s.Tag) is {} voice &&
            (voice.Position-sim.Network.PositionAt(p.v.Pose)).Length<1e-4),"source identities and live AL positions");
        Check("wheel source gain and pitch follow native policy",sources.All(s=>
            actual.TryGetValue(s.Id,out var p) && audio.ReadVoice(s.Tag) is {} voice &&
            Math.Abs(voice.Gain-NativeWheelAudio.Evaluate(p.v.BodyDynamics.Speed,true,false,true).Gain)<1e-6 && voice.Pitch==1),
            "absolute gain: no manifest multiplier or speed pitch tuning");
        Check("wheel source attenuation uses original backend parameters",sources.All(s=>
            audio.ReadVoice(s.Tag) is {} voice && voice.ReferenceDistance==15 && voice.MaxDistance==10000 && voice.Rolloff==1),
            "second caller distance argument is ignored by original backend");
        // Adding a consumed train changes the train-voice list but must not
        // restart an unchanged vehicle's independent wheel source.
        string[] tags=sources.Select(s=>s.Tag).ToArray();
        var transient=new Train(sim.Network){Name="wheel membership fixture",ConsistIndex=-99,Vehicles=new(),Consumed=true,
            BindReconstructionError=0,BindProjectionError=0};
        sim.Trains.Add(transient);sys.Update(.01f,sim,listener);
        Check("vehicle wheel sources survive train membership rebinding",tags.All(tag=>audio.ReadVoice(tag) is {}) &&
            sys.WheelSources.All(s=>tags.Contains(s.Tag)),"stable source vehicle identities after train-voice rebuild");
        sim.Trains.Remove(transient);
        active.RestoreSnapshot(-direction,8,active.Distance,false,false,false);
        active.UpdateBodyDynamics(sim.BodyGeometry,.01f);sys.Update(.01f,sim,listener);audio.Tick(.5f);
        Check("wheel gain follows signed per-car speed after reversal",sys.WheelSources.All(s=>
            actual.TryGetValue(s.Id,out var p) && audio.ReadVoice(s.Tag) is {} voice &&
            Math.Abs(voice.Gain-NativeWheelAudio.Evaluate(p.v.BodyDynamics.Speed,true,false,true).Gain)<1e-6),
            "actual vehicle speed stores; reversed motion is not forced to a magnitude");
        for(int i=0;i<active.Vehicles.Count;i++)active.Vehicles[i].BodyDynamics.Restore(bodyBefore[i]);
        active.RestoreSnapshot(direction,speed,active.Distance,throttle,brake,false);
        sys.Reset();audio.StopAll();

        const string probe="wheel-car:fade-fixture";
        Check("native loop opens with absolute gain",audio.PlayDrivingLoop("fx_in_between_wheel",probe,listener,.2f,1,15,10000,1,absoluteGain:true),"original waveform");
        audio.FadeInVoice(probe,500);audio.Tick(.25f);
        Check("wheel fade reaches half gain at 250 ms",audio.ReadVoice(probe) is {} half && Math.Abs(half.Gain-.1f)<1e-5,"500 ms attack");
        audio.UpdateVoice(probe,.4f);
        Check("gain updates preserve the in-progress fade",audio.ReadVoice(probe) is {} changed && Math.Abs(changed.Gain-.2f)<1e-5,"gain setter does not jump to full volume");
        audio.PauseAll();audio.Tick(.25f);
        Check("pause freezes the wheel attack",audio.ReadVoice(probe) is {} paused && Math.Abs(paused.Gain-.2f)<1e-5,"paused clock");
        audio.ResumeAll();audio.Tick(.25f);
        Check("resume completes the wheel attack",audio.ReadVoice(probe) is {} full && Math.Abs(full.Gain-.4f)<1e-5,"native full gain");
        int sequence=audio.Played;audio.ReleaseVoice(probe,500);audio.Tick(.25f);
        Check("wheel release reaches half gain at 250 ms",audio.ReadVoice(probe+":release:"+sequence) is {} released && Math.Abs(released.Gain-.2f)<1e-5,"500 ms release");
        audio.Tick(.25f);
        Check("wheel release completes without a lingering source",audio.CountVoices()==0,"source stopped after 500 ms");
        audio.StopAll();
        foreach(var clip in new[]{"fx_wheel_clang_slow","fx_wheel_clang_slow_med"})
        {
            string tag="clatter-backend:"+clip;
            bool opened=audio.PlayDrivingLoop(clip,tag,listener,.4f,1.5f,30,10000,1,absoluteGain:true);
            Check("clatter loop absolute gain and backend distance "+clip,opened && audio.ReadVoice(tag) is {} v &&
                Math.Abs(v.Gain-.4f)<1e-6 && v.Pitch==1.5f && v.ReferenceDistance==30 && v.MaxDistance==10000 && v.Rolloff==1,
                "actual OpenAL parameters after manifest resolution");
            audio.Stop(tag);
        }
        bool jointOpened=audio.Play("fx_wheel_clang1",listener,.35f,instanceKey:"joint-backend",
            referenceDistance:30,maxDistance:10000,absoluteGain:true,rolloff:1);
        Check("joint absolute gain and backend distance",jointOpened && audio.ReadVoice("joint-backend") is {} j &&
            Math.Abs(j.Gain-.35f)<1e-6 && j.ReferenceDistance==30 && j.MaxDistance==10000 && j.Rolloff==1,
            "native one-shot gain reaches OpenAL without manifest scaling");
        audio.StopAll();
    }
}
