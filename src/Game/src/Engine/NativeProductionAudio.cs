using OpenTK.Mathematics;
using OpenTK.Audio.OpenAL;

namespace TrainzLab.Engine;

/// <summary>The audio event classes whose ownership the D4 contract splits between the
/// native world and the legacy <see cref="TrainAudioSystem"/>/<see cref="VehicleWheelAudio"/>
/// schedulers. A class is listed here only when it can genuinely be owned twice; the
/// window sets <see cref="TrainAudioSystem.Suppressed"/> from
/// <see cref="NativeAudioOwnership.LegacySuppressed"/> so the two schedulers never run the
/// same event class in one frame.</summary>
[Flags]
public enum NativeAudioClasses
{
    None = 0,
    /// <summary>Steady/ramp engine bed (<c>eng_&lt;set&gt;_idle_n/up/down/start/stop</c>).</summary>
    EngineTransitions = 1 << 0,
    /// <summary>Recovered between-wheel rolling loop (<c>fx_in_between_wheel</c>).</summary>
    Rolling = 1 << 1,
    /// <summary>Speed-band clatter loops (<c>fx_wheel_clang_slow[_med]</c>).</summary>
    Clatter = 1 << 2,
    /// <summary>Rotating rail-joint impacts (<c>fx_wheel_clang1..4</c>).</summary>
    Joints = 1 << 3,
    /// <summary>Points/junction one-shots (<c>fx_points1..6</c>).</summary>
    Points = 1 << 4,
    /// <summary>Coupler-slack one-shots (<c>fx_slack0..2</c>).</summary>
    CouplingSlack = 1 << 5,
    /// <summary>Air-brake and wheel-slip events.</summary>
    BrakeSlip = 1 << 6,
    /// <summary>Flange squeal (<c>fx_flange_squeal</c>).</summary>
    Flange = 1 << 7,
}

/// <summary>The real audio host the normal session binds its ONE native audio seam to.
/// It is the window's own <see cref="AudioEngine"/> (OpenAL voice host + horn_mapping +
/// engine/announcement ids); the seam never creates a second backend.</summary>
public sealed record NativeAudioHost
{
    /// <summary>The window's real AudioEngine instance (the same one legacy audio uses).</summary>
    public required AudioEngine Engine { get; init; }
    /// <summary>The per-car HornSoundSpec kuid join: the car's own traincar kuid through
    /// horn_mapping (<c>traincar_horn</c>), then the consist's locomotive mapping.</summary>
    public required Func<TrainVehicle,string?> ResolveHorn { get; init; }
    /// <summary>The car's live render position (the listener space AudioEngine uses).</summary>
    public required Func<TrainVehicle,Vector3> CarPosition { get; init; }
    /// <summary>Actual scene body frame for source-local attachments; absent
    /// legacy fixture hosts cannot invent a locomotive-centre substitute.</summary>
    public Func<TrainVehicle,Matrix4>? CarBodyFrame {get;init;}
    /// <summary>Clear the manager+0x193 horn/loco pulse (the link's +0xf3 byte) when the
    /// native horn stop runs (0x5297e8).</summary>
    public required Action<Train> ClearHornPulse { get; init; }
}

/// <summary>One named audio report (content gap, ownership decision or played event).
/// The report log is the observable evidence the contract requires; an unsupported content
/// branch is recorded here with its filename and car, never silently dropped.</summary>
public readonly record struct NativeAudioReport(double Time,string Kind,string Car,
    string Detail)
{
    public override string ToString()
        => $"{Time:F3} {Kind} car={Car} {Detail}";
}

/// <summary>The single-owner table for the installed native world (D4 sec. 2/3).
///
/// The engine bed stays with the legacy <see cref="TrainAudioSystem"/> because the base
/// content ships no <c>engine_loop.wav</c>; the native engine-loop delegate reports that
/// absence by name and creates no voice (no substitution, no universal loop). The six
/// genuinely duplicated classes (rolling, clatter, joints, points, coupling slack) are
/// native-owned while the native world runs and are suppressed in the legacy scheduler.
/// Points and the junction bump use the decoded per-bogie TrackStretch gate
/// (0x54D8C4/0x54E7F4); rail joints keep the recovered four-variant wheel-clang sequence.
/// Brake/slip/flange retain their existing owners.</summary>
public sealed record NativeAudioOwnership
{
    public string EngineTransitions { get; init; } =
        "legacy TrainAudioSystem (eng_<set>_idle_n/up/down/start/stop); AudioEngine remains the voice host";
    public string EngineNativeLoop { get; init; } =
        "native seam: engine_loop.wav unsupported on base content -> named report, NO voice";
    public string Horn { get; init; } =
        "native seam (SecondPost step 11, 0x53f088/0x5297e8) -> the same AudioEngine horn:player instance";
    public string Slack { get; init; } =
        "native seam (SecondPost step 16, 0x53e10c gate/cooldown/variant) -> AudioEngine " +
        "fx_slack0..2, ref 25, backend max 10000, gain 0.3, natural sample pitch; the couple/uncouple command publishes its " +
        "per-member gap-sign transition into the same step-16 handler, and the legacy 0,1,2 " +
        "UpdateCoupling rotation is suppressed (never a source of coupling audio); asset " +
        "coupling_1.wav belongs to the hoppers' separate asset SoundScript owner, never substituted for physics slack";
    public string Track { get; init; } =
        "native manager row (0x57e894 buckets) -> wheel loop + slow/medium clatter + wheel-clang1..4 " +
        "on every 5/7.5/15/17.5 m bucket transition: exactly 4 one-shots per 17.5 m PER BOGIE " +
        "(up to 8 per car), ref 30 / max 400 / gain 0.35 / priority 3 / no pitch below 40 km/h. " +
        "The junction/frog bump and points clips are a separate per-bogie TrackStretch event";
    public string Points { get; init; } =
        "native seam NativeJunctionAudioOwner (decoded 0x54d8c4/0x54e7f4): a per-bogie " +
        "TrackStretch transition through a junction with complexity > 1 at 10 <= km/h < 40 " +
        "resolves sounds/junction/wheels_over_points_N.wav with " +
        "N = 1 + clamp(int((kmh-10)/5),0,5), ref 25 / max 210 / priority 5 / gain oBogey+0x2AC " +
        "/ no pitch, one one-shot per bogie per transition; below 10 km/h it is silent. The " +
        "legacy TrainAudioSystem.UpdatePoints NextJunctionDistance heuristic is suppressed " +
        "under native ownership because it is not the decoded trigger";
    public string JunctionBump { get; init; } =
        "native seam NativeJunctionAudioOwner (decoded 0x54d8c4/0x54e7f4): a per-bogie " +
        "TrackStretch transition through a junction with complexity > 1 at km/h >= 40 resolves " +
        "sounds/junction/bump.wav, ref 40 / max 210 / priority 5 / gain oBogey+0x2AC / no pitch, " +
        "one one-shot per bogie per transition. It is not a train-front vertex crossing and is " +
        "never used for the ordinary rail-joint bucket sequence";
    public string Announcements { get; init; } =
        "native announcement machine (PB15 folder only); diesel sets report unsupported, no substitution";
    public string Steam { get; init; } =
        "native steam path (PB15 folder only); steam_loop_med.wav absent";
    public string BrakeSlipFlange { get; init; } =
        "legacy TrainAudioSystem / VehicleWheelAudio (native 0x53cb54/0x540e30/0x5299e8 not ported)";
    public string CrossingBell { get; init; } =
        "route crossing asset clip crossing_bell_1.wav (sha256 2bb501ef..., kuids -1:3577 and " +
        "-1:101266) is bound through the manifest route.crossing map and is played by the " +
        "window crossing owner while a crossing is closed; there is no decoded native audio " +
        "key and the trigger is script/route-side";
    /// <summary>Legacy event classes this seam owns; the legacy scheduler must skip them.</summary>
    public NativeAudioClasses LegacySuppressed { get; init; } =
        NativeAudioClasses.Rolling|NativeAudioClasses.Clatter|NativeAudioClasses.Joints|
        NativeAudioClasses.Points|NativeAudioClasses.CouplingSlack;
    /// <summary>The window's H input is routed through the seam (the seam is the only
    /// caller of AudioEngine.StartHorn/ReleaseHorn for the player instance).</summary>
    public bool HornInputIsNative { get; init; } = true;

    /// <summary>The owner table as named rows, for the receipt/scenario evidence.</summary>
    public IReadOnlyDictionary<string,string> Table => new Dictionary<string,string>(
        StringComparer.Ordinal)
    {
        ["engine-transitions"]=EngineTransitions,
        ["engine-native-loop"]=EngineNativeLoop,
        ["horn"]=Horn,
        ["slack"]=Slack,
        ["track-rolling-joints"]=Track,
        ["points"]=Points,
        ["junction-bump"]=JunctionBump,
        ["announcements"]=Announcements,
        ["steam"]=Steam,
        ["brake-slip-flange"]=BrakeSlipFlange,
        ["crossing-bell"]=CrossingBell,
    };
}

