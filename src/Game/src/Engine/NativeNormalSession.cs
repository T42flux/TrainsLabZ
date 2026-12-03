using TrainzLab.Assets;

namespace TrainzLab.Engine;

/// <summary>Where a normal session's native world starts from.
///
/// <see cref="Fresh"/> is the ordinary launch: the world still carries its authored initial
/// state, so the session binds the authored geometry exactly once and composes the native
/// world over it. <see cref="Restored"/> is a save load: the world already carries the saved
/// current coordinates, momenta and manager state, so binding the authored initial seeds
/// would silently reapply the starting coordinates to restored cars. That binding is package
/// C (full native continuation), so this entry point refuses a restore by name instead of
/// applying the seeds.</summary>
public enum NativeNormalSessionOrigin { Fresh, Restored }

/// <summary>The live owners a normal session supplies to the native composition.
///
/// Every member is either an actual window/VM owner or absent by name. The session does not
/// invent a value for an absent member: the ones that are genuinely part of SecondPost's
/// required inputs are supplied at their captured/dormant value with the gap named on
/// <see cref="NativeNormalSession.NamedUnsupportedProducers"/>.</summary>
public sealed record NativeNormalSessionHost
{
    /// <summary>The actual pause state the frame prepares with (window/shell pause).</summary>
    public required Func<bool> Paused { get; init; }
    /// <summary>The loaded VM host's route signals (empty when no VM host is running).</summary>
    public IReadOnlyList<GslSignalInfo> Signals { get; init; } = Array.Empty<GslSignalInfo>();
    /// <summary>The actual loaded interpreter receiving retained native schedule ticks.</summary>
    public GslHost? SignalRuntime {get;init;}
    /// <summary>manager+0x198 bell on/off: the window's live bell toggle for its active train.</summary>
    public Func<Train, byte>? BellOn { get; init; }
    public Func<TrainVehicle,byte>? MemberBellOn83 { get; init; }
    /// <summary>The audio host's global enable gate (decoded gate byte: 0 = play).</summary>
    public Func<bool>? AudioEnabled { get; init; }
    /// <summary>The live simulation clock the decoded global audio clock reads (seconds).</summary>
    public Func<double>? AudioClock { get; init; }
    /// <summary>The real audio host's slack playback (fx_slack0..2). Only used when
    /// <see cref="Audio"/> is null: a bound seam is the one slack player.</summary>
    public Action<TrainVehicle, int>? PlaySlack { get; init; }
    /// <summary>The window's real AudioEngine the session binds its ONE
    /// <see cref="NativeAudioSeam"/> over (I5). Null means the audio seam is unbound: the
    /// session names that refusal and SecondPost's horn branch refuses by name instead of
    /// silently creating a second audio backend.</summary>
    public NativeAudioHost? Audio { get; init; }
    /// <summary>member+0xb24 live horn property per car: the window's held horn input for
    /// the active consist (1 = requested, 0 = released). The native step-11 gate is
    /// manager+0x193 pulse OR this value.</summary>
    public Func<TrainVehicle,float>? HornValue { get; init; }
    /// <summary>Engine-only playback reset for a car admitted off track.
    /// The desktop engine mixer currently owns one ramping voice per train;
    /// this adapter does not claim native per-car voice ownership.</summary>
    public Action<TrainVehicle>? ResetEngineSound {get;init;}
    /// <summary>The live render camera the decoded world+0x20 nearest-member selection reads.</summary>
    public Func<NativeManagerProductionServices<TrainVehicle>.Camera?>? DriverCamera { get; init; }
    /// <summary>The loaded scene actor sink the current native per-car results are published
    /// through (rendered body/bogie actors). Null for a headless host: the application
    /// fields are still read back, the rendered actors are not.</summary>
    public INativeActorSink? ActorSink { get; init; }
}

public sealed record NativeNormalSessionRequest
{
    public required TrainSim World { get; init; }
    public required SceneAssets Assets { get; init; }
    public required NativeNormalSessionHost Host { get; init; }
    public NativeNormalSessionOrigin Origin { get; init; } = NativeNormalSessionOrigin.Fresh;
    /// <summary>The saved native continuation block. Required for <see cref="NativeNormalSessionOrigin.Restored"/>
    /// and refused for a fresh session: the fresh path binds the authored initial seeds, the
    /// restored path binds the save's CURRENT state and never re-applies those seeds.</summary>
    public SnapshotNativeContinuation? Restored { get; init; }
    internal ClassicStaticScenerySaveCompatibility98.Proof? SceneryAppend98 { get; init; }
    /// <summary>Explicit data-only import of an interpreter-era save. Its
    /// physical/native continuation remains authoritative; genuinely absent
    /// graph/router services are admitted through current source constructors.
    /// No authored rule profile/default crew is started by this flag.</summary>
    public bool LegacySourceImport83 {get;init;}
    /// <summary>Prepare a real restored native world without publishing fitted point/network owners. The transaction's application publisher adopts them.</summary>
    public bool DetachedPublication86 {get;init;}
    public bool LegacyGraphOnlyImport83 {get;init;}
}

/// <summary>ONE production composition entry point for the normal native world.
///
/// Both ordinary launch paths (<see cref="TrainzLabWindow.ToggleSim"/> and the shell's
/// session load) and the headless acceptance call this. It binds the authored initial
/// geometry once for a fresh world, assembles the gate-1 object services from the loaded
/// scene/route/VM owners, supplies the frame count/stamp owners, the SecondPost inputs from
/// live physics/controls state, the product/cargo mass from the car's own loaded physics
/// record, the live camera and the slack audio trigger, then calls
/// <see cref="TrainSim.ComposeNativeWorld"/> exactly once and installs the world.
///
/// Lifetime: one session object per composed <see cref="TrainSim"/>. <see cref="Dispose"/>
/// tears the installed world down with the session. Composing twice is refused by the
/// underlying owners (the authored geometry and the native world both refuse a second bind),
/// so this path cannot silently fork an identity pool or an owner graph.
///
/// Publish-side owners that genuinely do not exist yet are listed by name on
/// <see cref="NamedUnsupportedProducers"/>; the corresponding publication lists stay
/// real-empty. Nothing here installs a capture fixture as gameplay authority.
///
/// Identity: the session builds ONE <see cref="NativeMapObjectIdentityMap"/> from the real
/// placed objects it assembles. The ledger's ids are the same <see cref="ObjectIdentities"/>
/// values ObjectServices.Identity answers, and its poses are each object's own +0x68
/// position derived from world_pos (native (x, y, z) = authored (x, -z, y)); no second
/// identity pool and no fitted nearest position exist on this path.</summary>
public sealed partial class NativeNormalSession : IDisposable
{
    private readonly NativeMessageRouter _messageRouter;
    private readonly NativePostedMessages _posted;
    private readonly NativeSessionRandom _random;
    private readonly List<(string Car, int Variant)> _slackEvents;
    private readonly List<NativeSignalScheduleOwner> _schedules = [];
    private readonly SessionClock _sessionClock;
    private bool _disposed;
    private Action? _readSignalSchedules;
    private Action? _releaseSignalPermission83;

    private sealed class SessionClock { public double Seconds; }

    public TrainSim World { get; }
    public NativeNormalSessionOrigin Origin { get; }
    public NativeAuthoredRouteBinding Route { get; }
    internal bool RoadTrafficFramePrepared98 { get; set; }
    internal InProcessCrossingRuntime83? RoadTrafficCrossingOwner98 { get; set; }
    internal ClassicRoadTrafficDriver98? RoadTrafficFrame98 { get; set; }
    /// <summary>Scenery uses the SAME saved original RNG owner as the world.</summary>
    public int SoundScriptInteger(int minimum,int maximum)=>NativeOriginalRandom.RangeWord(_random.NextWord(),minimum,maximum);
    public float SoundScriptRange(float minimum,float maximum)=>_random.Range(minimum,maximum);
    public NativeTrackObjectIdentities ObjectIdentities { get; }
    /// <summary>The scene-load map-object identity ledger: one entry per real placed map
    /// object, keyed by authored route-object id, holding the object's native +0x10 id
    /// (from <see cref="ObjectIdentities"/>) and its own +0x68 pose. Both script-target
    /// paths - ObjectServices.Identity and the manager's SetTargetIdentity - resolve
    /// through this one owner.</summary>
    public NativeMapObjectIdentityMap MapObjectIdentities { get; }
    public NativeSignalAspectFeed SignalFeed { get; }
    public NativeSignalNotificationProducer SignalNotifications { get; }
    public NativeContactNodeOwner ContactNodes { get; }
    public NativeFrameCount FrameCount { get; }
    public NativeFrameStampCounter FrameStamp { get; }
    public NativeProductionWorld NativeWorld { get; }
    /// <summary>The explicit native-to-application readback bridge for this session (see
    /// <see cref="NativeNormalReadback"/>): it mirrors the native current per-car
    /// coordinates/bodies/manager speeds into the render/HUD/save fields and the applied
    /// manual command into the native manager demand. It is a readback, not native
    /// continuation.</summary>
    public NativeNormalReadback Readback { get; }
    /// <summary>The ONE production audio seam for this session (I5), bound over the
    /// window's real AudioEngine. Null means the seam is unbound and SecondPost's horn
    /// branch refuses by name; it is never an empty callback.</summary>
    public NativeProductionAudio? Audio { get; }
    public NativeBogieGroundTransition? BogieGround {get;private set;}
    public IReadOnlyList<string> NamedUnsupportedProducers { get; }
    /// <summary>The authored facing producer bound to the session (0x5ff854), or null before
    /// the object services are assembled.</summary>
    public NativeAuthoredFacing? AuthoredFacing { get; private set; }
    /// <summary>The manager-aware obstacle producer bound to the session (0x57f010).</summary>
    public NativeAuthoredObstacles? Obstacles { get; private set; }
    /// <summary>Authored route objects placed into the manager registries (signals, tracksides
    /// and authored speed signs).</summary>
    public int RegistryTrackObjects { get; private set; }
    /// <summary>The exact authored registry placements (id, coordinate, word, direction).</summary>
    public IReadOnlyList<NativeAuthoredPlacement> TrackObjectPlacements { get; private set; } =
        Array.Empty<NativeAuthoredPlacement>();
    /// <summary>Authored speed signs placed with their saved authored coordinate.</summary>
    public int SpeedboardSigns { get; private set; }
    /// <summary>The authored restriction-speed table (speedboard id -> metres per second).</summary>
    public IReadOnlyDictionary<string, float> SpeedboardLimits { get; private set; } =
        new Dictionary<string, float>();
    /// <summary>2Ost track marks kept out of the scan (no recovered classification word).</summary>
    public int SpeedboardTrackmarks { get; private set; }
    /// <summary>Authored trackside objects kept out of the scan (classification word not
    /// recovered for their kind, e.g. trackmarks).</summary>
    public int UnplacedTrackObjects { get; private set; }
    /// <summary>The authored junction refresh controller (0x603220/0x4e3b8c) for this
    /// session; null when the map ships no authored junction records.</summary>
    public NativeJunctionController? Junctions { get; private set; }
    /// <summary>Authored junction records bound to the controller.</summary>
    public int JunctionRecords { get; private set; }
    /// <summary>Authored junction records refused by name (knot/node not in the authored
    /// route); they cannot be translated into a native branch.</summary>
    public int JunctionRecordsRefused { get; private set; }

