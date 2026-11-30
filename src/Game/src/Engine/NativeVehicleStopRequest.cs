namespace TrainzLab.Engine;

/// <summary>The member's EngineControls +0x164 stop-request byte.
///
/// Native manager 0x568b70 publishes one request byte to every member's EngineControls
/// +0x164; it does not zero momentum or force emergency braking (the force/physics update
/// consumes the request). The chain's per-vehicle StopRequestReceiver member is exactly the
/// receiver that stores that byte, and the VM's `vehicle.stop-request` read is the same
/// store - so it belongs to the car, not to a manager.
///
/// The gate that decides what byte is published is the decoded
/// <see cref="NativeMovementStopReceiver.Apply"/> (control-gate +0xc4 and shared speed
/// +0x1e8 require the request to survive; the original MOVLT admits unordered comparisons).
/// This store only owns the field and its receiver; it never computes the value.</summary>
public sealed class NativeVehicleStopRequest
{
    /// <summary>The +0x164 stop-request byte as last published to this car.</summary>
    public byte Value { get; private set; }

    /// <summary>The receiver 0x568b70 calls for this member: store the published byte.</summary>
    public Action<byte> Receiver => value => Value = value;

    /// <summary>Read the current store (the VM's `vehicle.stop-request` surface).</summary>
    public byte Read() => Value;
}
