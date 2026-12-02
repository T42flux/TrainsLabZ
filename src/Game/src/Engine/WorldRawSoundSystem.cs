using System.Text.Json;
using OpenTK.Audio.OpenAL;
using OpenTK.Mathematics;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

/// <summary>World.PlaySound's original eight-argument callback (44f1f0).
/// The three floats are gain/range parameters, never a world position.
/// Raw words remain observable; a successful original call returns float10.
/// Resource admission and OpenAL allocation remain explicit desktop services.</summary>
public sealed class WorldRawSoundSystem : IDisposable
{
    public const uint SuccessWord=0x41200000;
    public sealed record Request(string AssetKuid,string Filename,uint GainWord,uint ReferenceWord,
        uint SecondDistanceWord,string? SourceKey,string? Attachment,uint BoolWord);
    public sealed record Binding(Func<Vector3> Position,string? ResolvedAttachment);
    public sealed record Observation(Request Request,string SampleSha256,string Tag,float Gain,
        float ReferenceDistance,float MaximumDistance,string? ResolvedAttachment);
    private sealed record Sample(string Id,string RelativePath,string Sha256,string PlaybackSha256,
        byte[]? Prepared=null,string? RequiredAttachment=null,bool ClassicHtml=false);
    private readonly AudioEngine _audio;
    private readonly Func<string,string?,Binding> _resolve;
    private readonly Dictionary<(string Asset,string File),Sample> _samples=[];
    private readonly Dictionary<string,Binding> _moving=new(StringComparer.Ordinal);
    private readonly List<Observation> _observations=[];
    private long _serial;
    private bool _disposed;
    public IReadOnlyList<Observation> Observations=>_observations;
    public int Samples=>_samples.Count;
    public WorldRawSoundSystem(string assetsDir,AudioEngine audio,Func<string,string?,Binding> resolve,
        string? playWaveCatalogue=null)
    {
        _audio=audio;_resolve=resolve;
        ReadCatalogue(Path.Combine(assetsDir,"sounds","vehicles","catalog.json"),"vehicles","original-vehicle-sound-scripts/1");
        ReadCatalogue(Path.Combine(assetsDir,"sounds","scenery","catalog.json"),"scenery","original-placed-sound-scripts/1");
        string fourthRouteSamples=Path.Combine(assetsDir,"sounds","scenery","catalog-black-forest.json");
        if(File.Exists(fourthRouteSamples))ReadCatalogue(fourthRouteSamples,"scenery","original-placed-sound-scripts/1");
        ReadCatalogue(Path.Combine(assetsDir,"sounds","commands","catalog.json"),"commands","original-command-sounds78/1");
        ReadCatalogue(Path.Combine(assetsDir,"sounds","missions","catalog.json"),"missions","original-mission-sounds83/1");
        if(playWaveCatalogue is not null)ReadCatalogue(playWaveCatalogue,"missions",PlayWaveRule98.Schema);
    }
    internal void PlayClassicHtml98(ClassicSourceGroundTextures98.HtmlAsset.Installed asset, string file)
    {
        string identity = asset.Source.Key.ToString();
        string name = Filename(file);
        if (!_samples.ContainsKey((identity, name)))
        {
            byte[] bytes = asset.Read(file, ClassicSourceImports98.MaximumMemberBytes);
            string sha256 = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes)).ToLowerInvariant();
            _samples.Add((identity, name), new("world-raw:" + identity + ":" + name, name, sha256, sha256, bytes, ClassicHtml: true));
        }
        Play(new(identity, name, 0x447a0000, 0x3f800000, 0x447a0000, null, null, 0));
    }

    internal void IncludeGarrattCab98(GarrattCabNamedSound98 sound)
    {
        foreach (var (filename, sample) in sound.Samples)
        {
            var key = (PreparedGarrattCab98.InteriorKuid, Filename(filename));
            var id = "world-raw:" + key.Item1 + ":" + key.Item2;
            _samples.Add(key, new(id, key.Item2, sample.Sha256, sample.Sha256, sample.Bytes, "a.limback"));
        }
    }

    internal void IncludeHighlandFreight98(HighlandFreightCallbacks98 source)
    {
        foreach (var (kuid, callback) in source.Callbacks)
            foreach (var sample in callback.Samples)
            {
                var key = (kuid, Filename(sample.Filename));
                _samples.Add(key, new("world-raw:" + kuid + ":" + key.Item2, key.Item2,
                    sample.Sha256, sample.Sha256, sample.Bytes));
            }
    }

    internal void RequireGarrattCab98(CabControlRuntime owner)
    {
        if (owner.Source.Kuid != PreparedGarrattCab98.InteriorKuid ||
            owner.Source.ConfigSha256 != PreparedGarrattCab98.ConfigSha256 ||
            owner.SourceSha256 != PreparedGarrattCab98.CabSha256 ||
            GarrattCabNamedSound98.Names.Any(name => !_samples.TryGetValue(
                (owner.Source.Kuid, GarrattCabNamedSound98.Filename(name)), out var sample) || sample.Prepared is null))
            throw new InvalidDataException("The Garratt's original named cab sound resources are incomplete.");
    }

    internal float PlayGarrattCab98(TrainVehicle car, string name, float gain)
    {
        if (car.Spec.PreparedSteam98 is null || !GarrattCabNamedSound98.Names.Contains(name, StringComparer.Ordinal))
            throw new InvalidDataException("The Garratt named sound does not belong to the current authored cab.");
        _ = Play(new Request(PreparedGarrattCab98.InteriorKuid, GarrattCabNamedSound98.Filename(name),
            BitConverter.SingleToUInt32Bits(gain), BitConverter.SingleToUInt32Bits(5f), BitConverter.SingleToUInt32Bits(100f),
            "vehicle:" + car.SourceKey, "a.limback", 0));
        return BitConverter.UInt32BitsToSingle(SuccessWord);
    }

    private static string Filename(string filename)
    {
        string name=filename.Replace('\\','/');
        if(name.Length==0||name.StartsWith('/')||name.Contains(':')||name.Split('/').Any(s=>s is "" or "." or ".."))
            throw new InvalidDataException("Original raw sound needs an exact asset-relative filename.");
        // Original archive lookup is case-insensitive; directory components are
        // retained. There is no cross-asset or basename fallback.
        return name.ToLowerInvariant();
    }
    private void ReadCatalogue(string path,string directory,string schema)
    {
        using var doc=JsonDocument.Parse(File.ReadAllBytes(path));
        if(doc.RootElement.GetProperty("schema").GetString()!=schema)
            throw new InvalidDataException("Unknown raw sound source catalogue: "+path);
        foreach(var asset in doc.RootElement.GetProperty("assets").EnumerateObject())
            foreach(var file in asset.Value.GetProperty("files").EnumerateObject())
            {
                var source=file.Value.GetProperty("source");
                string sha=source.GetProperty("sha256").GetString()!;
                string imported=file.Value.GetProperty("file").GetString()!;
                string playbackSha=directory=="commands"?file.Value.GetProperty("playbackSha256").GetString()!:sha;
                var sample=new Sample("world-raw:"+asset.Name+":"+Filename(file.Name),directory+"/"+imported,sha,playbackSha);
                var key=(asset.Name,Filename(file.Name));
                if(_samples.TryGetValue(key,out var old)&&old.Sha256!=sample.Sha256)
                    throw new InvalidDataException("Ambiguous original raw sound recording: "+key);
                _samples[key]=sample;
            }
    }
    public static float Gain(uint word)
    {
        float value=BitConverter.UInt32BitsToSingle(word);
        return !(value>0)?0:value>1?1:value;
    }
    public static float Reference(uint word)
    {
        float value=BitConverter.UInt32BitsToSingle(word);
        return value>=1?value:1;
    }
    public static Request Parse(JsonElement args)=>new(
        args.GetProperty("assetKuid").GetString()??throw new InvalidDataException("Raw sound has no Asset identity."),
        args.GetProperty("filename").GetString()??throw new InvalidDataException("Raw sound has no filename."),
        args.GetProperty("gainWord").GetUInt32(),args.GetProperty("referenceWord").GetUInt32(),
        args.GetProperty("secondDistanceWord").GetUInt32(),
        args.GetProperty("sourceKey").ValueKind==JsonValueKind.Null?null:args.GetProperty("sourceKey").GetString(),
        args.GetProperty("attachment").ValueKind==JsonValueKind.Null?null:args.GetProperty("attachment").GetString(),
        args.GetProperty("boolWord").GetUInt32());
    public object Play(Request request)
    {
        ObjectDisposedException.ThrowIf(_disposed,this);
        if(!_samples.TryGetValue((request.AssetKuid,Filename(request.Filename)),out var sample))
            throw new InvalidDataException("Original asset has no imported raw sound recording: "+request.AssetKuid+"/"+request.Filename);
        Binding? binding=request.SourceKey is null?null:_resolve(request.SourceKey,request.Attachment);
        if (sample.RequiredAttachment is { } required && binding?.ResolvedAttachment != required)
            throw new InvalidDataException("The prepared sound has no exact source attachment: " + required);
        Vector3? position=binding?.Position();
        if(position is {} p&&!Finite(p))throw new InvalidDataException("Non-finite original raw sound attachment frame.");
        if(!_audio.Enabled)throw new InvalidOperationException("Original raw sound has no active audio backend.");
        if (!(sample.Prepared is { } bytes
            ? _audio.RegisterPreparedWorldSample98(sample.Id,bytes,sample.PlaybackSha256,sample.ClassicHtml)
            : _audio.RegisterOriginalSample(sample.Id,sample.RelativePath,sample.PlaybackSha256)))
            throw new InvalidDataException("Original raw sound recording is unavailable.");
        string tag="world-raw:"+(++_serial);
        float gain=Gain(request.GainWord),reference=Reference(request.ReferenceWord);
        // Source18b5ec reads only reference, preserving the separate shared
        // maximum10000. The second distance and eighth bool are not read by
        // this callback. Do not invent a fade, loop, or maximum from them.
        if(!_audio.Play(sample.Id,position,gain,false,tag,AudioEngine.VoiceClass.Event,
            reference,AudioEngine.HornMaximumDistance,true,1))
            throw new InvalidOperationException("Original raw sound voice admission failed.");
        if(binding is not null)_moving.Add(tag,binding);
        _observations.Add(new(request,sample.Sha256,tag,gain,reference,AudioEngine.HornMaximumDistance,binding?.ResolvedAttachment));
        if(_observations.Count>256)_observations.RemoveAt(0);
        return new{status="Played",returnWord=SuccessWord,tag};
    }
    private static bool Finite(Vector3 p)=>float.IsFinite(p.X)&&float.IsFinite(p.Y)&&float.IsFinite(p.Z);
    public void Tick()
    {
        foreach(var (tag,binding) in _moving.ToArray())
        {
            var voice=_audio.ReadVoice(tag);
            // A paused source retains its node. Completion/pool replacement
            // releases the binding without truncating another one-shot.
            if(voice is null||voice.Value.State is not ((int)ALSourceState.Playing or (int)ALSourceState.Paused))
            {_moving.Remove(tag);continue;}
            try
            {
                var position=binding.Position();
                if(!Finite(position))throw new InvalidDataException("Non-finite current raw sound frame.");
                _audio.UpdateVoice(tag,position:position);
            }
            catch(InvalidOperationException){_audio.Stop(tag);_moving.Remove(tag);}
        }
    }
    public void Dispose()
    {
        if(_disposed)return;
        _audio.StopVoiceFamily("world-raw:");_moving.Clear();_disposed=true;
    }
}