    // Evidence surfaces for the receipt and the headless/shell acceptance.
    public int RouteLinks { get; private init; }
    public int RouteLinksAcquired { get; private init; }
    public int SectorBoards { get; private init; }
    public int PlacedObjects { get; private init; }
    public int BoundObjectIdentities { get; private init; }
    public int MapObjectLedgerEntries { get; private init; }
    public int SignalFeedObjects { get; private init; }
    public int UnboundSignals { get; private init; }
    public int UnboundSignalRecords { get; private set; }
    public int VehicleCount { get; private init; }
    public int SlackEvents { get { lock (_slackEvents) return _slackEvents.Count; } }
    /// <summary>The exact (car, engine-RNG variant) pairs dispatched by the decoded
    /// 0x53e10c handler, in event order. Acceptance uses this to prove each coupling command
    /// selected one of fx_slack0..2 through the RNG and not a deterministic rotation.</summary>
    public IReadOnlyList<(string Car,int Variant)> SlackEventLog
    {
        get { lock (_slackEvents) return _slackEvents.ToArray(); }
    }
    public int LastSignalChanges { get; private set; }
    public int SignalScheduleCount => _schedules.Count;
    public IReadOnlyList<NativeSignalScheduleOwner> SignalSchedules => _schedules;
    public int BaseRouteBytes { get; private init; }
    public bool Suspended { get; private set; }
    public string? SuspensionReason { get; private set; }
    /// <summary>Continuation rows that could not be restored without inventing ownership.
    /// Recorded by the restored path instead of silently dropping them.</summary>
    public List<string> ContinuationWarnings { get; } = [];

    /// <summary>Capture the installed native world's current continuation block: the world
    /// owners from the composition plus this session's clocks, RNG word, scene-load identity
    /// table and retained signal schedulers. The sidecar fingerprint is supplied by the caller
    /// that holds the loaded assets.</summary>
    public SnapshotNativeContinuation CaptureContinuation(string vehicleInputsSha256)
    {
        _readSignalSchedules?.Invoke();
        SnapshotNativeContinuation snapshot =
            World.CaptureNativeContinuationState(vehicleInputsSha256 ?? "");
        snapshot.World.SessionSeconds = _sessionClock.Seconds;
        snapshot.World.RandomState = _random.State;
        snapshot.World.OriginalRandom = _random.CaptureOriginal();
        snapshot.World.ObjectIdentities = new Dictionary<string, uint>(
            ObjectIdentities.Identities, StringComparer.Ordinal);
        snapshot.Signals = _schedules.Select(schedule => schedule.Capture()).ToList();
        snapshot.Junctions = Junctions?.CaptureState();
        snapshot.World.TrackTriggers=TrackTriggers?.Capture();
        snapshot.World.JunctionEvents83=World.CaptureNativeJunctionEvents83();
        if(_editedDomainPlan93 is{}edited93)snapshot.EditedDomains93=NativeEditedDomainCheckpoint93.Capture(edited93);
        return snapshot;
    }
    private NativeRemainingScenePlan93? _editedDomainPlan93;

    /// <summary>Names the absent producer owners of this session. These are the honest B2
    /// boundaries; each one is a real owner the normal window does not have yet, not a
    /// fixture that was silently substituted.</summary>
    private static readonly string[] Unsupported =
    [
        "world+0x20 scene publisher (0x131980): no per-object camera/oCoupling render owners " +
        "with Update/PostUpdate/Deadline/Destroy in the window, so SceneObjects stays real-empty.",
        "world+0xc24 named-event publishers (0x36193c): source profile MOTrackside windows " +
        "are registered over original rail-scan distances. Scenery internal/dynamic windows " +
        "and complete source-event VM delivery are still under normal-game acceptance.",
        "session live publisher 0x15610c (P1 live://button/playsession): no VM live surface, so " +
        "SessionActors/SessionPeriodic stay real-empty.",
        "Jet::ModifierUpdateTask pending flush 0x1890b8/0x189108: no modifier task owner; the " +
        "pending flag stays clear (the captured state is inert).",
        "message-router enable state: no decoded enable producer; the session routers are real " +
        "but stay disabled, so posts are dropped by the router's own gate instead of delivered " +
        "(the decoded signal notification pairs now address the scanning manager's own endpoint " +
        "through the real producer; delivery is the R10-NATIVE-2 boundary).",
        "manager+0x98 deferred owner: no per-manager script owner is bound, so the decoded " +
        "deferred action takes its absent-owner return (its captured static value is a native " +
        "address with no port analogue and is not fabricated).",
        "member+0x420 is independent source sound-active state, initially zero. Its live " +
        "producer remains to recover; it must not be relabelled as engine ignition. The " +
        "separate held-horn and current physics owners feed the installed audio seam.",
        "native audio seam (horn/engine/steam/announcement, I5): absent. The coupler-slack " +
        "trigger is wired to the real window AudioEngine; the rest of the seam is not installed.",
        "shared original RNG algorithm/seed helper recovered and bound for new sessions. " +
        "The application uses an explicit fixed seed; original startup host-clock seeding, " +
        "whole-game consumer order and original RNG save policy remain unproven. Older saves " +
        "retain their prior xorshift owner rather than changing their trajectories.",
        "manager merge priority (0x51fb1c) and the NativeManagerSplit break-endpoint split: " +
        "named preflight boundaries; the branch is dormant in normal captured play.",
        "scan registry boundary queue: the authored knot member lists are produced for the " +
        "0x5ff854 facing test, but the iterator's four-entry boundary queue stays empty - an " +
        "object delivered both from the queue and from its own link's intrusive list would trip " +
        "the decoded consecutive-repeat guard and truncate the scan. Route objects are walked " +
        "from their authored link's intrusive list instead.",
        "native readback bridge (I3-actor): the current native per-car coordinates/bodies, " +
        "bogie frames and manager/member speeds are mirrored into the application " +
        "speed/distance/pose fields and the rendered actors, and the applied manual DCC " +
        "demand is mirrored into the native manager stores. Since I4 the native continuation " +
        "block is the save's primary state (captured through this session's owners) and the " +
        "readback fields are only its application mirror; a save without the block keeps the " +
        "named legacy fallback on the application mover.",
        "native autopilot/junction control: the VM autopilot target is bound into the native " +
        "target policy (SyncScriptTargets, +0x21c/+0x224/+0x228/+0x22c) and the authored " +
        "junction controller publishes/invalidates branches and synchronises the fitted switch. " +
        "The Track-area bounds and a native MapObject pointer producer remain the named gaps; " +
        "the manual DCC demand and reverser are mirrored by the readback.",
        "scene-load map-object ledger coverage: the ledger binds the objects this session " +
        "assembles into its placed table (authored source_handle: signals, trackmarks, " +
        "tracksides). Junction/junction-lever/crossing records without a source_handle, and " +
        "turntable bOtt records, have no live assembled object yet, so a script " +
        "JunctionBase/Crossing/Turntable target naming one refuses by name; the captured " +
        "ids 34/4/150/379 are pinned in the lifecycle host, not fabricated here.",
        "native MapObject pointer producer for script targets: the sidecar target feed " +
        "carries the resolved route placement and class, not the native object pointer " +
        "(+0x21c), so Train.VmAutopilotTargetPointer has no producer yet. The pointer -> " +
        "ledger resolution is implemented and host-tested; the route-object-id path is the " +
        "one normal play currently feeds.",
        "scene-load ledger base: the ledger still rebuilds from each scene load as its base " +
        "set; since I4 the saved route-object-id -> identity table is restored into the same " +
        "ledger before any new allocation (ids and the ceiling stay consistent), so the ledger " +
        "itself continues.",
        "Buildable script targets: the decoded named-trigger lookup (0x789634) needs a second " +
        "script string argument through a live VM argument frame, and word1's +0x220 " +
        "attachment branch has no pose producer; both refuse by name.",
    ];

