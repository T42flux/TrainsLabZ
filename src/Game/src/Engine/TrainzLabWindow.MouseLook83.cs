using OpenTK.Mathematics;
using OpenTK.Windowing.Common;
using System.Text.Json;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private Vector2 _pendingDesktopLook83, _desktopLookDelta83;
    private float _pendingDesktopCameraWheel83, _desktopCameraWheel83;
    private readonly string? _cameraTracePath83=Environment.GetEnvironmentVariable("TRAINZLAB_CAMERA_TRACE");
    private long _cameraTraceRows83;

    protected override void OnMouseMove(MouseMoveEventArgs e)
    {
        base.OnMouseMove(e);
        if(IsFocused&&CursorState==CursorState.Grabbed&&
            float.IsFinite(e.DeltaX)&&float.IsFinite(e.DeltaY))
            _pendingDesktopLook83+=e.Delta;
    }

    private void BeginMouseLookUpdate83()
    {
        // Consume each actual OS event once. A retained poll delta must not be
        // replayed while updates run between mouse messages.
        _desktopLookDelta83=_pendingDesktopLook83;
        _pendingDesktopLook83=Vector2.Zero;
        _desktopCameraWheel83=_shellFocus ? _pendingDesktopCameraWheel83 : 0f;
        _pendingDesktopCameraWheel83=0f;
    }

    private float CameraWheelDelta83
    {
        get
        {
#if TRAINZLAB_ANDROID
            return MouseState.ScrollDelta.Y;
#else
            return _desktopCameraWheel83;
#endif
        }
    }

#if !TRAINZLAB_ANDROID
    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        base.OnMouseWheel(e);
        if (IsFocused && float.IsFinite(e.OffsetY))
            _pendingDesktopCameraWheel83=Math.Clamp(_pendingDesktopCameraWheel83+e.OffsetY,-4f,4f);
    }
#endif

    private void SetCameraCursorState83(CursorState next)
    {
        if(CursorState==next)return;
        _pendingDesktopLook83=_desktopLookDelta83=Vector2.Zero;
        if(SupportsRawMouseInput)RawMouseInput=true;
        CursorState=next;
    }

    private void TraceCameraInput83()
    {
        if(_cameraTracePath83 is null||_camera is null||_cameraTraceRows83>=12000||
            (!_driverCameraDragging&&_desktopLookDelta83==Vector2.Zero))return;
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(_cameraTracePath83))!);
        File.AppendAllText(_cameraTracePath83,JsonSerializer.Serialize(new
        {
            sample=++_cameraTraceRows83,mode=_driverCameraMode,cursor=CursorState.ToString(),
            captured=_driverCameraDragging,warmup=_driverCaptureJustStarted,
            eventDelta=new[]{_desktopLookDelta83.X,_desktopLookDelta83.Y},
            pollDelta=new[]{MouseState.Delta.X,MouseState.Delta.Y},
            yaw=_camera.Yaw,pitch=_camera.Pitch,sensitivity=_camera.LookSensitivity,
            orbit=new[]{_driverCameraOffset.X,_driverCameraOffset.Y,_driverCameraOffset.Z}
        })+"\n");
    }
}
