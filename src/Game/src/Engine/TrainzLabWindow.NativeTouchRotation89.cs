using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private void RotateMobileFreeCameraPoint89(Vector2 previous,Vector2 current)
    {
        if(!FreeCameraLockedLook||_camera is null||ClientSize.X<=0||ClientSize.Y<=0)return;
        Vector2 fraction=new(current.X/ClientSize.X-previous.X/ClientSize.X,
            current.Y/ClientSize.Y-previous.Y/ClientSize.Y);
        if(!float.IsFinite(fraction.X)||!float.IsFinite(fraction.Y))return;
        // Actual3cf55c Rotate radio writes native current yaw/polar pitch by
        // -5*normalized axes; renderer yaw has the opposite native sign.
        // It is not the desktop mouse-sensitivity or dolly/zoom gain.
        _nativeRoamingCamera.Turn(fraction.X*5f,-fraction.Y*5f);
        _freeCameraLastNavigationTime=_shellWall.Elapsed.TotalSeconds;
        PublishNativeRoamingCamera(0);
    }
}
