using OpenTK.Mathematics;
using OpenTK.Windowing.GraphicsLibraryFramework;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private bool _mobileFreePointer87,_mobileFreeRotating87,_mobileFreePanning88;
    private bool _mobileFreeLeverPressed98;
    private Vector2 _mobileFreePress87,_mobileFreeLast87;
    private bool HandleMobileFreePointer87(Vector2 point,UiControl? hit,bool pressed,bool down)
    {
        if(!_pointerRouter.IsTouch||!FreeCameraActive||!_shellFocus||DriverWorldPointerBlocked96||DriverCameraKeyboardBlocked96||
            _shellSettingsOpen||_pointerRouter.Cancelled||_mobileTouch136.SuppressTap)
        {
            if(_mobileFreePanning88)CancelFreeCameraGesture();
            _mobileFreePointer87=_mobileFreeRotating87=_mobileFreePanning88=false;return false;
        }
        Vector2 pixel=_pointerRouter.Pixel;
        if(pressed)
        {
            _mobileFreePointer87=_mobileFreeRotating87=_mobileFreePanning88=false;
            var junction = hit is null ? JunctionArrowAt(point) : null;
            _mobileFreeLeverPressed98 = junction is { CycleLever98: true };
            if(hit is not null||junction is { CycleLever98: false }||TurntableArrowAt(point)!=0||
                (!_mobileFreeLeverPressed98 && (TryPickDriverTrain(pixel,out _)||TryPickNativeRouteTarget(pixel,out _,out _))))return false;
            _mobileFreePointer87=true;_mobileFreePress87=_mobileFreeLast87=pixel;
            if (_mobileFreeLeverPressed98) return false;
            if (FreeCameraRoaming)
            {
                // The world-pointer action commits the picked ground target on
                // press. A drag can still transfer to the relative pan owner.
                BeginFreeCameraGesture(MouseButton.Left, true, pixel);
                _shellClickConsumed = true;
                return true;
            }
            return false;
        }
        if(!_mobileFreePointer87)return false;
        if(FreeCameraRoaming)
        {
            bool dragged=(pixel-_mobileFreePress87).Length>PointerRouter.CameraGestureSlopPixels;
            if (_mobileFreeLeverPressed98 && !dragged && !_mobileFreePanning88)
            {
                if (!down) _mobileFreePointer87 = false;
                return false;
            }
            if(dragged&&!_mobileFreePanning88)
            {
                ReleaseFreeCameraGesture();_mobileFreePanning88=true;
                _freeCameraDestination=_nativeRoamingCamera.TravelEnabled?_nativeRoamingCamera.DesiredGroundPivot:_nativeRoamingCamera.CurrentGroundPivot;
                _uiPressedControl=_uiPressActivatedControl=null;_junctionTap.Cancel();
            }
            if(_mobileFreePanning88){PanMobileFreeCameraPoint89(pixel);_mobileFreeLast87=pixel;}
            if(!down){ReleaseFreeCameraGesture();_mobileFreePointer87=_mobileFreePanning88=false;}
            _shellClickConsumed=true;return true;
        }
        bool moved=(pixel-_mobileFreePress87).Length>PointerRouter.CameraGestureSlopPixels;
        if(moved&&!_mobileFreeRotating87){CancelFreeCameraGesture();_mobileFreeRotating87=true;_uiPressedControl=_uiPressActivatedControl=null;_junctionTap.Cancel();}
        bool consumed=_mobileFreeRotating87;
        if(consumed){RotateMobileFreeCameraPoint89(_mobileFreeLast87,pixel);_shellClickConsumed=true;}
        _mobileFreeLast87=pixel;if(!down)_mobileFreePointer87=_mobileFreeRotating87=false;return consumed;
    }
    private void PanMobileFreeCamera88(Vector2 delta)=>PanMobileFreeCameraPoint89(_mobileFreeLast87+delta);
    private void PanMobileFreeCameraPoint89(Vector2 current)
    {
        if(_camera is null||!FreeCameraRoaming)return;
        Vector2 viewport=new(ClientSize.X,ClientSize.Y);if(viewport.X<=0||viewport.Y<=0)return;
        PanMobileFreeCameraNormalized91(new(current.X/viewport.X-_mobileFreeLast87.X/viewport.X,current.Y/viewport.Y-_mobileFreeLast87.Y/viewport.Y));
    }
    private void PanMobileFreeCameraNormalized91(Vector2 fraction)
    {
        if(_camera is null||!FreeCameraRoaming)return;
        Vector3 offset=MobileFreePan88.OffsetNormalized(fraction,_camera.Right,_camera.Forward);
        if(offset.LengthSquared==0)return;
        Vector3 origin=_freeCameraDestination??_nativeRoamingCamera.CurrentGroundPivot,target=origin+offset;
        if(TerrainHeightAt(target.X,target.Z)is not float height||!float.IsFinite(height))return;
        target.Y=height;if(!_nativeRoamingCamera.SetTarget(target))return;
        _freeCameraDestination=_freeCameraCachedDestination=target;PlaceFreeRoamCompassAt(target);_freeCameraLastNavigationTime=0;
    }
}
