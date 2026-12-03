using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;
using OpenTK.Mathematics;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

// Local session snapshots embed the v2 VM graph (frames, timers, messages),
// alongside source-referenced engine state. Native save formats are separate.

/// <summary>One generated-track pose referenced by authored source data:
/// raw mapfile.trk handle, index of the path segment in curve_geometry.json
/// and the along-path offset. The generated TLTR edge index is recomputed on
/// restore; it is never the durable identity.</summary>
public sealed class SnapshotPoseRef
{
    public uint Handle { get; set; }
    public int PathIndex { get; set; }
    public float OffsetM { get; set; }
    /// <summary>True when the edge's A->B storage direction matches the
    /// source path's segment direction; maps OffsetM back to pose.S.</summary>
    public bool EdgeForward { get; set; }
    /// <summary>Optional world cross-check (metres, GL frame).</summary>
    public float[] World { get; set; } = Array.Empty<float>();
}

public sealed class SnapshotVehicle
{
    public string Name { get; set; } = "";
    public int? SourceConsistIndex { get; set; }
    public int? SourceVehicleIndex { get; set; }
    public float Length { get; set; }
    public bool Reversed { get; set; }
    public sbyte Dir { get; set; } = 1;
    public SnapshotPoseRef? Source { get; set; }
    public AuthoredVehicleSeed? AuthoredSeed { get; set; }
    public int? TurntableOffset { get; set; }
    public int DeckEdgeIndex { get; set; }
    public float DeckEdgeS { get; set; }
    public NativeVehicleBodyInputs? BodyInputs { get; set; }
    public NativeVehicleBodyDynamics? BodyDynamics { get; set; }
    // Optional per-car overrides. Older documents inherit their manager state.
    public bool? Highbeam { get; set; }
    public bool? DitchFlashing { get; set; }
    public bool? HeadlightPower { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool Class47HighIntensityLight { get; set; }
    /// <summary>The car's runtime native object identity at save time. Zero in older
    /// saves (no identity history); a non-zero value is unique across the doc, and the
    /// loader refuses duplicates or a ceiling that does not cover them.</summary>
    public uint NativeIdentity { get; set; }
}

public sealed class SnapshotNativeManagerState
{
    public uint ManagerId { get; set; }
    public byte FrontBlockSeen { get; set; }
    public double FrontBlockDistance { get; set; }
    public uint FrontBlockObject { get; set; }
    public byte RearBlockSeen { get; set; }
    public double RearBlockDistance { get; set; }
    public uint RearBlockObject { get; set; }
    public int MembershipSerial { get; set; }
    public int DeclaredMemberCount { get; set; }
    public float TrainLength { get; set; }
}

/// <summary>Capture/apply the manager-level native stores the save schema carries.
/// The capture reads the manager state only; nothing here invents a value: an absent
/// store stays absent in the doc and the restore writes present rows only.</summary>
public static class NativeSnapshotState
{
    public static SnapshotNativeManagerState Capture(NativeManagerState state,
        uint managerId)
        => new()
        {
            ManagerId = managerId,
            FrontBlockSeen = state.FrontBlockSeen,
            FrontBlockDistance = state.FrontBlockDistance,
            FrontBlockObject = state.FrontBlockObject,
            RearBlockSeen = state.RearBlockSeen,
            RearBlockDistance = state.RearBlockDistance,
            RearBlockObject = state.RearBlockObject,
            MembershipSerial = state.MembershipSerial,
            DeclaredMemberCount = state.DeclaredMemberCount,
            TrainLength = state.TrainLength,
        };

    /// <summary>Apply a saved manager-level snapshot into the train's graph. The
    /// graph must already exist (composition creates it with the identity). Restore
    /// the saved rows as captured, including the storage behind a cleared seen flag.</summary>
    public static void Restore(NativeManagerState state,
        SnapshotNativeManagerState snapshot)
    {
        ArgumentNullException.ThrowIfNull(state);
        state.FrontBlockSeen = snapshot.FrontBlockSeen;
        state.FrontBlockDistance = snapshot.FrontBlockDistance;
        state.FrontBlockObject = snapshot.FrontBlockObject;
        state.RearBlockSeen = snapshot.RearBlockSeen;
        state.RearBlockDistance = snapshot.RearBlockDistance;
        state.RearBlockObject = snapshot.RearBlockObject;
        state.MembershipSerial = snapshot.MembershipSerial;
        state.DeclaredMemberCount = snapshot.DeclaredMemberCount;
        state.TrainLength = snapshot.TrainLength;
    }
}


public sealed class SnapshotTrain
{
    public DriverAssignment? Driver { get; set; }
    public string Name { get; set; } = "";
    public int ConsistIndex { get; set; }
    public List<string> VehicleNames { get; set; } = new();

    /// <summary>Manager-level native state, one per consist (ported from the
    /// original's manager struct stores this schema now guarantees: blocking rows
    /// +0xb6c..+0xb88, membership serial +0x20c, declared member count +0x1d4 and
    /// train length +0x1e4). Absent in older saves.</summary>
    public SnapshotNativeManagerState? NativeManager { get; set; }