/// <summary>ONE production audio seam over the window's real AudioEngine (I5, D4 contract).
///
/// Construction: <see cref="Bind"/> is called once by
/// <see cref="NativeNormalSession.Start"/> and its <see cref="Seam"/> is passed to
/// <see cref="TrainSim.ComposeNativeWorld"/>; the same instance is exposed on the session so
/// the window can route its H input through it and consume the native manager row's
/// track-audio requests. It never creates a second audio backend.
///
/// Ownership: the delegate set implements D4 sec. 3 - horn start/stop through the existing
/// AudioEngine horn instance, the engine-loop key as a named unsupported branch with no
/// voice, announcement/steam through the PB15 folder keys, slack one-shots with the decoded
/// ref 25 / gain 0.3, natural sample pitch. Track rolling/joint playback consumes the real 0x57e894 banded
/// requests in <see cref="AfterNativeFrame"/>.
///
/// Reporting: every unsupported branch and every played event is appended to
/// <see cref="Reports"/> with its filename and car. The engine-loop report is emitted exactly
/// once per powered car at bind time (and never creates a voice).</summary>
public sealed class NativeProductionAudio : IDisposable
{
    public const string HornInstance = "horn:player";
    public const string EngineLoopKey = "engine_loop.wav";
    public const uint EngineSampleRate = 22050;
    public const float EngineReferenceDistance = 50f;
    public const float SlackReferenceDistance = 25f;
    // The backend ignores the second distance-setter argument (200); 0x18bb58
    // publishes the shared 10000 m AL_MAX_DISTANCE, as in distance-oracle.json.
    public const float SlackMaximumDistance = 10000f;
    // vtable +0x1c writes sound+0x3c, consumed by 0x18bb58 as AL_GAIN.
    // Sample frequency is the separate +0x34 setter -> AL_PITCH.
    public const float SlackPitch = 1f;
    public const float SlackGain = 0.3f;
    /// <summary>Upper bound on simultaneously sounding coupler-slack one-shots. The native
    /// 0x53e10c gap trigger fires per member car, and a coupling settle at scene load can
    /// raise it for every car of every train in one frame; unbounded per-car Critical
    /// voices exhausted the 32-source pool and refused every other class (P0-audio).
    /// This is the port's explicit voice budget, not a recovered native concurrency limit.
    /// Admitted one-shots finish; an excess trigger is reported instead of cutting a tail.</summary>
    public const int MaxSlackVoices = 8;
    /// <summary>Shared-pool reserve the slack budget may never consume: a settle burst
    /// keeps at least half of the 32 channels free so the horn, engine, track and
    /// driving classes still reach the device (H native-audio-device contract). This is
    /// an additional bound on top of <see cref="MaxSlackVoices"/>, not a replacement.</summary>
    public const int SlackHeadroomReserve = AudioEngine.MaxChannels / 2;
    /// <summary>Historical name: native vtable +0x1c sets gain, not sample pitch.</summary>
    public const float AnnouncementPitch = 0.5f;
    public const int AnnouncementFadeInMs = 2000;
    public const int TrackRetireFrames = 120;
    private const float TrackSubVoiceGain = 0.4f;
    private const float TrackReferenceDistance = 40f;
    private const int TrackJointDistance = 30;
    /// <summary>First member of the recovered four-variant rail-joint sequence.</summary>
    public const string JointImpactClip = "fx_wheel_clang1";
    /// <summary>The shipped junction/frog one-shot (<c>sounds/junction/bump.wav</c>, 0.660 s,
    /// sha256 8b8ff4c8...). Its decoded native consumers are 0x54d8c4/0x54e7f4; this seam
    /// plays it only for a per-bogie TrackStretch transition through a junction with
    /// complexity &gt; 1 at &gt;= 40 km/h, never for a rail-joint bucket.</summary>
    public const string JunctionBumpClip = "fx_junction_bump";
    /// <summary>The shipped switch/points family
    /// (<c>sounds/junction/wheels_over_points_1..6.wav</c>). The same decoded consumers
    /// resolve one variant at 10..&lt;40 km/h; below 10 km/h they resolve no sample.</summary>
    public static readonly string[] PointsClipIds =
        ["fx_points1","fx_points2","fx_points3","fx_points4","fx_points5","fx_points6"];
    /// <summary>Executed junction voice spatial contract: points ref 25 / max 210,
    /// bump ref 40 / max 210, priority 5, per-bogie gain oBogey+0x2AC, no pitch call.</summary>
    public const float PointsReferenceDistance = 25f;
    public const float JunctionBumpReferenceDistance = 40f;
    public const float JunctionMaximumDistance = 210f;
    public const int JunctionPriority = 5;
    /// <summary>No native rolloff slot is decoded for these one-shots; the backend's
    /// inverse-distance-clamped default is used.</summary>
    public const float JunctionRolloff = 1f;
    /// <summary>The authored route track-sound layer (<c>TrackSoundSpec -3:10194</c>,
    /// extracted as <c>fx_tracksound_idle</c>). Legacy rolling values: gain
    /// <c>min(1,speed/8)*0.45</c> times the clip's authored manifest gain, pitch
    /// <c>clamp(0.75+speed/25,0.75,1.8)</c>, ref 40 / max 900 / rolloff 1.1.</summary>
    public const string TrackSoundClip = "fx_tracksound_idle";
    public const float TrackSoundGainScale = 0.45f;
    public const float TrackSoundReferenceDistance = 40f;
    public const float TrackSoundMaximumDistance = 900f;
    public const float TrackSoundRolloff = 1.1f;
    /// <summary>The exact shipped coupling clips (Data.ja <c>sounds/slack/slack0/1/2.wav</c>,
    /// sha256 243d0707...dca4 / 8cf520a3...49d6c / 209c17dd...3f44e4). No other base content
    /// key exists for the physics couple/uncouple event, so no other clip may be substituted.</summary>
    public static readonly string[] SlackClipIds = ["fx_slack0","fx_slack1","fx_slack2"];
    /// <summary>The two shipped DB Erz IIId hopper traincar assets whose base config carries
    /// <c>soundscript { door_close { trigger "door_close"; sound "coupling_1.wav" } }</c>.
    /// VehicleSoundScriptSystem registers these source recordings under asset-scoped
    /// identities and consumes model type0 events in the normal window. Headless seam
    /// hosts without that physical owner retain an explicit unbound report.</summary>
    public static readonly string[] HopperSoundScriptAssets = ["-1:101254","-1:101032"];
    public const string HopperCouplingClip = "coupling_1.wav";
    public const string HopperCouplingTrigger = "door_close";

    private readonly NativeAudioHost _host;
    private readonly TrainSim _world;
    private readonly List<NativeAudioReport> _reports = [];
    private readonly HashSet<string> _engineLoopReported = new(StringComparer.Ordinal);
    private readonly HashSet<string> _announcementReported = new(StringComparer.Ordinal);
    private readonly HashSet<string> _steamReported = new(StringComparer.Ordinal);
    private readonly HashSet<string> _contentReported = new(StringComparer.Ordinal);
    private readonly HashSet<string> _soundScriptReported = new(StringComparer.Ordinal);
    private readonly HashSet<string> _assetClankReported = new(StringComparer.Ordinal);
    private readonly List<int> _slackVariants = [];
    private readonly List<string> _slackClipOrder = [];
    private long _slackSequence;
    public string? LastSlackVoiceTag(Train train) => _slackVoiceOrder.LastOrDefault(tag=>tag.StartsWith("native:"+train.ConsistIndex+":slack:",StringComparison.Ordinal));
    private readonly Dictionary<object,int> _trackConsumed =
        new(ReferenceEqualityComparer.Instance);
    private readonly List<(object Owner,string Prefix,string Name,int LastFrame)> _trackVoices = [];
    /// <summary>Per-bogie TrackStretch junction/frog producer for the decoded
    /// 0x54d8c4/0x54e7f4 one-shots (bump and wheels_over_points).</summary>
    private readonly NativeJunctionAudioOwner _junctionAudio;
    private readonly List<NativeJunctionPass> _junctionPasses = [];
    private long _junctionSequence;
    private readonly List<string> _junctionVoiceOrder = [];
    private sealed class TrackPlayback
    {
        public bool Rolling,Slow,Medium;
        public float SlowGain=.4f,MediumGain=.4f;
        /// <summary>The authored route TrackSoundSpec loop, layered under the native
        /// between-wheel loop while the native Rolling class is suppressed.</summary>
        public bool TrackSound;
    }
    private readonly Dictionary<object,TrackPlayback> _trackPlayback = new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<TrainVehicle,string> _announcementTags =
        new(ReferenceEqualityComparer.Instance);
    private readonly Dictionary<(TrainVehicle,string),string> _steamTags = [];
    // A source slot is only a reference to a playing voice. Clearing the
    // piston slot does not stop its one-shot; several strokes can overlap.
    private readonly Dictionary<string,TrainVehicle> _steamVoices83 = [];
    private long _steamVoiceSerial83;
    private readonly List<TrainVehicle> _poweredCars = [];
    /// <summary>Currently sounding slack one-shot tags, oldest first. Bounded by
    /// <see cref="MaxSlackVoices"/> without replacing admitted tails: the native gap
    /// trigger fires per member car and a scene-load coupling settle can raise it for every
    /// car at once, which previously exhausted the shared 32-voice pool.</summary>
    private readonly List<string> _slackVoiceOrder = [];
    private readonly Dictionary<TrainVehicle,string> _hornCars=new(ReferenceEqualityComparer.Instance);
    private readonly List<(string Key,TrainVehicle Car)> _hornReleaseCars=[];
    private int _hornPulsesCleared;
    private long _frame;
    private bool _disposed;
    private Func<TrainVehicle,string,bool>? _assetSoundScriptHandler;
    internal void SetAssetSoundScriptHandler(Func<TrainVehicle,string,bool>? handler)
    {
        _assetSoundScriptHandler=handler;
        if(handler is not null)Report("soundscript-owner-bound","(session)",
            "Original per-car groups consume typed model type0 and canonical compiled asset triggers; physics coupling remains separate.");
    }

