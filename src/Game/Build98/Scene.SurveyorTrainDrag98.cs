#if TRAINZLAB_SURVEYOR_90S1
using OpenTK.Mathematics;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

public sealed partial class Scene
{
    internal void PreviewSurveyorTrainDrag98(int consist, int first,
        IReadOnlyList<NativeTrackCoordinate> coordinates, NativeAuthoredTrackRoute route)
    {
        var network = _viewerSim?.Network ??
            throw new InvalidOperationException("The Surveyor train preview is unavailable.");
        var poses = new TrackPose[coordinates.Count];
        for (int i = 0; i < poses.Length; i++)
            if (!NativeSourceSplineGeometry.TrySurveyorTrainPose98(network, coordinates[i], out poses[i]))
                throw new InvalidOperationException("The train cannot move onto this rail's preview.");

        for (int i = 0; i < poses.Length; i++)
        {
            var pose = poses[i];
            var tangent = route.Tangent(coordinates[i]);
            float yaw = ConsistLayout.RenderYawDeg(MathHelper.RadiansToDegrees(MathF.Atan2(-tangent.X, -tangent.Y)));
            SetConsistVehiclePose(consist, first + i, network.PositionAt(pose), yaw,
                supportPose: pose, supportNetwork: network);
        }
    }
}
#endif