    public List<SnapshotVehicle> Vehicles { get; set; } = new();
    public int Direction { get; set; } = -1;
    public float Speed { get; set; }
    public bool Throttle { get; set; }
    public bool Brake { get; set; }
    public bool Consumed { get; set; }
    public double Distance { get; set; }
    public float? VmDccThrottle { get; set; }
    /// <summary>T01 additive field: Manual/Script/Autopilot owner so a resumed
    /// train does not misread the VM's echo of its own DCC state as a script
    /// command. Absent in older saves -> Manual with no last command.</summary>
    public string? ControlOwner { get; set; }
    public int? NativeAutopilotMode { get; set; }
    public TrainBrakeLevel? DccAutomaticBrake { get; set; }
    public float? LastCommandedDcc { get; set; }
    public SnapshotPoseRef? VmAutopilotTarget { get; set; }
    public float VmAutopilotS { get; set; }
    public SnapshotPoseRef? VmAutopilotTargetRequested { get; set; }
    public float VmAutopilotRequestedS { get; set; }
    public string? VmAutopilotLabel { get; set; }
    public string? VmAutopilotTargetKind { get; set; }
    public string? VmAutopilotTargetObjectId { get; set; }
    public float? VmAutopilotTargetMinimumSpeed {get;set;}
    public float? VmAutopilotTargetMinimumDistance {get;set;}
    public string? VmAutopilotError { get; set; }
    public bool VmAutopilotReached { get; set; }
    public bool VmAutopilotStop { get; set; }
    public bool Headlight { get; set; }
    // Additive field. Missing in older snapshots means original default highbeam.
    public bool? Highbeam { get; set; }
    public bool? DitchFlashing { get; set; }
    /// <summary>P03-P06 additive physics handle state. Older saves lack these
    /// fields, so the defaults are a released, charged, idle train.</summary>
    public int? PhysicsVersion { get; set; }
    public int ThrottleNotch { get; set; }
    public int Reverser { get; set; } = 1;
    public TrainBrakeLevel TrainBrake { get; set; } = TrainBrakeLevel.Release;
    public float IndependentBrake { get; set; }
    public int DynamicBrakeMode { get; set; } = 1;
    public float DynamicBrakeLevel { get; set; }
    public bool Handbrake { get; set; }
    public bool StartupParkingBrake { get; set; }
    public bool Sanding { get; set; }
    public double DccLoad { get; set; } = 1;
    public float BrakePipe { get; set; } = 1f;
    public float[]? BrakeCylinders { get; set; }
    /// <summary>P07 v2 additive: per-vehicle independent-brake charge, so a
    /// restored locomotive brake continues to release at the same rate.</summary>
    public float[]? IndependentCylinders { get; set; }
    /// <summary>P07 v2 additive: per-vehicle automatic brake pipe lag (the
    /// propagation state), so a restored consist applies/releases its brakes
    /// with the same delay it had at save time.</summary>
    public float[]? BrakeVehiclePipes { get; set; }
    public SnapshotVehiclePhysics[]? VehicleDynamics { get; set; }
    public GameplayEngineControls.Snapshot? EngineControls {get;set;}
    /// <summary>P1-SCAFFOLD additive: per-car coupler graph state keyed by
    /// stable vehicle identity. Absent in older saves and while the scaffold
    /// mode is off; the rigid placement path remains authoritative.</summary>
    public SnapshotCouplerGraph? CouplerGraph { get; set; }
}

public sealed class SnapshotVehiclePhysics
{
    public NativeProductInventory.Snapshot? Products {get;set;}
    public GameplayNativeForce.Snapshot? NativeForce { get; set; }
    public NativeEngineControlTick.Snapshot? EngineTick {get;set;}
    public int CouplerCapabilities { get; set; } = 3;
    /// <summary>Additive119: absence uses the original constructor3.</summary>
    public int? DecouplerCapabilities {get;set;}
    public byte FrontPipeConnected { get; set; } = 1;
    public byte RearPipeConnected { get; set; } = 1;
    public double? DccLoad { get; set; }
    public double[] Air { get; set; } = Array.Empty<double>();
    public bool Slipping { get; set; }
    public float SlipRecovery { get; set; }
}

/// <summary>P07: one explicit validator for the versioned physics block, used
/// by the window save loader and the fresh-process continuation check. A save
/// written by a newer physics schema is refused (fail closed); older saves
/// (missing block, PhysicsVersion null/1) keep the documented defaults.</summary>
public static class SnapshotPhysics
{
    // Version 4 adds per-car pipe integrity after the legacy eleven air values.
    public const int CurrentVersion = 4;

    public static SnapshotVehiclePhysics[] CaptureDynamics(Train train) => train.Physics.Vehicles.Select(v =>
        new SnapshotVehiclePhysics { Air = (v.Air ??= new PneumaticBrake(v.Spec.Engine)).Capture(),
            Slipping = v.Slipping, SlipRecovery = v.SlipRecovery,DccLoad=v.DccLoad,
            CouplerCapabilities=v.CouplerCapabilities,DecouplerCapabilities=v.DecouplerCapabilities,FrontPipeConnected=v.FrontPipeConnected,
            RearPipeConnected=v.RearPipeConnected,NativeForce=v.NativeForce.Capture(),EngineTick=v.Air!.NativeTick?.Capture(),Products=v.Products?.Capture() }).ToArray();

    public static void RestoreDynamics(Train train, SnapshotVehiclePhysics[]? state)
    {
        if(state is not null && (state.Length!=train.Physics.Vehicles.Count ||
            state.Any(v=>v is null || v.NativeForce is {} force && !force.Valid() || v.EngineTick is {} tick && !tick.Valid() || v.Products is {} products && !products.Valid())))
            throw new InvalidDataException("Invalid saved per-vehicle force membership or state.");
        for (int i = 0; i < train.Physics.Vehicles.Count; i++)
        {
            var v = train.Physics.Vehicles[i]; v.Air = new PneumaticBrake(v.Spec.Engine);
            v.NativeForce.Restore(state?[i].NativeForce??new GameplayNativeForce().Capture());
            if (state is not null)
            { v.Air.Restore(state[i].Air); v.Slipping = state[i].Slipping; v.SlipRecovery = state[i].SlipRecovery;
                v.DccLoad=state[i].DccLoad ?? 1; v.CouplerCapabilities=state[i].CouplerCapabilities;
                v.DecouplerCapabilities=state[i].DecouplerCapabilities??NativeCouplerUi119.ConstructorMask;
                v.FrontPipeConnected=state[i].FrontPipeConnected;v.RearPipeConnected=state[i].RearPipeConnected; }
            else
            {
                v.CouplerCapabilities=NativeCouplerUi119.ConstructorMask;
                v.DecouplerCapabilities=NativeCouplerUi119.ConstructorMask;
                v.FrontPipeConnected=1;v.RearPipeConnected=1;
                double charged = v.Spec.Engine?.Pressures.GetValueOrDefault("brakepipe") ?? PneumaticBrake.Atmosphere;
                v.Air.Pipe.SetPressure(PneumaticBrake.Atmosphere + (charged - PneumaticBrake.Atmosphere) * v.Pipe);
                v.Air.Cylinder.SetPressure(PneumaticBrake.Atmosphere + v.Cylinder * 50 * PneumaticBrake.PressurePerPsi);
                v.Air.Independent.SetPressure(PneumaticBrake.Atmosphere + v.Independent * 50 * PneumaticBrake.PressurePerPsi);
            }
            if(state?[i].EngineTick is {} tick)v.Air.BindNativeControl(v.NativeForce).Restore(tick);
            v.Products=state?[i].Products is {} products?NativeProductInventory.Restore(products):null;
        }
    }

