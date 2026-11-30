using OpenTK.Mathematics;
using OpenTK.Windowing.Common;
using OpenTK.Windowing.GraphicsLibraryFramework;

namespace TrainzLab.Engine;

/// <summary>The original roaming navigation owner: an eased terrain pivot,
/// orbit eye and smoothed dolly distance. Move clicks/retargets a ground destination;
/// Rotate holds the pivot while turning the eye about it. Desktop mouse and touch
/// share ground targeting. Arrow keys turn in place in both modes; WASD belongs
/// only to Rotate.
/// The captured original GUI dispatch, held repicking/release, normal capability
/// and radius20 terrain service are independently executed; desktop button/touch
/// routing remains an application adapter.</summary>
public sealed partial class TrainzLabWindow
{
    internal enum FreeCameraMode { Off, Roaming, LockedLook }

    /// <summary>The two original controls, as an explicit behaviour split.</summary>
    private FreeCameraMode _freeCameraMode;
    /// <summary>AVD-5: the mode the camera menu re-enters with. The original clip
    /// starts in ROTATE and the four stills cover both modes, so the entry default is
    /// not decoded; the session keeps the last selected mode instead of silently
    /// resetting to MOVE on every camera-menu entry. Reset with the session.</summary>
    private FreeCameraMode _freeCameraRememberedMode = FreeCameraMode.Roaming;
    private MouseButton? _freeCameraButton;
    private bool _freeCameraGestureActive;
    private bool _freeCameraDesktopLook;
    private Vector2 _freeCameraPointerStart;
    private float _freeCameraDragDistance;
    private readonly PointerHold _freeCameraHold = new();
    private Vector3? _freeCameraDestination;
    private Vector2 _freeCameraLastPointer;
    private Vector3? _freeCameraCachedDestination;
    private float _freeCameraTerrainPressElapsed;
    private Camera.Pose? _freeCameraRestorePose;
    private readonly NativeRoamingCamera _nativeRoamingCamera = new();

    /// <summary>AVD-5 selected-ring contract, shared with the acceptance scenario. The
    /// shipped ring cell is drawn at full opacity (was .55) and again at an inset so the
    /// measured rim delta reaches the original's 20-23/255 band instead of blending
    /// into the button's own rim (old measured delta &lt;= 4/255).</summary>
    internal const float FreeCameraSelectedRingAlpha = 1f;
    internal const float FreeCameraHoverRingAlpha = .25f;
    internal const float FreeCameraSelectedRingInset = 1.5f;

    /// <summary>Original mobile free-camera controls (kuid 30501 12021,
    /// touch-interface-2.texture): the two round buttons are always present while the
    /// free-camera view is active. The moving button (4-way icon, atlas cell 0,0) selects
    /// roaming; the rotate button (turn icon, atlas cell 64,0) selects locked look. The
    /// atlas ring cell (0,64) is the original selected-state glow.</summary>
    internal const string FreeCameraButtonAtlasAsset = "hud_touch-interface-2.png";
    internal const int FreeCameraButtonAtlasCell = 64;
    internal const int FreeCameraButtonRingY = 64;

    internal static (int Sx, int Sy) FreeCameraButtonAtlasRegion(string id) => id switch
    {
        "hud-free-look" => (FreeCameraButtonAtlasCell, 0),
        _ => (0, 0),
    };

    /// <summary>Free-roam owns the camera whenever either explicit mode is on. The mode
    /// string stays the original UI entry ("Free roaming view"); the moving/look split is
    /// <see cref="_freeCameraMode"/>.</summary>
    private bool FreeCameraActive => ShellActive && _freeCameraMode != FreeCameraMode.Off &&
        !DriverMapVisible && !_chaseMapTransition98;
    private bool FreeCameraRoaming => FreeCameraActive && _freeCameraMode == FreeCameraMode.Roaming;
    private bool FreeCameraLockedLook => FreeCameraActive && _freeCameraMode == FreeCameraMode.LockedLook;

    /// <summary>Original mobile layout: both camera controls are visible in exterior 3-D
    /// driver view (orig-0919-a Chase view; both 1007 free-roam frames) and in the paused
    /// 3-D view (user-reference-original-hud.jpg keeps them while the driver HUD is hidden).
    /// Menu/dialog input ownership does not hide these controls. They are hidden outside Driver/Paused and
    /// whenever no scene is loaded. The selected ring distinguishes the active free mode;
    /// Cab reference frames omit both controls; Map also owns its own input.</summary>
    private bool DriverCameraPadVisible => TouchPresentation89 && CompiledHudPanelVisible83("panel-camera-controls") && ShellActive && _scene is not null &&
        _shellState is ShellStateKind.Driver or ShellStateKind.Paused &&
        _driverCameraMode is not ("Internal View" or "Cab interior view" or "Map view");
    private bool FreeCameraLookButtonVisible => DriverCameraPadVisible;
    private bool FreeCameraMoveButtonVisible => DriverCameraPadVisible;
    private bool FreeCameraMoveSelected => _freeCameraMode == FreeCameraMode.Roaming;
    private bool FreeCameraRotateSelected => _freeCameraMode == FreeCameraMode.LockedLook;

