using OpenTK.Mathematics;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

/// <summary>Who currently owns a train's motion controls. Mirrors the source
/// HUD gate Train::GetAllowsUserControl() (traincontrolshudlib.gs
/// UpdateControlMode): under script DCC or a driver/autopilot target the source
/// exposes no usable manual control, so the engine must arbitrate explicitly
/// instead of letting keyboard, HUD and VM overwrite each other silently.</summary>
public enum TrainControlOwner
{
    Manual,
    Script,
    Autopilot,
}

/// <summary>One vehicle of a bound train: effective ATCH coupling length,
/// the data reversal flag and its live pose on the network.</summary>
public sealed class TrainVehicle
{
    public required string Name { get; init; }
    public string? SourceTraincarKuid { get; init; }
    /// <summary>Coupling-limit span (report 14 §2.3/2.4), recovered from the
    /// exported placement so the summed-length formula reproduces it.</summary>
    private float _length;
    public required float Length { get => _length; init => _length = value; }
    /// <summary>Restore the saved application spacing after source identity and
    /// native asset spans have been validated. This value was derived from the
    /// old fitted geometry; rebuilding that geometry is not a content change.</summary>
    internal void RestoreSavedLength(float value)
    {
        if (!float.IsFinite(value) || value <= 0f)
            throw new InvalidDataException("Invalid saved vehicle length");
        _length = value;
    }
    /// <summary>Data flag: the exported yaw is 180 deg from the +spine tangent.</summary>
    public required bool Reversed { get; set; }
    public int SourceConsistIndex { get; init; }
    public int SourceVehicleIndex { get; init; }
    private string? _sourceKey;
    private int _sourceKeyConsistIndex,_sourceKeyVehicleIndex;
    private System.Globalization.NumberFormatInfo? _sourceKeyFormat;
    public string SourceKey
    {
        get
        {
            var culture=System.Globalization.CultureInfo.CurrentCulture;
            if(culture.GetType()!=typeof(System.Globalization.CultureInfo))
                return $"{SourceConsistIndex}:{SourceVehicleIndex}";
            var format=System.Globalization.NumberFormatInfo.CurrentInfo;
            if(!format.IsReadOnly)return $"{SourceConsistIndex}:{SourceVehicleIndex}";
            if(_sourceKey is null||!ReferenceEquals(_sourceKeyFormat,format)||
                _sourceKeyConsistIndex!=SourceConsistIndex||_sourceKeyVehicleIndex!=SourceVehicleIndex)
            {
                _sourceKeyConsistIndex=SourceConsistIndex;_sourceKeyVehicleIndex=SourceVehicleIndex;
                _sourceKeyFormat=format;_sourceKey=$"{SourceConsistIndex}:{SourceVehicleIndex}";
            }
            return _sourceKey;
        }
    }
    public AuthoredVehicleSeed? AuthoredSeed { get; init; }
    internal string? AuthoredRunningNumber98 { get; init; }
    /// <summary>Persistent authored-domain owner once explicitly bound. Binding
    /// alone does not schedule motion or replace the fitted gameplay pose.</summary>
    public NativeSourceVehicleGeometry.Vehicle? SourceGeometry { get; internal set; }
    /// <summary>Runtime native object identity for the car, allocated once from the
    /// world's identity pool at composition and persisted with the save. Zero means
    /// not yet allocated; the pool never hands out zero.</summary>
    public uint NativeIdentity { get; internal set; }
    /// <summary>Native initial coordinate. True facing measures from the
    /// authored start knot; never derived from or updated by fitted TrackPose.</summary>
    public NativeTrackCoordinate? AuthoredInitialCoordinate => AuthoredSeed is {} seed
        ? new(checked((int)seed.Handle),BitConverter.UInt32BitsToSingle(seed.DistanceBits),seed.Forward)
        : null;
    /// <summary>Recovered per-vehicle physics data (catalog lookup by name at
    /// bind). Never null after binding; fallback specs are marked as such.</summary>
    public VehiclePhysicsSpec Spec { get; set; } = null!;
    public VehiclePhysicsState? Dynamics { get; set; }
    public NativeVehicleBodyInputs BodyInputs { get; } = new();
    /// <summary>vehicle+0xb5d: the coupler-breakage enable byte (captured 0 on every car).
    /// The VM/Soup setter (native 0x522dcc) writes it through the vehicle command channel.</summary>
    public NativeVehicleModeGate ModeGate { get; } = new();
    /// <summary>vehicle+0x22c: the object flags word. The decoded deferred-owner retire helper
    /// (0x51fadc) sets bit 30 after 16 frames; the break-endpoint message rule and the split
    /// ObjectFlags read it.</summary>
    public NativeVehicleObjectFlags ObjectFlags { get; } = new();
    /// <summary>vehicle+0xc: the world-list slot link cleared by the decoded deferred-owner
    /// unregister (0x8438dc, keyed by the +0x10 identity word).</summary>
    public NativeVehicleWorldListLink WorldListLink { get; } = new();
    /// <summary>vehicle+0x4fc: the special-coupling flag (writer 0x523574; captured 0 on all
    /// 81 cars). NativeManagerSplit's HasSpecialConnected tests it.</summary>
    public byte SpecialCoupling { get; set; }
    /// <summary>vehicle+0x4fd: suppresses automatic-contact impact feedback and
    /// its final Coupled/Collided messages. Distinct from +0x4fc special member.</summary>
    public byte CouplingFeedbackSuppressed { get; set; }
    /// <summary>Original Vehicle beam override, separate from Train's remembered
    /// flag. A same-value Train setter leaves per-vehicle overrides intact.</summary>
    public bool Highbeam { get; set; } = true;
    public bool DitchFlashing { get; set; }
    public bool HeadlightPower { get; set; }
    internal bool Class47HighIntensityLight98 { get; set; }
    /// <summary>Original TrainCar+0xb24 raw horn demand, owned by this vehicle.
    /// Source request equality is exactly1; other nonzero values do not mean held.</summary>
    public float NativeHornDemand { get; set; }
    /// <summary>vehicle+0x374: the DriverScript object (captured non-null on 7/81 cars).
    /// HasSpecialConnected tests it and the rebind path notifies it.</summary>
    public object? DriverScript { get; set; }
    /// <summary>vehicle+0x370: the interior-camera-target publication node the rebind's
    /// publication parent 0x1b26f4 updates.</summary>
    public NativeManagerPublicationNode PublicationHolder { get; } = new();
    /// <summary>vehicle+0x210: loaded subscriptions (notified by 0x90f008 on a rebind).</summary>
    public NativeLoadedSubscriptions Subscriptions { get; } = new();
    public NativeVehicleBodyDynamics BodyDynamics { get; } = new();
    public IReadOnlyList<ConsistPartData> SourceParts { get; init; } = Array.Empty<ConsistPartData>();
    /// <summary>Derived original a.bog0/a.bog1 offsets in mesh-local GL Z.
    /// Rebound from source parts after reopen; not mutable save state.</summary>
    public float? ContactFrontZ { get; init; }
    public float? ContactRearZ { get; init; }
    /// <summary>Independent original limit spans, rebound from exact body mesh
    /// identity rather than inferred from placement or total body length.</summary>
    public NativeCouplerOffsets? OriginalCouplerOffsets { get; init; }
    /// <summary>Current pose; Dir = +1 when the train's +spine is edge A-&gt;B.</summary>
    public TrackPose Pose;
}

/// <summary>
/// A train as the game's scripts model it (report 14): an ordered rake of
/// vehicles coupled limit-to-limit, bound to the native track graph, moved as
/// one rigid snake. All vehicles advance by the same delta, which preserves the
/// centre(k) = s0 + sum(L_j) + L_k/2 layout (asserted at bind in the selftest).
/// World yaw = spine tangent + 180 for consist-reversed vehicles; it does not
/// depend on the travel direction, so reversing the train
/// (CommandReverseTrain) leaves the rake physically where it is and no
/// instance spins in place.
/// </summary>
public sealed class Train
{
    /// <summary>Runtime native object identity for the consist (the manager object),
    /// allocated once from the world's identity pool when its contacts roster builds.
    /// Zero means not yet allocated.</summary>
    public uint NativeIdentity { get; internal set; }
    /// <summary>The manager's native control graph, created at world composition and
    /// owning the manager-level stores the save schema carries (blocking rows,
    /// membership serial, declared member count). Null until the world composes.</summary>
    public NativeManagerControlGraph? NativeManager { get; internal set; }
    /// <summary>Placeholder fallback used only when the recovered parameter
    /// ledger is not installed; the catalog loader logs that state explicitly.</summary>
    public const float AccelMetresPerSecond2 = 0.4f;
    public const float BrakeMetresPerSecond2 = 0.8f;
    public const float MaxSpeedMetresPerSecond = 100f / 3.6f;

    private readonly TrackNetwork _network;

    public required string Name { get; init; }
    public required int ConsistIndex { get; init; }
    public DriverAssignment? Driver { get; set; }
    public required List<TrainVehicle> Vehicles { get; init; }
    /// <summary>Authoritative traction/inertia/gravity/resistance/brake state
    /// (single physics state shared by HUD, keyboard, VM and autopilot).</summary>
    public TrainPhysicsState Physics { get; } = new();
    /// <summary>P1 scaffold: per-car graph coordinate, momentum and reciprocal
    /// coupler edges, saved by stable vehicle identity. Observation only while
    /// the native force law is unrecovered; the rigid advance below remains
    /// authoritative for every pose.</summary>
    public CouplerGraphState Coupler { get; } = new();
    internal TrackNetwork Network => _network;
    public float FallbackMaxSpeedMps => MaxSpeedMetresPerSecond;
    /// <summary>Consist speed limit from the recovered powered-vehicle specs.</summary>
    public float MaxSpeedMps => Physics.MaxSpeedMps;
    /// <summary>True once a reverser flip while moving is still bringing the
    /// train to a stand before power is allowed in the new direction.</summary>
    private bool _reverserStopActive;
    private bool _keyboardPowerApplied;
    /// <summary>Travel direction: -1 drives toward the consist's lead vehicle
    /// (v0, its nose - the game's forward, loco first), +1 toward the tail
    /// (data order). Spawns at -1; V calls <see cref="Reverse"/>.</summary>
    public const float ReversalSpeedThreshold = .3f;
    public int Direction { get; private set; } = -1;
    public float Speed
    {
        get => Physics.Speed;
        private set => Physics.Speed = value;
    }
    public bool Throttle { get; set; }
    public bool Consumed { get; set; }
    public bool Brake { get; set; }
    /// <summary>Signed spine metres travelled since binding (+ = data order).</summary>
    public double Distance { get; private set; }
    /// <summary>Front (leading coupler in the direction of travel) pose.</summary>
    public TrackPose FrontPose { get; private set; }
    /// <summary>Frames the advance was clamped by another train's block.</summary>
    public int BlockedFrames { get; private set; }

    /// <summary>Max vehicle error of the summed-length reconstruction at bind.</summary>
    public required float BindReconstructionError { get; init; }
    /// <summary>Max vehicle distance from the exported position at bind.</summary>
    public required float BindProjectionError { get; init; }

    public Train(TrackNetwork network) => _network = network;

    public float SpeedKmh => Speed * 3.6f;
    public Vector3 FrontPosition => _network.PositionAt(FrontPose);

