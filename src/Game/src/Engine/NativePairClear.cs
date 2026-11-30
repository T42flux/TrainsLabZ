namespace TrainzLab.Engine;

/// <summary>The decoded pair clear (native 0x54655c), execution-verified on the captured
/// runtime.
///
/// The clear is atomic over the two coupled motion owners and follows the decoded order:
///
/// 1. determine the member's coupled end (front +0x488 / rear +0x4b8 that points at the
///    peer) and the peer's reciprocal end; the end byte r7 is the member-end byte, with the
///    peer's reciprocal-end byte as the fallback (hand-mismatch case);
/// 2. if the permission predicate blocks (world+0xbc0 owner active and unrestricted and not
///    the token, and r7 != 0) nothing changes;
/// 3. split(peer, member, token) (native 0x543518) - owner = peer, peer = member;
/// 4. the member's endpoint pointer becomes 0 and its end byte becomes 1;
/// 5. the peer's reciprocal endpoint pointer becomes 0 and its byte becomes 1;
/// 6. only when r7 != 0, a "Vehicle"/"Decoupled" message is posted (destination field 0,
///    raw delay 0 - the previous report's member+0x228 id claim was wrong);
/// 7. the manager step (native 0x563950) is an empty function.
///
/// The split service, the message sender and the permission owner are delegates so the
/// composition can fail before mutating when an owner is unbound.</summary>
public static class NativePairClear
{
    /// <summary>Apply the decoded pair clear. Returns 0 when the two are not coupled,
    /// 1 when the member's front end was cleared and 2 for its rear end.</summary>
    public static int Apply(NativeMotionVehicle member, NativeMotionVehicle peer,
        Func<byte> memberFrontByte, Func<byte> memberRearByte,
        Action<byte> writeMemberFront, Action<byte> writeMemberRear,
        Func<byte> peerFrontByte, Func<byte> peerRearByte,
        Action<byte> writePeerFront, Action<byte> writePeerRear,
        Func<byte> peerFront, Func<byte> peerRear,
        Func<byte,bool> permissionBlocked,
        Action split, Action decoupleMessage, Action managerHelper)
    {
        ArgumentNullException.ThrowIfNull(member);
        ArgumentNullException.ThrowIfNull(peer);
        ArgumentNullException.ThrowIfNull(permissionBlocked);
        ArgumentNullException.ThrowIfNull(split);
        ArgumentNullException.ThrowIfNull(decoupleMessage);
        ArgumentNullException.ThrowIfNull(managerHelper);
        int end = ReferenceEquals(member.Front,peer) ? 1
            : ReferenceEquals(member.Rear,peer) ? 2 : 0;
        if (end == 0) return 0;
        bool peerFrontReciprocal = ReferenceEquals(peer.Front,member);
        bool peerRearReciprocal = ReferenceEquals(peer.Rear,member);
        int peerEnd = peerFrontReciprocal ? 1 : peerRearReciprocal ? 2 : 0;
        byte r7 = end==1 ? memberFrontByte() : memberRearByte();
        if (r7==0 && peerEnd!=0) r7 = peerEnd==1 ? peerFrontByte() : peerRearByte();
        if (permissionBlocked(r7)) return 0;
        split();
        if (end==1) { member.Front=null; writeMemberFront(1); }
        else { member.Rear=null; writeMemberRear(1); }
        if (peerEnd==1) { peer.Front=null; writePeerFront(1); }
        else if (peerEnd==2) { peer.Rear=null; writePeerRear(1); }
        if (r7!=0) decoupleMessage();
        managerHelper();
        return end;
    }
}