    /// <summary>Camera yaw to compass bearing (0 = world north, -Z). The free-roam
    /// compass itself is a world-space tool and never follows the camera; this
    /// helper remains the one heading conversion for checks that need to know which
    /// way the view faces.</summary>
    internal static float CompassBearingDegrees(float yawRadians)
        => NativeCameraService.HeadingToBearingDegrees(
            NativeCameraService.RadiansToDegrees(yawRadians));

    // Original lyrDriverHUD setters442b50/445a10 set IRadio+108 to the float
    // UI clock. Complete painter69b364 advances that edge by2, then folds its
    // distance about1. This is triangular, not the former video-fitted cosine.
    internal static float PauseGlowAlpha(double seconds)
    {
        float edge=0;
        return AdvancePauseGlow(ref edge,(float)seconds);
    }
    internal static float AdvancePauseGlow(ref float edge,float clock)
    {
        while(edge<clock)edge+=2f;
        float alpha=edge-clock;
        return alpha>1f?MathF.Abs(2f-alpha):alpha;
    }
    private double _pauseGlowSourceStart=double.NaN;
    private float _pauseGlowPhaseEdge;
    private float CurrentPauseGlowAlpha()
    {
        if(_pauseGlowFixtureSeconds is {} fixture)return PauseGlowAlpha(fixture);
        if(_pauseGlowSourceStart!=_pauseGlowStarted)
        {_pauseGlowSourceStart=_pauseGlowStarted;_pauseGlowPhaseEdge=(float)_pauseGlowStarted;}
        return AdvancePauseGlow(ref _pauseGlowPhaseEdge,(float)_shellWall.Elapsed.TotalSeconds);
    }

    /// <summary>The live input axes, in one shape so the frame update and the shell
    /// acceptance drive the same movement consumer.</summary>
    private readonly record struct FreeCameraAxes(bool Forward, bool Backward, bool Left,
        bool Right, bool Up, bool Down, bool Boost)
    {
        public static FreeCameraAxes From(InputState input, KeyboardState keys, bool movementKeys) => new(
            keys.IsKeyDown(Keys.Up) || movementKeys && input.Forward,
            keys.IsKeyDown(Keys.Down) || movementKeys && input.Backward,
            keys.IsKeyDown(Keys.Left) || movementKeys && input.Left,
            keys.IsKeyDown(Keys.Right) || movementKeys && input.Right,
            movementKeys && input.Up, movementKeys && input.Down, input.Boost);
    }

    private void SyncFreeCameraMode()
    {
        if(DriverMapVisible)return;
        bool wantsFree = _driverCameraMode == "Free roaming view";
        if (wantsFree && _freeCameraMode == FreeCameraMode.Off)
            EnterFreeCamera(_freeCameraRememberedMode);
        else if (!wantsFree && _freeCameraMode != FreeCameraMode.Off)
            ExitFreeCamera();
    }

    /// <summary>The camera menu's Free-roaming entry: enter the mode last used in this
    /// session (AVD-5; the entry default is not decoded - see the field comment).</summary>
    internal void EnterFreeCameraFromMenu() => EnterFreeCamera(_freeCameraRememberedMode);

    /// <summary>Session memory of the free-camera mode (Roaming/LockedLook).</summary>
    internal FreeCameraMode FreeCameraRememberedMode => _freeCameraRememberedMode;

    private void EnterFreeCameraRoaming() => EnterFreeCamera(FreeCameraMode.Roaming);
    private void EnterFreeCameraLockedLook() => EnterFreeCamera(FreeCameraMode.LockedLook);

    private void ToggleFreeCameraMode()
    {
        if (_freeCameraMode == FreeCameraMode.Roaming) EnterFreeCameraLockedLook();
        else if (_freeCameraMode == FreeCameraMode.LockedLook) EnterFreeCameraRoaming();
    }

