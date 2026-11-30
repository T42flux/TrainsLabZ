namespace TrainzLab.Engine;

/// <summary>Shared storage for recovered manager fields. Component wrappers
/// alias these values so synchronous receivers and callbacks see current stores.
/// Object/area values remain component identities, not normal-save pointers.</summary>
public sealed class NativeManagerState
{
    public float TrainHandle { get; set; } // +a4
    public uint Reverser { get; set; } // +a8
    public uint DynamicMode { get; set; } // +ac
    public float AuxiliaryInput { get; set; } // +b0
    public uint EpSelector { get; set; } // +b4
    public uint EpPosition { get; set; } // +b8
    public uint AuxiliaryMode { get; set; } // +bc
    public uint TrainMode { get; set; } // +c0
    public float Demand { get; set; } // +c4
    public float Damping { get; set; } // +c8
    /// <summary>Shared control warning value read by Vehicle.GetEngineParam
    /// (534570) as "thrashing". Original569c30 initializes it to zero;
    /// clone56e0e8 retains that constructor value rather than copying it.</summary>
    public float Thrashing { get; set; } // +cc
    public byte Sanding { get; set; } // +d0; constructor569c30 = 0
    /// <summary>Optional PC application-input baseline; not a native field.</summary>
    public NativeDesktopControlInputs? DesktopInputs {get;set;}
    public uint Mode { get; set; } // +d8
    public float AuxiliaryTimestamp { get; set; } // +d4
    public byte Hold { get; set; } // +dc
    public float Scale { get; set; } // +e4
    /// <summary>Average of the counted members' loaded maximum speeds, +0xe0.
    /// Recomputed by 0x5792d0 at the tail of add and remove; 50.0 when nothing counts.</summary>
    public float AverageMemberValue { get; set; } // +e0
    public uint LimitingObject { get; set; } // +17c
    public float Limit { get; set; } // +180
    public float FloatingOffset { get; set; } // +184
    public byte FloatingEnabled { get; set; } // +188
    public float Timer { get; set; } // +15c
    /// <summary>Security-audio track demand accumulator (native +0x27c): |member+0xb0c| * dt
    /// is added by RequestTrackAudio (0x57e894) and mapped to the 5/7.5/15 bands.</summary>
    public double TrackAudioAccumulator { get; set; } // +27c
    // Durable playback consumer state. Voice handles themselves are reacquired.
    public int TrackAudioBucket { get; set; }
    public int TrackAudioRotation { get; set; }
    /// <summary>manager+0x158: the inline empty-manager age (0 for non-empty managers, which
    /// reset it before the main callback; the world tick ages it up to 0x11).</summary>
    public uint EmptyAge { get; set; } // +158
    public byte Frozen { get; set; } // +1f4
    public byte PostPending { get; set; } // +1f5
    public byte InitializationEnabled { get; set; } // +1c
    public uint Parameter { get; set; } // +18c
    public byte MemberFlag { get; set; } // +190
    public byte DitchFlag { get; set; } // +191
    public byte Highbeam { get; set; } = 1; // +192; constructor569c30 = 1
    public byte Pulse { get; set; } // +193
    public float PulseRemaining { get; set; } // +194
    public float Advisory { get; set; } // +1a0
    /// <summary>Original569c30 constructor and clone retain2; Train setter565038 clamps1..3.</summary>
    public uint TrainPriorityNumber { get; set; } = NativeTrainPriorityNumber.Default; // +280
    /// <summary>Original Train.ShowInConsistMenu563a48, byte+1b0. Original
    /// constructor569c30 writes1; oCoupling554474 gates actions on this byte.</summary>
    public byte ShowInConsistMenu {get;set;}=1;
    public uint ControlType { get; set; } // +1b4
    /// <summary>0x57033c's clock+2 deadline after a live script-owned Turnaround.
    /// Distinct from the +1c4 grace timer and from physical motion.</summary>
    public float TurnaroundDeadline { get; set; } // +1cc
    public byte ForceEnabled { get; set; } // +1c8
    public float GraceTimer { get; set; } // +1c4
    public byte GraceEnabled { get; set; } // +1c1
    public uint Policy { get; set; } // +1e0
    public float TrainLength { get; set; } // +1e4, shared query/membership cache
    public byte Stop { get; set; } // +1ec
    public byte Started { get; set; } // +1ed
    public int StationaryFrames { get; set; } // +1f0
    public float LastDemand { get; set; } // +1f8
    public float DemandDeadline { get; set; } // +1fc
    public byte BrakeLight { get; set; } // +200
    public float BrakeDeadline { get; set; } // +204
    public uint TargetObject { get; set; } // +21c (native object pointer; 0 = none in the port)
    public uint TargetArea { get; set; } // +224 (native area pointer; 0 = none in the port)
    /// <summary>+0x228: the target's minimum SPEED (native default 3.0), not a floor.</summary>
    public float TargetMinimumSpeed { get; set; } // +228
    /// <summary>+0x22c: the target's minimum DISTANCE (the reach test applies 2d+1 m).</summary>
    public float TargetMinimumDistance { get; set; } // +22c
    /// <summary>The target's absolute world pose (sector 0; the decoded delta uses sector
    /// differences only). Null when no target is present.</summary>
    public NativeSpatialPosition? TargetPose { get; set; }
    /// <summary>The retained target reference owner (+0x220 is a strong refcount reference).</summary>
    public object? TargetReference { get; set; }
    /// <summary>The decoded 0x610090 area bounds for a Track/area target (null = producer
    /// missing). The native +0x224 stores the TrackGraphLine pointer whose stretch list yields
    /// these bounds.</summary>
    public NativeCellBounds? TargetAreaBounds { get; set; }
    public double WeightedMass { get; set; } // +230
    public byte ExtraBrake { get; set; } // +238
    public uint CurrentWord288 { get; set; } // +288, selected policy-zero signal
    public uint PreviousWord28c { get; set; } // +28c
    public uint CurrentWord290 { get; set; } // +290, first selected signal regardless of policy
    public uint PreviousWord294 { get; set; } // +294
    public float UnforcedWord1d8 { get; set; } // +1d8
    public float UnforcedSpeed1dc { get; set; } // +1dc
    public float SignedSpeed { get; set; } // +1e8
    public double ExternalRate { get; set; } // +298
    public double ExternalRemaining { get; set; } // +2a0
    public float Clearance { get; set; } // +2c4
    public float BrakingSpan { get; set; } // +2c8
    public float SpeedFactor { get; set; } // +2cc
    /// <summary>Membership change serial, +0x20c. Written from the one shared
    /// counter that both 0x5759f8 remove and 0x56f668 add increment. Verified as a
    /// single global: both functions resolve their counter slot to the same address
    /// even though their pool literals and offsets differ, so two counters would be
    /// wrong.</summary>
    public int MembershipSerial { get; set; } // +20c
    /// <summary>manager+0x208: the class marker byte (captured 0x80; the decoded class
    /// thresholds (0,63,128,191) map groups 9/17/1 and the clone copies the parent marker).</summary>
    public byte ClassMarker { get; set; } = 0x80;
    /// <summary>Declared member count, +0x1d4. Only members whose specification
    /// frame byte +0x2cc is zero are counted, so this deliberately need not equal
    /// the ordered collection length.</summary>
    public int DeclaredMemberCount { get; set; } // +1d4
    /// <summary>Blocking-record store decoded from the original scanner setup
    /// (native 0x56d468). Within 30.0 m of a candidate whose +0x18 word carries the
    /// blocking bit 0x8000 and whose distance exceeds -2.0, the original records the
    /// blocking object per direction: front row +0xb6c (seen byte), +0xb70 (double
    /// distance) and +0xb78 (identity read from the object's +0x3a4), rear row
    /// +0xb6d/+0xb80/+0xb88. Direction is split by the +0x40c link's +0xc orientation
    /// byte, and an existing record is overwritten only when the new distance is
    /// smaller. These stores are consumed by the 0x53aa78 directional filter the port
    /// already models in NativeMovementLimits; they do not create signal limits.</summary>
    public byte FrontBlockSeen { get; set; } // +b6c
    public byte RearBlockSeen { get; set; } // +b6d
    public double FrontBlockDistance { get; set; } // +b70
    public double RearBlockDistance { get; set; } // +b80
    public uint FrontBlockObject { get; set; } // +b78
    public uint RearBlockObject { get; set; } // +b88
    /// <summary>Apply the original 0x56d468 blocking-record rule for one candidate:
    /// overwrite the direction's row only when no record exists yet or the candidate is
    /// closer, keeping the identity read from the object's +0x3a4. Never touches the
    /// other direction's row, mirroring the decoded branches.</summary>
    public void ApplyBlockingRecord(bool rear,double distance,uint objectIdentity)
    {
        if(rear)
        {
            if(RearBlockSeen==0||distance<RearBlockDistance)
            { RearBlockSeen=1; RearBlockDistance=distance; RearBlockObject=objectIdentity; }
        }
        else if(FrontBlockSeen==0||distance<FrontBlockDistance)
        { FrontBlockSeen=1; FrontBlockDistance=distance; FrontBlockObject=objectIdentity; }
    }
    private NativeManagerSpeedNotifications? speedEvents;
    public NativeManagerSpeedNotifications SpeedEvents => speedEvents ??= new(this);
}

