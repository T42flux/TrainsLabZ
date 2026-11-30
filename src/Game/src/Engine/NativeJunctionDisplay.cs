using TrainzLab.Assets;

namespace TrainzLab.Engine;

/// <summary>Original 0x5fb7b8/0x362e90/0x3660dc mapping from the authored
/// point byte to the lever's local arrow slot. Slots 0/2 are negative/positive
/// model X. They are independent of camera heading and fitted branch tangents.</summary>
public static class NativeJunctionDisplay
{
    private static int Flip(int code, bool flip) => flip && code is 0 or 2 ? 2 - code : code;

    /// <summary>0x5ee6f4: choose the saved link's nearest endpoint in its native
    /// length domain. A midpoint tie belongs to Start. No world-space search.</summary>
    public static bool TryResolveKnot(AuthoredRouteData route, uint handle, float distance,
        bool forward, float nativeLength, out uint knot)
    {
        knot = uint.MaxValue;
        if (!route.Links.TryGetValue(handle, out var link) || !float.IsFinite(distance) ||
            !float.IsFinite(nativeLength) || nativeLength < 0f) return false;
        float along = forward ? distance : nativeLength - distance;
        knot = nativeLength * .5f < along ? link.End : link.Start;
        return route.Knots.ContainsKey(knot);
    }

    public static bool TryCode(AuthoredRouteData route, uint knotId, uint leverHandle,
        bool leverForward, sbyte state, out int code)
    {
        code = 3;
        if (!route.Knots.TryGetValue(knotId, out var knot) ||
            knot.Handles.Count != 4 || knot.Groups.Count != 4 ||
            !route.Links.TryGetValue(leverHandle, out var lever)) return false;
        int[] ports = Enumerable.Range(0, 4).Where(i => knot.Handles[i] != uint.MaxValue).ToArray();
        int own = Array.FindIndex(knot.Handles.ToArray(), h => h == leverHandle);
        if (own < 0 || ports.Any(i => knot.Groups[i] > 1)) return false;
        int zero = ports.Count(i => knot.Groups[i] == 0), one = ports.Length - zero;
        byte target = one >= 2 ? (byte)1 : (byte)0;
        int count = target == 0 ? zero : one;
        if (count < 2 || count > 3 || state < 0 || state >= count) return false;

        int Convert(uint handle)
        {
            int slot = Array.FindIndex(knot.Handles.ToArray(), h => h == handle);
            if (slot < 0 || knot.Groups[slot] == target || !route.Links.TryGetValue(handle, out var link)) return 3;
            if (count == 3 && state == 1) return 1;
            int raw = state == 0 ? 0 : 2;
            return Flip(raw, link.Start == knotId);
        }

        code = Convert(leverHandle);
        if (code == 3)
        {
            // 0x5fad18's selected opposite-group neighbour. Normal turnouts
            // have one common stem; preserve the native ordered-port law.
            int[] opposite = ports.Where(i => knot.Groups[i] != knot.Groups[own]).ToArray();
            if (opposite.Length == 0) return false;
            uint otherHandle = knot.Handles[opposite[Math.Min(state, opposite.Length - 1)]];
            if (!route.Links.TryGetValue(otherHandle, out var other)) return false;
            bool oppositeOrientation = lever.Start == other.End || lever.End == other.Start;
            code = Flip(Convert(otherHandle), !oppositeOrientation);
        }
        code = Flip(code, !leverForward);
        return code is >= 0 and <= 2;
    }
}