    /// <summary>Enter either free-camera mode from the CURRENT camera pose. The pose is
    /// captured once (for exit restore) and sanitised once (finite position, terrain
    /// clearance, pitch clamp) so mode entry can never leave the camera at a stale
    /// chase/lineside pose or inside geometry.</summary>
    private void EnterFreeCamera(FreeCameraMode mode)
    {
        if (_camera is null || mode == FreeCameraMode.Off)
            return;
        bool entering=_freeCameraMode == FreeCameraMode.Off;
        if (entering)
            _freeCameraRestorePose = _camera.CapturePose();
        _cameraService.Adopt(_camera);
        _cameraService.SetPosition(SaneFreeCameraPosition(_cameraService.Position));
        _cameraService.SetCameraAngle(_cameraService.Yaw, _cameraService.Pitch,
            _cameraService.Zoom);
        _cameraService.UnlockPosition();
        _cameraService.UserSetCameraMode(NativeCameraService.CAMERA_ROAMING);
        _freeCameraMode = mode;
        _freeCameraRememberedMode = mode;
        _driverCameraMode = "Free roaming view";
        CancelFreeCameraGesture();
        _driverCameraDragging = false;
        CursorState = CursorState.Normal;
        _cameraService.ApplyTo(_camera);
        if(entering || !_nativeRoamingCamera.IsAdopted)
        {
            AdoptNativeRoamingPose();
        }
        _nativeRoamingCamera.AutoSteer=mode==FreeCameraMode.Roaming;
        EnsureContinuousMapOwner93();
        // The world-space 3-D compass appears with the view: it starts at the
        // ground point under the view centre and then moves on a ground right-click.
        SyncFreeRoamCompassVisibility();
        _driverNotice = mode == FreeCameraMode.Roaming
            ? "Free roam: right-click or hold a touch on the ground to move. Hold and point to steer; arrow keys look around the fixed compass."
            : "Rotate camera: drag, use the arrow keys or WASD to turn around the fixed compass. The wheel changes distance.";
    }

    /// <summary>Exit either mode and restore the pose that was active before entry. This is
    /// the trap guard: the caller's next mode update may immediately re-derive its own pose
    /// (chase), but no exit path can leave the camera on a stale free pose or a grabbed
    /// cursor.</summary>
    private void ExitFreeCamera()
    {
        ResetContinuousMap93();
        if (_freeCameraMode == FreeCameraMode.Off)
            return;
        _freeCameraMode = FreeCameraMode.Off;
        _cameraService.UnlockPosition();
        CancelFreeCameraGesture();
        _driverCameraDragging = false;
        CursorState = CursorState.Normal;
        _freeRoamCompass.Visible = false;
        if (_camera is not null)
        {
            if (_freeCameraRestorePose is { } pose) _camera.RestorePose(pose);
            _cameraService.PublishMode(_camera, CameraModeOf(_driverCameraMode));
        }
        _freeCameraRestorePose = null;
    }

    private void ResetFreeCameraState()
    {
        ResetCameraPublication98();
        ResetContinuousMap93();
        _mapFollowVehicle98=null;
        _freeCameraMode = FreeCameraMode.Off;
        _freeCameraRememberedMode = FreeCameraMode.Roaming;
        _freeCameraRestorePose = null;
        _cameraService.UnlockPosition();
        CancelFreeCameraGesture();
        _pointerRouter.Clear();
        _driverCameraDragging = false;
        ResetFreeRoamCompass();
    }

    private void CancelFreeCameraGesture()
    {
        bool desktopLook=_freeCameraDesktopLook;
        // A touch train/UI takeover releases input now, but should not snap a
        // moving roaming camera to rest. Lifecycle/focus/explicit OS cancellation
        // and desktop look keep their original immediate-stop behavior.
        bool uiTakeover921=DriverWorldPointerBlocked96||DriverCameraKeyboardBlocked96||_shellSettingsOpen;
        bool soft921=FreeCameraRoaming&&_pointerRouter.IsTouch&&_shellFocus&&
            (!_pointerRouter.Cancelled||uiTakeover921)&&_scene is not null;
        if(soft921)_nativeRoamingCamera.CoastToStop921();else _nativeRoamingCamera.StopTravel();
        _freeCameraButton = null;
        _freeCameraDesktopLook = false;
        // Cancel may also run while another camera mode owns its drag. Only
        // release the common capture flags when this free-roam gesture owned them.
        if(desktopLook){_driverCameraDragging=false;_driverCaptureJustStarted=false;}
        _freeCameraGestureActive = false;
        _freeCameraDragDistance = 0;
        _freeCameraHold.Cancel();
        _freeCameraDestination = null;
        _freeCameraCachedDestination = null;
        _freeCameraTerrainPressElapsed = 0f;
        _freeCameraCompassButton = null;
        _freeCameraCompassDragged = false;
        if ((FreeCameraActive||desktopLook) && CursorState == CursorState.Grabbed)
            SetCameraCursorState83(CursorState.Normal); // Also discard queued captured-look deltas.
    }

