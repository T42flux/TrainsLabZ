using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private void ApplyDirectDriverSetupCamera83(string sourceKey,float yawDegrees,float pitchDegrees,float radius)
    {
        if(_sim is not{}world||_network is null||_camera is null)throw new InvalidOperationException("Source driver camera has no actual world.");
        // DriverSetup resolves the original Vehicle object for World.SetCamera.
        // The QuickDrive palette independently filters for manual driving permission.
        if (!world.TryCurrentQuickDriveVehicle(sourceKey, out _, out var manager)) return;
        ClearSourceMapObjectCamera89();
        if (manager is Train train) SelectActiveTrain(world.Trains.IndexOf(train), sourceKey);
        else if (manager is NativeManagerClone clone)
        {
            _quickDriveNativeSelection = new(world, clone, clone.ManagerIdentity);
            _activeSelectionSim = world;
            _activeSelectedVehicleKey = sourceKey;
        }
        SelectDriverCamera("Chase view");
        // Original World int,int,float overload: binary32 PI word40490e56.
        // The third argument is a world-space orbit radius, never FOV zoom.
        float pi=BitConverter.UInt32BitsToSingle(0x40490e56);
        float yaw=yawDegrees*2f*pi/360f,pitch=pitchDegrees*2f*pi/360f;
        if(!float.IsFinite(yaw)||!float.IsFinite(pitch)||!float.IsFinite(radius)||radius<=0)
            throw new InvalidDataException("Invalid source driver camera orientation/radius.");
        var forward=new Vector3(MathF.Cos(yaw)*MathF.Cos(pitch),MathF.Sin(pitch),MathF.Sin(yaw)*MathF.Cos(pitch));
        _driverCameraOffset=-forward*radius;_driverChaseTravel=Vector3.Zero;
        UpdateDriverCamera();PublishCameraOwner();
    }
}
