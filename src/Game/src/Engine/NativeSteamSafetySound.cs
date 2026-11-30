namespace TrainzLab.Engine;

/// <summary>Original TrainCar safety receivers53ac4c/5201a4. Effect enable
/// precedes the audio gate; low owns one voice and high adjusts that same voice.
/// The backend and model effect/attachment owners are supplied explicitly.</summary>
public sealed class NativeSteamSafetySound : IDisposable
{
    public const string SourceClip="sounds/steam engine/Safety Valve/safety_valve.wav";
    public const string SourceSha256="ef57dfcbb0265b6a4a48ef9995083fec111038546d0983da4d934856dc88b0e2";
    public interface IVoice
    {
        void SetClip(string source);
        void Attach(string attachment);
        void SetRange(float reference,float requestedMaximum);
        void SetChannel(uint channel);
        void SetLoop(bool loop);
        void Play();
        void Stop();
        void Release();
    }
    private readonly Func<bool> _audioDisabled;
    private readonly Func<IVoice?> _create;
    private IVoice? _voice;
    public Action<byte>? LowEffect {get;set;}
    public Action<byte>? HighEffect {get;set;}
    public bool VoicePresent=>_voice is not null;
    public float ReferenceDistance {get;private set;}
    public string? Attachment {get;private set;}

    public NativeSteamSafetySound(Func<bool> audioDisabled,Func<IVoice?> create)
    { _audioDisabled=audioDisabled??throw new ArgumentNullException(nameof(audioDisabled));_create=create??throw new ArgumentNullException(nameof(create)); }

    public void Low(byte open)
    {
        LowEffect?.Invoke(open);
        if(_audioDisabled())return;
        if(open==0)
        {
            if(_voice is {} old){old.Stop();_voice=null;old.Release();}
            return;
        }
        var replacement=_create();var previous=_voice;_voice=replacement;previous?.Release();
        if(replacement is null)return;
        replacement.SetClip(SourceClip);
        Attachment=LowEffect is null?"a.limfront":"a.safety0";
        replacement.Attach(Attachment);
        ReferenceDistance=25;replacement.SetRange(25,500);
        // The original shared backend channel receiver18b608 is a no-op.
        replacement.SetChannel(9);replacement.SetLoop(true);replacement.Play();
    }

    public void High(byte open)
    {
        HighEffect?.Invoke(open);
        if(_audioDisabled()||_voice is not {} voice)return;
        ReferenceDistance=open==0?25:50;voice.SetRange(ReferenceDistance,500);
        if(open==0)
        { Attachment=LowEffect is null?"a.limfront":"a.safety0";voice.Attach(Attachment); }
        else if(HighEffect is not null)
        { Attachment="a.safety1";voice.Attach(Attachment); }
    }

    /// <summary>Desktop audio continuation of the logical source voice owner.
    /// Rehydration starts its original clip again; original sample-cursor save
    /// semantics are not inferred from this additional application block.</summary>
    public sealed class Snapshot
    {
        public int Version {get;set;}=1;
        public bool VoicePresent {get;set;}
        public float ReferenceDistance {get;set;}
        public string? Attachment {get;set;}
        public bool Valid()=>Version==1&&(!VoicePresent||
            ((ReferenceDistance is 25 or 50)&&(Attachment is "a.limfront" or "a.safety0" or "a.safety1")));
    }
    public Snapshot Capture()=>new(){VoicePresent=VoicePresent,ReferenceDistance=ReferenceDistance,Attachment=Attachment};
    public void Restore(Snapshot state)
    {
        if(!state.Valid())throw new InvalidDataException("Invalid Steam safety voice continuation.");
        Dispose();ReferenceDistance=state.ReferenceDistance;Attachment=state.Attachment;
        if(!state.VoicePresent||_audioDisabled())return;
        _voice=_create();if(_voice is not {} voice)return;
        voice.SetClip(SourceClip);voice.Attach(Attachment!);voice.SetRange(ReferenceDistance,500);
        voice.SetChannel(9);voice.SetLoop(true);voice.Play();
    }
    public void Dispose()
    { if(_voice is {} voice){voice.Stop();_voice=null;voice.Release();} }
}
