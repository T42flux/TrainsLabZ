using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed class NativeMotionGeometryState
{
    public bool PlacementInvalid { get; set; }
    public uint RefreshFlags { get; set; }
    public double TotalRequestedDistance { get; set; }
    public double DistanceSinceRefresh { get; set; }
}

/// <summary>Scalar pose-move/gap-cache policy from 0x540898 and 0x53c9a8.
/// Track traversal and endpoint production remain explicit owning services.</summary>
public static class NativeMotionGeometry
{
    public const double MinimumMove = .001;

    internal static bool RequiresTraversal(NativeMotionGeometryState state, double delta)
        => !state.PlacementInvalid && Math.Abs(delta) > MinimumMove;

    public static bool Move(NativeMotionVehicle vehicle, NativeMotionGeometryState state,
        double delta, Func<float, bool> traverse)
    {
        if (!RequiresTraversal(state, delta))
            return true;
        state.RefreshFlags = 0;
        bool completed = traverse((float)delta);
        double distance = (double)MathF.Abs((float)delta);
        state.TotalRequestedDistance += distance;
        state.DistanceSinceRefresh += distance;
        if (!completed) return false; // The native failure/event owner is separate.
        if (vehicle.Front is { } front)
        {
            vehicle.FrontGapMeters -= delta;
            SetPeerGap(vehicle, front, vehicle.FrontGapMeters);
        }
        if (vehicle.Rear is { } rear)
        {
            vehicle.RearGapMeters = delta + vehicle.RearGapMeters;
            SetPeerGap(vehicle, rear, vehicle.RearGapMeters);
        }
        return true;
    }

    private static void SetPeerGap(NativeMotionVehicle owner, NativeMotionVehicle peer, double gap)
    {
        if (peer.Front == owner) peer.FrontGapMeters = gap;
        else if (peer.Rear == owner) peer.RearGapMeters = gap;
    }

    public static void RefreshGaps(NativeMotionVehicle vehicle,
        Func<NativeMotionVehicle, NativeMotionGeometryState> stateFor,
        Func<NativeMotionVehicle, NativeMotionVehicle, float> measure)
    {
        if (vehicle.MotionBlockerWord != 0) return;
        var state = stateFor(vehicle);
        if (vehicle.Front is { MotionBlockerWord: 0 } front && (state.RefreshFlags & 0x200) == 0)
        {
            float measured = measure(vehicle, front);
            double gap = (double)((float)vehicle.FrontGapMeters * .95f + measured * .05f);
            state.RefreshFlags |= 0x200;
            vehicle.FrontGapMeters = gap;
            SetPeerGap(vehicle, front, gap);
            stateFor(front).RefreshFlags |= front.Front == vehicle ? 0x200u : 0x400u;
        }
        if (vehicle.Rear is { MotionBlockerWord: 0 } rear && (state.RefreshFlags & 0x400) == 0)
        {
            float measured = measure(vehicle, rear);
            double gap = (double)((float)vehicle.RearGapMeters * .95f + measured * .05f);
            // Original rear branch also marks the owner's 0x200 bit.
            state.RefreshFlags |= 0x200;
            vehicle.RearGapMeters = gap;
            SetPeerGap(vehicle, rear, gap);
            stateFor(rear).RefreshFlags |= rear.Front == vehicle ? 0x200u : 0x400u;
        }
    }

    /// <summary>0x53c7e0: signed radial difference about the owner's centre,
    /// with height removed. It is neither arc gap nor endpoint-to-endpoint distance.</summary>
    public static float MeasureGap(Vector3 centre, Vector3 ownEndpoint, Vector3 peerEndpoint)
    {
        static float Distance(Vector3 a, Vector3 b)
        {
            float x = a.X - b.X, z = a.Z - b.Z;
            float squared = x * x + z * z;
            return squared == 0 ? 0 : squared * (1f / MathF.Sqrt(squared));
        }
        return Distance(peerEndpoint, centre) - Distance(ownEndpoint, centre);
    }
}