    /// <summary>Sanitise a free-camera position: a non-finite camera falls back to the
    /// scene's terrain centre, and a position below the local ground is lifted to walking
    /// height. Outside the loaded terrain the authored position is kept unchanged.</summary>
    private Vector3 SaneFreeCameraPosition(Vector3 position)
    {
        if (!float.IsFinite(position.X) || !float.IsFinite(position.Y) ||
            !float.IsFinite(position.Z))
        {
            Vector3 centre = _scene?.TerrainCentre ?? Vector3.Zero;
            return centre + Vector3.UnitY * 40f;
        }
        if (_scene?.Assets.Terrain.SampleSurfaceHeight(position.X, position.Z) is float floor &&
            position.Y < floor + 1.2f)
            position.Y = floor + 1.8f;
        return position;
    }

    /// <summary>Pointer/touch state for both free modes, read from the one pointer
    /// router so the desktop mouse and the touch backend drive identical consumers.
    /// Terrain roaming retains a clicked
    /// destination, while Rotate uses pointer look through
    /// the same camera service.</summary>
    private void UpdateFreeCameraPointer(float seconds)
    {
        if(ContinuousMapUsesPlanarInput93){CancelFreeCameraGesture();return;}
        bool wasActive = _freeCameraGestureActive;
        // AVD-5: the fixture-aware focus state (ShellFocusChanged) is authoritative for
        // the camera input gate; the raw OS IsFocused would make a scenario window that
        // lost host focus unable to exercise the real gesture path.
        bool cameraBlocked = DriverCameraKeyboardBlocked96 || !_shellFocus || (_debug?.Visible ?? false) ||
            _shellSettingsOpen;
        bool pointerBlocked = DriverWorldPointerBlocked96;
        if (FreeCameraRoaming && pointerBlocked && !cameraBlocked)
        {
            // The pointer cannot retarget over UI. Keep the previously accepted
            // pivot travelling through the ordinary pointer-release path.
            if (_freeCameraButton is not null) ReleaseFreeCameraGesture();
            return;
        }
        bool blocked = cameraBlocked || pointerBlocked;
        if (!FreeCameraActive || blocked)
        {
            // AVD-5: a menu/focus takeover cancels the gesture through the router too,
            // so a held touch cannot resume on the other side of the dialog.
            if (blocked && _freeCameraGestureActive) _pointerRouter.Cancel("ui-blocked");
            CancelFreeCameraGesture();
        }
        else if (_freeCameraButton is { } held && !PointerButtonDown(held))
            ReleaseFreeCameraGesture();
        if (_freeCameraButton is null && !blocked && !_driverDccDragging)
        {
            // Desktop ground travel is secondary click; the touch backend keeps
            // its primary press/hold route. Left-click remains train/UI selection.
            MouseButton dragButton = MouseButton.Right;
            MouseButton? button = null;
            bool touch = false;
            if (_pointerRouter.IsTouch && _pointerRouter.Pressed)
            {
                button = MouseButton.Left;
                touch = true;
            }
            else if (!_pointerRouter.IsTouch &&
                (dragButton == MouseButton.Right ? _pointerRouter.SecondaryPressed : _pointerRouter.Pressed))
                button = dragButton;
            if (button is { } b && UiControlAt(UiPointer) is null && !_shellClickConsumed &&
                (touch ? JunctionArrowAt(UiPointer) is null : JunctionArrowAt(UiPointer) is not { CycleLever98: false }) &&
                TurntableArrowAt(UiPointer)==0 &&
                !TryPickDriverTrain(_pointerRouter.Pixel, out _))
                BeginFreeCameraGesture(b, touch, _pointerRouter.Pixel);
        }
        // Move mode keeps right press/hold/retarget on the shared terrain
        // roamer. Only the explicit Rotate mode transfers a desktop drag to
        // fixed-pivot look; moving the cursor must not silently change modes.
        bool startingDesktopLook = FreeCameraLockedLook && !_pointerRouter.IsTouch && !_freeCameraDesktopLook &&
            _freeCameraButton == MouseButton.Right &&
            (_pointerRouter.Pixel - _freeCameraPointerStart).Length > PointerRouter.CameraGestureSlopPixels;
        if (startingDesktopLook)
        {
            _freeCameraDesktopLook = true;
            _nativeRoamingCamera.StopTravel();
        }
        if(FreeCameraRoaming && !_freeCameraDesktopLook)
        {
            // Original3eb390 repicks on every held dispatch, even at identical
            // pixels: camera motion changes the world point under that pixel.
            if(_freeCameraButton is {} terrainButton)
                AdvanceFreeCameraTerrainGesture(PointerButtonDown(terrainButton),
                    _pointerRouter.Pixel, seconds);
            _driverCameraDragging=false;
            _driverCaptureJustStarted=false;
            SetCameraCursorState83(CursorState.Normal);
            if(_freeCameraGestureActive)_junctionTap.Cancel();
            return;
        }
        if (_freeCameraButton is { } pointerButton)
            _freeCameraHold.Update(PointerButtonDown(pointerButton), seconds);
        Vector2 delta = PointerLookDelta;
        if (_freeCameraButton is not null && !_freeCameraGestureActive &&
            ((_pointerRouter.Pixel - _freeCameraPointerStart).Length >
                PointerRouter.CameraGestureSlopPixels ||
             (_freeCameraHold.Active && delta.LengthSquared > 0f)))
            _freeCameraGestureActive = true;
        _driverCameraDragging = _freeCameraGestureActive;
        _driverCaptureJustStarted = _driverCameraDragging && (!wasActive || startingDesktopLook);
        SetCameraCursorState83(_driverCameraDragging ? CursorState.Grabbed : CursorState.Normal);
        if (!_driverCameraDragging)
            return;
        _freeCameraDragDistance += delta.Length;
        if (_freeCameraDragDistance > PointerRouter.CameraGestureSlopPixels)
            _junctionTap.Cancel();
    }

