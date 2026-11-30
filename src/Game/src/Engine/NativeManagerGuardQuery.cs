namespace TrainzLab.Engine;

/// <summary>The manager's guard query, decoded from native 0x56883c.
///
/// FUN_0057883c walks the manager's +0x1d0 member list and returns 1 as soon as any
/// member's EngineControls +0x164 byte is nonzero, else 0:
///
/// <code>
/// for each member: if (*(byte *)(*(int *)(member + 0x40c) + 0x164) != 0) return 1;
/// return 0;
/// </code>
///
/// The +0x164 byte is exactly the stop-request store the car owns
/// (<see cref="NativeVehicleStopRequest"/>), so the chain's per-member guard flag reads that
/// store and the manager guard query is "any member requested a stop". This is distinct from
/// the all-derailed loop in the main phase, which reads the vehicle vtable +0x164 virtual
/// (a byte at +0x9b0) and clears the grace/demand fields when every member is nonzero.</summary>
public static class NativeManagerGuardQuery
{
    /// <summary>The decoded query: true when any member's controls +0x164 stop-request byte
    /// is nonzero. Order and short-circuit match the native loop.</summary>
    public static bool Any(IReadOnlyList<NativeVehicleStopRequest> controls)
    {
        ArgumentNullException.ThrowIfNull(controls);
        for (int i = 0; i < controls.Count; i++)
            if (controls[i].Read() != 0)
                return true;
        return false;
    }
}