    public static string? Validate(SnapshotTrain t)
    {
        if(t.EngineControls is {} controls && !controls.Valid())return "Invalid saved shared engine controls";
        if(t.NativeAutopilotMode is int mode && mode is <1 or >4)
            return "Invalid saved native autopilot mode";
        if(t.VmAutopilotTargetKind is { } kind && (kind.Length>256 || kind.Contains('\0')) ||
           t.VmAutopilotTargetObjectId is { } objectId && (objectId.Length>1024 || objectId.Contains('\0')) ||
           t.VmAutopilotTargetMinimumSpeed is float minSpeed && !float.IsFinite(minSpeed) ||
           t.VmAutopilotTargetMinimumDistance is float minDistance && !float.IsFinite(minDistance))
            return "Invalid saved native autopilot target identity";
        if(t.DccAutomaticBrake is { } autoBrake && autoBrake is not (TrainBrakeLevel.Release or TrainBrakeLevel.Full))
            return "Invalid saved native DCC automatic brake";
        if (t.PhysicsVersion is int version && version > CurrentVersion)
            return $"saved physics version {version} is newer than supported " +
                   $"{CurrentVersion} (fail closed)";
        if (t.ThrottleNotch is < 0 or > 8)
            return "Invalid saved throttle notch";
        if (t.Reverser is not (-1 or 0 or 1))
            return "Invalid saved reverser";
        if (t.TrainBrake is < TrainBrakeLevel.Release or > TrainBrakeLevel.Emergency)
            return "Invalid saved train brake";
        if (!float.IsFinite(t.IndependentBrake) || t.IndependentBrake is < 0f or > 1f)
            return "Invalid saved independent brake";
        if (t.DynamicBrakeMode is < 0 or > 2)
            return "Invalid saved dynamic brake mode";
        if (!float.IsFinite(t.DynamicBrakeLevel) || t.DynamicBrakeLevel is < 0f or > 1f)
            return "Invalid saved dynamic brake level";
        if (!float.IsFinite(t.BrakePipe) || t.BrakePipe is < 0f or > 1f)
            return "Invalid saved brake pipe";
        if (!double.IsFinite(t.DccLoad)) return "Invalid saved DCC load";
        if (t.BrakeCylinders is { } cylinders &&
            (cylinders.Length != t.Vehicles.Count ||
             cylinders.Any(c => !float.IsFinite(c) || c is < 0f or > 1f)))
            return "Invalid saved brake cylinders";
        if (t.IndependentCylinders is { } independent &&
            (independent.Length != t.Vehicles.Count ||
             independent.Any(c => !float.IsFinite(c) || c is < 0f or > 1f)))
            return "Invalid saved independent cylinders";
        if (t.BrakeVehiclePipes is { } pipes &&
            (pipes.Length != t.Vehicles.Count ||
             pipes.Any(c => !float.IsFinite(c) || c is < 0f or > 1f)))
            return "Invalid saved vehicle brake pipes";
        if (t.VehicleDynamics is { } dynamics && (dynamics.Length != t.Vehicles.Count || dynamics.Any(v =>
            v is null || v.NativeForce is {} native && !native.Valid() || v.EngineTick is {} tick && !tick.Valid() || v.Products is {} products && !products.Valid() || v.Air is not { Length: 11 or 12 } ||
            (t.PhysicsVersion >= 4 && v.Air.Length != 12) ||
            v.Air.Any(a => !double.IsFinite(a)) ||
            (v.Air.Length == 12 && !float.IsFinite((float)v.Air[11])) ||
            v.Air.Take(9).Any(a => a < 0) || v.Air[9] is not (0 or 1) || v.Air[10] is < 0 or > 1 ||
            !float.IsFinite(v.SlipRecovery) || v.SlipRecovery is < 0 or > 1 ||
            v.DccLoad is double load && !double.IsFinite(load))))
            return "Invalid saved reservoir/slip state";
        return null;
    }

    /// <summary>True when the save predates the versioned physics block.</summary>
    public static bool IsLegacy(SnapshotTrain t) => t.PhysicsVersion is null;
}

public sealed class SnapshotJunction
{
    public float[] Vertex { get; set; } = Array.Empty<float>();
    public SnapshotPoseRef Incoming { get; set; } = new();
    public int Direction { get; set; }
}

public sealed class SnapshotTurntable
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public NativeDomainKey93? CompoundOwner98 { get; set; }
    public string Kuid { get; set; } = "";
    public int RecordOffset { get; set; }
    public float DeltaDeg { get; set; }
    public float TargetDeltaDeg { get; set; }
    public float SignedVelocityDegPerSec { get; set; }
    public bool Moving { get; set; }
    public bool Locked { get; set; }
    public int TargetStop { get; set; } = -1;
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public float? LinearFrame98 { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public int? LinearTargetStop98 { get; set; }
}

public sealed class SnapshotCrossing
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? NativeOwner98 { get; set; }
    public string Kuid { get; set; } = "";
    public float[] Position { get; set; } = Array.Empty<float>();
    public float Phase { get; set; }
    public bool Closed { get; set; }
    public int Updates { get; set; }
}

/// <summary>Engine-consumed pending event (prototype session-event model; the
/// real owner is the R70-D03 session scheduler, which currently has no engine
/// event store - see findings).</summary>
public sealed class SnapshotPortal
{
    public int Train { get; set; }
    public int Portal { get; set; }
    public float Depth { get; set; }
    public bool Entered { get; set; }
}

public sealed class SnapshotEvent
{
    public double AtClock { get; set; }
    public string Kind { get; set; } = "";
    public string Target { get; set; } = "";
    public string Detail { get; set; } = "";

    // M2.1: the pending-event list is now written from the typed continuation
    // document (SnapshotContinuation83) instead of being a declared-but-dead list.
    // The original AtClock/Kind/Target/Detail fields stay for backward-readable
    // meaning; the typed fields below carry the durable identity and exact due
    // time. All are additive (null in legacy documents).
    public string? Id { get; set; }
    public string? ContinuationId { get; set; }
    public string? ThreadId { get; set; }
    public int? FrameIndex { get; set; }
    public string? Program { get; set; }
    public string? Label { get; set; }
    public double? DueClock { get; set; }
    public double? RemainingSeconds { get; set; }
    public long? Sequence { get; set; }
    public bool? Unknown { get; set; }
}

public sealed record DriverMapViewport10(float East, float South, float Scale, float Heading)
{
    internal void Validate()
    {
        if (!float.IsFinite(East) || !float.IsFinite(South) || !float.IsFinite(Scale) || Scale <= 0 ||
            !float.IsFinite(Heading))
            throw new InvalidDataException("Invalid saved Driver Map viewport.");
    }

    internal static void ValidateState(SnapshotUi ui, SnapshotNativeContinuation? native)
    {
        if (ui.MapViewport10 is null && ui.MapFollowVehicle10 is null) return;
        if (ui.CameraMode != "Map view" || ui.MapViewport10 is not null && ui.ContinuousMap93 is not null)
            throw new InvalidDataException("Saved Driver Map has no unique active viewport owner.");
        ui.MapViewport10?.Validate();
        if (ui.MapFollowVehicle10 is { } key && !FollowMatches10(ui, native, key))
            throw new InvalidDataException("Saved Driver Map follow differs from its active camera car.");
    }