    /// <summary>Is the held legacy mouse button still down in the pointer router?</summary>
    private bool PointerButtonDown(MouseButton button)
        => button == MouseButton.Right ? _pointerRouter.SecondaryDown : _pointerRouter.Down;

    /// <summary>Look/gesture delta for the active source: the captured desktop cursor
    /// reports its motion as the OS delta (the window position stops changing while
    /// grabbed), a touch finger reports movement between router samples.</summary>
    private Vector2 PointerLookDelta
        => _pointerRouter.IsTouch ? _pointerRouter.Delta : _desktopLookDelta83;

    /// <summary>The live drag consumer used by the frame loop.</summary>
    private void ApplyFreeCameraDrag()
        =>ApplyFreeCameraDrag(PointerLookDelta);

    private void ApplyFreeCameraDrag(Vector2 delta)
    {
        if (!FreeCameraActive || !_freeCameraGestureActive || _driverCaptureJustStarted)
            return;
        // Terrain pointing steers toward the retained world target. It must
        // never also consume mouse deltas as a second look/drag controller.
        if(FreeCameraRoaming && !_freeCameraDesktopLook)return;
        RotateFreeCamera(delta.X,delta.Y);
    }

    /// <summary>Turn the native orbit about its ground pivot.</summary>
    private void RotateFreeCamera(float dx, float dy)
    {
        if (!FreeCameraActive || _camera is null ||
            !float.IsFinite(dx) || !float.IsFinite(dy))
            return;
        _nativeRoamingCamera.Turn(dx*_camera.LookSensitivity,-dy*_camera.LookSensitivity);
        _continuousMap93?.PreferredAngle(_nativeRoamingCamera.Pitch);
        _freeCameraLastNavigationTime=_shellWall.Elapsed.TotalSeconds;
        PublishNativeRoamingCamera(0);
    }

    /// <summary>Arrow keys use the same fixed-pivot look consumer in both modes.
    /// WASD is supplied only in Rotate; terrain travel remains pointer-driven.</summary>
    private void ApplyFreeCameraMovement(FreeCameraAxes axes, float seconds)
    {
        if (!FreeCameraActive || _camera is null || !float.IsFinite(seconds) || seconds <= 0f)
            return;
        float dt = Math.Min(seconds, .1f);
        if (FreeCameraRoaming || FreeCameraLockedLook)
        {
            float rate = 1.4f * dt * (axes.Boost ? 2f : 1f);
            float yaw = 0f, pitch = 0f;
            if (axes.Left) yaw -= rate;
            if (axes.Right) yaw += rate;
            if (axes.Forward) pitch += rate;
            if (axes.Backward) pitch -= rate;
            if (axes.Up) pitch += rate;
            if (axes.Down) pitch -= rate;
            if(yaw!=0 || pitch!=0)
            {
                // Looking must not keep carrying the compass toward an earlier
                // click. A subsequent right-click/held touch resumes travel.
                if(FreeCameraRoaming)_nativeRoamingCamera.StopTravel();
                _nativeRoamingCamera.Turn(yaw,pitch);
                _continuousMap93?.PreferredAngle(_nativeRoamingCamera.Pitch);
            }
            PublishNativeRoamingCamera(dt);
            return;
        }
    }

    private bool SelectFreeCameraDestination(Vector2 screen,bool commit=true)
    {
        if(!TryPickCompassGround(screen,out var point))
        {
            _freeCameraCachedDestination=null;
            return false; // Invalid cached picks cannot replace a valid desired pivot.
        }
        _freeCameraCachedDestination=point;
        if(!commit)return true;
        _freeCameraDestination=point;
        _nativeRoamingCamera.SetTarget(point);
        PlaceFreeRoamCompassAt(point);
        return true;
    }