    // ---- round 55: script-issued control state (GslHost frame `controls`).
    /// <summary>DCC throttle from Train::SetDCCThrottle (|value| scales the
    /// speed target; the travel direction is unchanged). Null = keyboard.</summary>
    public float? VmDccThrottle { get; set; }
    /// <summary>Train::SetAutopilotTarget resolved to a route pose; the train
    /// brakes to stop there (or records an explicit failure).</summary>
    public (int Edge, float S)? VmAutopilotTarget { get; set; }
    public (int Edge, float S)? VmAutopilotTargetRequested { get; set; }
    /// <summary>The script target class name; "Track" selects the native area-bounds target
    /// branch (the Track setter stores a TrackGraphLine in manager+0x224).</summary>
    public string? VmAutopilotTargetKind { get; set; }
    /// <summary>The route-object id of an identity target (Trackside/Buildable/JunctionBase
    /// script targets). The window maps the script object to this id; the native setter stores
    /// the object pointer and the distance branch reads the object +0x68 position.</summary>
    public string? VmAutopilotTargetObjectId { get; set; }
    public float? VmAutopilotTargetMinimumSpeed {get;set;}
    public float? VmAutopilotTargetMinimumDistance {get;set;}
    /// <summary>The native MapObject pointer of an identity target when the script argument
    /// was delivered as an object rather than a route id (the decoded setter receives the
    /// pointer; +0x10 and +0x68 are read through it). Resolved through the scene-load ledger,
    /// never interpreted as an id. No sidecar producer emits it yet, so the window/feed
    /// boundary is named; a pointer with no live ledger entry refuses by name.</summary>
    public uint? VmAutopilotTargetPointer { get; set; }
    public string? VmAutopilotLabel { get; set; }
    public string? VmAutopilotError { get; set; }
    public bool VmAutopilotReached { get; set; }
    /// <summary>GetAutopilotStopTrain analogue: another train holds the block.</summary>
    public bool VmAutopilotStop { get; set; }
    /// <summary>GetHeadlightState: the visible consist headlight.</summary>
    public bool Headlight
    {
        get=>Physics.EngineControls.Graph.State.MemberFlag!=0;
        set{if(value==Headlight)return;Physics.EngineControls.Graph.State.MemberFlag=(byte)(value?1:0);foreach(var car in Vehicles)car.HeadlightPower=value;}
    }
    /// <summary>Original train.gs keeps high beam separate from headlight power.
    /// The shared light button cycles off, low beam, high beam.</summary>
    public bool Highbeam
    {
        get=>Physics.EngineControls.Graph.State.Highbeam!=0;
        set{if(value==Highbeam)return;Physics.EngineControls.Graph.State.Highbeam=(byte)(value?1:0);foreach(var car in Vehicles)car.Highbeam=value;}
    }
    public bool DitchFlashing
    {
        get=>Physics.EngineControls.Graph.State.DitchFlag!=0;
        set{if(value==DitchFlashing)return;Physics.EngineControls.Graph.State.DitchFlag=(byte)(value?1:0);foreach(var car in Vehicles)car.DitchFlashing=value;}
    }
    /// <summary>Restore manager flags without broadcasting over independent
    /// per-vehicle overrides restored from the same validated snapshot.</summary>
    public void RestoreLightingState(bool highbeam,bool ditchFlashing,bool? headlight=null)
    {var state=Physics.EngineControls.Graph.State;state.Highbeam=(byte)(highbeam?1:0);state.DitchFlag=(byte)(ditchFlashing?1:0);if(headlight is bool power)state.MemberFlag=(byte)(power?1:0);}
    /// <summary>VM control applied this frame (HUD/log evidence).</summary>
    public bool VmControlled => VmDccThrottle is not null ||
        VmAutopilotTarget is not null || VmAutopilotStop;

    // ---- single-owner arbitration (T01).
    private TrainControlOwner _owner = TrainControlOwner.Manual;
    private string _ownerReason = "manual";
    private float? _lastCommandedDcc;

    /// <summary>Who last wrote this train's motion controls.</summary>
    public TrainControlOwner ControlOwner => _owner;
    /// <summary>Original Train +0x1b4. Source-bound trains have a valid object
    /// association; the peak/automatic flag remains its original constructor zero.</summary>
    public int NativeAutopilotMode { get; private set; } = NativeTrainControl.Manual;
    public bool UsesNativeBoundedDcc => NativeTrainControl.IsBounded(NativeAutopilotMode,true);
    internal void RestoreNativeControl(int? mode,TrainBrakeLevel? automaticBrake)
    {
        NativeAutopilotMode=mode is int m?NativeTrainControl.NormalizeMode(m):NativeTrainControl.Manual;
        Physics.DccAutomaticBrake=automaticBrake;
    }
    /// <summary>Human-readable provenance of the current owner.</summary>
    public string ControlOwnerReason => _ownerReason;
    /// <summary>Last DCC value the engine itself commanded (echo detection).</summary>
    public float? LastCommandedDcc => _lastCommandedDcc;

    /// <summary>Why a manual motion command would be refused now, or "" when
    /// the train is manual. The source HUD hides the driver controls under
    /// AI/script control; the engine keeps them visible and explains instead.</summary>
    public string ManualBlockReason()
    {
        if (_owner == TrainControlOwner.Script)
            return $"train {Name} is under script control ({_ownerReason}); " +
                   "Stop/Brake releases it to manual";
        if (_owner == TrainControlOwner.Autopilot || VmAutopilotTarget is not null ||
            VmAutopilotStop)
            return $"train {Name} is under autopilot control ({_ownerReason}); " +
                   "Stop/Brake releases it to manual";
        return "";
    }

    /// <summary>Applied-state line for HUD/log feedback; "" while manual.</summary>
    public string ControlNotice() => _owner switch
    {
        TrainControlOwner.Script => $"Script control: {_ownerReason}",
        TrainControlOwner.Autopilot =>
            $"Autopilot: {_ownerReason}" +
            (VmAutopilotStop ? " (blocked by another train)" : ""),
        _ => "",
    };

    /// <summary>
    /// The one manual motion command path: keyboard, HUD dial/stop/reverse and
    /// the widget lab all enter here. A throttle or reverser command is refused
    /// with a reason while a script/autopilot owner is active; Stop (dcc 0, no
    /// flip) is always accepted and explicitly takes manual ownership so the
    /// player can never be locked out of braking. Accepted commands record the
    /// commanded value so the VM's echo of it is not mistaken for a script
    /// change.
    /// </summary>
    public bool TryManualCommand(float dcc, bool flipDirection, out string reason)
    {
        reason = "";
        dcc = Math.Clamp(dcc, -1f, 1f);
        bool stop = dcc == 0f && !flipDirection;
        if (!stop)
        {
            reason = ManualBlockReason();
            if (reason.Length > 0)
                return false;
            // P04 interlock: a power command while the automatic brake is
            // applied must be refused through this same command layer.
            if (dcc != 0f && Physics.TrainBrake >= TrainBrakeLevel.Partial)
            {
                reason = $"train {Name} brake is applied ({Physics.TrainBrake}); " +
                         "release the brake before applying power";
                return false;
            }
            if (dcc != 0f && Physics.Handbrake)
            {
                reason = $"train {Name} handbrake is applied; release it before power";
                return false;
            }
        }
        if (flipDirection)
            Reverse();
        VmAutopilotTarget = null;
        VmAutopilotStop = false;
        VmDccThrottle = dcc;
        Throttle = dcc != 0f;
        // The native HUD Stop button is SetDCCThrottle(0): power off and the
        // DCC controller brings the train to a stand. It does not apply the
        // automatic service brake (that stays the explicit keyboard/command
        // brake path), so a later throttle command is not blocked by an
        // interlock the native stop never set.
        Brake = false;
        if (dcc == 0f && !flipDirection)
            Physics.ThrottleNotch = 0;
        _lastCommandedDcc = dcc;
        NativeAutopilotMode=NativeTrainControl.Manual;
        Physics.DccAutomaticBrake=null;
        _owner = TrainControlOwner.Manual;
        _ownerReason = stop ? "manual stop" : flipDirection
            ? $"manual DCC {dcc:0.00} (reverser)"
            : $"manual DCC {dcc:0.00}";
        // This is an explicit player command, not an unchanged per-frame mirror.
        // A script/gentle-stop may have changed the native stores since the last
        // identical dial value. Re-publish this accepted command once, including
        // clearing the native hold, before updating the adapter baseline.
        if(NativeManager is{} manager)NativeDesktopControlInputs.Publish(manager.State,this,initial:true);
        // M4 stage-2: one control-owner observation per owner (default OFF => no-op).
        NativeAiOwnershipObserver83.Observe(this);
        return true;
    }

    // ---- P04 brake/notch command surface, reported through the same gate ----

    /// <summary>Service/train brake handle 0 release .. 4 emergency.</summary>
    public bool TrySetTrainBrake(TrainBrakeLevel level, out string reason)
    {
        reason = ManualBlockReason();
        if (reason.Length > 0 && level < TrainBrakeLevel.Full)
            return false;   // a brake command is always allowed as a safety action
        Physics.TrainBrake = level;
        NativeAutopilotMode=NativeTrainControl.Manual;
        Physics.DccAutomaticBrake=null;
        if (level != TrainBrakeLevel.Release)
            Physics.ThrottleNotch = 0;
        _owner = TrainControlOwner.Manual;
        _ownerReason = $"manual train brake {level}";
        reason = "";
        NativeAiOwnershipObserver83.Observe(this);
        return true;
    }

    /// <summary>Locomotive independent brake 0..1.</summary>
    public bool TrySetIndependentBrake(float value, out string reason)
    {
        Physics.IndependentBrake = Math.Clamp(value, 0f, 1f);
        _owner = TrainControlOwner.Manual;
        _ownerReason = $"manual independent brake {Physics.IndependentBrake:0.00}";
        reason = "";
        return true;
    }

    /// <summary>Parking/handbrake applied to every vehicle (native
    /// Train::SetHandBrake forwards to each Vehicle::SetHandBrake).</summary>
    public bool TrySetHandbrake(bool applied, out string reason)
    {
        Physics.StartupParkingBrake=false;
        Physics.Handbrake = applied;
        if (applied)
            Physics.ThrottleNotch = 0;
        _owner = TrainControlOwner.Manual;
        _ownerReason = applied ? "manual handbrake on" : "manual handbrake off";
        reason = "";
        NativeAiOwnershipObserver83.Observe(this);
        return true;
    }

    /// <summary>Cab throttle notch 0..8 (native SetManualThrottle range).</summary>
    public bool TrySetCabNotch(int notch, out string reason)
    {
        reason = "";
        if (!Physics.HasTraction || Physics.PoweredCount == 0)
        {
            reason = $"train {Name} has no powered vehicle";
            return false;
        }
        reason = ManualBlockReason();
        if (reason.Length > 0 && notch != 0)
            return false;
        if (notch != 0 && (Physics.TrainBrake >= TrainBrakeLevel.Partial ||
                           Physics.Handbrake))
        {
            reason = $"train {Name} brake/handbrake is applied; release before power";
            return false;
        }
        Physics.ThrottleNotch = Math.Clamp(notch, 0, 8);
        Throttle = false;
        Brake = false;
        _keyboardPowerApplied = false;
        VmDccThrottle = null;
        _owner = TrainControlOwner.Manual;
        _ownerReason = $"manual notch {(notch == 0 ? "idle" : notch.ToString())}";
        return true;
    }

