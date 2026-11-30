namespace TrainzLab.Engine;

/// <summary>Signal-reference consumer at original 0x56d9b4. The iterator and
/// synchronous script message owners are services; object flags are reloaded
/// after notifications, as in the original. No registry pointer is persisted.</summary>
public static class NativeManagerSignals
{
    public enum Notification { ObjectPrimaryPassed, ManagerPrimaryPassed, ManagerSecondaryPassed, ObjectSecondaryPassed }

    public static void Consider(NativeManagerState state, uint identity, float distance,
        bool tip, Func<ulong> flags, Func<bool> facing,
        Func<uint> policy, Action<Notification> notify)
        => Consider(state, identity, distance, tip,
            (Flags: flags, Facing: facing, Policy: policy, Notify: notify),
            static scan => scan.Flags(), static scan => scan.Facing(),
            static scan => scan.Policy(), static (scan, kind) => scan.Notify(kind));

    internal static void Consider<T>(NativeManagerState state, uint identity, float distance,
        bool tip, T observation, Func<T, ulong> flags, Func<T, bool> facing,
        Func<T, uint> policy, Action<T, Notification> notify)
    {
        // 0x56d468 computes the selected direction locally: it starts as the tip and is
        // flipped when the manager's signed value at +0x1e8 is negative. That is the
        // manager's own state (SignedSpeed), not a service.
        uint selectedDirection = tip ? 1u : 0u;
        if (state.SignedSpeed < 0f) selectedDirection ^= 1u;
        // The near gate is local too: `30.0 <= d ? false : true`; the compare is false
        // for NaN, so an unordered distance counts as near.
        bool near = !(distance >= 30f);
        if (state.CurrentWord288 == 0 && selectedDirection != 0 && near && distance > 0f)
        {
            state.CurrentWord288 = 0;
            if ((flags(observation) & 0x1000) == 0 || !facing(observation)) return;
            if (policy(observation) == 0) state.CurrentWord288 = identity;
            if (state.CurrentWord290 == 0) state.CurrentWord290 = identity;
            return;
        }
        if (!(distance < 0f) || (flags(observation) & 0x1000) == 0) return;
        if (identity == state.PreviousWord28c)
        {
            notify(observation, Notification.ObjectPrimaryPassed);
            notify(observation, Notification.ManagerPrimaryPassed);
            state.PreviousWord28c = 0;
            if ((flags(observation) & 0x1000) == 0) return;
        }
        if (identity == state.PreviousWord294)
        {
            notify(observation, Notification.ManagerSecondaryPassed);
            notify(observation, Notification.ObjectSecondaryPassed);
            state.PreviousWord294 = 0;
        }
    }
}

/// <summary>Original 0x12128c after registry handle resolution. Distinct-node
/// boundary acquisition is supplied by its route owner, never a facing result.</summary>
public static class NativeTrackObjectFacing
{
    public readonly record struct Node(uint Start,uint End);
    public readonly record struct Boundary(IReadOnlyList<uint> Handles,IReadOnlyList<uint>? Members);

    /// <summary>0x5ff854 tests the start knot before the end knot for a common
    /// port. It uses all authored ports, independently of the selected branch.</summary>
    public static bool Matches(uint iteratorHandle,bool iteratorFound,uint objectHandle,
        bool objectFound,byte iteratorDirection,byte objectDirection,uint objectId,
        IReadOnlyDictionary<uint,Node> nodes,IReadOnlyDictionary<uint,Boundary> boundaries)
    {
        if(!iteratorFound||!objectFound)return false;
        if(iteratorHandle==objectHandle)return iteratorDirection==objectDirection;
        var node=nodes[iteratorHandle];
        uint common=uint.MaxValue;
        if(boundaries.TryGetValue(node.Start,out var start)&&start.Handles.Contains(objectHandle))common=node.Start;
        else if(boundaries.TryGetValue(node.End,out var end)&&end.Handles.Contains(objectHandle))common=node.End;
        return common!=uint.MaxValue&&boundaries.TryGetValue(common,out var boundary)&&boundary.Members is { } members&&members.Contains(objectId);
    }

    public static bool Matches(uint iteratorNode, uint objectNode, byte iteratorDirection,
        byte objectDirection, uint objectId, Func<IEnumerable<uint>?> boundaryMembers)
    {
        if (iteratorNode == 0 || objectNode == 0) return false;
        if (iteratorNode == objectNode) return iteratorDirection == objectDirection;
        var members = boundaryMembers();
        return members is not null && members.Contains(objectId);
    }
}