    private void BeginFreeCameraGesture(MouseButton button,bool touch,Vector2 position)
    {
        _freeCameraButton=button;
        _freeCameraDesktopLook=false;
        _freeCameraGestureActive=false;
        _freeCameraDragDistance=0;
        _freeCameraPointerStart=position;
        _freeCameraLastPointer=position;
        _freeCameraTerrainPressElapsed=0f;
        _freeCameraHold.Begin(touch);
        if(FreeCameraRoaming)
        {
            SelectFreeCameraDestination(position);
            _freeCameraGestureActive=_freeCameraHold.Active;
        }
    }

    private void AdvanceFreeCameraTerrainGesture(bool down,Vector2 position,float seconds)
    {
        if(!down){ReleaseFreeCameraGesture();return;}
        _freeCameraHold.Update(true,seconds);
        if(_pointerRouter.IsTouch)_freeCameraTerrainPressElapsed=(float)_pointerRouter.HeldSeconds;
        else if(float.IsFinite(seconds) && seconds>0f)_freeCameraTerrainPressElapsed+=seconds;
        _freeCameraLastPointer=position;
        // Cache every held dispatch. Native559bd8 commits at elapsed0, then
        // strictly after .15s; Begin already committed the immediate press.
        SelectFreeCameraDestination(position,
            _freeCameraTerrainPressElapsed>NativeRoamingCamera.PointerRetargetDelay);
        _freeCameraGestureActive=_freeCameraHold.Active;
        if(_freeCameraGestureActive)
        {
            if(!_nativeRoamingCamera.TravelEnabled && _freeCameraDestination is {} target)
                _nativeRoamingCamera.SetTarget(target);
            _freeCameraLastNavigationTime=_shellWall.Elapsed.TotalSeconds;
        }
    }

    // Releasing the pointer ends retargeting, not travel to the clicked place.
    // Menus, focus loss, mode changes and Escape use Cancel and stop travel.
    private void ReleaseFreeCameraGesture()
    {
        _freeCameraButton=null;
        _freeCameraDesktopLook=false;
        _freeCameraGestureActive=false;
        _freeCameraHold.Cancel();
        _driverCameraDragging=false;
        _driverCaptureJustStarted=false;
        if(FreeCameraActive)SetCameraCursorState83(CursorState.Normal);
    }