    /// <summary>Reverser -1/0/+1 (native SetReverser; 0 is neutral).</summary>
    public bool TrySetReverser(int reverser, out string reason)
    {
        reason = ManualBlockReason();
        if (reason.Length > 0 && reverser != 0)
            return false;
        int normalized = Math.Sign(reverser);
        if(NativeReadbackOwnsPose)
        {
            // Cab reverser changes the controls, not Train::Turnaround's
            // member orientation/order. The native tick owns slowing through0.
            Physics.Reverser=normalized;
            _reverserStopActive=false;
            if(normalized==0)Physics.ThrottleNotch=0;
            _owner=TrainControlOwner.Manual;
            _ownerReason=$"manual reverser {normalized}";
            reason="";return true;
        }
        if (normalized != Physics.Reverser && MathF.Abs(Speed) > 1f)
        {
            // Reversal while moving: stop first, then power in the new way.
            _reverserStopActive = true;
        }
        Physics.Reverser = normalized;
        if (!_reverserStopActive && normalized != 0)
        {
            Direction = -normalized;
            UpdateFrontPose();
        }
        if (normalized == 0)
            Physics.ThrottleNotch = 0;
        _owner = TrainControlOwner.Manual;
        _ownerReason = $"manual reverser {normalized}";
        reason = "";
        return true;
    }

    /// <summary>Dynamic brake mode (0 traction, 1 neutral, 2 brake) and level.</summary>
    public bool TrySetDynamicBrake(int mode, float level, out string reason)
    {
        reason = ManualBlockReason();
        if (reason.Length > 0)
            return false;
        Physics.DynamicBrakeMode = Math.Clamp(mode, 0, 2);
        Physics.DynamicBrakeLevel = Math.Clamp(level, 0f, 1f);
        _owner = TrainControlOwner.Manual;
        _ownerReason = $"manual dynamic brake mode {Physics.DynamicBrakeMode} " +
                       $"{Physics.DynamicBrakeLevel:0.00}";
        reason = "";
        return true;
    }

    /// <summary>Recompute consist mass/traction/braking after a membership or
    /// identity change (P06).</summary>
    public void RecomputePhysics()
    {
        foreach (TrainVehicle vehicle in Vehicles)
            if (vehicle.Spec is null)
                vehicle.Spec = TrainPhysicsCatalog.ResolveTraincar(vehicle.SourceTraincarKuid,vehicle.Name);
        TrainPhysics.Recompute(this);
    }

    /// <summary>Roll-away on a grade: gravity wins over the static brake/friction
    /// hold, so the train starts moving in the downhill direction (P03 both
    /// directions). Flipping Direction keeps Speed non-negative and the renderer
    /// continuous; no instance spins in place (poses unchanged).</summary>
    internal void FlipTravelDirectionForRollaway()
    {
        Direction = -Direction;
        UpdateFrontPose();
    }

    /// <summary>Diagnostic snapshot of the applied physics state.</summary>
    public string PhysicsReadback()
    {
        TrainPhysicsState p = Physics;
        return $"{Name}: v {Speed:F2} m/s target {p.TargetSpeed:F2} " +
               $"notch {p.ThrottleNotch} rev {p.Reverser} " +
               $"brake {p.DccAutomaticBrake ?? p.TrainBrake} native-mode {NativeAutopilotMode} pipe {p.Pipe:F3} " +
               $"mass {p.MassKg:F0} kg tractive {p.TractiveLimitN:F0} N " +
               $"brake-force {p.BrakeForceFullN:F0} N grade {p.LastGradientPermille:F2}‰ " +
               $"a {p.LastAccel:F3} m/s² dt {p.LastIntegratorDt:F5} steps {p.SubSteps}";
    }

    /// <summary>Re-assert manual ownership of a train with a known applied
    /// state (snapshot restore readback); never used to fake script rules.</summary>
    internal void RestoreControlOwner(string? owner, float? lastCommandedDcc)
    {
        _owner = Enum.TryParse(owner, ignoreCase: true, out TrainControlOwner parsed)
            ? parsed
            : TrainControlOwner.Manual;
        _lastCommandedDcc = lastCommandedDcc;
        if (_owner == TrainControlOwner.Manual && _lastCommandedDcc is null &&
            VmDccThrottle is float saved)
            _lastCommandedDcc = saved;
        _ownerReason = _owner switch
        {
            TrainControlOwner.Script => "restored script control",
            TrainControlOwner.Autopilot => "restored autopilot control",
            _ => "restored manual control",
        };
    }

    /// <summary>Adopt the VM's frame control state onto this train. A `dcc`
    /// frame field equal to the engine's last command is the VM echoing that
    /// command (keeps manual ownership); any other value is a script
    /// SetDCCThrottle and takes Script ownership. A live autopilot target or
    /// stop-train takes Autopilot ownership.</summary>
    public void ApplyVmControl(GslTrainControl control, TrackNetwork network)
    {
        if(control.AutopilotMode is int rawMode)
        {
            int mode=NativeTrainControl.NormalizeMode(rawMode);
            if(mode!=NativeAutopilotMode)
            {
                NativeAutopilotMode=mode;
                _owner=mode==NativeTrainControl.Script?TrainControlOwner.Script:
                    mode==NativeTrainControl.Autopilot?TrainControlOwner.Autopilot:TrainControlOwner.Manual;
                _ownerReason=$"native SetAutopilotMode {mode}";
            }
        }
        if (control.Dcc is float dcc)
        {
            // The VM echoes whatever DCC the engine last commanded; only a
            // value that differs from that command is a script SetDCCThrottle.
            // (An autopilot owner is not flipped to Script by the echo of the
            // engine's own stop command.)
            bool scriptChange = !(_lastCommandedDcc is float commanded &&
                MathF.Abs(dcc - commanded) <= 1e-4f);
            VmDccThrottle = dcc;
            if (scriptChange && NativeAutopilotMode is not (NativeTrainControl.Autopilot or NativeTrainControl.AutoManual))
            {
                _owner = TrainControlOwner.Script;
                _ownerReason = $"script SetDCCThrottle {dcc:0.00}";
            }
        }
        if (control.Headlight is bool head)
            Headlight = head;
        if (control.Highbeam is bool highbeam)
            Highbeam = highbeam;
        if (control.DitchFlashing is bool flashing)
            DitchFlashing = flashing;
        if (control.Target is { } tgt)
        {
            VmAutopilotLabel = tgt.Label;
            VmAutopilotTargetKind = tgt.Kind;
            VmAutopilotTargetObjectId = tgt.ObjectId;
            VmAutopilotTargetMinimumSpeed=tgt.MinimumSpeed;
            VmAutopilotTargetMinimumDistance=tgt.MinimumDistance;
            // The sidecar target feed carries the resolved placement, not the native
            // MapObject pointer (+0x21c); a pointer producer would set this alongside the
            // frame control. Clear the previous target's pointer so it cannot leak onto a
            // different target object.
            VmAutopilotTargetPointer = null;
            if (tgt.Ok && tgt.Edge >= 0 && tgt.Edge < network.EdgeCount)
            {
                float length = network.Edge(tgt.Edge).Length;
                VmAutopilotTarget = (tgt.Edge,
                    Math.Clamp(tgt.T, 0f, 1f) * length);
                VmAutopilotError = null;
            }
            else
            {
                VmAutopilotTarget = null;
                VmAutopilotTargetKind = tgt.Kind;
                VmAutopilotError = tgt.Error ??
                    "target has no valid route placement on this network";
            }
            VmAutopilotReached = tgt.Reached;
        }
        else if (control.Dcc is not null || control.Headlight is not null)
        {
            VmAutopilotTarget = null;
            VmAutopilotTargetKind = null;
            VmAutopilotTargetObjectId = null;
            VmAutopilotTargetMinimumSpeed=null;
            VmAutopilotTargetMinimumDistance=null;
            VmAutopilotTargetPointer = null;
        }
        if (control.StopTrain is int stop)
            VmAutopilotStop = stop != ConsistIndex;
        else
            VmAutopilotStop = false;
        if (VmAutopilotTarget is not null || VmAutopilotStop)
        {
            _owner = TrainControlOwner.Autopilot;
            _ownerReason = VmAutopilotTarget is not null
                ? $"target {VmAutopilotLabel ?? "ahead"}"
                : $"stopping train {control.StopTrain}";
        }
        // M4 stage-2: observe the VM-applied owner/target/stop state once per frame owner
        // transition; the runtime treats the same owner as idempotent (default OFF => no-op).
        NativeAiOwnershipObserver83.Observe(this);
    }

    public int FrontVehicleIndex => NativeReadbackOwnsPose ? 0 : Direction > 0 ? Vehicles.Count - 1 : 0;
    public int RearVehicleIndex => NativeReadbackOwnsPose ? Vehicles.Count - 1 : Direction > 0 ? 0 : Vehicles.Count - 1;
    /// <summary>Native FrontPose.Dir already points out of the deque head;
    /// the legacy fitted pose still needs its separate travel multiplier.</summary>
    public int FrontPoseTravelSign=>NativeReadbackOwnsPose?1:Direction;

    /// <summary>Rendered body yaw: the spine data yaw at the pose plus 180 deg
    /// for consist-list reversals. Independent of the direction of travel -
    /// reversing the train must not spin the rake in place (Trainz
    /// CommandReverseTrain leaves the physical vehicles where they are). At
    /// bind this equals the exported WorldYawDeg; the renderer maps it onto
    /// the meshes through ConsistLayout.RenderYawDeg.</summary>
    public float WorldYawDeg(TrainVehicle vehicle)
    {
        float yaw = _network.YawDegAt(vehicle.Pose);
        return yaw + (vehicle.Reversed ? 180f : 0f);
    }

    public float RenderPitchDeg(TrainVehicle vehicle)
    {
        // Data yaw points along the spine; RenderYawDeg faces mesh +Z the
        // opposite way. Consist reversal changes the body, never travel V.
        Vector3 nose = _network.DirectionAt(vehicle.Pose) * (vehicle.Reversed ? 1f : -1f);
        return TrackNetwork.PitchDeg(nose);
    }

    /// <summary>Native raw reverser (0 reverse, 1 neutral, 2 forward) from the
    /// signed DCC demand. Native Turnaround changes each member's control
    /// orientation and reverses its roster; multiplying by conceptual Direction
    /// here would undo that change and reverse the force a second time.
    /// Native force/momentum owns slowing through zero; a direction command must
    /// never reflect the existing momentum or turn the physical vehicles.</summary>
    public uint NativeDccReverser => VmDccThrottle is float dcc
        ? dcc < -.001f ? 0u : dcc <= .001f ? 1u : 2u
        : Physics.Reverser < 0 ? 0u : Physics.Reverser > 0 ? 2u : 1u;

    /// <summary>Original Train.Turnaround (train.gs 655): exchange conceptual
    /// forward/backward without turning any 3D vehicle. It is accepted while
    /// moving, independently of the signed DCC dial. The native force controller
    /// subsequently resolves a requested change against the retained momentum.</summary>
    public void Reverse()
    {
        if (NativeReadbackOwnsPose)
        {
            (NativeTurnaround??throw new InvalidOperationException("Native Turnaround owner is not bound."))();
            Direction = -Direction;
            _reverserStopActive = false;
            if(NativeFrontPose is {} front)FrontPose=front();
            return;
        }
        Physics.Reverser = Direction;
        if (Speed > ReversalSpeedThreshold)
        {
            _reverserStopActive = true;
            return;
        }
        Direction = -Direction;
        UpdateFrontPose();
    }

