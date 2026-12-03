using System.Text;
using System.Text.Json;
using System.Security.Cryptography;
using OpenTK.Audio.OpenAL;
using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>
/// OpenAL playground audio (report 50). Reads the extracted sound manifest
/// (`assets/sounds/manifest.json`, written by
/// `ja-lab/scripts/extract50_sounds.py`), decodes RIFF PCM on first use and
/// plays named, positional or 2D one-shots and loops from a fixed source
/// pool. Every failure path (missing manifest, missing file, no OpenAL
/// device, native DLL absent) degrades to <see cref="Enabled"/> == false with
/// one console line; nothing here can stall or crash the engine loop, so
/// headless/CI runs behave exactly as before.
/// </summary>
public sealed partial class AudioEngine : IDisposable
{
    /// <summary>Report 76 S02 voice protection. A voice may steal strictly
    /// lower classes (Driving &lt; Event &lt; Engine &lt; Critical), so horns,
    /// crossings and bells (Critical) always pre-empt everything; engine
    /// loops and their crossfades (Engine) pre-empt one-shots and rolling
    /// loops but never horns; events pre-empt only driving loops; driving
    /// loops never evict anything. A pool of criticals therefore starves
    /// driving audio instead of the other way round.</summary>
    public enum VoiceClass
    {
        Driving = 0,
        Event = 1,
        Engine = 2,
        Critical = 3,
    }

    /// <summary>AUDIO-FIX-1A: the user-facing master volume. The default was 1.0; the
    /// driving mix measured +3.3...+4.6 dBFS in the oracle reconstruction, so the
    /// no-settings default now leaves 6 dB of headroom. A shell session overwrites
    /// this from <c>ShellSettings.SoundVolume</c> (whose own default is 1.0); the
    /// output limiter below is what bounds that path, so this default is not the
    /// only protection.</summary>
    public const float DefaultMasterVolume=0.5f;
    public float MasterVolume {get;private set;}=DefaultMasterVolume;
    public bool SpatialSoundEnabled { get; private set; } = true;
    /// <summary>Switch existing and future voices between their authored world
    /// positions and a listener-relative mix with original software distance gain. Authored positions
    /// remain retained so enabling 3D never leaves a voice at the origin.</summary>
    public void SetSpatialSound(bool enabled)
    {
        bool changed93=SpatialSoundEnabled!=enabled;
        SpatialSoundEnabled=enabled;
        if(!Enabled)return;
        if(changed93)ResetSpatialMotion93();
        for(int i=0;i<_sources.Length;i++)ApplySourcePosition(i);
    }
    private void ApplySourcePosition(int channel)
    {
        bool relative=!SpatialSoundEnabled || _sourceRelative[channel];
        Vector3 p=relative?Vector3.Zero:_sourcePosition[channel];
        AL.Source(_sources[channel],ALSourceb.SourceRelative,relative);
        AL.Source(_sources[channel],ALSource3f.Position,p.X,p.Y,p.Z);
        ApplySpatialVelocity93(channel,relative?Vector3.Zero:_sourceMotion93[channel].Velocity);
        ApplySourceGain93(channel);
    }
    private void SetSourceGain93(int channel,float gain)
    {_authoredSourceGain93[channel]=gain;ApplySourceGain93(channel);}
    private void ApplySourceGain93(int channel)
    {
        float gain=_authoredSourceGain93[channel]*PositionalGain93.RelativeMix(
            SpatialSoundEnabled,_sourceRelative[channel],_sourcePosition[channel],_listenerPosition,_sourceReference[channel])*
            RangeFade97f13(channel); // build97-fix13: silent at the authored maximum distance
        if(_appliedSourceGain93[channel]==gain)return;
        AL.Source(_sources[channel],ALSourcef.Gain,gain);
        _appliedSourceGain93[channel]=gain;
    }
    private void ApplySpatialVelocity93(int channel,Vector3 velocity)
    {
        if(_appliedSourceVelocity93[channel]==velocity)return;
        AL.Source(_sources[channel],ALSource3f.Velocity,velocity.X,velocity.Y,velocity.Z);
        _appliedSourceVelocity93[channel]=velocity;
    }
    private void ApplyListenerVelocity93(Vector3 velocity)
    {
        if(_appliedListenerVelocity93==velocity)return;
        AL.Listener(ALListener3f.Velocity,velocity.X,velocity.Y,velocity.Z);
        _appliedListenerVelocity93=velocity;
    }
    private void UpdateSpatialMotion93(float seconds)
    {
        // build97-fix9: velocities over the time the world (sources) / the listener actually moved; 0 = hold, not reset.
        float listenerSeconds97f9=ListenerSeconds97f9(seconds),sourceSeconds97f9=SourceMotionSeconds97f9(seconds);
        // Claude, 2 Dec 2026: the listener's Doppler velocity follows the point its camera names (original 0x18cb2c).
        var listener=_listenerMotion93.Advance(ListenerMotionPoint98(),ListenerMotionSeconds98(listenerSeconds97f9,seconds));
        ApplyListenerVelocity93(SpatialSoundEnabled?listener:Vector3.Zero);
        for(int i=0;i<_sources.Length;i++)
        {
            if(_sourceTag[i] is null)continue;
            var velocity=_sourceMotion93[i].Advance(_sourcePosition[i],sourceSeconds97f9);
            ApplySpatialVelocity93(i,SpatialSoundEnabled&&!_sourceRelative[i]?velocity:Vector3.Zero);
        }
    }
    private void ResetSpatialMotion93()
    {
        _listenerMotion93=default;
        if(Enabled)ApplyListenerVelocity93(Vector3.Zero);
        for(int i=0;i<_sources.Length;i++)
        {
            _sourceMotion93[i].Reset(_sourcePosition[i]);
            if(Enabled)ApplySpatialVelocity93(i,Vector3.Zero);
        }
    }
    public void SetMasterVolume(float volume)
    {
        MasterVolume=float.IsFinite(volume)?Math.Clamp(volume,0,1):1;
        ApplyOutputGain();
    }
    /// <summary>The user's master setting. <see cref="ReadOutputGain"/> returns the
    /// actual OpenAL listener gain, which also includes <see cref="OutputLimitGain"/>.</summary>
    public float ReadMasterVolume() => Enabled ? MasterVolume : float.NaN;
    /// <summary>The actual listener gain applied to OpenAL (master x limiter).</summary>
    public float ReadOutputGain()
    {
        if(!Enabled)return float.NaN;
        AL.GetListener(ALListenerf.Gain,out float gain);
        return gain;
    }

    /// <summary>AUDIO-FIX-1A: simple output-stage limiter. OpenAL mixes the sources
    /// outside the port, so the limiter is applied to the listener gain. Each tick it
    /// computes a conservative peak bound for the live voices
    /// (<c>sum(sourceGain x decodedClipPeak x distanceGain)</c>), and when the bound
    /// exceeds <see cref="OutputCeiling"/> it scales the whole output down. Attack is
    /// immediate; recovery is <see cref="OutputReleasePerSecond"/> linear gain. This
    /// is a mix governor, not a sample-accurate look-ahead limiter: it guarantees the
    /// reported bound, not the true sample peak of correlated material.</summary>
    public const float OutputCeiling=0.8912509f; // -1.0 dBFS
    private const float OutputReleasePerSecond=0.5f;
    /// <summary>Gain currently applied by the limiter (1 = no reduction).</summary>
    public float OutputLimitGain {get;private set;}=1f;
    /// <summary>Last computed conservative peak bound of the live mix.</summary>
    public float OutputPeakBound {get;private set;}
    /// <summary>Ticks on which the limiter reduced the output (acceptance evidence).</summary>
    public int LimiterFrames {get;private set;}
    /// <summary>Master x limiter, the gain actually sent to OpenAL.</summary>
    public float AppliedOutputGain => MasterVolume*OutputLimitGain;
    public const int MaxChannels = 32;

    /// <summary>Decoded horn release (0x5297e8): <c>voice-&gt;vtable+0x3c(700)</c> sets the
    /// 700 ms fade request (<c>voice+0xC4=700</c>, <c>+0xC0=0</c>) and never stops or swaps the
    /// voice. The mixer (0x18e784) telescopes it into a linear amplitude envelope
    /// <c>gain(t) = gain_release * (1 - t/700)</c>. Every hornsound that has a loop is released
    /// this way; start-only/one-shot horns keep their own semantics.</summary>
    public const int NativeHornReleaseMs = 700;
    public const float NativeHornReleaseSeconds = NativeHornReleaseMs / 1000f;

    /// <summary>Decoded horn distance model. The executed native horn fixture calls
    /// <c>SetRef(150.0, 2000.0)</c>; the V65 vtable execution shows slot <c>+0x24</c> is the
    /// reference distance, the second argument is ignored, and the backend publishes the
    /// shared 10,000 m max (0x18bb58). The port previously hardcoded 30 m / 900 m / rolloff
    /// 1.2, attenuating 120 m early and pinning the voice at 900 m.</summary>
    public const float HornReferenceDistance = 150f;
    public const float HornMaximumDistance = 10000f;
    /// <summary>No native rolloff slot is decoded; the backend's inverse-distance-clamped
    /// default is used instead of the old hardcoded 1.2.</summary>
    public const float HornRolloff = 1f;

    private static readonly Dictionary<string, string> Fuzzy = new(
        StringComparer.OrdinalIgnoreCase)
    {
        ["horn"] = "horn_loco",
        ["air_horn"] = "horn_loco",
        ["whistle"] = "horn_loco",
        ["bell"] = "crossing_bell",
        ["guard_bell"] = "bell_guard",
        ["points"] = "lever_points",
        ["switch"] = "lever_points",
        ["lever"] = "lever_points",
        ["crowd"] = "crowd_3",
    };

