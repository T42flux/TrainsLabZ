using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>Native asset +0x1120/+0x1124 independently own the two spans.</summary>
public readonly record struct NativeCouplerOffsets(float FrontMeters, float RearMeters);

/// <summary>0x53b4e4/0x53c6c8 endpoint-coordinate and point cache policy.
/// Projection is an owning service; terrain, invalid-point and actor/bogie
/// metadata are not inferred by this cache.</summary>
public sealed class NativeEndpointCache
{
    private NativeTrackCoordinate _frontCoordinate, _rearCoordinate;
    private Vector3 _frontPoint, _rearPoint;

    public Vector3 Get(bool front, NativeTrackCoordinate centre, NativeCouplerOffsets offsets,
        NativeMotionGeometryState state, INativeTrackRoute route,
        Func<NativeTrackCoordinate, Vector3> project)
    {
        uint coordinateMask = front ? 0x20u : 0x40u;
        uint pointMask = front ? 1u : 2u;
        if ((state.RefreshFlags & pointMask) == 0)
        {
            if ((state.RefreshFlags & coordinateMask) == 0)
            {
                float delta = front ? offsets.FrontMeters : -offsets.RearMeters;
                var coordinate = NativeTrackTraversal.Advance(route, centre, delta).Coordinate;
                if (front) _frontCoordinate = coordinate; else _rearCoordinate = coordinate;
                state.RefreshFlags |= coordinateMask;
            }
            var point = project(front ? _frontCoordinate : _rearCoordinate);
            if (front) _frontPoint = point; else _rearPoint = point;
            state.RefreshFlags |= pointMask;
        }
        return front ? _frontPoint : _rearPoint;
    }
}
