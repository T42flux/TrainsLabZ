using TrainzLab.Assets;

namespace TrainzLab.Engine;

public static partial class NativeSourceSplineGeometry
{
    internal static bool TrySurveyorTrainPose98(TrackNetwork network,NativeTrackCoordinate coordinate,out TrackPose pose)
    {
        pose=default;
        return Networks.TryGetValue(network,out var bound)&&bound.Poses is { } poses&&poses.TryResolve(coordinate,out pose);
    }

    internal static bool TryRegistrationPose93(SceneAssets assets,TrackNetwork network,NativeTrackCoordinate coordinate,out TrackPose pose)
    {
        if(!Networks.TryGetValue(network,out var bound)||!ReferenceEquals(bound.Assets,assets))throw new InvalidDataException("Native registration has no actual bound source pose map.");
        if (bound.Poses is null)
            throw new InvalidDataException("Native registration source has no bound rail pose reader.");
        return bound.Poses.TryResolve(coordinate,out pose);
    }
}
