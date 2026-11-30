using OpenTK.Audio.OpenAL;

namespace TrainzLab.Engine;

public sealed partial class AudioEngine
{
    public sealed record SoundScriptPlayback(float Gain,float Pitch,bool Looping,
        float SecOffset,double DelayRemaining,double? DeadlineRemaining,double? ReleaseRemaining,bool SilentRelease=false,
        [property: System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
        bool Parked = false);
    public static void ValidateSoundScriptPlayback(SoundScriptPlayback state)
    {
        if(!float.IsFinite(state.Gain)||state.Gain<0||!float.IsFinite(state.Pitch)||state.Pitch is <.01f or >10||
            !float.IsFinite(state.SecOffset)||state.SecOffset<0||!double.IsFinite(state.DelayRemaining)||state.DelayRemaining is <0 or >4.001||
            state.DeadlineRemaining is {} deadline&&(!double.IsFinite(deadline)||deadline<0)||
            state.ReleaseRemaining is {} release&&(!double.IsFinite(release)||release is <0 or >.501)||
            state.DelayRemaining>0&&state.SecOffset!=0||state.SilentRelease&&state.ReleaseRemaining is null||
            state.Parked&&(!state.Looping||state.DelayRemaining!=0||state.DeadlineRemaining is not null||
                state.ReleaseRemaining is not null||state.SilentRelease))
            throw new InvalidDataException("Invalid saved scenery playback state.");
    }
    public SoundScriptPlayback? CaptureSoundScriptPlayback(string tag)
    {
        if(!Enabled)return null;
        if(CaptureParkedPlayback97f13(tag) is {} parked97f13)return parked97f13; // build97-fix13: released far loop
        for(int i=0;i<_sources.Length;i++)if(_sourceTag[i]==tag)
        {
            int source=_sources[i];int status=AL.GetSource(source,ALGetSourcei.SourceState);
            if(status is not ((int)ALSourceState.Playing) and not ((int)ALSourceState.Paused))continue;
            // Distance/panning is recomputed from the restored listener; it is
            // not part of the saved authored/enveloped voice gain.
            float gain=_authoredSourceGain93[i];AL.GetSource(source,ALSourcef.Pitch,out float pitch);
            AL.GetSource(source,ALSourcef.SecOffset,out float offset);
            var delayed=_delayedStarts.FirstOrDefault(s=>s.Channel==i&&s.Tag==tag);
            var release=_releases.FirstOrDefault(s=>s.Channel==i&&s.Tag==tag);
            var result=new SoundScriptPlayback(gain,pitch,_voiceLoop[i],offset,
                delayed.Tag is null?0:Math.Max(0,delayed.Due-_audioClock),
                float.IsFinite(_voiceDeadline[i])?Math.Max(0,_voiceDeadline[i]-_audioClock):null,
                release.Tag is null?null:Math.Max(0,release.Duration/1000.0-(_hornClock-release.Start)),
                release.Tag is not null&&status==(int)ALSourceState.Paused&&!_pausedSources.Contains(source));
            ValidateSoundScriptPlayback(result);return result;
        }
        return null;
    }
    public void RestoreSoundScriptPlayback(string tag,SoundScriptPlayback state)
    {
        ValidateSoundScriptPlayback(state);
        if (state.Parked) throw new InvalidDataException("Use the parked loop restoration owner.");
        for(int i=0;i<_sources.Length;i++)if(_sourceTag[i]==tag)
        {
            int source=_sources[i];
            int status=AL.GetSource(source,ALGetSourcei.SourceState);
            if(status is not ((int)ALSourceState.Playing) and not ((int)ALSourceState.Paused))continue;
            if (_sourceClip97f13[i] is not { } clip || state.SecOffset >= clip.Seconds)
                throw new InvalidDataException("Saved playback offset lies outside its original recording.");
            if (_voiceLoop[i] != state.Looping)
                throw new InvalidDataException("Saved playback loop mode differs from its admitted voice.");
            AL.SourcePause(source);
            _pausedSources.Remove(source);
            _delayedStarts.RemoveAll(p=>p.Channel==i);
            _releases.RemoveAll(p=>p.Channel==i);
            _attacks.RemoveAll(p=>p.Channel==i);
            AL.Source(source,ALSourcef.SecOffset,state.SecOffset);
            AL.Source(source,ALSourcef.Pitch,state.Pitch);
            SetSourceGain93(i,state.Gain);
            _voiceDeadline[i]=state.DeadlineRemaining is {} remaining?(float)(_audioClock+remaining):float.PositiveInfinity;
            if(state.SilentRelease) { } // Released before its first sample: retire silently.
            else if(state.DelayRemaining>0)_delayedStarts.Add((i,tag,_audioClock+state.DelayRemaining));
            else if(!_hornPaused)AL.SourcePlay(source);
            else _pausedSources.Add(source);
            if(state.ReleaseRemaining is {} release)
                _releases.Add((i,tag,state.Gain,Math.Max(1,(int)Math.Ceiling(release*1000)),_hornClock));
            if(AL.GetError()!=ALError.NoError)throw new InvalidDataException("Saved scenery playback offset was refused by the audio backend.");
            return;
        }
        throw new InvalidDataException("Saved scenery voice was not admitted by the audio backend.");
    }
}