    private NativeNormalSession(NativeNormalSessionRequest request, NativeAuthoredRouteBinding route,
        NativeTrackObjectIdentities objectIdentities, NativeMapObjectIdentityMap mapObjects,
        NativeSignalAspectFeed signalFeed,
        NativeSignalNotificationProducer notifications, NativeContactNodeOwner contacts,
        NativeMessageRouter messageRouter, NativePostedMessages posted, NativeSessionRandom random,
        List<(string Car, int Variant)> slackEvents, SessionClock sessionClock,
        NativeFrameCount frameCount, NativeFrameStampCounter frameStamp,
        NativeProductionWorld nativeWorld, NativeNormalReadback readback,
        NativeProductionAudio? audio,
        int routeLinks, int routeLinksAcquired,
        int sectorBoards, int placed, int boundIdentities, int ledgerEntries, int feedObjects,
        int unboundSignals, int baseRouteBytes)
    {
        World = request.World;
        Origin = request.Origin;
        Route = route;
        ObjectIdentities = objectIdentities;
        MapObjectIdentities = mapObjects;
        SignalFeed = signalFeed;
        SignalNotifications = notifications;
        ContactNodes = contacts;
        _messageRouter = messageRouter;
        _posted = posted;
        _random = random;
        _slackEvents = slackEvents;
        _sessionClock = sessionClock;
        FrameCount = frameCount;
        FrameStamp = frameStamp;
        NativeWorld = nativeWorld;
        Readback = readback;
        Audio = audio;
        RouteLinks = routeLinks;
        RouteLinksAcquired = routeLinksAcquired;
        SectorBoards = sectorBoards;
        PlacedObjects = placed;
        BoundObjectIdentities = boundIdentities;
        MapObjectLedgerEntries = ledgerEntries;
        SignalFeedObjects = feedObjects;
        UnboundSignals = unboundSignals;
        BaseRouteBytes = baseRouteBytes;
        // The audio status is the one producer line whose content depends on what the
        // window actually bound: a bound seam keeps the content gaps named, an unbound seam
        // names the missing owner instead of implying audio work is installed.
        var unsupported = new List<string>(Unsupported);
        int audioIndex = unsupported.FindIndex(p =>
            p.StartsWith("native audio seam", StringComparison.Ordinal));
        if (audio is not null)
        {
            string line =
                "native audio seam (I5): bound once to the window AudioEngine. Engine bed: " +
                "legacy TrainAudioSystem (native engine_loop.wav is a named unsupported " +
                "content branch: " + audio.EngineLoopReports.Count + " per-powered-car " +
                "reports, 0 native voices). Horn: native step 11 through the existing " +
                "horn:player instance. Slack/track: native seam. Points/junction-bump/" +
                "crossing-bell stay as named boundaries on the audio owner. Legacy classes " +
                "suppressed: " + audio.Ownership.LegacySuppressed + ".";
            if (audioIndex >= 0) unsupported[audioIndex] = line;
            else unsupported.Add(line);
        }
        NamedUnsupportedProducers = unsupported;
        VehicleCount = World.Trains.SelectMany(t => t.Vehicles).Count();
    }