    public NativeAudioSeam Seam { get; }
    public NativeAudioOwnership Ownership { get; } = new();
    public TrainSim World => _world;

    /// <summary>The seam is bound to the real AudioEngine and installed in the native world.</summary>
    public bool IsBound => !_disposed;

    /// <summary>Every named report/event, in order (content gaps and played events).</summary>
    public IReadOnlyList<NativeAudioReport> Reports => _reports;

    /// <summary>One <c>engine-loop-missing</c> report per powered car (contract sec. 5).</summary>
    public IReadOnlyList<NativeAudioReport> EngineLoopReports =>
        _reports.Where(r => r.Kind == "engine-loop-missing").ToArray();

    /// <summary>Powered cars on this session (the contract's report denominator).</summary>
    public int PoweredCars => _poweredCars.Count;

    /// <summary>Native engine-loop voices created. Must be 0 on base content.</summary>
    public int EngineVoices { get; private set; }
    public int HornStarts { get; private set; }
    public int HornStops { get; private set; }
    public int HornPulseClears => _hornPulsesCleared;
    public int SlackPlays { get; private set; }
    public int SlackMissingClips { get; private set; }
    /// <summary>The exact clip ids played for coupler-slack events, in event order. Every
    /// entry is one of <see cref="SlackClipIds"/>; the acceptance asserts the sequence so a
    /// rotation (0,1,2,...) cannot masquerade as the engine-RNG variant.</summary>
    public IReadOnlyList<string> SlackClipOrder => _slackClipOrder;
    /// <summary>The engine-RNG variants actually played, in event order (each in [0,3)).</summary>
    public IReadOnlyList<int> SlackVariants => _slackVariants;
    /// <summary>The clip id of the most recent coupler-slack play.</summary>
    public string? LastSlackClipId =>
        _slackClipOrder.Count == 0 ? null : _slackClipOrder[^1];
    /// <summary>Sounds the decoded 0x53e10c clip family is the only coupler audio source;
    /// a vehicle asset's own <c>coupling_1.wav</c> soundscript is never substituted.</summary>
    public bool HasAssetCouplingSound => _host.Engine.HasSound(HopperCouplingClip);
    /// <summary>Historical replacement counter; admitted slack tails are now preserved.</summary>
    public int SlackVoicesRetired { get; private set; }
    /// <summary>Live slack one-shot voices held by the seam (bounded by MaxSlackVoices).</summary>
    public int SlackVoices => _slackVoiceOrder.Count;
    public int TrackRequests { get; private set; }
    public int TrackRollingStarts { get; private set; }
    /// <summary>The authored route TrackSoundSpec loop starts under native ownership.</summary>
    public int TrackSoundLayerStarts { get; private set; }
    public int TrackJointPlays { get; private set; }
    /// <summary>&gt;=40 km/h junction/frog bump plays (the decoded 0x54d8c4/0x54e7f4 bump
    /// branch). Ordinary rail joints leave it zero, and a joint never plays the bump clip.</summary>
    public int TrackJointBumpPlays { get; private set; }
    /// <summary>10..&lt;40 km/h switch/points plays (the same decoded consumers' points
    /// branch). Never incremented by an ordinary rail-joint bucket.</summary>
    public int TrackPointsPlays { get; private set; }
    /// <summary>Bump voices actually started (a headless run produces the event, reports it,
    /// and creates no voice).</summary>
    public int JunctionBumpVoices { get; private set; }
    /// <summary>Points voices actually started.</summary>
    public int JunctionPointsVoices { get; private set; }
    /// <summary>Junction transitions in the executed silent band (&lt;10 km/h).</summary>
    public int JunctionSilentPasses => _junctionAudio.SilentTransitions;
    /// <summary>The named junction passage of the last transition (including the silent
    /// band), or null before the first transition.</summary>
    public NativeJunctionPass? LastJunctionPass => _junctionAudio.LastPass;
    /// <summary>All decoded junction transitions observed by the owner (diagnostic).</summary>
    public int JunctionTransitions => _junctionAudio.Transitions;
    /// <summary>Transitions that selected a clip (10 km/h and above).</summary>
    public int JunctionPasses => _junctionAudio.Passes;
    /// <summary>The real per-bogie producer, exposed for acceptance fixtures.</summary>
    public NativeJunctionAudioOwner JunctionOwner => _junctionAudio;
    /// <summary>The clip id bound to the last joint impact (acceptance fixture).</summary>
    public string JointClipId { get; private set; } = JointImpactClip;
    /// <summary>The clip id bound to the last junction/frog/points pass. Historical name kept
    /// for existing callers; it is no longer always the bump.</summary>
    public string? JunctionBumpClipId { get; private set; }
    public string? LastJunctionClipId => JunctionBumpClipId;
    public string? LastJunctionBumpVoiceTag { get; private set; }
    public string? LastJunctionVoiceTag { get; private set; }
    public string? LastJointVoiceTag { get; private set; }
    public int TrackMemberUnresolved { get; private set; }
    public int AnnouncementStarts { get; private set; }
    public int SteamStarts { get; private set; }
    public IReadOnlyList<string> SteamPlayingTags83=>_steamVoices83.Keys.Where(_host.Engine.IsPlaying).ToArray();
    /// <summary>True while the seam holds the one player horn instance.</summary>
    public bool HornSounding => _hornCars.Count!=0;

    private NativeProductionAudio(NativeAudioHost host,TrainSim world)
    {
        _host = host;
        _world = world;
        _junctionAudio = new NativeJunctionAudioOwner(world.Network);
        Seam = new NativeAudioSeam
        {
            ResolveHorn = (_,car) => _host.ResolveHorn(car),
            StartHorn = (id,car) => StartHornVoice(id,car),
            StopHorn = car => StopHornVoice(car),
            ClearHornPulse = ClearHornPulse,
            ResolveAnnouncement = ResolveAnnouncement,
            StartAnnouncement = StartAnnouncement,
            StopAnnouncement = StopAnnouncement,
            ResolveEngineLoop = ResolveEngineLoop,
            StartEngineLoop = (clip,car,rate,pitch) =>
                RefuseEngineLoopVoice("create",car,clip,rate,pitch),
            UpdateEngineLoop = (car,rate,pitch) =>
                RefuseEngineLoopVoice("update",car,EngineLoopKey,rate,pitch),
            ReleaseEngineLoop = car =>
                RefuseEngineLoopVoice("release",car,EngineLoopKey,0,0),
            ResolveSteamClip = ResolveSteamClip,
            SteamClipExists = SteamClipExists,
            RepairMissingSteamMediumFallback = true,
            StartSteamVoice = StartSteamVoice,
            StartNumberedSteamVoice98 = StartSteamVoiceCore,
            SetSteamRate = SetSteamRate,
            SetSteamPitch = SetSteamPitch,
            ReleaseSteamVoice = ReleaseSteamVoice,
            AudioDisabled=()=>!_host.Engine.Enabled,
            CreateSteamSafetyVoice=car=>_host.Engine.CreateSteamSafetyVoice(car,
                ()=>_host.CarBodyFrame?.Invoke(car)??throw new InvalidOperationException(
                    "The actual Scene body-frame owner is absent for Steam safety "+car.SourceKey),_world),
        };
    }

