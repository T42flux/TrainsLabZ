using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private bool ApplyAttachedTrainMouseDelta83(float dx,float dy)
    {
        if (ShellActive && !FreeCameraActive && !DriverMapVisible && !_chaseMapTransition98 &&
            _camera?.SourceTunnelForward98 is not null && _driverCameraMode is "Chase view" or "Lineside view")
        {
            _driverTunnelAngles98 = NativeDriverTunnelCamera98.Drag(_driverTunnelAngles98, dx, dy);
            return true;
        }
        if(!ShellActive||FreeCameraActive||_chaseMapTransition98||_driverCameraMode!="Chase view"||_camera is null||
            (ActiveShellTrain() is null&&SelectedNativeRouteCameraVehicle() is null&&_cameraService.MapObjectTarget89 is null))return false;
        _driverCameraOffset=NativeExternalCameraOrbit83.Drag(_driverCameraOffset,dx,dy,_camera.LookSensitivity);
        return true;
    }

    /// <summary>Desktop wheel binding for the vehicle-attached external camera.
    /// Call once before UpdateDriverCamera. The native external target's third
    /// angle member is an orbit distance, not the render camera's FOV multiplier.
    /// Native 0x551d4c uses a one-percent distance gain (minimum 5 m) and 10..350 m
    /// normal range. One positive PC detent maps to native input -1; exact mobile
    /// axis-to-event units remain a separate input-normalisation boundary.</summary>
    private void ZoomAttachedTrainCamera(float steps)
    {
        if (!ShellActive || _shellState is not (ShellStateKind.Driver or ShellStateKind.Paused) ||
            !_shellFocus || DriverWorldPointerBlocked96 ||
            _shellSettingsOpen || (_debug?.Visible ?? false) || FreeCameraActive ||
            _driverCameraMode != "Chase view" || _camera is null ||
            !float.IsFinite(steps) || steps == 0f)
            return;
        // Once the transition begins its continuous owner receives Map
        // input. Retaining the attached radius keeps the previous Chase orbit.
        if (_chaseMapTransition98 || _camera.SourceTunnelForward98 is not null) return;
        bool hasTarget = ActiveShellTrain() is not null || SelectedNativeRouteCameraVehicle() is not null ||
            _cameraService.MapObjectTarget89 is not null;
        float distance = _driverCameraOffset.Length;
        if (steps < 0 && (!hasTarget ||
            NativeExternalCameraDolly.RequestedDistance(distance, steps, largeRange: true) >
                NativeRoamingCamera.NormalMaximumDollyDistance) && TryBeginChaseMapTransition98())
        {
            _shellClickConsumed = true;
            return;
        }
        if (hasTarget) _driverCameraOffset = NativeExternalCameraDolly.Wheel(_driverCameraOffset, steps);
    }
}

/// <summary>The decoded vehicle-attached external distance operation. This is
/// deliberately separate from roaming 0x5571b0, whose gain also includes the input
/// amplitude and uses a different factor. The optional native capability selects
/// the 50 km maximum; the normal Driver binding uses the established 350 m range.</summary>
internal static class NativeExternalCameraDolly
{
    internal static float RequestedDistance(float distance, float wheel, bool largeRange = false)
    {
        if (!float.IsFinite(distance) || distance <= 0f || !float.IsFinite(wheel))
            return distance;
        float gain = Math.Clamp(MathF.Abs(distance * .01f), 5f, 2500f);
        float next = distance - wheel * gain;
        return Math.Clamp(next, 10f, largeRange ? 50000f : 350f);
    }

    internal static Vector3 Wheel(Vector3 offset, float steps)
    {
        if (!float.IsFinite(offset.X) || !float.IsFinite(offset.Y) ||
            !float.IsFinite(offset.Z) || !float.IsFinite(steps) || steps == 0f)
            return offset;
        float distance = offset.Length;
        if (!float.IsFinite(distance) || distance <= .0001f)
            return offset;
        return offset * (RequestedDistance(distance, steps) / distance);
    }
}