    internal void RestoreSnapshot(int direction, float speed, double distance,
        bool throttle, bool brake, bool consumed)
    {
        Direction=direction; Speed=speed; Distance=distance;
        Throttle=throttle; Brake=brake; Consumed=consumed;
        // Report 76 P07: the boolean input is the whole manual demand for this
        // entry point, so it also clears the authoritative notch (a later
        // RestorePhysicsState persists the real handle notch when available).
        if (!throttle)
            Physics.ThrottleNotch = 0;
        else if (Physics.ThrottleNotch == 0)
            Physics.ThrottleNotch = 8;
        RecomputePhysics();
        UpdateFrontPose();
    }

    /// <summary>After committing a validated candidate's scene/turntable state,
    /// refresh derived placement without reinterpreting its already restored
    /// versioned handle state through the legacy boolean throttle entry point.</summary>
    internal void RefreshCommittedSceneState()
    {
        RecomputePhysics();
        UpdateFrontPose();
    }

    /// <summary>Restore the persisted physics handle state (P07 additive).</summary>
    internal void RestorePhysicsState(int throttleNotch, int reverser,
        TrainBrakeLevel trainBrake, float independentBrake, int dynamicBrakeMode,
        float dynamicBrakeLevel, bool handbrake, float pipe, float[]? cylinders,
        float[]? independentCylinders = null, float[]? vehiclePipes = null)
    {
        Physics.ThrottleNotch = throttleNotch;
        Physics.Reverser = reverser == 0 ? 0 : Math.Sign(reverser);
        Physics.TrainBrake = trainBrake;
        Physics.IndependentBrake = Math.Clamp(independentBrake, 0f, 1f);
        Physics.DynamicBrakeMode = Math.Clamp(dynamicBrakeMode, 0, 2);
        Physics.DynamicBrakeLevel = Math.Clamp(dynamicBrakeLevel, 0f, 1f);
        Physics.Handbrake = handbrake;
        Physics.Pipe = Math.Clamp(pipe, 0f, 1f);
        if (cylinders is not null)
            for (int i = 0; i < Physics.Vehicles.Count && i < cylinders.Length; i++)
                Physics.Vehicles[i].Cylinder = Math.Clamp(cylinders[i], 0f, 1f);
        if (independentCylinders is not null)
            for (int i = 0; i < Physics.Vehicles.Count &&
                            i < independentCylinders.Length; i++)
                Physics.Vehicles[i].Independent =
                    Math.Clamp(independentCylinders[i], 0f, 1f);
        if (vehiclePipes is not null)
            for (int i = 0; i < Physics.Vehicles.Count &&
                            i < vehiclePipes.Length; i++)
                Physics.Vehicles[i].Pipe = Math.Clamp(vehiclePipes[i], 0f, 1f);
    }

    /// <summary>
    /// Physics + movement for one frame. Speed comes from the shared
    /// <see cref="TrainPhysics"/> model (recovered per-vehicle mass, traction
    /// limits, resistance, gradient and brake state); this method resolves the
    /// control demand, then applies the occupancy gate and advances the poses.
    /// </summary>
    public void Advance(float dt, TrainSim sim)
    {
        if (Consumed)
            return;
        if (_network.Turntables is TurntableNetwork tables && tables.HoldsTrain(this))
        {
            Speed = 0f;
            return;
        }
        // Manual keyboard path: Throttle/Brake booleans remain the simple
        // input; they now drive the recovered physics instead of constants.
        if (_owner == TrainControlOwner.Manual)
        {
            if (Throttle && !Brake)
            {
                _keyboardPowerApplied = VmDccThrottle is null;
                Physics.TrainBrake = TrainBrakeLevel.Release;
                if (Physics.ThrottleNotch == 0)
                    Physics.ThrottleNotch = 8;
            }
            else if (Brake && !Throttle)
            {
                Physics.ThrottleNotch = 0;
                Physics.TrainBrake = TrainBrakeLevel.Full;
            }
            else if (_keyboardPowerApplied && !Throttle)
            {
                Physics.ThrottleNotch = 0;
                _keyboardPowerApplied = false;
            }
        }
        float? targetSpeed = null;
        if (VmAutopilotTarget is { } target)
        {
            float? distance = DistanceToTarget(target);
            // report 55: the brake curve below holds at the 1.0 m standoff,
            // so the reached test must accept that standoff (0.8 m never
            // fired and a stopped-at-target train read as "not reached");
            // reaching the target stops and holds the train (native
            // SetAutopilotTarget semantics), it must not coast on.
            if (distance is null || distance <= 1.05f)
            {
                VmAutopilotReached = true;
                VmAutopilotTarget = null;
                targetSpeed = 0f;
                Speed = 0f;
            }
            else
            {
                // Brake curve uses the recovered available braking of this
                // consist (not the old fixed 0.8 m/s^2). Gravity along the
                // travel direction is subtracted (a downgrade needs less
                // braking, an upgrade more).
                float brakeDecel = MathF.Max(Physics.BrakeDecelMps2, 0.05f);
                float gradeMps2 = Physics.LastGradientPermille / 1000f * TrainPhysics.Gravity;
                float safeDecel = MathF.Max(brakeDecel + gradeMps2, 0.05f);
                float safe = MathF.Sqrt(MathF.Max(2f * safeDecel *
                    (distance.Value - 1.0f), 0f));
                float ceiling = VmDccThrottle is float dcc
                    ? MathF.Abs(dcc) * MaxSpeedMps
                    : MaxSpeedMps;
                targetSpeed = MathF.Min(safe, ceiling);
            }
        }
        else if (VmAutopilotStop)
        {
            targetSpeed = 0f;
        }
        else if (VmDccThrottle is float dcc2)
        {
            targetSpeed = MathF.Abs(dcc2) * MaxSpeedMps;
        }
        else if (Physics.ThrottleNotch > 0 || Physics.HasTraction)
        {
            // Manual notch path: the physics model applies the table effort
            // along the selected reverser; no DCC target.
            if (_reverserStopActive && MathF.Abs(Speed) > 0.3f)
                targetSpeed = null;
            else if (_reverserStopActive)
            {
                _reverserStopActive = false;
                if (Physics.Reverser != 0)
                    Direction = -Physics.Reverser;
                UpdateFrontPose();
            }
        }
        if (_reverserStopActive)
        {
            targetSpeed = 0f;
            Physics.ThrottleNotch = 0;
        }
        float previousSpeed = Speed;
        TrainPhysics.Step(this, targetSpeed, dt);
        if (Physics.RollawaySign < 0 && MathF.Abs(Speed) < 0.05f)
            FlipTravelDirectionForRollaway();

        if (Speed > 1e-6f)
        {
            float consumedDt = Math.Clamp(dt, 0f, TrainPhysics.MaxConsumeSeconds);
            float ds = (previousSpeed + Speed) * 0.5f * consumedDt * Direction;
            float allowed = ClampForOccupancy(sim, ds, out bool held);
            // A held entry stops the train; a tiny legitimate creep must not
            // be mistaken for a block (frame-rate stability).
            if (allowed == 0f && MathF.Abs(ds) > 1e-9f)
            {
                Speed = 0f;
            }
            else if (allowed != 0f)
            {
                foreach (TrainVehicle vehicle in Vehicles)
                    vehicle.Pose = _network.Advance(vehicle.Pose, allowed);
                Distance += allowed;
            }
            // A gate that cuts the frame's motion stops the train at that
            // boundary even when coupler reconstruction leaves a positive
            // sub-micrometre allowance. Numeric equality to zero is not the
            // routing decision. The native world has its own original mover.
            if (held) Speed = 0f;
        }
        UpdateFrontPose();
        Coupler.ObserveRigid(this, dt);
        UpdateBodyDynamics(sim.BodyGeometry,Math.Clamp(dt,0,TrainPhysics.MaxConsumeSeconds));
    }

    public void UpdateBodyDynamics(VehicleTrackGeometry geometry,float dt)
    {
        foreach(var vehicle in Vehicles) UpdateBodyDynamics(geometry,vehicle,dt,null);
    }

    /// <summary>One member's decoded FirstPost body update (native 0x547a14 core): the
    /// speed stores with the 0.3/0.1 thresholds, the two bogie headings through
    /// 0x520ff8's ported arithmetic, and the filtered sway formula.</summary>
    public void UpdateBodyDynamics(VehicleTrackGeometry geometry,TrainVehicle vehicle,float dt,
        float? decodedSpeed)
    {
        ArgumentNullException.ThrowIfNull(geometry);
        ArgumentNullException.ThrowIfNull(vehicle);
        float sign=vehicle.Reversed?1:-1;
        var state=vehicle.BodyDynamics;
        var body=geometry.Body(vehicle.Pose,sign,vehicle.SourceParts,vehicle.BodyInputs,state.Speed,state.Lateral);
        var bogies=vehicle.SourceParts.Where(p=>p.IsBogey).ToArray();
        float front=0,rear=0;
        if(bogies.Length>=2 && body.NativeOrientation is {} parent)
        {
            float Heading(ConsistPartData part)=>NativeVehicleBodyDynamics.BogieHeading(
                geometry.BogieLocalOrientation(vehicle.Pose,sign,part.Offset,parent,part.YawDeg!=0),part.YawDeg!=0);
            front=Heading(bogies[0]);rear=Heading(bogies[^1]);
        }
        // The callback's core consumes the momentum/mass-derived speed when the native
        // post path supplies it; the application mover keeps its train-speed input.
        float speed=decodedSpeed??Speed*Direction*sign;
        state.Update(speed,front,rear,vehicle.BodyInputs.CabinSwayAmount,dt,bogies.Length);
    }

    /// <summary>Signed distance from the front coupler to a target pose along
    /// the travel direction; null when the target lies behind the train or is
    /// not on the route ahead within <paramref name="maxDistance"/>.</summary>
    public float? DistanceToTarget((int Edge, float S) target,
        float maxDistance = 4000f)
    {
        TrackPose walk = FrontPose;
        float travelled = 0f;
        float directionSign = Direction >= 0 ? 1f : -1f;
        for (int guard = 0; guard < 20000 && travelled <= maxDistance; guard++)
        {
            TrackNetwork.EdgeInfo edge = _network.Edge(walk.Edge);
            // world travel sign in edge-S terms
            float travel = walk.Dir * directionSign;
            if (walk.Edge == target.Edge)
            {
                float along = (target.S - walk.S) * travel;
                if (along >= -1e-3f)
                    return travelled + MathF.Max(0f, along);
                return null;   // target edge reached but the point is behind
            }
            float toEnd = travel > 0 ? edge.Length - walk.S : walk.S;
            travelled += toEnd;
            // Advance's signed ds: sign(Direction) * distance moves along the
            // world travel direction whatever the pose Dir is.
            walk = _network.Advance(walk,
                directionSign * (toEnd + 1e-3f));
        }
        return null;
    }

    /// <summary>Pose `metres` from the front coupler along the travel
    /// direction (negative = behind), following the network.</summary>
    public TrackPose WalkFromFront(float metres)
        => _network.Advance(FrontPose,
            metres * (Direction >= 0 ? 1f : -1f));

    /// <summary>Block gate: limit the requested signed advance to the first
    /// edge entry that is occupied by another train or past a dead end.</summary>
    private float ClampForOccupancy(TrainSim sim, float ds, out bool held)
    {
        float allowed = _network.LimitAdvance(FrontPose, ds,
            edge => sim.IsEdgeOccupiedByOther(this, edge), out held);
        // Count a hold only when the gate really cut the advance (0.1 mm+);
        // float rounding at edge crossings must not look like a block.
        if (MathF.Abs(ds) - MathF.Abs(allowed) > 1e-4f)
            BlockedFrames++;
        return allowed;
    }

