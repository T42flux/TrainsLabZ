using System.Security.Cryptography;
using OpenTK.Audio.OpenAL;

namespace TrainzLab.Engine;

public sealed partial class AudioEngine
{
    private readonly List<(int Channel,string Tag,double Due)> _delayedStarts=[];
    /// <summary>Register an exact content-addressed original recording under
    /// its asset-scoped id. Never route a missing source recording via Fuzzy.</summary>
    public bool RegisterOriginalSample(string id,string relativePath,string sha256)
    {
        string root=Path.GetFullPath(_root)+Path.DirectorySeparatorChar;
        string path=Path.GetFullPath(Path.Combine(_root,relativePath));
        if(!path.StartsWith(root,StringComparison.OrdinalIgnoreCase)||sha256.Length!=64)
            throw new InvalidDataException("Invalid original sound identity/path.");
        if(!File.Exists(path)){Stub(id,"authored recording absent from original archive");return false;}
        string digest=Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(path))).ToLowerInvariant();
        if(digest!=sha256)throw new InvalidDataException("Original sound content hash mismatch: "+id);
        if(_files.TryGetValue(id,out string? old)&&old!=relativePath)
            throw new InvalidDataException("Original sound identity was registered with another recording: "+id);
        _files[id]=relativePath;_gains[id]=1;_logical[id]=relativePath;return true;
    }
    public void OriginalSampleMissing(string id)=>Stub(id,"authored recording absent from original archive");
    /// <summary>Original vtable+0x30 is0x18b614: it stores a START DELAY at
    /// voice+c8. Mixer18e784 counts it down without advancing the sample cursor.</summary>
    public bool DelayVoice(string tag,int milliseconds)
    {
        if(!Enabled||milliseconds<0)return false;
        for(int i=0;i<_sources.Length;i++)if(_sourceTag[i]==tag)
        {
            if(milliseconds==0)
            {
                var pending=_delayedStarts.FirstOrDefault(p=>p.Channel==i&&p.Tag==tag);
                if(pending.Tag is null)return true;
                _delayedStarts.Remove(pending);
                if(float.IsFinite(_voiceDeadline[i]))_voiceDeadline[i]-=(float)Math.Max(0,pending.Due-_audioClock);
                if(_hornPaused)_pausedSources.Add(_sources[i]);
                else AL.SourcePlay(_sources[i]);
                return true;
            }
            AL.SourcePause(_sources[i]);
            _pausedSources.Remove(_sources[i]);
            // This is the original START delay, submitted immediately after
            // voice creation. OpenAL may already have advanced a few samples
            // between Play and Pause; the native delayed mixer has not. Keep
            // the real sample cursor at its first sample until the due time.
            AL.Source(_sources[i],ALSourcef.SecOffset,0f);
            var previous=_delayedStarts.FirstOrDefault(p=>p.Channel==i&&p.Tag==tag);
            double remaining=previous.Tag is null?0:Math.Max(0,previous.Due-_audioClock);
            _delayedStarts.RemoveAll(p=>p.Channel==i);
            double delay=milliseconds/1000.0;
            _delayedStarts.Add((i,tag,_audioClock+delay));
            if(float.IsFinite(_voiceDeadline[i]))_voiceDeadline[i]+=(float)(delay-remaining);
            return true;
        }
        return false;
    }
    internal void DelayOriginalPositionalSound98(string tag, float clock)
    {
        // Native 1e46e8 uses a local clock-seeded generator for the source start delay.
        var random = new NativeOriginalRandom(unchecked((uint)(int)(clock * 1000) + 10));
        float unit = (float)((double)random.NextWord() / uint.MaxValue);
        DelayVoice(tag, (int)(unit * 4000f));
    }

    private void TickDelayedStarts()
    {
        for(int i=_delayedStarts.Count-1;i>=0;i--)
        {
            var item=_delayedStarts[i];
            if(_sourceTag[item.Channel]!=item.Tag){_delayedStarts.RemoveAt(i);continue;}
            if(_audioClock<item.Due)continue;
            AL.SourcePlay(_sources[item.Channel]);_delayedStarts.RemoveAt(i);
        }
    }
}