    internal static bool FollowMatches10(SnapshotUi ui, SnapshotNativeContinuation? native, string key)
    {
        if (native is null || ui.ManagerCameras89 is not { ActiveManagerIdentity: > 0 } camera ||
            camera.Managers.SingleOrDefault(row => row.ManagerIdentity == camera.ActiveManagerIdentity) is not { } selection)
            return false;
        uint manager = camera.ActiveManagerIdentity;
        var members = native.Trains.SingleOrDefault(train => !train.Consumed && train.NativeIdentity == manager)?.Members
            ?? native.Clones.SingleOrDefault(clone => clone.Activated && !clone.Retired && clone.ManagerIdentity == manager)?.Members;
        return members is not null && (uint)selection.SelectedOrdinal < (uint)members.Count &&
            members[selection.SelectedOrdinal] == key &&
            native.Vehicles.Any(car => car.Id == key && car.NativeIdentity != 0 && car.MotionBlockerWord == 0);
    }
}

public sealed class SnapshotUi
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public DriverMapViewport10? MapViewport10 {get;set;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public string? MapFollowVehicle10 {get;set;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public ContinuousMapSnapshot93? ContinuousMap93 {get;set;}
    /// <summary>Original per-manager desired-car ordinals. No fitted current pose/velocity.
    /// Legacy absence retains constructor/lazy repair semantics.</summary>
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public SourceManagerCameraSave89? ManagerCameras89 {get;set;}
    public sealed record InteriorLookState(int Version,string Vehicle,float Yaw,float Pitch);
    public InteriorLookState? InteriorLook {get;set;}
    /// <summary>Display name confirmed in the Save Driver Session dialog. Optional:
    /// older saves and direct fixture saves lack it and fall back to the engine's
    /// "game-state-snapshot" row name.</summary>
    public string? SaveName { get; set; }
    public string CameraMode { get; set; } = "Free roaming view";
    /// <summary>Existing SetDriverMapVisible retained 3-D mode. Null in old saves;
    /// present only with Map view. InteriorLook retains its existing vehicle/look DTO.</summary>
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public string? MapCameraModeBeforeOverlay {get;set;}
    // Additive controller state. Older saves omit it and reconstruct from the
    // saved eye; current saves preserve native pivot/dolly/height continuation.
    public NativeRoamingCamera.Snapshot? RoamingCamera { get; set; }
    public float[] CameraOffset { get; set; } = new float[] {-18,10,-18};
    public int LastDccSign { get; set; } = 1;
    public int ConsistIndex { get; set; }
    public float[] CameraPosition { get; set; } = Array.Empty<float>();
    public float CameraYaw { get; set; }
    public float CameraPitch { get; set; }
    public float CameraFovDegrees { get; set; } = 60f;
    public float CameraNear { get; set; } = 0.5f;
    public bool SimActive { get; set; }
    public bool Paused { get; set; }
    /// <summary>Port contact-arming lifecycle for the selected train. Null in older saves:
    /// do not inherit another world's armed state while restoring touching split portions.</summary>
    public bool? AutoCoupleArmed { get; set; }
}

public sealed class SnapshotIdentity
{
    public NativeRouteQuickDriveIdentity115? RouteQuickDrive115 {get;set;}
    public string MapId { get; set; } = "";
    public string MapName { get; set; } = "";
    public string? RouteKuid { get; set; }
    public int RouteRevision { get; set; }
    public string? SessionKuid { get; set; }
    public string EngineAssembly { get; set; } = "";
    public string EngineVersion { get; set; } = "";
    public Dictionary<string, string?> FileSha256 { get; set; } = new();
    /// <summary>Optional original authored topology fingerprint. Older saves
    /// lack this field; a present field must match before live restoration.</summary>
    public string? AuthoredRouteSha256 { get; set; }
    public string? AuthoredTerrainSha256 { get; set; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? PreparedRuntimeSceneSha256 { get; set; }
}

public sealed record RouteOnlyPlaytestSave98(string Folder, string ManifestSha256,
    [property:JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)] string? LocalSessionId98 = null);

public sealed class SessionSnapshotDoc
{
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public RouteOnlyPlaytestSave98? RoutePlaytest98 {get;set;}
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public UserSessionSaveIdentity93? UserSession93 {get;set;}
    public bool DynamicMembership { get; set; }
    /// <summary>World.GetDriverCommandList asset availability, independently of driver
    /// queues. Null older saves use the authored session; an explicit [] stays empty.</summary>
    public List<string>? DriverCommandAssetKuids { get; set; }
    public List<DriverAssignment> UnassignedDrivers { get; set; } = new();
    public string Schema { get; set; } = "trainzlab-session/1";
    public int FormatVersion { get; set; } = 1;
    public SnapshotIdentity Identity { get; set; } = new();
    public double SimClock { get; set; }
    /// <summary>Report 72 E01: shared environment clock (hours since
    /// midnight, 0..24) and its rate. Older saves default to 12:00 / 1.0.</summary>
    public double EnvironmentTimeHours { get; set; } = 12.0;
    public double EnvironmentRate { get; set; } = 1.0;
    public string? EnvironmentSource { get; set; }
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public string? EnvironmentDate92 { get; set; }
    /// <summary>Additive exact original weather variation owners. Absent in
    /// older desktop saves; source initialization remains their policy.</summary>
    public NativeWorldSettings.WeatherSnapshot? Weather {get;set;}
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public float? HelperIconScale98 {get;set;}
    public int? DerailLevel {get;set;}
    public string? VmStatics { get; set; }
    /// <summary>Optional desktop source-notification delivery continuation.
    /// Separate from native state; historical absence is not initialized.</summary>
    public NativeSignalQueryPublications83.Snapshot? SignalQueryTransport83 {get;set;}
    /// <summary>Optional query-only intrusive order. Native and historical
    /// contact-registry continuation remain separate and unchanged.</summary>
    [JsonIgnore(Condition=JsonIgnoreCondition.WhenWritingNull)]
    public NativeSignalQueryRegistry83.Snapshot? SignalQueryRegistry83 {get;set;}
    /// <summary>The runtime object-identity pool's persisted ceiling: at load this is
    /// the number the pool may not rewind past. Older saves lack the field; a present
    /// value restores the pool exactly and any lower live pool is a refused rewind,
    /// because reissued ids would collide with the previous save's owners.</summary>
    public uint? IdentityCeiling { get; set; }
    public SnapshotUi Ui { get; set; } = new();
    public List<SnapshotTrain> Trains { get; set; } = new();
    /// <summary>I4 additive: the installed native world's current continuation state. Absent in
    /// older saves and in sessions that never composed the native world; a present block is
    /// versioned independently and refused closed when newer than this engine.</summary>
    public SnapshotNativeContinuation? Native { get; set; }
    /// <summary>Additive desktop audio-owner continuation. This is not a claim
    /// that the original .ssn serializer persisted OpenAL channel state.</summary>
    public ScenerySoundContinuation? SceneryAudio {get;set;}
    /// <summary>Additive per-physical-car SoundScript/voice continuation.
    /// The shared carrier is separate from scenery owners and admission.</summary>
    public ScenerySoundContinuation? VehicleAudio {get;set;}
    public List<SnapshotJunction> Junctions { get; set; } = new();
    public List<SnapshotTurntable> Turntables { get; set; } = new();
    public List<SnapshotCrossing> Crossings { get; set; } = new();
    public List<SnapshotPortal> Portals { get; set; } = new();
    /// <summary>M2.1 typed continuation document (schema
    /// <c>trainzlab-continuation/1</c>): typed rule/thread continuations, typed
    /// pending events and the interpreter-frame replacement schema. Additive and
    /// optional: legacy documents lack it and restore through the opaque
    /// <see cref="VmStatics"/> path unchanged. When present it must validate
    /// against <see cref="SimClock"/> and its <see cref="PendingEvents"/> mirror
    /// before the detached candidate commits anything.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public SnapshotContinuationDocument83? Continuations83 { get; set; }
    /// <summary>M6 stage-2 additive compiled-save v2 block (schema trainzlab-session/2 /
    /// nested trainzlab-continuation/2). Null in every v1 document and whenever
    /// TRAINZLAB_COMPILED_SAVE2 is OFF; v1 readers ignore the additive field and keep the
    /// opaque VmStatics + Continuations83 path unchanged.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public CompiledGameplaySaveDocument83? ContinuationsV2 { get; set; }
    public List<SnapshotEvent> PendingEvents { get; set; } = new();
    public List<string> Warnings { get; set; } = new();

    public static readonly JsonSerializerOptions Json = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };
}