/// <summary>Composed recovered owners sharing one state. This is a storage
/// graph, not an invented complete manager schedule or enabled gameplay mover.</summary>
public sealed class NativeManagerControlGraph
{
    public NativeManagerState State { get; }
    public NativeManagerControlAdmission Control { get; }
    public NativeManagerTimedNotifications Timed { get; }
    public NativeManagerMovementNotifications Movement { get; }
    public NativeManagerSpeedNotifications SpeedEvents { get; }
    public NativeManagerThresholds Thresholds { get; } = new();
    public NativeManagerBrakeDynamics Brakes { get; }
    public NativeManagerDemandProfile Profile { get; }
    public NativeManagerSpeedDemand Speed { get; }
    public NativeManagerPendingTarget Target { get; }
    public NativeManagerMemberControl Members { get; }
    public NativeTrainLengthCache Length { get; }
    public NativeEngineControlTick.Controls EngineControls { get; }
    public NativeManagerExternalDisplacement External { get; }
    public NativeManagerDriverPolicy.ManualBrakes Manual { get; }
    public NativeManagerControlGraph(NativeManagerState? state=null)
    {
        State=state??new();EngineControls=new(State);Control=new(State);Timed=new(State);Movement=new(State);
        SpeedEvents=State.SpeedEvents;
        Brakes=new(State);Speed=new(State);Profile=Speed.Profile;Target=new(State);
        Members=new(State);Length=new(State);External=new(State);Manual=new(State);
    }
}
