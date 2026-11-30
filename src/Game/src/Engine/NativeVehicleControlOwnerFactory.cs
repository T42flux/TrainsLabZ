namespace TrainzLab.Engine;

/// <summary>Constructs the per-vehicle control owner from the game's own owners.
///
/// The per-manager production chain needs one <see cref="NativeVehicleControlOwner"/> per
/// consist car. That owner is not a value: it must share the car's actual reservoir objects
/// (the same ones both physical peer transfers use), its actual atmosphere, and an engine
/// control tick whose impulse and effort owners are the car's actual force owners.
///
/// The game already builds exactly those owners per car: <see cref="PneumaticBrake"/> owns
/// the reservoirs, the atmosphere and the specification reader, and
/// <see cref="GameplayNativeForce"/> owns the DCC momentum and control effort. This factory
/// wires them together and refuses when an owner is absent - it never fabricates a control
/// owner for a car without air.
///
/// What it deliberately does not do: build the remaining per-vehicle chain members (the
/// channel publication is a plain construction; the receiver/flag members still need their
/// producers), and invent a tick services record - that comes from
/// <see cref="NativeEngineDccServices.Create"/> with the car's actual force spec.</summary>
public static class NativeVehicleControlOwnerFactory
{
    /// <summary>Build one car's control owner from its real air and force owners.</summary>
    public static NativeVehicleControlOwner Create(string id,PneumaticBrake? air,GameplayNativeForce force)
    {
        ArgumentException.ThrowIfNullOrEmpty(id);
        ArgumentNullException.ThrowIfNull(force);
        if(air is null)
            throw new InvalidOperationException(
                "Vehicle '"+id+"' has no air owner; a control owner with fabricated "+
                "reservoirs would diverge from the physical pipe transfers.");
        var tick=air.BindNativeControl(force);
        return new NativeVehicleControlOwner(id,air.NativeQuantities,air.NativeAtmosphere,tick,
            air.Specification);
    }

    /// <summary>Convenience for a live vehicle state: refuses a vehicle without an air
    /// owner the same way.</summary>
    public static NativeVehicleControlOwner Create(string id,VehiclePhysicsState vehicle)
    {
        ArgumentNullException.ThrowIfNull(vehicle);
        return Create(id,vehicle.Air,vehicle.NativeForce);
    }

    /// <summary>The channel publication member: a plain construction. Its reset/consumption
    /// lifecycle is the linked-cache behaviour the owner publishes into; no value is
    /// invented here.</summary>
    public static NativeVehicleChannelPublication CreateChannels()=>new();

    /// <summary>The stop-request store member (EngineControls +0x164). The published value
    /// comes from the decoded gate; the store itself only owns the car's field.</summary>
    public static NativeVehicleStopRequest CreateStopRequest()=>new();

    /// <summary>The audio-admission flag member (actor +0x8d0). The nearest-member audio
    /// selection skips nonzero flags; the store owns the car's byte and its receiver.</summary>
    public static NativeActorAudioAdmission CreateAudioAdmission()=>new();

    /// <summary>The two optional specification-mask owners (vehicle +0xbc0/+0xbc4). The
    /// decoded receiver calls each owner only when present; the captured cars have both
    /// absent, which the getters reproduce.</summary>
    public static NativeVehicleSpecificationMaskOwners CreateSpecificationMaskOwners()=>new();

    /// <summary>The member-flag store (vehicle +0xac0). The decoded receiver 0x51d7a0 is
    /// exactly a byte store at that offset; the manager's publication is the publisher.</summary>
    public static NativeVehicleMemberFlag CreateMemberFlag()=>new();

    /// <summary>The chain's per-member GuardFlag: decoded guard query 0x56883c reads each
    /// member's EngineControls +0x164 stop-request byte, which is this store.</summary>
    public static byte ReadGuardFlag(NativeVehicleStopRequest controls)
    {
        ArgumentNullException.ThrowIfNull(controls);
        return controls.Read();
    }

    /// <summary>The tick-services member, built from the car's actual owners: the same
    /// control owner the chain will alias, and the same force pipeline. The services record
    /// is the decoded DCC control tick surface (NativeEngineDccServices.Create), with every
    /// query/phase supplied by its owner - nothing is defaulted.</summary>
    public static NativeEngineControlTick.Services CreateTickServices(
        NativeVehicleControlOwner owner,GameplayNativeForce force,NativeDccForceSpec spec,
        Func<NativeEngineControlTick.Controls?> controls,Func<double> grade,
        Func<NativeDccGradeOwner> gradeOwner,Func<double> curve,Func<bool> disabled,
        Func<bool> bounded,Func<int,float> specification,Func<float> clock,
        Action<float>? brakeRequest=null)
    {
        ArgumentNullException.ThrowIfNull(owner);
        ArgumentNullException.ThrowIfNull(force);
        ArgumentNullException.ThrowIfNull(controls);
        ArgumentNullException.ThrowIfNull(spec);
        if(!ReferenceEquals(owner.Tick.Impulses,force.Pipeline.Motion)||
           !ReferenceEquals(owner.Tick.Effort,force.Effort))
            throw new InvalidOperationException(
                "Control owner '"+owner.Id+"' and its force owner do not share impulse "+
                "and effort ownership; the tick services would step another car's momentum.");
        return NativeEngineDccServices.Create(owner.Tick,force.Pipeline,spec,controls,grade,
            gradeOwner,curve,disabled,bounded,()=>0,()=>false,specification,clock,
            brakeRequest:brakeRequest);
    }
}
