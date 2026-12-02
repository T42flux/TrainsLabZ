using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    /// <summary>Map and free roaming share the chosen world location. This is
    /// camera-only: never recenter on or move the formerly selected train.</summary>
    private void EnterFreeCameraFromMap93(Vector2 location, float? retainedPitch)
    {
        if(_scene is null||_camera is null)return;
        float yaw=_nativeRoamingCamera.IsAdopted?_nativeRoamingCamera.Yaw:_camera.Yaw;
        float pitch=retainedPitch??(_nativeRoamingCamera.IsAdopted?_nativeRoamingCamera.Pitch:_camera.Pitch);
        float distance=_nativeRoamingCamera.IsAdopted?_nativeRoamingCamera.CurrentDollyDistance:40f;
        var placement=MapRoamPlacement93.Create(location,TerrainHeightAt(location.X,location.Y),
            _scene.TerrainCentre.Y,yaw,pitch,distance,TerrainHeightAt);
        if(placement is not{} p){PlayerMessage("The selected map location is not finite.");return;}
        EnterFreeCameraFromMenu();
        if(!_nativeRoamingCamera.Adopt(p.Eye,p.Yaw,p.Pitch,p.Pivot))
            throw new InvalidDataException("Map/free-roam camera adoption refused the validated position.");
        _nativeRoamingCamera.AutoSteer=_freeCameraMode==FreeCameraMode.Roaming;
        _nativeRoamingCamera.StopTravel();
        _cameraService.PublishRoamingPose(_nativeRoamingCamera.Eye,_nativeRoamingCamera.Yaw,_nativeRoamingCamera.Pitch);
        _cameraService.ApplyTo(_camera);
        PlaceFreeRoamCompassAt(p.Pivot);SyncFreeRoamCompassVisibility();
        _driverCameraDragging=false;_driverCaptureJustStarted=false;
        _driverNotice=p.GroundKnown?"Free roaming at the selected map location.":
            "Free roaming at the selected map location; terrain height is unavailable here.";
    }
}