    /// <summary>Compose and install the normal native world for one fresh session.
    ///
    /// All validation that can refuse without mutating the world runs first. Mutating steps
    /// are the authored geometry binding and the composition itself; a failure after them
    /// leaves the session's initial binding retained (the owners refuse a second bind, which
    /// is what stops a silent double composition).</summary>
    public static NativeNormalSession Start(NativeNormalSessionRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(request.World);
        ArgumentNullException.ThrowIfNull(request.Assets);
        ArgumentNullException.ThrowIfNull(request.Host);
        var world = request.World;
        bool restored = request.Origin == NativeNormalSessionOrigin.Restored;
        if(request.DetachedPublication86&&!restored)throw new InvalidDataException("Detached publication is an actual restored-candidate lifecycle, never a fresh source initializer.");
        using IDisposable? spanRestore=restored?world.SuppressNativeSpanDerailment():null;
        if (restored && request.Restored is null)
            throw new InvalidDataException(
                "A restored native session requires the saved native continuation block.");
        if (!restored && request.Restored is not null)
            throw new InvalidDataException(
                "A fresh native session must not consume a saved native continuation block.");
        if (restored)
            // This session IS the ordinary restore path: it owns the post-composition clone
            // and deferred-owner lifecycle, so it authorizes the saved split-manager restore.
            NativeContinuation.ValidateForRestoreWithSceneryProof98(request.Restored!,world,request.Assets,
                allowActiveClones:true,request.SceneryAppend98);
        if (world.NativeWorld is not null)
            throw new InvalidOperationException(
                "The native world is already installed on this session; do not compose it twice.");
        if (world.AuthoredGeometry is not null || world.AuthoredInitialInputs is not null)
            throw new InvalidOperationException(
                "Authored initial geometry is already bound on this world; a second composition " +
                "would fork the identity pool and the owner graph. A fresh session needs a " +
                "fresh TrainSim.");
        var pool = world.IdentityPool;
        if (pool is null || pool.Ceiling == 0)
            throw new NotSupportedException(
                "No producer bound for the object identity floor: this map ships no " +
                "native_session_ids.json session ceiling (the scene's session id artifact), so " +
                "the world cannot allocate object, vehicle and manager identities without " +
                "colliding with unrecorded predecessor ids.");

        var assets = request.Assets;
        if(assets.RouteQuickDrive115 is not null)world.BindRouteQuickDriveDomain115(assets);
        bool includeProfileObjects=LegacyAuthoredProfilePolicy.UseAuthoredProfileObjects(assets,request.Restored);
        if(!world.DriverCommandAssets.Initialized)
            world.DriverCommandAssets.InitializeScene115(assets);
        request.Host.SignalRuntime?.BindDriverCommandAssetOwner(world.DriverCommandAssets);
        var source = assets.AuthoredRoute
            ?? throw new NotSupportedException(
                "No producer bound for the authored route source: the loaded scene has no " +
                "authored_route record, so initial geometry and the track-object registry " +
                "cannot be bound.");
        var terrain = assets.AuthoredTerrain
            ?? throw new NotSupportedException(
                "No producer bound for the authored terrain source: the loaded scene has no " +
                "authored_terrain record, so the route sector owner and projection cannot be " +
                "constructed.");
        if (assets.SourceBridgeSpecifications is null)
            throw new NotSupportedException(
                "No producer bound for the loaded source BridgeSpecs: the route projection " +
                "owners cannot be derived without them.");
        if (assets.NativeVehicleInitialInputs is null && assets.RouteQuickDrive115 is null &&
            assets.NativeRemainingPlan93 is null && assets.HighlandProfile498 is null)
            throw new NotSupportedException(
                "No producer bound for the authored vehicle inputs: the scene ships no " +
                "native_vehicle_inputs.json sidecar, so initial geometry cannot be bound.");
        string mapDir = Path.Combine(assets.AssetsDir, "maps", assets.MapId);
        string routePath = Path.Combine(mapDir, "authored_route.trk");
        if (!File.Exists(routePath))
            throw new NotSupportedException(
                "No producer bound for the authored route bytes: '" + routePath + "' is missing, " +
                "so initial branches and the route fingerprint cannot be bound.");
        byte[] routeBytes = UserTrackSourceInput93.ReadRouteBytes(assets);
        string routeHash = Convert.ToHexString(
            System.Security.Cryptography.SHA256.HashData(routeBytes)).ToLowerInvariant();
        if (!string.Equals(routeHash, source.Sha256, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException(
                "The authored route bytes do not match the loaded source fingerprint " +
                source.Sha256 + "; refusing to bind initial branches from another route.");
        // Named absence checks for the authored sources the object-services assembly needs,
        // so a map that ships without them refuses by producer name rather than a raw IO
        // exception.
        if (!File.Exists(Path.Combine(mapDir, "scenery_assembly.json")))
            throw new NotSupportedException(
                "No producer bound for the authored asset mesh table (" + mapDir +
                "/scenery_assembly.json): the classification word for placed objects cannot " +
                "be derived without it.");
        if (!File.Exists(Path.Combine(mapDir, "trackside_scripts.json")))
            throw new NotSupportedException(
                "No producer bound for the authored trackside objects (" + mapDir +
                "/trackside_scripts.json): there is no placed-object table for identities, " +
                "signal policy or restoration speeds.");
        if (assets.NativeRemainingPlan93 is null && !File.Exists(Path.Combine(mapDir, NativeSpeedboards.FileName)))
            throw new NotSupportedException(
                "No producer bound for the authored speedboard source (" + mapDir + "/" +
                NativeSpeedboards.FileName + "): the restriction-speed store would have no " +
                "authored limit, and a default speed is not invented.");

        // TrackStretch scenery-object ownership is separate from its spline
        // definition: crossings/turntables share an authored owner, and ordinary
        // links have an explicitly initialized null owner.
        using var startTiming97f11 = new LoadTiming("native world composition");
        var compositionStep97f11 = System.Diagnostics.Stopwatch.StartNew();
        void RecordCompositionStep97f11(string label)
        {
            Console.WriteLine($"loading: {label}: {compositionStep97f11.Elapsed.TotalMilliseconds:F1} ms");
            compositionStep97f11.Restart();
        }
#if TRAINZLAB_SURVEYOR_90S1
        world.BindEditedIndustrySources98(assets, source, mapDir);
#endif
        var resources = new NativeRouteResourceOwner(source);
        var acquisition = NativeRouteResourceAcquisition.Initialize(resources, assets);
        if (!acquisition.Complete)
            throw new NotSupportedException(
                "No producer bound for " + acquisition.Unacquired + " of " + acquisition.Links +
                " authored scenery-track owner binding(s): the scene has no loaded placed shape for " +
                "owner kuid(s) " + string.Join(", ", acquisition.MissingKuids.Take(4)) +
                (acquisition.MissingKuids.Count > 4 ? ", ..." : "") +
                ". FromLiveScene refuses a partially initialized route.");
        // The scene decodes every terrain board; admit them as the resident set (not a
        // streaming policy - the window loads whole scenes).
        var sectors = new NativeRouteSectorOwner(source, terrain);
        var admission = NativeRouteSectorAdmission.AdmitAll(sectors, terrain);
        if (!admission.Complete)
            throw new InvalidDataException(
                "Terrain board admission is incomplete: " + admission.Admitted + " of " +
                admission.Grids + " decoded boards admitted.");
        RecordCompositionStep97f11("native route resource and sector admission");
        // The authored junction records (trackside_scripts.json): authored knot id + fitted
        // junction node + world position. They are the join the refresh controller uses to
        // translate between the authored branch and the fitted switch the window/VM read.
        NativeJunctionSourceResult junctionSources;
        using (new LoadTiming("native junction rows")) junctionSources = NativeCompletionBindings93.JunctionSources(assets,source);
        NativeJunctionController? junctionController = null;
        var route = NativeAuthoredRouteBinding.FromLiveScene(assets, routeBytes, resources,
            sectors, new HashSet<uint>(), (knot, branch) =>
            {
                // The production authored-junction refresh receiver: curve invalidation plus
                // the fitted switch synchronisation, owned by this session's controller.
                if (junctionController is null)
                    throw new NotSupportedException(
                        "The authored junction refresh receiver was called before the session " +
                        "bound its controller (knot " + knot + ", branch " + branch + ").");
                junctionController.Refresh(knot, branch);
                world.PublishSourceJunctionChange83(knot);
            });
        if(world.Network.Turntables is TurntableNetwork tables)
            route.Route.Turntables=new NativeTurntableTrackAdapter20261104(tables,assets,source.Links);
        junctionController = new NativeJunctionController(route, junctionSources.Records, () => world.Network, assets);
        // Restore the CURRENT point bytes before sampling any restored authored coordinates.
        // Older native/v1 saves carry fitted rows; recover their constraints without changing
        // the outer save schema. Fresh sessions mirror the original bytes immediately.
        if (restored)
        {
            var pointState = request.Restored!.Junctions ?? junctionController.RecoverLegacyState(
                world.Network.ExplicitSwitchDirections.ToDictionary(
                    p => ((int)(p.Key >> 32), (int)(p.Key & 0xffffffff)), p => p.Value));
            junctionController.RestoreState(pointState,synchroniseFitted:!request.DetachedPublication86);
        }
        else if (assets.NorthbayFirstSave98 is { } northbayFirstSave)
        {
            var sourcePoints = northbayFirstSave.Points.Values.ToDictionary(row => row.LegacyKnotId);
            var livePoints = junctionController.CaptureState();
            if (livePoints.Branches.Count != sourcePoints.Count ||
                livePoints.Branches.Any(point => !sourcePoints.ContainsKey(point.Knot)))
                throw new InvalidDataException("The original Northbay first-save points do not cover the live junction owners.");
            foreach (var point in livePoints.Branches) point.Branch = sourcePoints[point.Knot].Branch;
            junctionController.RestoreState(livePoints);
        }
        else if ((assets.HighlandSavedJunctions98 ?? assets.HighlandProfile498?.JunctionBranches ??
            assets.NativeRemainingPlan93?.ProfileJunctionBranches98) is { Count: >0 } points98)
        {
            var initial=junctionController.CaptureState();
            foreach (var point in initial.Branches)
                if (points98.TryGetValue(point.Knot,out sbyte branch)) point.Branch=branch;
            junctionController.RestoreState(initial);
        }
        else junctionController.SynchroniseCurrentState();

        RecordCompositionStep97f11("native route binding and points");
        // The single fresh-session initial binding: authored geometry, physical membership
        // and the per-car control owners. The restored path binds the save's CURRENT authored
        // coordinates through the same owner graph; it never re-applies the initial seeds.
        if (restored)
            world.BindAuthoredRestoredGeometry(assets, route, request.Restored!);
        else
            world.BindAuthoredInitialGeometry(assets, route, assets.HighlandSavedRoster98
                ? AuthoredSeedCoordinateKind.Resolved : AuthoredSeedCoordinateKind.Raw);
        // The drawn rails differ in arc length from the raw source domain. The
        // solver must measure the same rigid body/coupler frames the scene draws;
        // otherwise a zero native gap can leave a visible gap on a curve.
        var contactsOnRails=new NativeDrawnVehicleContacts(assets,world);
        world.AuthoredGeometry!.Geometry.PhysicalContactPoint=contactsOnRails.Point;
        world.AuthoredGeometry.Geometry.ConstrainPredictedContacts=contactsOnRails.Constrain;
        if(!restored)contactsOnRails.SettleInitial();
        world.LiveVehicleContacts=new NativeLiveVehicleContacts(world);
        // One persistent manager membership/identity graph over the same world.
        var membership = world.BindNativeManagerMembership(() => world.FrameWord);
        // The specification frame's tare mass is a real loaded car spec; the composition
        // seeds the motion samples from it and refuses a zero mass. A restored session keeps
        // the SAVED specification value (applied below) but the same loaded spec must exist.
        foreach (var train in world.Trains)
            foreach (var car in train.Vehicles)
            {
                if (car.Spec is null || car.Spec.Source == "fallback" || !(car.Spec.MassKg > 0f))
                    throw new NotSupportedException(
                        "No producer bound for the real physics specification of car '" +
                        car.SourceKey + "' (name '" + car.Name + "'): the loaded catalog only " +
                        "has a documented fallback, whose tare mass cannot seed the native " +
                        "specification frame.");
                if (!membership.MemberState.TryGetValue(car, out var memberState))
                    throw new InvalidDataException(
                        "Native membership has no member state for car '" + car.SourceKey + "'.");
                if (!restored) memberState.Specification.Value2d0 = car.Spec.MassKg;
            }
        if (restored)
        {
            // Retained member stores (connected mode, manager link, specification frame) and
            // every manager scalar store, restored into the real owners before composition.
            NativeContinuation.ApplyMembership(world, request.Restored!);
            NativeContinuation.ApplyManagers(world, request.Restored!);
        }

        RecordCompositionStep97f11("native initial vehicles");
        // Product/cargo mass: the per-vehicle queue load from the car's own loaded physics
        // record (the same source the captured 52,030 kg on 18 Outback cars comes from).
        var physics = VehiclePhysicsLibrary.Load(assets.AssetsDir);
        if (!physics.Loaded)
            throw new NotSupportedException(
                "No producer bound for the product/cargo mass: " + physics.Status +
                " (expected " + VehiclePhysicsLibrary.LedgerRelativePath + ").");
        var random = new NativeSessionRandom();
        if (restored)
        {
            if (request.Restored!.World.OriginalRandom is { } originalRandom)
                random.RestoreOriginal(originalRandom);
            else
                random.RestoreState(request.Restored!.World.RandomState);
        }
        var productCatalog=new NativeProductCatalog(assets.AssetsDir);
        productCatalog.BindInstanceCargoRandom98(random, restored);
        productCatalog.BindQueueFreeWagons98(assets.PreparedVehicles98);
        if (assets.HighlandProfile498 is { } highlandCargo)
        {
            var highlandCargoCars = world.Trains.SelectMany(train => train.Vehicles).Where(car => car.AuthoredSeed is not null)
                .ToDictionary(car => (car.SourceConsistIndex, car.SourceVehicleIndex));
            for (int train = 0; train < highlandCargo.Fleet.Count; train++)
            for (int ordinal = 0; ordinal < highlandCargo.Fleet[train].Count; ordinal++)
            {
                var car = highlandCargoCars[(train, ordinal)];
                productCatalog.AdoptProfileCargo98(car.Dynamics ?? throw new InvalidDataException("Missing Highland cargo owner."),
                    car.Spec, highlandCargo.Cargo[highlandCargo.Fleet[train][ordinal].Vehicle.Source.Actor]);
            }
        }
        var preparedProductOwners98 = assets.PreparedVehicles98.Select(vehicle => vehicle.Template.Kuid).ToHashSet(StringComparer.Ordinal);
        double ProductMassOf(TrainVehicle car)
        {
            if (string.IsNullOrEmpty(car.Spec.Traincar))
                throw new NotSupportedException(
                    "No producer bound for the product queue of car '" + car.SourceKey +
                    "': its loaded specification carries no traincar kuid, so no physics-ledger " +
                    "record can be resolved.");
            if (physics.Find(car.Spec.Traincar) is null && !preparedProductOwners98.Contains(car.Spec.Traincar) &&
                car.Spec.PreparedSteam98 is null)
                throw new NotSupportedException(
                    "No producer bound for the product queue of car '" + car.SourceKey +
                    "' (traincar '" + car.Spec.Traincar + "'): the physics ledger has no record " +
                    "for that car. A zero would understate its cargo.");
            var dynamics=car.Dynamics??throw new InvalidDataException("No physical product owner for "+car.SourceKey);
            return (dynamics.Products??productCatalog.Bind(dynamics,car.Spec)).Mass();
        }

        // The gate-1 object services, assembled from the scene's own route objects and the
        // VM host's signals. One identity table and the one session identity pool.
        var objectIdentities = new NativeTrackObjectIdentities(pool);
        if (restored && request.Restored!.World.ObjectIdentities.Count > 0)
        {
            // The scene-load ledger's identities are allocated from this same pool in a
            // deterministic (ordinal) order, so restoring the saved mapping hands every
            // authored object the id it had at save time; new allocations continue above the
            // saved ceiling.
            if (request.Restored.IdentityCeiling != pool.Ceiling)
                throw new InvalidDataException(
                    "Saved native continuation identity ceiling " +
                    request.Restored.IdentityCeiling + " does not match the bound pool " +
                    pool.Ceiling + ".");
            objectIdentities.Restore(request.Restored.World.ObjectIdentities,
                request.Restored.IdentityCeiling);
        }
        var contactData97f11 = DriverContacts97f11.TryGet(assets, source);
        NativeAuthoredClassification classification;
        using (new LoadTiming("native scenery classification"))
            classification = contactData97f11?.Classification ?? LoadAuthoredClassification98(assets, mapDir);
        int registryVersion=request.Origin==NativeNormalSessionOrigin.Fresh?(includeProfileObjects?5:2):
            request.Restored?.PhysicalContacts?.Registry?.Version??1;
        TracksideObjectLoadResult trackside;
        using (new LoadTiming("native trackside registry source"))
            trackside = TracksideObjectSource.Load(assets, source,registryVersion<4,registryVersion>=5);
        var placed = new Dictionary<string, TracksideObject>(StringComparer.Ordinal);
        foreach (var actor in trackside.Objects.Concat(includeProfileObjects?NativeProfileObjects.Tracksides(assets,route):[]))
            if (!placed.TryAdd(actor.Id, actor))
                throw new InvalidDataException(
                    "Duplicate authored trackside object id '" + actor.Id + "'.");
        if(registryVersion>=3)
            foreach(var actor in contactData97f11?.Junctions ?? NativeJunctionContactSources83.Load(assets))
                if(!placed.TryAdd(actor.Id,actor))throw new InvalidDataException("Duplicate original Junction contact actor.");
        RecordCompositionStep97f11("native physics products and trackside identities");
        var signalFeed = new NativeSignalAspectFeed(request.Host.Signals);
        // The restored host has already adopted its committed decisions. Paused
        // script consumers can query native policy before the first world frame.
        // Apply only real Decided rows; an unknown aspect remains unavailable.
        if(restored&&request.Host.SignalRuntime is{}restoredSignalHost95)
            signalFeed.ApplyFrame(restoredSignalHost95.States);
        var messageRouter = new NativeMessageRouter();
        var posted = new NativePostedMessages(messageRouter.Services);
        var notificationSender = new NativePostedMessages.Sender
        {
            Identity = 0,
            Router = posted,
        };
        world.BindSourcePostedSender(notificationSender);
        // The decoded pair's manager destination is supplied per scanning manager below
        // (HandlerFor); this legacy shape keeps its naming refusal for the non-manager path.
        var notifications = new NativeSignalNotificationProducer(notificationSender,
            id => objectIdentities.For(id),
            () => throw new NotSupportedException(
                "The legacy session-wide manager endpoint has no destination: the decoded " +
                "signal notification pair is posted through the scanning manager's own " +
                "endpoint (HandlerFor), never a session-wide placeholder."));
        // Scene has already decoded and attached these source records.
        // The track-line owner consults the attached network before its fallback.
        world.BindTrackLineOwnerRecords(!restored && assets.RouteQuickDrive115 is not null &&
            assets.MapId == NativeRouteContent111.Rosworth && PreparedGeometry97f11.IsImmutableDriver(assets) &&
            world.Network.Turntables is TurntableNetwork attachedTables
                ? attachedTables.Tables.Select(table => table.Record)
                : TurntableRecord.LoadFromMap(assets));
        bool legacySourceImport=request.LegacySourceImport83;
        bool constructSourceGraph=LegacyNativeGraphAdmission83.ConstructSourceGraph(
            legacySourceImport,request.LegacyGraphOnlyImport83,restored,includeProfileObjects,request.Restored);
        var junctionScriptBinding=(constructSourceGraph||request.Restored?.World.TrackGraph?.Junctions is not null)
            ?world.BindSourceJunctionScripts(assets,route,junctionController):null;
        world.InitializeNativeTrackGraphWithSceneryProof98(constructSourceGraph,request.Restored?.World.TrackGraph,
            junctionScriptBinding,request.SceneryAppend98);
#if TRAINZLAB_SURVEYOR_90S1
        if (request.Restored?.World.TrackGraph is null && world.SourceTrackGraph is { } markerGraph98)
            TrackPriorityMarkerState98.RestoreGraph(assets, markerGraph98);
#endif
        using (new LoadTiming("native track navigation")) world.BindNativeTrackNavigation(assets);
        RecordCompositionStep97f11("native track graph and navigation");
        var contacts = new NativeContactNodeOwner(
            handle => route.Route.TryLength(handle, out float length) ? length : null, pool,world.SourceTrackGraph);
        var speedboards = new Dictionary<string,float>(NativeSpeedboards.SpeedTable(
            contactData97f11?.Speedboards ?? NativeSpeedboards.Load(assets)),StringComparer.Ordinal);
        foreach(var actor in includeProfileObjects?assets.AuthoredObjects:[])
            if(actor.SpeedMps is{} limit)speedboards.Add(actor.RouteObjectId,limit);
        // The authored speed sign placements: 2Ost records carry their saved authored
        // coordinate, so the signs are registry objects with the authored limit, not a
        // projected position.
        var speedboardLoad = contactData97f11?.SpeedboardPlacements ?? NativeSpeedboardPlacements.Load(assets, source);
        var speedboardById = speedboardLoad.Placements.ToDictionary(p => p.Id, StringComparer.Ordinal);
        world.BindSourceMapTargetRegistry83(registryVersion);
        var registryPlacements = LoadContactRegistryPlacements(assets,includeProfileObjects,registryVersion>=2,registryVersion>=3,registryVersion<4,registryVersion>=5).ToList();
        var extraClassifications = new Dictionary<string, ulong>(StringComparer.Ordinal);
        int unplacedTracksides = placed.Values.Count(actor=>actor.Kind is not ("signal" or "trackside" or "trackmark" or "trigger" or "speedboard"));
        foreach (var placement in speedboardLoad.Placements)
            extraClassifications[placement.Id] = placement.Classification;
        // Native identities for every registry object, allocated from the one session pool
        // in ordinal order (never a second domain). The assembly's map-object ledger keeps
        // its own placed ledger for script targets; speedboards have no decoded native
        // MapObject class and are not added to it.
        objectIdentities.Bind(registryPlacements.Select(p => p.Id));
        var cars = world.Trains.SelectMany(t => t.Vehicles).ToArray();
        var carsByKey = cars.ToDictionary(c => c.SourceKey, StringComparer.Ordinal);
        TrainVehicle? CurrentCar(string id)=>world.LiveVehicleContacts?.VehicleWithSourceKey(id)??
            carsByKey.GetValueOrDefault(id);
        NativeTrackCoordinate? CoordinateOf(string id)
            => placed.TryGetValue(id, out TracksideObject? actor) ? actor.Coordinate
                : speedboardById.TryGetValue(id, out NativeAuthoredPlacement? placement) ? placement.Coordinate
                : CurrentCar(id)?.SourceGeometry?.Coordinate;
        NativeAuthoredFacing facing;
        using (new LoadTiming("native trackside facing")) facing = NativeAuthoredFacing.FromRoute(route, registryPlacements, CoordinateOf);
        var vehicleWords = cars.ToDictionary(c => c.SourceKey,
            _ => NativeAuthoredClassification.VehicleWord, StringComparer.Ordinal);
        Func<string, ulong> obstacleFlags = id =>
        {
            if (placed.TryGetValue(id, out TracksideObject? actor))
                return classification.ForObject(actor);
            if (speedboardById.TryGetValue(id, out NativeAuthoredPlacement? board))
                return board.Classification;
            if(extraClassifications.TryGetValue(id,out ulong boundaryWord))return boundaryWord;
            if (vehicleWords.TryGetValue(id, out ulong word)) return word;
            if(CurrentCar(id)is not null)return NativeAuthoredClassification.VehicleWord;
            throw new KeyNotFoundException(
                "No authored classification word for obstacle candidate '" + id + "'.");
        };
        var obstacles = new NativeAuthoredObstacles(obstacleFlags,
            id => speedboards.TryGetValue(id, out float limit) ? limit : 0f,
            facing, signalFeed, id =>
            {
                if (CurrentCar(id)is not {} car) return null;
                uint manager = world.NativeManagerIdentityOf(car);
                var offsets = car.SourceGeometry?.Offsets;
                return new NativeAuthoredObstacles.VehicleFacts(manager,
                    car.Spec is not null, offsets?.FrontCoupler ?? 0f, offsets?.RearCoupler ?? 0f);
            },
            id => CurrentCar(id)?.NativeIdentity??(objectIdentities.TryFor(id, out uint native) ? native : 0u));
        // The scene-load ledger for the real placed objects; ids come from the same
        // NativeTrackObjectIdentities table ObjectServices.Identity reads.
        var mapObjects = new NativeMapObjectIdentityMap();
        var assembled = NativeObjectServicesAssembly.Build<TrainVehicle>(
            objectIdentities, mapObjects, placed, classification, signalFeed, notifications, contacts,
            (track, name) => DebugLog.Add(DebugSeverity.Info, "contact", name),
            (kind, track) => DebugLog.Add(DebugSeverity.Info, "contact-erase", kind),
            speedboards,
            (state, id) => facing.Facing(state, id),
            obstacles.Produce,
            vehicleWords,
            id => CurrentCar(id)?.NativeIdentity??0u,
            extraClassifications,
            id=>CurrentCar(id)is {} car?(NativeAuthoredClassification.VehicleWord,car.NativeIdentity):null);
        if (classification.HasBufferSpeeds98)
            assembled.Services.BufferSpeed98 = id =>
                placed.TryGetValue(id, out var actor) ? classification.BufferSpeed98(actor.AssetKuid) : null;
        using (new LoadTiming("native source junction owners"))
            world.BindSourceJunctionTargets83(assets, objectIdentities, mapObjects);
        using (new LoadTiming("native physical signal owners"))
            world.BindSignalQueryPhysicalOwners83(assets, objectIdentities, mapObjects);
        if (request.Host.SignalRuntime is { IsInProcess83: true } logicalQueryHost92)
            using (new LoadTiming("native logical signal classes"))
                world.BindSignalQueryLogicalClasses92(logicalQueryHost92.PrepareSignalQueryLogicalClasses92());
        if (registryVersion >= 3)
            using (new LoadTiming("native manager boundaries"))
                foreach (var row in world.BindManagerSourceBoundaries83())
                    extraClassifications.Add(row.Key, row.Value);
        if(world.SourceTrackGraph is {} sourceGraph)
        {
            assembled.Services.ContactOwner=sourceGraph.ManagerContacts;
            assembled.Services.ContactMessageForManager=sourceGraph.PublishContact;
        }
        // Identity-floor consistency: every id the ledger handed to a placed object came
        // from this pool, so the session ceiling must be above the ledger's highest id. A
        // restored session pre-loads the saved route-object-id -> identity table into this
        // ledger above (before any new allocation) and validates the same ceiling.
        mapObjects.ValidatePoolCeiling(pool.Ceiling);

        // The frame owners and the SecondPost tail inputs. Every value below is either the
        // real live owner or the captured/dormant value with the absent producer named above.
        RecordCompositionStep97f11("native registry and signal services");
        var frameCount = new NativeFrameCount(restored ? request.Restored!.World.FrameCount : 0);
        var frameStamp = new NativeFrameStampCounter(restored ? request.Restored!.World.FrameStamp : 0);
        var soundSpecifications=new NativeSoundSpecification(assets.AssetsDir);
        soundSpecifications.IncludePrepared98(assets.PreparedVehicles98);
        var steamCatalog = new NativeSteamRuntimeCatalog(assets.AssetsDir);
        steamCatalog.IncludePrepared98(assets.PreparedVehicles98);
        NativeSoundSpecification.MemberFlags SoundFlags(TrainVehicle car)
        {
            if (car.Spec.NumberedSteamAudio98 is { } steam)
                return NativeSoundSpecification.Initialize(steam.Profile, 0);
            if (soundSpecifications.TryGetPreparedDiesel98(car.Spec.Traincar, out var authoredSound))
                return NativeSoundSpecification.Initialize(authoredSound, 0);
            // Prepared stock without a source-resolved EngineSoundSpec retains the existing passive/electric flags.
            if (preparedProductOwners98.Contains(car.Spec.Traincar) && car.Spec.PreparedSteam98 is null)
                return NativeSoundSpecification.Initialize(null, 0);
            if(!soundSpecifications.TryGetForTraincar(car.Spec.Traincar,out var profile))
                throw new NotSupportedException("No audited EngineSoundSpec for traincar '"+car.Spec.Traincar+"'.");
            // Original construction leaves independent member+420 clear. It is
            // not ignition; full native save/reload also recreates that raw byte.
            return NativeSoundSpecification.Initialize(profile,0);
        }
        var preparedEngineTransitions98 = assets.PreparedVehicles98
            .Where(vehicle => vehicle.ElectricAudio is not null || vehicle.DieselAudio is not null)
            .Select(vehicle => vehicle.Template.Kuid).ToHashSet(StringComparer.Ordinal);
        var slackEvents = new List<(string Car, int Variant)>();
        var sessionClock = new SessionClock();
        // ONE production audio seam over the window's real AudioEngine (I5). It is built
        // before the composition so the decoded engine/horn/steam/announcement delegates are
        // bound when the first frame runs; the same instance is returned on the session for
        // the window's H input and the native manager row's track requests.
        var audio = request.Host.Audio is { } audioHost
            ? NativeProductionAudio.Bind(audioHost, world)
            : null;
        var secondPost = new NativeSecondPostInputs
        {
            EngineControls = car =>
            {
                var state = new NativeEngineControlsState();
                // +0x1f8 / +0x200: the loaded engine specification's authored fuel mass is
                // the captured 6,215,600 on the powered cars and 0 on the others; the raw
                // word is the captured 4 exactly on the cars whose fuel mass is nonzero.
                if (car.Spec.Engine is { } engine && engine.FuelMassKg > 0f)
                {
                    state.Word1f8Receiver(4u);
                    state.FuelReceiver(engine.FuelMassKg);
                }
                return state;
            },
            HasPreparedEngineTransitions98 = car => preparedEngineTransitions98.Contains(car.Spec.Traincar),
            EngineStarted = car => SoundFlags(car).IsRamping,
            EngineFading = car => SoundFlags(car).IsFading,
            EngineSpeedup = car => SoundFlags(car).Speedup,
            // Original SteamEngineControls initializer0x885720, terminal
            // store0x886150: successful source steam binding sets core+0x18,
            // whose embedded member+0x408 alias is exactly member+0x420.
            // Generic core construction starts it at0. The current recovered
            // steam catalog has the valid spec/bogie bindings required here;
            // full native allocation/lifecycle remains a separate owner.
            SoundActive = car => car.Spec.Engine?.Kind=="steam-engine"?(byte)1:(byte)0,
            SteamCatalog = steamCatalog,
            ProductCatalog=productCatalog,
            // member+0xb24 is a live per-frame input now: the window's held horn input for
            // the active consist drives SecondPost's step-11 enter/leave gate, and the bound
            // seam is the only caller of AudioEngine.StartHorn/ReleaseHorn for that instance.
            HornValue = request.Host.HornValue ?? (car => car.NativeHornDemand),
            BellOn = request.Host.BellOn ?? (_ => (byte)0),
            MemberBellOn83 = request.Host.MemberBellOn83,
            PhysicsChannel = _ => 0,
            WorldInteractionMode = () => world.WorldSettings.DerailLevel,
            WorldQueueBusy = () => 0,
            RandomUnit = () => random.Unit(),
            // No per-manager script owner is bound (manager+0x98); the decoded deferred
            // action's absent-owner branch returns without fabricating the captured static
            // value, which is a native address with no port analogue.
            DeferredSlot = _ => new NativeManagerDeferredSlot(),
            AudioGate = () => (byte)(request.Host.AudioEnabled?.Invoke() == true ? 0 : 1),
            AudioClock = request.Host.AudioClock ?? new Func<double>(() => sessionClock.Seconds),
            // The stepped-level helpers 0x51dc90/0x51de18 read the world frame time at native
            // 0xF26450 as a single-precision float. That owner is the composed world's frame
            // time (the same value the publication batch and the continuation carry), not the
            // session seconds float: it is the clock the original's setter actually steps on.
            Clock = () => (float)world.FrameTime.Seconds,
            SlackVariant = () => random.Variant(3),
            SlackEnabled = _ => 1,
            PlaySlack = (car, variant) =>
            {
                lock (slackEvents) slackEvents.Add((car.SourceKey, variant));
                // One slack player: the bound seam's AudioEngine path when it exists, else the
                // host's own listener (headless/test hosts). Never both.
                if (audio is not null) audio.PlaySlack(car, variant);
                else request.Host.PlaySlack?.Invoke(car, variant);
            },
        };
        // Fresh authored contexts use the original world registration/local
        // client producer. Saves which predate this optional owner retain the
        // absent reference they actually had; no driver gate is forced live.
        RecordCompositionStep97f11("native service catalogues and audio");
        world.InitializeNativeDriverOwnership(!restored&&includeProfileObjects,
            request.Restored?.World.DriverOwnership);
        NativeProductionWorld nativeWorld;
        BindOffTrackOwners(world,assets,random);
        if(restored)world.StageNativeDetachedRestore(request.Restored!);
        try
        {
            // The normal session is the production owner of the decoded committed-speed
            // publication (+0x410 momentum/mass and the per-car source speed): enable it
            // before the first frame so the manager main phase and the readback both read
            // the frame's committed native result.
            world.PublishCommittedSpeedsEnabled = true;
            // The authored route objects the manager registries/iterators must walk (signals,
            // tracksides, authored speed signs). Bound before composition: the per-manager
            // registry publication and the iterator's classification table take it from here.
            world.BindAuthoredTrackObjects(registryPlacements);
            nativeWorld = world.ComposeNativeWorld(request.Host.Paused, assembled.Services,
                productMass: ProductMassOf, frameStampCounter: frameStamp,
                secondPostInputs: secondPost, frameCount: frameCount,
                audioSeam: audio?.Seam,
                driverCamera: request.Host.DriverCamera, mapObjects: mapObjects);
        }
        catch
        {
            // The composed owners belong to the sim and are retained (a second composition is
            // refused); the session's own message owners must not leak on a refused compose.
            audio?.Dispose();
            try { posted.RetireQueued(); }
            catch (AggregateException error)
            {
                DebugLog.Add(DebugSeverity.Warning, "native-world",
                    "posted-message retirement after a refused compose reported: " +
                    error.Message);
            }
            world.PublishCommittedSpeedsEnabled = false;
            messageRouter.Dispose();
            throw;
        }

        // Post-composition world owners for a restored session: the WorldList slot state, the
        // world permission/DriverView stores, the frame time and the posted-message queues.
        // Validation happens before any store; the named unsupported branches (active split
        // clones, a populated deferred-owner set) were refused before the composition ran.
        RecordCompositionStep97f11("native production world assembly");
        world.BindNativeCabControls(assets);
        var animationResources = PreparedGeometry97f11.DriverAnimationResources(assets);
        world.ConfigureVehicleAnimations(animationResources.Animations, animationResources.Visibility);
        if (restored) world.ApplyNativeWorldContinuation(request.Restored!);
        else if (assets.NativeRemainingPlan93 is { } editedVehicles)
        {
            var numberOwners = nativeWorld.MovementWorldOrder.ToDictionary(car => (car.SourceConsistIndex, car.SourceVehicleIndex));
            foreach (var member in editedVehicles.Vehicles.Members)
                if (member.Source.ReadRunningNumberField98() is { Length: > 0 } field)
                    world.ImportOriginalRunningNumberField129(numberOwners[(member.Consist, member.Vehicle)], field);
        }
        world.BindNativeHornEngineApi();
        if(restored)world.ReacquireSavedNativeHorns();
        var preservedUnpublished=restored?request.Restored!.Vehicles
            .Where(v=>v.Body is null&&v.RigidHistory is null)
            .Select(v=>v.Id).ToHashSet(StringComparer.Ordinal):null;
        world.BindRigidBodyPublication(preservedUnpublished);
        var bogieGround=new NativeBogieGroundTransition(assets,random.Range);
        bogieGround.Bind(world,request.Host.ResetEngineSound,preservedUnpublished);

        // The one explicit readback bridge between the installed native world and the
        // application fields/renderer. It takes pose ownership now so the fitted writers
        // cannot overwrite the independent native results.
        var readback = new NativeNormalReadback(world, nativeWorld, world.AuthoredGeometry!,
            request.Host.ActorSink, assets, restored,
            !restored && PreparedGeometry97f11.IsImmutableDriver(assets) && NativeRailPoseMap.ReuseStartup97f11
                ? contactsOnRails.RailPoses97f11 : null);
        RecordCompositionStep97f11("native publication and readback");
        var session = new NativeNormalSession(request, route, objectIdentities, mapObjects,
            signalFeed,
            notifications, contacts, messageRouter, posted, random, slackEvents, sessionClock,
            frameCount, frameStamp,
            nativeWorld, readback, audio, acquisition.Links, acquisition.Acquired, admission.Admitted,
            placed.Count, assembled.BoundIdentities, assembled.LedgerObjects, assembled.FeedObjects,
            signalFeed.UnboundSignals, routeBytes.Length);
        if (assets.HighlandProfile498 is { } highlandDriverProfile)
            world.BindHighlandDriverSetupSource98(highlandDriverProfile);
        session.AuthoredFacing = facing;
        session._editedDomainPlan93=assets.NativeRemainingPlan93;
        session.BogieGround=bogieGround;
        session.Obstacles = obstacles;
        session.RegistryTrackObjects = registryPlacements.Count;
        session.TrackObjectPlacements = registryPlacements;
        session.SpeedboardSigns = speedboardLoad.Signs+(includeProfileObjects?assets.AuthoredObjects.Count(o=>o.Kind=="speedboard"):0);
        session.SpeedboardLimits = speedboards;
        session.SpeedboardTrackmarks = speedboardLoad.Trackmarks+(includeProfileObjects?assets.AuthoredObjects.Count(o=>o.Kind=="trackmark"):0);
        session.UnplacedTrackObjects = unplacedTracksides;
        session.Junctions = junctionController;
        session.JunctionRecords = junctionSources.Records.Count;
        session.JunctionRecordsRefused = junctionSources.Refused;
        // The signal schedule list is populated from the real VM route signals: one retained
        // 0x36f4a0 schedule owner per authored signal object the host reported, keyed by the
        // same object identity table the object services use.
        var signalOwners=new List<(int Index,NativeSignalScheduleOwner Owner)>();
        foreach (var signal in request.Host.Signals)
            foreach (string recordId in signal.RecordIds)
            {
                if (!objectIdentities.TryFor(recordId, out uint identity))
                {
                    session.UnboundSignalRecords++;
                    continue;
                }
                var schedule = new NativeSignalScheduleOwner(identity, recordId);
                session._schedules.Add(schedule);
                signalOwners.Add((signal.Index,schedule));
                world.PublicationBatch.SignalSchedules.Add(
                    new NativeWorldPublicationBatch.TickOwner
                    {
                        Identity = identity,
                        Tick = schedule.Tick,
                    });
            }
        if (restored)
        {
            // Session-level continuation: the clock, full shared original RNG
            // table/index (or the legacy word for an older save), and each
            // retained signal schedule's scheduler state.
            _ = session._sessionClock;
            session._sessionClock.Seconds = request.Restored!.World.SessionSeconds;
            var savedSignals = request.Restored!.Signals.ToDictionary(s => s.Identity);
            foreach (var schedule in session._schedules)
            {
                if (!savedSignals.TryGetValue(schedule.Identity, out var saved))
                {
                    session.ContinuationWarnings.Add(
                        "signal schedule '" + schedule.RouteObjectId + "' (identity " +
                        schedule.Identity + ") has no saved scheduler row; its retained " +
                        "interval state is not restored.");
                    continue;
                }
                schedule.Restore(saved);
            }
            foreach (var saved in request.Restored!.Signals)
                if (!session._schedules.Any(schedule => schedule.Identity == saved.Identity))
                    session.ContinuationWarnings.Add(
                        "saved signal scheduler row " + saved.Identity + " ('" +
                        saved.RouteObjectId + "') has no live schedule owner in this process; " +
                        "the VM route signal producer is unavailable here.");
        }
        productCatalog.CompleteInstanceCargoRestore98();
        world.CompleteSignalQueryPublicationsRestore83();
        world.CompleteSignalQueryRegistryRestore83();
        //Actual schedules already restored; no policy or identity is allocated.
        try
        {
            world.BindLegacySignalLighting83(session._schedules);
            if(request.Host.SignalRuntime is { } signalRuntime && signalOwners.Count>0)
            {
                session._releaseSignalPermission83=signalRuntime.BindNativeSignalPermission83(session,
                    ()=>world.NativeSignalPermissionReady83);
                signalRuntime.BindNativeSignalSchedules(signalOwners.Select(s=>(s.Index,s.Owner.Capture())));
                void ReadSignalRows()
                {
                    foreach(var (index,owner) in signalOwners)
                        owner.ApplyRuntime(signalRuntime.NativeSignalSchedules[index]);
                }
                ReadSignalRows();
                var firstOwner=signalOwners[0].Owner;
                foreach(var (_,owner) in signalOwners)
                    owner.BindRuntime(dt=>
                    {
                        if(!ReferenceEquals(owner,firstOwner))return;
                        signalRuntime.StepNativeSignalSchedules(dt,random);
                        ReadSignalRows();
                        if(session.SignalStatesOverride is null)
                            session.SignalFeed.ApplyFrame(signalRuntime.States);
                    });
                session._readSignalSchedules=()=>{signalRuntime.ReadNativeSignalSchedules();ReadSignalRows();};
            }
            // Do not expose a new input owner if construction/restoration above refused.
            // Explicit current source context only. Old saves retain their queue
            // topology; a saved source owner has already restored after clone creation.
            if(!restored&&includeProfileObjects||legacySourceImport)world.InitializeSourcePostedRouter();
            session.InitTrackTriggers(assets,assembled.Services,request.Restored,includeProfileObjects,placed.Values);
            world.InitializeNativeJunctionOccupancy83(assembled.Services,request.Restored?.World.JunctionEvents83);
            if(!request.DetachedPublication86)world.Network.JunctionController = junctionController;
            Console.WriteLine(
                $"native-world: installed ({request.Origin}) - {session.VehicleCount} vehicles, " +
                $"{nativeWorld.Managers.Count} managers, {session.PlacedObjects} authored objects " +
                $"({session.BoundObjectIdentities} identities, {session.MapObjectLedgerEntries} " +
                $"scene-load ledger entries), {session.SignalScheduleCount} signal " +
                $"schedules ({session.UnboundSignalRecords} records unbound), " +
                $"{session.RouteLinksAcquired}/{session.RouteLinks} route resources, " +
                $"{session.SectorBoards} terrain boards, pool ceiling {pool.Ceiling}; " +
                $"native audio {(audio is null ? "UNBOUND" : "seam bound: " +
                    audio.PoweredCars + " powered cars, " + audio.EngineLoopReports.Count +
                    " engine-loop-missing, " + audio.EngineVoices + " native engine voices")}");
            DebugLog.Add(DebugSeverity.Info, "native-world",
                $"installed {request.Origin}: {session.VehicleCount} vehicles, " +
                $"{nativeWorld.Managers.Count} managers, {session.MapObjectLedgerEntries} scene-load " +
                $"ledger entries, pool ceiling {pool.Ceiling}; native audio " +
                (audio is null ? "unbound" : "bound (" + audio.EngineLoopReports.Count +
                    " engine-loop-missing reports)"));
            return session;
        }
        catch(Exception preparationFailure)
        {
            // Dispose the partially installed world and its callbacks on either entry path.
            // The failed TrainSim keeps its retired geometry and cannot be reused for composition.
            try { session.Dispose(); }
            catch (Exception cleanupFailure)
            {
                throw new AggregateException("Native session preparation and cleanup failed.", preparationFailure, cleanupFailure);
            }
            throw;
        }
    }

    /// <summary>Acceptance-only scripted aspect source: when set, these decided states are
    /// applied through the same real feed instead of the VM host's frame states, so an
    /// acceptance scenario can command a red signal and its release without a fabricated
    /// policy. Never set by normal play.</summary>
    public IReadOnlyList<GslSignalState>? SignalStatesOverride { get; set; }

    /// <summary>Advance the session-side clocks and apply the VM host's decided signal
    /// aspects into the real native aspect/policy stores before the frame runs. The
    /// publication batch then ticks the per-signal schedule owners in the decoded order.</summary>
    public int BeforeFrame(float dt, IReadOnlyList<GslSignalState>? signalStates)
    {
        if (!float.IsFinite(dt) || dt < 0) throw new ArgumentOutOfRangeException(nameof(dt));
        if (Suspended) return 0;
        _sessionClock.Seconds += dt;
        // The publication trace is a per-frame observable order, not a session log: keep it to
        // the current frame so an ordinary session does not accumulate strings.
        World.PublicationBatch.Trace.Clear();
        var decided = SignalStatesOverride ?? signalStates;
        LastSignalChanges = decided is { Count: > 0 } ? SignalFeed.ApplyFrame(decided) : 0;
        // The player's applied manual command reaches the native world through the one
        // readback bridge's input direction (native manager demand/reverser), never through
        // the legacy shared-speed mover. A named native refusal here (for example a live
        // Train the composed manager graph does not own, such as a legacy uncoupled detached
        // consist) takes the same suspension path as a refused frame: the native world stops
        // by name and the ordinary session continues on the application mover.
        try
        {
            Readback.PublishControlInputs();
        }
        catch (Exception e) when (e is NotSupportedException or InvalidOperationException
            or InvalidDataException)
        {
            Suspend(e);
        }
        return LastSignalChanges;
    }

    // Diagnostic-only subdivision of the existing AfterFrame consumer. Disabled
    // with the native world's timing switch; no source clock/order is changed.
    public double LastReadbackMs83 {get;private set;}
    public double LastContactPublicationMs83 {get;private set;}
    /// <summary>Publish the frame's current native results to the render/HUD/save consumers.
    /// Called after <see cref="TrainSim.Advance"/>; the native per-car coordinates, bodies,
    /// bogie frames and manager/member speeds are the source. This is a readback of the
    /// installed world, not native continuation.</summary>
    public void AfterFrame(float dt)=>AfterFrame(dt,true);
    /// <summary>fix3: <paramref name="publishActors"/> false skips only the readback's visual actor sink
    /// (the renderer adapter); every other readback value is still published.</summary>
    public void AfterFrame(float dt,bool publishActors)
    {
        bool measure=World.NativeWorld?.MeasureFrameTimings83==true;
        long stamp=measure?System.Diagnostics.Stopwatch.GetTimestamp():0;
        Readback.Publish(dt,publishActors);
        BogieGround?.Advance(World,dt);
        if(measure)LastReadbackMs83=System.Diagnostics.Stopwatch.GetElapsedTime(stamp).TotalMilliseconds;
        stamp=measure?System.Diagnostics.Stopwatch.GetTimestamp():0;
        World.LiveVehicleContacts?.CoupleClosedContacts();
        if(measure)LastContactPublicationMs83=System.Diagnostics.Stopwatch.GetElapsedTime(stamp).TotalMilliseconds;
    }

    private static NativeAuthoredClassification LoadAuthoredClassification98(SceneAssets assets, string mapDir)
    {
        NativeAuthoredClassification classification;
        if (assets.MapId == HighlandCompoundDriver98.Map)
            classification = HighlandTracksideClassification98.Load(assets, mapDir);
        else
        {
            var original = AuthoredAssetMeshes.Load(mapDir);
            classification = assets.MapId == NorthbayFreeDrive98.MapId
                ? new(original, NorthbayBufferSignals98.LoadBufferSpeeds(mapDir), NorthbayJunctionScene98.IsVerified(mapDir))
                : new(original, ClassicRouteBufferData98.Load(assets, mapDir));
        }
#if TRAINZLAB_SURVEYOR_90S1
        var scenery = assets.NativeRemainingPlan93?.Scenery;
        classification = classification.WithInstalledMeshes98(scenery?.InstalledTrackObjectMeshes98,
            scenery?.InstalledTrackObjectBufferSpeeds98);
#endif
        return classification;
    }

    /// <summary>The same authored registry population used by normal source
    /// scanners, contact discovery and pre-commit save validation.</summary>
    public static IReadOnlyList<NativeAuthoredPlacement> LoadContactRegistryPlacements(SceneAssets assets,bool includeProfileObjects=true,
        bool includeBaseMapTargets=true,bool includeJunctions=false,bool legacyCoordinates83=false,bool includeMissingTriggers118=false)
    {
        var source=assets.AuthoredRoute??throw new InvalidDataException("Missing authored contact route.");
        string mapDir=Path.Combine(assets.AssetsDir,"maps",assets.MapId);
        var contactData = DriverContacts97f11.TryGet(assets, source);
        var classification = contactData?.Classification ?? LoadAuthoredClassification98(assets, mapDir);
        var result=TracksideObjectSource.Load(assets,source,legacyCoordinates83,includeMissingTriggers118).Objects
            .Where(actor=>(actor.Kind is "signal" or "trackside")||(includeBaseMapTargets&&(actor.Kind is "trackmark" or "trigger")))
            .OrderBy(actor=>actor.Id,StringComparer.Ordinal)
            .Select(actor=>new NativeAuthoredPlacement(actor.Id,actor.Coordinate,classification.ForObject(actor),
                (byte)((legacyCoordinates83?actor.Facing>0:actor.Coordinate.Flipped)?1:0),null)).ToList();
        result.AddRange((contactData?.SpeedboardPlacements ?? NativeSpeedboardPlacements.Load(assets,source)).Placements);
        if(includeJunctions)result.AddRange((contactData?.Junctions ?? NativeJunctionContactSources83.Load(assets)).Select(actor=>
            new NativeAuthoredPlacement(actor.Id,actor.Coordinate,classification.ForObject(actor),
                actor.Coordinate.Flipped?(byte)1:(byte)0,null)));
        if(includeProfileObjects)result.AddRange(NativeProfileObjects.Placements(assets));
        return result;
    }

    /// <summary>Acceptance/diagnostic surface: run one manager's decoded speed-demand
    /// request/scan over the live producers and return the resulting native demand. It is the
    /// same <see cref="NativeManagerProductionServices{T}.RunSpeedDemandScan"/> the main phase
    /// runs in force-enabled mode; the aspect feed and any native target store are read as they
    /// stand, so a red aspect/occupied block/AI target changes the returned demand.</summary>
    public float RunDemandScan(Train train)
    {
        ArgumentNullException.ThrowIfNull(train);
        return World.ManagerChain(train).RunSpeedDemandScan();
    }

    /// <summary>The decoded frame refusal path: stop stepping the native world (the window
    /// then continues on the application mover) while retaining the reason as evidence.
    /// The owners stay allocated on the sim; only the installed entry point is removed.</summary>
    public void Suspend(Exception refusal)
    {
        ArgumentNullException.ThrowIfNull(refusal);
        if (Suspended) return;
        Suspended = true;
        SuspensionReason = refusal.GetType().Name + ": " + refusal.Message;
        foreach (var schedule in _schedules)
            foreach (var owner in World.PublicationBatch.SignalSchedules.ToArray())
                if (owner.Tick == schedule.Tick)
                    World.PublicationBatch.SignalSchedules.Remove(owner);
        // The application mover resumes from the last published readback values and once
        // again owns the fitted poses. The audio seam is released so the legacy scheduler is
        // again the only owner of every class (IsBound reports false afterwards).
        Readback.Detach();
        BogieGround?.Clear();
        Audio?.Dispose();
        World.PublishCommittedSpeedsEnabled = false;
        _releaseSignalPermission83?.Invoke();_releaseSignalPermission83=null;
        World.UninstallNativeWorld();
        Console.Error.WriteLine("native-world: frame refused - " + SuspensionReason);
        DebugLog.Add(DebugSeverity.Error, "native-world", SuspensionReason);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        RoadTrafficFrame98 = null;
        RoadTrafficCrossingOwner98 = null;
        if (ReferenceEquals(World.Network.JunctionController, Junctions))
            World.Network.JunctionController = null;
        World.PublicationBatch.SignalSchedules.Clear();
        _schedules.Clear();
        try { _posted.RetireQueued(); }
        catch (AggregateException error)
        {
            DebugLog.Add(DebugSeverity.Warning, "native-world",
                "posted-message retirement reported: " + error.Message);
        }
        _messageRouter.Dispose();
        // One composition per sim: removing the installed entry point is the teardown the
        // session owns. The retained geometry/identity owners die with the TrainSim; a later
        // composition on the same sim is refused by those owners. The fitted pose writers own
        // the application poses again once the readback bridge is detached.
        Readback.Detach();
        BogieGround?.Clear();
        Audio?.Dispose();
        World.PublishCommittedSpeedsEnabled = false;
        _releaseSignalPermission83?.Invoke();_releaseSignalPermission83=null;
        World.UninstallNativeWorld();
        Console.WriteLine("native-world: uninstalled with the session");
    }
}

/// <summary>One retained 0x36f4a0 signal-schedule owner per authored signal object.
///
/// It advances the decoded scheduler state (elapsed/pending/flags) with the publication
/// batch's dt, exactly as the MOSignal schedule tick does. The script-query refresh, the
/// reset command and the interval random word use recovered owners. Production binds the
/// actual loaded VM query batch; a headless host without that VM refuses a refresh by name.
/// The decided aspect is applied through the same object identity table.</summary>
public sealed class NativeSignalScheduleOwner
{
    private Action<float>? _runtime;
    public uint Identity { get; }
    public string RouteObjectId { get; }
    public NativeTracksideQueryScheduler.State State { get; } = new();
    public int Ticks { get; private set; }

