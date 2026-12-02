using OpenTK.Mathematics;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

// I4 — full current native continuation (package C).
//
// This schema is the versioned native world block of the ordinary session save. It carries
// the installed native world's CURRENT state so a fresh process can rebuild it and continue
// the advanced world instead of re-binding the authored initial seeds.
//
// Producer classification (also emitted into the I4 receipt by NativeContinuationInventory):
// every row below names the real owner that produced it. Items with no durable producer are
// named on NativeContinuationInventory.Unsupported and are NOT fabricated here.
//
// Backward readability: the block is additive. An older save has no `native` property, so
// SnapshotStore deserializes it as null and the legacy/readback path is used. A newer block
// version is refused closed by NativeContinuation.ValidateForRestore.
//
// Durable identity, never a diagnostic pointer: cars are keyed by their SourceKey plus the
// allocated native identity; managers by the Train consist index plus the manager identity;
// split clones by source consist index plus clone manager identity; authored objects by their
// route-object id; posted messages by name (the router interns names itself); registry
// entries by their authored node id. Nothing here stores a native address.

/// <summary>One authored coordinate in the handle/arc domain (native +0x8c style record).</summary>
public sealed class SnapshotNativeCoordinate
{
    public int Edge { get; set; }
    public float Distance { get; set; }
    public bool Flipped { get; set; }
}

/// <summary>One sampled sector point with its raw projected flag byte.</summary>
public sealed class SnapshotNativePoint
{
    public uint Sector { get; set; }
    public float X { get; set; }
    public float Y { get; set; }
    public float Z { get; set; }
    public byte RawFlag { get; set; }
}

public sealed class SnapshotNativeBody
{
    public SnapshotNativePoint Centre { get; set; } = new();
    public float QX { get; set; }
    public float QY { get; set; }
    public float QZ { get; set; }
    public float QW { get; set; }
    public float Grade { get; set; }
}

/// <summary>Per-car native state: authored coordinate/body/bogies with their valid/stale cache
/// stores, the raw generation flags and curve cache, the solver's longitudinal state, and the
/// retained member stores the membership lifecycle writes. Producer: NativeSourceVehicleGeometry
/// (+ NativeMotionVehicle / NativeVehiclePointCache / NativeMotionGeometryState) and
/// NativeManagerMembershipBinding.MemberState.</summary>
public sealed class SnapshotNativeVehicle
{
    public string Id { get; set; } = "";
    public uint NativeIdentity { get; set; }
    public SnapshotNativeCoordinate Coordinate { get; set; } = new();
    /// <summary>The five point-cache coordinates (front, rear, centre, bogie0, bogie1).</summary>
    public List<SnapshotNativeCoordinate> PointCoordinates { get; set; } = new();
    /// <summary>The five sampled point-cache points, raw bits of the projected values.</summary>
    public List<SnapshotNativePoint> Points { get; set; } = new();
    /// <summary>Native +0x8f4 word: valid/stale cache masks (0x20/0x40/0x80/0x100 coordinates,
    /// 1/2/4/8/0x10 points, 0x200/0x400 gap marks, 0x800 body published, 0x1000 curve cache).</summary>
    public uint RefreshFlags { get; set; }
    public bool PlacementInvalid { get; set; }
    public double TotalRequestedDistance { get; set; }
    public double DistanceSinceRefresh { get; set; }
    public double CachedCurveDegrees { get; set; }
    /// <summary>Additive member+4e8; absent only in older native/v1 saves.</summary>
    public float? DerailAngleRadians {get;set;}
    public bool TraversalCompleted { get; set; } = true;
    public float Height { get; set; }
    public byte SpanHeightFlag { get; set; }
    public float PitchRate { get; set; }
    public float Speed { get; set; }
    public float RollRate { get; set; }
    public float Lateral { get; set; }
    /// <summary>Captured asset spans (front coupler, rear coupler, bogie0, bogie1); validated
    /// against the freshly loaded source spans before any store.</summary>
    public float[] Offsets { get; set; } = new float[4];
    public SnapshotNativeBody? Body { get; set; }
    /// <summary>Separate original free rigid owner, absent for on-rail vehicles.</summary>
    public SnapshotNativeOffTrack? OffTrack { get; set; }
    public SnapshotNativeRigidHistory? RigidHistory {get;set;}
    public byte Derailed { get; set; }
    /// <summary>Original durable logical +b98 flag; playback handles/phases are transient.</summary>
    public byte? HornSounding { get; set; }
    /// <summary>Additive per-car+b24 request; omitted by older PC saves.</summary>
    public float? HornDemand { get; set; }
    /// <summary>Optional observed original+8d8 value. Missing old data stays unknown, never fabricated empty.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public NativeRunningNumber126.Snapshot? RunningNumber {get;set;}
    /// <summary>Optional original per-physical-bogie clocks. Actual Scene/GPU
    /// readiness and resource handles are never serialized.</summary>
    public NativeVehicleAnimationModel.Snapshot? Animation {get;set;}

    // ---- solver state (NativeMotionVehicle, native +0x8c owner) ------------------------
    public double MomentumKgMps { get; set; }
    /// <summary>Additive original member+4f0, absent old saves retain ctor0.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public float? SourceVelocityDisplacement {get;set;}
    public double MassKg { get; set; }
    public bool FrontConnected { get; set; }
    public bool RearConnected { get; set; }
    public double FrontGapMeters { get; set; }
    public double RearGapMeters { get; set; }
    public bool Frozen { get; set; }
    public int MotionBlockerWord { get; set; }
    public double PredictionMeters { get; set; }
    public double CorrectionMeters { get; set; }
    public double RemainderMeters { get; set; }
    public double FrontAccumulator { get; set; }
    public double RearAccumulator { get; set; }
    public double FrontReadback { get; set; }
    public double RearReadback { get; set; }
    // Additive original per-car contact/illumination stores. Older native/v1
    // saves omit these and retain captured constructor defaults.
    public byte CouplingFeedbackSuppressed { get; set; }
    public byte CouplerBreakageEnabled { get; set; }
    public byte SpecialCoupling { get; set; }
    public bool? Highbeam { get; set; }
    public bool? DitchFlashing { get; set; }
    public bool? HeadlightPower { get; set; }

    // ---- retained member stores (native membership lifecycle) -------------------------
    public uint ConnectedMode { get; set; }
    public uint ManagerLinkWord { get; set; }
    public byte ManagerLinkByte { get; set; }
    public uint SpecificationWord34 { get; set; }
    public byte SpecificationByte2a4 { get; set; }
    public byte SpecificationByte2cc { get; set; }
    public float SpecificationValue2d0 { get; set; }
    /// <summary>NativePhysicalMembership control orientation byte (source direction).</summary>
    public byte PhysicalOrientation { get; set; }
}

/// <summary>One composed Train manager's ordered native membership. Producer:
/// NativeManagerMembershipBinding.Owners (manager+0x1d0 collections).</summary>
public sealed class SnapshotNativeTrain
{
    public int ConsistIndex { get; set; }
    public string Name { get; set; } = "";
    public uint NativeIdentity { get; set; }
    public bool Consumed { get; set; }
    public List<string> Members { get; set; } = new();
}

