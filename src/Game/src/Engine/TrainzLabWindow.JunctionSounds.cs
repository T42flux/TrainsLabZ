namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private sealed class JunctionSoundOwner
    {
        public double ReadyAt;
    }
    private readonly Dictionary<int,JunctionSoundOwner> _junctionSoundOwners=[];
    private AudioEngine? _junctionSoundAudio;
    private int _junctionSoundGeneration=-1;

    private void PlayCommittedJunctionSound(int vertex,sbyte before,sbyte after)
    {
        if(_sceneryAudio?.TryEditedJunctionToggle93(vertex,before,after)==true)return;
        if(_sceneryAudio?.TryNativeJunctionToggle93(vertex,before,after)==true)return;
        if(before==after || _audio is null || _network is null || _junctionOverlay is null)return;
        if(_junctionOverlay.Named.Count>0 && _junctionOverlay.Named.All(n=>n.MappedVertex<0))
            _junctionOverlay.MapNames(_network);
        var lever=_junctionOverlay.Named.FirstOrDefault(n=>n.MappedVertex==vertex);
        if(lever is null || string.IsNullOrEmpty(lever.Kuid))return;
        string? clip=_audio.ResolveLever(lever.Kuid);
        // No authored per-asset mapping means silence. Never use train wheels
        // over points or a generic click as a replacement point-motor sound.
        if(clip is null)return;
        if(!ReferenceEquals(_junctionSoundAudio,_audio) || _junctionSoundGeneration!=_audio.PlaybackGeneration)
        {
            _junctionSoundOwners.Clear();
            _junctionSoundAudio=_audio;
            _junctionSoundGeneration=_audio.PlaybackGeneration;
        }
        if(!_junctionSoundOwners.TryGetValue(vertex,out var owner))
            _junctionSoundOwners.Add(vertex,owner=new JunctionSoundOwner());
        _audio.PollVoiceCompletions();
        if(_audio.PlaybackClock<owner.ReadyAt)return;
        string key="junction-toggle:"+vertex;
        // The original sound-script event retains one voice per lever. An
        // accepted second throw cannot restart/overlap its still-active sample.
        if(_audio.IsVoiceCompletionPending(key) || _audio.ReadVoiceState(key) is 0x1012 or 0x1013)return;
        // Original1e2844 clears the event voice and adds the current clock to
        // its authored repeat-delay1. Native18b5ec consumes reference5 only;
        // native18bb58 publishes shared backend maximum10000. Authored100
        // is not an OpenAL maximum; the source retains OpenAL's default rolloff1.
        if(_audio.Play(clip,lever.Position,1f,instanceKey:key,
            referenceDistance:5f,maxDistance:10000f,absoluteGain:true,rolloff:1f))
            _audio.ObserveOneShotCompletion(key,completedAt=>owner.ReadyAt=completedAt+1.0);
    }
}
