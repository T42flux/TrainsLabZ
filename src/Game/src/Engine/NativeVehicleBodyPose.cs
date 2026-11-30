using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public readonly record struct NativeVehicleBodyPoseResult(
    NativeVehicleTrackPoint Centre, Quaternion Orientation, float Grade);

/// <summary>Source route/point-cache to body-pose seam inside 0x540e30.
/// It does not publish actor/attached mesh services or acquire resources.</summary>
public static class NativeVehicleBodyPose
{
    public static NativeVehicleBodyPoseResult Sample(NativeTrackCoordinate coordinate,
        NativeVehicleTrackOffsets offsets, NativeMotionGeometryState geometry,
        NativeVehiclePointCache cache, INativeTrackRoute route,
        Func<NativeTrackCoordinate, NativeVehicleTrackPoint> project,
        float height, byte spanHeightFlag, float pitchRate, float speed,
        float rollRate, float lateral, Func<Vector3,Quaternion> euler)
    {
        var b0 = cache.Get(NativeVehiclePoint.Bogie0, coordinate, offsets, geometry, route, project);
        var b1 = cache.Get(NativeVehiclePoint.Bogie1, coordinate, offsets, geometry, route, project);
        var centre = NativeBodyPlacement.Centre(b0, b1, offsets.Bogie0, offsets.Bogie1, height);
        var orientation = NativeBodyOrientation.FromBogiePoints(b0, b1, spanHeightFlag);
        orientation = NativeBodyOrientation.Adjust(orientation, pitchRate, speed, rollRate, lateral, euler);
        var span = NativePortDirection.Difference(b0.Coordinates, b1.Coordinates);
        float square = span.Y * span.Y;
        square += span.X * span.X; square += span.Z * span.Z;
        if (square != 0)
        {
            float length = square * (1f / MathF.Sqrt(square));
            if (length > 0) span.Z /= length;
        }
        return new(centre, orientation, span.Z);
    }
}