/// <summary>Durable source reference index over the registered map export:
/// curve_geometry.json paths (raw handle -> track.bin vertex path) mapped to
/// the live union network's edges. Resolution is by authored handle and
/// path segment; the generated edge index is recomputed every time.</summary>
public sealed class SourceRefIndex
{
    private readonly TrackNetwork _network;
    private readonly Dictionary<(uint Handle,int PathIndex),(int Edge,bool Forward)> _segments = new();
    private readonly Dictionary<int, List<(uint Handle, int PathIndex,
        bool EdgeForward)>> _refs = new();
    private readonly Dictionary<uint, int[]> _paths = new();

    public int Handles => _paths.Count;
    public int ReferencedEdges => _refs.Count;
    internal bool TrySourceSegment(uint handle,int pathIndex,out int edge,out bool forward)
    {
        if(_segments.TryGetValue((handle,pathIndex),out var segment))
        {edge=segment.Edge;forward=segment.Forward;return true;}
        edge=-1;forward=false;return false;
    }

    public SourceRefIndex(SceneAssets assets, TrackNetwork network)
        :this(assets,network,false){}

    /// <summary>The native vehicle pose adapter consumes only class0 rails.
    /// Its private temporary index need not allocate road/fence/wire reverse
    /// maps which are discarded immediately. Default durable snapshot indexing
    /// still binds and validates every original typed class unchanged.</summary>
    internal SourceRefIndex(SceneAssets assets,TrackNetwork network,bool railOnly922)
    {
        _network = network;
        string path = Path.Combine(assets.AssetsDir, "maps", assets.MapId,
            "curve_geometry.json");
        bool editorSource93=false;
#if TRAINZLAB_SURVEYOR_90S1
        editorSource93=assets.SurveyorTrainRouteBytes93 is not null;
#endif
        // The route loader already decoded this exact immutable path ledger.
        // Only reuse it for the internal rail pose index; durable snapshot readers
        // keep the original external source admission rules and ordering.
        bool useLoadedPaths = railOnly922 && assets.NativeSplineIdentities && assets.SourceLinkPaths.Count > 0;
        using JsonDocument? doc = !editorSource93 && !useLoadedPaths && assets.NativeCompletion93 is null && File.Exists(path)
            ? JsonDocument.Parse(File.ReadAllText(path)) : null;
        IEnumerable<KeyValuePair<uint,int[]>> actualPaths93;
        if(assets.NativeCompletion93 is not null)
            actualPaths93=NativeCompletionBindings93.Require(assets).SourceLinkPaths.Select(p=>new KeyValuePair<uint,int[]>(p.Key,(int[])p.Value.Clone()));
        else if(editorSource93 || useLoadedPaths)
            actualPaths93=assets.SourceLinkPaths.Select(p=>new KeyValuePair<uint,int[]>(p.Key,(int[])p.Value.Clone()));
        else
        {
            if(doc is null||!doc.RootElement.TryGetProperty("paths",out JsonElement paths))return;
            actualPaths93=paths.EnumerateObject().Where(p=>uint.TryParse(p.Name,out _)).Select(p=>new KeyValuePair<uint,int[]>(uint.Parse(p.Name),p.Value.EnumerateArray().Select(v=>v.GetInt32()).ToArray()));
        }
        var records=assets.LinkHandles.ToDictionary(row=>row.Handle);
        var sources=new Dictionary<byte,(TrackData Data,List<SplineStyleRun> Styles)>();
        sources[0]=(assets.Track,assets.TrackStyles);
        if(!railOnly922&&assets.Roads is {} roads)sources[1]=(roads,assets.RoadStyles);
        if(!railOnly922&&assets.Fences is {} fences)sources[2]=(fences,assets.FenceStyles);
        if(!railOnly922&&assets.Wires is {} wires)sources[3]=(wires,assets.WireStyles);
        if(!railOnly922&&assets.Trees is {} trees)sources[4]=(trees,assets.TreeStyles);
        var pairs=new Dictionary<byte,Dictionary<(int,int),int>>();
        var styleAt=new Dictionary<byte,string?[]>();
        foreach(var (cls,source) in sources)
        {
            var sourcePairs=new Dictionary<(int,int),int>();
            for(int e=0;e<source.Data.EdgeCount;e++)
            {
                int a=(int)source.Data.Edges[2*e],b=(int)source.Data.Edges[2*e+1];
                if(!sourcePairs.TryAdd((Math.Min(a,b),Math.Max(a,b)),e))
                    throw new InvalidDataException("Duplicate typed source edge.");
            }
            pairs[cls]=sourcePairs;var styles=new string?[source.Data.VertexCount];
            foreach(var run in source.Styles)
                Array.Fill(styles,run.Kuid,run.VertexStart,run.VertexCount);
            styleAt[cls]=styles;
        }
        foreach (var actualPath93 in actualPaths93)
        {
            uint handle=actualPath93.Key;
            if(railOnly922&&records.TryGetValue(handle,out var typed)&&typed.Class!="rail")continue;
            int[] verts = actualPath93.Value;
            _paths[handle] = verts;
            if(!records.TryGetValue(handle,out var record))
                throw new InvalidDataException($"Source path {handle} has no authored identity.");
            byte cls=record.Class switch {"rail"=>0,"road"=>1,"fence"=>2,"wire"=>3,"trees"=>4,_=>byte.MaxValue};
            // Other authored spline classes have no simulation union owner.
            // Retain their path identity but never reinterpret its vertex numbers.
            if(!sources.TryGetValue(cls,out var source))continue;
            var data=source.Data;
            if(verts.Length<2||verts.Any(v=>v<0||v>=data.VertexCount)||
                verts.Any(v=>styleAt[cls][v]!=record.Kuid))
                throw new InvalidDataException($"Source path {handle} changed typed vertex/style identity.");
            Vector3 endpointA=new(record.A[0],record.A[1],record.A[2]);
            Vector3 endpointB=new(record.B[0],record.B[1],record.B[2]);
            bool ordered=(data.Vertex(verts[0])-endpointA).Length<.01f&&
                (data.Vertex(verts[^1])-endpointB).Length<.01f;
            bool reversed=(data.Vertex(verts[0])-endpointB).Length<.01f&&
                (data.Vertex(verts[^1])-endpointA).Length<.01f;
            if(!ordered&&!reversed)
                throw new InvalidDataException($"Source path {handle} changed authored endpoints.");
            for (int i = 0; i + 1 < verts.Length; i++)
            {
                int a=verts[i],b=verts[i+1];
                if(a==b||(data.Vertex(a)-data.Vertex(b)).LengthSquared<1e-8f)continue;
                (int, int) key = (Math.Min(a, b), Math.Max(a, b));
                if(!pairs[cls].TryGetValue(key,out int sourceEdge))
                    throw new InvalidDataException($"Source path {handle} segment {i} has no typed edge.");
                if(!network.TrySourceUnionEdge(cls,sourceEdge,out int edge))continue;
                TrackNetwork.EdgeInfo info = network.Edge(edge);
                if(info.Class!=cls)
                    throw new InvalidDataException($"Source path {handle} changed union class.");
                // The union constructor preserves each source edge's stored
                // endpoint order, including its class-specific spatial weld.
                bool edgeForward=(int)data.Edges[2*sourceEdge]==a;
                Vector3 unionA=network.Vertex(edgeForward?info.A:info.B);
                Vector3 unionB=network.Vertex(edgeForward?info.B:info.A);
                // The class-specific union weld rounds each axis to .05 m;
                // .09 m bounds the .05*sqrt(3) diagonal of one cell.
                if((unionA-data.Vertex(a)).Length>.09f||(unionB-data.Vertex(b)).Length>.09f)
                    throw new InvalidDataException($"Source path {handle} changed typed union endpoints.");
                _segments.Add((handle,i),(edge,edgeForward));
                if (!_refs.TryGetValue(edge, out var list))
                    _refs[edge] = list = new List<(uint, int, bool)>();
                list.Add((handle, i, edgeForward));
            }
        }
    }