    public float NextJunctionDistance(out int vertex, out int incomingEdge)
        => _network.DistanceToNextSwitch(FrontPose, FrontPoseTravelSign, out vertex,
            out incomingEdge);

    internal void RefreshFrontPose() => UpdateFrontPose();

    /// <summary>True while an installed native world's readback bridge owns this train's
    /// speed, distance and front pose. <see cref="NativeNormalSession"/> sets it when the
    /// world is installed and clears it on suspension/teardown; while set, the fitted pose
    /// writers must not overwrite the independent native results (the application mover only
    /// runs when no native world is installed).</summary>
    internal bool NativeReadbackOwnsPose { get; set; }
    /// <summary>Current native manager/member owner, installed by readback.
    /// Rebound for newly promoted contact managers, never inferred from Direction.</summary>
    internal Action? NativeTurnaround { get; set; }
    internal Func<TrackPose>? NativeFrontPose { get; set; }
    internal Func<TrackPose>? NativeRearPose { get; set; }

    /// <summary>Diagnostic view of the P04 "stop before the new way takes power" latch. The
    /// application mover clears it in <see cref="Advance"/>; while the native world is installed
    /// that legacy step does not run, so this latch is the evidence the queued
    /// reverser-while-moving card needs (it must be resolved against the native manager
    /// demand instead of a legacy tick that no longer runs).</summary>
    internal bool ReverserStopActive => _reverserStopActive;

    /// <summary>READBACK BRIDGE (I3-actor). Publish the installed native world's current
    /// manager/member results into the application fields the renderer, HUD and the normal
    /// save read: <see cref="Speed"/>, <see cref="Distance"/> and <see cref="FrontPose"/>.
    ///
    /// This is a one-way readback of the native frame, not native continuation: the native
    /// per-car coordinates/poses/momenta are neither stored nor restored by the application
    /// save here (package C / I4 owns that). While <see cref="NativeReadbackOwnsPose"/> is
    /// set, <see cref="UpdateFrontPose"/> is suppressed so a legacy refresh cannot move the
    /// fitted pose underneath the native results.</summary>
    internal void PublishNativeReadback(float speed, double distance, TrackPose frontPose)
    {
        if (!float.IsFinite(speed) || speed < 0)
            throw new ArgumentOutOfRangeException(nameof(speed),
                "The native readback only publishes a finite nonnegative speed.");
        if (!double.IsFinite(distance))
            throw new ArgumentOutOfRangeException(nameof(distance),
                "The native readback only publishes a finite distance.");
        if (frontPose.Edge < 0 || frontPose.Edge >= _network.EdgeCount ||
            !float.IsFinite(frontPose.S) || frontPose.Dir is not (1 or -1))
            throw new ArgumentOutOfRangeException(nameof(frontPose),
                "The native readback requires a pose on the live network.");
        Speed = speed;
        Distance = distance;
        FrontPose = frontPose;
    }

    private void UpdateFrontPose()
    {
        // The native readback publishes the front pose from the native per-car result; the
        // fitted writer must not move it back to the application mover's stale vehicle poses.
        if (NativeReadbackOwnsPose) return;
        if(Vehicles.Count==0)return;
        TrainVehicle front = Vehicles[FrontVehicleIndex];
        FrontPose = _network.Advance(front.Pose,
            Direction > 0 ? front.Length * 0.5f : -front.Length * 0.5f);
    }

    /// <summary>Coupler at the rear of the rake in the direction of travel.</summary>
    public TrackPose RearPose()
    {
        if(NativeReadbackOwnsPose&&NativeRearPose is {} native)return native();
        TrainVehicle rear = Vehicles[RearVehicleIndex];
        return _network.Advance(rear.Pose,
            Direction > 0 ? -rear.Length * 0.5f : rear.Length * 0.5f);
    }

    /// <summary>
    /// Test/placement helper: put the leading coupler at <paramref name="front"/>
    /// and lay the rake out behind it limit-to-limit (walking the network
    /// against the direction of travel).
    /// </summary>
    public void PlaceFrontAt(TrackPose front)
    {
        FrontPose = front;
        for (int k = 0; k < Vehicles.Count; k++)
            Vehicles[k].Pose = _network.Advance(front, OffsetFromFront(k));
        Distance = 0;
    }

    /// <summary>Signed spine offset from the front coupler to vehicle k centre.</summary>
    private float OffsetFromFront(int k)
    {
        float d = 0f;
        if (Direction > 0)
        {
            for (int j = Vehicles.Count - 1; j > k; j--)
                d += Vehicles[j].Length;
            return -(d + Vehicles[k].Length * 0.5f);
        }
        for (int j = 0; j < k; j++)
            d += Vehicles[j].Length;
        return d + Vehicles[k].Length * 0.5f;
    }

    /// <summary>
    /// True when any part of any vehicle lies on the edge. TLTR edges are the
    /// 5 m Catmull-Rom tessellation, so a vehicle covers several edges; the
    /// occupancy gate must see the whole limit-to-limit span, not just the
    /// centre poses (otherwise a follower could enter a 5 m edge that lies
    /// between two vehicles of a leader).
    /// </summary>
    public bool OccupiesEdge(int edge)
    {
        if (Consumed)
            return false;
        foreach (TrainVehicle vehicle in Vehicles)
        {
            TrackPose p = _network.Advance(vehicle.Pose, -vehicle.Length * 0.5f);
            float remaining = vehicle.Length;
            for (int guard = 0; guard < 4096; guard++)
            {
                if (p.Edge == edge)
                    return true;
                TrackNetwork.EdgeInfo e = _network.Edge(p.Edge);
                float toEnd = p.Dir > 0 ? e.Length - p.S : p.S;
                if (toEnd >= remaining - 1e-4f)
                    break;
                remaining -= toEnd;
                p = _network.Advance(p, toEnd + 1e-4f);
            }
        }
        return false;
    }

    /// <summary>HUD gate state: the front cannot move 0.5 m in the travel
    /// direction without entering a block held by another train (or a buffer).</summary>
    public bool NextEdgeHeld(TrainSim sim)
    {
        float probe = 0.5f * FrontPoseTravelSign;
        float allowed = _network.LimitAdvance(FrontPose, probe,
            edge => sim.IsEdgeOccupiedByOther(this, edge));
        return MathF.Abs(allowed) < MathF.Abs(probe) - 1e-4f;
    }

    public string HoldReason(TrainSim sim)
    {
        string reason = "clear";
        float allowed = _network.LimitAdvance(FrontPose, 0.5f * FrontPoseTravelSign, edge =>
        {
            Train? occupant = sim.Trains.FirstOrDefault(t =>
                !ReferenceEquals(t, this) && t.OccupiesEdge(edge));
            if (occupant is null) return false;
            reason = $"occupied edge {edge} by {occupant.Name} (consist {occupant.ConsistIndex})";
            return true;
        });
        return MathF.Abs(allowed) < 0.5f - 1e-4f && reason == "clear"
            ? $"path end or no permitted branch after edge {FrontPose.Edge}, dir {FrontPose.Dir}, travel {Direction}"
            : reason;
    }
}

/// <summary>
/// The sim world: native track network (report 21) + one <see cref="Train"/>
/// per exported consist. Only the active train is driven in the viewer; the API
/// is symmetric so tests can drive several (occupancy).
/// </summary>
public sealed partial class TrainSim
{
    /// <summary>The decoded process-global frame word: the original membership
    /// library reads a two-tier global into every vehicle spec frame rather than
    /// passing it as an argument, so the composition owns a single engine-level
    /// word as the producer. Bumps on membership change; never invented per car.</summary>
    public uint FrameWord { get; private set; }
    public uint BumpFrameWord() { FrameWord++; return FrameWord; }

    private GameplayNativeQueries? _nativeQueries;
    public GameplayNativeQueries NativeQueries => _nativeQueries ??= new(this);
    public bool EnableNativeQueries { get; set; }
    public TrackNetwork Network { get; }
    public List<Train> Trains { get; } = new();

    public VehicleTrackGeometry BodyGeometry { get; set; }
    public TrainSim(TrackNetwork network)
    {Network=network;BodyGeometry=new(network,new VehicleRailSupport(network,0));}

    public bool IsEdgeOccupiedByOther(Train self, int edge)
    {
        foreach (Train train in Trains)
            if (!ReferenceEquals(train, self) && train.OccupiesEdge(edge))
                return true;
        return false;
    }

    /// <summary>Protect the points along connected drivable track, including
    /// vehicle half-lengths. Cartesian proximity alone includes unrelated
    /// parallel tracks and misses a long vehicle spanning the points.
    /// The protection radius is a gameplay approximation, not recovered native
    /// track-circuit dimensions.</summary>
    public bool IsVertexLockedByAnyTrain(int vertex, float radius = 12f)
    {
        if (vertex < 0 || vertex >= Network.VertexCount) return false;
        float reach = Math.Max(0,radius) + Trains.Where(t=>!t.Consumed)
            .SelectMany(t=>t.Vehicles).Select(v=>v.Length*.5f).DefaultIfEmpty(0).Max();
        var distance = new Dictionary<int,float> { [vertex]=0 };
        var pending = new PriorityQueue<int,float>(); pending.Enqueue(vertex,0);
        while (pending.TryDequeue(out int at,out float d))
        {
            if (d > distance[at]) continue;
            foreach(int edge in Network.IncidentEdges(at))
            {
                if (!Network.IsDrivable(edge)) continue;
                var e=Network.Edge(edge); int next=e.A==at?e.B:e.A;
                float nd=d+e.Length;
                if(nd>reach || (distance.TryGetValue(next,out float old) && old<=nd))continue;
                distance[next]=nd;pending.Enqueue(next,nd);
            }
        }
        foreach (Train train in Trains)
        {
            if (train.Consumed) continue;
            foreach (TrainVehicle vehicle in train.Vehicles)
            {
                var e=Network.Edge(vehicle.Pose.Edge);
                float d=float.PositiveInfinity;
                if(distance.TryGetValue(e.A,out float a))d=a+vehicle.Pose.S;
                if(distance.TryGetValue(e.B,out float b))d=Math.Min(d,b+e.Length-vehicle.Pose.S);
                if(d <= radius + vehicle.Length*.5f)return true;
            }
        }
        return false;
    }

    /// <summary>Completed frames that ran through the installed native world (the
    /// <see cref="NativeWorld"/> branch of <see cref="Advance"/>). Zero on a legacy session.</summary>
    public long NativeAdvanceCalls { get; private set; }
    /// <summary>Completed frames that ran through the application mover because no native
    /// world was installed. The acceptance asserts this stops once the world is installed.</summary>
    public long LegacyAdvanceCalls { get; private set; }

    public void Advance(float dt)
    {
        if(NativeWorld is {} native){NativeAdvanceCalls++;native.Advance(dt);return;}
        LegacyAdvanceCalls++;
        foreach (Train train in Trains)
            train.Advance(dt, this);
        if(EnableNativeQueries)NativeQueries.Tick(dt);
    }

    /// <summary>
    /// Bind every exported consist to the network (or only one for isolated
    /// quality runs). Vehicles keep the exported world poses (projected onto
    /// the network, max error ~1e-4 m); effective coupling lengths are derived
    /// from the projected arc coordinates so the limit-to-limit layout is
    /// reproduced exactly (the export placed the ATCH limits; TLCP v2 carries
    /// no length field).
    /// </summary>
    public static TrainSim Build(TrackData track,
        IReadOnlyList<ResolvedConsist> resolved, int? onlyConsist = null) =>
        Build(new TrackNetwork(track), resolved, onlyConsist);

