using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>Bind recovered body arithmetic to renderer axes. Contact production
/// remains the application's route and rail-surface owner; this does not assert
/// original handle/arc, suspension or force ownership.</summary>
public static class NativeVehicleRenderPlacement
{
    public static Vector3 ToNative(Vector3 render) => new(render.X, -render.Z, render.Y);
    public static Vector3 ToRender(Vector3 native) => new(native.X, native.Z, -native.Y);

    public static Matrix4 Rotation(Quaternion native)
        => Matrix4.CreateFromQuaternion(new Quaternion(native.X, native.Z, -native.Y, native.W));

    /// <summary>Contacts are supported track points, not offset mesh origins.
    /// Height is additional body height after that support, so live callers pass
    /// zero rather than adding the original .3 m rail-bed height a second time.
    /// The recovered span-height flag is explicit; live suspension inputs are
    /// not inferred from speed or enabled here.</summary>
    public static VehicleTrackGeometry.Frame Body(Vector3 contact0, Vector3 contact1,
        float offset0, float offset1, float height = 0, byte spanHeightFlag = 1)
    {
        if (!float.IsFinite(offset0) || !float.IsFinite(offset1) ||
            MathF.Abs(offset0-offset1)<.1f || !Finite(contact0) || !Finite(contact1) || !float.IsFinite(height))
            throw new ArgumentException("Body placement requires finite, distinct longitudinal contacts.");
        var a = new NativeVehicleTrackPoint(new NativeSectorPoint(0, ToNative(contact0)), 0);
        var b = new NativeVehicleTrackPoint(new NativeSectorPoint(0, ToNative(contact1)), 0);
        var centre = NativeBodyPlacement.Centre(a, b, offset0, offset1, height);
        var orientation = NativeBodyOrientation.FromBogiePoints(a, b, spanHeightFlag);
        return new(ToRender(centre.Coordinates.Position), Rotation(orientation)){NativeOrientation=orientation};
    }

    private static bool Finite(Vector3 v) => float.IsFinite(v.X) && float.IsFinite(v.Y) && float.IsFinite(v.Z);
}
