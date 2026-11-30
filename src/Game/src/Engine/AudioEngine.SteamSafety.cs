using OpenTK.Audio.OpenAL;
using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class AudioEngine
{
    private SteamSafetyCatalog? _steamSafetyCatalog;
    private readonly List<SteamSafetyVoice> _steamSafetyVoices=[];
    private long _steamSafetySerial;
    private const string SteamSafetyClipId="native-original-steam-safety";

    /// <summary>Create a source voice envelope. The scene supplies its actual
    /// body frame; no locomotive-centre or guessed-height attachment is used.</summary>
    public NativeSteamSafetySound.IVoice? CreateSteamSafetyVoice(TrainVehicle car,Func<Matrix4> bodyFrame)
        =>CreateSteamSafetyVoice(car,bodyFrame,null);
    internal NativeSteamSafetySound.IVoice? CreateSteamSafetyVoice(TrainVehicle car,Func<Matrix4> bodyFrame,TrainSim? sourceWorld86)
    {
        ArgumentNullException.ThrowIfNull(car);ArgumentNullException.ThrowIfNull(bodyFrame);
        if(!Enabled)return null;
        _steamSafetyCatalog??=new SteamSafetyCatalog(Path.GetDirectoryName(_root)!);
        if(_files.TryGetValue(SteamSafetyClipId,out var existing)&&existing!=_steamSafetyCatalog.ClipPath)
            throw new InvalidDataException("Safety clip id is already bound to another source.");
        _files[SteamSafetyClipId]=_steamSafetyCatalog.ClipPath;_gains[SteamSafetyClipId]=1;
        var voice=new SteamSafetyVoice(this,_steamSafetyCatalog,car,bodyFrame,
            "native:"+car.SourceKey+":safety:"+(++_steamSafetySerial),sourceWorld86);
        _steamSafetyVoices.Add(voice);return voice;
    }

    public void UpdateSteamSafetyVoices()
    { foreach(var voice in _steamSafetyVoices)voice.UpdatePosition(); }
    public void ReleaseSteamSafetyVoices()
    { foreach(var voice in _steamSafetyVoices.ToArray())voice.Release(); }

    public readonly record struct SteamSafetyVoiceObservation(string Tag,string? Attachment,
        float RequestedReference,float RequestedMaximum,float BackendReference,float BackendMaximum,
        bool Live,bool Looping,Vector3 Position);
    public IReadOnlyList<SteamSafetyVoiceObservation> SteamSafetyVoices()=>
        _steamSafetyVoices.Select(v=>v.Observe()).ToArray();

    private sealed class SteamSafetyVoice : NativeSteamSafetySound.IVoice
    {
        private readonly AudioEngine _engine;
        private readonly SteamSafetyCatalog _catalog;
        private readonly TrainVehicle _car;
        private readonly Func<Matrix4> _body;
        private readonly string _tag;
        private string? _attachment;
        private Vector3 _offset;
        private float _reference=1,_maximum;
        private bool _clip,_loop,_released;
        private readonly TrainSim? _sourceWorld86;
        internal bool IsOwnedBy86(TrainSim world)=>ReferenceEquals(_sourceWorld86,world);
        public SteamSafetyVoice(AudioEngine engine,SteamSafetyCatalog catalog,TrainVehicle car,Func<Matrix4> body,string tag,TrainSim? sourceWorld86=null)
        { _engine=engine;_catalog=catalog;_car=car;_body=body;_tag=tag;_sourceWorld86=sourceWorld86; }
        public void SetClip(string source)
        { if(source!=NativeSteamSafetySound.SourceClip)throw new InvalidDataException("Unknown safety source clip.");_clip=true; }
        public void Attach(string attachment)
        {
            if (_car.Spec.PreparedBodyAttachments98 is { } body)
            {
                if (!body.TryGetValue(attachment, out _offset))
                    throw new InvalidDataException("Verified local steam model has no safety attachment: " + attachment);
            }
            else
                _offset = _catalog.AttachmentOffset(_car.Spec.Traincar, attachment);
            _attachment = attachment;
            UpdatePosition();
        }
        public void SetRange(float reference,float requestedMaximum)
        {
            _reference=reference<=1?1:reference;_maximum=requestedMaximum;
            // Original18b5ec stores only the first parameter. Its second
            // argument does not replace the shared OpenAL maximum10000m.
            if(!_engine.Enabled)return;
            for(int i=0;i<_engine._sources.Length;i++)
                if(_engine._sourceTag[i]==_tag)
                { AL.Source(_engine._sources[i],ALSourcef.ReferenceDistance,_reference);_engine._sourceReference[i]=_reference; }
        }
        public void SetChannel(uint channel) { /* Original18b608 is bx lr. */ }
        public void SetLoop(bool loop)=>_loop=loop;
        private Vector3 Position()
        {
            Vector3 p=Vector3.TransformPosition(_offset,_body());
            if(!float.IsFinite(p.X)||!float.IsFinite(p.Y)||!float.IsFinite(p.Z))throw new InvalidDataException("Nonfinite safety attachment frame.");
            return p;
        }
        public void Play()
        {
            if(_released||!_clip||_attachment is null||!_loop)throw new InvalidOperationException("Incomplete source safety voice.");
            _engine.PlayDrivingLoop(SteamSafetyClipId,_tag,Position(),1,1,_reference,
                HornMaximumDistance,1,VoiceClass.Engine,absoluteGain:true);
        }
        public void UpdatePosition()
        { if(!_released&&_attachment is not null)_engine.UpdateVoice(_tag,position:Position()); }
        public void Stop()=>_engine.Stop(_tag);
        public void Release()
        { if(_released)return;_engine.Stop(_tag);_released=true;_engine._steamSafetyVoices.Remove(this); }
        public SteamSafetyVoiceObservation Observe()
        {
            float reference=0,maximum=0;bool live=false,loop=false;Vector3 position=Position();
            if(_engine.Enabled)
                for(int i=0;i<_engine._sources.Length;i++)
                    if(_engine._sourceTag[i]==_tag)
                    {
                        int source=_engine._sources[i],state=AL.GetSource(source,ALGetSourcei.SourceState);
                        live=state is (int)ALSourceState.Playing or (int)ALSourceState.Paused;
                        AL.GetSource(source,ALSourcef.ReferenceDistance,out reference);AL.GetSource(source,ALSourcef.MaxDistance,out maximum);
                        loop=AL.GetSource(source,ALSourceb.Looping);position=_engine._sourcePosition[i];break;
                    }
            return new(_tag,_attachment,_reference,_maximum,reference,maximum,live,loop,position);
        }
    }
}