    /// <summary>report 28: pass the union simulation network (rail + welded
    /// connector classes). Binding still only ever lands on rail edges; the
    /// spine walk follows the union continuation so a rake whose tail hangs
    /// over a cross-class knot link still projects monotonically.</summary>
    public static TrainSim Build(TrackNetwork network,
        IReadOnlyList<ResolvedConsist> resolved, int? onlyConsist = null)
    {
        var sim = new TrainSim(network) {EnableNativeQueries=true};
        for (int i = 0; i < resolved.Count; i++)
            if (onlyConsist is null || i == onlyConsist)
                sim.Trains.Add(Bind(network, i, resolved[i]));
        if(network.AuthoredRoute is {} authored)
            foreach(var vehicle in sim.Trains.SelectMany(t=>t.Vehicles))
                if(vehicle.AuthoredSeed is {} seed)authored.ValidateSeed(seed);
        return sim;
    }

    private static Train Bind(TrackNetwork network, int consistIndex,
        ResolvedConsist resolved)
    {
        List<ConsistVehicleData> source = NativeSourceSplineGeometry.InitialLayout(network,
            resolved.Source.Vehicles) ?? resolved.Source.Vehicles;
        int n = source.Count;
        if (n == 0)
            throw new InvalidDataException(
                $"consist {resolved.Source.Name} has no vehicles");
        if (network.Track.VertexCount == 0)
            throw new InvalidDataException("track network is empty");

        // +spine direction: lead vehicle towards the next vehicle (the export
        // walked the rake this way, fix_consists_v5.py directed_path).
        (float _, TrackPose nearestLead) = network.Project(source[0].Position,
            railOnly: true);
        if (source[0].SourceEdge is int savedLead)
        {
            (_,float savedS)=network.ProjectOnEdge(savedLead,source[0].Position);
            nearestLead=new TrackPose {Edge=savedLead,S=savedS,Dir=1};
        }
        Vector3 u0;
        if (n > 1)
        {
            u0 = source[1].Position - source[0].Position;
            if (u0.LengthSquared < 1e-8f)
                u0 = Vector3.UnitZ;
            u0 = Vector3.Normalize(u0);
        }
        else
        {
            u0 = network.DirectionAt(nearestLead);
        }

        float need = 80f;
        foreach (float length in resolved.VehicleLengths)
            need += MathF.Max(length, 1f);
        need = MathF.Max(need, 260f);

        // report 27: the exported positions were built on the previous track
        // graph, so the single nearest edge to the lead can be a short yard
        // stub metres away from the line the rake really stands on (the Deltic
        // yard rake). Candidate rails are the nearest edge of every vehicle;
        // each candidate is scored by the summed squared vehicle-to-spine
        // distance over the whole rake, and a candidate that cannot project
        // the rake monotonically is rejected. This keeps the rake rigid and on
        // one line and is a no-op when the export is already on the network.
        var candidates = new List<int>(n);
        foreach (ConsistVehicleData v in source)
        {
            (float _, TrackPose p) = network.Project(v.Position, railOnly: true);
            if (!candidates.Contains(p.Edge))
                candidates.Add(p.Edge);
        }
        if (source[0].SourceEdge is int authoredLead)
            candidates=new List<int> { authoredLead };

        List<SpineSegment>? spine = null;
        var poses = new TrackPose[n];
        var sigma = new float[n];
        float worstProjection = float.MaxValue;
        float bestCost = float.MaxValue;
        foreach (int edge in candidates)
        {
            (float _, float s) = network.ProjectOnEdge(edge, source[0].Position);
            TrackPose candidate = new() { Edge = edge, S = s, Dir = 1 };
            TrackNetwork.EdgeInfo edgeInfo = network.Edge(edge);
            Vector3 edgeDir = network.Vertex(edgeInfo.B) - network.Vertex(edgeInfo.A);
            candidate.Dir = Vector3.Dot(edgeDir, u0) < 0f ? (sbyte)-1 : (sbyte)1;

            List<SpineSegment> candidateSpine = BuildSpineBothWays(network, candidate, need);
            var candidatePoses = new TrackPose[n];
            var candidateSigma = new float[n];
            float cost = 0f;
            float worst = 0f;
            float previous = float.MinValue;
            bool monotonic = true;
            for (int k = 0; k < n; k++)
            {
                (float distance, float sig, TrackPose pose) =
                    ProjectOnSpine(network, candidateSpine, source[k].Position);
                cost += distance * distance;
                worst = MathF.Max(worst, distance);
                if (sig <= previous)
                    monotonic = false;
                previous = sig;
                candidateSigma[k] = sig;
                candidatePoses[k] = pose;
            }
            if (!monotonic || cost >= bestCost)
                continue;
            bestCost = cost;
            worstProjection = worst;
            spine = candidateSpine;
            Array.Copy(candidatePoses, poses, n);
            Array.Copy(candidateSigma, sigma, n);
        }

        if (spine is null)
            throw new InvalidDataException(
                $"consist {resolved.Source.Name}: vehicle projections do not " +
                "advance along any candidate rail (track data changed?)");
        for (int k=0;k<n;k++)
            if (source[k].SourceEdge is int saved && saved!=poses[k].Edge &&
                (network.PositionAt(poses[k])-source[k].Position).Length>.01f)
                throw new InvalidDataException($"{source[k].Name}: saved session route requires an unsupported branch; refusing nearest-track rebind");

        var vehicles = new List<TrainVehicle>(n);
        var reversed = new bool[n];
        float previousSigma = float.MinValue;
        for (int k = 0; k < n; k++)
        {
            if (sigma[k] <= previousSigma)
                throw new InvalidDataException(
                    $"consist {resolved.Source.Name}: vehicle {k} projects behind " +
                    $"vehicle {k - 1} on the network (track data changed?)");
            previousSigma = sigma[k];
        }

        // Effective lengths: on-graph exports have arc separations exactly
        // (L(k) + L(k+1)) / 2 (limit-to-limit, zero gap), so the sequence is
        // recovered from the projected coordinates and positions reproduce to
        // float precision. When the export is stale (struct21 moved the graph,
        // e.g. the Deltic yard rake clamped at a rail end), the sigma gaps no
        // longer match the coupling; the rake is then laid out limit-to-limit
        // with the exported lengths and best-fit shifted so the rigid rake
        // stays centred over its own projected positions.
        var lengths = new float[n];
        bool sigmaConsistent = true;
        for (int k = 1; k < n && sigmaConsistent; k++)
        {
            float gap = sigma[k] - sigma[k - 1];
            float expected = (MathF.Max(resolved.VehicleLengths[k - 1], 1f) +
                              MathF.Max(resolved.VehicleLengths[k], 1f)) * 0.5f;
            sigmaConsistent = MathF.Abs(gap - expected) <= 1.0f;
        }
        if (sigmaConsistent)
        {
            lengths[0] = MathF.Max(resolved.VehicleLengths[0], 1f);
            for (int k = 1; k < n; k++)
            {
                float derived = 2f * (sigma[k] - sigma[k - 1]) - lengths[k - 1];
                lengths[k] = derived > 1f
                    ? derived
                    : MathF.Max(resolved.VehicleLengths[k], 1f);
            }
        }
        else
        {
            float shiftSum = 0f;
            float offset = 0f;
            for (int k = 0; k < n; k++)
            {
                lengths[k] = MathF.Max(resolved.VehicleLengths[k], 1f);
                if (k > 0)
                    offset += (lengths[k - 1] + lengths[k]) * 0.5f;
                shiftSum += sigma[k] - offset;
            }
            TrackPose anchor = network.Advance(poses[0], shiftSum / n);
            offset = 0f;
            for (int k = 0; k < n; k++)
            {
                if (k > 0)
                    offset += (lengths[k - 1] + lengths[k]) * 0.5f;
                poses[k] = network.Advance(anchor, offset);
            }
        }

        for (int k = 0; k < n; k++)
        {
            float yawError = WrapDeg(source[k].WorldYawDeg - network.YawDegAt(poses[k]));
            reversed[k] = MathF.Abs(yawError) > 90f;
        }

        for (int k = 0; k < n; k++)
        {
            var (frontContact,rearContact)=VehicleContactSpan.Select(source[k].Parts);
            var originalLimits=source[k].Parts.Where(p=>!p.IsBogey && p.OriginalCouplerFront.HasValue && p.OriginalCouplerRear.HasValue)
                .Select(p=>new NativeCouplerOffsets(p.OriginalCouplerFront!.Value,p.OriginalCouplerRear!.Value)).Distinct().ToArray();
            if(originalLimits.Length>1)throw new InvalidDataException($"{source[k].Name}: conflicting original coupling limits");
            vehicles.Add(new TrainVehicle
            {
                Name = source[k].Name,
                SourceConsistIndex = consistIndex, SourceVehicleIndex = k,
                AuthoredSeed = source[k].AuthoredSeed,
                AuthoredRunningNumber98 = source[k].AuthoredRunningNumber98,
                SourceTraincarKuid = source[k].TraincarKuid,
                Length = lengths[k],
                Reversed = reversed[k],
                Pose = poses[k],
                Spec = source[k].PreparedPhysics98 ?? TrainPhysicsCatalog.ResolveTraincar(source[k].TraincarKuid, source[k].Name),
                SourceParts=source[k].Parts,
                ContactFrontZ=frontContact?.Offset.Z,
                ContactRearZ=rearContact?.Offset.Z,
                OriginalCouplerOffsets=originalLimits.Length==1?originalLimits[0]:null,
            });
        }

        // Summed-length reconstruction (centre(k) = lead + sum(L) + L/2) from
        // the lead pose; recorded as the report-21 acceptance number. This is
        // the layout the sim moves, checked against the direct projections.
        float worstReconstruction = 0f;
        float leadOffset = 0f; // vehicle 0 centre
        for (int k = 0; k < n; k++)
        {
            if (k > 0)
                leadOffset += (lengths[k - 1] + lengths[k]) * 0.5f;
            TrackPose reconstructed = network.Advance(poses[0], leadOffset);
            float error = (network.PositionAt(reconstructed) -
                           network.PositionAt(poses[k])).Length;
            if (error > worstReconstruction)
                worstReconstruction = error;
        }

        var train = new Train(network)
        {
            Name = resolved.Source.Name,
            ConsistIndex = consistIndex,
            Vehicles = vehicles,
            BindProjectionError = worstProjection,
            BindReconstructionError = worstReconstruction,
        };
        // Data forward: the direction vehicle 0 faces. All three shipped rakes
        // have car0 (the loco) forward, so travel starts in +spine.
        if (reversed[0])
            train.Reverse();
        else
            train.RefreshFrontPose();
        train.RecomputePhysics();
        train.Physics.StartupParkingBrake=true;
        BindCouplerScaffold(train);
        return train;
    }

