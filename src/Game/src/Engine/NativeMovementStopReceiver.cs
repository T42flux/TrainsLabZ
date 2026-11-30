namespace TrainzLab.Engine;

/// <summary>Original manager 0x568b70 publishes the same request byte to every
/// member's EngineControls +0x164. It does not immediately zero momentum or
/// set emergency brakes. Control-gate +0xc4 and shared speed +0x1e8 remain
/// supplied manager inputs; the force/physics update consumes the request.</summary>
public static class NativeMovementStopReceiver
{
    public static byte Request(float controlGate, float sharedSpeed, byte request)
    {
        // ARM MOVLT includes unordered comparisons; expressing the rejection
        // tests also preserves the original NaN behavior.
        if (controlGate >= .1875f || MathF.Abs(sharedSpeed) > .1f) return 0;
        return request;
    }

    public static void Apply(float controlGate, float sharedSpeed, byte request,
        IEnumerable<Action<byte>> memberControls)
    {
        byte value = Request(controlGate, sharedSpeed, request);
        foreach (var control in memberControls) control(value);
    }

    /// <summary>Original EngineControls reverser getter 0x896120. A stop
    /// request forces neutral (1); physical control orientation maps manager
    /// reverse/forward values (0/2). Null is an absent owning manager.</summary>
    public static int Reverser(int? managerReverser, bool controlDirection, byte stopRequest)
    {
        if (managerReverser is null || stopRequest != 0) return 1;
        return managerReverser switch
        {
            0 => controlDirection ? 2 : 0,
            2 => controlDirection ? 0 : 2,
            _ => 1,
        };
    }
}