    private void CheckFreeCameraTerrainGestures()
    {
        _shellSettings.FreeCameraKeyboardFly=false;
        _cameraService.SetCameraAngle(_camera!.Yaw,-.6f,_cameraService.Zoom);
        _cameraService.ApplyTo(_camera);
        Vector2 pixel=new(ClientSize.X*.65f,ClientSize.Y*.75f);
        BeginFreeCameraGesture(MouseButton.Right,false,pixel);
        Vector3 before=_camera.Position;
        Vector3? destination=_freeCameraDestination;
        AdvanceFreeCameraTerrainGesture(true,pixel,.1f);
        ApplyFreeCameraMovement(default,.1f);
        RecordShellCheck("terrain hold moves without mouse deltas through the live consumer",
            destination is not null && _camera.Position!=before && _camera.Position==_cameraService.Position,
            "destination="+destination+" position="+_camera.Position);
        AdvanceFreeCameraTerrainGesture(true,pixel,.1f);
        ApplyFreeCameraMovement(default,.1f);
        RecordShellCheck("stationary held cursor repicks after camera movement",
            _freeCameraDestination is not null && _freeCameraDestination!=destination,
            "original GUI held dispatch repicks; desired updates after .15s");
        float heading=_camera.Yaw,tilt=_camera.Pitch;
        ApplyFreeCameraDrag(new Vector2(200,120));
        RecordShellCheck("terrain steering does not also apply mouse-delta look",
            _camera.Yaw==heading && _camera.Pitch==tilt,"large pointer delta, terrain mode");
        AdvanceFreeCameraTerrainGesture(true,pixel+new Vector2(-160,0),.1f);
        RecordShellCheck("moving the cursor retargets the ground and compass",
            _freeCameraDestination is {} next && next!=destination &&
            (new Vector2(next.X,next.Z)-new Vector2(_freeRoamCompass.Position.X,_freeRoamCompass.Position.Z)).Length<.01f,
            "destination="+_freeCameraDestination);
        AdvanceFreeCameraTerrainGesture(false,pixel,0);
        Vector3 pivotBefore=_nativeRoamingCamera.CurrentGroundPivot;
        ApplyFreeCameraMovement(default,.1f);
        RecordShellCheck("release retains travel to the clicked ground point",
            _nativeRoamingCamera.CurrentGroundPivot!=pivotBefore&&_nativeRoamingCamera.TravelEnabled,null);
        BeginFreeCameraGesture(MouseButton.Left,true,pixel);
        pivotBefore=_nativeRoamingCamera.CurrentGroundPivot;
        AdvanceFreeCameraTerrainGesture(true,pixel,.1f);ApplyFreeCameraMovement(default,.1f);
        RecordShellCheck("short touch selects a ground destination",
            _nativeRoamingCamera.CurrentGroundPivot!=pivotBefore&&_nativeRoamingCamera.TravelEnabled,null);
        AdvanceFreeCameraTerrainGesture(true,pixel,.21f);ApplyFreeCameraMovement(default,.1f);
        RecordShellCheck("stationary touch hold moves after the hold delay",
            _nativeRoamingCamera.CurrentGroundPivot!=pivotBefore&&_nativeRoamingCamera.TravelEnabled,null);
        CancelFreeCameraGesture();
        pivotBefore=_nativeRoamingCamera.CurrentGroundPivot;
        float yawBefore=_camera.Yaw;
        ApplyFreeCameraMovement(new(false,false,false,true,false,false,false),.1f);
        RecordShellCheck("roaming arrow look turns while the ground pivot stays fixed",
            _nativeRoamingCamera.CurrentGroundPivot==pivotBefore && _camera.Yaw!=yawBefore &&
            !_nativeRoamingCamera.TravelEnabled,null);
        // Drive the same OpenTK key snapshot and InputState binding as normal play.
        var keys=(KeyboardState)Activator.CreateInstance(typeof(KeyboardState),nonPublic:true)!;
        var setKey=typeof(KeyboardState).GetMethod("SetKeyState",
            System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.Public|System.Reflection.BindingFlags.NonPublic)!;
        setKey.Invoke(keys,new object[]{Keys.W,true});
        var input=new InputState();input.Update(keys);
        RecordShellCheck("roaming ignores WASD but Rotate accepts the same key snapshot",
            FreeCameraAxes.From(input,keys,false)==default && FreeCameraAxes.From(input,keys,true).Forward,null);
        setKey.Invoke(keys,new object[]{Keys.W,false});
        setKey.Invoke(keys,new object[]{Keys.Right,true});input.Update(keys);
        RecordShellCheck("right arrow binds to stationary look in both modes",
            FreeCameraAxes.From(input,keys,false).Right && FreeCameraAxes.From(input,keys,true).Right,null);
    }

    /// <summary>Wheel/camera zoom changes the native requested dolly distance.
    /// Video FOV and script magnification remain untouched.</summary>
    private void ZoomFreeCamera(float steps)
    {
        if (!FreeCameraActive || _camera is null || !float.IsFinite(steps) || steps == 0f)
            return;
        if(!ContinuousCameraInputAllowed93||!BeginContinuousZoom93(null,steps<0))return;
        _nativeRoamingCamera.Zoom(steps*ContinuousZoomBoost93(steps));_continuousMap93?.ReadNativeRequest();
        _freeCameraLastNavigationTime=_shellWall.Elapsed.TotalSeconds;
        PublishNativeRoamingCamera(.1f);
    }

    /// <summary>build93 user request: outward zoom into Map was too slow. Native
    /// Zoom applies 0.1*input^2 of the distance per notch; beyond60m outward
    /// notches use1.3 (~17%), and the Map handover band (>=315m) uses1.5
    /// (~22%) both ways. Ordinary close-range roaming zoom is unchanged.</summary>
    private float ContinuousZoomBoost93(float input)
    {
        float distance=_nativeRoamingCamera.DesiredDollyDistance;
        if(distance>=NativeRoamingCamera.NormalMaximumDollyDistance*.9f)return 1.5f;
        return input<0&&distance>60f?1.3f:1f;
    }

    private void ZoomFreeCameraDesktopWheel83(float steps)
    {
#if TRAINZLAB_ANDROID
        // The shared call site keeps the existing Android/native wheel route;
        // desktop detent normalisation is not a mobile axis-policy change.
        ZoomFreeCamera(steps);
#else
        // GLFW supplies detents, not native continuous-axis amplitudes. Feeding
        // a batched magnitude into native Zoom squares its effect through gain.
        // Bound this desktop adapter only; touch/native Zoom remains unchanged.
        if (!FreeCameraActive || _camera is null || !float.IsFinite(steps) || steps == 0f) return;
        if(!ContinuousCameraInputAllowed93||!BeginContinuousZoom93(null,steps<0))return;
        float remaining = Math.Clamp(steps, -4f, 4f);
        while (remaining != 0f)
        {
            float notch = Math.Clamp(remaining, -1f, 1f);
            _nativeRoamingCamera.Zoom(notch*ContinuousZoomBoost93(notch));
            remaining -= notch;
        }
        _continuousMap93?.ReadNativeRequest();
        _freeCameraLastNavigationTime=_shellWall.Elapsed.TotalSeconds;
        // Let the ordinary update tick do the smoothing/travel exactly once.
        // A wheel burst must not inject several extra .1-second camera ticks.
        PublishNativeRoamingCamera(0);
#endif
    }

