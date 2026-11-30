namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private readonly Dictionary<TrainVehicle,uint> _directBellCars83=new();
    private readonly Dictionary<TrainVehicle,uint> _desiredBellCars83=new();
    private bool ApplyDirectBellAudio83(string source,bool on)
    {
        if(_audio is not{Enabled:true}audio||_sim is not{}world||
            !source.StartsWith("native-train:",StringComparison.Ordinal)||!uint.TryParse(source[13..],out uint identity))return false;
        // Logical bell state is already committed by the trigger owner. Reconcile
        // the actual current membership, including split/merged native managers.
        UpdateDirectBellEmitters83();
        return true;
    }
    private void UpdateDirectBellEmitters83()
    {
        if(_gslHost is not{IsInProcess83:true}host||_sim?.NativeWorld is not{}native||_network is null||_audio is null)return;
        _desiredBellCars83.Clear();
        foreach(string source in host.ActiveInProcessBells83())
        {
            if(!uint.TryParse(source[13..],out uint identity))throw new InvalidDataException("Native bell source identity is invalid.");
            bool found=false;
            foreach(var manager in native.Managers)
                foreach(var car in manager.Members)
                {
                    if(_sim.NativeManagerIdentityOf(car)!=identity)continue;
                    found=true;
                    string? clip=_audio.ResolveBellForTraincar83(car.Spec?.Traincar??car.SourceTraincarKuid??"");
                    if(clip is null)continue;
                    _desiredBellCars83[car]=identity;
                }
            if(!found)host.RetireInProcessBell83(source);
        }
        // Retire OLD owners before starting a cold-restored car with the same
        // durable identity; otherwise retirement would release its new voice.
        foreach(var car in _directBellCars83.Keys.Where(car=>!_desiredBellCars83.ContainsKey(car)).ToArray())
        {
            _audio.ReleaseVoice(NativeBellTag83(car),250);
            _directBellCars83.Remove(car);
        }
        foreach(var pair in _desiredBellCars83)
        {
            var car=pair.Key;string tag=NativeBellTag83(car);
            int? state=_audio.ReadVoiceState(tag);
            if(state is not((int)OpenTK.Audio.OpenAL.ALSourceState.Playing) and not((int)OpenTK.Audio.OpenAL.ALSourceState.Paused))
            {
                string? clip=_audio.ResolveBellForTraincar83(car.Spec?.Traincar??car.SourceTraincarKuid??"");
                if(!_audio.Play(clip,_network.PositionAt(car.Pose),1,loop:true,instanceKey:tag,
                    // Original voice stores authored max500, but18bb58 sends
                    // AL_MAX_DISTANCE=10000 for the shared spatial backend.
                    voiceClass:AudioEngine.VoiceClass.Critical,referenceDistance:25,maxDistance:10000,
                    absoluteGain:true,rolloff:1))continue;
            }
            _directBellCars83[car]=pair.Value;
            _audio.UpdateVoice(tag,position:_network.PositionAt(car.Pose));
        }
    }
    private static string NativeBellTag83(TrainVehicle car)=>"native-bell:car:"+car.NativeIdentity;
}