    public bool TryCapture(int edge, float s, out SnapshotPoseRef reference)
    {
        reference = new SnapshotPoseRef();
        if (!_refs.TryGetValue(edge, out var list) || list.Count == 0||
            !float.IsFinite(s)||s<0||s>_network.Edge(edge).Length+.001f)
            return false;
        (uint handle, int pathIndex, bool edgeForward) = list[0];
        float length = _network.Edge(edge).Length;
        float offset = edgeForward ? s : length - s;
        reference = new SnapshotPoseRef
        {
            Handle = handle,
            PathIndex = pathIndex,
            OffsetM = offset,
            EdgeForward = edgeForward,
        };
        return true;
    }

    public bool TryCapturePose(TrackPose pose, out SnapshotPoseRef reference)
    {
        bool ok = TryCapture(pose.Edge, pose.S, out reference);
        if (ok)
            reference.World = ToArray(_network.PositionAt(pose));
        return ok;
    }

    /// <summary>Capture the actual source handle owned by a native vehicle.
    /// Canonical drawn edges can belong to several authored handles; choosing
    /// the first reverse-map alias would change the saved track identity.</summary>
    public bool TryCapturePose(TrackPose pose,uint sourceHandle,out SnapshotPoseRef reference)
    {
        reference=new();
        if(!_refs.TryGetValue(pose.Edge,out var rows))return false;
        var matches=rows.Where(r=>r.Handle==sourceHandle).ToArray();
        if(matches.Length!=1||!float.IsFinite(pose.S)||pose.S<0||pose.S>_network.Edge(pose.Edge).Length+.001f)return false;
        var row=matches[0];float length=_network.Edge(pose.Edge).Length;
        reference=new(){Handle=sourceHandle,PathIndex=row.PathIndex,EdgeForward=row.EdgeForward,
            OffsetM=row.EdgeForward?pose.S:length-pose.S,World=ToArray(_network.PositionAt(pose))};
        return true;
    }

    public bool TryCaptureVehiclePose(TrainVehicle vehicle,out SnapshotPoseRef reference)
        =>vehicle.SourceGeometry is {Coordinate.Edge:>=0} geometry
            ?TryCapturePose(vehicle.Pose,checked((uint)geometry.Coordinate.Edge),out reference)
            :TryCapturePose(vehicle.Pose,out reference);

    public bool TryResolve(SnapshotPoseRef reference, out TrackPose pose,
        out string error)
    {
        pose = default;
        error = "";
        if (!_paths.TryGetValue(reference.Handle, out int[]? verts))
        {
            error = $"source handle {reference.Handle} has no decoded path";
            return false;
        }
        if (reference.PathIndex < 0 || reference.PathIndex >= verts.Length - 1)
        {
            error = $"source handle {reference.Handle} path index " +
                $"{reference.PathIndex} out of range";
            return false;
        }
        if (!_segments.TryGetValue((reference.Handle,reference.PathIndex),out var segment))
        {
            error = $"source handle {reference.Handle} segment " +
                $"{reference.PathIndex} does not bind a live edge";
            return false;
        }
        int edge=segment.Edge;
        TrackNetwork.EdgeInfo info = _network.Edge(edge);
        float length = info.Length;
        if(reference.EdgeForward!=segment.Forward)
        {
            error=$"source handle {reference.Handle} changed segment orientation";
            return false;
        }
        if(!float.IsFinite(reference.OffsetM)||reference.OffsetM<0||reference.OffsetM>length+.001f)
        {
            error=$"source handle {reference.Handle} has invalid segment offset";
            return false;
        }
        float offset = Math.Clamp(reference.OffsetM, 0f, length);
        pose = new TrackPose
        {
            Edge = edge,
            S = reference.EdgeForward ? offset : length - offset,
            Dir = 1,
        };
        return true;
    }