    private Camera? PreviewRoamingApproach97f11(Camera camera)
    {
        if (System.Environment.GetEnvironmentVariable("TRAINZLAB_ROSWORTH_APPROACH97F11") == "0" ||
            !FreeCameraRoaming || !_nativeRoamingCamera.IsAdopted) return null;
        var preview = new NativeRoamingCamera { TerrainClearanceHeight = RoamingTerrainClearance };
        if (!preview.Restore(_nativeRoamingCamera.Capture(), out _)) return null;
        for (int n = 0; n < 8; n++) preview.Tick(.05f, TerrainHeightAt);
        return new Camera(preview.Eye, preview.Yaw, preview.Pitch)
        {
            Up = camera.Up, Near = camera.Near, Far = camera.Far,
            FovDegrees = camera.FovDegrees, Zoom = camera.Zoom
        };
    }

    private void PublishNativeRoamingCamera(float seconds)
    {
        if(_camera is null || !_nativeRoamingCamera.IsAdopted)return;
        // Turn updates the orbit immediately; the recovered owner smooths dolly,
        // pivot travel and terrain clearance in its normal per-frame tick.
        EnsureContinuousMapOwner93();var continuous93=_continuousMap93!;continuous93.BeforeNativeTick();
        _nativeRoamingCamera.TerrainClearanceHeight=(eye,radius)=>continuous93.Terrain(RoamingTerrainClearance(eye,radius));
        float preference93=50f;
#if TRAINZLAB_SURVEYOR_90S1
        if(EditorCompassOwner93)preference93=_readSurveyorCompassSpeed93?.Invoke()??50f;
#endif
        _nativeRoamingCamera.Tick(seconds>0?seconds:.000001f,(x,z)=>continuous93.Terrain(TerrainHeightAt(x,z)),preference93,MapViewDollySpeed98(continuous93));
        continuous93.AfterNativeTick(seconds,TerrainHeightAt);
        _cameraService.PublishRoamingPose(_nativeRoamingCamera.Eye,_nativeRoamingCamera.Yaw,_nativeRoamingCamera.Pitch);
        _cameraService.ApplyTo(_camera);
        _camera.StableTransitionView93=continuous93.StableView;
    }

    private float? RoamingTerrainClearance(Vector3 eye,float radius)
    {
        var point=NativeRoamingTerrainClearance.FromRenderer(eye);
        var source=_scene?.Assets.AuthoredTerrain;
#if TRAINZLAB_SURVEYOR_90S1
        var editedBoards = _shellState == ShellStateKind.Surveyor
            ? _surveyorEditor90?.TerrainForDesktop.Current.NativeBoards : null;
#endif
        float? Height(uint sector,Vector3 local)
        {
#if TRAINZLAB_SURVEYOR_90S1
            if (editedBoards is not null)
                return editedBoards.TryGetValue(sector,out var board) ? board.Height(local.X,local.Y) : null;
#endif
            if(source is not null)
                return source.Grids.TryGetValue(sector,out var grid)?grid.Board.Height(local.X,local.Y):null;
            // Old scenes without the source-height sidecar retain a reduced
            // rendered-height adapter, using the same recovered5m footprint.
            return TerrainHeightAt(local.X+(short)sector*720f,
                -(local.Y+(short)(sector>>16)*720f));
        }
        return NativeRoamingTerrainClearance.Maximum(point.Sector,point.Local,radius,Height);
    }

    private void AdoptNativeRoamingPose(Vector3? target=null)
    {
        if(_camera is null || !FreeCameraActive)return;
        Vector3 pivot;
        if(target is {} explicitTarget)pivot=explicitTarget;
        else if(!TryPickCompassGround(new Vector2(ClientSize.X*.5f,ClientSize.Y*.5f),out pivot))
        {
            pivot=_camera.Position+_camera.Forward*40f;
            if(TerrainHeightAt(pivot.X,pivot.Z) is float floor)pivot.Y=floor;
        }
        _nativeRoamingCamera.Adopt(_camera.Position,_camera.Yaw,_camera.Pitch,pivot);
        _nativeRoamingCamera.AutoSteer=FreeCameraRoaming;
        PlaceFreeRoamCompassAt(pivot);
    }
}
