using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>The window's binding of the decoded world camera service (world+0x20).
///
/// Exactly one path owns camera position/yaw/pitch/zoom: <see cref="NativeCameraService"/>.
/// The free-roam modes write it (and only it); every other camera mode publishes its
/// resulting render pose into it once per frame through <see cref="PublishCameraOwner"/>.
/// The separate map overlay retains the previous 3-D camera owner.
/// The native world's nearest-member selection (<c>DriverSpatial</c>) and any other reader
/// of the decoded world+0x20 owner consume <see cref="NativeDriverCameraOwner"/>, which is a
/// pure read of that service.
///
/// The camera mode strings stay the five original UI entries
/// (Cab interior / Chase / Lineside / Free roaming / Map); the decoded mode mapping is the
/// public World.CAMERA_* set. Move/Rotate are native orbit-controller sub-states;
/// Rotate keeps the ground pivot rather than locking the rendered eye.</summary>
public sealed partial class TrainzLabWindow
{
    private readonly NativeCameraService _cameraService = new();

    private int CameraModeOf(string mode) => mode switch
    {
        "Internal View" or "Cab interior view" => NativeCameraService.CAMERA_INTERNAL,
        "Lineside view" => NativeCameraService.CAMERA_TRACKING,
        "Free roaming view" => NativeCameraService.CAMERA_ROAMING,
        "Map view" => _cameraService.Mode,
        _ => NativeCameraService.CAMERA_EXTERNAL,
    };

    /// <summary>The single per-frame camera-state publication. Called after the mode
    /// update: a free-roam mode pushes the service's owned pose into the render camera
    /// (enforcing a locked position), every other mode publishes the render camera's
    /// resulting pose into the service. No other code writes the service between frames.</summary>
    private void PublishCameraOwner()
    {
        SourceMapObjectCameraAlive89();
        ValidateSourceVehicleCamera89();
        if (_camera is null) return;
        if (_driverCameraMode=="Map view")
        {
            PublishCameraChanges98();
            return;
        }
        if (_freeCameraMode != FreeCameraMode.Off)
        {
            _cameraService.EnforceLock();
            _cameraService.ApplyTo(_camera);
        }
        else
        {
            _cameraService.PublishMode(_camera, CameraModeOf(_driverCameraMode));
        }
        PublishCameraChanges98();
    }

    /// <summary>The previous non-free camera mode publication, kept as the one place the
    /// world+0x20 owner is read. It is now a read of the camera service, not a second
    /// camera-position producer.</summary>
    private NativeManagerProductionServices<TrainVehicle>.Camera? NativeDriverCameraOwner()
        => _cameraService.WorldSnapshot();

    /// <summary>Replace the render camera pose from a scenario/UI mode switch and keep the
    /// one owner in step when a free-roam mode currently owns the camera.</summary>
    private void TeleportCamera(Vector3 target, Vector3 offset)
    {
        if (_camera is null) return;
        _camera.TeleportTo(target, offset);
        AdoptFreeCameraPose();
        if (FreeCameraActive)
        {
            AdoptNativeRoamingPose(target);
            _continuousMap93?.AdoptWorldPose();
        }
    }

    /// <summary>Direct pose writes from the non-free camera modes are re-published by
    /// <see cref="PublishCameraOwner"/>; while a free mode owns the camera, adopt the
    /// written pose into the service so the next frame cannot silently revert it.</summary>
    private void AdoptFreeCameraPose()
    {
        if (_freeCameraMode != FreeCameraMode.Off && _camera is not null)
        {
            _cameraService.Adopt(_camera);
            AdoptNativeRoamingPose();
        }
    }

    private void ResetCameraService()
    {
        ClearSourceMapObjectCamera89();
        ResetSourceAuthoredCamera89();
        _driverTunnelAngles98 = Vector2.Zero;
        _camera?.ClearSourceTunnelPose98();
#if TRAINZLAB_SURVEYOR_90S1
        ResetDriverLineside98();
#endif
        _cameraService.UnlockPosition();
        _cameraService.UserSetCameraMode(NativeCameraService.CAMERA_EXTERNAL);
        _cameraService.SetCameraAngle(0f, -.5f, 1f);
        _cameraService.SetPosition(Vector3.Zero);
    }
}