/// <summary>Every scalar store of NativeManagerState (recovered manager fields +0xa4..+0x2cc),
/// plus the threshold values and speed-notification flags that alias other manager state.
/// Producer: the train's NativeManagerControlGraph.State (the same object the manager main and
/// post phases read). Object references (+0x21c object pointer, +0x220 strong reference,
/// +0x224 area pointer) are NOT persisted as pointers: the target record is restored from the
/// durable route-object identity instead (see SetTargetIdentity), and a nonzero reference with
/// no durable identity is a named unsupported restore row.</summary>
public sealed class SnapshotNativeManager
{
    public int ConsistIndex { get; set; }
    public uint ManagerId { get; set; }
    public float TrainHandle { get; set; }
    public uint Reverser { get; set; }
    public uint DynamicMode { get; set; }
    public float AuxiliaryInput { get; set; }
    public uint EpSelector { get; set; }
    public uint EpPosition { get; set; }
    public uint AuxiliaryMode { get; set; }
    public uint TrainMode { get; set; }
    public float Demand { get; set; }
    public float Damping { get; set; }
    public float Thrashing { get; set; }
    /// <summary>Optional in old checkpoints; absence preserves the original constructor2.</summary>
    public uint? TrainPriorityNumber { get; set; }
    /// <summary>Additive119; absence preserves original constructor1.</summary>
    public byte? ShowInConsistMenu {get;set;}
    public NativeDesktopControlInputs? DesktopInputs {get;set;}
    public uint Mode { get; set; }
    public float AuxiliaryTimestamp { get; set; }
    public byte Hold { get; set; }
    public float Scale { get; set; }
    public float AverageMemberValue { get; set; }
    public uint LimitingObject { get; set; }
    public float Limit { get; set; }
    public float FloatingOffset { get; set; }
    public byte FloatingEnabled { get; set; }
    public float Timer { get; set; }
    public double TrackAudioAccumulator { get; set; }
    public int TrackAudioBucket { get; set; }
    public int TrackAudioRotation { get; set; }
    public uint EmptyAge { get; set; }
    public byte Frozen { get; set; }
    public byte PostPending { get; set; }
    public byte InitializationEnabled { get; set; }
    public uint Parameter { get; set; }
    public byte MemberFlag { get; set; }
    public byte? DitchFlag { get; set; }
    public byte? Highbeam { get; set; }
    public byte? Sanding { get; set; }
    public byte Pulse { get; set; }
    public float PulseRemaining { get; set; }
    public float Advisory { get; set; }
    public uint ControlType { get; set; }
    public float TurnaroundDeadline { get; set; }
    /// <summary>Optional additive retained manager+f0/+124 position owners.
    /// Old saves omit the block and retain the reconstructed default owner.</summary>
    public uint[]? FollowupCurrent { get; set; }
    public uint[]? FollowupTarget { get; set; }
    public float? FollowupRate { get; set; }
    public byte ForceEnabled { get; set; }
    public float GraceTimer { get; set; }
    public byte GraceEnabled { get; set; }
    public uint Policy { get; set; }
    public float TrainLength { get; set; }
    public byte Stop { get; set; }
    public byte Started { get; set; }
    public int StationaryFrames { get; set; }
    public float LastDemand { get; set; }
    public float DemandDeadline { get; set; }
    public byte BrakeLight { get; set; }
    public float BrakeDeadline { get; set; }
    public uint TargetObject { get; set; }
    public uint TargetArea { get; set; }
    public float TargetMinimumSpeed { get; set; }
    public float TargetMinimumDistance { get; set; }
    public SnapshotNativeSpatial? TargetPose { get; set; }
    public double WeightedMass { get; set; }
    public byte ExtraBrake { get; set; }
    public uint CurrentWord288 { get; set; }
    public uint PreviousWord28c { get; set; }
    public uint CurrentWord290 { get; set; }
    public uint PreviousWord294 { get; set; }
    public float UnforcedWord1d8 { get; set; }
    public float UnforcedSpeed1dc { get; set; }
    public float SignedSpeed { get; set; }
    public double ExternalRate { get; set; }
    public double ExternalRemaining { get; set; }
    public float Clearance { get; set; }
    public float BrakingSpan { get; set; }
    public float SpeedFactor { get; set; }
    public int MembershipSerial { get; set; }
    public byte ClassMarker { get; set; }
    public int DeclaredMemberCount { get; set; }
    public byte FrontBlockSeen { get; set; }
    public double FrontBlockDistance { get; set; }
    public uint FrontBlockObject { get; set; }
    public byte RearBlockSeen { get; set; }
    public double RearBlockDistance { get; set; }
    public uint RearBlockObject { get; set; }
    /// <summary>manager+0x124 target reference identity (the port's durable object identity).</summary>
    public uint TargetReferenceIdentity { get; set; }
    /// <summary>NativeManagerThresholds.Values[4] (0x56c738 admission scalars).</summary>
    public float[] ThresholdValues { get; set; } = new float[4];
    /// <summary>NativeManagerSpeedNotifications.Flags (0x1ac + the three hysteresis bytes).</summary>
    public uint SpeedNotificationFlags { get; set; }
}

public sealed class SnapshotNativeSpatial
{
    public short SectorX { get; set; }
    public short SectorY { get; set; }
    public float X { get; set; }
    public float Y { get; set; }
    public float Z { get; set; }
}

/// <summary>A split-clone manager (native 0x56e0e8). Producer: NativeProductionSplitManagers /
/// CreateManagerClone + the clone's own manager state. Capture covers the active manager row
/// (identity, class/mode/control words, membership serial, WorldList slot, activation/steps,
/// ordered members, recorded pre-split order and every manager scalar/threshold store).
///
/// Restore is a real lifecycle now: the pre-split application roster is reconstructed so the
/// composition sees the same all-car solver/control order an uninterrupted split has, then the
/// clone manager is rebuilt over its member list with its saved identity, registered in the
/// live clone set, source order and message-router maps, and activated as a first-class world
/// manager. The saved state owner is never invented: a missing source manager, member car or
/// manager row is refused by name in <see cref="NativeContinuation.ValidateForRestore"/>.</summary>
public sealed class SnapshotNativeClone
{
    public bool Retired {get;set;}
    public int SourceConsistIndex { get; set; }
    public string Name { get; set; } = "";
    public uint ManagerIdentity { get; set; }
    public byte ClassMarker { get; set; }
    public uint Mode { get; set; }
    public uint ControlType { get; set; }
    public uint Word18c { get; set; }
    public byte Flags190A { get; set; }
    public byte Flags190B { get; set; }
    public byte Flags190C { get; set; }
    public uint Word1e8 { get; set; }
    public uint[] Record14 { get; set; } = Array.Empty<uint>();
    public uint Word2c0 { get; set; }
    public byte PostPending { get; set; }
    public int MembershipSerial { get; set; }
    public int WorldListSlot { get; set; }
    public bool Activated { get; set; }
    public int Steps { get; set; }
    public List<string> Members { get; set; } = new();
    /// <summary>The recorded pre-split application order (car id, index) the rejoin restores.</summary>
    public List<SnapshotNativePreSplit> PreSplitOrder { get; set; } = new();
    public SnapshotNativeManager? State { get; set; }
}

public sealed class SnapshotNativePreSplit
{
    public string Car { get; set; } = "";
    public int Index { get; set; }
}

/// <summary>World-level continuation state: frame owners, session clock/RNG, identity and
/// clone serials, publication registry links, permission/DriverView stores and the map-object
/// identity ledger (the scene-load identity table the script-target path resolves).</summary>
public sealed class SnapshotNativeWorld
{
    /// <summary>Original per-manager/local-client driver references. Absent
    /// historical saves retain their previously absent reference context.</summary>
    public NativeDriverOwnership.State? DriverOwnership {get;set;}
    /// <summary>Actual shared TrackGraphLine/contact/permit context. Absent old
    /// saves retain their historical per-handle and log-only contact topology.</summary>
    public NativeTrackGraphContext.State? TrackGraph {get;set;}
    /// <summary>One explicitly initialized original GSContext posted-packet owner.
    /// Absent legacy saves retain their separate historical queue topology.</summary>
    public NativeScriptRouter.State? SourceScriptRouter {get;set;}
    /// <summary>Additive per-vehicle original cab stores; VM CabinData remains
    /// in its ordinary graph checkpoint. GPU/process handles are reacquired.</summary>
    public List<CabControlRuntime.Snapshot>? CabControls {get;set;}
    /// <summary>Pending desktop UI deliveries of original42dcb4 formatting inputs.
    /// This is not an original GSL/posted-message queue.</summary>
    public List<NativeWorldDriverMessages.Event>? DriverMessages {get;set;}
    public NativeDriverMessageHistory.Snapshot? DriverMessageHistory {get;set;}
    public NativeSessionTriggers.Snapshot? TrackTriggers {get;set;}
    public NativeJunctionOccupancy83.Snapshot? JunctionEvents83 {get;set;}
    public uint FrameCount { get; set; }
    public uint FrameStamp { get; set; }
    public double FrameTimeSeconds { get; set; }
    public double SessionSeconds { get; set; }
    public uint RandomState { get; set; }
    /// <summary>Original 250-word shared generator continuation. Absent in old saves,
    /// which retain their former xorshift sequence through RandomState.</summary>
    public NativeOriginalRandom.Snapshot? OriginalRandom { get; set; }
    public uint IdentityCeiling { get; set; }
    public uint CloneIdentityBase { get; set; }
    public int CloneMembershipSerial { get; set; }
    public int RegistrationKind0Cursor { get; set; }
    public int RegistrationKind1Cursor { get; set; }
    public List<int> RegistrationUsedSlots { get; set; } = new();
    public List<NativeQuickDriveWorldLink> QuickDriveWorldLinks {get;set;} = new();
    public uint PermissionActive { get; set; }
    public byte PermissionUnrestricted { get; set; }
    public uint PermissionReferences { get; set; }
    /// <summary>Actual world+bc5. Older saves omit it and retain legacy0.</summary>
    public byte? DriverMode {get;set;}
    /// <summary>Original World+4/+6 coordinate frame. Absent old saves use
    /// the original base-constructor zero, not a car's projected sector.</summary>
    public uint? CoordinateSector {get;set;}
    public bool DriverViewPresent { get; set; }
    public int DriverViewTarget { get; set; }
    public int DriverViewSelection { get; set; }
    public int DriverViewManager { get; set; }
    public uint DriverViewExternalOwner { get; set; }
    public int DeferredOwnerCount { get; set; }
    public List<uint> DeferredOwnerIdentities { get; set; } = new();
    /// <summary>The world+0xcc0 deferred-owner elements with their live car stores. The
    /// element's age is the car's +0xb30 word and its flags are the car's +0x22c word; the
    /// restore writes those same stores and re-inserts the element without re-running the
    /// deferral's endpoint dispatch (the deferral already happened before the save).</summary>
    public List<SnapshotNativeDeferredOwner> DeferredOwners { get; set; } = new();
    /// <summary>World.DeleteVehicle414784/5467f0(car,1,1) source identities.
    /// Distinct from whole-manager Cleanup provenance. Absent in older saves.</summary>
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public List<string>? DeletedVehicles {get;set;}
    /// <summary>The manager-release receivers (native 0x571b08) that produced the deferred
    /// set: which manager was released, its member identities and the Cleanup message it
    /// committed. Restoring this context is what distinguishes "already released" from "still
    /// live"; the restore never re-sends Cleanup and never runs the deferral a second time.</summary>
    public List<SnapshotNativeManagerRelease> ManagerReleases { get; set; } = new();
    /// <summary>Native 0x571b08 receiver invocation count.</summary>
    public int ManagerReleaseCount { get; set; }
    /// <summary>"Train"/"Cleanup" messages the release receivers committed.</summary>
    public int ManagerReleaseCleanupMessages { get; set; }
    /// <summary>Deferral endpoint dispatches (0x5467f0's member endpoint + 0x3a0038 at the
    /// retire threshold). Restored so the lifecycle count continues rather than restarting.</summary>
    public int DeferredDispatchCount { get; set; }
    /// <summary>Retire-threshold dispatches (age above 0x10).</summary>
    public int DeferredRetireDispatches { get; set; }
    /// <summary>The process-global membership serial counter (native 0xf24f18). It is one
    /// global in the original, so a continuation must restore the next value or a later
    /// add/remove would continue a different serial sequence.</summary>
    public int MembershipSerialNext { get; set; }
    /// <summary>The scene-load map-object identity table (ObjectIdentities): authored route
    /// object id -> allocated native identity.</summary>
    public Dictionary<string, uint> ObjectIdentities { get; set; } = new();
}

