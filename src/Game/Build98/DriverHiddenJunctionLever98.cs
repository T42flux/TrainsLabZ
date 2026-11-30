using OpenTK.Mathematics;
using TrainzLab.Engine.Surveyor.SceneIntegration;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private JunctionOverlay.Arrow? DriverHiddenJunctionLeverAt98(Vector2 logicalPoint)
    {
        if (_camera is null || _junctionOverlay is null || _network is null || _sim is null || _ui is null ||
            DriverWorldPointerBlockedAt96(logicalPoint) || ContinuousMapUsesPlanarInput93)
            return null;
        int width = _shellReferenceSize?.X ?? ClientSize.X;
        int height = _shellReferenceSize?.Y ?? ClientSize.Y;
        if (width <= 0 || height <= 0) return null;
        Vector2 pixel = logicalPoint * MathF.Max(.1f, _ui.Scale);
        var ray = SurveyorWorldRay.FromCamera(_camera, pixel, Vector2.Zero, new(width, height));
        return _junctionOverlay.PickDriverLever98(_network, ray);
    }

    private JunctionOverlay.Arrow? RevealDriverJunctionAt98(JunctionOverlay overlay, Vector2 logicalPoint)
    {
        Vector2 pixel = logicalPoint * MathF.Max(.1f, _ui!.Scale);
        return DriverHiddenJunctionLeverAt98(logicalPoint) ??
            (overlay.TryRevealHit98(pixel, out var arrow) ? arrow : null);
    }

    internal static bool HitsDriverLeverBox98(Vector3 offset, Vector3 direction, Vector3 transverse, out float depth)
    {
        // MOJunction 0x363fa4 installs a local half-extent of three metres on every axis.
        // The picker broad phase uses the rotated world AABB. Its enclosing sphere enlarged
        // by 0x363b20 accepts every ray that has already reached that AABB.
        const float nativeHalfExtent = 3f;
        float horizontal = nativeHalfExtent * (MathF.Abs(transverse.X) + MathF.Abs(transverse.Z));
        Vector3 extent = new(horizontal, nativeHalfExtent, horizontal);
        depth = Vector3.Dot(offset, direction);
        return depth >= 0f && RayVehicleBox(-offset, direction, -extent, extent, out _);
    }
}

public sealed partial class JunctionOverlay
{
    internal Arrow? PickDriverLever98(TrackNetwork network, SurveyorWorldRay ray)
    {
        if (network.JunctionController is not { } owner) return null;
        int vertex = -1;
        float nearest = float.PositiveInfinity;
        foreach (var (candidate, lever) in _labelAtVertex)
        {
            if (lever.Hidden98 || !lever.SourceRecordId89.HasValue ||
                lever.TransverseAxis is not Vector3 axis)
                continue;
            var offset = lever.Position - ray.Origin;
            if (offset.LengthSquared > ShowDistance97f2 * ShowDistance97f2 ||
                !TrainzLabWindow.HitsDriverLeverBox98(offset, ray.Direction, axis, out float depth) || depth >= nearest)
                continue;
            nearest = depth;
            vertex = candidate;
        }
        return vertex >= 0 && owner.TryGetPointControl(vertex, out var point, out _)
            ? new Arrow { Vertex = vertex, Incoming = point.Incoming, Edge = -1, CycleLever98 = true } : null;
    }

}
