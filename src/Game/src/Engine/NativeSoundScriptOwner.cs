namespace TrainzLab.Engine;

/// <summary>SoundScriptObject1e46e8/1e4f00/1e5140 state. Backend handles
/// are logical owners, not OpenAL channel indices. Callback1e2844 adds the
/// native global clock to the previously chosen relative repeat delay.</summary>
public sealed class NativeSoundScriptOwner
{
    public sealed record Group(string Name,string Trigger,string[] Samples,float RepeatMinimum,float RepeatMaximum,
        float ValueMinimum,float ValueMaximum,float Volume,float ReferenceDistance,float SourceMaximumDistance,
        bool Positional,bool NoStartDelay,int Priority,string Attachment,float TriggerDelay);
    public sealed class State
    {
        public float Pending {get;internal set;}
        public string? Voice {get;internal set;}
    }
    public interface IVoices
    {
        string? Start(Group group,string sample,float gain);
        void Gain(string voice,float gain);
        void Release(string voice,int milliseconds);
        void Stop(string voice);
    }
    private readonly IVoices _voices;
    private readonly Func<int,int,int> _integer;
    private readonly Func<float,float,float> _range;
    public IReadOnlyList<Group> Groups {get;}
    public IReadOnlyList<State> States {get;}
    public float Value {get;private set;}
    public sealed record SavedGroup(string Name,float Pending,string? Voice);
    public SavedGroup[] Capture()=>Groups.Select((g,i)=>new SavedGroup(g.Name,States[i].Pending,States[i].Voice)).ToArray();
    public void Restore(float value,IReadOnlyList<SavedGroup> groups)
    {
        if(!float.IsFinite(value)||groups.Count!=Groups.Count||groups.Where((g,i)=>
            g.Name!=Groups[i].Name||!float.IsFinite(g.Pending)).Any())
            throw new InvalidDataException("Saved scenery SoundScript groups differ from their original asset.");
        Value=value;
        for(int i=0;i<groups.Count;i++){States[i].Pending=groups[i].Pending;States[i].Voice=groups[i].Voice;}
    }
    public NativeSoundScriptOwner(IReadOnlyList<Group> groups,IVoices voices,
        Func<int,int,int> integer,Func<float,float,float> range)
    {
        Groups=groups;States=groups.Select(_=>new State()).ToArray();
        _voices=voices;_integer=integer;_range=range;
    }
    public void Tick(float clock,float value)
    {
        Value=value;
        for(int i=0;i<Groups.Count;i++)
            if(Groups[i].Trigger.Length==0||Groups[i].Trigger=="carz")Update(i,clock);
    }
    public void Trigger(string trigger,float clock)
    {
        bool stop=trigger.StartsWith('/');if(stop)trigger=trigger[1..];
        for(int i=0;i<Groups.Count;i++)if(Groups[i].Trigger==trigger)
        {
            if(!stop)Update(i,clock);
            else if(States[i].Voice is {} voice){_voices.Stop(voice);States[i].Voice=null;}
        }
    }
    public void Completed(string voice,float clock)
    {
        foreach(var state in States)if(state.Voice==voice)
        {state.Voice=null;state.Pending+=clock;}
    }
    private void Update(int index,float clock)
    {
        var group=Groups[index];var state=States[index];
        float scale=NativeSoundScriptValue.Scale(Value,group.ValueMinimum,group.ValueMaximum);
        if(scale<=0)
        {
            if(state.Voice is{} released){_voices.Release(released,NativeSoundScriptValue.ValueReleaseMilliseconds);state.Voice=null;}
            return;
        }
        float gain=scale*group.Volume;
        if(state.Voice is{} live){_voices.Gain(live,gain);return;}
        if(state.Pending>clock||group.Samples.Length==0)return;
        int selected=_integer(0,group.Samples.Length-1);
        if((uint)selected>=(uint)group.Samples.Length)throw new InvalidDataException("Original SoundScript random sample index is outside its list.");
        state.Voice=_voices.Start(group,group.Samples[selected],gain);
        state.Pending=_range(group.RepeatMinimum,group.RepeatMaximum);
        if(state.Voice is null)state.Pending+=clock;
    }
    public void StopAll()
    {
        foreach(var state in States)if(state.Voice is{} voice){_voices.Stop(voice);state.Voice=null;}
    }
}