public sealed class SnapshotNativeDeferredOwner
{
    public string Car { get; set; } = "";
    public uint Identity { get; set; }
    public int Age { get; set; }
    /// <summary>The car's +0x22c object-flags word (bit 0 deferred, bit 30 retired).</summary>
    public uint Flags { get; set; }
}

/// <summary>One manager-release receiver (native 0x571b08) context that produced deferred
/// owners: the released manager, its ordered native members, and the Cleanup send it
/// committed. Producer: TrainSim.ReleaseManager.</summary>
public sealed class SnapshotNativeManagerRelease
{
    public int ConsistIndex { get; set; }
    public uint ManagerIdentity { get; set; }
    public List<string> Members { get; set; } = new();
    public int CleanupMessages { get; set; }
}

public sealed class SnapshotNativeMessage
{
    public uint Source { get; set; }
    public uint Destination { get; set; }
    public string Major { get; set; } = "";
    public string Minor { get; set; } = "";
    public uint RawDelay { get; set; }
    public uint TimeWord { get; set; }
    public byte Flags { get; set; }
}

public sealed class SnapshotNativeMessageQueue
{
    /// <summary>"world", "train:&lt;consistIndex&gt;" or "clone:&lt;managerIdentity&gt;".</summary>
    public string Owner { get; set; } = "";
    public byte Enabled { get; set; }
    public uint ClockWord { get; set; }
    public List<SnapshotNativeMessage> Ready { get; set; } = new();
    public List<SnapshotNativeMessage> Delayed { get; set; } = new();
}

/// <summary>One retained 0x36f4a0 signal schedule. Producer: NativeNormalSession's
/// NativeSignalScheduleOwner (<see cref="NativeTracksideQueryScheduler.State"/>).</summary>
public sealed class SnapshotNativeSignal
{
    public uint Identity { get; set; }
    public string RouteObjectId { get; set; } = "";
    public uint Flags { get; set; }
    public int Pending { get; set; }
    public uint PendingKind { get; set; }
    public float Elapsed { get; set; }
    public uint OwnerState { get; set; }
    public uint OwnerKind { get; set; }
    public uint Cache { get; set; }
    public uint CachedKind { get; set; }
    public int Ticks { get; set; }
}

public sealed class SnapshotNativeContinuation
{
    /// <summary>True in saves whose physical/member views alias native control+c.
    /// Absent old v1 blocks migrate their authoritative physical byte once.</summary>
    public bool UnifiedControlOrientation { get; set; }
    public const int CurrentVersion = 1;
    public int Version { get; set; } = CurrentVersion;
    public string Schema { get; set; } = "trainzlab-native-continuation/1";
    /// <summary>The authored route fingerprint the geometry belongs to (cross-check of the
    /// session identity block).</summary>
    public string RouteSha256 { get; set; } = "";
    /// <summary>The source vehicle sidecar fingerprint the captured spans/seed provenance
    /// came from.</summary>
    public string VehicleInputsSha256 { get; set; } = "";
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public NativeEditedDomainCheckpoint93? EditedDomains93 {get;set;}
    public uint IdentityCeiling { get; set; }
    public int VehicleCount { get; set; }
    public List<SnapshotNativeVehicle> Vehicles { get; set; } = new();
    public List<NativeQuickDrivePlacementOrigin> QuickDriveOrigins { get; set; } = new();
    public List<SnapshotNativeTrain> Trains { get; set; } = new();
    public List<SnapshotNativeManager> Managers { get; set; } = new();
    public List<SnapshotNativeClone> Clones { get; set; } = new();
    public SnapshotNativeWorld World { get; set; } = new();
    public List<SnapshotNativeMessageQueue> MessageQueues { get; set; } = new();
    public List<SnapshotNativeSignal> Signals { get; set; } = new();
    /// <summary>Current native point bytes; null only in pre-field native/v1 saves.</summary>
    public SnapshotNativeJunctionState? Junctions { get; set; }
    /// <summary>Additive current physical peers and per-pair decouple arming.
    /// Null only in older native/v1 saves, which reconstruct roster adjacency.</summary>
    public SnapshotNativePhysicalContacts? PhysicalContacts { get; set; }
    /// <summary>Owner-name lines for the producers this block could NOT persist. Each line is a
    /// named unsupported branch, emitted into the save so an operator can see the contract the
    /// file used; the restore path refuses only the branches whose absence would change the
    /// result (active split clones, populated deferred-owner sets, referenced targets without a
    /// durable identity).</summary>
    public List<string> NamedUnsupported { get; set; } = new();
}

/// <summary>Enumerated native-continuation state inventory with its producer classification.
/// Every entry is either a persisted row above with the real owner that produces it, or a named
/// unsupported branch that this save deliberately does not fabricate. The receipt emits this
/// list verbatim; the save's NamedUnsupported carries the unsupported half.</summary>
public static class NativeContinuationInventory
{
    public sealed record Item(string Area, string Item_, string Producer, bool Persisted);

    public static readonly IReadOnlyList<Item> Items = new Item[]
    {
        new("route", "current authored junction branch bytes (additive point-state/v1)",
            "NativeNormalSession.Junctions.CaptureState", true),
        new("geometry", "current authored coordinate (handle/distance/facing)",
            "NativeSourceVehicleGeometry.Vehicle.Coordinate", true),
        new("geometry", "five point-cache coordinates (front/rear/centre/bogie0/bogie1)",
            "NativeVehiclePointCache.CaptureCoordinates", true),
        new("geometry", "five sampled sector points + raw projected flag byte",
            "NativeVehiclePointCache.CapturePoints", true),
        new("geometry", "valid/stale cache masks and generation flags (0x8f4 word)",
            "NativeMotionGeometryState.RefreshFlags", true),
        new("geometry", "placement-invalid byte", "NativeMotionGeometryState.PlacementInvalid", true),
        new("geometry", "total/since-refresh requested distance", "NativeMotionGeometryState", true),
        new("geometry", "cached curve degrees (0x542ee8 policy)", "NativeSourceVehicleGeometry.CachedCurveDegrees", true),
        new("geometry", "traversal-completed state", "NativeSourceVehicleGeometry.TraversalCompleted", true),
        new("geometry", "body centre/orientation/grade + height/pitch/roll/lateral/span byte",
            "NativeVehicleBodyPose.Sample / Vehicle setters", true),
        new("geometry", "captured asset spans (couplers/bogies)", "NativeProductionVehicleInputs.Spans", true),
        new("solver", "current and previous momentum", "NativeMotionVehicle.MomentumKgMps / NativeDccMomentum", true),
        new("solver", "prediction/correction/remainder metres", "NativeMotionVehicle (+0x5d0/+0x5d4/+0x5d8)", true),
        new("solver", "front/rear endpoint accumulators and readbacks", "NativeMotionVehicle (+0x28 commit)", true),
        new("solver", "retained front/rear gap metres", "NativeMotionVehicle.Front/RearGapMeters", true),
        new("solver", "front/rear connected bytes", "NativeMotionVehicle.Front/RearConnected", true),
        new("solver", "motion-blocker word (+0xb30)", "NativeMotionVehicle.MotionBlockerWord", true),
        new("solver", "force/control/air/effort stores", "GameplayNativeForce.Snapshot (existing VehicleDynamics row)", true),
        new("membership", "manager identity + ordered member ids", "NativeManagerMembershipBinding.Owners", true),
        new("membership", "membership serial + declared member count + train length",
            "NativeManagerState.MembershipSerial/DeclaredMemberCount/TrainLength", true),
        new("membership", "per-member connected mode / manager link / specification frame",
            "NativeMemberNativeState", true),
        new("membership", "physical control orientation byte", "NativePhysicalMembership.ControlOrientation", true),
        new("membership", "split-clone fields, members and recorded pre-split order",
            "NativeManagerClone / CreateManagerClone / _cloneSourceOrder", true),
        new("manager", "all recovered manager scalar stores (+0xa4..+0x2cc)",
            "NativeManagerState", true),
        new("manager", "threshold admission values", "NativeManagerThresholds.Values", true),
        new("manager", "speed-notification hysteresis flags", "NativeManagerSpeedNotifications.Flags", true),
        new("manager", "target record pose/minimum speed/minimum distance",
            "NativeManagerState.TargetPose/TargetMinimumSpeed/TargetMinimumDistance", true),
        new("world", "native frame count + host frame stamp + frame time",
            "NativeFrameCount / NativeFrameStampCounter / NativeFrameTime", true),
        new("world", "session clock and shared original RNG table/index (legacy word retained for older saves)",
            "NativeNormalSession SessionClock/NativeSessionRandom/NativeOriginalRandom", true),
        new("world", "identity pool ceiling + clone identity/serial counters", "NativeObjectIdentityAllocator / TrainSim clone counters", true),
        new("world", "WorldList registration entries and slot cursors", "NativeWorldRegistrationList", true),
        new("world", "world permission and DriverView view stores", "NativeWorldPermission / NativeWorldDriverView", true),
        new("world", "map-object identity ledger (route object id -> identity)", "NativeTrackObjectIdentities", true),
        new("world", "queued posted-message ready/delayed timing (world + per manager + per clone)",
            "NativePostedMessages", true),
        new("world", "retained signal-schedule scheduler state", "NativeSignalScheduleOwner.State", true),
        new("world", "object/contact registry intrusive links", "NativeSourceRegistryFactory (derived: rebuilt from restored authored coordinates)", true),
        new("world", "WorldList clone registrations", "NativeWorldRegistrationList.Entries", true),
        new("world", "deferred-owner set membership (world+0xcc0)", "NativeDeferredOwnerQueue.Records", true),
        new("world", "deferred-owner identities/ages/flags (car +0xb30 / +0x22c)",
            "NativeDeferredOwnerRecord.Age/Flags", true),
        new("world", "manager-release receiver context (which manager, members, Cleanup send)",
            "TrainSim.ReleaseManager / _managerReleaseEvents", true),
        new("clone", "active split-clone manager restore (identity, state, members, registration, activation)",
            "NativeProductionSplitManagers.RestoreSplitManager / CreateCloneManagerRecord", true),
        new("clone", "pre-split application roster reconstruction (world order + live Train containers)",
            "NativeSplitRestorePlan / NormalSessionCandidateService", true),
        new("world", "process-global membership serial counter (native 0xf24f18)",
            "NativeMembershipSerial.Peek", true),
        new("unsupported", "WorldList owner-registration set (NativeWorldRegistrationList.ownerSlots)",
            "named: only split-clone manager registrations populate it, the capture has no accessor, " +
            "and the set is empty in ordinary play", false),
        new("unsupported", "manager target strong reference (+0x220) and area pointer (+0x224)",
            "named: reference target has no durable identity producer; the target object identity is persisted instead", false),
        new("unsupported", "manager threshold entry references/parameters", "named: reference targets have no durable identity producer", false),
        new("unsupported", "scene publisher / named-event publisher / session actor registries",
            "named: no producer (see NativeNormalSession.NamedUnsupportedProducers 0x131980/0x36193c/0x15610c)", false),
        new("unsupported", "message-router enable producer", "named: no decoded enable producer; queues persist but delivery stays gated", false),
        new("unsupported", "original RNG startup context, whole-game consumer order and native save policy",
            "named: original algorithm/range/seed helper are recovered; the desktop startup seed and durable table are explicit port policies", false),
        new("unsupported", "native audio voice state", "named: audio seam state is not durable; the seam rebinds from its content contract", false),
        new("unsupported", "GPU/process resources", "named: reacquired through their actual owners at scene load", false),
    };
}