    public NativeSignalScheduleOwner(uint identity, string routeObjectId)
    {
        ArgumentOutOfRangeException.ThrowIfZero(identity);
        ArgumentException.ThrowIfNullOrEmpty(routeObjectId);
        Identity = identity;
        RouteObjectId = routeObjectId;
    }

    public void Tick(float dt)
    {
        Ticks++;
        if(_runtime is { } runtime){runtime(dt);return;}
        NativeTracksideQueryScheduler.Tick(State, dt,
            reset: () => NativeTracksideQueryScheduler.ResetOwner(State),
            refresh: () => throw new NotSupportedException(
                "No producer bound for the 0x36f4a0 script-query refresh of signal '" +
                RouteObjectId + "' (this host has no loaded VM query owner)."),
            randomWord: () => throw new NotSupportedException(
                "No producer bound for the 0x36f4a0 interval random-word source of signal '" +
                RouteObjectId + "' (this headless schedule has no shared session RNG binding)."));
    }

    public void BindRuntime(Action<float> runtime)=>_runtime=runtime??throw new ArgumentNullException(nameof(runtime));
    public void ApplyRuntime(GslNativeSignalSchedule state)
    {
        State.Flags=state.Flags;State.Pending=state.Pending;State.PendingKind=state.PendingKind;
        State.Elapsed=state.Elapsed;State.OwnerState=state.OwnerState;State.OwnerKind=state.OwnerKind;
        State.Cache=state.Cache;State.CachedKind=state.CachedKind;
    }

