using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private ContinuousMapController93? _continuousMap93;
    private Scene? _continuousMapScene93;
    private Vector2? _continuousZoomWorld93,_continuousZoomPixel93;
    private bool _continuousMapSwitch93;
    private Vector3? _continuousCompass93;
    private bool ContinuousMapBlocksWorldActions93=>_continuousMap93 is{Active:true,BlocksOperations:true};
    private bool ContinuousMapUsesPlanarInput93=>_continuousMap93 is{Active:true,PlanarInput:true};
    // Root admission sets pending from this request, then reports its ACTUAL
    // owning-thread result through ObserveContinuousMapAdmission93 below.
    private bool ContinuousMapRequiresAdmission93=>_continuousMap93 is{Active:true,AwaitingAdmission:true};
    private bool ContinuousMapCoversWorld93=>_continuousMap93 is{Active:true,Opacity:>=1}&&_scene is not null&&ReferenceEquals(_mapAssets,_scene.Assets);
    private bool ContinuousCameraInputAllowed93=>_shellFocus&&!_pointerRouter.Cancelled&&!DriverCameraKeyboardBlocked96&&
        !_shellSettingsOpen&&!SourceHelpOwnsInput78&&!(_debug?.Visible??false);

    private bool EnsureContinuousMapOwner93()
    {
        if(_scene is null||_camera is null||!_nativeRoamingCamera.IsAdopted)return false;
        if(!ReferenceEquals(_continuousMapScene93,_scene))
        {
            _continuousMap93?.Stop(false);_continuousMap93=new(_nativeRoamingCamera);_continuousMapScene93=_scene;
            _continuousZoomWorld93=_continuousZoomPixel93=null;
        }
        if(!_continuousMap93!.Active)
            _continuousMap93.Start(_nativeRoamingCamera.CurrentGroundPivot.Y,_nativeRoamingCamera.Pitch,DriverMapVisible);
        return true;
    }
    private bool BeginContinuousZoom93(Vector2? pixel=null,bool anchor=true)
    {
        if(!EnsureContinuousMapOwner93()||!_continuousMap93!.Input(ContinuousCameraInputAllowed93,UiPointerDown))return false;
        _continuousMap93.BeginZoom();_nativeRoamingCamera.StopTravel();
        // A Chase zoom changes the orbit distance around its selected train.
        // Cursor anchoring is for unbound maps and the Free Roaming camera.
        if(MapZoomFollowsTrain98)
        {
            _continuousZoomWorld93=_continuousZoomPixel93=null;
            return true;
        }
        // Inward zoom after the Map handover already landed on its chosen
        // location: re-anchoring with a transitional map scale walked the
        // camera back toward the previous spot (map-wheel-zoom-r59b, 272m).
        if(!anchor&&!_continuousMap93.FullMap){_continuousZoomWorld93=_continuousZoomPixel93=null;return true;}
        if(ContinuousMapUsesPlanarInput93&&ReferenceEquals(_mapAssets,_scene!.Assets))
        {
            _continuousZoomPixel93=pixel??UiPointer;
            _continuousZoomWorld93=MapView.Unproject(_continuousZoomPixel93.Value);
        }
        return true;
    }
    private void ResetContinuousMap93()
    {
        _continuousMap93?.Stop();_continuousMap93=null;_continuousMapScene93=null;
        _continuousZoomWorld93=_continuousZoomPixel93=null;_continuousMapSwitch93=false;
        _continuousCompass93=null;
        if(_chaseMapTransition98)_mapFollowVehicle98=null;
        _chaseMapTransition98=_chaseMapReturning98=false;
        if(_camera is not null)_camera.StableTransitionView93=false;
    }
    private void PublishContinuousCamera93()
    {
        if(_camera is null||_continuousMap93 is not{Active:true} owner)return;
        _cameraService.PublishRoamingPose(_nativeRoamingCamera.Eye,_nativeRoamingCamera.Yaw,_nativeRoamingCamera.Pitch);
        _cameraService.ApplyTo(_camera);_camera.StableTransitionView93=owner.StableView;
        var pivot=_nativeRoamingCamera.DesiredGroundPivot;
        if(_continuousCompass93!=pivot){_continuousCompass93=pivot;PlaceFreeRoamCompassAt(pivot);}
        SyncFreeRoamCompassVisibility();
    }
    private void UpdateContinuousMap93(float seconds)
    {
        if(_scene is null||_camera is null||_shellState is not(ShellStateKind.Driver or ShellStateKind.Paused))return;
        if(_chaseMapTransition98&&_driverCameraMode!="Chase view")ResetContinuousMap93();
        bool chaseTransition=_chaseMapTransition98;
        if(!chaseTransition&&_driverCameraMode is not("Free roaming view" or "Map view"))
        {if(_continuousMap93 is{Active:true})ResetContinuousMap93();return;}
        if(DriverMapVisible&&!_mapManualVisible&&!_continuousMapSwitch93)
        {SetDriverMapVisible(true);AdoptManualMap93(_camera.Pitch);}
        if(!EnsureContinuousMapOwner93())return;
        var owner=_continuousMap93!;
        if(!chaseTransition&&!owner.Input(ContinuousCameraInputAllowed93,UiPointerDown))
        {_continuousZoomWorld93=_continuousZoomPixel93=null;_mapDragging=false;}
        if(DriverMapVisible)
        {
            UpdateMapFollow98();
            var pivot=_nativeRoamingCamera.CurrentGroundPivot;
            if(new Vector2(pivot.X,pivot.Z)!=_mapCentre)owner.SetCentre(_mapCentre,false,TerrainHeightAt);
            if(seconds>0)owner.TickMap(seconds,MapViewDollySpeed98(owner));PublishContinuousCamera93();
        }
        if(chaseTransition&&seconds>0)
        {
            var pivot=_nativeRoamingCamera.CurrentGroundPivot;
            UpdateMapFollow98(new Vector2(pivot.X,pivot.Z));
            PublishNativeRoamingCamera(seconds);
        }
        if(ReferenceEquals(_mapAssets,_scene.Assets))PublishContinuousMapProjection93();
        if(owner.FullMap&&!DriverMapVisible&&ReferenceEquals(_mapAssets,_scene.Assets))
        {
            _continuousMapSwitch93=true;SetDriverMapVisible(true);_driverCameraMode="Map view";
            _chaseMapTransition98=_chaseMapReturning98=false;
            PublishContinuousMapProjection93();
            _driverDccDragging=false;_cabHudDrag=-1;_uiPressedControl=_uiPressActivatedControl=null;_junctionTap.Cancel();
        }
        else if(!owner.FullMap&&DriverMapVisible)
        {
            bool returnToChase=_mapCameraModeBeforeOverlay=="Chase view";
            var followedVehicle=_mapFollowVehicle98;
            _continuousMapSwitch93=true;
            SetDriverMapVisible(false);
            if(returnToChase)
            {
                _driverCameraMode="Chase view";
                _chaseMapTransition98=_chaseMapReturning98=true;
                BeginMapFollow98(followedVehicle);
            }
            else
            {
                _driverCameraMode="Free roaming view";
                if(_freeCameraMode==FreeCameraMode.Off)_freeCameraMode=_freeCameraRememberedMode;
            }
            owner.RebaseForReturn(TerrainHeightAt);PublishContinuousCamera93();
            PublishContinuousMapProjection93();
            _mapDragging=false;_mapTapTrain=null;_mapTapVehicle=null;_mapTapJunction=-1;
        }
        // The attached camera takes over in UpdateDriverCamera as soon as the
        // world is ready and the Map layer has cleared. Keep its orbit offset.
        else if(_chaseMapReturning98&&!owner.AwaitingAdmission&&owner.Opacity<=0)
            ResetContinuousMap93();
    }
    private void PublishContinuousMapProjection93()
    {
        if(_camera is null||_continuousMap93 is not{Active:true} owner||!owner.StableView)return;
        var pivot=_nativeRoamingCamera.CurrentGroundPivot;
        _mapCentre=new(pivot.X,pivot.Z);
        _mapHeading=MapTransitionMath93.Heading(_nativeRoamingCamera.Yaw);
        _mapScale=MapTransitionMath93.MapScale(Math.Max(.001f,_camera.Position.Y-owner.FlatPlane),_camera.EffectiveFovDegrees,ShellUiH,DriverDp);
        if(_continuousZoomWorld93 is{} anchor&&_continuousZoomPixel93 is{} pixel&&owner.OwnsGesture)
        {
            Vector2 shift=anchor-MapView.Unproject(pixel);
            if(shift.LengthSquared>0)
            {owner.SetCentre(_mapCentre+shift,false,TerrainHeightAt);_mapCentre+=shift;PublishContinuousCamera93();}
        }
    }
    private bool TryDrawRootMapTransitionLayer93(float w,float h)
    {
        if(_continuousMap93 is not{Active:true} owner||owner.Opacity<=0||_scene is null)return false;
        // This is the existing owning-context preparation, BEFORE publishing
        // root-derived projection state. Paint never manufactures readiness.
        bool full93=DriverMapVisible;EnsureDriverMap();if(full93&&!_mapManualVisible)SetDriverMapVisible(true);
        PublishContinuousMapProjection93();
        if(DriverMapVisible)return false; // ordinary Map wrapper retains hits
        DrawDriverMapLayer93(w,h,owner.Opacity);return true;
    }
    private void RequestContinuousMapScale93(float scale,Vector2 pixel)
    {
        if(_camera is null)return;
        RequestContinuousMapRadius98(MapTransitionMath93.Height(scale,_camera.EffectiveFovDegrees,ShellUiH,DriverDp),
            pixel,scale>_mapScale);
    }
    private void RequestContinuousMapRadius98(float radius,Vector2 pixel,bool inward)
    {
        if(!BeginContinuousZoom93(pixel,!inward))return;
        var owner=_continuousMap93!;
        bool wasFull=owner.FullMap;
        owner.RequestRadius(radius);
        if(wasFull&&!owner.FullMap)
        {
            // build94-fix1 (user: zooming back in from the Map moves a bit): hand over to the 3D view exactly where the
            // Map is showing (its centre already follows the zoom anchor). Re-centring on the pinch/cursor point made
            // the camera jump (map-drift probe: 457 m). The anchor then keeps the pinched spot under the fingers.
            Vector2 land=_mapCentre;Vector2? anchorPixel94=_continuousZoomPixel93;
            _continuousZoomWorld93=_continuousZoomPixel93=null;
            owner.SetCentre(land,true,TerrainHeightAt);_mapCentre=land;
            UpdateContinuousMap93(0);PublishContinuousCamera93();
            if(anchorPixel94 is{} pixel94&&owner.OwnsGesture){_continuousZoomPixel93=pixel94;_continuousZoomWorld93=MapView.Unproject(pixel94);}
            return;
        }
        UpdateContinuousMap93(0);PublishContinuousCamera93();
    }
    private void PanContinuousMap93(Vector2 centre)
    {
        if(_continuousMap93 is not{Active:true} owner)return;
        Vector2 change=centre-_mapCentre;
        if(_continuousZoomWorld93 is{} anchor)_continuousZoomWorld93=anchor+change;
        owner.Pan(centre,TerrainHeightAt);
        _mapCentre=centre;
        PublishContinuousCamera93();
    }
    private void ObserveContinuousMapAdmission93(bool pending,string? error)
    {_continuousMap93?.ObserveAdmission(pending,error is not null);}
    private float? ContinuousTerrainHeight93(float x,float z)
    {float? actual=TerrainHeightAt(x,z);return _continuousMap93 is{Active:true} owner?owner.Terrain(actual):actual;}
    private void DrawContinuousMapStatus93(float w,float h)
    {
        if(_ui is null||_continuousMap93 is not{Active:true} owner||(!owner.AwaitingAdmission&&!owner.AdmissionFailed))return;
        string message=_driverViewError93??"Preparing the selected world view; Map and menus remain available.";
        float d=DriverDp;_ui.Rect(12*d,h-132*d,w-24*d,34*d,new(0,0,0,.85f));
        _ui.BeginClip(18*d,h-128*d,w-36*d,28*d);
        try{_ui.AndroidText(18*d,h-128*d,message,Vector4.One,d*.8f);}finally{_ui.EndClip();}
    }
    private bool AcceptContinuousTouchMode93(string? before,string? after)
        =>_continuousMapSwitch93&&_continuousMap93 is{Active:true,OwnsGesture:true}&&
            (before is "Free roaming view" or "Map view" && after is "Free roaming view" or "Map view" ||
             before == "Chase view" && after == "Map view" && _mapCameraModeBeforeOverlay == "Chase view" ||
             before == "Map view" && after == "Chase view" && _chaseMapReturning98 ||
             before == "Chase view" && after == "Free roaming view" && !_chaseMapTransition98);
    private void AdoptManualMap93(float preferredPitch)
    {
        if(_camera is null||_scene is null)return;
        float radius=MapTransitionMath93.Height(_mapScale,_camera.EffectiveFovDegrees,ShellUiH,DriverDp);
        float plane=TerrainHeightAt(_mapCentre.X,_mapCentre.Y)??_scene.TerrainCentre.Y;
        float yaw=-_mapHeading,pitch=MapTransitionMath93.SafeTopDownPitch;
        Vector3 pivot=new(_mapCentre.X,plane,_mapCentre.Y),forward=new(MathF.Cos(pitch)*MathF.Cos(yaw),MathF.Sin(pitch),MathF.Cos(pitch)*MathF.Sin(yaw));
        if(_freeCameraMode==FreeCameraMode.Off){_freeCameraRestorePose=_camera.CapturePose();_freeCameraMode=_freeCameraRememberedMode;}
        if(!_nativeRoamingCamera.Adopt(pivot-forward*radius,yaw,pitch,pivot))throw new InvalidDataException("Map orbit admission refused.");
        var exact=_nativeRoamingCamera.Capture();exact.Yaw=yaw;exact.Pitch=pitch;
        Vector3 eye=pivot-forward*radius;exact.Eye=[eye.X,eye.Y,eye.Z];exact.PreviousRawEyeHeight=exact.SmoothedEyeHeight=eye.Y;
        if(!_nativeRoamingCamera.Restore(exact,out string reason))throw new InvalidDataException(reason);
        EnsureContinuousMapOwner93();_continuousMap93!.Start(plane,preferredPitch,true);PublishContinuousCamera93();
    }
    private ContinuousMapSnapshot93? CaptureContinuousMapState93()
    {
        if(_continuousMap93 is not{Active:true} owner)return null;
        var pivot=_nativeRoamingCamera.CurrentGroundPivot;
        if(_driverCameraMode is not("Map view" or "Free roaming view"))return null;
        float scale=_mapScale;
        if(owner.StableView&&_camera is not null)
            scale=MapTransitionMath93.MapScale(Math.Max(.001f,_nativeRoamingCamera.Eye.Y-owner.FlatPlane),_camera.EffectiveFovDegrees,ShellUiH,DriverDp);
        return new(1,owner.FlatPlane,owner.PreferredPitch,owner.FullMap,owner.OriginalLarge,[pivot.X,pivot.Z],scale,MapTransitionMath93.Heading(_nativeRoamingCamera.Yaw),owner.RequestedRadius);
    }
    private void RestoreContinuousMapState93(ContinuousMapSnapshot93? saved)
    {
        if(saved is null)return; // old saves remain readable; native snapshot remains authoritative
        ContinuousMapSaveAdmission93.ValidateMetadata(saved);
        if(!_nativeRoamingCamera.IsAdopted)throw new InvalidOperationException("Validated native camera must publish before continuous UI state.");
        EnsureContinuousMapOwner93();_continuousMap93!.Start(saved.FlatPlane,saved.PreferredPitch,saved.FullMap);
        _continuousMap93.RestoreOriginalLarge(saved.OriginalLarge);
        _continuousMap93.RestoreRequestedRadius(saved.RequestedRadius);
        if(!saved.FullMap&&_continuousMap93.StableView)_continuousMap93.RequireAdmission();
        _mapCentre=new(saved.Centre[0],saved.Centre[1]);_mapScale=saved.Scale;_mapHeading=saved.Heading;
        _continuousZoomWorld93=_continuousZoomPixel93=null;PublishContinuousCamera93();
    }
}
