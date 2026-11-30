using OpenTK.Mathematics;

namespace TrainzLab.Engine;

// Original IDriver3cf55c single-finger roaming pan consumes TouchHandler18adcc
// normalized per-axis frame displacement and sends(-dx*500,+dy*500) to558fbc.
// The existing distance argument is retained for compatibility/valid-state checks;
// the original pan gain does not depend on dolly distance or stroke history.
internal static class MobileFreePan88
{
    internal static Vector3 Offset(Vector2 delta, Vector2 viewport, float distance,
        Vector3 right, Vector3 forward)
    {
        if (!float.IsFinite(delta.X) || !float.IsFinite(delta.Y) ||
            !float.IsFinite(viewport.X) || !float.IsFinite(viewport.Y) ||
            viewport.X <= 0 || viewport.Y <= 0 || !float.IsFinite(distance) || distance <= 0)
            return Vector3.Zero;
        return OffsetNormalized(new(delta.X/viewport.X,delta.Y/viewport.Y),right,forward);
    }

    internal static Vector3 OffsetNormalized(Vector2 fraction,Vector3 right,Vector3 forward)
    {
        if(!float.IsFinite(fraction.X)||!float.IsFinite(fraction.Y))return Vector3.Zero;
        right.Y = forward.Y = 0;
        if (right.LengthSquared < .000001f) return Vector3.Zero;
        right = Vector3.Normalize(right);
        forward = forward.LengthSquared < .000001f
            ? Vector3.Cross(Vector3.UnitY, right) : Vector3.Normalize(forward);
        // Native3cf8b4 has no dolly multiplier, history integral or half-screen clamp.
        return (-right * fraction.X + forward * fraction.Y) * 500f;
    }

}