    private readonly Dictionary<string, string> _files = new(
        StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, float> _gains = new(
        StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> _logical = new(
        StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> _byBasename = new(
        StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> _crossingByKuid = new(
        StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> _leverByKuid = new(
        StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> _consistHorn = new(
        StringComparer.OrdinalIgnoreCase);
    /// <summary>Report 76 S02: vehicle display name -> enginesound tag
    /// (assets/sounds/train_audio.json); powers the per-locomotive driving
    /// loop selection.</summary>
    private readonly Dictionary<string, string> _vehicleEngine = new(
        StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> _traincarEngine = new();
    private readonly Dictionary<string, string> _traincarHorn = new();
    private readonly Dictionary<string, AudioClip> _clips = new(
        StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _stubLogged = new(StringComparer.Ordinal);
    // report 72 A01: locomotive horn mapping (assets/sounds/horn_mapping.json)
    private readonly Dictionary<string, string> _vehicleHorn = new(
        StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, HornSpec> _horns = new(
        StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> _hornClipToMain = new(
        StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, ActiveHorn> _activeHorns = new(
        StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string,string> _hornReleaseAliases = new(StringComparer.Ordinal);
    private int _hornReleaseCounter;
    private readonly List<HornEvent> _hornEvents = new();
    private double _hornClock;
    private readonly List<(int Channel,string Tag,float Gain,int Duration,double Start)> _releases=new();
    private readonly List<(int Channel,string Tag,float Gain,int Duration,double Start)> _attacks=new();
    private bool _hornPaused;
    private readonly string _root;
    private readonly List<int> _buffers = new();
    private int[] _sources = Array.Empty<int>();
    private readonly string?[] _sourceTag;
    private readonly VoiceClass[] _sourceClass;
    /// <summary>P0-audio: one-shot lifetime tracking. A non-looping source must free its
    /// pool slot at the end of its buffer even when the OpenAL implementation does not move
    /// the source out of AL_PLAYING by itself (a stalled/misconfigured mixer leaves every
    /// finished one-shot "playing" forever, which used to pin the whole 32-source pool).
    /// Looping voices carry +infinity; <see cref="Tick"/> retires expired one-shots.</summary>
    private readonly float[] _voiceDeadline;
    private readonly bool[] _voiceLoop;
    /// <summary>AUDIO-FIX-1A limiter inputs, captured when a voice starts so the
    /// per-frame bound does not re-read immutable clip metadata or decode PCM.</summary>
    private readonly float[] _sourcePeak;
    private readonly float[] _sourceReference;
    private readonly float[] _sourceMaximum;
    private readonly float[] _sourceRolloff;
    private readonly Vector3[] _sourcePosition;
    private readonly bool[] _sourceRelative;
    private Vector3 _listenerPosition;
    private SpatialMotion93 _listenerMotion93;
    private Vector3 _appliedListenerVelocity93;
    private readonly SpatialMotion93[] _sourceMotion93=new SpatialMotion93[MaxChannels];
    private readonly Vector3[] _appliedSourceVelocity93=new Vector3[MaxChannels];
    private readonly float[] _authoredSourceGain93=new float[MaxChannels];
    private readonly float[] _appliedSourceGain93=new float[MaxChannels];
    private double _audioClock;
    /// <summary>Application audio clock, advanced by Tick and frozen by PauseAll.
    /// This pause policy is the desktop session adapter, not a recovered native clock rule.</summary>
    public double PlaybackClock => _audioClock;
    /// <summary>Changes when all voices are discarded, so transient event owners can
    /// discard a previous scene's completion deadlines.</summary>
    public int PlaybackGeneration { get; private set; }
    private readonly Dictionary<string,(int Channel,Action<double> Completed)> _completionWatches = new(StringComparer.Ordinal);
    /// <summary>Finished one-shot voices retired by the lifetime sweep (acceptance evidence).</summary>
    public int OneShotReclaims { get; private set; }
    private const float OneShotTailSeconds = .35f;
    private ALDevice _device;
    private ALContext _context;

    public bool Enabled { get; private set; }
    public string Status { get; private set; } = "not initialised";
    public int SoundsLoaded => _clips.Count;
    public int ManifestSounds => _files.Count;
    public int StubsLogged { get; private set; }
    public int Played { get; private set; }
    public int PlayFailed { get; private set; }
    /// <summary>True when horn_mapping.json supplied the per-locomotive horns.</summary>
    public bool HornMappingLoaded { get; private set; }
    public int HornsMapped => _horns.Count;
    public string HornMappingStatus { get; private set; } = "not loaded";
    public IReadOnlyList<HornEvent> HornEvents => _hornEvents;
    public IReadOnlyDictionary<string, HornSpec> Horns => _horns;
    /// <summary>Active held/blast horn instances (voice-cleanup evidence).</summary>
    public int ActiveHornVoices => _activeHorns.Count;
    public bool HornPaused => _hornPaused;
    public void ClearHornEvents() => _hornEvents.Clear();

    public AudioEngine(string assetsDir) : this(assetsDir, false) { }

    private AudioEngine(string assetsDir, bool deferActivation)
    {
        _root = Path.Combine(assetsDir, "sounds");
        _sourceTag = new string?[MaxChannels];
        _sourceClass = new VoiceClass[MaxChannels];
        _voiceDeadline = new float[MaxChannels];
        _voiceLoop = new bool[MaxChannels];
        _sourcePeak = new float[MaxChannels];
        _sourceReference = new float[MaxChannels];
        _sourceMaximum = new float[MaxChannels];
        _sourceRolloff = new float[MaxChannels];
        _sourcePosition = new Vector3[MaxChannels];
        _sourceRelative = new bool[MaxChannels];
        Array.Fill(_appliedSourceGain93,float.NaN);
        Array.Fill(_sourceReference, 30f);
        Array.Fill(_sourceMaximum, 900f);
        Array.Fill(_sourceRolloff, 1f);
        Array.Fill(_voiceDeadline, float.PositiveInfinity);
        LoadManifest();
        LoadHornMapping();
        LoadNativeHornPlayback();
        LoadNativeBells83();
        LoadTrainAudio();
        OpenAudioDevice97f11();
        if (!deferActivation) ActivateAudio97f11();
    }

    internal static AudioEngine PrepareAudio97f11(string assetsDir)
    {
        using var timing = new LoadTiming("audio startup preparation");
        return new AudioEngine(assetsDir, true);
    }

    private void LoadManifest()
    {
        string path = Path.Combine(_root, "manifest.json");
        if (!File.Exists(path))
        {
            Console.WriteLine($"audio: no sound manifest ({path}) - disabled");
            return;
        }
        try
        {
            using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(path));
            JsonElement root = doc.RootElement;
            if (root.TryGetProperty("sounds", out var sounds))
            {
                foreach (JsonProperty s in sounds.EnumerateObject())
                {
                    string file = s.Value.TryGetProperty("file", out var f)
                        ? f.GetString() ?? "" : "";
                    if (file.Length == 0)
                        continue;
                    _files[s.Name] = file;
                    _gains[s.Name] = s.Value.TryGetProperty("gain",
                        out var g) ? g.GetSingle() : 0.8f;
                    _logical[s.Name] = s.Name;
                    string stem = Path.GetFileNameWithoutExtension(file);
                    _byBasename.TryAdd(stem, s.Name);
                }
            }
            if (root.TryGetProperty("route", out var route))
            {
                ReadMap(route, "crossing", _crossingByKuid);
                ReadMap(route, "lever", _leverByKuid);
                if (route.TryGetProperty("consist_horn", out var horns))
                    foreach (JsonProperty h in horns.EnumerateObject())
                        _consistHorn[h.Name] = h.Value.GetString() ?? "";
            }
            Status = $"manifest: {_files.Count} sounds";
        }
        catch (Exception e)
        {
            Console.WriteLine($"audio: manifest parse failed: {e.Message}");
        }
    }

    private static void ReadMap(JsonElement route, string key,
        Dictionary<string, string> target)
    {
        if (!route.TryGetProperty(key, out var map) ||
            map.ValueKind != JsonValueKind.Object)
            return;
        foreach (JsonProperty p in map.EnumerateObject())
            target[p.Name] = p.Value.GetString() ?? "";
    }

    /// <summary>Report 72 A01: load the provenance-backed locomotive horn
    /// mapping. Missing file = manifest-only behavior (report 50).</summary>
    private void LoadHornMapping()
    {
        string path = Path.Combine(_root, "horn_mapping.json");
        if (!File.Exists(path))
        {
            HornMappingStatus = "no horn_mapping.json - manifest roles only";
            return;
        }
        try
        {
            using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(path));
            JsonElement root = doc.RootElement;
            if (root.TryGetProperty("sounds", out var sounds) &&
                sounds.ValueKind == JsonValueKind.Object)
                foreach (JsonProperty s in sounds.EnumerateObject())
                {
                    if (s.Value.ValueKind != JsonValueKind.Object ||
                        !s.Value.TryGetProperty("file", out var f))
                        continue;
                    string file = f.GetString() ?? "";
                    if (file.Length == 0)
                        continue;
                    _files[s.Name] = file;
                    _gains[s.Name] = s.Value.TryGetProperty("gain", out var g)
                        ? g.GetSingle() : 1.0f;
                    string stem = Path.GetFileNameWithoutExtension(file);
                    _byBasename[stem] = s.Name;
                }
            if (root.TryGetProperty("hornsounds", out var hs) &&
                hs.ValueKind == JsonValueKind.Object)
                foreach (JsonProperty h in hs.EnumerateObject())
                    ReadHornsound(h.Name, h.Value);
            if (root.TryGetProperty("consist_horn", out var ch) &&
                ch.ValueKind == JsonValueKind.Object)
                foreach (JsonProperty c in ch.EnumerateObject())
                {
                    if (c.Value.ValueKind == JsonValueKind.Object &&
                        c.Value.TryGetProperty("id", out var idEl))
                        _consistHorn[c.Name] = idEl.GetString() ?? "";
                }
            if (root.TryGetProperty("vehicle_horn", out var vh) &&
                vh.ValueKind == JsonValueKind.Object)
                foreach (JsonProperty v in vh.EnumerateObject())
                    _vehicleHorn[v.Name] = v.Value.GetString() ?? "";
            if (root.TryGetProperty("traincar_horn", out var kh))
                foreach (JsonProperty v in kh.EnumerateObject())
                    _traincarHorn[v.Name] = v.Value.GetString() ?? "";
            HornMappingLoaded = _horns.Count > 0;
            HornMappingStatus = $"horn mapping: {_horns.Count} horns, " +
                $"{_consistHorn.Count} consists, {_vehicleHorn.Count} vehicles";
            Console.WriteLine($"audio: {HornMappingStatus}");
        }
        catch (Exception e)
        {
            HornMappingStatus = "horn_mapping parse failed: " + e.Message;
            Console.WriteLine($"audio: {HornMappingStatus}");
        }
    }

    private void ReadHornsound(string kuid, JsonElement spec)
    {
        if (spec.ValueKind != JsonValueKind.Object)
            return;
        string semantics = spec.TryGetProperty("semantics", out var sem)
            ? sem.GetString() ?? "one-shot" : "one-shot";
        bool fallback = spec.TryGetProperty("fallback", out var fb) &&
            fb.ValueKind == JsonValueKind.True;
        string? fallbackReason = spec.TryGetProperty("fallbackReason",
            out var fr) ? fr.GetString() : null;
        string? entry = spec.TryGetProperty("sourceEntry", out var se)
            ? se.GetString() : null;
        var clips = new Dictionary<string, string>(
            StringComparer.OrdinalIgnoreCase);
        if (spec.TryGetProperty("clips", out var cl) &&
            cl.ValueKind == JsonValueKind.Object)
            foreach (JsonProperty c in cl.EnumerateObject())
            {
                string id = c.Value.ValueKind == JsonValueKind.String
                    ? c.Value.GetString() ?? "" : "";
                if (id.Length > 0)
                    clips[c.Name] = id;
            }
        if (!clips.TryGetValue("main", out string? main) ||
            main.Length == 0)
            return;
        float gain = spec.TryGetProperty("gain", out var g)
            ? g.GetSingle() : 1.0f;
        float releaseCrossfade = spec.TryGetProperty("releaseCrossfadeSeconds", out var cf)
            ? Math.Clamp(cf.GetSingle(), 0f, .5f)
            : clips.ContainsKey("loop") && !clips.ContainsKey("end") ? .15f : 0f;
        var horn = new HornSpec(main, clips.GetValueOrDefault("start"),
            clips.GetValueOrDefault("loop"), clips.GetValueOrDefault("end"),
            gain, semantics, fallback, fallbackReason, kuid, entry, releaseCrossfade);
        // Decoded horn contract (0x5297e8 + 0x18e784): a hornsound with a loop is one held
        // voice whose release is a 700 ms linear amplitude fade. The native release path has
        // no end-clip step, so a mapped end clip is never used to terminate a looped horn
        // (this is the QR 2100 -1:42003101 start-loop-end cut: it used to hard-stop the
        // start/loop pair and swap to the 1.26 s tail). A start-only or one-shot horn keeps
        // its semantics unchanged.
        if (clips.ContainsKey("loop"))
            horn = horn with { End=null, ReleaseCrossfadeSeconds=NativeHornReleaseSeconds };
        _horns[main] = horn;
        foreach (string clip in clips.Values)
            _hornClipToMain[clip] = main;
    }

    private void LoadNativeHornPlayback()
    {
        string path=Path.Combine(_root,"horn_playback-v2.json");
        if(!File.Exists(path))return;
        using var doc=JsonDocument.Parse(File.ReadAllText(path));
        if(doc.RootElement.GetProperty("schema").GetString()!="trainzlab-native-horn-playback/2")
            throw new InvalidDataException("Unsupported native horn playback policy");
        foreach(var row in doc.RootElement.GetProperty("horns").EnumerateObject())
        {
            HornSpec? spec=_horns.Values.FirstOrDefault(s=>s.HornsoundKuid==row.Name);
            if(spec is null)throw new InvalidDataException("Native horn policy has no mapping: "+row.Name);
            string mode=row.Value.GetProperty("mode").GetString()??"";
            if(mode is not ("two-part" or "one-shot"))
                throw new InvalidDataException("Unimplemented native horn mode: "+mode);
            // Original HornSoundSpec5be568 reads authored two-part/three-part.
            // File presence or the inventory's start-loop-end label is not that flag.
            _horns[spec.Id]=spec with {NativePlayback=mode,Gain=row.Value.GetProperty("gain").GetSingle(),
                End=null,ReleaseCrossfadeSeconds=mode=="two-part"?NativeHornReleaseSeconds:0};
        }
    }

    /// <summary>Report 76 S02: load the task-generated original driving-sound
    /// manifest (assets/sounds/train_audio.json). Missing file = no driving
    /// audio beyond the report-50/72 roles.</summary>
    private void LoadTrainAudio()
    {
        string path = Path.Combine(_root, "train_audio.json");
        if (!File.Exists(path))
            return;
        try
        {
            using JsonDocument doc = JsonDocument.Parse(File.ReadAllText(path));
            JsonElement root = doc.RootElement;
            if (root.TryGetProperty("sounds", out var sounds) &&
                sounds.ValueKind == JsonValueKind.Object)
                foreach (JsonProperty s in sounds.EnumerateObject())
                {
                    if (s.Value.ValueKind != JsonValueKind.Object ||
                        !s.Value.TryGetProperty("file", out var f))
                        continue;
                    string file = f.GetString() ?? "";
                    if (file.Length == 0)
                        continue;
                    _files[s.Name] = file;
                    _gains[s.Name] = s.Value.TryGetProperty("gain", out var g)
                        ? g.GetSingle() : 0.9f;
                    string stem = Path.GetFileNameWithoutExtension(file);
                    _byBasename[stem] = s.Name;
                }
            if (root.TryGetProperty("vehicles", out var vehicles) &&
                vehicles.ValueKind == JsonValueKind.Object)
                foreach (JsonProperty v in vehicles.EnumerateObject())
                    _vehicleEngine[v.Name] = v.Value.GetString() ?? "";
            if (root.TryGetProperty("traincar_engine", out var ke))
                foreach (JsonProperty v in ke.EnumerateObject())
                    _traincarEngine[v.Name] = v.Value.GetString() ?? "";
            Console.WriteLine($"audio: train driving sounds: " +
                $"{_vehicleEngine.Count} vehicles mapped");
        }
        catch (Exception e)
        {
            Console.WriteLine($"audio: train_audio parse failed: {e.Message}");
        }
    }

    /// <summary>Report 76 S02: enginesound tag for a consist from its vehicle
    /// names (longest mapped key wins, same rule as the horn mapping). Null =
    /// unpowered rake: no engine audio, only rolling/events.</summary>
    public string? ResolveEngineTagForTraincar(string kuid)
        =>_traincarEngine.TryGetValue(kuid,out string? original)?original:null;

    public string? ResolveEngineTag(IReadOnlyList<string>? vehicleNames)
    {
        if (vehicleNames is null || _vehicleEngine.Count == 0)
            return null;
        foreach (string name in vehicleNames)
        {
            VehiclePhysicsSpec spec = TrainPhysicsCatalog.Resolve(name);
            if (spec.Source != "fallback")
            {
                if (spec.Powered && _traincarEngine.TryGetValue(spec.Traincar, out string? original))
                    return original;
                if (!spec.Powered)
                    continue;
            }
            string norm = StripVehicleIndex(name.Trim());
            if (_vehicleEngine.TryGetValue(norm, out string? tag) &&
                tag.Length > 0)
                return tag;
            string? best = null;
            int bestDelta = int.MaxValue;
            foreach (string key in _vehicleEngine.Keys)
            {
                bool match = norm.StartsWith(key + " ",
                        StringComparison.OrdinalIgnoreCase) ||
                    key.StartsWith(norm + " ",
                        StringComparison.OrdinalIgnoreCase);
                if (!match || _vehicleEngine[key].Length == 0)
                    continue;
                int delta = Math.Abs(key.Length - norm.Length);
                if (delta < bestDelta)
                {
                    bestDelta = delta;
                    best = key;
                }
            }
            if (best is not null)
                return _vehicleEngine[best];
        }
        return null;
    }

    /// <summary>True when the logical id resolves to a shipped, decodable
    /// clip (used by the driving-audio planner to pick only real clips).</summary>
    public bool HasSound(string id) => _files.ContainsKey(id);

    public float SoundGain(string id) =>
        _gains.TryGetValue(id, out float g) ? g : 0.9f;

    /// <summary>The OpenAL inverse-distance-clamped attenuation the decoded horn model
    /// produces for a listener at <paramref name="distance"/> metres. The fixture pins
    /// reference 150 m and backend max 10,000 m; the formula is the backend model the port
    /// selects (<c>ALDistanceModel.InverseDistanceClamped</c>), not a decoded native
    /// arithmetic sequence, so callers must not label it original gain math.</summary>
    public static float DistanceGain(float distance,float reference=HornReferenceDistance,
        float maximum=HornMaximumDistance,float rolloff=HornRolloff)
    {
        if(!float.IsFinite(distance) || !float.IsFinite(reference) ||
            !float.IsFinite(maximum) || !float.IsFinite(rolloff))
            return 0f;
        if(reference<=0f)return 1f;
        if(maximum<reference)maximum=reference;
        float clamped=Math.Clamp(distance,reference,maximum);
        float denominator=reference+Math.Max(0f,rolloff)*(clamped-reference);
        return denominator<=0f?1f:reference/denominator;
    }

    /// <summary>Measured RMS of one extracted clip's PCM in dBFS, or null when the id has no
    /// playable PCM. Used for the engine-set loudness normalisation (the measurement is of
    /// the shipped bytes, not a manifest metadata value). The data chunk is streamed in
    /// 64 KiB blocks so a prewarm measurement cannot allocate large-object-heap buffers that
    /// later surface as a GC spike inside the driving-audio endurance loop.</summary>
    public float? MeasureRmsDb(string id)
    {
        if(!_files.TryGetValue(id,out string? file))return null;
        try
        {
            using Stream stream = _preparedWaves98.TryGetValue(id, out var sample)
                ? new MemoryStream(sample, writable: false)
                : File.OpenRead(Path.Combine(_root, file));
            return StreamRmsDb(stream);
        }
        catch
        {
            return null;
        }
    }

    private static float? StreamRmsDb(Stream stream)
    {
        if(stream.Length<44)return null;
        using var reader=new BinaryReader(stream,Encoding.ASCII,leaveOpen:true);
        if(reader.ReadByte()!='R'||reader.ReadByte()!='I'||reader.ReadByte()!='F'||
            reader.ReadByte()!='F')return null;
        reader.ReadInt32();
        if(reader.ReadByte()!='W'||reader.ReadByte()!='A'||reader.ReadByte()!='V'||
            reader.ReadByte()!='E')return null;
        int format=0,channels=0,bits=0,rate=0;
        long dataStart=-1,dataLength=0;
        while(stream.Position+8<=stream.Length)
        {
            string id=Encoding.ASCII.GetString(reader.ReadBytes(4));
            int size=reader.ReadInt32();
            long available=stream.Length-stream.Position;
            if(size<0||size>available)
            {
                if(id is "fmt " or "data")return null;
                break;
            }
            long next=stream.Position+size+(size&1);
            if(id=="fmt "&&size>=16)
            {
                format=reader.ReadUInt16();
                channels=reader.ReadInt16();
                rate=reader.ReadInt32();
                reader.ReadInt32();
                reader.ReadInt16();
                bits=reader.ReadInt16();
                if(format==0xFFFE&&size>=40)
                {
                    ushort extension=reader.ReadUInt16();
                    stream.Position+=6;
                    if(extension>=22&&new Guid(reader.ReadBytes(16))==PcmSubformat98)format=1;
                }
            }
            else if(id=="data")
            {
                dataStart=stream.Position;
                dataLength=size;
            }
            stream.Position=next>stream.Length?stream.Length:next;
        }
        if(format!=1||rate<=0||channels is <1 or >2||bits is not (8 or 16 or 24)||
            dataStart<0||dataLength<=0)return null;
        stream.Position=dataStart;
        var buffer=new byte[64*1024];
        int sampleBytes=bits/8;
        int frameBytes=channels*sampleBytes;
        int blockBytes=buffer.Length-buffer.Length%frameBytes;
        double sum=0;long count=0;
        if(dataLength%frameBytes!=0)return null;
        long remaining=dataLength;
        while(remaining>0)
        {
            int read=(int)Math.Min(blockBytes,remaining);
            stream.ReadExactly(buffer,0,read);
            remaining-=read;
            if(bits==8)
                for(int i=0;i<read;i++)
                {
                    double v=(buffer[i]-128)/128.0;
                    sum+=v*v;count++;
                }
            else if(bits==16)
                for(int i=0;i+1<read;i+=2)
                {
                    double v=(short)(buffer[i]|(buffer[i+1]<<8))/32768.0;
                    sum+=v*v;count++;
                }
            else
                for(int i=0;i+2<read;i+=3)
                {
                    int v=buffer[i]|(buffer[i+1]<<8)|(buffer[i+2]<<16);
                    if((v&0x800000)!=0)v|=unchecked((int)0xFF000000);
                    double s=(v>>8)/32768.0;
                    sum+=s*s;count++;
                }
        }
        if(count==0)return null;
        double rms=Math.Sqrt(sum/count);
        return (float)(20*Math.Log10(Math.Max(rms,1e-9)));
    }

    private readonly Dictionary<string,float> _engineTrimDb=new(StringComparer.Ordinal);
    /// <summary>Per-engine-set gain trim in dB from the measured stationary idle loop
    /// (<c>eng_&lt;set&gt;_idle_1</c>, the oracle's measured comparison point), normalised to
    /// <see cref="NativeEngineLoudness.TargetIdleRmsDb"/>. The trim is applied once to every
    /// clip of that set, so the idle/notch/transition relative character inside a set is
    /// preserved; nothing is normalised per clip and no compressor/limiter is applied. If
    /// idle_1 is unavailable the median of the present idle loops is the fallback (named in
    /// the trim table's <c>reference</c> evidence).</summary>
    public float EngineTrimDb(string engineSet)
    {
        if(string.IsNullOrEmpty(engineSet))return 0f;
        if(_engineTrimDb.TryGetValue(engineSet,out float cached))return cached;
        float? level=MeasureRmsDb("eng_"+engineSet+"_idle_1");
        if(level is null)
        {
            var levels=new List<float>();
            for(int i=1;i<=8;i++)
                if(MeasureRmsDb("eng_"+engineSet+"_idle_"+i) is float rms)levels.Add(rms);
            if(levels.Count>0)
            {
                levels.Sort();
                level=levels.Count%2==1
                    ?levels[levels.Count/2]
                    :(levels[levels.Count/2-1]+levels[levels.Count/2])*.5f;
            }
        }
        float trim=level is float measured?NativeEngineLoudness.TrimDb(measured):0f;
        _engineTrimDb[engineSet]=trim;
        return trim;
    }

    /// <summary>The measured per-set loudness evidence (set -> trim dB) for the receipt.</summary>
    public IReadOnlyDictionary<string,float> EngineTrimDbTable => _engineTrimDb;

    /// <summary>Linear gain for an engine set (the decoded playback gain is multiplied by
    /// this once per engine voice).</summary>
    public float EngineTrimLinear(string engineSet) =>
        MathF.Pow(10f,EngineTrimDb(engineSet)/20f);

    public float SoundSeconds(string id)
    {
        if (!_files.TryGetValue(id, out string? file))
            return 0f;
        AudioClip? clip = GetClip(id, file);
        return clip?.Seconds ?? 0f;
    }

    /// <summary>Decode/cache the clips the driving system may need before the
    /// frame-critical loop starts (decode never happens inside Update).</summary>
    public void Prewarm(IEnumerable<string> ids)
    {
        foreach (string id in ids)
            if (_files.TryGetValue(id, out string? file))
                GetClip(id, file);
    }

    private void OpenAudioDevice97f11()
    {
        try
        {
            _device = ALC.OpenDevice("");
            if (_device == ALDevice.Null)
            {
                Status = "no OpenAL device (headless)";
                Console.WriteLine($"audio: {Status} - disabled");
                return;
            }
            _context = ALC.CreateContext(_device, new[] { 0 });
            if (_context == ALContext.Null)
            {
                Status = "no OpenAL context";
                ALC.CloseDevice(_device);
                _device = ALDevice.Null;
                Console.WriteLine($"audio: {Status} - disabled");
                return;
            }
        }
        catch (Exception e)
        {
            ReportAudioInitFailure97f11(e);
        }
    }

    internal void ActivateAudio97f11()
    {
        if (_context == ALContext.Null) return;
        try
        {
            if (!ALC.MakeContextCurrent(_context))
                throw new InvalidOperationException("OpenAL refused the prepared context");
            AL.DistanceModel(ALDistanceModel.InverseDistanceClamped);
            AL.Listener(ALListenerf.Gain, MasterVolume);
            _sources = AL.GenSources(MaxChannels);
            Enabled = true;
            Status = $"openal: {_sources.Length} channels, " +
                     $"{_files.Count} sounds, {_clips.Count} loaded";
            Console.WriteLine($"audio: {Status}");
        }
        catch (Exception e)
        {
            ReportAudioInitFailure97f11(e);
        }
    }

    private void ReportAudioInitFailure97f11(Exception error)
    {
        Status = "openal unavailable: " + error.GetType().Name;
        Console.WriteLine($"audio: {Status} - disabled");
        DebugLog.Add(DebugSeverity.Error, "audio-init", error.ToString());
        Console.Error.WriteLine("audio: OpenAL initialization failed: " + error);
        Enabled = false;
        _sources = Array.Empty<int>();
    }

    /// <summary>Resolve a script sound name to a manifest logical id.</summary>
    public string? Resolve(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return null;
        if (_logical.ContainsKey(name))
            return name;
        string stem = Path.GetFileNameWithoutExtension(name);
        if (_byBasename.TryGetValue(stem, out string? id))
            return id;
        if (_byBasename.TryGetValue(name, out id))
            return id;
        string lower = stem.ToLowerInvariant();
        foreach ((string key, string logical) in Fuzzy)
            if (lower.Contains(key, StringComparison.Ordinal))
                return logical;
        return null;
    }

    /// <summary>Crossing bell from the route's own kuid map (-1:3577 etc.).</summary>
    public string? ResolveCrossing(string kuid) =>
        _crossingByKuid.TryGetValue(kuid, out string? id) ? id : null;

    /// <summary>Point-motor throw from the route's own kuid map (-1:100553).</summary>
    public string? ResolveLever(string kuid) =>
        _leverByKuid.TryGetValue(kuid, out string? id) ? id : null;

    /// <summary>Horn for a consist name, then the shared loco horn.</summary>
    public string? ResolveHorn(string consistName)
    {
        if (_consistHorn.TryGetValue(consistName, out string? id) &&
            _files.ContainsKey(id))
            return id;
        return _files.ContainsKey("horn_loco") ? "horn_loco" : null;
    }

    /// <summary>Report 72 A01: resolve the active locomotive's horn from the
    /// consist name, then the consist's vehicle names in order, then the
    /// report-50 manifest fallback. Never invents a horn for a wagon-only
    /// rake: the caller gets null and logs a stub.</summary>
    public string? ResolveHorn(string consistName,
        IReadOnlyList<string>? vehicleNames)
    {
        if (_consistHorn.TryGetValue(consistName, out string? id) &&
            _files.ContainsKey(id))
            return id;
        if (vehicleNames is not null)
        {
            foreach (string name in vehicleNames)
                if (TryResolveVehicleHorn(name, out id))
                    return id;
            if (_vehicleHorn.Count > 0)
                return null;
        }
        return ResolveHorn(consistName);
    }

    /// <summary>Vehicle display name -> horn (longest mapped key wins, so
    /// "SAR 930 Class single" beats "SAR 930 Class").</summary>
    private bool TryResolveVehicleHorn(string name, out string? id)
    {
        id = null;
        if (string.IsNullOrWhiteSpace(name) || _vehicleHorn.Count == 0)
            return false;
        string traincar = TrainPhysicsCatalog.Resolve(name).Traincar;
        if (_traincarHorn.TryGetValue(traincar, out id) && _files.ContainsKey(id))
            return true;
        string norm = StripVehicleIndex(name.Trim());
        if (_vehicleHorn.TryGetValue(norm, out id) && _files.ContainsKey(id))
            return true;
        // Names differ by an instance suffix on either side: "SA-STA Red
        // Hen 1" -> key "SA-STA Red Hen"; "BR HST Class" -> key
        // "BR HST Class 43". Closest-length key wins.
        string? best = null;
        int bestDelta = int.MaxValue;
        foreach (string key in _vehicleHorn.Keys)
        {
            bool match = norm.StartsWith(key + " ",
                    StringComparison.OrdinalIgnoreCase) ||
                key.StartsWith(norm + " ", StringComparison.OrdinalIgnoreCase);
            if (!match)
                continue;
            int delta = Math.Abs(key.Length - norm.Length);
            if (delta < bestDelta)
            {
                bestDelta = delta;
                best = key;
            }
        }
        if (best is null)
            return false;
        id = _vehicleHorn[best];
        return _files.ContainsKey(id);
    }

    /// <summary>Public single-vehicle lookup for the acceptance ledger.</summary>
    public string? ResolveHornForVehicle(string vehicleName) =>
        TryResolveVehicleHorn(vehicleName, out string? id) ? id : null;

    /// <summary>The per-car HornSoundSpec kuid join for the native audio seam (I5): the
    /// car's own traincar kuid through horn_mapping's <c>traincar_horn</c> table. Null means
    /// no hornsound is mapped for that kuid (the seam reports it by name; no generic horn
    /// is substituted).</summary>
    public string? ResolveHornForTraincar(string traincar)
    {
        if (string.IsNullOrEmpty(traincar) || !_traincarHorn.TryGetValue(traincar, out string? id)) return null;
        if (_files.ContainsKey(id)) return id;
        // Prepared horns use a logical ID for the verified clip sequence.
        return _horns.TryGetValue(id, out var horn) && horn.Start is { } start &&
            _preparedWaves98.ContainsKey(start) &&
            (horn.Loop is null || _preparedWaves98.ContainsKey(horn.Loop)) &&
            (horn.End is null || _preparedWaves98.ContainsKey(horn.End)) ? id : null;
    }

    private static string StripVehicleIndex(string name)
    {
        int i = name.Length;
        while (i > 0 && char.IsDigit(name[i - 1]))
            i--;
        if (i == name.Length || i == 0 || name[i - 1] != ' ')
            return name;
        return name[..(i - 1)].TrimEnd();
    }

    /// <summary>True when a sound id is any clip of a mapped horn.</summary>
    public bool IsHornSound(string? id) =>
        id is not null && _hornClipToMain.ContainsKey(id);

    /// <summary>True when a sound id names a mapped horn's main clip.</summary>
    public bool IsHornMain(string? id) =>
        id is not null && _horns.ContainsKey(id);

    public HornSpec? HornSpecFor(string? id)
    {
        if (id is null)
            return null;
        if (_horns.TryGetValue(id, out HornSpec? spec))
            return spec;
        return _hornClipToMain.TryGetValue(id, out string? main) &&
               _horns.TryGetValue(main, out spec) ? spec : null;
    }

    /// <summary>Player horn press: start the source-defined attack and keep
    /// the loop alive until <see cref="ReleaseHorn"/>. A one-shot hornsound
    /// (no loop clip) plays its single horn.wav once.</summary>
    public bool StartHorn(string id, Vector3? position = null,
        float gainScale = 1f, string instanceKey = "horn:player",
        string consist = "")
    {
        if (!_horns.TryGetValue(id, out HornSpec? spec))
        {
            if (_horns.Count > 0)
                Stub("horn:" + id, "no mapped horn for the active locomotive");
            return false;
        }
        if (_activeHorns.TryGetValue(instanceKey,out var existing))
        {
            if (existing.ClassicHorn is { } ramp && existing.Spec == spec)
            {
                ramp.Held = true;
                existing.Position = position;
                existing.Gain = spec.Gain * Math.Max(0f, gainScale);
                UpdateClassicHorn98(instanceKey, existing, ramp);
                return Enabled;
            }
            if(existing.ClassicHorn is not null || existing.Phase is "release" or "end")
                FinishHorn(instanceKey,existing,"retrigger",immediate:true);
            else
            {
                existing.ReleaseRequested=false;
                return Enabled;
            }
        }
        var act = new ActiveHorn { HornId = id, Spec = spec,
            Position = position, Gain = spec.Gain * Math.Max(0f, gainScale),
            Consist = consist, EarliestRelease = _hornClock + .75 };
        if(spec.NativeQueued || spec.NativeLayered)act.EarliestRelease=_hornClock;
        _activeHorns[instanceKey] = act;
        if (!Enabled)
        {
            // Headless/no-device: keep the event evidence and hold state so
            // the release still logs, but make no AL call.
            act.Phase = "silent";
            LogHorn("down-headless", id, spec, act.Gain, instanceKey);
            return false;
        }
        if (spec.NativeThreePart)
        {
            act.ClassicHorn = new();
            UpdateClassicHorn98(instanceKey, act, act.ClassicHorn);
        }
        else if(spec.NativeQueued)
        {
            PlayNativeHornQueue(spec,position,act.Gain,instanceKey+":loop");
            act.Phase="loop";
        }
        else if(spec.NativeLayered)
        {
            // Historical unversioned policy. Shipped original profiles use
            // NativeQueued above; simultaneous layers were an earlier inference.
            PlayClip(spec.Start!,position,act.Gain,false,instanceKey+":start");
            PlayClip(spec.Loop!,position,act.Gain,true,instanceKey+":loop");
            act.Phase="loop";
        }
        else if (spec.Start is not null)
        {
            PlayClip(spec.Start, position, act.Gain, false,
                instanceKey + ":start");
            act.Phase = "start";
            act.Next = _hornClock + ClipSeconds(spec.Start);
            act.EarliestRelease=Math.Max(act.EarliestRelease,act.Next+.15);
        }
        else if (spec.Loop is not null)
        {
            PlayClip(spec.Loop, position, act.Gain, true, instanceKey + ":loop");
            act.Phase = "loop";
        }
        else
        {
            PlayClip(spec.Id, position, act.Gain, false, instanceKey+":one-shot");
            act.Phase = "done";
            _activeHorns.Remove(instanceKey);
        }
        LogHorn(spec.Start is null && spec.Loop is null ? "oneshot" : "down",
            id, spec, act.Gain, instanceKey);
        return true;
    }

    /// <summary>Player horn release: looped original horns fade for 700 ms;
    /// authored/derived end files do not replace this native release. A pure
    /// one-shot retains its natural completion. Teardown can force cleanup.</summary>
    public void ReleaseHorn(string instanceKey = "horn:player", bool immediate = false)
        => ReleaseHornWithTail(instanceKey,immediate);

    /// <summary>Clear the native owner's slot immediately and return the detached
    /// voice key. Re-press creates a fresh voice while the old 700ms release
    /// finishes on its original vehicle. One-shots retain natural completion.</summary>
    public string? ReleaseHornWithTail(string instanceKey="horn:player",bool immediate=false)
    {
        if(immediate)
        {
            foreach(var release in _activeHorns.Where(h=>h.Key.StartsWith(instanceKey+":released:",StringComparison.Ordinal)).ToArray())
                FinishHorn(release.Key,release.Value,"forced-cleanup",immediate:true);
            StopVoiceFamily(instanceKey+":released:");
            _hornReleaseAliases.Remove(instanceKey);
        }
        if(immediate)Stop(instanceKey+":one-shot");
        if (!_activeHorns.TryGetValue(instanceKey, out ActiveHorn? act))
        {
            if(!immediate && IsPlaying(instanceKey+":one-shot"))
                return DetachHornVoice(instanceKey,null);
            if(immediate && _hornReleaseAliases.TryGetValue(instanceKey,out string? tail))
            {
                StopVoiceFamily(tail+":");_activeHorns.Remove(tail);
            }
            return null;
        }
        if (act.Phase == "silent")
        {
            _activeHorns.Remove(instanceKey);
            LogHorn("release-headless", act.HornId, act.Spec, act.Gain,
                instanceKey);
            return null;
        }
        if (!immediate && act.ClassicHorn is { } ramp)
        {
            ramp.Held = false;
            UpdateClassicHorn98(instanceKey, act, ramp);
            LogHorn("release", act.HornId, act.Spec, act.Gain, instanceKey);
            return _activeHorns.ContainsKey(instanceKey) ? instanceKey : null;
        }
        if(!immediate && act.Phase is "release" or "end")return instanceKey;
        if(!immediate && _hornClock<act.EarliestRelease)
        {
            act.ReleaseRequested=true;
            LogHorn("tap-completing",act.HornId,act.Spec,act.Gain,instanceKey);
            return null;
        }
        FinishHorn(instanceKey, act, "release", immediate);
        return !immediate && _activeHorns.ContainsKey(instanceKey)
            ?DetachHornVoice(instanceKey,act):null;
    }

    private string DetachHornVoice(string key,ActiveHorn? act)
    {
        string released=key+":released:"+(++_hornReleaseCounter);
        for(int i=0;i<_sources.Length;i++)
            if(_sourceTag[i] is string tag && IsHornPartTag88(tag,key))
                _sourceTag[i]=released+tag[key.Length..];
        if(act is not null){_activeHorns.Remove(key);_activeHorns[released]=act;}
        _hornReleaseAliases[key]=released;
        return released;
    }

    /// <summary>A self-contained blast for script/AI horns: start the loop,
    /// then end after <paramref name="seconds"/>.</summary>
    public bool PlayHornBlast(string id, Vector3? position = null,
        float gainScale = 1f, float seconds = 2.0f, string consist = "")
    {
        if (!_horns.TryGetValue(id, out HornSpec? spec))
        {
            if (_horns.Count > 0)
                Stub("horn-blast:" + id, "no mapped horn to blast");
            return false;
        }
        string key = "horn:blast:" + (++_hornBlastCounter);
        var act = new ActiveHorn { HornId = id, Spec = spec,
            Position = position, Gain = spec.Gain * Math.Max(0f, gainScale),
            Blast = true, BlastEnd = _hornClock + Math.Max(0.1f, seconds),
            Consist = consist };
        _activeHorns[key] = act;
        if (!Enabled)
        {
            _activeHorns.Remove(key);
            LogHorn("blast-headless", id, spec, act.Gain, key);
            return false;
        }
        if (spec.NativeThreePart)
        {
            act.ClassicHorn = new();
            UpdateClassicHorn98(key, act, act.ClassicHorn);
        }
        else if(spec.NativeQueued)
        {
            PlayNativeHornQueue(spec,position,act.Gain,key+":loop");
            act.Phase="loop";
        }
        else if(spec.NativeLayered)
        {
            PlayClip(spec.Start!,position,act.Gain,false,key+":start");
            PlayClip(spec.Loop!,position,act.Gain,true,key+":loop");
            act.Phase="loop";
        }
        else if (spec.Start is not null)
        {
            PlayClip(spec.Start, position, act.Gain, false, key + ":start");
            act.Phase = "start";
            act.Next = _hornClock + ClipSeconds(spec.Start);
        }
        else if (spec.Loop is not null)
        {
            PlayClip(spec.Loop, position, act.Gain, true, key + ":loop");
            act.Phase = "loop";
        }
        else
        {
            PlayClip(spec.Id, position, act.Gain, false, null);
            act.Phase = "done";
            _activeHorns.Remove(key);
        }
        LogHorn("blast", id, spec, act.Gain, key);
        return true;
    }

    private int _hornBlastCounter;

    /// <summary>The native sound voice is attached to its vehicle (0x53f088
    /// vtable+0x20), including its release. Keep all parts of that one voice at
    /// the moving emitter, rather than leaving the horn at the press location.</summary>
    public bool UpdateHornPosition(string instanceKey,Vector3 position)
    {
        if(!float.IsFinite(position.X)||!float.IsFinite(position.Y)||!float.IsFinite(position.Z))
            throw new ArgumentOutOfRangeException(nameof(position));
        bool hasActiveOwner = _activeHorns.TryGetValue(instanceKey, out var horn);
        if (horn is not null) horn.Position = position;
        if (horn?.ClassicHorn is not null)
            UpdateReleasedEnginePositions98(instanceKey + ":loop", instanceKey + ":start", position, instanceKey + ":end");
        // One-shots have a real playing voice without an ActiveHorn entry. A
        // previous release alias must not divert their position updates.
        bool moved = MoveParts(instanceKey);
        return moved || (!hasActiveOwner && _hornReleaseAliases.TryGetValue(instanceKey, out string? tail) && MoveParts(tail));

        bool MoveParts(string key)
        {
            bool any = false;
            foreach (string suffix in HornVoiceSuffixes88)
                any |= UpdateVoice(key + suffix, position: position);
            return any;
        }
    }

    private static readonly string[] HornVoiceSuffixes88=[":start",":loop",":end",":one-shot"];

    private static bool IsHornPartTag88(string tag,string key)
    {
        // Equivalent to tag==key+suffix, without four temporary concatenations
        // and a capturing predicate for every channel examined during release.
        string prefix=key??string.Empty;
        if(!tag.StartsWith(prefix,StringComparison.Ordinal))return false;
        var suffix=tag.AsSpan(prefix.Length);
        foreach(string part in HornVoiceSuffixes88)
            if(suffix.SequenceEqual(part.AsSpan()))return true;
        return false;
    }

    private bool HornPartsPlaying88(string key)
    {
        foreach(string suffix in HornVoiceSuffixes88)
            if(IsPlaying(key+suffix))return true;
        return false;
    }

    public bool HornPlaybackActive(string instanceKey) =>
        _activeHorns.ContainsKey(instanceKey) || HornPartsPlaying88(instanceKey) ||
        (_hornReleaseAliases.TryGetValue(instanceKey,out string? tail) &&
            (_activeHorns.ContainsKey(tail) || HornPartsPlaying88(tail)));

    /// <summary>Frame tick: advances start->loop transitions and timed blast
    /// ends. Paused sessions do not advance horn time.</summary>
    public void Tick(float dt)
    {
        if (!Enabled)
            return;
        if (_hornPaused)
            return;
        UpdateSpatialMotion93(dt);
        _hornClock += Math.Max(0.0, dt);
        _audioClock += Math.Max(0.0, dt);
        TickDelayedStarts();
        PollVoiceCompletions();
        ReclaimFinishedOneShots();
        UpdateRange97f13(dt); // build97-fix13: distance fade, release and restore of far loops
        for(int i=_attacks.Count-1;i>=0;i--)
        {
            var fade=_attacks[i];
            if(_sourceTag[fade.Channel]!=fade.Tag){_attacks.RemoveAt(i);continue;}
            float amount=(float)Math.Clamp((_hornClock-fade.Start)*1000/fade.Duration,0,1);
            SetSourceGain93(fade.Channel,fade.Gain*amount);
            if(amount>=1)_attacks.RemoveAt(i);
        }
        for(int i=_releases.Count-1;i>=0;i--)
        {
            var fade=_releases[i];
            if(_sourceTag[fade.Channel]!=fade.Tag){_releases.RemoveAt(i);continue;}
            float amount=(float)Math.Clamp(1-(_hornClock-fade.Start)*1000/fade.Duration,0,1);
            SetSourceGain93(fade.Channel,fade.Gain*amount);
            if(amount<=0){Stop(fade.Tag);_releases.RemoveAt(i);}
        }
        if (_activeHorns.Count == 0)
        {
            UpdateOutputLimiter(dt);
            return;
        }
        foreach ((string key, ActiveHorn act) in _activeHorns.ToArray())
        {
            if (act.ClassicHorn is { } ramp)
            {
                UpdateClassicHorn98(key, act, ramp);
                continue;
            }
            if(act.Phase is "release" or "end")
            {
                if(act.Phase=="release")
                {
                    // 0x18e784 telescope: gain(t) = gain_release * (1 - t/700), linear
                    // amplitude, then the sustaining channels stop exactly at the end.
                    float fadeSeconds=act.ReleaseFadeSeconds>0
                        ?act.ReleaseFadeSeconds:NativeHornReleaseSeconds;
                    float progress=(float)Math.Clamp((_hornClock-act.ReleaseStarted)/fadeSeconds,0,1);
                    foreach(var voice in act.FadingSources)
                        if(_sourceTag[voice.Channel]==key+":start" || _sourceTag[voice.Channel]==key+":loop")
                            SetSourceGain93(voice.Channel,voice.Gain*(1-progress));
                    if(progress<1)continue;
                    Stop(key+":start");
                    Stop(key+":loop");
                    act.Phase="end";
                }
                if(!IsPlaying(key+":end"))
                {
                    _activeHorns.Remove(key);
                    LogHorn("tail-complete",act.HornId,act.Spec,act.Gain,key);
                }
                continue;
            }
            if(act.ReleaseRequested && _hornClock>=act.EarliestRelease)
            {
                FinishHorn(key,act,"release");
                continue;
            }
            if (act.Blast && _hornClock >= act.BlastEnd)
            {
                FinishHorn(key, act, "blast-end");
                continue;
            }
            if (act.Phase == "start" && _hornClock >= act.Next)
            {
                if (act.Spec.Loop is not null)
                {
                    PlayClip(act.Spec.Loop, act.Position, act.Gain, true,
                        key + ":loop");
                    act.Phase = "loop";
                }
                else
                {
                    act.Phase = "done";
                    _activeHorns.Remove(key);
                    continue;
                }
            }
        }
        UpdateOutputLimiter(dt);
    }

    /// <summary>AUDIO-FIX-1A: recompute the output limiter and apply the result to the
    /// OpenAL listener gain. The bound is <c>sum(sourceGain x clipPeak x distanceGain)</c>
    /// over playing voices; a 2% interpolation allowance covers pitch resampling. When
    /// the bound is under <see cref="OutputCeiling"/> the limiter recovers at
    /// <see cref="OutputReleasePerSecond"/> per second; otherwise it attacks on the same
    /// tick. Paused/stopped voices and finished one-shots are excluded.</summary>
    private void UpdateOutputLimiter(float dt)
    {
        float bound=0f;
        for(int i=0;i<_sources.Length;i++)
        {
            int state=AL.GetSource(_sources[i],ALGetSourcei.SourceState);
            if(state!=(int)ALSourceState.Playing)
                continue;
            AL.GetSource(_sources[i],ALSourcef.Gain,out float gain);
            if(gain<=0f)
                continue;
            float distanceGain=1f;
            if(SpatialSoundEnabled && !_sourceRelative[i])
                distanceGain=DistanceGain(
                    (_sourcePosition[i]-_listenerPosition).Length,
                    _sourceReference[i],_sourceMaximum[i],_sourceRolloff[i]);
            bound+=gain*_sourcePeak[i]*distanceGain*1.02f;
        }
        OutputPeakBound=bound;
        float target=bound>OutputCeiling?OutputCeiling/bound:1f;
        if(target<OutputLimitGain)
        {
            OutputLimitGain=target;
            LimiterFrames++;
        }
        else
            OutputLimitGain=MathF.Min(target,
                OutputLimitGain+OutputReleasePerSecond*MathF.Max(0f,dt));
        ApplyOutputGain();
    }

    private void ApplyOutputGain()
    {
        if(Enabled)
            AL.Listener(ALListenerf.Gain,MasterVolume*OutputLimitGain);
    }

    private void FinishHorn(string key, ActiveHorn act, string action, bool immediate=false)
    {
        if (act.ClassicHorn is not null)
        {
            StopVoiceFamily(key + ":");
            _activeHorns.Remove(key);
            LogHorn(action, act.HornId, act.Spec, act.Gain, key);
            return;
        }
        // Decoded two-part horn release (0x5297e8): the queued voice is released with
        // the 700 ms fade request and never with a hard Stop or an end-clip swap. The fade
        // applies to whichever of the instance's start/loop channels are still sustaining
        // (the native voice carries both in one voice; the port fades the audible pair).
        // Start-only/one-shot horns keep their existing playback path below.
        float fadeSeconds = act.Spec.Loop is not null
            ? NativeHornReleaseSeconds
            : act.Spec.ReleaseCrossfadeSeconds;
        if(!immediate && fadeSeconds>0)
        {
            for(int i=0;i<_sources.Length;i++)
                if((_sourceTag[i]==key+":start" || _sourceTag[i]==key+":loop") &&
                    AL.GetSource(_sources[i],ALGetSourcei.SourceState)==(int)ALSourceState.Playing)
                {
                    float gain=_authoredSourceGain93[i];
                    act.FadingSources.Add((i,gain));
                }
            // A looped horn has no end clip (ReadHornsound strips it: the native release has
            // no end-clip step). A non-looped derived profile may still start its tail in
            // addition to the fade; it never replaces the fade.
            if (act.Spec.End is not null)
                PlayClip(act.Spec.End,act.Position,act.Gain,false,key+":end");
            act.ReleaseFadeSeconds=fadeSeconds;
            act.Phase="release";act.ReleaseStarted=_hornClock;
            act.ReleaseRequested=false;
            LogHorn(action,act.HornId,act.Spec,act.Gain,key);
            return;
        }
        Stop(key + ":start");
        Stop(key + ":loop");
        if(immediate)Stop(key+":end");
        else if (act.Spec.End is not null)
            PlayClip(act.Spec.End, act.Position, act.Gain, false, null);
        _activeHorns.Remove(key);
        LogHorn(action, act.HornId, act.Spec, act.Gain, key);
    }

    private void PlayClip(string soundId, Vector3? position, float gain,
        bool loop, string? tag)
    {
        if (!Enabled)
            return;
        if (!_files.TryGetValue(soundId, out string? file))
        {
            Stub(soundId, "horn clip missing from the mapping files");
            return;
        }
        AudioClip? clip = GetClip(soundId, file);
        if (clip is null)
            return;
        PlayHornClip(clip,position,gain,loop,tag);
    }

    private void PlayNativeHornQueue(HornSpec spec,Vector3? position,float gain,string tag)
    {
        string cacheKey="native-horn-queue:"+spec.Id;
        if(!_clips.TryGetValue(cacheKey,out var clip))
        {
            if(spec.Start is null || spec.Loop is null ||
               !_files.TryGetValue(spec.Start,out string? startFile) ||
               !_files.TryGetValue(spec.Loop,out string? loopFile))
                throw new InvalidDataException("Native two-part horn is missing original clips: "+spec.Id);
            var start = DecodeWav(_preparedWaves98.TryGetValue(spec.Start, out var attack)
                ? attack : File.ReadAllBytes(Path.Combine(_root, startFile)));
            var sustain = DecodeWav(_preparedWaves98.TryGetValue(spec.Loop, out var loop)
                ? loop : File.ReadAllBytes(Path.Combine(_root, loopFile)));
            if(start is null || sustain is null || start.Value.format!=sustain.Value.format ||
               start.Value.rate!=sustain.Value.rate)
                throw new InvalidDataException("Native horn queue PCM formats differ: "+spec.Id);
            // Native18e784/18d8c0 queue ONE OpenAL source, with a shared byte
            // cursor+50. After the attack, the sustain read starts at the attack
            // byte length. Eight enqueued copies do not reset that cursor.
            // Flatten the identical submitted PCM into one immutable AL buffer;
            // this preserves sample scheduling across frame stalls and pause.
            byte[] pcm=new byte[Math.Max(start.Value.data.Length,sustain.Value.data.Length)];
            start.Value.data.CopyTo(pcm,0);
            if(sustain.Value.data.Length>start.Value.data.Length)
                Buffer.BlockCopy(sustain.Value.data,start.Value.data.Length,pcm,start.Value.data.Length,
                    sustain.Value.data.Length-start.Value.data.Length);
            int buffer=AL.GenBuffers(1)[0];
            AL.BufferData(buffer,start.Value.format,pcm,start.Value.rate);_buffers.Add(buffer);
            float seconds=pcm.Length/(float)(start.Value.channels*(start.Value.bits/8)*start.Value.rate);
            clip=new AudioClip(buffer,1f,seconds,MeasurePeak(pcm,start.Value.format),
                Convert.ToHexString(SHA256.HashData(pcm)).ToLowerInvariant());
            _clips[cacheKey]=clip;
        }
        PlayHornClip(clip,position,gain,false,tag);
    }

    private void PlayHornClip(AudioClip clip,Vector3? position,float gain,bool loop,string? tag)
    {
        if (loop && tag is not null && IsPlaying(tag))
            return;
        int channel = Allocate(tag, VoiceClass.Critical);
        if (channel < 0)
        {
            PlayFailed++;
            return;
        }
        int source = _sources[channel];
        AL.Source(source, ALSourcei.Buffer, clip.Buffer);
        SetSourceGain93(channel,clip.Gain*Math.Max(0f,gain));
        AL.Source(source, ALSourcef.Pitch, 1f);
        // Executed horn fixture: SetRef(150.0, 2000.0) with the second argument ignored and
        // the shared backend max 10,000 m. PlayClip is the horn path only.
        AL.Source(source, ALSourcef.ReferenceDistance, HornReferenceDistance);
        AL.Source(source, ALSourcef.MaxDistance, HornMaximumDistance);
        AL.Source(source, ALSourcef.RolloffFactor, HornRolloff);
        AL.Source(source, ALSourceb.Looping, loop);
        if (position is Vector3 p)
        {
            AL.Source(source, ALSourceb.SourceRelative, false);
            AL.Source(source, ALSource3f.Position, p.X, p.Y, p.Z);
        }
        else
        {
            AL.Source(source, ALSourceb.SourceRelative, true);
            AL.Source(source, ALSource3f.Position, 0f, 0f, 0f);
        }
        CaptureSource(channel, clip, HornReferenceDistance, HornMaximumDistance,
            HornRolloff, position);
        AL.SourcePlay(source);
        Played++;
        TrackVoice(channel, clip, loop, 1f);
        if(_hornPaused){_pausedSources.Add(source);AL.SourcePause(source);}
    }

    private float ClipSeconds(string soundId)
    {
        if (!_files.TryGetValue(soundId, out string? file))
            return 0f;
        AudioClip? clip = GetClip(soundId, file);
        return clip?.Seconds ?? 0f;
    }

    private void LogHorn(string action, string id, HornSpec spec,
        float gain, string instanceKey)
    {
        var ev = new HornEvent(_hornClock, action, id, spec.HornsoundKuid,
            spec.Semantics, spec.Fallback, instanceKey);
        _hornEvents.Add(ev);
        if (_hornEvents.Count > 128)
            _hornEvents.RemoveAt(0);
        Console.WriteLine($"horn: {action} {id} kuid={spec.HornsoundKuid} " +
            $"{spec.Semantics}{(spec.Fallback ? " FALLBACK" : "")} " +
            $"gain={gain:F2} [{instanceKey}]");
    }

    /// <summary>Register one unresolvable sound reference (logged once).</summary>
    public void Stub(string key, string reason)
    {
        if (_stubLogged.Add(key))
        {
            StubsLogged++;
            Console.WriteLine($"audio stub: {key} - {reason}");
        }
    }

    /// <summary>Play a named sound; returns false when unavailable. Voice
    /// class defaults to Event; horns/crossings/bells pass Critical.
    /// <paramref name="pitch"/> is the OpenAL pitch ratio (the native seam uses the decoded
    /// 0.3 slack pitch; default 1 keeps every legacy call unchanged).</summary>
    public bool Play(string? nameOrId, Vector3? position = null,
        float gainScale = 1f, bool loop = false, string? instanceKey = null,
        VoiceClass voiceClass = VoiceClass.Event,
        float referenceDistance = 30f, float maxDistance = 900f,
        bool absoluteGain = false, float rolloff = 1.2f, float pitch = 1f)
    {
        if (!Enabled || nameOrId is null)
            return false;
        string? id = Resolve(nameOrId);
        if (id is null || !_files.TryGetValue(id, out string? file))
        {
            Stub(nameOrId, "no matching sound in the extracted manifest");
            return false;
        }
        AudioClip? clip = GetClip(id, file);
        if (clip is null)
            return false;
        // An explicit instance key tags one-shots too, so the driving system
        // can replace a long transition recording instead of stacking them.
        string? tag = instanceKey ?? (loop ? id : null);
        if (tag is not null && HasAdmittedTag98(tag))
            return true;
        int channel = Allocate(tag, voiceClass);
        if (channel < 0)
        {
            PlayFailed++;
            return false;
        }
        int source = _sources[channel];
        AL.Source(source, ALSourcei.Buffer, clip.Buffer);
        SetSourceGain93(channel,(absoluteGain?1:clip.Gain)*Math.Max(0f,gainScale));
        AL.Source(source, ALSourcef.Pitch, Math.Clamp(pitch, 0.01f, 10f));
        AL.Source(source, ALSourcef.ReferenceDistance, referenceDistance);
        AL.Source(source, ALSourcef.MaxDistance, maxDistance);
        AL.Source(source, ALSourcef.RolloffFactor, rolloff);
        AL.Source(source, ALSourceb.Looping, loop);
        if (position is Vector3 p)
        {
            AL.Source(source, ALSourceb.SourceRelative, false);
            AL.Source(source, ALSource3f.Position, p.X, p.Y, p.Z);
        }
        else
        {
            AL.Source(source, ALSourceb.SourceRelative, true);
            AL.Source(source, ALSource3f.Position, 0f, 0f, 0f);
        }
        CaptureSource(channel, clip, referenceDistance, maxDistance, rolloff,
            position);
        AL.SourcePlay(source);
        Played++;
        TrackVoice(channel, clip, loop, pitch);
        // Cold restore and event delivery may create a voice after PauseAll.
        // It joins the paused owner immediately and resumes with that owner.
        if(_hornPaused){_pausedSources.Add(source);AL.SourcePause(source);}
        return true;
    }

    /// <summary>AUDIO-FIX-1A: remember what the limiter needs to bound this voice
    /// without querying OpenAL for immutable properties every frame.</summary>
    private void CaptureSource(int channel, AudioClip clip, float reference,
        float maximum, float rolloff, Vector3? position)
    {
        if ((uint)channel >= (uint)_sourcePeak.Length)
            return;
        _sourcePeak[channel]=clip.Peak;_sourceClip97f13[channel]=clip;_silentFor97f13[channel]=0; // build97-fix13
        _sourceReference[channel]=reference;
        _sourceMaximum[channel]=maximum;
        _sourceRolloff[channel]=rolloff;
        _sourceRelative[channel]=position is null;
        _sourcePosition[channel]=position ?? Vector3.Zero;
        _sourceMotion93[channel].Reset(_sourcePosition[channel]);
        ApplySourcePosition(channel);
    }

    /// <summary>Stop the loop previously started under logical id
    /// <paramref name="id"/> (and any one-shots tagged with it).</summary>
    private readonly HashSet<int> _pausedSources = new();

    public void PauseAll()
    {
        _hornPaused = true;
        ResetSpatialMotion93();
        if (!Enabled) return;
        foreach (int source in _sources)
            if (AL.GetSource(source, ALGetSourcei.SourceState) == (int)ALSourceState.Playing)
            { _pausedSources.Add(source); AL.SourcePause(source); }
    }

    public void ResumeAll()
    {
        _hornPaused = false;
        ResetSpatialMotion93();
        if (!Enabled) return;
        foreach (int source in _pausedSources)
            if (AL.GetSource(source, ALGetSourcei.SourceState) == (int)ALSourceState.Paused)
                AL.SourcePlay(source);
        _pausedSources.Clear();
    }

    public void StopAll()
    {
        _delayedStarts.Clear();
        _parked97f13.Clear(); // build97-fix13
        _completionWatches.Clear();
        PlaybackGeneration++;
        _releases.Clear();
        _attacks.Clear();
        _pausedSources.Clear();
        _activeHorns.Clear();
        _hornReleaseAliases.Clear();
        _hornPaused = false;
        OutputLimitGain=1f;
        OutputPeakBound=0f;
        ResetSpatialMotion93();
        if (!Enabled) return;
        AL.SourceStop(_sources);
        Array.Clear(_sourceTag);
        Array.Clear(_sourceClass);
        Array.Fill(_voiceDeadline, float.PositiveInfinity);
        Array.Clear(_voiceLoop);
        ApplyOutputGain();
    }

    public void Stop(string id)
    {
        _delayedStarts.RemoveAll(p=>p.Tag==id);
        _parked97f13.Remove(id); // build97-fix13
        _completionWatches.Remove(id);
        if (!Enabled)
            return;
        for (int i = 0; i < _sources.Length; i++)
            if (_sourceTag[i] == id &&
                (AL.GetSource(_sources[i], ALGetSourcei.SourceState) == (int)ALSourceState.Playing ||
                 AL.GetSource(_sources[i], ALGetSourcei.SourceState) == (int)ALSourceState.Paused))
            {
                AL.SourceStop(_sources[i]);
                _sourceTag[i] = null;
                _sourceClass[i] = VoiceClass.Driving;
                _voiceLoop[i] = false;
                _voiceDeadline[i] = float.PositiveInfinity;
            }
    }

    /// <summary>True while the voice family under <paramref name="key"/> is audible.
    /// A released horn tail is renamed to a private released alias so a retrigger can
    /// start a fresh queue; the original player key still names the fading source until
    /// the 700 ms native fade completes, so queries on the original tags resolve the
    /// alias family (this keeps the native release observable without changing the
    /// detach/retrigger ownership).</summary>
    public bool IsPlaying(string key)
    {
        if (!Enabled || string.IsNullOrEmpty(key))
            return false;
        if (RawIsPlaying(key) || _parked97f13.ContainsKey(key)) // build97-fix13: a released far loop is still owned
            return true;
        foreach (string suffix in HornVoiceSuffixes)
            if (key.EndsWith(suffix, StringComparison.Ordinal))
            {
                string baseKey = key[..^suffix.Length];
                if (_hornReleaseAliases.TryGetValue(baseKey, out string? tail) &&
                    RawIsPlaying(tail + suffix))
                    return true;
            }
        if (_hornReleaseAliases.TryGetValue(key, out string? family))
            return HornVoiceSuffixes.Any(suffix => RawIsPlaying(family + suffix));
        return false;
    }

    private static readonly string[] HornVoiceSuffixes =
        { ":start", ":loop", ":end", ":one-shot" };

    private bool HasAdmittedTag98(string tag)
    {
        if (IsPlaying(tag)) return true;
        for (int i = 0; i < _sources.Length; i++)
            if (_sourceTag[i] == tag && AL.GetSource(_sources[i], ALGetSourcei.SourceState) == (int)ALSourceState.Paused)
                return true;
        return false;
    }

    private bool RawIsPlaying(string key) => Enumerable.Range(0, _sources.Length)
        .Any(i => _sourceTag[i] == key &&
            AL.GetSource(_sources[i], ALGetSourcei.SourceState) ==
            (int)ALSourceState.Playing);

    /// <summary>Observe the current tagged one-shot's natural AL_STOPPED transition.
    /// Tick polls even when no further command arrives. Explicit stop, pool stealing,
    /// reset and disposal cancel the observation without reporting natural completion.</summary>
    public bool ObserveOneShotCompletion(string tag,Action<double> completed)
    {
        ArgumentNullException.ThrowIfNull(completed);
        if(!Enabled)return false;
        for(int i=0;i<_sources.Length;i++)
            if(_sourceTag[i]==tag && !_voiceLoop[i])
            {
                _completionWatches[tag]=(i,completed);
                return true;
            }
        return false;
    }

    public bool IsVoiceCompletionPending(string tag) => _completionWatches.ContainsKey(tag);

    internal void CollectSceneryRecipeTags98(HashSet<string> live)
    {
        if(!Enabled)return;
        const string prefix="scenery-owner:";
        foreach(string parked in _parked97f13.Keys)
            if(parked.StartsWith(prefix,StringComparison.Ordinal))live.Add(parked);
        for(int channel=0;channel<_sources.Length;channel++)
        {
            if(_sourceTag[channel] is not {} tag||!tag.StartsWith(prefix,StringComparison.Ordinal))continue;
            int state=AL.GetSource(_sources[channel],ALGetSourcei.SourceState);
            if(state is not ((int)ALSourceState.Playing) and not ((int)ALSourceState.Paused))continue;
            int release=tag.LastIndexOf(":release:",StringComparison.Ordinal);
            live.Add(release<0?tag:tag[..release]);
        }
    }

    // Script groups also own reserved delayed starts and paused or parked voices.
    internal bool HasSceneryVoiceOwner11(string tag)
        => HasAdmittedTag98(tag) || IsVoiceCompletionPending(tag);

    /// <summary>Deliver natural completion on the current application audio clock.
    /// A command may also poll before admission to close the interval between frame
    /// ticks; it does not start a new cooldown merely because the next command arrived.</summary>
    public void PollVoiceCompletions()
    {
        // Paused sources cannot finish. A source that stopped just before the
        // pause must still release its owner when the paused session is saved.
        if(!Enabled)return;
        foreach(var (tag,watch) in _completionWatches.ToArray())
        {
            // Earlier callbacks can poll or replace the watch on the same tag.
            if (!_completionWatches.TryGetValue(tag,out var current) || current != watch) continue;
            int channel=watch.Channel;
            if((uint)channel>=(uint)_sources.Length || _sourceTag[channel]!=tag || _voiceLoop[channel])
            { _completionWatches.Remove(tag); continue; }
            int state=AL.GetSource(_sources[channel],ALGetSourcei.SourceState);
            if(state is (int)ALSourceState.Playing or (int)ALSourceState.Paused)continue;
            _completionWatches.Remove(tag);
            if(state!=(int)ALSourceState.Stopped)continue;
            NotifyVoiceCompletion98(watch.Completed);
        }
    }

    private void NotifyVoiceCompletion98(Action<double> completed)
    {
        try{completed(_audioClock);}
        catch(Exception e){Console.Error.WriteLine("audio-completion: "+e);}
    }

    private void CancelVoiceCompletion(int channel)
    {
        if(_sourceTag[channel] is {} tag)_completionWatches.Remove(tag);
    }

    /// <summary>Record the pool lifetime of a started voice. Loops own their slot until the
    /// caller stops/releases them; one-shots are bounded by their decoded buffer duration
    /// (pitch-stretched, plus a small tail) so a stalled OpenAL mixer cannot pin the pool.</summary>
    private void TrackVoice(int channel, AudioClip clip, bool loop, float pitch)
    {
        if ((uint)channel >= (uint)_voiceDeadline.Length)
            return;
        _voiceLoop[channel] = loop;
        _voiceDeadline[channel] = loop
            ? float.PositiveInfinity
            : (float)(_audioClock + clip.Seconds / Math.Clamp(pitch, .01f, 10f) +
                OneShotTailSeconds);
    }

    /// <summary>Free a source slot without touching the mixer's view of any other voice.
    /// Used by the one-shot lifetime sweep; the tag/class are cleared exactly like
    /// <see cref="Stop"/> so a later allocation can reuse the channel.</summary>
    private void RetireChannel(int channel)
    {
        CancelVoiceCompletion(channel);
        AL.SourceStop(_sources[channel]);
        _sourceTag[channel] = null;
        _sourceClass[channel] = VoiceClass.Driving;
        _voiceLoop[channel] = false;
        _voiceDeadline[channel] = float.PositiveInfinity;
    }

    /// <summary>Retire one-shot voices whose buffer has certainly finished. This is the
    /// safety net for implementations that never report AL_STOPPED (P0-audio: the regression
    /// left finished slack/joint one-shots occupying every pool slot, so every later play,
    /// including the horn, was refused).</summary>
    private void ReclaimFinishedOneShots()
    {
        for (int i = 0; i < _sources.Length; i++)
        {
            if (_voiceLoop[i] || _audioClock < _voiceDeadline[i])
                continue;
            int state = AL.GetSource(_sources[i], ALGetSourcei.SourceState);
            if (state != (int)ALSourceState.Playing &&
                state != (int)ALSourceState.Paused)
            {
                _voiceDeadline[i] = float.PositiveInfinity;
                continue;
            }
            var completion = _sourceTag[i] is { } tag && _completionWatches.TryGetValue(tag,out var watch)
                ? watch.Completed : null;
            RetireChannel(i);
            OneShotReclaims++;
            if(completion is not null)NotifyVoiceCompletion98(completion);
        }
    }

    /// <summary>Native fade-out-and-release: detach ownership immediately;
    /// the old source finishes its linear fade even if a fresh voice starts.</summary>
    public void ReleaseVoice(string tag,int milliseconds)
    {
        if(!Enabled)return;
        if(milliseconds<=0){Stop(tag);return;}
        if(_parked97f13.Remove(tag))return; // build97-fix13: a released far loop is already silent
        for(int i=0;i<_sources.Length;i++)
            if(_sourceTag[i]==tag&&HasAdmittedTag98(tag))
            {
                CancelVoiceCompletion(i);
                float gain=_authoredSourceGain93[i];
                _attacks.RemoveAll(a=>a.Channel==i && a.Tag==tag);
                string released=tag+":release:"+Played;
                _sourceTag[i]=released;
                _releases.Add((i,released,gain,milliseconds,_hornClock));
            }
    }

    internal void UpdateReleasedEnginePositions98(string steadyTag,string transitionTag,Vector3 position,string? tailTag=null)
    {
        if (!Enabled) return;
        foreach (var release in _releases)
        {
            int channel = release.Channel;
            if (_sourceTag[channel] != release.Tag || _sourcePosition[channel] == position ||
                !IsReleaseOf(release.Tag,steadyTag) && !IsReleaseOf(release.Tag,transitionTag) &&
                (tailTag is null || !IsReleaseOf(release.Tag,tailTag)))
                continue;
            _sourcePosition[channel] = position;
            ApplySourcePosition(channel);
        }

        static bool IsReleaseOf(string released,string owner) =>
            released.StartsWith(owner,StringComparison.Ordinal) &&
            released.AsSpan(owner.Length).StartsWith(":release:",StringComparison.Ordinal);
    }

    public void SetListener(Vector3 position, Vector3 forward, Vector3 up)
    {
        _listenerPosition = position;
        if (!Enabled)
            return;
        AL.Listener(ALListener3f.Position, position.X, position.Y, position.Z);
        if(!SpatialSoundEnabled)ApplyListenerVelocity93(Vector3.Zero);
        if(!SpatialSoundEnabled)
            for(int i=0;i<_sources.Length;i++)if(!_sourceRelative[i])ApplySourceGain93(i);
        AL.Listener(ALListenerfv.Orientation, ref forward, ref up);
    }

    public void FadeInVoice(string tag,int milliseconds)
    {
        if(!Enabled || milliseconds<=0)return;
        for(int i=0;i<_sources.Length;i++)
            if(_sourceTag[i]==tag && HasAdmittedTag98(tag))
            {
                var previous=_attacks.Find(a=>a.Channel==i && a.Tag==tag);
                float gain=previous.Tag is null ? _authoredSourceGain93[i] : previous.Gain;
                _attacks.RemoveAll(a=>a.Channel==i && a.Tag==tag);
                _attacks.Add((i,tag,gain,milliseconds,_hornClock));
                SetSourceGain93(i,0f);
            }
    }

    public readonly record struct VoiceReadback(float Gain,float Pitch,float ReferenceDistance,
        float MaxDistance,float Rolloff,int State,Vector3 Position);

    private string ResolveVoiceReadTag88(string tag)
    {
        if(!_sourceTag.Contains(tag))
            foreach(string suffix in HornVoiceSuffixes88)
                if(tag.EndsWith(suffix,StringComparison.Ordinal) &&
                   _hornReleaseAliases.TryGetValue(tag[..^suffix.Length],out string? tail))
                {tag=tail+suffix;break;}
        return tag;
    }

    /// <summary>Playback state without the six unrelated native parameter
    /// readbacks used by the full acceptance/debug voice snapshot.</summary>
    public int? ReadVoiceState(string tag)
    {
        if(!Enabled)return null;
        tag=ResolveVoiceReadTag88(tag);
        for(int i=0;i<_sources.Length;i++)
            if(_sourceTag[i]==tag)
                return AL.GetSource(_sources[i],ALGetSourcei.SourceState);
        return null;
    }

    public VoiceReadback? ReadVoice(string tag)
    {
        if(!Enabled)return null;
        tag=ResolveVoiceReadTag88(tag);
        for(int i=0;i<_sources.Length;i++)
            if(_sourceTag[i]==tag)
            {
                int source=_sources[i];
                AL.GetSource(source,ALSourcef.Gain,out float gain);
                AL.GetSource(source,ALSourcef.Pitch,out float pitch);
                AL.GetSource(source,ALSourcef.ReferenceDistance,out float reference);
                AL.GetSource(source,ALSourcef.MaxDistance,out float maximum);
                AL.GetSource(source,ALSourcef.RolloffFactor,out float rolloff);
                AL.GetSource(source,ALSource3f.Position,out float x,out float y,out float z);
                return new(gain,pitch,reference,maximum,rolloff,
                    AL.GetSource(source,ALGetSourcei.SourceState),new Vector3(x,y,z));
            }
        return null;
    }

    public void StopVoiceFamily(string prefix)
    {
        if(!Enabled)return;
        StopParkedFamily97f13(prefix); // build97-fix13
        foreach(string tag in _sourceTag.OfType<string>().Where(t=>t.StartsWith(prefix,StringComparison.Ordinal)).Distinct().ToArray())
            Stop(tag);
    }

    /// <summary>Voice allocation with class protection. Free voices first;
    /// then, per <see cref="VoiceClass"/>, only lower-priority live voices are
    /// stolen: Critical &gt; Event &gt; Driving. Driving loops can never evict
    /// horns, crossings or script events, and one voice is always left for a
    /// critical sound whenever only driving voices would be evicted.</summary>
    private int Allocate(string? tag, VoiceClass voiceClass = VoiceClass.Critical)
    {
        if (_sources.Length == 0)
            return -1;
        PollVoiceCompletions();
        for (int i = 0; i < _sources.Length; i++)
        {
            int state = AL.GetSource(_sources[i], ALGetSourcei.SourceState);
            if (state == (int)ALSourceState.Stopped ||
                state == (int)ALSourceState.Initial)
            {
                CancelVoiceCompletion(i);
                _sourceTag[i] = tag;
                _sourceClass[i] = voiceClass;
                return i;
            }
        }
        // Steal the lowest permitted class first (Driving, then Event, then
        // Engine); within a class the highest index goes first, which keeps
        // the engine live loop (allocated lowest) safest.
        for (int cls = 0; cls < (int)voiceClass; cls++)
            for (int i = _sources.Length - 1; i >= 0; i--)
                if ((int)_sourceClass[i] == cls && _sourceTag[i] is not null)
                {
                    CancelVoiceCompletion(i);
                    AL.SourceStop(_sources[i]);
                    _sourceTag[i] = tag;
                    _sourceClass[i] = voiceClass;
                    return i;
                }
        // Untagged paused/playing source (legacy safety net).
        for (int i = 0; i < _sources.Length; i++)
            if (_sourceTag[i] is null)
            {
                CancelVoiceCompletion(i);
                AL.SourceStop(_sources[i]);
                _sourceTag[i] = tag;
                _sourceClass[i] = voiceClass;
                return i;
            }
        return -1;
    }

    /// <summary>Report 76 S02: start a long-lived driving loop (engine steps,
    /// rolling, brake air, flange squeal, wheel slip) on a class-protected
    /// voice. Returns false when the clip is missing or no voice is free -
    /// the caller keeps its logical state and retries next tick.</summary>
    public bool PlayDrivingLoop(string soundId, string tag, Vector3? position,
        float gain, float pitch = 1f, float referenceDistance = 60f,
        float maxDistance = 1400f, float rolloff = 1.0f,
        VoiceClass voiceClass = VoiceClass.Driving,bool absoluteGain=false,bool loop=true)
    {
        if (!Enabled)
            return false;
        if (!_files.TryGetValue(soundId, out string? file))
            return false;
        AudioClip? clip = GetClip(soundId, file);
        if (clip is null)
            return false;
        if (HasAdmittedTag98(tag))
            return false;
        int channel = Allocate(tag, voiceClass);
        if (channel < 0)
        {
            PlayFailed++;
            return false;
        }
        int source = _sources[channel];
        AL.Source(source, ALSourcei.Buffer, clip.Buffer);
        SetSourceGain93(channel,(absoluteGain?1:clip.Gain)*Math.Max(0f,gain));
        AL.Source(source, ALSourcef.Pitch, Math.Clamp(pitch, 0.01f, 10f));
        AL.Source(source, ALSourcef.ReferenceDistance, referenceDistance);
        AL.Source(source, ALSourcef.MaxDistance, maxDistance);
        AL.Source(source, ALSourcef.RolloffFactor, rolloff);
        AL.Source(source, ALSourceb.Looping, loop);
        if (position is Vector3 p)
        {
            AL.Source(source, ALSourceb.SourceRelative, false);
            AL.Source(source, ALSource3f.Position, p.X, p.Y, p.Z);
        }
        else
        {
            AL.Source(source, ALSourceb.SourceRelative, true);
            AL.Source(source, ALSource3f.Position, 0f, 0f, 0f);
        }
        CaptureSource(channel, clip, referenceDistance, maxDistance, rolloff,
            position);
        AL.SourcePlay(source);
        Played++;
        TrackVoice(channel, clip, loop, pitch);
        if(_hornPaused){_pausedSources.Add(source);AL.SourcePause(source);}
        return true;
    }

    /// <summary>Update a live voice selected by its tag (gain / pitch /
    /// position). No-op when the voice is gone; the caller re-creates.</summary>
    public bool RelocateSourcePose93(string tag,Vector3 position)
    {
        if(!float.IsFinite(position.X)||!float.IsFinite(position.Y)||!float.IsFinite(position.Z))
            throw new ArgumentException("Invalid source relocation.");
        if(!Enabled)return false;
        for(int i=0;i<_sources.Length;i++)
        {
            if(_sourceTag[i]!=tag)continue;
            int state=AL.GetSource(_sources[i],ALGetSourcei.SourceState);
            if(state!=(int)ALSourceState.Playing&&state!=(int)ALSourceState.Paused)continue;
            if(_sourceRelative[i])throw new InvalidOperationException("Nonpositional voice cannot be relocated as3D.");
            _sourceMotion93[i].Reset(position);
            return UpdateVoice(tag,position:position);
        }
        return UpdateParked97f13(tag,null,null,position); // build97-fix13
    }

    public bool UpdateVoice(string tag, float? gain = null, float? pitch = null,
        Vector3? position = null)
    {
        if (!Enabled)
            return false;
        for (int i = 0; i < _sources.Length; i++)
        {
            if (_sourceTag[i] != tag)
                continue;
            int state = AL.GetSource(_sources[i], ALGetSourcei.SourceState);
            if (state != (int)ALSourceState.Playing &&
                state != (int)ALSourceState.Paused)
                continue;
            if (gain is float g)
            {
                float effective=Math.Max(0f,g);
                for(int a=0;a<_attacks.Count;a++)
                    if(_attacks[a].Channel==i && _attacks[a].Tag==tag)
                    {
                        var fade=_attacks[a];_attacks[a]=(i,tag,effective,fade.Duration,fade.Start);
                        effective*=(float)Math.Clamp((_hornClock-fade.Start)*1000/fade.Duration,0,1);
                        break;
                    }
                SetSourceGain93(i,effective);
            }
            if (pitch is float p)
            {
                float nextPitch = Math.Clamp(p, .01f, 10f);
                if (!_voiceLoop[i] && _sourceClip97f13[i] is { } clip)
                {
                    AL.GetSource(_sources[i],ALSourcef.Pitch,out float currentPitch);
                    if (nextPitch != currentPitch)
                    {
                        AL.GetSource(_sources[i],ALSourcef.SecOffset,out float offset);
                        var pending = _delayedStarts.FirstOrDefault(item=>item.Channel==i&&item.Tag==tag);
                        double delay = pending.Tag is null ? 0 : Math.Max(0,pending.Due-_audioClock);
                        _voiceDeadline[i] = (float)(_audioClock + delay +
                            Math.Max(0,clip.Seconds-offset)/nextPitch + OneShotTailSeconds);
                    }
                }
                AL.Source(_sources[i],ALSourcef.Pitch,nextPitch);
            }
            if (position is Vector3 pos)
            {
                _sourcePosition[i] = pos;
                _sourceRelative[i] = false;
                ApplySourcePosition(i);
            }
            return true;
        }
        return UpdateParked97f13(tag, gain, pitch, position); // build97-fix13: owners keep driving a released loop
    }

    /// <summary>One live OpenAL voice as the acceptance/debug code sees it.</summary>
    public readonly record struct VoiceSnapshot(int Channel, string? Tag,
        VoiceClass Class, int State, float Gain, float Pitch, bool Looping,
        float SecOffset)
    {
        public bool IsLive => State == (int)ALSourceState.Playing ||
            State == (int)ALSourceState.Paused;
        public bool IsPlaying => State == (int)ALSourceState.Playing;
    }

    /// <summary>Every live (playing/paused) voice with its real OpenAL gain, pitch, looping
    /// flag and playback offset. The audio-route acceptance reads this to prove a class is
    /// not merely "started" but actually audible (nonzero gain) on a normal session.</summary>
    public IReadOnlyList<VoiceSnapshot> LiveVoices()
    {
        if (!Enabled)
            return Array.Empty<VoiceSnapshot>();
        var voices = new List<VoiceSnapshot>();
        for (int i = 0; i < _sources.Length; i++)
        {
            int source = _sources[i];
            int state = AL.GetSource(source, ALGetSourcei.SourceState);
            if (state != (int)ALSourceState.Playing &&
                state != (int)ALSourceState.Paused)
                continue;
            AL.GetSource(source, ALSourcef.Gain, out float gain);
            AL.GetSource(source, ALSourcef.Pitch, out float pitch);
            bool looping = AL.GetSource(source, ALSourceb.Looping);
            AL.GetSource(source, ALSourcef.SecOffset, out float sec);
            voices.Add(new VoiceSnapshot(i, _sourceTag[i], _sourceClass[i], state,
                gain, pitch, looping, sec));
        }
        return voices;
    }

    /// <summary>Number of source slots neither playing nor paused (acceptance: a normal
    /// session must always leave headroom so a critical one-shot cannot be refused).</summary>
    public int FreeVoices()
    {
        if (!Enabled)
            return 0;
        int free = 0;
        for (int i = 0; i < _sources.Length; i++)
        {
            int state = AL.GetSource(_sources[i], ALGetSourcei.SourceState);
            if (state != (int)ALSourceState.Playing &&
                state != (int)ALSourceState.Paused)
                free++;
        }
        return free;
    }

    /// <summary>Active source dump for diagnostics (channel:class:tag:state:gain:loop).</summary>
    public string VoiceDump()
    {
        if (!Enabled)
            return "(disabled)";
        var parts = new List<string>();
        foreach (VoiceSnapshot v in LiveVoices())
            parts.Add($"{v.Channel}:{v.Class}:{v.Tag ?? "-"}:" +
                $"{(v.State == (int)ALSourceState.Paused ? "P" : "R")}" +
                $":g{v.Gain:F2}:l{(v.Looping ? 1 : 0)}:s{v.SecOffset:F2}");
        return string.Join(" ", parts);
    }

    /// <summary>Live voice counts per class (acceptance + diagnostics).</summary>
    public int CountVoices(VoiceClass? voiceClass = null)
    {
        if (!Enabled)
            return 0;
        int count = 0;
        for (int i = 0; i < _sources.Length; i++)
        {
            int state = AL.GetSource(_sources[i], ALGetSourcei.SourceState);
            if (state != (int)ALSourceState.Playing &&
                state != (int)ALSourceState.Paused)
                continue;
            if (voiceClass is null || _sourceClass[i] == voiceClass)
                count++;
        }
        return count;
    }

    private AudioClip? GetClip(string id, string file)
    {
        if (_clips.TryGetValue(id, out AudioClip? cached))
            return cached;
        string path = Path.Combine(_root, file);
        _preparedWaves98.TryGetValue(id, out byte[]? installed);
        if (installed is null && !File.Exists(path))
        {
            Stub(id, $"file missing: {file}");
            return null;
        }
        try
        {
            (byte[] data, ALFormat format, int rate, int channels,
                int bits)? wav = DecodeWav(installed ?? File.ReadAllBytes(path));
            if (wav is null)
            {
                Stub(id, $"not a playable PCM wav: {file}");
                return null;
            }
            int buffer = AL.GenBuffers(1)[0];
            AL.BufferData(buffer, wav.Value.format, wav.Value.data,
                wav.Value.rate);
            _buffers.Add(buffer);
            int frameBytes = wav.Value.channels * (wav.Value.bits / 8);
            float seconds = frameBytes > 0
                ? wav.Value.data.Length / (float)frameBytes /
                  Math.Max(1, wav.Value.rate)
                : 0f;
            var clip = new AudioClip(buffer,
                _gains.TryGetValue(id, out float g) ? g : 0.8f, seconds,
                MeasurePeak(wav.Value.data, wav.Value.format));
            _clips[id] = clip;
            return clip;
        }
        catch (Exception e)
        {
            Stub(id, $"decode failed: {e.GetType().Name}");
            return null;
        }
    }

    /// <summary>Format probe for a source WAV without touching OpenAL (the
    /// acceptance run uses it to prove non-16-bit/22050 clips decode).</summary>
    public static (int Rate, int Channels, int Bits, float Seconds)?
        ProbeWav(string path)
    {
        try
        {
            var wav = DecodeWav(File.ReadAllBytes(path));
            if (wav is null)
                return null;
            int rate = wav.Value.rate;
            int channels = wav.Value.channels;
            int bits = wav.Value.bits;
            int frameBytes = channels * (bits / 8);
            float seconds = frameBytes > 0
                ? wav.Value.data.Length / (float)frameBytes /
                  Math.Max(1, rate) : 0f;
            return (rate, channels, bits, seconds);
        }
        catch
        {
            return null;
        }
    }

    /// <summary>Minimal RIFF/WAVE PCM decoder (8/16/24-bit, mono/stereo).</summary>
    private static readonly Guid PcmSubformat98 = new("00000001-0000-0010-8000-00aa00389b71");

    private static (byte[] data, ALFormat format, int rate, int channels,
        int bits)? DecodeWav(byte[] wav)
    {
        if (wav.Length < 44 || wav[0] != 'R' || wav[1] != 'I' ||
            wav[2] != 'F' || wav[3] != 'F' ||
            wav[8] != 'W' || wav[9] != 'A' || wav[10] != 'V' ||
            wav[11] != 'E')
            return null;
        int channels = 0, rate = 0, bits = 0, format = 0;
        byte[]? data = null;
        int pos = 12;
        while (pos + 8 <= wav.Length)
        {
            string id = Encoding.ASCII.GetString(wav, pos, 4);
            int size = BitConverter.ToInt32(wav, pos + 4);
            int available = wav.Length - pos - 8;
            if (size < 0 || size > available)
            {
                if (id is "fmt " or "data") return null;
                // A packaged bell has valid PCM followed by truncated LIST metadata.
                break;
            }
            if (id == "fmt " && size >= 16)
            {
                format = BitConverter.ToUInt16(wav, pos + 8);
                channels = BitConverter.ToInt16(wav, pos + 10);
                rate = BitConverter.ToInt32(wav, pos + 12);
                bits = BitConverter.ToInt16(wav, pos + 22);
                if (format == 0xFFFE && size >= 40 && BitConverter.ToUInt16(wav, pos + 24) >= 22 &&
                    new Guid(wav.AsSpan(pos + 32,16)) == PcmSubformat98)
                    format = 1;
            }
            else if (id == "data")
            {
                data = new byte[size];
                Buffer.BlockCopy(wav, pos + 8, data, 0, size);
            }
            pos += 8 + size + (size & 1);
        }
        if (data is null || channels is < 1 or > 2 || format != 1 || rate <= 0 ||
            bits is not (8 or 16 or 24)) return null;
        int frameBytes = channels * (bits / 8);
        if (data.Length == 0 || data.Length % frameBytes != 0) return null;
        if (bits == 24)
        {
            data = Convert24To16(data, channels);
            bits = 16;
        }
        ALFormat? al = (channels, bits) switch
        {
            (1, 8) => ALFormat.Mono8,
            (1, 16) => ALFormat.Mono16,
            (2, 8) => ALFormat.Stereo8,
            (2, 16) => ALFormat.Stereo16,
            _ => null,
        };
        return al is null ? null
            : (data, al.Value, rate, channels, bits);
    }

    private static byte[] Convert24To16(byte[] data, int channels)
    {
        int frames = data.Length / (3 * channels);
        var outData = new byte[frames * channels * 2];
        int src = 0, dst = 0;
        for (int i = 0; i < frames * channels; i++)
        {
            int v = data[src] | (data[src + 1] << 8) | (data[src + 2] << 16);
            if ((v & 0x800000) != 0)
                v |= unchecked((int)0xFF000000);
            short s = (short)(v >> 8);
            outData[dst] = (byte)s;
            outData[dst + 1] = (byte)(s >> 8);
            src += 3;
            dst += 2;
        }
        return outData;
    }

    /// <summary>AUDIO-FIX-1A: decoded peak amplitude (linear, 0..1) of the PCM that
    /// OpenAL will mix. Used only by the output limiter's conservative bound.</summary>
    private static float MeasurePeak(byte[] data, ALFormat format)
    {
        float peak=0f;
        switch(format)
        {
            case ALFormat.Mono8:
            case ALFormat.Stereo8:
                for(int i=0;i<data.Length;i++)
                    peak=MathF.Max(peak,MathF.Abs((data[i]-128)/128f));
                break;
            case ALFormat.Mono16:
            case ALFormat.Stereo16:
                for(int i=0;i+1<data.Length;i+=2)
                {
                    short sample=(short)(data[i]|(data[i+1]<<8));
                    peak=MathF.Max(peak,MathF.Abs(sample/32768f));
                }
                break;
        }
        return Math.Clamp(peak,0f,1f);
    }

    private sealed record AudioClip(int Buffer, float Gain, float Seconds,
        float Peak,string? PcmSha256=null);

    /// <summary>One provenance-backed locomotive horn (report 72 A01).</summary>
    public sealed record HornSpec(string Id, string? Start, string? Loop,
        string? End, float Gain, string Semantics, bool Fallback,
        string? FallbackReason, string HornsoundKuid, string? SourceEntry,
        float ReleaseCrossfadeSeconds = 0f,string? NativePlayback=null)
    {
        public bool NativeQueued => NativePlayback=="two-part";
        internal bool NativeThreePart => NativePlayback=="three-part";
        // Compatibility for old content packages without the versioned policy.
        // The shipped original profiles use the proved single-source queue.
        public bool NativeLayered => NativePlayback is null && Start is not null && Loop is not null;
    }

    public readonly record struct HornEvent(double Time, string Action,
        string Id, string HornsoundKuid, string Semantics, bool Fallback,
        string InstanceKey);

    private sealed class ActiveHorn
    {
        public required string HornId;
        public required HornSpec Spec;
        public string Phase = "start";
        public double Next;
        public bool Blast;
        public double BlastEnd;
        public double EarliestRelease;
        public bool ReleaseRequested;
        public double ReleaseStarted;
        /// <summary>Fade duration of the active release (decoded 700 ms for every looped
        /// hornsound); 0 outside a release.</summary>
        public float ReleaseFadeSeconds;
        public readonly List<(int Channel,float Gain)> FadingSources = new();
        public ClassicHornRamp98? ClassicHorn;
        public Vector3? Position;
        public float Gain = 1f;
        public string Consist = "";
    }

    public void Dispose()
    {
        _completionWatches.Clear();
        PlaybackGeneration++;
        Enabled = false;
        _activeHorns.Clear();
        _hornPaused = true;
        _hornReleaseAliases.Clear();
        try
        {
            if (_sources.Length > 0)
            {
                AL.SourceStop(_sources);
                AL.DeleteSources(_sources);
                _sources = Array.Empty<int>();
            }
            if (_buffers.Count > 0)
            {
                AL.DeleteBuffers(_buffers.ToArray());
                _buffers.Clear();
            }
            if (_context != ALContext.Null)
            {
                if (ALC.GetCurrentContext() == _context) ALC.MakeContextCurrent(ALContext.Null);
                ALC.DestroyContext(_context);
                _context = ALContext.Null;
            }
            if (_device != ALDevice.Null)
            {
                ALC.CloseDevice(_device);
                _device = ALDevice.Null;
            }
        }
        catch { /* shutdown must never throw */ }
    }
}