    /// <summary>Create the scaffold's stable-identity vehicle states and the
    /// reciprocal rear/front edges of a bound rake. Pure bookkeeping: no pose
    /// or physics value is consumed for motion. Endpoint 1 faces the consist
    /// head (vehicle 0), endpoint 2 the tail.</summary>
    public static void BindCouplerScaffold(Train train)
    {
        train.Coupler.Reset();
        for (int k = 0; k < train.Vehicles.Count; k++)
        {
            TrainVehicle v = train.Vehicles[k];
            string id = CouplerGraphState.StableIdentity(
                v.SourceConsistIndex, v.SourceVehicleIndex, v.Name);
            train.Coupler.AddVehicle(id, v.Name, v.SourceConsistIndex,
                v.SourceVehicleIndex, v.Length, MathF.Max(v.Spec.MassKg, 1f),
                v.Reversed ? -1 : 1);
        }
        for (int k = 0; k + 1 < train.Vehicles.Count; k++)
        {
            train.Coupler.TryLink(StableId(train.Vehicles[k]), 2,
                StableId(train.Vehicles[k + 1]), 1);
        }
        if (CouplerScaffoldRuntime.Enabled)
            train.Coupler.EnableScaffold();
    }

    private static string StableId(TrainVehicle v)
        => CouplerGraphState.StableIdentity(
            v.SourceConsistIndex, v.SourceVehicleIndex, v.Name);

    /// <summary>Walk the network from a lead pose, straightest-first, collecting
    /// spine segments until <paramref name="need"/> metres or a dead end.</summary>
    private static List<SpineSegment> BuildSpine(TrackNetwork network, TrackPose lead,
        float need)
    {
        var spine = new List<SpineSegment>();
        TrackPose walk = lead;
        float accumulated = 0f;
        for (int guard = 0; guard < 4096 && accumulated < need; guard++)
        {
            TrackNetwork.EdgeInfo edge = network.Edge(walk.Edge);
            float toEnd = walk.Dir > 0 ? edge.Length - walk.S : walk.S;
            spine.Add(new SpineSegment
            {
                Edge = walk.Edge,
                Dir = walk.Dir,
                StartS = walk.S,
                Length = toEnd,
                SigmaStart = accumulated,
            });
            accumulated += toEnd;
            int vertex = walk.Dir > 0 ? edge.B : edge.A;
            if (!network.TryChooseStraightest(vertex, walk.Edge, out int next,
                    out sbyte nextDir))
                break;
            walk = new TrackPose
            {
                Edge = next,
                S = nextDir > 0 ? 0f : network.Edge(next).Length,
                Dir = nextDir,
            };
        }
        return spine;
    }

    /// <summary>
    /// Spine covering both sides of a candidate lead pose: the forward walk in
    /// the rake's +spine direction and the backward walk on the other side of
    /// the pose, re-oriented into one monotonically increasing sigma list so a
    /// vehicle north of the lead's projection (a stale export on a line whose
    /// candidate edge starts south of it) still lands on the spine.
    /// </summary>
    private static List<SpineSegment> BuildSpineBothWays(TrackNetwork network,
        TrackPose lead, float need)
    {
        List<SpineSegment> forward = BuildSpine(network, lead, need);
        var backPose = new TrackPose
        {
            Edge = lead.Edge,
            S = lead.S,
            Dir = (sbyte)-lead.Dir,
        };
        List<SpineSegment> backward = BuildSpine(network, backPose, need);

        float totalBack = 0f;
        foreach (SpineSegment segment in backward)
            totalBack += segment.Length;
        var combined = new List<SpineSegment>(forward.Count + backward.Count);
        float cumulative = -totalBack;
        for (int i = backward.Count - 1; i >= 0; i--)
        {
            SpineSegment segment = backward[i];
            combined.Add(new SpineSegment
            {
                Edge = segment.Edge,
                Dir = (sbyte)-segment.Dir,
                StartS = segment.StartS + segment.Dir * segment.Length,
                Length = segment.Length,
                SigmaStart = cumulative,
            });
            cumulative += segment.Length;
        }
        combined.AddRange(forward);
        return combined;
    }

    private static (float Distance, float Sigma, TrackPose Pose) ProjectOnSpine(
        TrackNetwork network, List<SpineSegment> spine, Vector3 point)
    {
        float bestDistance = float.MaxValue;
        float bestSigma = 0f;
        TrackPose bestPose = default;
        foreach (SpineSegment segment in spine)
        {
            Vector3 a = network.PositionAt(new TrackPose
            {
                Edge = segment.Edge,
                S = segment.StartS,
                Dir = segment.Dir,
            });
            Vector3 b = network.PositionAt(new TrackPose
            {
                Edge = segment.Edge,
                S = segment.StartS + segment.Dir * segment.Length,
                Dir = segment.Dir,
            });
            Vector3 ab = b - a;
            float lengthSq = ab.LengthSquared;
            float t = lengthSq > 1e-9f
                ? Math.Clamp(Vector3.Dot(point - a, ab) / lengthSq, 0f, 1f)
                : 0f;
            float distance = (point - TrackNetwork.LerpSegment(a, b, t)).Length;
            if (distance < bestDistance)
            {
                bestDistance = distance;
                bestSigma = segment.SigmaStart + t * segment.Length;
                bestPose = new TrackPose
                {
                    Edge = segment.Edge,
                    S = segment.StartS + segment.Dir * (t * segment.Length),
                    Dir = segment.Dir,
                };
            }
        }
        return (bestDistance, bestSigma, bestPose);
    }

    private static float WrapDeg(float deg)
    {
        deg %= 360f;
        if (deg > 180f) deg -= 360f;
        if (deg < -180f) deg += 360f;
        return deg;
    }

    private sealed class SpineSegment
    {
        public int Edge { get; init; }
        public sbyte Dir { get; init; }
        public float StartS { get; init; }
        public float Length { get; init; }
        public float SigmaStart { get; init; }
    }
}

/// <summary>Headless sim runner for `--sim-run` and the selftest: full-throttle
/// integration at a fixed dt with quality/determinism checks.</summary>
public static class SimCheck
{
    public sealed class RunResult
    {
        public required string TrainName { get; init; }
        public float Speed { get; set; }
        public float MaxSpeed { get; set; }
        public bool Monotonic { get; set; } = true;
        public bool ReachedCap { get; set; }
        public bool HasNaN { get; set; }
        public int BlockedFrames { get; set; }
        public float MaxNetworkDeviation { get; set; }
        /// <summary>Min |cos| between the rendered +Z nose and the track tangent;
        /// &lt; 0.999 means a vehicle renders crosswise (mirror regression).</summary>
        public float MinNoseAlignment { get; set; } = 1f;
        /// <summary>Min cos between the front vehicle's rendered nose and the
        /// spawn travel direction; &lt; 0.999 means the train drives tail-first.</summary>
        public float FrontFacesTravel { get; set; } = 1f;
        public double Distance { get; set; }
        /// <summary>report 32: max per-frame heading step of the front vehicle
        /// (deg/frame at 60 Hz). Chord sampling steps at every knot; the
        /// smooth centerline keeps this at curvature x speed x dt.</summary>
        public float MaxYawStepDeg { get; set; }
        public int MaxYawStepFrame { get; set; } = -1;
        public Vector3 MaxYawStepPosition { get; set; }
        public int MaxYawStepEdge { get; set; } = -1;
        public float MaxYawStepS { get; set; }
        public sbyte MaxYawStepDir { get; set; }
        public int MaxYawStepPrevEdge { get; set; } = -1;
        public float MaxYawStepPrevS { get; set; }
        public sbyte MaxYawStepPrevDir { get; set; }
        public float MaxYawStepPrevYaw { get; set; }
        public float MaxYawStepYaw { get; set; }
        public Vector3 MaxYawStepDirVec { get; set; }
        public Vector3 MaxYawStepPrevDirVec { get; set; }
        public List<(int Edge, float S, sbyte Dir, float Yaw, float X, float Y, float Z)>
            YawTrace { get; } = new();
        public float[] FinalPositions { get; set; } = Array.Empty<float>();
        /// <summary>Recovered consist speed limit of the tested train (m/s).</summary>
        public float MaxSpeedLimitMps { get; set; }
        /// <summary>Recovered consist mass (kg) and force totals at start.</summary>
        public float MassKg { get; set; }
        public float TractiveLimitN { get; set; }
        public float BrakeForceFullN { get; set; }
        public string PhysicsSource { get; set; } = "";
        /// <summary>report 29: distinct edges visited per class (0 rail,
        /// 1 road, 2 fence, 3 wire, 4 trees) - proves no train drives along a
        /// fence/tree/wire chain.</summary>
        public Dictionary<int, int> VisitedEdgesByClass { get; } = new();
        public List<string> Errors { get; } = new();
        public bool Ok => Errors.Count == 0;
    }

    public const float FixedDt = 1f / 60f;

    /// <summary>Build a fresh sim, drive one train full throttle for the given
    /// duration at a fixed dt and collect quality metrics.</summary>
    public static RunResult Run(TrackData track,
        IReadOnlyList<ResolvedConsist> resolved, int consistIndex, float seconds,
        float dt = FixedDt) =>
        Run(new TrackNetwork(track), resolved, consistIndex, seconds, dt);