    /// <summary>I4 continuation: the retained scheduler state (interval/elapsed/flags/
    /// pending/owner/cache words) and the tick count, captured from the real owner.</summary>
    public SnapshotNativeSignal Capture() => new()
    {
        Identity = Identity,
        RouteObjectId = RouteObjectId,
        Flags = State.Flags,
        Pending = State.Pending,
        PendingKind = State.PendingKind,
        Elapsed = State.Elapsed,
        OwnerState = State.OwnerState,
        OwnerKind = State.OwnerKind,
        Cache = State.Cache,
        CachedKind = State.CachedKind,
        Ticks = Ticks,
    };

    /// <summary>Validate then write a saved scheduler row. Identity and route object id must
    /// match their live owner; the scalar words are the owner's own stores.</summary>
    public void Restore(SnapshotNativeSignal saved)
    {
        ArgumentNullException.ThrowIfNull(saved);
        if (saved.Identity != Identity ||
            !string.Equals(saved.RouteObjectId, RouteObjectId, StringComparison.Ordinal))
            throw new InvalidDataException(
                "Saved signal scheduler row does not name its live owner.");
        if (!float.IsFinite(saved.Elapsed) || saved.Pending < -2 || saved.Ticks < 0)
            throw new InvalidDataException("Invalid saved signal scheduler state.");
        State.Flags = saved.Flags;
        State.Pending = saved.Pending;
        State.PendingKind = saved.PendingKind;
        State.Elapsed = saved.Elapsed;
        State.OwnerState = saved.OwnerState;
        State.OwnerKind = saved.OwnerKind;
        State.Cache = saved.Cache;
        State.CachedKind = saved.CachedKind;
        Ticks = saved.Ticks;
    }
}

/// <summary>One shared recovered original RNG for fresh sessions, with full-table cold
/// continuation. Startup uses an explicit application seed. Pre-table saves continue their
/// historical xorshift sequence. Whole-original-game consumer ordering is a separate proof.</summary>
public sealed class NativeSessionRandom
{
    private uint _state;
    private NativeOriginalRandom? _original;