/// <summary>Capture/apply of the native continuation block.
///
/// The apply order is fixed and validated before any store:
///  1. <see cref="ApplyGeometry"/> builds the authored geometry owner from the save's CURRENT
///     coordinates (not the seed) and validates every row against the freshly loaded source
///     spans/route first.
///  2. <see cref="ApplyMembership"/> writes the member stores and the physical orientation.
///  3. <see cref="ApplyManagers"/> writes the manager scalar stores.
///  4. the ordinary composition runs (it creates the solver/manager/main/post owners).
///  5. <see cref="ApplyWorld"/> writes the post-composition owners (queues, registry, ledger
///     pre-bind is done by the session before the object-services assembly, see the session).
/// </summary>
public static partial class NativeContinuation
{
    /// <summary>Validate the block before any owner is changed. Throws the normal-path
    /// InvalidDataException/NotSupportedException with a named reason; it never mutates.</summary>
    public static void ValidateForRestore(SnapshotNativeContinuation snapshot, TrainSim world,
        SceneAssets assets, bool allowActiveClones = false) =>
        ValidateForRestoreWithSceneryProof98(snapshot,world,assets,allowActiveClones,null);

    internal static void ValidateForRestoreWithSceneryProof98(SnapshotNativeContinuation snapshot,TrainSim world,
        SceneAssets assets,bool allowActiveClones,ClassicStaticScenerySaveCompatibility98.Proof? sceneryAppend)
    {
        ArgumentNullException.ThrowIfNull(snapshot);
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(assets);
        if (snapshot.Version != SnapshotNativeContinuation.CurrentVersion)
            throw new InvalidDataException(
                $"saved native continuation version {snapshot.Version} is newer than supported " +
                $"{SnapshotNativeContinuation.CurrentVersion} (fail closed)");
        if (snapshot.Schema != "trainzlab-native-continuation/1")
            throw new InvalidDataException("Unsupported saved native continuation schema");
        if(snapshot.World.OriginalRandom is { } originalRandom)
            _=NativeOriginalRandom.FromSnapshot(originalRandom);
        if(snapshot.World.DriverOwnership is {} driverOwnership)
        {
            NativeDriverOwnership.Validate(driverOwnership);
            var driverManagers=snapshot.Managers.Select(m=>m.ManagerId)
                .Concat(snapshot.Clones.Select(c=>c.ManagerIdentity)).ToHashSet();
            if(driverOwnership.Managers.Any(m=>!driverManagers.Contains(m.Identity)))
                throw new InvalidDataException("Native driver reference names an unknown manager identity.");
            NativeDriverOwnershipValidation.ValidateLocations(driverOwnership,world,snapshot);
        }
        if(snapshot.World.TrackGraph is {} trackGraph)
            NativeTrackGraphValidation.ValidateWithSceneryProof98(trackGraph,assets,snapshot,sceneryAppend);
        if(snapshot.World.DriverMessages is {} driverMessages)
            foreach(var entry in driverMessages)NativeWorldDriverMessages.Validate(entry);
        if(snapshot.World.DriverMessageHistory is {} messageHistory)
            NativeDriverMessageHistory.Validate(messageHistory);
        TrainSim.ValidateNativeCabControls(snapshot.World.CabControls,world,assets);
        ValidateVehicleAnimations(snapshot,world,assets);
        if(snapshot.World.TrackTriggers is {} trackTriggers)
            NativeSessionTriggers.Validate(trackTriggers);
        if(snapshot.World.JunctionEvents83 is {} junctionEvents)
        {
            NativeJunctionOccupancy83.Validate(junctionEvents);
            var junctions=snapshot.World.TrackGraph?.Junctions??throw new InvalidDataException("Saved Junction occupancy has no original source graph.");
            if(snapshot.PhysicalContacts?.Registry?.Version is not(3 or 4 or 5)||junctionEvents.Windows.Length!=junctions.Count(j=>!j.Source.TopologyOnly922))
                throw new InvalidDataException("Saved Junction occupancy differs from its native registry population.");
            var seenPermits=new HashSet<uint>();
            foreach(var row in junctionEvents.Windows)
            {
                var source=junctions.SingleOrDefault(j=>!j.Source.TopologyOnly922&&j.Identity==row.Junction&&j.Source.CanonicalKey=="route:"+row.Key)
                    ??throw new InvalidDataException("Saved Junction occupancy actor differs from its source graph.");
                foreach(var held in row.References)
                    if(held.Permit is uint id&&(!seenPermits.Add(id)||!source.Permits.Any(p=>p.Identity==id&&p.Owner==held.Manager&&p.State!=2)))
                        throw new InvalidDataException("Saved Junction reference does not join its actual native permit.");
            }
        }
        else if(snapshot.PhysicalContacts?.Registry?.Version is 3 or 4 or 5)
            throw new InvalidDataException("Source registry3 omitted its original Junction window continuation.");
        if(snapshot.World.SourceScriptRouter is {} scriptRouter)
        {
            if(snapshot.MessageQueues.Count!=0)
                throw new InvalidDataException("Saved source-global router also contains legacy private queues.");
            using var validated=NativeScriptRouter.Restore(scriptRouter);
        }
        world.ValidateQuickDriveWorldLinks(snapshot.World.QuickDriveWorldLinks,snapshot);
        NativeJunctionController.ValidateSavedState(snapshot.Junctions, assets);
        if (assets.AuthoredRoute is { } route && snapshot.RouteSha256.Length > 0 &&
            !string.Equals(snapshot.RouteSha256, route.Sha256, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Saved native continuation belongs to another authored route");
        if (snapshot.IdentityCeiling == 0)
            throw new InvalidDataException("Saved native continuation has no identity ceiling");
        if (world.IdentityPool is { } pool && snapshot.IdentityCeiling > pool.Ceiling)
            throw new InvalidDataException(
                $"Saved native continuation ceiling {snapshot.IdentityCeiling} is above the " +
                $"bound identity pool {pool.Ceiling}; the save belongs to a later session");
        var cars = world.Trains.SelectMany(t => t.Vehicles).ToArray();
        if (cars.Length != snapshot.Vehicles.Count || snapshot.VehicleCount != cars.Length)
            throw new InvalidDataException(
                "Saved native continuation vehicle count differs from the restored candidate " +
                $"({snapshot.Vehicles.Count}/{snapshot.VehicleCount} saved, {cars.Length} live)");
        var ids = new HashSet<string>(StringComparer.Ordinal);
        NativeLiveVehicleContacts.Validate(snapshot.PhysicalContacts,snapshot.Vehicles.Select(v=>v.Id));
        NativeLiveVehicleContacts.ValidateRegistry(snapshot.PhysicalContacts?.Registry,snapshot.Vehicles,assets,
            LegacyAuthoredProfilePolicy.UseAuthoredProfileObjects(assets,snapshot));
        foreach (SnapshotNativeVehicle row in snapshot.Vehicles)
        {
            _ = row.OffTrack?.Restore();
            _ = row.RigidHistory?.Restore();
            if(row.RunningNumber is{} runningNumber&&!runningNumber.Valid())
                throw new InvalidDataException("Invalid saved original RunningNumber for '"+row.Id+"'.");
            if(row.Derailed>1 || row.HornSounding is >1 ||
                (row.HornDemand is float horn&&!float.IsFinite(horn)) ||
                (row.OffTrack is not null && row.Derailed==0))
                throw new InvalidDataException("Invalid saved derail/horn ownership for '"+row.Id+"'.");
            if (string.IsNullOrEmpty(row.Id) || !ids.Add(row.Id))
                throw new InvalidDataException("Saved native continuation repeats or omits a car identity");
            if (row.NativeIdentity == uint.MaxValue)
                throw new InvalidDataException("Invalid saved native vehicle identity");
            if (row.PointCoordinates.Count != 5 || row.Points.Count != 5 ||
                row.Offsets.Length != 4)
                throw new InvalidDataException("Invalid saved native vehicle field layout");
            if (row.Body is { } layoutBody && layoutBody.Centre is null)
                throw new InvalidDataException("Invalid saved native body layout");
            if (!float.IsFinite(row.Coordinate.Distance) || row.Coordinate.Distance < 0 ||
                row.PointCoordinates.Any(c => !float.IsFinite(c.Distance)) ||
                row.Points.Any(p => !float.IsFinite(p.X) || !float.IsFinite(p.Y) ||
                    !float.IsFinite(p.Z)) ||
                row.Offsets.Any(o => !float.IsFinite(o)) ||
                !double.IsFinite(row.TotalRequestedDistance) ||
                !double.IsFinite(row.DistanceSinceRefresh) ||
                !double.IsFinite(row.CachedCurveDegrees) ||
                (row.DerailAngleRadians is float derailAngle&&!float.IsFinite(derailAngle)) ||
                !float.IsFinite(row.Height) || !float.IsFinite(row.PitchRate) ||
                !float.IsFinite(row.Speed) || !float.IsFinite(row.RollRate) ||
                row.SourceVelocityDisplacement is float velocityDisplacement&&!float.IsFinite(velocityDisplacement)||
                !float.IsFinite(row.Lateral) ||
                !double.IsFinite(row.MomentumKgMps) || !double.IsFinite(row.MassKg) ||
                !double.IsFinite(row.FrontGapMeters) || !double.IsFinite(row.RearGapMeters) ||
                !double.IsFinite(row.PredictionMeters) || !double.IsFinite(row.CorrectionMeters) ||
                !double.IsFinite(row.RemainderMeters) ||
                !double.IsFinite(row.FrontAccumulator) || !double.IsFinite(row.RearAccumulator) ||
                !double.IsFinite(row.FrontReadback) || !double.IsFinite(row.RearReadback) ||
                !float.IsFinite(row.SpecificationValue2d0))
                throw new InvalidDataException(
                    $"Invalid saved native vehicle state for '{row.Id}'");
            if (row.PhysicalOrientation > 1)
                throw new InvalidDataException("Invalid saved physical orientation");
            if(snapshot.UnifiedControlOrientation&&row.ManagerLinkByte!=row.PhysicalOrientation)
                throw new InvalidDataException("Saved manager and physical orientation views disagree for "+row.Id);
            if (row.Body is { } body &&
                (!double.IsFinite(body.QX) || !double.IsFinite(body.QY) ||
                 !double.IsFinite(body.QZ) || !double.IsFinite(body.QW) ||
                 !float.IsFinite(body.Grade)))
                throw new InvalidDataException("Invalid saved native body pose");
        }
        if (snapshot.Trains.Count != world.Trains.Count)
            throw new InvalidDataException(
                "Saved native continuation train count differs from the restored candidate");
        // A saved manager row is the manager's CURRENT native membership. A train that owns an
        // active split clone has had the clone's members moved out of this collection (the
        // restore reconstructs them into the application roster for the world solver, then the
        // clone restore moves them back to the clone after composition). So the row may be a
        // subset of the candidate roster exactly when the missing members are the members of a
        // saved clone whose source consist is this train.
        var cloneMembersByConsist = new Dictionary<int, HashSet<string>>();
        foreach (SnapshotNativeClone clone in snapshot.Clones)
        {
            if (!cloneMembersByConsist.TryGetValue(clone.SourceConsistIndex, out var set))
                cloneMembersByConsist[clone.SourceConsistIndex] = set = new(StringComparer.Ordinal);
            foreach (string member in clone.Members) set.Add(member);
        }
        foreach (SnapshotNativeTrain row in snapshot.Trains)
        {
            Train? train = world.Trains.FirstOrDefault(t => t.ConsistIndex == row.ConsistIndex);
            if (train is null || train.Name != row.Name)
                throw new InvalidDataException(
                    "Saved native continuation train row does not match the restored candidate");
            var members = train.Vehicles.Select(v => v.SourceKey).ToArray();
            // The native member collection is ordered by coupling adjacency (0x56f668 /
            // 0x51d8c0), not by the application roster order: the two are the same set and
            // the same physical consist, but the saved native order may be the reverse (or
            // another adjacency-equivalent order) of the restored application list. The
            // restore rebuilds the collection from the same physical peers; this validates
            // the saved order is that same member set with no loss or duplication.
            var savedMembers = row.Members.ToHashSet(StringComparer.Ordinal);
            var expectedMembers = members.ToHashSet(StringComparer.Ordinal);
            if (cloneMembersByConsist.TryGetValue(row.ConsistIndex, out var splitMembers))
            {
                // The split manager's row excludes its clone's members; the union must be the
                // complete pre-split roster. Every clone member must also be a saved car.
                foreach (string member in splitMembers)
                {
                    if (!expectedMembers.Contains(member))
                        throw new InvalidDataException(
                            "Saved split-clone member '" + member + "' is not a car of the " +
                            "restored manager '" + train.Name + "'");
                    expectedMembers.Remove(member);
                }
            }
            if (row.Members.Count != row.Members.Distinct(StringComparer.Ordinal).Count() ||
                !savedMembers.SetEquals(expectedMembers))
                throw new InvalidDataException(
                    $"Saved native manager membership differs for '{train.Name}'");
            if ((row.NativeIdentity == 0) != (train.NativeIdentity == 0) ||
                row.NativeIdentity != 0 && row.NativeIdentity != train.NativeIdentity)
                throw new InvalidDataException(
                    $"Saved native manager identity differs for '{train.Name}'");
        }
        foreach (SnapshotNativeManager row in snapshot.Managers)
        {
            Train? train = world.Trains.FirstOrDefault(t => t.ConsistIndex == row.ConsistIndex);
            if (train is null)
                throw new InvalidDataException("Saved native manager row has no restored manager");
            if (row.ManagerId != 0 && row.ManagerId != train.NativeIdentity)
                throw new InvalidDataException("Saved native manager identity does not match its train");
            if (row.DeclaredMemberCount < 0 || row.DeclaredMemberCount > row.MembershipSerial + 1 ||
                row.DeclaredMemberCount > train.Vehicles.Count ||
                row.MembershipSerial < 0 ||
                !float.IsFinite(row.TrainLength) || row.TrainLength < 0 ||
                row.ThresholdValues.Length != 4 ||
                row.ThresholdValues.Any(v => !float.IsFinite(v)) ||
                row.FrontBlockSeen > 1 || row.RearBlockSeen > 1 ||
                !double.IsFinite(row.FrontBlockDistance) || !double.IsFinite(row.RearBlockDistance) ||
                row.FrontBlockDistance < 0 || row.RearBlockDistance < 0 ||
                row.FrontBlockObject == uint.MaxValue || row.RearBlockObject == uint.MaxValue)
                throw new InvalidDataException(
                    "Invalid saved native manager row for consist " + row.ConsistIndex);
            ValidateManager(row, "consist " + row.ConsistIndex);
            ValidateFollowupReferences(row,snapshot.Vehicles);
            if (row.TargetReferenceIdentity != 0)
                throw new NotSupportedException(
                    "Saved native manager 'consist " + row.ConsistIndex + "' carries a retained " +
                    "target reference (manager+0x220) whose durable identity is not persisted; " +
                    "restoring it would invent ownership.");
        }
        if (snapshot.Managers.Select(m => m.ConsistIndex).Distinct().Count() != snapshot.Managers.Count)
            throw new InvalidDataException("Saved native continuation repeats a manager row");
        if (snapshot.Clones.Count > 0 && !allowActiveClones)
            throw new NotSupportedException(
                "Saved native continuation contains " + snapshot.Clones.Count + " active split " +
                "clone manager(s), but this validation caller did not authorize the active-split " +
                "restore lifecycle (allowActiveClones=false). The session and the shared normal " +
                "candidate pass true; a caller that cannot rebuild the clone graph must not load " +
                "the save while silently dropping the split managers.");
        var cloneIdentities = new HashSet<uint>();
        var savedCars = snapshot.Vehicles.ToDictionary(v => v.Id, StringComparer.Ordinal);
        foreach (SnapshotNativeClone clone in snapshot.Clones)
        {
            if (clone.ManagerIdentity == 0 ||
                clone.State is null || clone.SourceConsistIndex < 0 ||
                clone.Members.Distinct(StringComparer.Ordinal).Count() != clone.Members.Count ||
                clone.WorldListSlot < 0 || clone.Steps < 0 || clone.Steps > 1_000_000 ||
                !cloneIdentities.Add(clone.ManagerIdentity))
                throw new InvalidDataException("Invalid saved split-clone row");
            // Empty clones still have a real WorldList/cleanup lifetime for up
            // to the decoded retire age. A save immediately after rejoin must
            // resume that lifecycle without inventing or duplicating members.
            if(clone.Members.Count==0&&(clone.PreSplitOrder.Count!=0||clone.State.DeclaredMemberCount!=0))
                throw new InvalidDataException("Empty saved clone retains a stale reconstruction roster or member count.");
            Train? source = world.Trains.FirstOrDefault(t => t.ConsistIndex == clone.SourceConsistIndex);
            // A clone can itself be split. The existing producer appends the
            // same display suffix to its parent clone, retaining the root
            // source Train and all canonical car/manager identities. Validate
            // that complete producer language, not only its first generation.
            if (source is null || !NativeManagerCloneNames.IsDerivedFrom(source.Name,clone.Name))
                throw new InvalidDataException(
                    "Saved split clone '" + clone.Name + "' has no matching source manager.");
            // An active empty clone keeps its own pending Cleanup/Deleted lifetime.
            // Its consumed source is historical metadata; no source cars are
            // reconstructed. Populated or stale-roster rows still refuse.
            if(source.Consumed&&!clone.Retired&&(clone.Members.Count!=0||
                clone.PreSplitOrder.Count!=0||clone.State is null||clone.State.DeclaredMemberCount!=0))
                throw new NotSupportedException(
                    "Saved split clone '" + clone.Name + "' names a released manager; a clone of a " +
                    "consumed manager has no live manager owner to resume.");
            foreach (string member in clone.Members)
                if (!savedCars.TryGetValue(member, out SnapshotNativeVehicle? car) ||
                    car.NativeIdentity == 0)
                    throw new InvalidDataException("Saved split-clone members are not saved cars");
            if(clone.Retired && clone.Members.Any(member=>savedCars[member].MotionBlockerWord<1))
                throw new InvalidDataException("Retired clone member has no retained deferred owner.");
            // Every clone identity is a manager identity and must not collide with a car or a
            // Train manager identity (the native allocator hands clone identities from its own
            // 0x4000 base, which is above the captured object ceiling).
            if (snapshot.Vehicles.Any(v => v.NativeIdentity == clone.ManagerIdentity) ||
                world.Trains.Any(t => t.NativeIdentity == clone.ManagerIdentity))
                throw new InvalidDataException(
                    "Saved split-clone identity " + clone.ManagerIdentity + " collides with an existing owner");
            if (snapshot.Trains.Any(t => t.ConsistIndex == clone.SourceConsistIndex &&
                t.NativeIdentity != 0 && t.NativeIdentity == clone.ManagerIdentity))
                throw new InvalidDataException("Saved split-clone identity collides with its source manager");
            if (clone.PreSplitOrder.Count > 0)
            {
                var indexes = new HashSet<int>();
                foreach (SnapshotNativePreSplit entry in clone.PreSplitOrder)
                    if (string.IsNullOrEmpty(entry.Car) || entry.Index < 0 ||
                        entry.Index >= clone.PreSplitOrder.Count || !indexes.Add(entry.Index) ||
                        !savedCars.ContainsKey(entry.Car))
                        throw new InvalidDataException("Invalid saved pre-split order");
            }
            ValidateManager(clone.State, "clone " + clone.ManagerIdentity);
            ValidateFollowupReferences(clone.State,snapshot.Vehicles);
            if (clone.State.TargetReferenceIdentity != 0)
                throw new NotSupportedException(
                    "Saved native split clone '" + clone.Name + "' carries a retained target " +
                    "reference (manager+0x220) whose durable identity is not persisted.");
        }
        // Deferred owners (world+0xcc0): each element names a saved car and its live age/flags.
        if (snapshot.World.DeferredOwnerCount != snapshot.World.DeferredOwners.Count ||
            snapshot.World.DeferredOwnerCount != snapshot.World.DeferredOwnerIdentities.Count)
            throw new InvalidDataException("Saved deferred-owner set count disagrees with its rows");
        var deferredIdentities = new HashSet<uint>();
        foreach (SnapshotNativeDeferredOwner owner in snapshot.World.DeferredOwners)
        {
            if (!savedCars.TryGetValue(owner.Car, out SnapshotNativeVehicle? car) ||
                owner.Identity == 0 || car.NativeIdentity != owner.Identity ||
                !deferredIdentities.Add(owner.Identity) ||
                owner.Age < 1 || owner.Age > 0x7fffffff)
                throw new InvalidDataException(
                    "Invalid saved deferred-owner row for car '" + owner.Car + "'");
        }
        if (!deferredIdentities.SetEquals(snapshot.World.DeferredOwnerIdentities))
            throw new InvalidDataException("Saved deferred-owner identity list disagrees with its rows");
        if (snapshot.World.ManagerReleaseCount != snapshot.World.ManagerReleases.Count ||
            snapshot.World.ManagerReleaseCount < 0 ||
            snapshot.World.ManagerReleaseCleanupMessages < 0)
            throw new InvalidDataException("Invalid saved manager-release context count");
        var releasedIdentities = new HashSet<uint>();
        foreach (SnapshotNativeManagerRelease release in snapshot.World.ManagerReleases)
        {
            Train? released = world.Trains.FirstOrDefault(t => t.ConsistIndex == release.ConsistIndex);
            if (released is null || release.CleanupMessages < 0 ||
                release.Members.Count != release.Members.Distinct(StringComparer.Ordinal).Count() ||
                release.ManagerIdentity != 0 && release.ManagerIdentity != released.NativeIdentity &&
                !snapshot.Clones.Any(clone=>clone.Retired&&clone.SourceConsistIndex==release.ConsistIndex&&clone.ManagerIdentity==release.ManagerIdentity))
                throw new InvalidDataException("Invalid saved manager-release context row");
            foreach (string member in release.Members)
            {
                if (!savedCars.ContainsKey(member))
                    throw new InvalidDataException(
                        "Saved manager-release member '" + member + "' is not a saved car");
                releasedIdentities.Add(savedCars[member].NativeIdentity);
            }
        }
        if(snapshot.World.DeletedVehicles is{}deleted)
        {
            if(deleted.Count!=deleted.Distinct(StringComparer.Ordinal).Count())
                throw new InvalidDataException("Repeated World.DeleteVehicle source identity.");
            foreach(string key in deleted)
            {
                if(!savedCars.TryGetValue(key,out var car)||!deferredIdentities.Contains(car.NativeIdentity)||
                    car.MotionBlockerWord<1||
                    !snapshot.Trains.Any(t=>t.Members.Count==1&&t.Members[0]==key)&&
                    !snapshot.Clones.Any(t=>t.Members.Count==1&&t.Members[0]==key))
                    throw new InvalidDataException("World.DeleteVehicle has no matching cleared, deferred native car.");
                releasedIdentities.Add(car.NativeIdentity);
            }
        }
        // Both original callers need real provenance; no unexplained deferred element.
        if (snapshot.World.DeferredOwners.Count > 0 &&
            !deferredIdentities.IsSubsetOf(releasedIdentities))
            throw new InvalidDataException(
                "Saved deferred-owner set names elements no manager-release context produced");
        if (snapshot.World.MembershipSerialNext < 0 ||
            snapshot.World.DeferredDispatchCount < 0 ||
            snapshot.World.DeferredRetireDispatches < 0 ||
            snapshot.World.DeferredRetireDispatches > snapshot.World.DeferredDispatchCount)
            throw new InvalidDataException("Invalid saved membership/deferred counters");
        if (snapshot.World.ObjectIdentities.Count > 0)
        {
            var values = new HashSet<uint>();
            foreach (var pair in snapshot.World.ObjectIdentities)
                if (string.IsNullOrEmpty(pair.Key) || pair.Value == 0 || !values.Add(pair.Value))
                    throw new InvalidDataException("Invalid saved scene-load object identity table");
        }
    }

    private static void ValidateManager(SnapshotNativeManager row, string what)
    {
        if(row.TrainPriorityNumber is {} priority&&(priority<1||priority>3))
            throw new InvalidDataException("Invalid saved train priority for "+what);
        if(row.ShowInConsistMenu is >1)throw new InvalidDataException("Invalid saved consist-menu visibility byte for "+what);
        if(row.DitchFlag is >1||row.Highbeam is >1||row.Sanding is >1)
            throw new InvalidDataException("Invalid saved manager lighting/sanding bytes for "+what);
        if(row.DesktopInputs is {} inputs&&!inputs.Valid())
            throw new InvalidDataException("Invalid saved desktop control adapter for "+what);
        static bool Finite(double value) => double.IsFinite(value);
        if (row.ThresholdValues.Length != 4 || row.ThresholdValues.Any(v => !float.IsFinite(v)))
            throw new InvalidDataException("Invalid saved manager threshold values for " + what);
        foreach (float value in new[]
        {
            row.TrainHandle, row.AuxiliaryInput, row.Demand, row.Damping, row.Thrashing,
            row.AuxiliaryTimestamp, row.Scale, row.AverageMemberValue, row.Limit,
            row.FloatingOffset, row.Timer, row.PulseRemaining, row.Advisory,
            row.GraceTimer, row.TurnaroundDeadline, row.TrainLength, row.LastDemand, row.DemandDeadline,
            row.BrakeDeadline, row.TargetMinimumSpeed, row.TargetMinimumDistance,
            row.UnforcedWord1d8, row.UnforcedSpeed1dc, row.SignedSpeed, row.Clearance,
            row.BrakingSpan, row.SpeedFactor,
        })
            if (!float.IsFinite(value))
                throw new InvalidDataException("Invalid saved manager scalar for " + what);
        if (!Finite(row.TrackAudioAccumulator) || !Finite(row.WeightedMass) ||
            !Finite(row.ExternalRate) || !Finite(row.ExternalRemaining) ||
            !Finite(row.FrontBlockDistance) || !Finite(row.RearBlockDistance))
            throw new InvalidDataException("Invalid saved manager scalar for " + what);
        if(row.TrackAudioBucket is <0 or >3 || row.TrackAudioRotation is <0 or >3)
            throw new InvalidDataException("Invalid saved track playback state for "+what);
        bool hasFollowup=row.FollowupCurrent is not null||row.FollowupTarget is not null||row.FollowupRate is not null;
        if(hasFollowup)
        {
            if(row.FollowupCurrent is not {Length:13}||row.FollowupTarget is not {Length:13}||
                row.FollowupRate is not float rate||!float.IsFinite(rate))
                throw new InvalidDataException("Incomplete saved native followup owner for "+what);
            foreach(var record in new[]{row.FollowupCurrent,row.FollowupTarget})
                if((record[3]&255)>1||new[]{1,2,9,10,11,12}.Any(i=>!float.IsFinite(BitConverter.UInt32BitsToSingle(record[i]))))
                    throw new InvalidDataException("Invalid saved native followup position for "+what);
        }
        if (row.TargetPose is { } pose &&
            (!float.IsFinite(pose.X) || !float.IsFinite(pose.Y) || !float.IsFinite(pose.Z)))
            throw new InvalidDataException("Invalid saved manager target pose for " + what);
    }

    private static void ValidateFollowupReferences(SnapshotNativeManager row,
        IReadOnlyList<SnapshotNativeVehicle> vehicles)
    {
        if(row.FollowupCurrent is null)return;
        foreach(var record in new[]{row.FollowupCurrent,row.FollowupTarget!})
            if(record[0]!=0&&!vehicles.Any(v=>v.NativeIdentity==record[0]))
                throw new InvalidDataException("Saved native followup references a foreign vehicle identity.");
    }

    /// <summary>Apply the saved geometry/solver/member state onto the authored geometry inputs
    /// BEFORE the binding publishes them. The authored seeds are not reapplied: every value
    /// comes from the save. Ids and immutable asset spans are validated first; nothing is
    /// written until every row has passed.</summary>
    public static void ApplyGeometry(IReadOnlyList<NativeAuthoredVehicleBinding> bindings,
        SnapshotNativeContinuation snapshot)
    {
        ArgumentNullException.ThrowIfNull(bindings);
        ArgumentNullException.ThrowIfNull(snapshot);
        if (bindings.Count != snapshot.Vehicles.Count)
            throw new InvalidDataException(
                "Saved native continuation geometry count differs from the authored inputs");
        var rows = snapshot.Vehicles.ToDictionary(v => v.Id, StringComparer.Ordinal);
        var ordered = new SnapshotNativeVehicle[bindings.Count];
        for (int i = 0; i < bindings.Count; i++)
        {
            NativeAuthoredVehicleBinding binding = bindings[i];
            if (!rows.TryGetValue(binding.Vehicle.SourceKey, out SnapshotNativeVehicle? row) ||
                binding.Geometry.Motion.Id != row.Id)
                throw new InvalidDataException(
                    "Saved native continuation has no geometry row for car '" +
                    binding.Vehicle.SourceKey + "'");
            NativeVehicleTrackOffsets spans = binding.Geometry.Offsets;
            float[] live = { spans.FrontCoupler, spans.RearCoupler, spans.Bogie0, spans.Bogie1 };
            if (!live.Select(BitConverter.SingleToUInt32Bits)
                    .SequenceEqual(row.Offsets.Select(BitConverter.SingleToUInt32Bits)))
                throw new InvalidDataException(
                    "Saved native continuation spans differ from the created source asset spans");
            ordered[i] = row;
        }
        // Every row validated; now store.
        for (int i = 0; i < bindings.Count; i++)
        {
            NativeSourceVehicleGeometry.Vehicle geometry = bindings[i].Geometry;
            SnapshotNativeVehicle row = ordered[i];
            geometry.Coordinate = new NativeTrackCoordinate(row.Coordinate.Edge,
                row.Coordinate.Distance, row.Coordinate.Flipped);
            geometry.Points.Restore(
                row.PointCoordinates.Select(c =>
                    new NativeTrackCoordinate(c.Edge, c.Distance, c.Flipped)).ToArray(),
                row.Points.Select(p => new NativeVehicleTrackPoint(
                    new NativeSectorPoint(p.Sector, new Vector3(p.X, p.Y, p.Z)),
                    p.RawFlag)).ToArray());
            geometry.State.RefreshFlags = row.RefreshFlags;
            geometry.State.PlacementInvalid = row.PlacementInvalid;
            geometry.State.TotalRequestedDistance = row.TotalRequestedDistance;
            geometry.State.DistanceSinceRefresh = row.DistanceSinceRefresh;
            geometry.CachedCurveDegrees = row.CachedCurveDegrees;
            geometry.DerailAngleRadians = row.DerailAngleRadians??0;
            geometry.SetTraversal(row.TraversalCompleted);
            geometry.Height = row.Height;
            geometry.SpanHeightFlag = row.SpanHeightFlag;
            geometry.PitchRate = row.PitchRate;
            geometry.Speed = row.Speed;
            geometry.RollRate = row.RollRate;
            geometry.SourceVelocityDisplacement=row.SourceVelocityDisplacement??0;
            geometry.Lateral = row.Lateral;
            if (row.Body is { } b)
                geometry.SetBody(new NativeVehicleBodyPoseResult(
                    new NativeVehicleTrackPoint(new NativeSectorPoint(b.Centre.Sector,
                        new Vector3(b.Centre.X, b.Centre.Y, b.Centre.Z)), b.Centre.RawFlag),
                    new Quaternion(b.QX, b.QY, b.QZ, b.QW), b.Grade));
            else
                geometry.SetBody(null);
            NativeMotionVehicle motion = geometry.Motion;
            motion.MomentumKgMps = row.MomentumKgMps;
            motion.MassKg = row.MassKg;
            motion.FrontConnected = row.FrontConnected;
            motion.RearConnected = row.RearConnected;
            motion.FrontGapMeters = row.FrontGapMeters;
            motion.RearGapMeters = row.RearGapMeters;
            motion.Frozen = row.Frozen;
            motion.MotionBlockerWord = row.MotionBlockerWord;
            motion.PredictionMeters = row.PredictionMeters;
            motion.CorrectionMeters = row.CorrectionMeters;
            motion.RemainderMeters = row.RemainderMeters;
            motion.FrontAccumulator = row.FrontAccumulator;
            motion.RearAccumulator = row.RearAccumulator;
            motion.FrontReadback = row.FrontReadback;
            motion.RearReadback = row.RearReadback;
            bindings[i].Vehicle.NativeIdentity = row.NativeIdentity;
            bindings[i].Vehicle.CouplingFeedbackSuppressed=row.CouplingFeedbackSuppressed;
            bindings[i].Vehicle.ModeGate.Receiver(row.CouplerBreakageEnabled);
            bindings[i].Vehicle.SpecialCoupling=row.SpecialCoupling;
            if(row.Highbeam is bool highbeam)bindings[i].Vehicle.Highbeam=highbeam;
            if(row.DitchFlashing is bool flashing)bindings[i].Vehicle.DitchFlashing=flashing;
            if(row.HeadlightPower is bool power)bindings[i].Vehicle.HeadlightPower=power;
        }
    }

    /// <summary>Write the retained per-member stores and the physical orientation byte. The
    /// membership binding must exist (it owns the NativeMemberNativeState objects).</summary>
    public static void ApplyMembership(TrainSim world, SnapshotNativeContinuation snapshot)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(snapshot);
        NativeManagerMembershipBinding membership = world.ManagerMembership ??
            throw new InvalidOperationException("Bind native manager membership before restoring it.");
        NativePhysicalMembership physical = world.PhysicalMembership ??
            throw new InvalidOperationException("Bind physical membership before restoring it.");
        var cars = world.Trains.SelectMany(t => t.Vehicles)
            .ToDictionary(v => v.SourceKey, StringComparer.Ordinal);
        var rows = snapshot.Vehicles.ToDictionary(v => v.Id, StringComparer.Ordinal);
        var trainRows = snapshot.Trains.ToDictionary(t => t.ConsistIndex);
        // Manager identities a split clone bound into its moved members' +0x40c link. Those
        // members are restored with the clone identity now; the clone restore moves them into
        // the clone's own ordered collection after composition.
        var cloneMembersByConsist = new Dictionary<int, (HashSet<string> Cars, HashSet<uint> Links)>();
        foreach (SnapshotNativeClone clone in snapshot.Clones)
        {
            if (!cloneMembersByConsist.TryGetValue(clone.SourceConsistIndex, out var entry))
                cloneMembersByConsist[clone.SourceConsistIndex] = entry =
                    (new(StringComparer.Ordinal), new HashSet<uint>());
            foreach (string member in clone.Members) entry.Cars.Add(member);
            entry.Links.Add(clone.ManagerIdentity);
        }
        var orientation = new Dictionary<TrainVehicle, byte>();
        var orders = new Dictionary<Train, TrainVehicle[]>();
        // Validate all rows before changing a store.
        foreach (Train train in world.Trains)
        {
            if (!trainRows.TryGetValue(train.ConsistIndex, out SnapshotNativeTrain? trainRow))
                throw new InvalidDataException(
                    "Saved native continuation has no manager row for consist " +
                    train.ConsistIndex);
            cloneMembersByConsist.TryGetValue(train.ConsistIndex, out var split);
            orders.Add(train, trainRow.Members.Select(key =>
                cars.TryGetValue(key, out TrainVehicle? member) ? member :
                throw new InvalidDataException(
                    "Saved native member '" + key + "' does not exist in the restored candidate"))
                .ToArray());
            foreach (TrainVehicle car in train.Vehicles)
            {
                if (!rows.TryGetValue(car.SourceKey, out SnapshotNativeVehicle? row) ||
                    !membership.MemberState.TryGetValue(car, out NativeMemberNativeState? state))
                    throw new InvalidDataException(
                        "Saved native continuation has no member state for car '" + car.SourceKey + "'");
                if (row.NativeIdentity != car.NativeIdentity)
                    throw new InvalidDataException(
                        "Saved native member identity differs for car '" + car.SourceKey + "'");
                bool isSplitMember = split.Cars is not null && split.Cars.Contains(car.SourceKey);
                if (row.ManagerLinkWord != 0 && row.ManagerLinkWord != train.NativeIdentity &&
                    !(isSplitMember && split.Links.Contains(row.ManagerLinkWord)))
                    throw new InvalidDataException(
                        "Saved native member manager link does not name its restored manager or " +
                        "split clone for car '" + car.SourceKey + "'");
                _ = state;
                orientation.Add(car, row.PhysicalOrientation);
            }
        }
        foreach (Train train in world.Trains)
        {
            NativeManagerMembershipOwner owner = membership.Owners[train];
            // The saved native collection excludes the active split clone's members; the
            // candidate roster still carries them so the world solver and the clone chain can
            // be composed over the full pre-split order. Remove exactly those members first so
            // the saved manager order is a permutation of the collection it describes.
            if (cloneMembersByConsist.TryGetValue(train.ConsistIndex, out var moved))
                foreach (string key in moved.Cars)
                    if (cars.TryGetValue(key, out TrainVehicle? member)) owner.Members.Remove(member);
            // The saved native collection order is coupling-history state (a split/rejoin can
            // leave it different from the rebuilt adjacency order); restore it before the
            // composition reads the manager's lead/rear members.
            owner.Members.RestoreOrder(orders[train]);
            foreach (TrainVehicle car in train.Vehicles)
            {
                SnapshotNativeVehicle row = rows[car.SourceKey];
                NativeMemberNativeState state = membership.MemberState[car];
                state.ConnectedMode.Publish(row.ConnectedMode);
                if (row.ManagerLinkWord == 0) state.ManagerLink.Clear();
                else state.ManagerLink.Bind(row.ManagerLinkWord);
                state.ManagerLink.ByteC = snapshot.UnifiedControlOrientation?row.ManagerLinkByte:row.PhysicalOrientation;
                state.Specification.Word34 = row.SpecificationWord34;
                state.Specification.Byte2a4 = row.SpecificationByte2a4;
                state.Specification.Byte2cc = row.SpecificationByte2cc;
                state.Specification.Value2d0 = row.SpecificationValue2d0;
            }
            owner.Members.ClearedMember = null;
        }
        physical.RestoreControlOrientation(orientation);
        var members = world.Trains.Sum(t => t.Vehicles.Count);
        if (cars.Count != members)
            throw new InvalidDataException("Restored native membership lost a car");
    }

    /// <summary>Write every manager scalar store. The manager graphs already exist (created by
    /// the candidate restore/composition), so this never invents a graph.</summary>
    public static void ApplyManagers(TrainSim world, SnapshotNativeContinuation snapshot)
    {
        ArgumentNullException.ThrowIfNull(world);
        ArgumentNullException.ThrowIfNull(snapshot);
        var rows = snapshot.Managers.ToDictionary(m => m.ConsistIndex);
        foreach (Train train in world.Trains)
        {
            if (!rows.TryGetValue(train.ConsistIndex, out SnapshotNativeManager? row))
                throw new InvalidDataException(
                    "Saved native continuation has no manager row for consist " +
                    train.ConsistIndex);
            NativeManagerControlGraph graph = train.Physics.EngineControls.Graph;
            if (row.ManagerId == 0) train.NativeIdentity = 0;
            else if (train.NativeIdentity != row.ManagerId)
                throw new InvalidDataException(
                    "Saved native manager identity differs for consist " + train.ConsistIndex);
            ApplyManagerState(graph.State, row);
            Array.Copy(row.ThresholdValues, graph.Thresholds.Values, 4);
            graph.SpeedEvents.Flags = row.SpeedNotificationFlags;
            train.NativeManager = graph;
        }
    }

    internal static void ApplyManagerState(NativeManagerState s, SnapshotNativeManager r)
    {
        s.TrainHandle = r.TrainHandle;
        s.Reverser = r.Reverser;
        s.DynamicMode = r.DynamicMode;
        s.AuxiliaryInput = r.AuxiliaryInput;
        s.EpSelector = r.EpSelector;
        s.EpPosition = r.EpPosition;
        s.AuxiliaryMode = r.AuxiliaryMode;
        s.TrainMode = r.TrainMode;
        s.Demand = r.Demand;
        s.Damping = r.Damping;
        s.Thrashing = r.Thrashing;
        if(r.TrainPriorityNumber is {} priority)s.TrainPriorityNumber=priority;
        s.ShowInConsistMenu=r.ShowInConsistMenu??1;
        s.DesktopInputs = r.DesktopInputs;
        s.Mode = r.Mode;
        s.AuxiliaryTimestamp = r.AuxiliaryTimestamp;
        s.Hold = r.Hold;
        s.Scale = r.Scale;
        s.AverageMemberValue = r.AverageMemberValue;
        s.LimitingObject = r.LimitingObject;
        s.Limit = r.Limit;
        s.FloatingOffset = r.FloatingOffset;
        s.FloatingEnabled = r.FloatingEnabled;
        s.Timer = r.Timer;
        s.TrackAudioAccumulator = r.TrackAudioAccumulator;
        s.TrackAudioBucket = r.TrackAudioBucket;
        s.TrackAudioRotation = r.TrackAudioRotation;
        s.EmptyAge = r.EmptyAge;
        s.Frozen = r.Frozen;
        s.PostPending = r.PostPending;
        s.InitializationEnabled = r.InitializationEnabled;
        s.Parameter = r.Parameter;
        s.MemberFlag = r.MemberFlag;
        if(r.DitchFlag is byte ditch)s.DitchFlag=ditch;
        if(r.Highbeam is byte highbeam)s.Highbeam=highbeam;
        if(r.Sanding is byte sanding)s.Sanding=sanding;
        s.Pulse = r.Pulse;
        s.PulseRemaining = r.PulseRemaining;
        s.Advisory = r.Advisory;
        s.ControlType = r.ControlType;
        s.TurnaroundDeadline=r.TurnaroundDeadline;
        s.ForceEnabled = r.ForceEnabled;
        s.GraceTimer = r.GraceTimer;
        s.GraceEnabled = r.GraceEnabled;
        s.Policy = r.Policy;
        s.TrainLength = r.TrainLength;
        s.Stop = r.Stop;
        s.Started = r.Started;
        s.StationaryFrames = r.StationaryFrames;
        s.LastDemand = r.LastDemand;
        s.DemandDeadline = r.DemandDeadline;
        s.BrakeLight = r.BrakeLight;
        s.BrakeDeadline = r.BrakeDeadline;
        s.TargetObject = r.TargetObject;
        s.TargetArea = r.TargetArea;
        s.TargetMinimumSpeed = r.TargetMinimumSpeed;
        s.TargetMinimumDistance = r.TargetMinimumDistance;
        s.TargetPose = r.TargetPose is { } pose
            ? new NativeSpatialPosition(pose.SectorX, pose.SectorY, pose.X, pose.Y, pose.Z)
            : null;
        s.WeightedMass = r.WeightedMass;
        s.ExtraBrake = r.ExtraBrake;
        s.CurrentWord288 = r.CurrentWord288;
        s.PreviousWord28c = r.PreviousWord28c;
        s.CurrentWord290 = r.CurrentWord290;
        s.PreviousWord294 = r.PreviousWord294;
        s.UnforcedWord1d8 = r.UnforcedWord1d8;
        s.UnforcedSpeed1dc = r.UnforcedSpeed1dc;
        s.SignedSpeed = r.SignedSpeed;
        s.ExternalRate = r.ExternalRate;
        s.ExternalRemaining = r.ExternalRemaining;
        s.Clearance = r.Clearance;
        s.BrakingSpan = r.BrakingSpan;
        s.SpeedFactor = r.SpeedFactor;
        s.MembershipSerial = r.MembershipSerial;
        s.ClassMarker = r.ClassMarker;
        s.DeclaredMemberCount = r.DeclaredMemberCount;
        s.FrontBlockSeen = r.FrontBlockSeen;
        s.FrontBlockDistance = r.FrontBlockDistance;
        s.FrontBlockObject = r.FrontBlockObject;
        s.RearBlockSeen = r.RearBlockSeen;
        s.RearBlockDistance = r.RearBlockDistance;
        s.RearBlockObject = r.RearBlockObject;
    }
}
