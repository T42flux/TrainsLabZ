using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>Between-wheel loop follows original vehicle identity and position.
/// The four-source budget is port policy, not a recovered native mixer limit.</summary>
public sealed class VehicleWheelAudio
{
    public const int MaxSources=4;
    private sealed class Slot
    {
        public required string Id;
        public required string Tag;
        public bool Active;
        public float Gain;
    }
    private readonly AudioEngine _audio;
    private readonly Action<int,string,string,float,Vector3> _log;
    private readonly Dictionary<string,Slot> _slots=new();
    private readonly List<(Train Train,TrainVehicle Vehicle,int Index,Vector3 Position,float Distance)> _candidates=new();
    private readonly HashSet<string> _selected=new();
    private readonly List<string> _removed=new();
    public VehicleWheelAudio(AudioEngine audio,Action<int,string,string,float,Vector3> log)
    { _audio=audio;_log=log; }
    public int ActiveSources=>_slots.Values.Count(s=>s.Active);

    public void Reset()
    {
        foreach(var s in _slots.Values)_audio.Stop(s.Tag);
        _audio.StopVoiceFamily("wheel-car:");
        _slots.Clear();_candidates.Clear();_selected.Clear();_removed.Clear();
    }

    public void Update(TrainSim sim,Vector3 listener)
    {
        _candidates.Clear();_selected.Clear();
        for(int i=0;i<sim.Trains.Count;i++)
        {
            var train=sim.Trains[i];
            if(train.Consumed)continue;
            foreach(var vehicle in train.Vehicles)
            {
                if(vehicle.Spec.DisableExtraTrackSounds)continue;
                var position=sim.Network.PositionAt(vehicle.Pose);
                float distance=(position-listener).LengthSquared;
                if(distance>TrainAudioSystem.AudibleRange*TrainAudioSystem.AudibleRange)continue;
                // Existing native loops remain allocated with zero gain below
                // the threshold. New stationary cars need no source.
                if((float)((double)vehicle.BodyDynamics.Speed*3.6)<=20 && !_slots.ContainsKey(vehicle.SourceKey))continue;
                _candidates.Add((train,vehicle,i,position,distance));
            }
        }
        _candidates.Sort((a,b)=>a.Distance.CompareTo(b.Distance));
        for(int i=0;i<Math.Min(MaxSources,_candidates.Count);i++)
        {
            var candidate=_candidates[i];
            string id=candidate.Vehicle.SourceKey;_selected.Add(id);
            if(!_slots.TryGetValue(id,out var slot))
                _slots[id]=slot=new Slot{Id=id,Tag="wheel-car:"+id};
            // Consume the recovered signed per-vehicle speed store, including its
            // native .3 m/s update hysteresis. Admission budgets remain port policy.
            var command=NativeWheelAudio.Evaluate(candidate.Vehicle.BodyDynamics.Speed,true,false,slot.Active);
            if(!command.Active)continue;
            slot.Gain=command.Gain;
            if(command.Start)
            {
                slot.Active=_audio.PlayDrivingLoop("fx_in_between_wheel",slot.Tag,candidate.Position,
                    command.Gain,1,NativeWheelAudio.ReferenceDistance,NativeWheelAudio.MaxDistance,1,
                    absoluteGain:true);
                if(slot.Active)
                {
                    _audio.FadeInVoice(slot.Tag,NativeWheelAudio.FadeMilliseconds);
                    _log(candidate.Index,candidate.Train.Name,"wheel-loop",command.Gain,candidate.Position);
                }
            }
            else slot.Active=_audio.UpdateVoice(slot.Tag,command.Gain,1,candidate.Position);
        }
        _removed.Clear();
        foreach(var id in _slots.Keys)
            if(!_selected.Contains(id))_removed.Add(id);
        foreach(var id in _removed)
        {
            var slot=_slots[id];
            if(slot.Active)_audio.ReleaseVoice(slot.Tag,NativeWheelAudio.FadeMilliseconds);
            _slots.Remove(id);
        }
    }
    public IReadOnlyList<(string Id,string Tag,float Gain)> ReadSources()=>
        _slots.Values.Where(s=>s.Active).Select(s=>(s.Id,s.Tag,s.Gain)).ToArray();
}