    /// <summary>Bind the one seam over the window's AudioEngine and emit the contract's
    /// content reports (engine_loop.wav per powered car, diesel announcements, med steam,
    /// junction bump, crossing bell).</summary>
    public static NativeProductionAudio Bind(NativeAudioHost host,TrainSim world)
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(world);
        var audio = new NativeProductionAudio(host,world);
        audio.ReportContent();
        return audio;
    }

    private void ReportContent()
    {
        foreach (Train train in _world.Trains)
            foreach (TrainVehicle car in train.Vehicles)
            {
                if (car.Spec?.Engine is not { } engine || !(engine.FuelMassKg > 0f))
                    continue;
                _poweredCars.Add(car);
                if (car.Spec.NumberedSteamAudio98 is { } steam)
                    Report("steam-numbered-owner", car.SourceKey, steam.Provider + " loops=" + steam.Loops.Length);
                else if (!car.Spec.VerifiedNoEngineSoundSpec98 && !_host.Engine.HasPreparedEngineTransitions98(car.Spec.Traincar))
                    ReportEngineLoopMissing(car);
            }
        // The announcement/steam key table is PB15-only in the shipped base content.
        string[] sets = _world.Trains.SelectMany(t => t.Vehicles)
            .Where(c => c.Spec?.Engine is { FuelMassKg: > 0f })
            .Select(EngineTag).OfType<string>().Distinct(StringComparer.Ordinal).ToArray();
        string diesel = string.Join(",", sets.Where(s => s != "pb15" && s != PreparedHighlandC41Audio98.Tag));
        if (diesel.Length > 0)
        {
            ReportOnce("announcement-unsupported","(content set)",
                "loco_stationary_fast/med/slow.wav and piston_stroke4.wav exist only in the "+
                "PB15 folder; diesel set(s) "+diesel+" emit 0 announcement voices (no substitution)");
        }
        if (sets.Contains("pb15",StringComparer.Ordinal))
            ReportOnce("announcement-content","(content set)",
                "PB15 announcement keys resolved from the shipped folder "+
                "(eng_pb15_loco_stationary_fast/med/slow, eng_pb15_piston_stroke4)");
        ReportOnce("steam-med-missing","(content set)",
            "steam_loop_med.wav is absent from the base content; the 0x524a30 med probe stays "+
            "false and its non-med/fallback branch runs");
        ReportOnce("track-joint-content","(content set)",
            "original 0x57e894 execution: per-oBogey accumulator over |dt*speed| with "+
            "distance buckets 5/7.5/15/17.5 m and a rotating wheel-clang one-shot "+
            "(variants 1..4) on every bucket transition below 50 km/h: exactly 4 one-shots "+
            "per 17.5 m per bogie (up to 8 per car), at 11 km/h a 1.64/0.82/2.45/0.82 s "+
            "rhythm. The port keeps that cadence. The junction/frog bump and points clips "+
            "are a separate per-bogie TrackStretch event and are never played for a joint "+
            "bucket.");
        bool hasPoints = PointsClipIds.All(id => _host.Engine.HasSound(id));
        if (_host.Engine.HasSound(JunctionBumpClip) && hasPoints)
            ReportOnce("junction-bump-owner","(content set)",
                "decoded 0x54d8c4/0x54e7f4 event class: NativeJunctionAudioOwner observes a "+
                "per-oBogey TrackStretch transition joined by a junction with complexity > 1. "+
                ">=40 km/h resolves "+JunctionBumpClip+" (sounds/junction/bump.wav, 0.660 s, "+
                "ref 40 / max 210 / priority 5); 10..<40 km/h resolves "+
                "sounds/junction/wheels_over_points_1..6.wav by the 5 km/h band "+
                "(ref 25 / max 210 / priority 5); <10 km/h is silent. Both use the per-bogie "+
                "gain oBogey+0x2AC, set no pitch, and fire one one-shot per bogie per "+
                "transition; the cached stretch makes a repeat silent");
        else
            ReportOnce("junction-bump-missing","(content set)",
                "missing junction clip content: "+JunctionBumpClip+" present="+
                _host.Engine.HasSound(JunctionBumpClip)+", wheels_over_points_1..6 present="+
                hasPoints+"; a junction transition is reported with its event identity and "+
                "creates no substitute voice");
        ReportOnce("points-owner","(content set)",
            "sounds/junction/wheels_over_points_1..6.wav are produced by the same decoded "+
            "0x54d8c4/0x54e7f4 consumers as the bump: a per-bogie TrackStretch transition "+
            "through a junction with complexity > 1, only at 10 <= km/h < 40, with "+
            "N = 1 + clamp(int((kmh-10)/5),0,5), ref 25 / max 210 / priority 5 / gain "+
            "oBogey+0x2AC / no pitch, one per bogie per transition. Below 10 km/h the path is "+
            "silent. The legacy TrainAudioSystem.UpdatePoints NextJunctionDistance heuristic "+
            "is suppressed (not the decoded trigger)");
        string? crossingId = _host.Engine.ResolveCrossing("-1:3577") ??
            _host.Engine.Resolve("crossing_bell");
        if (crossingId is not null && _host.Engine.HasSound(crossingId))
        {
            ReportOnce("crossing-bell-bound","(content set)",
                "route crossing asset clip "+crossingId+" (crossing_bell_1.wav, sha256 "+
                "2bb501ef..., 2.604 s, 22050 Hz; kuids -1:3577 and -1:101266) is bound through "+
                "the manifest route.crossing map and played by the window crossing owner while "+
                "a crossing is closed; the trigger is script/route-side");
            // The oracle's complaint was that this row claimed there was no crossing clip.
            // Retain the name only for the thing that genuinely is absent: the decoded
            // native audio key (there is none) - the shipped content is bound and plays.
            ReportOnce("crossing-bell-missing","(content set)",
                "no decoded native crossing-bell audio key (the shipped route clip "+
                crossingId+" is bound and plays; kuids -1:3577/-1:101266; trigger is "+
                "script/route-side)");
        }
        else
        {
            ReportOnce("crossing-bell-unmapped","(content set)",
                "the route manifest has no crossing_bell mapping for -1:3577 and the fallback "+
                "crossing_bell id is not in the extracted manifest; the crossing owner keeps "+
                "its bell request ledger and reports this gap instead of inventing a clip");
            ReportOnce("crossing-bell-missing","(content set)",
                "no decoded native crossing-bell audio key and no mapped/extracted route "+
                "crossing clip for -1:3577; the crossing owner keeps its bell request ledger "+
                "instead of inventing a clip");
        }
        ReportOnce("horn-retrigger-dormant","(content set)",
            "0x53aefc horn re-trigger is not scheduled (captured +0xb20=0 and no recovered "+
            "caller); the horn loop is part of the start's horn_loop.wav enqueues");
        ReportOnce("track-sound-route-binding","(content set)",
            "fx_tracksound_idle is the route TrackSoundSpec asset (hash-F7/kuid _3 10194), "+
            "not resolved by the literal filename sounds/track/tracksound_idle.wav");
        ReportOnce("owner-table","(session)",
            "engine transitions="+Ownership.EngineTransitions+"; native loop="+
            Ownership.EngineNativeLoop+"; suppressed legacy classes="+
            Ownership.LegacySuppressed);
        ReportCouplerContent();
        Console.WriteLine(
            $"native-audio: seam bound - {_poweredCars.Count} powered cars, "+
            $"{EngineLoopReports.Count} engine-loop-missing reports, {EngineVoices} native "+
            $"engine voices, legacy suppressed {Ownership.LegacySuppressed}");
        DebugLog.Add(DebugSeverity.Info,"native-audio",
            $"seam bound: {_poweredCars.Count} powered cars, "+
            $"{EngineLoopReports.Count} engine-loop-missing reports, owner table installed");
    }

    /// <summary>The decoded literal key is engine_loop.wav; no base EngineSoundSpec folder
    /// supplies it (604 archive entries audited). The engine bed therefore stays with the
    /// legacy transition/idle scheduler and the native creator reports by name.</summary>
    private string? ResolveEngineLoop(TrainVehicle car)
    {
        ReportEngineLoopMissing(car);
        return null;
    }

    // ------------------------------------------------------- coupler content
    /// <summary>Name every coupler-audio content gap once, per asset/event, without creating
    /// a voice:
    ///  * the hopper <c>soundscript { door_close { trigger "door_close"; sound
    ///    "coupling_1.wav" } }</c> has no bound mesh-animation trigger owner and the clip is
    ///    not in the extracted manifest;
    ///  * an asset-specific coupling clank exists only for those hoppers (and is
    ///    byte-identical to fx_slack0), so every other vehicle's per-asset clank is
    ///    unsupported;
    ///  * air-hose release, buffer hit and breakage/repair have no shipped clip or decoded
    ///    audio key at all.
    /// The physics couple/uncouple sound is NOT taken from these rows: it stays the decoded
    /// 0x53e10c slack event with fx_slack0..2.</summary>
    private void ReportCouplerContent()
    {
        // The two shipped hopper assets exist in the base archives (Base.ja hash-0C/hash-23,
        // builtin android-1/mobile-2) but the port extracts no coupling_1.wav and binds no
        // PlaySoundScriptEvent trigger owner. Report the content by asset even when the
        // session does not use the asset, so the gap is visible in every run.
        foreach (string asset in HopperSoundScriptAssets)
        {
            ReportContentOnce("soundscript|"+asset,"soundscript-unsupported","asset "+asset,
                "soundscript { "+HopperCouplingTrigger+" { trigger \""+HopperCouplingTrigger+
                "\"; sound \""+HopperCouplingClip+"\" } } (sha256 243d0707...dca4, 22050 Hz "+
                "mono, 0.9419 s, byte-identical to fx_slack0): "+HopperCouplingClip+
                " is not in the extracted sound manifest, and no asset soundscript event "+
                "owner (PlaySoundScriptEvent / mesh-animation trigger producer) is bound; "+
                "0 voices, no substitution (the physics coupler event uses fx_slack0..2)");
        }
        // The hopper cars actually present in this session get a per-car row (asset + car).
        foreach (Train train in _world.Trains)
            foreach (TrainVehicle car in train.Vehicles)
            {
                string asset = car.Spec?.Traincar ?? "";
                if (!HopperSoundScriptAssets.Contains(asset, StringComparer.Ordinal)) continue;
                ReportContentOnce("soundscript|"+asset+"|"+car.SourceKey,
                    "soundscript-unsupported",car.SourceKey,
                    "asset "+asset+" trigger \""+HopperCouplingTrigger+"\" clip "+
                    HopperCouplingClip+": no bound soundscript trigger owner and no extracted "+
                    "clip; 0 voices for this event, no substitution");
            }
        // Every other vehicle asset: there is no coupling_1.wav, so an asset-specific clank
        // is a named content gap. One row per distinct traincar asset.
        foreach (Train train in _world.Trains)
            foreach (TrainVehicle car in train.Vehicles)
            {
                string asset = car.Spec?.Traincar ?? "";
                if (HopperSoundScriptAssets.Contains(asset, StringComparer.Ordinal)) continue;
                string key = "asset-clank|"+asset;
                if (!_assetClankReported.Add(key)) continue;
                Report("coupler-clank-unsupported",car.SourceKey,
                    "asset "+(asset.Length==0?"(unresolved)":asset)+" ships no coupling_1.wav "+
                    "soundscript and no other per-asset coupler clip exists in the 604-entry "+
                    "base audit; per-asset clank unsupported (the physics event still uses the "+
                    "decoded slack family fx_slack0..2; no horn/junction/door/wheel-clang "+
                    "substitution)");
            }
        ReportContentOnce("coupler-air-hose","coupler-air-hose-unsupported","(content)",
            "air-hose release / uncouple air: no shipped clip and no decoded audio key (the "+
            "only native coupling key family is sounds/slack/slack%d.wav); 0 voices, no "+
            "substitution");
        ReportContentOnce("coupler-buffer-hit","coupler-buffer-hit-unsupported","(content)",
            "buffer hit / coupler impact: no shipped clip and no decoded audio key; the "+
            "decoded gap-sign event fx_slack0..2 is the only coupler impact clip, and no "+
            "buffer clip is substituted");
        ReportContentOnce("coupler-breakage","coupler-breakage-repair-unsupported","(content)",
            "coupler breakage / repair: no shipped clip and no decoded audio key; the UI "+
            "\"Coupler breakage\" strings are text only, 0 voices, no substitution");
    }

    /// <summary>Use the bound physical-car source owner when present. Standalone
    /// seam hosts without it report the unbound event; neither path substitutes
    /// a SoundScript recording for the physics event.</summary>
    public bool PlayAssetSoundScript(TrainVehicle car,string trigger)
    {
        ArgumentNullException.ThrowIfNull(car);
        if (string.IsNullOrEmpty(trigger))
            throw new ArgumentException("An asset soundscript trigger name is required.",nameof(trigger));
        if(_assetSoundScriptHandler is{} handler)return handler(car,trigger);
        string key = car.SourceKey+"|"+trigger;
        if (!_soundScriptReported.Add(key)) return false;
        bool clip = _host.Engine.HasSound(HopperCouplingClip);
        Report("soundscript-unsupported",car.SourceKey,
            "asset "+(car.Spec?.Traincar??"(unresolved)")+" trigger \""+trigger+"\": "+
            (clip ? HopperCouplingClip+" is in the manifest but" :
                HopperCouplingClip+" is not in the extracted sound manifest and")+
            " no soundscript event owner is bound; 0 voices, not substituted for the "+
            "physics coupler event");
        return false;
    }

    /// <summary>Report a physical coupler event class the port can never voice from base
    /// content (air hose, buffer hit, breakage/repair). One named row per event, no voice.</summary>
    public void ReportCouplerEventUnsupported(string eventName,TrainVehicle? car)
    {
        if (string.IsNullOrWhiteSpace(eventName))
            throw new ArgumentException("A coupler event name is required.",nameof(eventName));
        string key = "coupler-event|"+eventName+"|"+(car?.SourceKey??"");
        if (!_soundScriptReported.Add(key)) return;
        Report("coupler-event-unsupported",car?.SourceKey??"(content)",
            "event \""+eventName+"\": no shipped clip and no decoded audio key for this coupler "+
            "event; 0 voices, no substitution");
    }

    private void ReportContentOnce(string key,string kind,string car,string detail)
    {
        if (!_contentReported.Add(key)) return;
        Report(kind,car,detail);
    }

    private void ReportEngineLoopMissing(TrainVehicle car)
    {
        string key = car.SourceKey;
        if (!_engineLoopReported.Add(key)) return;
        Report("engine-loop-missing",key,
            "engine_loop.wav unsupported: the native 0x524640 creator has a single literal "+
            "key and the base EngineSoundSpec folders ship no such sample; set="+
            (EngineTag(car)??"(unresolved)")+" -> no native voice (legacy transitions own "+
            "the engine bed)");
    }

    /// <summary>Never create a substituted engine loop: the resolver returned null, so a
    /// create/update/release call here is a named refusal, not an empty callback.</summary>
    private void RefuseEngineLoopVoice(string action,TrainVehicle car,string clip,uint rate,
        float pitch)
    {
        Report("engine-loop-unsupported",car.SourceKey,
            "refused "+action+" of engine_loop.wav voice (clip '"+(clip??"")+"', rate "+rate+
            ", pitch "+pitch.ToString("F3")+"); no substitution or universal loop exists");
        throw new NotSupportedException(
            "No producer bound for the native engine_loop.wav voice of car '"+car.SourceKey+
            "' (0x524640 "+action+"): the base content has no such sample and the seam does "+
            "not substitute another clip.");
    }

    // ---------------------------------------------------------------- horn
    private string? ResolveHornCar(TrainVehicle car) => _host.ResolveHorn(car);

    /// <summary>Window H immediate start and the native step-11 start share this one
    /// method, so the AudioEngine <c>horn:player</c> instance is the single owner. A second
    /// start while the instance sounds is a no-op (the native 0x53f088 gate).</summary>
    public bool PressHorn(Train train,TrainVehicle car)
    {
        string? id = ResolveHornCar(car);
        if (id is null)
        {
            Report("horn-unsupported",car.SourceKey,
                "no horn_mapping hornsound for the car's traincar kuid or its consist's "+
                "locomotive; no horn voice created (no generic-horn fallback)");
            return false;
        }
        StartHornVoice(id,car);
        return true;
    }

    private void StartHornVoice(string id,TrainVehicle car)
    {
        if (_hornCars.ContainsKey(car)) return;
        // Preserve the desktop player tag for the first voice; every additional
        // car has a distinct source identity and cannot stop another car's slot.
        bool threePart = _host.Engine.HornSpecFor(id)?.NativeThreePart == true;
        string key = threePart ? "horn:classic:" + car.SourceKey :
            _hornCars.Values.Contains(HornInstance) ? "horn:native:" + car.SourceKey : HornInstance;
        if (threePart) _hornReleaseCars.RemoveAll(tail => tail.Key == key);
        Train? train = TrainOf(car);
        Vector3 position = PositionOf(car);
        bool started = _host.Engine.StartHorn(id,position,1f,key,train?.Name??"");
        _hornCars.Add(car,key);
        HornStarts++;
        Report("horn-start",car.SourceKey,
            "id="+id+" instance="+key+(threePart ? " ref=200 authored three-part horn; voice " :
            " ref=150 authored native horn mode, finite shared-cursor sample queue or natural one-shot; voice ")+
            (started?"started":"headless/silent")+" train="+
            (train?.Name??"?"));
    }

    /// <summary>Window release and the native step-11 leave path share this method; the
    /// AudioEngine two-part release is the decoded 700 ms fade (0x5297e8).</summary>
    public void ReleaseHorn(bool immediate=false)
    {
        foreach(var car in _hornCars.Keys.ToArray())ReleaseHorn(car,immediate);
        if(immediate)
        {
            foreach(var tail in _hornReleaseCars)
            {
                _host.Engine.ReleaseHorn(tail.Key,immediate:true);
                _host.Engine.StopVoiceFamily(tail.Key+":");
            }
            _hornReleaseCars.Clear();
        }
    }

    /// <summary>Release only the source car's playback; another train keeps its horn.</summary>
    public void ReleaseHorn(TrainVehicle car,bool immediate=false)
    {
        if(!_hornCars.Remove(car,out string? key))return;
        string? releaseKey;
        if(immediate){_host.Engine.ReleaseHorn(key,immediate:true);releaseKey=null;}
        else releaseKey=_host.Engine.ReleaseHornWithTail(key);
        HornStops++;
        Report("horn-stop",car.SourceKey,"instance="+key+" release "+
            (immediate ? "immediate" : key.StartsWith("horn:classic:", StringComparison.Ordinal)
                ? "authored three-part stop" : "700 ms fade")+"; slot cleared");
        if(releaseKey is not null)_hornReleaseCars.Add((releaseKey,car));
    }

    private void StopHornVoice(TrainVehicle car)=>ReleaseHorn(car);

    private void ClearHornPulse(Train train)
    {
        _host.ClearHornPulse(train);
        _hornPulsesCleared++;
    }

    // --------------------------------------------------------------- slack
    /// <summary>The decoded 0x53e10c listener play: native slack%d filename, reference distance 25,
    /// backend maximum 10000, gain 0.3, natural sample pitch (one-shot; gate/cooldown/variant run in the native owner).
    ///
    /// P0-audio: the native trigger is per member car and a coupling settle at scene load
    /// raises it for every car of every train in one frame. The port admits at most
    /// <see cref="MaxSlackVoices"/> globally and preserves each admitted tail. The
    /// voice is an Event, not a Critical: Critical is reserved for horns/bells so slack can
    /// never pin the pool (the regression that made every other class silent).</summary>
    public void PlaySlack(TrainVehicle car,int variant)
    {
        // 0x866578(0,3) can return3 for UINT_MAX. The original resolves slack3.wav,
        // which is absent from the shipped archives. Keep that missing-content path.
        string id = "fx_slack"+variant;
        if (!_host.Engine.HasSound(id))
        {
            SlackMissingClips++;
            Report("slack-missing",car.SourceKey,
                id+" has no extracted clip in the sound manifest; no substitute played");
            _host.Engine.Stub(id,"no extracted slack clip in the sound manifest");
            return;
        }
        Train? train = TrainOf(car);
        // Let admitted impacts finish. Reusing a train tag truncated every tail
        // when the neighbouring car emitted the same physical contact event.
        _slackVoiceOrder.RemoveAll(tag=>!_host.Engine.IsPlaying(tag));
        // P0-audio: the per-car gap trigger can raise a coupling settle for every car in
        // one frame. Keep the shared-pool headroom free for the horn/engine/track/driving
        // classes instead of spending the whole reserve on slack one-shots
        // (native-audio-device contract: bounded burst + voice-pool headroom).
        if (_host.Engine.FreeVoices() - 1 < SlackHeadroomReserve)
        {
            Report("slack-headroom",car.SourceKey,
                "pool headroom reserved for horn/engine/event classes; impact not admitted");
            return;
        }
        if(_slackVoiceOrder.Count>=MaxSlackVoices)
        {
            Report("slack-budget",car.SourceKey,"budget full; preserve admitted one-shot tails");
            return;
        }
        string tag="native:"+train?.ConsistIndex+":slack:"+_slackSequence++;
        bool played = _host.Engine.Play(id,PositionOf(car),SlackGain,loop:false,
            instanceKey:tag,
            voiceClass:AudioEngine.VoiceClass.Event,
            referenceDistance:SlackReferenceDistance,maxDistance:SlackMaximumDistance,
            pitch:SlackPitch,absoluteGain:true);
        _slackVoiceOrder.Add(tag);
        SlackPlays++;
        // Exact-clip evidence: every play is one of the three decoded clip ids with the
        // engine-RNG variant that selected it. A deterministic 0,1,2 rotation would show up
        // in this sequence and fail the acceptance.
        _slackVariants.Add(variant);
        _slackClipOrder.Add(id);
        Report("slack",car.SourceKey,
            "id="+id+" ref="+SlackReferenceDistance+" max="+SlackMaximumDistance+" pitch="+
            SlackPitch.ToString("F2")+" train="+(train?.ConsistIndex.ToString()??"?")+
            " voices="+_slackVoiceOrder.Count+" voice "+(played?"started":"headless/silent"));
    }

    // --------------------------------------------------- announcement / steam
    private string? EngineTag(TrainVehicle car)
        => car.Spec.VerifiedNoEngineSoundSpec98 ? null :
            _host.Engine.ResolveEngineTagForTraincar(car.Spec.Traincar) ?? _host.Engine.ResolveEngineTag([car.Name]);

    private string? ResolveAnnouncement(TrainVehicle car,int state)
    {
        string? tag = EngineTag(car);
        if (tag == PreparedHighlandC41Audio98.Tag)
        {
            string submitted = PreparedHighlandC41Audio98.SteamId(NativeAnnouncementSound.Key(state));
            return _host.Engine.HasSound(submitted) ? submitted : null;
        }
        if (tag != "pb15")
        {
            string key = car.SourceKey;
            if (_announcementReported.Add(key))
                Report("announcement-unsupported",key,
                    "state "+state+" key "+NativeAnnouncementSound.Key(state)+
                    ".wav is shipped only in the PB15 folder (set="+(tag??"unresolved")+
                    "); 0 voices, no substitution");
            return null;
        }
        string id = "eng_pb15_"+NativeAnnouncementSound.Key(state);
        if (!_host.Engine.HasSound(id))
        {
            Report("announcement-missing",car.SourceKey,
                id+" is not in the extracted sound manifest; 0 voices");
            return null;
        }
        return id;
    }

    private void StartAnnouncement(string clip,TrainVehicle car)
    {
        string tag = "native:"+car.SourceKey+":announcement";
        _announcementTags[car]=tag;
        bool played = _host.Engine.Play(clip,PositionOf(car),AnnouncementPitch,loop:true,
            instanceKey:tag,voiceClass:AudioEngine.VoiceClass.Engine,
            referenceDistance:5f,maxDistance:200f,absoluteGain:true);
        if (played)
        {
            _host.Engine.FadeInVoice(tag,AnnouncementFadeInMs);
        }
        AnnouncementStarts++;
        Report("announcement-start",car.SourceKey,
            "clip="+clip+" loop pitch="+AnnouncementPitch.ToString("F2")+" fade-in "+
            AnnouncementFadeInMs+" ms voice "+(played?"started":"headless/silent"));
    }

    private void StopAnnouncement(TrainVehicle car,float fadeMs)
    {
        if (!_announcementTags.TryGetValue(car,out string? tag)) return;
        _host.Engine.ReleaseVoice(tag,Math.Max(0,(int)fadeMs));
        _announcementTags.Remove(car);
        Report("announcement-stop",car.SourceKey,"fade "+(int)fadeMs+" ms");
    }

    private string? ResolveSteamClip(TrainVehicle car,string key)
    {
        string? tag = EngineTag(car);
        if (tag == PreparedHighlandC41Audio98.Tag)
        {
            string submitted = PreparedHighlandC41Audio98.SteamId(key);
            return _host.Engine.HasSound(submitted) ? submitted : null;
        }
        if (tag != "pb15")
        {
            string reportKey = car.SourceKey+"|"+key;
            if (_steamReported.Add(reportKey))
                Report("steam-unsupported",car.SourceKey,
                    key+" is shipped only in the PB15 steam folder (set="+(tag??"unresolved")+
                    "); no voice, no RPM-loop substitution");
            return null;
        }
        string? id = key switch
        {
            "steam_loop.wav" => "eng_pb15_steam_loop",
            "steam_loop_med.wav" => null,
            "smoke_stack_hiss.wav" => "eng_pb15_smoke_stack_hiss",
            _ when key.StartsWith("piston_stroke",StringComparison.Ordinal) =>
                "eng_pb15_"+Path.GetFileNameWithoutExtension(key),
            _ => null,
        };
        if (id is null || !_host.Engine.HasSound(id))
        {
            string reportKey = car.SourceKey+"|"+key;
            if (_steamReported.Add(reportKey))
                Report("steam-missing",car.SourceKey,
                    key+" has no shipped PB15 clip"+(id is null?" (steam_loop_med.wav absent)":
                    " ("+id+" not in the manifest)")+"; 0 voices");
            return null;
        }
        return id;
    }

    private bool SteamClipExists(TrainVehicle car,string key)
        => ResolveSteamClip(car,key) is not null;

    private void StartSteamVoice(TrainVehicle car,string kind,string clip,
        float referenceDistance,bool loop,uint rate) =>
        StartSteamVoiceCore(car, kind, clip, referenceDistance, AudioEngine.HornMaximumDistance, loop, rate, 1f);

    private void StartSteamVoiceCore(TrainVehicle car, string kind, string clip,
        float referenceDistance, float maximumDistance, bool loop, uint rate, float gain)
    {
        string tag = "native:"+car.SourceKey+":"+kind+":"+(++_steamVoiceSerial83);
        _steamTags[(car,kind)]=tag;
        _steamVoices83[tag]=car;
        bool played = _host.Engine.PlayDrivingLoop(clip,tag,PositionOf(car),gain,1f,
            referenceDistance,maximumDistance,1f,AudioEngine.VoiceClass.Engine,true,loop);
        SteamStarts++;
        Report("steam-start",car.SourceKey,
            "kind="+kind+" clip="+clip+" ref="+referenceDistance+" loop="+loop+
            " rate="+rate+" voice "+(played?"started":"headless/silent"));
    }

    private void SetSteamRate(TrainVehicle car,string kind,uint rate)
    {
        if (!_steamTags.TryGetValue((car,kind),out string? tag)) return;
        // The decoded +0x34 is the sample rate parameter; OpenAL expresses it as the pitch
        // ratio against the 22050 Hz base rate (the same mapping NativeTrackAudio.Pitch uses).
        _host.Engine.UpdateVoice(tag,pitch:rate/(float)EngineSampleRate);
        Report("steam-rate",car.SourceKey,"kind="+kind+" rate="+rate);
    }

    private void SetSteamPitch(TrainVehicle car,string kind,float pitch)
    {
        if (!_steamTags.TryGetValue((car,kind),out string? tag)) return;
        // Historical seam name retained for callers. Original voice slot1c
        // writes gain+3c (18b5b4); sample rate/pitch is the separate slot34.
        _host.Engine.UpdateVoice(tag,gain:pitch);
        Report("steam-gain",car.SourceKey,
            "kind="+kind+" gain="+pitch.ToString("F3"));
    }

    private void ReleaseSteamVoice(TrainVehicle car,string kind,float fadeMs)
    {
        if (!_steamTags.TryGetValue((car,kind),out string? tag)) return;
        if (fadeMs >= 0) _host.Engine.ReleaseVoice(tag,Math.Max(0,(int)fadeMs));
        _steamTags.Remove((car,kind));
        Report("steam-stop",car.SourceKey,
            "kind="+kind+(fadeMs<0?" slot clear":" fade "+(int)fadeMs+" ms"));
    }

    // --------------------------------------------------------------- track
    /// <summary>Consume the current frame's native manager-row track requests (0x57e894).
    /// The requests themselves are produced once per frame by the composed manager row;
    /// this method only plays them, so it cannot double-schedule against the legacy
    /// rolling/clatter/joint owners (those are suppressed while this seam is live).</summary>
    public void AfterNativeFrame(TrainSim world,float dt)=>AfterNativeFrame(world,dt,1);
    /// <summary>fix3: one call can cover several fixed steps (their summed <paramref name="dt"/>); the
    /// frame counter that retires idle track voices still advances once per step.</summary>
    public void AfterNativeFrame(TrainSim world,float dt,int steps)
    {
        if (_disposed || world is null) return;
        if (!float.IsFinite(dt) || dt < 0) throw new ArgumentOutOfRangeException(nameof(dt));
        if (steps < 1) throw new ArgumentOutOfRangeException(nameof(steps));
        _frame+=steps;
        foreach(var car in _poweredCars)_world.SteamControl(car)?.RehydrateSafetySound();
        foreach(var pair in _steamVoices83.ToArray())
        {
            if(_host.Engine.ReadVoiceState(pair.Key) is (int)ALSourceState.Playing or (int)ALSourceState.Paused)
                _host.Engine.UpdateVoice(pair.Key,position:PositionOf(pair.Value));
            else if(!_steamTags.Values.Contains(pair.Key))_steamVoices83.Remove(pair.Key);
        }
        _host.Engine.UpdateSteamSafetyVoices();
        foreach(var (car,key) in _hornCars)
            _host.Engine.UpdateHornPosition(key,PositionOf(car));
        for(int i=_hornReleaseCars.Count-1;i>=0;i--)
        {
            var tail=_hornReleaseCars[i];
            _host.Engine.UpdateHornPosition(tail.Key,PositionOf(tail.Car));
            if(!_host.Engine.HornPlaybackActive(tail.Key))_hornReleaseCars.RemoveAt(i);
        }
        _junctionAudio.Advance(dt);
        foreach (Train train in world.Trains)
        {
            if (train.Consumed) continue;
            IReadOnlyList<NativeTrackAudioRequest> requests;
            try { requests=world.TrackAudioRequests(train); }
            catch (InvalidDataException) { continue; }
            int consumed=_trackConsumed.GetValueOrDefault(train);
            for (; consumed<requests.Count; consumed++)
                ConsumeTrackRequest(train,requests[consumed]);
            _trackConsumed[train]=consumed;
        }
        // Clones run the same original DriverSpatial row and own independent
        // request/bucket/rotation stores. Their source Train is provenance and
        // no longer contains these physical cars after a native split.
        foreach(var clone in world.ActiveCloneManagers)
        {
            IReadOnlyList<NativeTrackAudioRequest> requests=world.TrackAudioRequests(clone);
            int consumed=_trackConsumed.GetValueOrDefault(clone);
            for(;consumed<requests.Count;consumed++)
                ConsumeTrackRequest(clone,requests[consumed]);
            _trackConsumed[clone]=consumed;
        }
        PumpJunctionPasses(world);
        RetireTrackVoices();
    }

    /// <summary>Produce the decoded junction/frog and switch/points one-shots from the real
    /// per-bogie TrackStretch transitions. The owner is independent of the ordinary
    /// rail-joint bucket cadence: a 17.5 m joint wrap never reaches this method, and this
    /// method never touches the wheel-clang family. The silent &lt;10 km/h band is observed
    /// (the cached stretch still updates) but plays no voice and writes no audio report.</summary>
    private void PumpJunctionPasses(TrainSim world)
    {
        foreach (Train train in world.Trains)
        {
            if (train.Consumed || train.Vehicles.Count == 0) continue;
            _junctionPasses.Clear();
            _junctionAudio.Observe(train,_junctionPasses);
            foreach (NativeJunctionPass pass in _junctionPasses)
            {
                TrainVehicle car = pass.VehicleIndex >= 0 &&
                    pass.VehicleIndex < train.Vehicles.Count
                    ? train.Vehicles[pass.VehicleIndex]
                    : train.Vehicles[0];
                // The per-vehicle native gates the port can name: a silent-rail stretch or a
                // car asset with extra track sounds disabled. The bogie cache is updated
                // regardless, so leaving the gate cannot replay a stale junction event.
                if (_world.Network.IsSilentRail(car.Pose) ||
                    car.Spec?.DisableExtraTrackSounds == true) continue;
                PlayJunctionPass(train,pass);
            }
        }
    }

    /// <summary>Play one decoded junction/points one-shot. The clip comes from the pass
    /// (or is re-selected from the speed for a directly constructed fixture). Voice
    /// parameters are the executed 0x54D8C4/0x54E7F4 contract: points ref 25 / max 210,
    /// bump ref 40 / max 210, priority 5, per-bogie gain oBogey+0x2AC, no pitch. The report
    /// carries the named event identity and the driving state, never a distance bucket.
    /// A &lt;10 km/h pass is silent: false, no voice, no report.</summary>
    public bool PlayJunctionPass(Train train,NativeJunctionPass pass)
    {
        ArgumentNullException.ThrowIfNull(train);
        if(train.Vehicles.Count==0)
            throw new InvalidDataException(
                "Junction passage '"+pass.Identity+"' cannot be voiced for an empty train.");
        string? clip=pass.ClipId??NativeJunctionAudioOwner.SelectClip(pass.SpeedMps);
        if (clip is null) return false;
        bool bump=string.Equals(clip,JunctionBumpClip,StringComparison.Ordinal);
        if (!_host.Engine.HasSound(clip))
        {
            ReportOnce(bump?"junction-bump-missing":"junction-points-missing","(content set)",
                clip+" is not in the extracted manifest; junction passage "+
                pass.Identity+" plays no substitute voice");
            return false;
        }
        int variant=bump?0:NativeJunctionAudioOwner.PointsVariant(pass.SpeedMps);
        float gain=float.IsFinite(pass.Gain) && pass.Gain>0f
            ? Math.Clamp(pass.Gain,0f,1f) : 1f;
        float reference=pass.ReferenceDistance>0f
            ? pass.ReferenceDistance
            : (bump?JunctionBumpReferenceDistance:PointsReferenceDistance);
        float maximum=pass.MaximumDistance>0f
            ? pass.MaximumDistance : JunctionMaximumDistance;
        int priority=pass.Priority>0?pass.Priority:JunctionPriority;
        float pitch=float.IsFinite(pass.Pitch)&&pass.Pitch>0f?pass.Pitch:1f;
        string tag="native:"+train.ConsistIndex+":junction:"+_junctionSequence++;
        bool played=_host.Engine.Play(clip,pass.Position,gain,loop:false,
            instanceKey:tag,voiceClass:AudioEngine.VoiceClass.Event,
            referenceDistance:reference,maxDistance:maximum,absoluteGain:true,
            rolloff:JunctionRolloff,pitch:pitch);
        string carKey=pass.VehicleIndex>=0&&pass.VehicleIndex<train.Vehicles.Count
            ? train.Vehicles[pass.VehicleIndex].SourceKey
            : train.Vehicles[0].SourceKey;
        if(bump)TrackJointBumpPlays++;
        else TrackPointsPlays++;
        JunctionBumpClipId=clip;
        if (played)
        {
            if(bump)
            {
                JunctionBumpVoices++;
                LastJunctionBumpVoiceTag=tag;
            }
            else JunctionPointsVoices++;
            LastJunctionVoiceTag=tag;
            _junctionVoiceOrder.Add(tag);
            if(_junctionVoiceOrder.Count>16)_junctionVoiceOrder.RemoveRange(0,_junctionVoiceOrder.Count-16);
        }
        float kmh=NativeTrackAudio.Kmh(pass.SpeedMps);
        Report(bump?"junction-bump":"junction-points",carKey,
            "clip="+clip+" event=switch:"+pass.Identity+
            " vertex="+pass.Vertex+" edge="+pass.IncomingEdge+"->"+pass.Edge+
            " complexity="+pass.Complexity+" bogie="+pass.BogieIndex+
            " variant="+(bump?"bump":variant.ToString())+
            " speed="+kmh.ToString("F1")+"km/h caller=NativeJunctionAudioOwner"+
            " (decoded 0x54d8c4/0x54e7f4 per-bogie TrackStretch transition,"+
            " complexity>1) gain="+gain.ToString("F2")+
            " ref="+reference+" max="+maximum+" priority="+priority+
            " pitch="+pitch.ToString("F2")+
            " voice "+(played?"started":"headless/silent"));
        DebugLog.Add(DebugSeverity.Info,"native-audio",
            (bump?"junction-bump ":"junction-points ")+pass.Identity+
            " speed="+kmh.ToString("F1")+"km/h clip="+clip);
        return played;
    }

    /// <summary>Consume one manager-row track-audio request (0x57e894). The composed row
    /// produces the requests once per frame (<see cref="AfterNativeFrame"/>); the acceptance
    /// fixture builds a band-3 request with <see cref="NativeTrackAudioRequest.Build"/> and
    /// passes it here so the joint one-shot binding is observable without fabricating a
    /// scheduler.</summary>
    public void ConsumeTrackRequest(Train train,NativeTrackAudioRequest request)
        =>ConsumeTrackRequest(train,train.Vehicles,train.Physics.EngineControls.Graph.State,
            "native:"+train.ConsistIndex,train.Name,request);

    /// <summary>A native split clone owns its own per-manager track state; never
    /// resolve its moved member through the historical source Train roster.</summary>
    public void ConsumeTrackRequest(NativeManagerClone clone,NativeTrackAudioRequest request)
        =>ConsumeTrackRequest(clone,clone.Members,clone.State,
            "native:clone:"+clone.ManagerIdentity,clone.Name,request);

    private void ConsumeTrackRequest(object owner,IReadOnlyList<TrainVehicle> members,
        NativeManagerState manager,string prefix,string name,NativeTrackAudioRequest request)
    {
        TrackRequests++;
        TrainVehicle? car=members.FirstOrDefault(v=>v.NativeIdentity==request.MemberIdentity);
        if(car is null)
        {
            TrackMemberUnresolved++;
            Report("track-member-unresolved",request.MemberIdentity.ToString(),"request has no live member");
            return;
        }
        if(!_trackPlayback.TryGetValue(owner,out var state))
            _trackPlayback.Add(owner,state=new TrackPlayback());
        Vector3 position=PositionOf(car);
        float speed=MathF.Abs(request.Speed),kmh=NativeTrackAudio.Kmh(speed);
        string tag=prefix+":track";
        int row=_trackVoices.FindIndex(v=>ReferenceEquals(v.Owner,owner));
        if(row<0)_trackVoices.Add((owner,prefix,name,(int)_frame));
        else _trackVoices[row]=(owner,prefix,name,(int)_frame);

        // Same recovered wheel and two-band consumers as the retained original
        // execution oracles. A distance bucket is not an audio clip or a timer.
        var rolling=NativeWheelAudio.Evaluate(speed,true,false,
            state.Rolling&&_host.Engine.IsPlaying(tag));
        if(rolling.Active)
        {
            if(rolling.Start || !state.Rolling)
            {
                state.Rolling=_host.Engine.PlayDrivingLoop("fx_in_between_wheel",tag,position,
                    rolling.Gain,1,NativeWheelAudio.ReferenceDistance,NativeWheelAudio.MaxDistance,
                    1,AudioEngine.VoiceClass.Driving,absoluteGain:true);
                if(state.Rolling)
                {
                    _host.Engine.FadeInVoice(tag,NativeWheelAudio.FadeMilliseconds);
                    TrackRollingStarts++;
                    Report("track-rolling",car.SourceKey,"clip=fx_in_between_wheel");
                }
            }
            else state.Rolling=_host.Engine.UpdateVoice(tag,rolling.Gain,1,position);
        }
        else if(state.Rolling)
        {
            _host.Engine.ReleaseVoice(tag,NativeWheelAudio.FadeMilliseconds);
            state.Rolling=false;
        }
        // The authored route TrackSoundSpec layer (fx_tracksound_idle, asset -3:10194).
        // The native Rolling class suppresses the legacy per-train rolling owner, which was
        // the only thing playing this authored loop; under native ownership the layer is
        // supplied here alongside the recovered between-wheel loop, using the legacy gain,
        // pitch and distance values. It is a named content gap, never silence, if the asset
        // is missing.
        bool railSilent=_world.Network.IsSilentRail(car.Pose) ||
            car.Spec?.DisableExtraTrackSounds==true;
        if(!railSilent && speed>=0.4f)
            UpdateTrackSoundLayer(state,tag,position,speed,car);
        else if(state.TrackSound)
        {
            _host.Engine.ReleaseVoice(tag+":tracksound",250);
            state.TrackSound=false;
        }
        void Band(NativeTrackAudio.Band band,string clip,string suffix,ref bool on,ref float gain)
        {
            string key=tag+suffix;
            on=on&&_host.Engine.IsPlaying(key);
            var next=NativeTrackAudio.UpdateBand(speed,band,on);
            if(!next.Active)
            {
                if(on)_host.Engine.ReleaseVoice(key,250);
                on=false;return;
            }
            if(next.Gain is {} level)gain=level;
            float pitch=NativeTrackAudio.Pitch(next.FrequencyHz);
            if(on)on=_host.Engine.UpdateVoice(key,gain,pitch,position);
            else
            {
                on=_host.Engine.PlayDrivingLoop(clip,key,position,gain,pitch,30,10000,1,
                    AudioEngine.VoiceClass.Driving,absoluteGain:true);
                if(on)Report("track-clatter",car.SourceKey,"clip="+clip+" Hz="+next.FrequencyHz);
            }
        }
        Band(NativeTrackAudio.Slow,"fx_wheel_clang_slow",":slow",ref state.Slow,ref state.SlowGain);
        Band(NativeTrackAudio.Medium,"fx_wheel_clang_slow_med",":medium",ref state.Medium,ref state.MediumGain);
        bool changed=request.Band!=manager.TrackAudioBucket;
        manager.TrackAudioBucket=request.Band;
        if(!changed || speed<=0 || kmh>=50)return;
        int variant=manager.TrackAudioRotation+1;
        manager.TrackAudioRotation=(manager.TrackAudioRotation+1)&3;
        string clip="fx_wheel_clang"+variant;
        JointClipId=clip;
        float level=kmh<40?.35f:(1-(kmh-40)/10)*.35f;
        LastJointVoiceTag=tag+":joint:"+variant;
        bool played=_host.Engine.Play(clip,position,level,loop:false,
            instanceKey:LastJointVoiceTag,voiceClass:AudioEngine.VoiceClass.Event,
            referenceDistance:30,maxDistance:10000,absoluteGain:true,rolloff:1);
        TrackJointPlays++;
        Report("track-joint",car.SourceKey,"clip="+clip+" band="+request.Band+
            " speed="+kmh+" voice "+(played?"started":"headless/silent"));
    }

    /// <summary>The authored route rolling loop under native ownership. The legacy rolling
    /// owner used <c>fx_tracksound_idle</c> at <c>min(1,speed/8)*0.45</c>, pitch
    /// <c>0.75+speed/25</c> (clamped), ref 40 / max 900 / rolloff 1.1 and the clip's authored
    /// manifest gain; those are kept so the layer sounds as authored. The recovered native
    /// between-wheel loop remains a separate voice/tag.</summary>
    private void UpdateTrackSoundLayer(TrackPlayback state,string tag,
        Vector3 position,float speed,TrainVehicle car)
    {
        if(!_host.Engine.HasSound(TrackSoundClip))
        {
            ReportOnce("tracksound-route-missing","(content set)",
                TrackSoundClip+" (route TrackSoundSpec asset hash-F7/kuid _3 10194, "+
                "idle 1.wav) is not in the extracted manifest; the authored rolling layer "+
                "is a named gap, not replaced by another clip");
            state.TrackSound=false;
            return;
        }
        float gain=MathF.Min(1f,speed/8f)*TrackSoundGainScale*
            _host.Engine.SoundGain(TrackSoundClip);
        float pitch=Math.Clamp(0.75f+speed/25f,0.75f,1.8f);
        string soundTag=tag+":tracksound";
        state.TrackSound=state.TrackSound&&_host.Engine.IsPlaying(soundTag);
        if(!state.TrackSound)
        {
            state.TrackSound=_host.Engine.PlayDrivingLoop(TrackSoundClip,soundTag,position,
                gain,pitch,TrackSoundReferenceDistance,TrackSoundMaximumDistance,
                TrackSoundRolloff,AudioEngine.VoiceClass.Driving,absoluteGain:true);
            if(state.TrackSound)
            {
                TrackSoundLayerStarts++;
                Report("track-tracksound",car.SourceKey,
                    "clip="+TrackSoundClip+" ref="+TrackSoundReferenceDistance+
                    " max="+TrackSoundMaximumDistance+" gain="+gain.ToString("F3")+
                    " pitch="+pitch.ToString("F3")+
                    " (authored route TrackSoundSpec layer restored under native ownership)");
            }
        }
        else state.TrackSound=_host.Engine.UpdateVoice(soundTag,gain,pitch,position);
    }

    private void RetireTrackVoices()
    {
        for (int i=_trackVoices.Count-1;i>=0;i--)
        {
            var voice=_trackVoices[i];
            if(_frame-voice.LastFrame<TrackRetireFrames)continue;
            string tag=voice.Prefix+":track";
            _host.Engine.ReleaseVoice(tag,500);
            _host.Engine.ReleaseVoice(tag+":slow",250);
            _host.Engine.ReleaseVoice(tag+":medium",250);
            _host.Engine.ReleaseVoice(tag+":tracksound",250);
            // A junction bump voice is a one-shot with its own lifetime; stop any that is
            // still sounding so a retired manager cannot keep a stale junction voice.
            for(int j=_junctionVoiceOrder.Count-1;j>=0;j--)
            {
                string junction=_junctionVoiceOrder[j];
                if(!junction.StartsWith(voice.Prefix+":junction:",
                    StringComparison.Ordinal)) continue;
                _host.Engine.Stop(junction);
                _junctionVoiceOrder.RemoveAt(j);
            }
            _trackPlayback.Remove(voice.Owner);
            _trackVoices.RemoveAt(i);
            Report("track-rolling-stop",voice.Name,
                "no manager-row request for "+TrackRetireFrames+" frames; 250 ms release");
        }
    }

    // --------------------------------------------------------------- helpers
    private Train? TrainOf(TrainVehicle car)
    {
        foreach (Train train in _world.Trains)
            if (train.Vehicles.Contains(car)) return train;
        return null;
    }

    private Vector3 PositionOf(TrainVehicle car) => _host.CarPosition(car);

    /// <summary>Give up every native-owned voice (native frame refusal/teardown) so the
    /// legacy scheduler resumes as the only owner.</summary>
    public void Detach()
    {
        if (_disposed) return;
        _assetSoundScriptHandler=null;
        _host.Engine.ReleaseSessionSteamSafetyVoices86(_world);
        ReleaseHorn(immediate:true);
        foreach (var (car,tag) in _announcementTags)
            _host.Engine.Stop(tag);
        _announcementTags.Clear();
        foreach (string tag in _steamVoices83.Keys)
            _host.Engine.Stop(tag);
        _steamTags.Clear();
        _steamVoices83.Clear();
        foreach (var voice in _trackVoices)
        {
            string tag=voice.Prefix+":track";
            _host.Engine.StopVoiceFamily(tag);
        }
        foreach(string tag in _junctionVoiceOrder)
            _host.Engine.Stop(tag);
        _junctionVoiceOrder.Clear();
        _trackPlayback.Clear();
        _trackVoices.Clear();
        foreach (string tag in _slackVoiceOrder)
            _host.Engine.Stop(tag);
        _slackVoiceOrder.Clear();
        Report("detach","(session)","native audio owner detached; legacy scheduler resumes");
    }

    private void Report(string kind,string car,string detail)
    {
        _reports.Add(new NativeAudioReport(_frame,kind,car,detail));
        DebugLog.Add(DebugSeverity.Info,"native-audio",kind+" "+car+" "+detail);
    }

    private void ReportOnce(string kind,string car,string detail)
    {
        if (!_contentReported.Add(kind)) return;
        Report(kind,car,detail);
    }

    public void Dispose()
    {
        if (_disposed) return;
        Detach();
        _disposed = true;
    }
}