    public static float[] ToArray(Vector3 v) => new[] { v.X, v.Y, v.Z };
}

public static class SnapshotIdentityBuilder
{
    /// <summary>Hash set that defines the snapshot identity contract. Only
    /// files that exist are listed; a missing file hashes to null.</summary>
    public static readonly string[] HashFiles =
    {
        "manifest.json",
        "track.bin",
        "consists.bin",
        "curve_geometry.json",
        "link_handles.json",
        "source_session.json",
        "special_records.json",
        "scenery_assembly.json",
        "crossing_data.json",
        "terrain.bin", "roads.bin", "other.bin", "trackside_scripts.json", "water.json",
    };

    public static SnapshotIdentity Capture(SceneAssets assets)
    {
        string mapDir = Path.Combine(assets.AssetsDir, "maps", assets.MapId);
        var identity = new SnapshotIdentity
        {
            MapId = assets.MapId,
            MapName = assets.MapName,
            AuthoredRouteSha256 = assets.AuthoredRoute?.Sha256,
            AuthoredTerrainSha256 = assets.AuthoredTerrain?.Sha256,
            PreparedRuntimeSceneSha256 = PreparedRuntimeScenes98.SceneDigest(assets.AssetsDir, assets.MapId),
        };
        string manifestPath = Path.Combine(mapDir, "manifest.json");
        if (File.Exists(manifestPath))
        {
            using JsonDocument doc = JsonDocument.Parse(
                File.ReadAllText(manifestPath));
            JsonElement root = doc.RootElement;
            if (root.TryGetProperty("sourceRoute", out JsonElement route))
            {
                if (route.TryGetProperty("kuid", out JsonElement kuid))
                    identity.RouteKuid = KuidText(kuid);
                if (route.TryGetProperty("revision", out JsonElement rev) &&
                    rev.TryGetInt32(out int revision))
                    identity.RouteRevision = revision;
            }
            if (root.TryGetProperty("sourceSession", out JsonElement session))
                identity.SessionKuid = KuidText(session);
        }
        foreach (string name in HashFiles)
        {
            if(assets.RouteQuickDrive115 is not null&&name=="source_session.json")continue;
            string file = Path.Combine(mapDir, name);
            identity.FileSha256[name] = File.Exists(file)
                ? Sha256(file) : null;
        }
        if(assets.AuthoredSession is {} selected)
        {
            identity.SessionKuid=selected.Kuid;
            if(!selected.UsesRouteExport)
            {
                foreach(string path in new[]{selected.PlacementPath,selected.InputsPath})
                    identity.FileSha256[Path.GetRelativePath(mapDir,path).Replace('\\','/')]=Sha256(path);
            }
        }
        if (assets.ClassicFreeDrive98 is { } local)
            identity.FileSha256[ClassicLocalFreeDrive98.FileName] = local.Sha256;
        if(assets.RouteQuickDrive115 is{}routeDefaults115)
        {routeDefaults115.Validate(assets);identity.RouteQuickDrive115=routeDefaults115;identity.SessionKuid=null;}
        Assembly assembly = typeof(SnapshotIdentityBuilder).Assembly;
        identity.EngineAssembly = assembly.GetName().Name ?? "TrainzLab";
        identity.EngineVersion = assembly.GetName().Version?.ToString() ?? "";
        return identity;
    }

    private static string KuidText(JsonElement e) => e.ValueKind switch
    {
        JsonValueKind.String => e.GetString() ?? "",
        JsonValueKind.Number => e.GetInt64().ToString(),
        _ => e.ToString(),
    };

    public static string Sha256(string path)
    {
        using FileStream stream = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(stream));
    }
}

public static class SnapshotStore
{
    public const string SchemaV1 = "trainzlab-session/1";
    public const int MaxSupportedFormat = 1;

    /// <summary>Atomic save: temp file + fsync, then replace; the replaced
    /// good save is kept as &lt;path&gt;.prev. A crash before the replace
    /// leaves the previous good save untouched and an ignorable .tmp.</summary>
    public static bool SaveAtomic(string path, SessionSnapshotDoc doc,
        out string error)
    {
        error = "";
        string? pending = null;
        try
        {
            string full = Path.GetFullPath(path);
            Directory.CreateDirectory(Path.GetDirectoryName(full)!);
            string json = JsonSerializer.Serialize(doc, SessionSnapshotDoc.Json);
            string temp = full + "." + Guid.NewGuid().ToString("N") + ".tmp";
            using (FileStream fs = new(temp, FileMode.CreateNew, FileAccess.Write,
                       FileShare.None))
            {
                pending = temp;
                byte[] bytes = System.Text.Encoding.UTF8.GetBytes(json);
                fs.Write(bytes, 0, bytes.Length);
                fs.Flush(true);
            }
            if (File.Exists(full))
                File.Replace(temp, full, full + ".prev", ignoreMetadataErrors: true);
            else
            {
                try { File.Move(temp, full); }
                catch (IOException) when (File.Exists(full))
                {
                    // Another first save committed while this writer was preparing.
                    File.Replace(temp, full, full + ".prev", ignoreMetadataErrors: true);
                }
            }
            pending = null;
            return true;
        }
        catch (Exception e)
        {
            error = $"snapshot save failed: {e.Message}";
            return false;
        }
        finally
        {
            if (pending is not null)
                try { File.Delete(pending); }
                catch (Exception cleanup) when (cleanup is IOException or UnauthorizedAccessException)
                {
                    DebugLog.Add(DebugSeverity.Warning,"session-save","Temporary save retained: "+cleanup.Message);
                }
        }
    }

