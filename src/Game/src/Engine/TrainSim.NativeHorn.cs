namespace TrainzLab.Engine;

public sealed partial class TrainSim
{
    /// <summary>Original53fc2c horn dispatch writes this car's+b24 and invokes
    /// its start/stop receiver immediately. The current manager owns the pulse;
    /// a split clone must never read its former source Train's pulse.</summary>
    public bool SetNativeHornDemand(TrainVehicle car,float value)
    {
        if(!_voices.TryGetValue(car,out var voices)||_audioSeam is null)return false;
        object? owner=ManagerOfCar(car);
        NativeManagerState? state=owner switch
        {
            Train train=>train.Physics.EngineControls.Graph.State,
            NativeManagerClone clone=>clone.State,
            _=>null,
        };
        if(state is null)return false;
        car.NativeHornDemand=value;
        voices.HornValue=value;
        if(value==1f||state.Pulse!=0)
        {
            if(voices.HornSounding==0)
            {
                Train train=owner is Train current?current:((NativeManagerClone)owner!).Source;
                string? id=_audioSeam.ResolveHorn(train,car);
                if(id is null)return false;
                _audioSeam.StartHorn(id,car);
                voices.Receiver?.SetEnabled(1);
                voices.HornSounding=1;
            }
        }
        else if(voices.HornSounding!=0)
        {
            _audioSeam.StopHorn(car);
            state.Pulse=0;
            voices.Receiver?.SetEnabled(0);
            voices.HornSounding=0;
        }
        return true;
    }

    internal void BindNativeHornEngineApi()
    {
        NativeCabHornQuery=car=>car.NativeHornDemand;
        NativeCabHornSetter=(car,value)=>
        {
            if(!SetNativeHornDemand(car,value))
                throw new InvalidDataException("Horn request has no current native car/audio owner.");
        };
    }

    /// <summary>PC cold-open adapter: logical source flags persist, OpenAL handles
    /// do not. Reacquire only the flagged cars. This restarts their source queue;
    /// it does not claim original on-device sample-cursor restoration.</summary>
    internal void ReacquireSavedNativeHorns()
    {
        if(_audioSeam is null)return;
        foreach(var (car,voices) in _voices)
        {
            if(voices.HornSounding==0)continue;
            object? owner=ManagerOfCar(car);
            Train? train=owner as Train??(owner as NativeManagerClone)?.Source;
            if(train is null)continue;
            string? id=_audioSeam.ResolveHorn(train,car);
            if(id is null)throw new InvalidDataException("Saved sounding horn has no source HornSoundSpec.");
            _audioSeam.StartHorn(id,car);
            voices.Receiver?.SetEnabled(1);
        }
    }
}
