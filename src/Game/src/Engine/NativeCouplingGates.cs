namespace TrainzLab.Engine;

/// <summary>The always-called sub-update of FirstPost (native 0x546a18).
///
/// For each coupled end of the member (front +0x488 then rear +0x4b8):
///
///  * if the peer points back at the member (reciprocal coupling), the member's end gate
///    (+0x49c/+0x4cc) is compared with the peer's gate for the matching end; when they
///    differ, BOTH become 1;
///  * when the coupling is not reciprocal, the decoded helper clears the pair (0x54655c),
///    but its admission reads the world permission owner (world+0xbc0) and the end gate -
///    an owner composition does not bind yet. Every one of the 134 captured couplings is
///    reciprocal (28 free ends), so that path is a named boundary instead of a guessed
///    admission: normal captured state never reaches it.</summary>
public static class NativeCouplingGates
{
    /// <summary>Synchronise one member's coupled ends. Returns the number of changes made.
    /// <paramref name="peerState"/> resolves a peer motion owner's physics state.</summary>
    public static int Sync(NativeMotionVehicle member, VehiclePhysicsState state,
        Func<NativeMotionVehicle,VehiclePhysicsState?> peerState)
    {
        ArgumentNullException.ThrowIfNull(member);
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(peerState);
        int changes = 0;
        changes += SyncEnd(member, state, member.Front, true, peerState);
        changes += SyncEnd(member, state, member.Rear, false, peerState);
        return changes;
    }

    private static int SyncEnd(NativeMotionVehicle member, VehiclePhysicsState state,
        NativeMotionVehicle? peer, bool front, Func<NativeMotionVehicle,VehiclePhysicsState?> peerState)
    {
        if (peer is null) return 0;
        if (peerState(peer) is not { } peerPhysics) return 0;
        bool peerPointsBack = ReferenceEquals(peer.Front, member) || ReferenceEquals(peer.Rear, member);
        if (peerPointsBack)
        {
            // Reciprocal: compare like-for-like end gates and set both to 1 when they differ.
            bool peerFront = ReferenceEquals(peer.Front, member);
            byte memberGate = front ? state.FrontPipeConnected : state.RearPipeConnected;
            byte peerGate = peerFront ? peerPhysics.FrontPipeConnected : peerPhysics.RearPipeConnected;
            if (memberGate == peerGate) return 0;
            if (front) state.FrontPipeConnected = 1;
            else state.RearPipeConnected = 1;
            if (peerFront) peerPhysics.FrontPipeConnected = 1;
            else peerPhysics.RearPipeConnected = 1;
            return 1;
        }
        // Non-reciprocal: the decoded atomic pair clear (0x54655c). Its permission owner,
        // split service and message sender are not assembled in composition yet, so each is
        // a named boundary; the permission predicate runs before any mutation.
        return ClearNonreciprocal(member,state,peer,peerPhysics);
    }
    private static int ClearNonreciprocal(NativeMotionVehicle member,VehiclePhysicsState state,
        NativeMotionVehicle peer,VehiclePhysicsState peerPhysics)
    {
        return NativePairClear.Apply(member, peer,
            () => state.FrontPipeConnected, () => state.RearPipeConnected,
            value => state.FrontPipeConnected = value, value => state.RearPipeConnected = value,
            () => peerPhysics.FrontPipeConnected, () => peerPhysics.RearPipeConnected,
            value => peerPhysics.FrontPipeConnected = value, value => peerPhysics.RearPipeConnected = value,
            () => peer.Front is null ? (byte)0 : peerPhysics.FrontPipeConnected,
            () => peer.Rear is null ? (byte)0 : peerPhysics.RearPipeConnected,
            _ => throw new NotSupportedException(
                "No producer bound for the world permission owner (world+0xbc0) used by the " +
                "decoded coupling pair clear (native 0x54655c)."),
            split: () => throw new NotSupportedException(
                "No producer bound for NativeManagerSplit.Services used by the decoded " +
                "coupling pair clear (native 0x543518)."),
            decoupleMessage: () => throw new NotSupportedException(
                "No producer bound for the per-member decouple message sender used by the " +
                "decoded coupling pair clear."),
            // The native manager step (0x563950) is an empty function; this is its effect.
            managerHelper: static () => { });
    }
}
