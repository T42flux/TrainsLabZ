using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>Renderer adapter (P1-visual): bind the native body attitude to the *drawn*
/// rail path.
///
/// The installed native world advances its own authored handle/arc domain. That domain is
/// not the application's tessellated track.bin mesh: on part of the Outback curve the two
/// disagree laterally by up to ~1.43 m and in tangent by a couple of degrees (recorded in
/// the native-visual evidence). Publishing the authored body point/orientation verbatim
/// therefore drew the actors beside the rails; this adapter keeps the native result as the
/// source of truth for *along-track progress* and *attitude*, but expresses the transform in
/// the frame of the rails the application actually draws:
///
/// * position comes from the readback's projection of the native body centre onto the
///   rendered rail path (<see cref="NativeNormalReadback"/> records the projection error),
/// * orientation is the rendered rail body frame (the same
///   <see cref="VehicleTrackGeometry"/> producer the accepted fitted path uses) carrying the
///   native body's attitude deviation from its own rail frame, so native pitch/roll
///   (suspension/body inputs) still apply while yaw/grade come from the drawn rail,
/// * bogies/wheels are positioned and oriented from the same rendered rail frames.
///
/// Nothing here writes native state; the native coordinate/body/bogie frames stay recorded
/// separately. All maths is in the native authored axis convention (x, y, z) =
/// renderer (x, -z, y); <see cref="NativeVehicleRenderPlacement.Rotation"/> is the one
/// world-axis conversion.</summary>
public static class NativeVisualPlacement
{
    /// <summary>Attitude deviation above which the native body is treated as corrupt rather
    /// than applied as a suspension/body-input offset (a wild orientation must suspend the
    /// readback, not draw a broken actor).</summary>
    public const float MaximumAttitudeDeviationDegrees = 60f;

    /// <summary>The native body attitude relative to the native rail span frame, as an
    /// angle in degrees. Zero means the native body is exactly its native track frame.</summary>
    public static float AttitudeDeviationDegrees(Quaternion nativeRail, Quaternion nativeBody)
    {
        Quaternion delta = NativeBogieOrientation.Relative(nativeRail, nativeBody, false);
        float norm = MathF.Sqrt(delta.X * delta.X + delta.Y * delta.Y +
            delta.Z * delta.Z + delta.W * delta.W);
        if (!(norm > 0f) || !float.IsFinite(norm))
            throw new InvalidDataException("The native body attitude is not finite.");
        float w = MathF.Abs(delta.W / norm);
        return MathHelper.RadiansToDegrees(2f * MathF.Acos(Math.Clamp(w, -1f, 1f)));
    }

    /// <summary>Compose the drawn-rail body frame (native axes) with the native body's
    /// attitude deviation from the native rail span frame. The deviation is applied in the
    /// body's local frame after the rail frame, exactly like
    /// <see cref="NativeBodyOrientation.Adjust"/> applies the body-input Euler offsets.</summary>
    public static Quaternion Compose(Quaternion railFrameNative, Quaternion nativeRail,
        Quaternion nativeBody, out float attitudeDegrees)
    {
        if (!Finite(railFrameNative) || !Finite(nativeRail) || !Finite(nativeBody))
            throw new InvalidDataException("The native visual placement inputs are not finite.");
        attitudeDegrees = AttitudeDeviationDegrees(nativeRail, nativeBody);
        if (attitudeDegrees > MaximumAttitudeDeviationDegrees)
            throw new InvalidDataException(
                "The native body attitude deviates " + attitudeDegrees.ToString("F1") +
                " deg from its own rail frame; the readback will not draw it.");
        Quaternion delta = NativeBogieOrientation.Relative(nativeRail, nativeBody, false);
        return NativeBodyOrientation.Multiply(railFrameNative, delta);
    }

    /// <summary>The render-space nose of a native-axis orientation.</summary>
    public static Vector3 Nose(Quaternion nativeOrientation)
        => Vector3.TransformVector(Vector3.UnitZ,
            NativeVehicleRenderPlacement.Rotation(nativeOrientation));

    /// <summary>The native-axis rail body frame for a render-space nose/up pair, using the
    /// same look construction and axis conversion as the authored body pose. Used when a
    /// vehicle has no authored contacts and the fitted producer returns only a tangent
    /// frame.</summary>
    public static Quaternion RailFrame(Vector3 noseRender, Vector3 upRender)
        => NativeBodyOrientation.Look(-NativeVehicleRenderPlacement.ToNative(noseRender),
            NativeVehicleRenderPlacement.ToNative(upRender));

    /// <summary>Which way the native body faces along the rendered rail tangent: +1 when
    /// the native nose points along <paramref name="railTangent"/>, -1 when it points the
    /// other way. The sign is the mesh/nose convention the fitted renderer uses, taken from
    /// the native body (never from the application pose's mutable <c>Dir</c>).</summary>
    public static int NoseSign(Quaternion nativeBody, Vector3 railTangent)
    {
        if (railTangent.LengthSquared < 1e-10f) return -1;
        return Vector3.Dot(Nose(nativeBody), railTangent) >= 0f ? 1 : -1;
    }

    private static bool Finite(Quaternion q)
        => float.IsFinite(q.X) && float.IsFinite(q.Y) && float.IsFinite(q.Z) &&
           float.IsFinite(q.W);
}