    public static SessionSnapshotDoc? Load(string path, out string error)
    {
        error = "";
        try
        {
            // A reader keeps its opened snapshot while an atomic writer replaces the path.
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read,
                FileShare.Read | FileShare.Delete);
            using var reader = new StreamReader(stream);
            SessionSnapshotDoc? doc =
                JsonSerializer.Deserialize<SessionSnapshotDoc>(reader.ReadToEnd(),
                    SessionSnapshotDoc.Json);
            if (doc is null)
            {
                error = "snapshot is empty";
                return null;
            }
            if (doc.Schema != SchemaV1)
            {
                error = $"unsupported snapshot schema '{doc.Schema}' " +
                    "(fail closed)";
                return null;
            }
            if (doc.FormatVersion < 1 || doc.FormatVersion > MaxSupportedFormat)
            {
                error = $"unsupported snapshot format version " +
                    $"{doc.FormatVersion} (fail closed)";
                return null;
            }
            if (doc.Identity is null || doc.Identity.FileSha256 is null || doc.Ui is null || doc.Trains is null)
            {
                error = "snapshot is missing its identity, interface state or train roster";
                return null;
            }
            return doc;
        }
        catch (Exception e) when (e is FileNotFoundException or DirectoryNotFoundException)
        {
            error = $"snapshot not found: {path}";
            return null;
        }
        catch (JsonException e)
        {
            error = $"snapshot is not valid json: {e.Message}";
            return null;
        }
        catch (Exception e)
        {
            error = $"snapshot load failed: {e.Message}";
            return null;
        }
    }

    /// <summary>Identity validation against the freshly loaded map export.
    /// Map id, route kuid/revision, session kuid and source/graph hashes
    /// identify a restore. A declared scenery-only append may prove the exact
    /// predecessor manifest while keeping the other source checks in force.</summary>
    public static bool ValidateIdentity(SessionSnapshotDoc doc,
        SceneAssets assets, out string error) => ValidateIdentity(doc, assets, out error, out _);

    internal static bool ValidateIdentity(SessionSnapshotDoc doc, SceneAssets assets, out string error,
        out ClassicStaticScenerySaveCompatibility98.Proof? sceneryAppend)
    {
        error = "";
        sceneryAppend = null;
        ClassicStaticScenerySaveCompatibility98.Proof? acceptedSceneryAppend = null;
        SnapshotIdentity expected = SnapshotIdentityBuilder.Capture(assets);
        SnapshotIdentity got = doc.Identity;
        if (got.PreparedRuntimeSceneSha256 != expected.PreparedRuntimeSceneSha256)
        {
            error = "Snapshot prepared runtime scene fingerprint mismatch";
            return false;
        }
        if(got.RouteQuickDrive115!=expected.RouteQuickDrive115)
        {error="Snapshot route QuickDrive launch/default identity differs";return false;}
        if(got.AuthoredTerrainSha256 is {} terrain && !string.Equals(terrain,expected.AuthoredTerrainSha256,StringComparison.Ordinal))
        {
            error="Snapshot authored terrain fingerprint mismatch";
            return false;
        }
        if(got.AuthoredRouteSha256 is {} authored && !string.Equals(authored,expected.AuthoredRouteSha256,StringComparison.Ordinal))
        {
            error="Snapshot authored route fingerprint mismatch";
            return false;
        }
        if (!string.Equals(got.MapId, expected.MapId, StringComparison.Ordinal))
        {
            error = $"snapshot map '{got.MapId}' does not match loaded map " +
                $"'{expected.MapId}'";
            return false;
        }
        if (!string.Equals(got.RouteKuid, expected.RouteKuid,
                StringComparison.Ordinal))
        {
            error = $"snapshot route {got.RouteKuid} does not match " +
                $"{expected.RouteKuid}";
            return false;
        }
        if (got.RouteRevision != expected.RouteRevision)
        {
            error = $"snapshot route revision {got.RouteRevision} does not " +
                $"match {expected.RouteRevision}";
            return false;
        }
        if (!string.Equals(got.SessionKuid, expected.SessionKuid,
                StringComparison.Ordinal))
        {
            error = $"snapshot session {got.SessionKuid} does not match " +
                $"{expected.SessionKuid}";
            return false;
        }
        string? previousManifest = null, currentManifest = null;
        foreach ((string name, string? hash) in expected.FileSha256)
        {
            if (!got.FileSha256.TryGetValue(name, out string? stored))
            {
                error = $"snapshot has no hash for {name}";
                return false;
            }
            if (string.Equals(stored, hash, StringComparison.Ordinal)) continue;
            if (name == "manifest.json" && stored is not null && hash is not null)
            {
                previousManifest = stored;
                currentManifest = hash;
                continue;
            }
            error = $"snapshot {name} hash mismatch " +
                $"(saved {Short(stored)}, loaded {Short(hash)})";
            return false;
        }
        if (previousManifest is not null && (doc.UserSession93 is not null || doc.RoutePlaytest98 is not null ||
            !ClassicStaticScenerySaveCompatibility98.TryMatch(assets, got, expected, previousManifest, currentManifest,
                out acceptedSceneryAppend)))
        {
            error = $"snapshot manifest.json hash mismatch " +
                $"(saved {Short(previousManifest)}, loaded {Short(currentManifest)})";
            return false;
        }
        if (string.IsNullOrEmpty(doc.VmStatics))
        {
            sceneryAppend = acceptedSceneryAppend;
            return true;
        }
        try
        {
            using JsonDocument vm = JsonDocument.Parse(doc.VmStatics);
            if (vm.RootElement.ValueKind != JsonValueKind.Object)
            {
                error = "embedded vm statics is missing its object root";
                return false;
            }
            if (vm.RootElement.TryGetProperty("identity", out JsonElement identity))
            {
                if (identity.ValueKind != JsonValueKind.Object ||
                    identity.TryGetProperty("mapId",out JsonElement mapId) &&
                    (mapId.ValueKind != JsonValueKind.String || mapId.GetString() != expected.MapId))
                {
                    error = $"embedded vm statics identity does not match {expected.MapId}";
                    return false;
                }
            }
        }
        catch (JsonException e)
        {
            error = "embedded vm statics is not valid json: " + e.Message;
            return false;
        }
        sceneryAppend = acceptedSceneryAppend;
        return true;
    }

    private static string Short(string? hash) => hash is null
        ? "null" : hash.Length <= 12 ? hash : hash[..12] + "...";

    /// <summary>Isolated route/session/project slots: route id directory,
    /// session kuid subdirectory, numbered slot file.</summary>
    public static string SlotPath(string saveRoot, SnapshotIdentity identity,
        int slot)
    {
        string session = identity.RouteQuickDrive115 is not null?"route-quickdrive":string.IsNullOrEmpty(identity.SessionKuid)
            ? "sandbox" : Sanitize(identity.SessionKuid!);
        return Path.Combine(saveRoot, Sanitize(identity.MapId), session,
            $"slot-{slot:D2}.json");
    }

    private static string Sanitize(string value) =>
        new(value.Select(c => char.IsLetterOrDigit(c) || c is '-' or '_' or '.'
            ? c : '_').ToArray());
}
