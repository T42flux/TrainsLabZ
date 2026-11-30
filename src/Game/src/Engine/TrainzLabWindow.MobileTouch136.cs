using OpenTK.Mathematics;
using TrainzLab.Platform;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private readonly MobileTouchGesture136 _mobileTouch136=new();
    private object? _mobileTouchWorld136;
    private string? _mobileTouchMode136;
    private bool ProcessMobileTouch136()
    {
        var touch=_mobileTouch136;bool wasMultiple=touch.SuppressTap;
        touch.SetViewport91(ClientSize.X,ClientSize.Y);touch.BeginFrame();
        if(touch.Count==0){_mobileTouchWorld136=_sim;_mobileTouchMode136=_driverCameraMode;}
        else if(!ReferenceEquals(_mobileTouchWorld136,_sim))touch.Block();
        else if(_mobileTouchMode136!=_driverCameraMode)
        {
            if(AcceptContinuousTouchMode93(_mobileTouchMode136,_driverCameraMode))
                _mobileTouchMode136=_driverCameraMode;
            else touch.Block();
        }
        if(_pointerRouter.Cancelled)
        {
            touch.Cancel();
            CancelUiPointerCaptures98();
            CancelMobileTouchCapture136();
            return true;
        }
        foreach(var sample in _pointerRouter.TouchFrame136)
        {
            if(sample.Phase!=PlatformPointerPhase.Down)
            {
                touch.Accept(sample,false);
                continue;
            }
            Vector2 point=new Vector2(sample.X,sample.Y)/MathF.Max(.1f,_ui!.Scale),savedPixel=_pointerRouter.Pixel;bool world;
            try
            {
                _pointerRouter.ReplayPrimaryMotion107(new(sample.X,sample.Y));
                world=_shellFocus&&!_shellSettingsOpen&&!DriverWorldPointerBlocked96&&!(_debug?.Visible??false)&&UiControlAt(point)is null&&
                    _uiPressedControl is null&&_cabPointerControl is null&&!_driverDccDragging&&_settingsSliderDrag is null&&
                    _shellState is ShellStateKind.Driver or ShellStateKind.Paused;
            }
            finally{_pointerRouter.ReplayPrimaryMotion107(savedPixel);}
            if(world&&InteriorCameraActive&&_scene?.CurrentCabView?.Controls is{} owner&&
                TryPickCabControl(new(sample.X,sample.Y),owner,out var control)&&control is not null)world=false;
            touch.Accept(sample,world);
        }
        if(!_shellFocus||DriverCameraKeyboardBlocked96||(_debug?.Visible??false)||_scene is null||_shellState is not(ShellStateKind.Driver or ShellStateKind.Paused))touch.Block();
        bool roaming=FreeCameraRoaming&&touch.WorldGestureAllowed;
        // Full Map uses the ordered primary samples for a single contact.
        // Multi-touch and the camera-to-Map blend keep their existing owner.
        if(ContinuousMapUsesPlanarInput93&&touch.WorldGestureAllowed&&(touch.SuppressTap||!DriverMapVisible)&&(touch.OwnsWorld||touch.SuppressTap||touch.Count==0))
        {
            CancelMobileTouchCapture136();
            if(touch.PinchLogRatio!=0)ApplyMobilePinch136(touch.PinchLogRatio,new(touch.MidpointX,touch.MidpointY));
            // A pinch can move its midpoint as a byproduct of changing
            // span. That is still a zoom while following a train.
            if((touch.DragX!=0||touch.DragY!=0)&&(!MapZoomFollowsTrain98||touch.PinchLogRatio==0))
            {
                Vector2 at=new Vector2(touch.MidpointX,touch.MidpointY)/MathF.Max(.1f,_ui!.Scale);
                Vector2 delta=new Vector2(touch.DragX,touch.DragY)/MathF.Max(.1f,_ui.Scale);
                PanDriverMapByUser98(_mapCentre-(MapView.Unproject(at)-MapView.Unproject(at-delta)));
            }
            if(touch.Count==0)touch.Cancel();_shellClickConsumed=true;return true;
        }
        if(!touch.OwnsWorld)
        {
            if(touch.Count==0&&touch.SuppressTap&&touch.WorldGestureAllowed)
            {
                if(roaming){ApplyMobileRoamingMulti91(touch);PanMobileFreeCameraNormalized91(new(touch.NormalizedDragX91,touch.NormalizedDragY91));}
                else if((DriverMapVisible||_driverCameraMode=="Chase view")&&touch.PinchLogRatio!=0&&float.IsFinite(touch.PinchLogRatio))
                    ApplyMobilePinch136(touch.PinchLogRatio,new(touch.MidpointX,touch.MidpointY));
            }
            if((wasMultiple&&touch.Count==0)||touch.SuppressTap)
            {
                CancelUiPointerCaptures98();
                CancelMobileTouchCapture136(roaming);
                if(touch.Count==0)touch.Cancel();
                _shellClickConsumed=true;
                return true;
            }
            if(touch.SingleDragged&&touch.StartedWorld&&touch.Count==0&&!FreeCameraActive&&!DriverMapVisible){CancelMobileTouchCapture136();touch.Cancel();return true;}
            return false;
        }
        if(touch.SuppressTap)
        {
            CancelMobileTouchCapture136(roaming);
            if(roaming)
            {
                ApplyMobileRoamingMulti91(touch);
                if(touch.Count==1)PanMobileFreeCameraNormalized91(new(touch.NormalizedDragX91,touch.NormalizedDragY91));
            }
            else
            {
                float log=touch.PinchLogRatio;if(log!=0&&float.IsFinite(log))ApplyMobilePinch136(log,new(touch.MidpointX,touch.MidpointY));
                if(touch.Count==1)
                {
                    if(DriverMapVisible)
                    {
                        Vector2 at=new Vector2(touch.MidpointX,touch.MidpointY)/MathF.Max(.1f,_ui!.Scale),delta=new Vector2(touch.DragX,touch.DragY)/MathF.Max(.1f,_ui.Scale);
                        PanDriverMapByUser98(_mapCentre-(MapView.Unproject(at)-MapView.Unproject(at-delta)));
                    }
                    else if(!FreeCameraRoaming)ApplyMobileLook136(touch.DragX,touch.DragY);
                }
            }
            _shellClickConsumed=true;return true;
        }
        if(!FreeCameraActive&&!DriverMapVisible&&touch.Count==1&&touch.SingleDragged)
        {CancelMobileTouchCapture136();ApplyMobileLook136(touch.DragX,touch.DragY);_shellClickConsumed=true;return true;}
        return false;
    }
    private void ApplyMobileRoamingMulti91(MobileTouchGesture136 touch)
    {
        if(!FreeCameraRoaming||_camera is null||touch.RoamingDeltaY91==0&&touch.RoamingTwist91==0&&touch.RoamingSpanLog91==0)return;
        if(touch.RoamingSpanLog91!=0&&!BeginContinuousZoom93(new Vector2(touch.MidpointX,touch.MidpointY)/MathF.Max(.1f,_ui!.Scale),touch.RoamingSpanLog91>0))return;
        float span=touch.RoamingSpanLog91;
        if(_continuousMap93 is {Active:true} owner && (owner.RequestedRadius>150f||_nativeRoamingCamera.CurrentDollyDistance>150f))
        {
            // Accumulate on the requested radius while the camera catches up.
            _nativeRoamingCamera.ApplyMobileMulti91(touch.RoamingDeltaY91,touch.RoamingTwist91,1f);
            if(span!=0)owner.RequestRadius(owner.RequestedRadius*MathF.Exp(span*1.6f));
        }
        else
        {
            _nativeRoamingCamera.ApplyMobileMulti91(touch.RoamingDeltaY91,touch.RoamingTwist91,MathF.Exp(span));
            if(span!=0)_continuousMap93?.ReadNativeRequest();
        }
        _continuousMap93?.PreferredAngle(_nativeRoamingCamera.Pitch);
        _freeCameraLastNavigationTime=_shellWall.Elapsed.TotalSeconds;PublishNativeRoamingCamera(0);
    }
    private void CancelMobileTouchCapture136(bool preserveRoamingTravel=false)
    {
        CancelListCaptures88();_mobileFreePointer87=_mobileFreeRotating87=_mobileFreePanning88=false;
        _driverTrainPick=null;_quickDriveRoutePick=null;_junctionTap.Cancel();
        _mapDragging=false;_mapDragMoved=true;_mapTapTrain=null;_mapTapVehicle=null;_mapTapJunction=-1;
        _driverDccDragging=false;_settingsSliderDrag=null;_settingsSliderArrow=0;_settingsSliderPart=-3;
        ReleaseCabControlPointer89(clearHover:false);
        if(preserveRoamingTravel&&FreeCameraRoaming)ReleaseFreeCameraGesture();else CancelFreeCameraGesture();
    }
    private void ApplyMobileLook136(float dx,float dy)
    {
        if(_camera is null||DriverMapVisible||!float.IsFinite(dx)||!float.IsFinite(dy))return;
        if(FreeCameraActive)RotateFreeCamera(dx,dy);else if(!ApplyAttachedTrainMouseDelta83(dx,dy))ApplyInteriorMouseDelta(dx,dy);
    }
    private void ApplyMobilePinch136(float logRatio,Vector2 midpointPixels)
    {
        if(_camera is null)return;
        float ratio=MathF.Exp(logRatio);
        if((DriverMapVisible||ContinuousMapUsesPlanarInput93)&&_continuousMap93 is{Active:true} owner)
        {
            RequestContinuousMapRadius98(owner.RequestedRadius/MathF.Exp(logRatio*1.6f),
                midpointPixels/MathF.Max(.1f,_ui!.Scale),logRatio>0);
            return;
        }
        if(DriverMapVisible)
        {
            EnsureDriverMap();Vector2 at=midpointPixels/MathF.Max(.1f,_ui!.Scale),before=MapView.Unproject(at);
            float desired=Math.Clamp(_mapScale*ratio,NativeMapProjection.MinimumScale,NativeMapProjection.MaximumScale);
            _mapScale=NativeMapProjection.Zoom(_mapScale,(desired-_mapScale)/(_mapScale/12f+12f));
            if(!MapZoomFollowsTrain98)_mapCentre+=before-MapView.Unproject(at);
            return;
        }
        if(FreeCameraActive)
        {
            if(!BeginContinuousZoom93(midpointPixels/MathF.Max(.1f,_ui!.Scale),ratio<1))return;
            float distance=_nativeRoamingCamera.DesiredDollyDistance;
            if(distance>150f)ratio=MathF.Pow(ratio,1.6f); // build93 faster far-out pinch
            float desired=Math.Clamp(distance/ratio,NativeRoamingCamera.MinimumDollyDistance,_nativeRoamingCamera.AllowLargeDollyRange?NativeRoamingCamera.LargeMaximumDollyDistance:NativeRoamingCamera.NormalMaximumDollyDistance);
            float difference=distance-desired,amplitude=MathF.Sqrt(MathF.Abs(difference)/MathF.Max(.0001f,distance*.1f));
            ZoomFreeCamera(difference/Math.Clamp(distance*amplitude*.1f,5f,2500f));
        }
        else if(_driverCameraMode=="Chase view")
        {
            float distance = _driverCameraOffset.Length;
            // Keep the outward demand so the shared Chase dolly can see
            // a request beyond the original attached range.
            float desired = Math.Clamp(distance / ratio, 10f, NativeRoamingCamera.LargeMaximumDollyDistance);
            float steps = (distance - desired) / Math.Clamp(distance * .01f, 5f, 2500f);
            ZoomAttachedTrainCamera(steps);
        }
        else if(InteriorCameraActive)
        {
            float radians=BitConverter.UInt32BitsToSingle(0x3c8efa35),current=_camera.FovDegrees*radians,maximum=Math.Clamp(_shellSettings.FieldOfView,30f,100f)*radians;
            _camera.FovDegrees=Math.Clamp(2f*MathF.Atan(MathF.Tan(current*.5f)/ratio),BitConverter.UInt32BitsToSingle(0x3e051eb8),maximum)/radians;
        }
    }
}
