using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>Claude, 2 Dec 2026: which point the Driver listener's Doppler velocity follows, as the original camera
/// listener update 0x5512d8 chooses it (see <see cref="AudioEngine.SetListenerMotionAnchor98"/>):
/// Chase and the other external views follow their target (the followed vehicle, or a script camera's map object),
/// Cab follows the cab vehicle, Lineside (oCameraTracking) follows its eye, and the free-roaming cameras and the map
/// have no target, so their listener has no Doppler speed. The trains keep their own source Doppler in every view.</summary>
public sealed partial class TrainzLabWindow
{
    private (AudioEngine.ListenerMotionAnchor98 Kind, Vector3 Point, object? Identity) DopplerListenerAnchor98()
    {
        const AudioEngine.ListenerMotionAnchor98 eye = AudioEngine.ListenerMotionAnchor98.Eye;
        const AudioEngine.ListenerMotionAnchor98 target = AudioEngine.ListenerMotionAnchor98.Target;
        const AudioEngine.ListenerMotionAnchor98 none = AudioEngine.ListenerMotionAnchor98.Fixed;
        if (!ShellActive || _camera is null) return (eye, default, null);
        if (FreeCameraActive) return (none, default, null);
        string mode = _driverCameraMode;
        if (!_chaseMapTransition98 && (DriverMapVisible || mode == "Map view")) return (none, default, null);
        if (mode == "Lineside view") return (eye, default, null);
        if (mode is "Internal View" or "Cab interior view")
        {
            return ResolveDriverInteriorVehicle98(ActiveShellTrain()) is { } cab && TryDopplerVehiclePoint98(cab, out var seat)
                ? (target, seat, cab) : (eye, default, null);
        }
        // External views: a script camera bound to a map object follows that object.
        if (_cameraService.MapObjectTarget89 is not null)
        {
            if (_sourceMapCameraObject89 is GslRouteObject route) return (target, route.Position, route);
            if (_sourceMapCameraObject89 is GslSignalInfo signal) return (target, signal.Position, signal);
        }
        TrainVehicle? followed = SelectedNativeRouteCameraVehicle();
        if (followed is null && ActiveShellTrain() is { Vehicles.Count: > 0 } train)
            followed = train.Vehicles.FirstOrDefault(v => v.SourceKey == _activeSelectedVehicleKey)
                ?? train.Vehicles[Math.Clamp(train.FrontVehicleIndex, 0, train.Vehicles.Count - 1)];
        return followed is not null && TryDopplerVehiclePoint98(followed, out var point)
            ? (target, point, followed) : (eye, default, null);
    }

    /// <summary>The followed vehicle's displayed body origin (render space, the same space as the listener).</summary>
    private bool TryDopplerVehiclePoint98(TrainVehicle vehicle, out Vector3 point)
    {
        point = default;
        if (_scene is null || !_scene.TryVehicleBodyFrame(vehicle.SourceConsistIndex, vehicle.SourceVehicleIndex, out var frame))
            return false;
        point = frame.Position;
        return float.IsFinite(point.X) && float.IsFinite(point.Y) && float.IsFinite(point.Z);
    }
}
