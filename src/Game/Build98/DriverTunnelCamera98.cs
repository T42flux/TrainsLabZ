using OpenTK.Mathematics;
#if TRAINZLAB_SURVEYOR_90S1
using TrainzLab.Engine.Surveyor.Native;
#endif

namespace TrainzLab.Engine;

internal static class NativeDriverTunnelCamera98
{
    internal static readonly Vector3 DefaultOffset = new(0, 0, 5);
    private const float PointerRadians = -.001f;

    // ANG1 0x51d9dc uses the live engine frame clock and the last positive
    // FirstPost sample. Any still-bound stretch can carry the three-second tail.
    internal static bool Recent(bool bound, float now, float last) => bound && now < last + 3f;

    internal static Vector2 Drag(Vector2 angles, float dx, float dy) =>
        float.IsFinite(dx) && float.IsFinite(dy) ? angles + new Vector2(dx, dy) * PointerRadians : angles;

    internal static (Vector3 Eye, Vector3 Forward, Vector3 Up) Pose(Vector3 origin, Quaternion body,
        Vector3 typeOffset, Vector2 angles)
    {
        var eye = origin + NativeVehicleRenderPlacement.ToRender(NativeActorFrameRotation.Rotate(body, typeOffset));
        float pitch = Math.Clamp(angles.Y, -MathF.PI / 2, MathF.PI / 2) - MathF.PI / 2;
        // ANG1 0x552218 and Euler matrix producer 0xb02f9c. Local Z, Y, X
        // compose before the selected member's published body orientation.
        var local = NativeBodyOrientation.Multiply(
            Quaternion.FromAxisAngle(Vector3.UnitZ, angles.X), Quaternion.FromAxisAngle(Vector3.UnitY, MathF.PI));
        local = NativeBodyOrientation.Multiply(local, Quaternion.FromAxisAngle(Vector3.UnitX, pitch));
        var orientation = NativeBodyOrientation.Multiply(body, local);
        return (eye, Direction(-Vector3.UnitZ), Direction(Vector3.UnitY));

        Vector3 Direction(Vector3 axis) => Vector3.Normalize(NativeVehicleRenderPlacement.ToRender(
            NativeActorFrameRotation.Rotate(orientation, axis)));
    }

#if TRAINZLAB_SURVEYOR_90S1
    internal static Vector3 ReadOffset(SurveyorNativeConfigField? field)
    {
        if (field is not { Kind: 2, Value.Length: 12 }) return DefaultOffset;
        var bytes = field.Value.AsSpan();
        return new(System.Buffers.Binary.BinaryPrimitives.ReadSingleLittleEndian(bytes),
            System.Buffers.Binary.BinaryPrimitives.ReadSingleLittleEndian(bytes[4..]),
            System.Buffers.Binary.BinaryPrimitives.ReadSingleLittleEndian(bytes[8..]));
    }
#endif
}

public sealed partial class TrainSim
{
    internal (bool Positive, bool Recent) DriverTunnelState98(TrainVehicle car)
    {
        int edge = car.SourceGeometry?.Coordinate.Edge ?? -1;
        if (edge < 0 || _stretchGates is not { } gates || !gates.HasHandle((uint)edge)) return default;
        bool positive = gates.GateOf((uint)edge).Positive;
        float last = _flagPublications.TryGetValue(car, out var flags)
            ? BitConverter.Int32BitsToSingle(flags.ModeConstant) : 0f;
        return (positive, NativeDriverTunnelCamera98.Recent(true, (float)FrameTime.Seconds, last));
    }
}

public sealed partial class TrainzLabWindow
{
    private Vector2 _driverTunnelAngles98;

    private bool UpdateDriverAttachedView98(TrainVehicle selected, IReadOnlyList<TrainVehicle> members,
        Vector3 aim, bool lineside)
    {
        if (_camera is not { } camera || _sim is not { } world || _scene is not { } scene) return false;
        var tunnel = world.DriverTunnelState98(selected);
        // The live controller (0x3e6ed8) checks a positive stretch before the
        // Lineside spatial query. The public mode query has a different order.
        if (lineside && !tunnel.Positive && UpdateDriverLineside98(selected, members, aim)) return true;
        if (!(lineside && tunnel.Positive) && !tunnel.Recent) return false;
#if TRAINZLAB_SURVEYOR_90S1
        _linesideWinner98 = null;
#endif

        // Driver's gate reads TrainControls+0x124 through 0x5715c8, but the
        // oCameraAbove pose reads Current CarPosition's member at +0xf0.
        var current = SourceManagerCamera89(world.NativeManagerIdentityOf(selected)).Current.Vehicle;
        if (current is null) return false;

        Vector3 origin;
        Quaternion orientation;
        if (scene.TryVehicleBodyFrame(current.SourceConsistIndex, current.SourceVehicleIndex, out var frame) &&
            frame.NativeOrientation is { } renderOrientation)
        {
            origin = frame.Position;
            orientation = renderOrientation;
        }
        else if (world.TryGetNativeOffTrack(current, out var actor))
        {
            origin = NativeNormalReadback.RenderPosition(new(actor.Sector, actor.ActorPosition));
            orientation = actor.ActorOrientation;
        }
        else if (current.SourceGeometry is { } source && source.Coordinate.Edge >= 0 && world.AuthoredGeometry is { } geometry)
        {
            var body = geometry.Geometry.EnsureBody(source);
            origin = NativeNormalReadback.RenderPosition(body.Centre.Coordinates);
            orientation = body.Orientation;
        }
        else return false;

        _driverTunnelAngles98.Y = Math.Clamp(_driverTunnelAngles98.Y, -MathF.PI / 2, MathF.PI / 2);
        var pose = NativeDriverTunnelCamera98.Pose(origin, orientation, current.Spec.TunnelCameraOffset98, _driverTunnelAngles98);
        camera.SetSourceTunnelPose98(pose.Eye, pose.Forward, pose.Up);
        return true;
    }
}