    /// <summary>report 28: run on the union simulation network (the drivable
    /// graph the viewer uses).</summary>
    public static RunResult Run(TrackNetwork network,
        IReadOnlyList<ResolvedConsist> resolved, int consistIndex, float seconds,
        float dt = FixedDt)
    {
        if (consistIndex < 0 || consistIndex >= resolved.Count)
            throw new ArgumentOutOfRangeException(nameof(consistIndex));
        TrainSim sim = TrainSim.Build(network, resolved, consistIndex);
        Train train = sim.Trains[0];
        // Exercise the DCC controller (the shipped HUD path) at full demand.
        train.Throttle = true;
        train.VmDccThrottle = 1f;

        var result = new RunResult { TrainName = train.Name };
        result.MaxSpeedLimitMps = train.MaxSpeedMps;
        result.MassKg = train.Physics.MassKg;
        result.TractiveLimitN = train.Physics.TractiveLimitN;
        result.BrakeForceFullN = train.Physics.BrakeForceFullN;
        result.PhysicsSource = TrainPhysicsCatalog.SourceDescription;
        int steps = Math.Max(1, (int)MathF.Round(seconds / dt));
        var positions = new float[train.Vehicles.Count * 3];
        var visited = new HashSet<int>();
        int checkpointEvery = Math.Max(1, steps / 12);
        float previousYaw = float.NaN;
        TrackPose prevYawPose = default;
        const int TraceCount = 16;
        var trace = new (int Edge, float S, sbyte Dir, float Yaw, float X, float Y,
            float Z)[TraceCount];
        int traceHead = 0, traceCount = 0;
        for (int step = 0; step < steps; step++)
        {
            sim.Advance(dt);
            foreach (TrainVehicle vehicle in train.Vehicles)
                visited.Add(vehicle.Pose.Edge);
            TrainVehicle front = train.Vehicles[train.FrontVehicleIndex];
            float yaw = network.YawDegAt(front.Pose);
            Vector3 frontPos = network.PositionAt(front.Pose);
            trace[traceHead] = (front.Pose.Edge, front.Pose.S, front.Pose.Dir,
                yaw, frontPos.X, frontPos.Y, frontPos.Z);
            traceHead = (traceHead + 1) % TraceCount;
            if (traceCount < TraceCount)
                traceCount++;
            if (!float.IsNaN(previousYaw))
            {
                float yawDelta = (yaw - previousYaw) % 360f;
                if (yawDelta > 180f)
                    yawDelta -= 360f;
                if (yawDelta < -180f)
                    yawDelta += 360f;
                float absDelta = MathF.Abs(yawDelta);
                if (absDelta > result.MaxYawStepDeg)
                {
                    result.MaxYawStepDeg = absDelta;
                    result.MaxYawStepFrame = step;
                    result.MaxYawStepPosition = frontPos;
                    result.MaxYawStepEdge = front.Pose.Edge;
                    result.MaxYawStepS = front.Pose.S;
                    result.MaxYawStepDir = front.Pose.Dir;
                    result.MaxYawStepPrevEdge = prevYawPose.Edge;
                    result.MaxYawStepPrevS = prevYawPose.S;
                    result.MaxYawStepPrevDir = prevYawPose.Dir;
                    result.MaxYawStepPrevYaw = previousYaw;
                    result.MaxYawStepYaw = yaw;
                    result.MaxYawStepDirVec = network.DirectionAt(front.Pose);
                    result.MaxYawStepPrevDirVec =
                        network.DirectionAt(prevYawPose);
                    result.YawTrace.Clear();
                    for (int t = 0; t < traceCount; t++)
                    {
                        int at = (traceHead - traceCount + t + TraceCount * 2) %
                            TraceCount;
                        result.YawTrace.Add(trace[at]);
                    }
                }
            }
            previousYaw = yaw;
            prevYawPose = front.Pose;
            float speed = train.Speed;
            if (!float.IsFinite(speed))
                result.HasNaN = true;
            // Speed must rise monotonically until the consist's recovered
            // limit or the first hold (a buffer/block brings the train to a
            // controlled stop).
            float cap = train.MaxSpeedMps;
            if (step > 0 && train.BlockedFrames == 0 &&
                speed + 1e-6f < result.Speed &&
                result.Speed < cap - 1e-4f)
                result.Monotonic = false;
            result.Speed = speed;
            result.MaxSpeed = MathF.Max(result.MaxSpeed, speed);
            if (speed >= cap - 1e-3f)
                result.ReachedCap = true;

            foreach (TrainVehicle vehicle in train.Vehicles)
                if (!float.IsFinite(vehicle.Pose.S))
                    result.HasNaN = true;

            if (step % checkpointEvery == 0 || step == steps - 1)
                CheckPositions(sim, train, positions, result);
        }
        result.Distance = train.Distance;
        result.FinalPositions = positions;
        result.BlockedFrames = train.BlockedFrames;
        foreach (int edge in visited)
        {
            int cls = network.Edge(edge).Class;
            result.VisitedEdgesByClass[cls] =
                result.VisitedEdgesByClass.GetValueOrDefault(cls) + 1;
            if (!network.IsDrivable(edge))
                result.Errors.Add(
                    $"train visited non-drivable edge {edge} (class {cls})");
        }
        if (result.HasNaN)
            result.Errors.Add("NaN/Inf in sim state");
        if (result.MaxNetworkDeviation > 0.01f)
            result.Errors.Add(
                $"vehicle left the network by {result.MaxNetworkDeviation:F4} m");
        if (!result.Monotonic)
            result.Errors.Add("speed not monotonic before a hold");
        if (result.MinNoseAlignment < 0.999f)
            result.Errors.Add(
                $"a vehicle renders crosswise to its track (nose alignment " +
                $"{result.MinNoseAlignment:F4} < 0.999)");
        // Freight can lead with a wagon or a reversed locomotive. Physical
        // alignment is checked above; nose versus travel is diagnostic only.
        return result;
    }

    private static void CheckPositions(TrainSim sim, Train train, float[] positions,
        RunResult result)    {
        for (int v = 0; v < train.Vehicles.Count; v++)
        {
            Vector3 p = sim.Network.PositionAt(train.Vehicles[v].Pose);
            positions[v * 3] = p.X;
            positions[v * 3 + 1] = p.Y;
            positions[v * 3 + 2] = p.Z;
            if (!float.IsFinite(p.X) || !float.IsFinite(p.Y) || !float.IsFinite(p.Z))
                result.HasNaN = true;
            (float distance, _) = sim.Network.Project(p);
            if (distance > result.MaxNetworkDeviation)
                result.MaxNetworkDeviation = distance;

            // The rendered +Z nose must lie along the track tangent (bodies
            // parallel to the rails) whatever the travel direction: the export
            // yaw is front-to-back and RenderYawDeg maps it onto the +Z mesh.
            // The front vehicle must additionally face the spawn travel way.
            Vector3 dir = sim.Network.DirectionAt(train.Vehicles[v].Pose);
            float horizontal = MathF.Sqrt(dir.X * dir.X + dir.Z * dir.Z);
            if (horizontal > 1e-6f)
            {
                float renderYaw = ConsistLayout.RenderYawDeg(
                    train.WorldYawDeg(train.Vehicles[v]));
                var nose = new Vector3(
                    MathF.Sin(MathHelper.DegreesToRadians(renderYaw)), 0f,
                    MathF.Cos(MathHelper.DegreesToRadians(renderYaw)));
                float along = (nose.X * dir.X + nose.Z * dir.Z) / horizontal;
                result.MinNoseAlignment = MathF.Min(result.MinNoseAlignment,
                    MathF.Abs(along));
                if (v == train.FrontVehicleIndex)
                {
                    float travelAlong = along * (train.Direction < 0 ? -1f : 1f);
                    result.FrontFacesTravel = MathF.Min(result.FrontFacesTravel,
                        travelAlong);
                }
            }
        }
    }

    /// <summary>Human-readable edge-class histogram ("rail:12 road:3 ...").</summary>
    private static string ClassHistogram(Dictionary<int, int> byClass)
    {
        string[] names = { "rail", "road", "fence", "wire", "trees" };
        var parts = new List<string>();
        foreach (KeyValuePair<int, int> kv in byClass.OrderBy(kv => kv.Key))
            parts.Add($"{(kv.Key < names.Length ? names[kv.Key] : "cls" + kv.Key)}:" +
                      $"{kv.Value}");
        return parts.Count == 0 ? "none" : string.Join(" ", parts);
    }

    /// <summary>`--sim-run SECONDS [--train N]` driver.</summary>
    public static int RunCli(string assetsDir, float seconds, int trainIndex,
        bool fix22 = true, string? mapId = null)
    {
        try
        {
            SceneAssets assets = AssetLoader.Load(assetsDir, mapId);
            List<ResolvedConsist> resolved =
                ConsistLayout.Resolve(assets.Consists, assets.Meshes);
            TrackNetwork network = TrackNetwork.CreateSimNetwork(assets, fix22);
            Console.WriteLine(
                $"sim-run: {seconds:F1} s, dt {FixedDt:F5} s, full throttle, " +
                (trainIndex >= 0 ? $"train {trainIndex}" : "all trains") +
                $" (union network {network.VertexCount} v / {network.EdgeCount} e)");
            int errors = 0;
            var indices = new List<int>();
            if (trainIndex >= 0)
            {
                if (trainIndex >= resolved.Count)
                {
                    Console.Error.WriteLine(
                        $"sim-run: --train {trainIndex} out of range " +
                        $"(0..{resolved.Count - 1})");
                    return 2;
                }
                indices.Add(trainIndex);
            }
            else
            {
                for (int i = 0; i < resolved.Count; i++)
                    indices.Add(i);
            }

            foreach (int i in indices)
            {
                RunResult result = Run(network, resolved, i, seconds);
                string yawStepText = result.MaxYawStepEdge >= 0 &&
                    result.MaxYawStepEdge < network.EdgeCount
                    ? $"(frame {result.MaxYawStepFrame}, edge {result.MaxYawStepEdge} " +
                      $"class {network.Edge(result.MaxYawStepEdge).Class} " +
                      $"dir {result.MaxYawStepDir} s {result.MaxYawStepS:F1} " +
                      $"yaw {result.MaxYawStepYaw:F1} " +
                      $"v({result.MaxYawStepDirVec.X:F2}," +
                      $"{result.MaxYawStepDirVec.Y:F2}," +
                      $"{result.MaxYawStepDirVec.Z:F2}) <- prev edge " +
                      $"{result.MaxYawStepPrevEdge} " +
                      $"dir {result.MaxYawStepPrevDir} s {result.MaxYawStepPrevS:F1} " +
                      $"yaw {result.MaxYawStepPrevYaw:F1} " +
                      $"v({result.MaxYawStepPrevDirVec.X:F2}," +
                      $"{result.MaxYawStepPrevDirVec.Y:F2}," +
                      $"{result.MaxYawStepPrevDirVec.Z:F2}), " +
                      $"pos {result.MaxYawStepPosition.X:F1}," +
                      $"{result.MaxYawStepPosition.Y:F1}," +
                      $"{result.MaxYawStepPosition.Z:F1}, " +
                      $"A {network.Vertex(network.Edge(result.MaxYawStepEdge).A).X:F1}," +
                      $"{network.Vertex(network.Edge(result.MaxYawStepEdge).A).Y:F1}," +
                      $"{network.Vertex(network.Edge(result.MaxYawStepEdge).A).Z:F1} " +
                      $"B {network.Vertex(network.Edge(result.MaxYawStepEdge).B).X:F1}," +
                      $"{network.Vertex(network.Edge(result.MaxYawStepEdge).B).Y:F1}," +
                      $"{network.Vertex(network.Edge(result.MaxYawStepEdge).B).Z:F1})"
                    : "(no yaw step recorded - train did not move)";
                Console.WriteLine(
                    $"  {result.TrainName}: v {result.MaxSpeed:F2} m/s " +
                    $"({result.MaxSpeed * 3.6f:F1} km/h), dist {Math.Abs(result.Distance):F1} m, " +
                    $"monotonic {(result.Monotonic ? "yes" : "NO")}, " +
                    $"cap {(result.ReachedCap ? "reached" : "not reached")}, " +
                    $"NaN {(result.HasNaN ? "YES" : "no")}, " +
                    $"held {result.BlockedFrames} frames, " +
                    $"max offset from network {result.MaxNetworkDeviation * 1000:F2} mm, " +
                    $"nose align {result.MinNoseAlignment:F4}, " +
                    $"front faces travel {result.FrontFacesTravel:F4}, " +
                    $"yaw step max {result.MaxYawStepDeg:F3} deg/frame " +
                    yawStepText + ", " +
                    $"edges visited {ClassHistogram(result.VisitedEdgesByClass)}");
                foreach (string error in result.Errors)
                    Console.Error.WriteLine("    ERROR: " + error);
                if (result.MaxYawStepDeg > 30f)
                    for (int t = 0; t < result.YawTrace.Count; t++)
                    {
                        var e = result.YawTrace[t];
                        Console.WriteLine(
                            $"      yaw trace {t,2}: edge {e.Edge} dir {e.Dir} " +
                            $"s {e.S:F2} yaw {e.Yaw:F1} " +
                            $"pos {e.X:F1},{e.Y:F1},{e.Z:F1}");
                    }
                if (!result.Ok || !result.Monotonic)
                    errors++;

                RunResult again = Run(network, resolved, i, seconds);
                float worstDelta = 0f;
                for (int k = 0; k < result.FinalPositions.Length; k++)
                    worstDelta = MathF.Max(worstDelta, MathF.Abs(
                        result.FinalPositions[k] - again.FinalPositions[k]));
                Console.WriteLine(
                    $"    determinism: max position delta {worstDelta:E3} m " +
                    $"({(worstDelta == 0f ? "bitwise identical" : "differs")})");
                if (worstDelta != 0f)
                    errors++;
            }
            Console.WriteLine(errors == 0 ? "sim-run: OK" : $"sim-run: {errors} ERRORS");
            return errors == 0 ? 0 : 1;
        }
        catch (Exception e)
        {
            Console.Error.WriteLine("sim-run: FAILED");
            Console.Error.WriteLine(e);
            return 1;
        }
    }
}