    public NativeSessionRandom(uint seed = 0x9e3779b9u)
    {
        _state = seed == 0 ? 0x9e3779b9u : seed;
        _original = new NativeOriginalRandom(seed);
    }

    internal bool HasOriginalCargoRandom98 => _original is not null;

    internal byte[] DrawCargoVariants98(int variants, int count)
    {
        var original = _original ?? throw new InvalidDataException("The session has no original R250 state for cargo.");
        int maximum = Math.Min(variants, 254);
        var chosen = new byte[count];
        for (int slot = 0; slot < count; slot++)
            chosen[slot] = checked((byte)(original.Variant(maximum) + 1));
        return chosen;
    }

    public NativeOriginalRandom.Snapshot? CaptureOriginal() => _original?.Capture();
    public void RestoreOriginal(NativeOriginalRandom.Snapshot snapshot)
        => _original=NativeOriginalRandom.FromSnapshot(snapshot);

    /// <summary>The current deterministic word (I4 continuation persists it so the port RNG
    /// continues instead of restarting its sequence).</summary>
    public uint State => _state;

    /// <summary>Restore a saved word. Zero is refused: xorshift32 never produces it and a
    /// zero word would stick, which is not a continuation of the saved sequence.</summary>
    public void RestoreState(uint state)
    {
        if (state == 0)
            throw new InvalidDataException("Invalid saved native RNG state");
        _state = state;
        _original = null; // Preserve old-save trajectories rather than silently reseeding.
    }

    public uint NextWord()
    {
        if(_original is { } original)return original.NextWord();
        uint x = _state;
        x ^= x << 13;
        x ^= x >> 17;
        x ^= x << 5;
        _state = x;
        return x;
    }

    /// <summary>The engine RNG sample shape: [-0.5, 0.5).</summary>
    public float Unit() => _original is { } original ? original.Unit()
        : NextWord() * (1f / 4294967296f) - 0.5f;

    public float Range(float minimum,float maximum)
        => _original is { } original ? original.Range(minimum,maximum)
            : minimum+(maximum-minimum)*(NextWord()*(1f/4294967296f));

    /// <summary>Original range conversion; the rare UINT_MAX word includes count.</summary>
    public int Variant(int count)
        => count <= 0 ? 0 : _original is { } original ? original.Variant(count)
            : (int)(NextWord() % (uint)count);
}
