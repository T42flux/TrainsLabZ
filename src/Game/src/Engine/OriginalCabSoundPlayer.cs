using TrainzLab.Assets;

namespace TrainzLab.Engine;

/// <summary>6d7580 source-local selection and1f760c retained loop ownership.
/// OpenAL is the desktop backend; it does not claim original mixer raster or
/// matched audible output. Parent eligibility is supplied by its live owner.</summary>
public sealed class OriginalCabSoundPlayer : IDisposable
{
    public sealed record Receipt(string Control,string Event,string? Sample,bool Played,bool Loop,bool Stop,long Sequence);
    private readonly AudioEngine audio;
    private readonly CabSoundSources.Interior source;
    private readonly CabControlRuntime owner;
    private readonly Func<bool> eligible;
    private readonly Dictionary<string,string> loops=new(StringComparer.Ordinal);
    private readonly List<Receipt> receipts=[];
    private static long nextInstance;
    private readonly long instance=Interlocked.Increment(ref nextInstance);
    private int generation;
    public IReadOnlyList<Receipt> Receipts=>receipts;
    public long EventSequence {get;private set;}
    public string SourceSha256 {get;}
    public int ActiveLoops=>loops.Count;
    public OriginalCabSoundPlayer(AudioEngine audio,CabSoundSources sources,CabControlRuntime owner,Func<bool> eligible)
        : this(audio, sources.Interiors.TryGetValue(owner.Source.Kuid, out var interior) ? interior :
            throw new InvalidDataException("Original cab has no local sound table."), sources.Sha256, owner, eligible, null) { }

    internal OriginalCabSoundPlayer(AudioEngine audio, PreparedClassicCabAudio98 prepared,
        CabControlRuntime owner, Func<bool> eligible)
        : this(audio, prepared.Source, prepared.Digest, owner, eligible, prepared.Waves) { }

    private OriginalCabSoundPlayer(AudioEngine audio, CabSoundSources.Interior source, string digest,
        CabControlRuntime owner, Func<bool> eligible, IReadOnlyDictionary<string, byte[]>? localWaves)
    {
        this.audio=audio; this.owner=owner; this.eligible=eligible; SourceSha256=digest;
        this.source=source;
        if(source.Kuid != owner.Source.Kuid || source.ConfigSha256!=owner.Source.ConfigSha256)
            throw new InvalidDataException("Cab control and sound tables differ in original interior identity.");
        if (localWaves is not null) audio.BindPreparedClassicCabAudio98(localWaves);
        foreach(var sample in source.Samples.Values)
            if(sample.Missing)audio.OriginalSampleMissing(sample.Id);
            else if (localWaves is null) audio.RegisterOriginalSample(sample.Id,sample.Path!,sample.Sha256!);
        owner.SoundRequested+=Apply;
    }
    private void Remember(CabControlRuntime.SoundEvent request,string? sample,bool played)
    {
        receipts.Add(new(request.Control,request.Event,sample,played,request.Loop,request.Stop,++EventSequence));
        if(receipts.Count>128)receipts.RemoveAt(0);
    }
    private void Apply(CabControlRuntime.SoundEvent request)
    {
        if(request.Stop)
        {
            if(loops.Remove(request.Control,out string? tag))audio.Stop(tag);
            Remember(request,null,false);return;
        }
        if(!eligible()){Remember(request,null,false);return;}
        var row=source.Match(request.Control,request.Event);
        if(row is null){Remember(request,null,false);return;}
        if(request.Loop&&loops.ContainsKey(request.Control))return;
        var sample=source.Samples[row.Sample];
        if(sample.Missing){audio.OriginalSampleMissing(sample.Id);Remember(request,sample.Id,false);return;}
        // A newly attached cab must not reuse a still-playing previous cab's
        // one-shot tag. Original voices are independent allocations, including
        // overlapping tails; this serial is only the desktop backend handle.
        string key="cab-control:"+owner.Vehicle.SourceKey+":"+request.Control+":"+instance+":"+(++generation);
        bool played=audio.Play(sample.Id,loop:request.Loop,instanceKey:key,voiceClass:AudioEngine.VoiceClass.Event,absoluteGain:true);
        if(played&&request.Loop)
        {
            loops.Add(request.Control,key);
            if(request.FadeInMilliseconds>0)audio.FadeInVoice(key,request.FadeInMilliseconds);
        }
        Remember(request,sample.Id,played);
    }
    public void ReconcileEligibility()
    {
        if(eligible())return;
        foreach(string key in loops.Values)audio.Stop(key);
        loops.Clear();
    }
    public void Dispose()
    {
        owner.SoundRequested-=Apply;
        foreach(string key in loops.Values)audio.Stop(key);
        loops.Clear();
    }
}
