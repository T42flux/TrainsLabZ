namespace TrainzLab.Engine;

/// <summary>The decoded derailed-coupler clearing from the first post callback
/// (native 0x557a14 -> helpers 0x53a714 / 0x55655c).
///
/// The pair clear (0x55655c) works on the two coupled motion owners:
///
///  * if peer == member's front (+0x488): member's front pointer becomes 0 and the end's
///    connected gate becomes 1; the symmetric side is cleared the same way for the peer;
///  * the ordering is member side first, then peer side, and the helper is called for the
///    front and rear end in that order;
///  * the admission predicate in the original is the world manager's permission owner at
///    world+0xbc0 plus the end's connected byte; supplied as a predicate so the owning
///    service decides it.
///
/// This owner performs one side of the clear; the caller applies it to the member and then
/// to the peer, exactly like the original's two calls.</summary>
public static class NativeCouplingClear
{
    /// <summary>Clear the end of <paramref name="member"/> that points at
    /// <paramref name="peer"/>. Returns 0 when they are not coupled, 1 for the front end and
    /// 2 for the rear end, matching the decoded endpoint order.</summary>
    public static int Apply(NativeMotionVehicle member, NativeMotionVehicle peer,
        Func<bool> admitted, Action clearFrontGate, Action clearRearGate)
    {
        ArgumentNullException.ThrowIfNull(member);
        ArgumentNullException.ThrowIfNull(peer);
        ArgumentNullException.ThrowIfNull(admitted);
        int end = 0;
        if (ReferenceEquals(member.Front, peer)) end = 1;
        else if (ReferenceEquals(member.Rear, peer)) end = 2;
        if (end == 0) return 0;
        if (admitted()) return 0;
        if (end == 1)
        {
            member.Front = null;
            clearFrontGate();
        }
        else
        {
            member.Rear = null;
            clearRearGate();
        }
        return end;
    }
}
