#if TRAINZLAB_SURVEYOR_90S1
using OpenTK.Mathematics;
using OpenTK.Windowing.GraphicsLibraryFramework;
using TrainzLab.Engine.Surveyor.EditorIntegration;
using TrainzLab.Engine.Surveyor.Native;
using TrainzLab.Engine.Surveyor.SceneIntegration;
using TrainzLab.Platform;

namespace TrainzLab.Engine;

/// <summary>build96 (user, 11 Nov 2026): moving around in the Surveyor is the same as moving around in free roam.
/// The Surveyor camera is the same recovered native roaming owner (eased ground pivot, orbit eye, smoothed dolly):
/// desktop right-click/hold travels to the ground point (hold and point to steer), the wheel changes distance,
/// arrow keys turn round the compass, middle-drag orbits, WASD/QE move; on phones one finger pans/holds-to-travel
/// when no tool panel is open, two fingers tilt/twist/pinch (and pan) at any time, exactly like Driver free roam.
/// The original move/rotate pads keep working and now drive the same camera (they did nothing unless the
/// "Use thumbsticks" setting was on). Also: the original menu bar (F2 Driver, Environment), the original Main menu,
/// and the overlays for rulers, placed cameras, selection areas and curve radius.</summary>
public sealed partial class TrainzLabWindow
{
    private readonly NativeRoamingCamera _svRoam96 = new();
    private Vector3 _svRoamEye96 = new(float.NaN);
    private float _svRoamYaw96, _svRoamPitch96;
    private readonly MobileTouchGesture136 _svTouch96 = new();
    private bool _svTouchNav96, _svTouchSingle96, _svTouchPanning96;
    private Vector2 _svTouchPress96, _svTouchLast96;
    private double _svTouchPressTime96;
    private bool _svRightHeld96, _svDirectional96, _svMiddle96;
    private float _svRightHeldSeconds96;
    private Vector2 _svMiddleLast96;
    private double? _svCameraMoveFirstPointer98;
    private const float SurveyorMaxDolly96 = 2000f;

    private bool SurveyorRoamOwnsPose98() => _camera is { } camera && _svRoam96.IsAdopted &&
        !float.IsNaN(_svRoamEye96.X) && (camera.Position - _svRoamEye96).LengthSquared <= 1e-4f &&
        MathF.Abs(camera.Yaw - _svRoamYaw96) <= 1e-4f && MathF.Abs(camera.Pitch - _svRoamPitch96) <= 1e-4f;

    private bool SurveyorRoamAdopt96()
    {
        if (_camera is null) return false;
        if (SurveyorRoamOwnsPose98()) return true;
        Vector3 pivot;
        if (ClientSize.X <= 0 || !TryPickCompassGround(new Vector2(ClientSize.X * .5f, ClientSize.Y * .5f), out pivot) || (pivot - _camera.Position).Length > 600f)
        {
            // Looking at (or above) the horizon: orbit a ground point about 120 m ahead, as free roam does near the camera.
            var flat = new Vector3(_camera.Forward.X, 0, _camera.Forward.Z); if (flat.LengthSquared < 1e-6f) flat = Vector3.UnitX; flat.Normalize();
            pivot = _camera.Position + flat * 120f;
            pivot.Y = TerrainHeightAt(pivot.X, pivot.Z) is float floor ? floor : _camera.Position.Y - 40f;
        }
        if (!_svRoam96.Adopt(_camera.Position, _camera.Yaw, _camera.Pitch, pivot)) return false;
        _svDirectional96 = _svNativeStickTerrain98 = false;
        _svRoam96.AutoSteer = true; _svRoam96.AllowLargeDollyRange = true;
        _svRoamEye96 = _camera.Position; _svRoamYaw96 = _camera.Yaw; _svRoamPitch96 = _camera.Pitch;
        return true;
    }
    private void PublishSurveyorRoam96(float seconds)
    {
        if (_camera is null || !_svRoam96.IsAdopted) return;
        RecoverSurveyorCompass98();
        _svRoam96.TerrainClearanceHeight = (eye, radius) => RoamingTerrainClearance(eye, radius);
        _svRoam96.ImmediateEyeClearance = _surveyorDesktop90?.NativeCameraMoveActive98 == true;
        _svRoam96.Tick(seconds > 0 ? seconds : .000001f,
            _svNativeStickTerrain98 ? SurveyorAnalogHeight98 : TerrainHeightAt, ReadAppliedSurveyorCompassSpeed93());
        if (!float.IsFinite(_svRoam96.Eye.X) || !float.IsFinite(_svRoam96.Eye.Y) || !float.IsFinite(_svRoam96.Eye.Z)) return;
        _camera.Position = _svRoam96.Eye; _camera.Yaw = _svRoam96.Yaw; _camera.Pitch = _svRoam96.Pitch;
        _svRoamEye96 = _camera.Position; _svRoamYaw96 = _camera.Yaw; _svRoamPitch96 = _camera.Pitch;
        _surveyorDesktop90?.PublishNativeCameraMove98(_svRoam96.Eye, _svRoam96.DesiredGroundPivot);
    }

    private bool AdoptSurveyorCameraMove98(SurveyorExtras96.CameraPoint camera)
    {
        if (_camera is null || !SurveyorRoamAdopt96()) return false;
        _svCameraMoveFirstPointer98 = null;
        float distance = SurveyorCameraRecord98.Delta(camera.NativeEye, camera.NativeTarget).Length;
        if (distance > .0001f)
            ApplySurveyorBookmarkOrbit98(new(camera.NativeTarget, distance, camera.Pitch + MathF.PI * .5f,
                -camera.Yaw - MathF.PI * .5f), showCompass: false);
        return true;
    }

    private void RetargetSurveyorCameraMove98(Vector3 point)
    {
        double now = _shellWall.Elapsed.TotalSeconds;
        if (_svCameraMoveFirstPointer98 is double first && now - first <= NativeRoamingCamera.PointerRetargetDelay) return;
        if (!_svRoam96.SetTarget(point)) return;
        _svCameraMoveFirstPointer98 ??= now;
        _svNativeStickTerrain98 = _svDirectional96 = false;
        _svRoam96.AutoSteer = true;
        _surveyorDesktop90?.PublishNativeCameraMove98(_svRoam96.Eye, _svRoam96.DesiredGroundPivot, firstPointerMove: true);
    }

    private void SuspendSurveyorRoamInput98(float seconds, bool advance)
    {
        // UI takes the controls, while the orbit still owns its committed pivot.
        _svRightHeld96 = _svMiddle96 = _svDirectional96 = false;
        _svSticks98.Reset();
        ResetSurveyorTouch97f4();
        if (advance && SurveyorRoamOwnsPose98()) PublishSurveyorRoam96(seconds);
    }

    private void MarkSurveyorNavigation98()
        => _freeCameraLastNavigationTime = _shellWall.Elapsed.TotalSeconds;

    private void SurveyorRoamZoom96(float steps)
    {
        if (!float.IsFinite(steps) || steps == 0 || !SurveyorRoamAdopt96()) return;
        if (steps < 0 && _svRoam96.DesiredDollyDistance >= SurveyorMaxDolly96) return;
        float remaining = Math.Clamp(steps, -4f, 4f);
        while (remaining != 0f) { float notch = Math.Clamp(remaining, -1f, 1f); _svRoam96.Zoom(notch); remaining -= notch; }
        MarkSurveyorNavigation98();
    }
    private void TurnSurveyorRoam98(float yaw, float pitch)
    {
        // Manual look changes the orbit angle while the current pivot keeps
        // approaching the compass. A new travel command may steer again.
        _svRoam96.AutoSteer = false;
        _svRoam96.Turn(yaw, pitch);
        MarkSurveyorNavigation98();
    }
    private bool SurveyorTravelTo96(Vector2 pixel)
    {
        if (!TryPickCompassGround(pixel, out var point) || !SurveyorRoamAdopt96()) return false;
        if (!_svRoam96.SetTarget(point)) return false;
        _svNativeStickTerrain98=false;
        _svRoam96.AutoSteer = true;
        PlaceFreeRoamCompassAt(point); _svDirectional96 = false; return true;
    }
    private void SurveyorPan96(Vector2 fraction)
    {
        if (_camera is null || !SurveyorRoamAdopt96()) return;
        Vector3 offset = MobileFreePan88.OffsetNormalized(fraction, _camera.Right, _camera.Forward);
        if (offset.LengthSquared == 0) return;
        // Relative pan clears the compass timer even if the terrain rejects
        // its new destination. Ground-target taps own their separate refresh.
        _freeCameraLastNavigationTime = double.NegativeInfinity;
        Vector3 origin = _svRoam96.TravelEnabled ? _svRoam96.DesiredGroundPivot : _svRoam96.CurrentGroundPivot, target = origin + offset;
        if (TerrainHeightAt(target.X, target.Z) is not float height || !float.IsFinite(height)) return;
        target.Y = height;
        if (_svRoam96.SetTarget(target))
        {
            _svNativeStickTerrain98 = false;
            _svRoam96.AutoSteer = true;
            PlaceFreeRoamCompassWorldAt98(target, refreshFade: false);
            _svDirectional96 = false;
        }
    }

    /// <summary>Replaces the old WASD/right-look Surveyor camera (UpdateSurveyorCamera90 calls this after its guards).</summary>
    private void UpdateSurveyorRoam96(float seconds, bool cameraButton)
    {
        if (_camera is null) return;
        if (!SurveyorRoamAdopt96()) return;
        float dt = Math.Clamp(seconds, 0, .1f);
        Vector3 move = Vector3.Zero;
        Vector3 flatForward = new(_camera.Forward.X, 0, _camera.Forward.Z), flatRight = new(_camera.Right.X, 0, _camera.Right.Z);
        if (flatForward.LengthSquared > 1e-6f) flatForward.Normalize(); if (flatRight.LengthSquared > 1e-6f) flatRight.Normalize();
        if (KeyboardState.IsKeyDown(Keys.W)) move += flatForward; if (KeyboardState.IsKeyDown(Keys.S)) move -= flatForward;
        if (KeyboardState.IsKeyDown(Keys.A)) move -= flatRight; if (KeyboardState.IsKeyDown(Keys.D)) move += flatRight;
        float yaw = 0, pitch = 0, rate = 1.4f * dt;
        if (KeyboardState.IsKeyDown(Keys.Left)) yaw -= rate; if (KeyboardState.IsKeyDown(Keys.Right)) yaw += rate;
        if (KeyboardState.IsKeyDown(Keys.Up)) pitch += rate; if (KeyboardState.IsKeyDown(Keys.Down)) pitch -= rate;
        if (KeyboardState.IsKeyDown(Keys.E)) SurveyorRoamZoom96(-2f * dt * 5); if (KeyboardState.IsKeyDown(Keys.Q)) SurveyorRoamZoom96(2f * dt * 5);
        if (cameraButton && _surveyorHostCapture90 is { } capture && int.TryParse(capture[14..], System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out int button))
        {
            move += button switch { 0 => flatForward, 1 => -flatForward, 2 => -flatRight, 3 => flatRight, _ => Vector3.Zero };
            if (button == 4) SurveyorRoamZoom96(-dt * 5); if (button == 5) SurveyorRoamZoom96(dt * 5);
            if (button == 6) yaw -= rate; if (button == 7) yaw += rate; if (button == 8) pitch += rate; if (button == 9) pitch -= rate;
            if (button == 10) SurveyorRoamZoom96(dt * 5); if (button == 11) SurveyorRoamZoom96(-dt * 5);
        }
        // Original move/rotate pads: always drive the camera while they are shown.
        if (UiThumbsticksAllowed93 && _surveyorThumbstickProducer93 is { } producer)
        {
            var axes = producer();
            move += SurveyorThumbstickNavigation93.Movement(_camera, axes.Move);
            var look = SurveyorThumbstickNavigation93.LookDelta(axes.Look, seconds);
            if (look != Vector2.Zero) { yaw += look.X * _camera.LookSensitivity; pitch -= look.Y * _camera.LookSensitivity; }
        }
        var analog=SurveyorAnalogAxes98(dt);
        if(analog!=default)
        {
            float inclination=_svRoam96.Pitch+MathF.PI*.5f;
            var step=NativeStickStep98(analog.Move,analog.Look,analog.Zoom,ReadAppliedSurveyorCompassSpeed93(),dt,0f,inclination);
            yaw-=step.Yaw;
            pitch+=step.Inclination-inclination;
            if(step.Zoom!=0)SurveyorRoamZoom96(step.Zoom);
            if(move==Vector3.Zero&&step.Pan!=Vector2.Zero)
            {
                var pivot=_svRoam96.DesiredGroundPivot;
                var pan=NativeStickPan98(new(pivot.X,-pivot.Z),step.Pan,-(_camera.Yaw+MathF.PI*.5f));
                var target=new Vector3(pan.X,pivot.Y,-pan.Y);
                if(SurveyorAnalogHeight98(target.X,target.Z) is float height&&float.IsFinite(height))
                {
                    target.Y=height;
                    if(_svRoam96.SetTarget(target))
                    {
                        _svNativeStickTerrain98=true;
                        _svRoam96.AutoSteer=false;
                        _svDirectional96=false;
                        MarkSurveyorNavigation98();
                    }
                }
            }
        }
        move.Y = 0f;
        if (move.LengthSquared > 1e-6f && dt > 0f)
        {
            move.Normalize();
            // ANG1 0x559840 advances the desired pivot by (2 * compass speed
            // + 10) times dt. Keep the pending increment when input ends.
            float speed = ReadAppliedSurveyorCompassSpeed93();
            var origin = _svDirectional96 ? _svRoam96.DesiredGroundPivot : _svRoam96.CurrentGroundPivot;
            if (TryBoundSurveyorTravel98(origin, origin + move * ((speed + speed + 10f) * dt), out var target) &&
                target != origin && _svRoam96.SetTarget(target))
            {
                _svNativeStickTerrain98 = false;
                _svRoam96.AutoSteer = true;
                _svDirectional96 = true;
                MarkSurveyorNavigation98();
            }
        }
        else _svDirectional96 = false;
        if (yaw != 0 || pitch != 0) TurnSurveyorRoam98(yaw, pitch);
        // Desktop mouse: right press/hold = free-roam travel (hold and point to steer), middle-drag = orbit, wheel = distance.
        if (!_pointerRouter.IsTouch)
        {
            bool overUi = UiControlAt(UiPointer) is not null || SurveyorDialogBlocksWorld97f11;
            if (_pointerRouter.SecondaryPressed && !overUi) { _svRightHeld96 = SurveyorTravelTo96(_pointerRouter.Pixel); _svRightHeldSeconds96 = 0; }
            if (_svRightHeld96)
            {
                if (!_pointerRouter.SecondaryDown || overUi) _svRightHeld96 = false;
                else { _svRightHeldSeconds96 += seconds; if (_svRightHeldSeconds96 > NativeRoamingCamera.PointerRetargetDelay) SurveyorTravelTo96(_pointerRouter.Pixel); }
            }
            if (!MouseState.IsButtonDown(MouseButton.Middle) || overUi) _svMiddle96 = false;
            else if (MouseState.IsButtonPressed(MouseButton.Middle)) _svMiddle96 = true;
            else if (_svMiddle96)
            {
                var delta = MouseState.Position - _svMiddleLast96;
                if (delta != Vector2.Zero)
                    TurnSurveyorRoam98(delta.X * _camera.LookSensitivity, -delta.Y * _camera.LookSensitivity);
            }
            _svMiddleLast96 = MouseState.Position;
            if (MouseState.ScrollDelta.Y != 0 && !overUi) SurveyorRoamZoom96(MouseState.ScrollDelta.Y);
        }
        PublishSurveyorRoam96(seconds);
    }

    /// <summary>Phone touch in the Surveyor, before the editor sees the primary pointer. Returns true when the
    /// touch was a navigation gesture (the editor must not apply a tool).</summary>
    private bool ProcessSurveyorTouch96(SurveyorEditorDesktop desktop)
    {
        var touch = _svTouch96;
        touch.SetViewport91(ClientSize.X, ClientSize.Y); touch.BeginFrame();
        if (_pointerRouter.Cancelled) { touch.Cancel(); _svTouchNav96 = _svTouchSingle96 = _svTouchPanning96 = false; return false; }
        bool any = false;
        foreach (var sample in _pointerRouter.TouchFrame136)
        {
            any = true;
            Vector2 ui = new Vector2(sample.X, sample.Y) / MathF.Max(.1f, _ui!.Scale);
            bool world = !_svMenuOpen93 && _svDialog96?.OpenEnvironmentDrop350 is null &&
                !SurveyorDialogBlocksWorld97f11 && !desktop.ModalOpen &&
                UiControlAt(ui) is null && SurveyorWorldPoint96(ui);
            touch.Accept(sample, world);
        }
        if (HealSurveyorTouch97f4(any)) return false; // build97-fix4: drop a phantom contact with no finger down
        if (!any && touch.Count == 0 && !_svTouchNav96 && !_svTouchSingle96) return false;
        bool singleTouchCamera = desktop.OriginalMode93 && !desktop.WorldOriginToolArmed98 &&
            (!desktop.PanelOpen96 || !desktop.WorldToolArmed98);
        if (touch.SuppressTap)
        {
            if (!_svTouchNav96)
            {
                _svTouchNav96 = true; _svTouchSingle96 = false;
                try { desktop.YieldEditPointerToCamera98(); } catch (Exception error) when (SurveyorInputFailure90(error)) { _shellMessage = error.Message; }
                _surveyorPointer90 = false;
                _surveyorHostCapture90 = null;
                _surveyorRuleTapDialog98 = null;
                _surveyorOrderDrag98 = null;
                _surveyorOrderScroll98 = null;
            }
            if (touch.WorldGestureAllowed && SurveyorRoamAdopt96())
            {
                float span = touch.RoamingSpanLog91;
                if (span > 0 && _svRoam96.DesiredDollyDistance >= SurveyorMaxDolly96) span = 0;
                if (touch.RoamingDeltaY91 != 0 || touch.RoamingTwist91 != 0 || span != 0)
                {
                    if (touch.RoamingDeltaY91 != 0 || touch.RoamingTwist91 != 0)
                        _svRoam96.AutoSteer = false;
                    _svRoam96.ApplyMobileMulti91(touch.RoamingDeltaY91, touch.RoamingTwist91, MathF.Exp(span * (_svRoam96.CurrentDollyDistance > 150f ? 1.6f : 1f)));
                    MarkSurveyorNavigation98();
                }
                if (touch.Count == 1) SurveyorPan96(new(touch.NormalizedDragX91, touch.NormalizedDragY91));
            }
            if (touch.Count == 0) { touch.Cancel(); _svTouchNav96 = false; }
            _shellClickConsumed = true; return true;
        }
        if ((singleTouchCamera || _svTouchSingle96) && (touch.Count == 1 || _svTouchSingle96) && (touch.StartedWorld || _svTouchSingle96))
        {
            Vector2 pixel = _pointerRouter.Pixel;
            if (!_svTouchSingle96) { _svTouchSingle96 = true; _svTouchPanning96 = false; _svTouchPress96 = _svTouchLast96 = pixel; _svTouchPressTime96 = _shellWall.Elapsed.TotalSeconds; }
            if (touch.Count == 1)
            {
                if (!_svTouchPanning96 && (pixel - _svTouchPress96).Length > PointerRouter.CameraGestureSlopPixels) _svTouchPanning96 = true;
                if (_svTouchPanning96)
                {
                    if (ClientSize.X > 0 && ClientSize.Y > 0)
                        SurveyorPan96(new((pixel.X - _svTouchLast96.X) / ClientSize.X, (pixel.Y - _svTouchLast96.Y) / ClientSize.Y));
                }
                else if (_shellWall.Elapsed.TotalSeconds - _svTouchPressTime96 > NativeRoamingCamera.PointerRetargetDelay) SurveyorTravelTo96(pixel);
                _svTouchLast96 = pixel;
            }
            else
            {
                if (!_svTouchPanning96) SurveyorTravelTo96(_svTouchLast96); // a tap travels to the touched ground, like free roam
                _svTouchSingle96 = _svTouchPanning96 = false; touch.Cancel();
            }
            _shellClickConsumed = true; return true;
        }
        if (touch.Count == 0) touch.Cancel();
        return false;
    }
    private bool SurveyorWorldPoint96(Vector2 ui)
    {
        if (_surveyorDesktop90 is not { } desktop) return false;
        if (ui.Y < 36 * SurveyorOriginalDensity93(ShellUiW)) return false; // menu bar
        return !(desktop.OriginalPanelLeft93 > 0 && ui.X >= desktop.OriginalPanelLeft93);
    }

    // ---- desktop services ------------------------------------------------------------------------------------------
    private SurveyorEditorDesktop? _svBound96;
    private void BindSurveyorDesktop96(SurveyorEditorDesktop desktop)
    {
        if (ReferenceEquals(_svBound96, desktop)) return;
        _svBound96 = desktop;
        desktop.CentreRay96 = () => _camera is null || ClientSize.X <= 0 ? null : SurveyorWorldRay.FromCamera(_camera, new(ClientSize.X * .5f, ClientSize.Y * .5f), Vector2.Zero, new(ClientSize.X, ClientSize.Y));
        desktop.ProjectUi96 = ProjectSurveyorUi96;
        desktop.PickSurveyorCoupler98 = PickSurveyorCoupler98;
        desktop.CameraPose96 = () => (_camera?.Position ?? Vector3.Zero, _camera?.Yaw ?? 0, _camera?.Pitch ?? 0);
        desktop.AdoptNativeCameraMove98 = AdoptSurveyorCameraMove98;
        desktop.RetargetNativeCameraMove98 = RetargetSurveyorCameraMove98;
        desktop.CaptureBookmarkCamera98 = CaptureSurveyorBookmark98;
        desktop.RestoreBookmarkCamera98 = RestoreSurveyorBookmark98;
        desktop.OpenDialog96 = OpenSurveyorDialog96;
        desktop.StateRoot96 = () => PlayerDataLayout98.LocalContent(_options.StateDir);
        desktop.InstalledDisplacementAssets98 = _options.AssetsDir;
        desktop.GroundNames96 = key => _surveyorEditor90?.LocalGroundName98(key) ??
            (_surveyorEditor90?.GroundTexturePath94(key) is { Length: > 0 } path ? Path.GetFileNameWithoutExtension(path) : key.ToString());
        desktop.PreviewImage96 = com => SurveyorPreviewName96(desktop, com);
        RefreshSurveyorMinimaps96();
        _svRoamEye96 = new(float.NaN);
    }
    private Vector2? ProjectSurveyorUi96(Vector3 world)
    {
        if (_camera is null || ClientSize.X <= 0 || ClientSize.Y <= 0 || _ui is null) return null;
        var matrix = _camera.ViewMatrix * _camera.ProjectionMatrix((float)ClientSize.X / ClientSize.Y);
        if (!JunctionOverlay.TryProject(matrix, world, ClientSize.X, ClientSize.Y, out var screen, out _)) return null;
        return screen / MathF.Max(.1f, _ui.Scale);
    }

    // ---- F2: save, publish and drive the edited session in Driver ----------------------------------------------------
    private sealed record ManualReviewOffer98(UserNativeEnvelopeResult93 Native,long OfferedAt);
    private sealed record SurveyorManualSave98(string Envelope,long Generation,long EditorRevision,
        UserSessionPublishedRow93? Published=null,ManualReviewOffer98? Review=null);

    private void RetireOldManualReview98()
    {
        if (_svLatestManualSave98 is { Review: { } offer } saved &&
            (_surveyorEditor90?.Revision!=saved.EditorRevision ||
             System.Diagnostics.Stopwatch.GetElapsedTime(offer.OfferedAt).TotalSeconds>=10))
            _svLatestManualSave98=saved with { Review=null };
    }
    private SurveyorManualSave98? _svLatestManualSave98;
    private long _svDriverSaveGeneration98;
    private bool _svDriverPending96;
    private SurveyorEditorSession? _svDriverQueuedEditor98;
    private long _svDriverQueuedRevision98;
    private long _svDriverTapTicks98;
    private bool _svDriverFeedbackPainted98;
    private string? _svDriverEnvelope98;
    private UserSessionPublishedRow93? _svPublished96;
    private UserNativeEnvelopeResult93? _svPublishedReview98;

    private void ClearSurveyorDriverRequest98()
    {
        _svDriverPending96=false;
        _svDriverQueuedEditor98=null;
        _svDriverFeedbackPainted98=false;
        _svDriverEnvelope98=null;
        _svPublished96=null;
        _svPublishedReview98=null;
    }
    private void ReportSurveyorDriverError98(string prefix,Exception error)
    {
        _shellMessage=prefix+error.Message;
        DebugLog.Add(DebugSeverity.Error, "surveyor-driver", _shellMessage + Environment.NewLine + error);
        Console.WriteLine("surveyor-driver: "+_shellMessage);
        if (error is TrainzLab.Engine.Surveyor.SaveIntegration.SurveyorSaveArtifactException
            { InnerException: { } cause } artifact)
        {
            string detail = $"Save {artifact.Phase}: {cause.GetType().Name} (0x{unchecked((uint)cause.HResult):X8}): {cause.Message}";
            DebugLog.Add(DebugSeverity.Warning, "surveyor-save", detail);
            Console.WriteLine("surveyor-save: " + detail);
        }
    }
    private void StartDriverFromSurveyor96()
    {
        if (_surveyorEditor90 is not { } editor || _surveyorDesktop90 is null) return;
        if (editor.HasFault) { _shellMessage = "Repair or discard the failed edit before driving."; return; }
        if (_scene?.Assets.NorthbayFirstSave98 is not null)
        {
            _shellMessage = NorthbayFirstSaveEditor98.LaunchRefusal;
            return;
        }
        if (_svDriverPending96 || _svDriverQueuedEditor98 is not null || _svExitEnvelope98 is not null) return;
        _svDriverQueuedEditor98 = editor;
        _svDriverQueuedRevision98 = editor.Revision;
        _svDriverTapTicks98 = System.Diagnostics.Stopwatch.GetTimestamp();
        _svDriverFeedbackPainted98 = false;
        _svDriverPending96 = true;
        _uiPressedControl = _uiPressActivatedControl = null;
        ResetSteamLoading93();
    }

    private void CaptureSurveyorDriverSave98(SurveyorEditorSession editor)
    {
        if (_shellState != ShellStateKind.Surveyor || !ReferenceEquals(_surveyorEditor90, editor) ||
            _surveyorDesktop90 is not { } desktop || _svExitEnvelope98 is not null) return;
        if (editor.HasFault || editor.Revision != _svDriverQueuedRevision98)
        {
            _shellMessage = "The editor changed before the Driver save. Press F2 again.";
            return;
        }
        try
        {
            using var timing = new LoadTiming("Surveyor F2 save on owner thread");
            if (_surveyorCurrentContent90 is { RouteOnly98: true })
            {
                StartRouteOnlyPlaytest98();
                return;
            }
            if (IsHighlandEditorCheckpoint98())
            {
                if (SaveSurveyorCopy98() is not null)
                    _shellMessage += " " + HighlandEditorCheckpoint98.DriverUnavailable;
                return;
            }
            var previous=_svLatestManualSave98;
            bool reuse=previous is not null && desktop.CanReuseManualSave98(previous.Generation);
            _svDriverEnvelope98=reuse ? previous!.Envelope : SaveSurveyorCopy98();
            if (_svDriverEnvelope98 is null) return;
            // Consume the offer only after this handoff owns an envelope.
            _svLatestManualSave98=null;
            _svPublished96=reuse ? previous!.Published : null;
            _svPublishedReview98=reuse ? previous!.Review?.Native : null;
            _svDriverSaveGeneration98=editor.ManualSaveGeneration93;
            _svDriverPending96=true;
            _shellMessage="Saving and preparing the session for Driver...";
            Console.WriteLine(reuse ? "surveyor-driver: reusing the exact manual save publication."
                : "surveyor-driver: edit saved; reviewing publication.");
        }
        catch (Exception error) when (SurveyorInputFailure90(error))
        { ReportSurveyorDriverError98("Save refused: ",error); }
    }
    private void PumpSurveyorDriver96()
    {
        RetireOldManualReview98();
        if (_svDriverQueuedEditor98 is { } queued)
        {
            if (!_svDriverFeedbackPainted98) return;
            _svDriverQueuedEditor98 = null;
            CaptureSurveyorDriverSave98(queued);
            if (_svDriverEnvelope98 is null) { ClearSurveyorDriverRequest98(); return; }
        }
        if (!_svDriverPending96 || _svPublished96 is not { } row) return;
        var f2Review=_svPublishedReview98;
        ClearSurveyorDriverRequest98();
        try
        {
            if (_surveyorEditor90 is not { HasFault:false, InStroke:false } editor ||
                editor.ManualSaveGeneration93!=_svDriverSaveGeneration98 || editor.HasUnsavedChanges ||
                editor.Authoring93.PreviewActive || _surveyorDesktop90?.HasUnpublishedEditorTools97f11==true)
                throw new InvalidOperationException("New edits were made while publishing; press F2 again.");
            if (row.Session.RouteId == NativeRouteContent111.Rosworth)
                _closedRosworthGeometry97f11 = _surveyorEditor90?.CaptureDriverGeometry97f11();
            _surveyorDiscardAuthorized90 = true;
            BeginShellLoadWithReview98(row.Session,row.ContentIdentity,null,f2Review);
        }
        catch (Exception error) when (SurveyorInputFailure90(error) || error is TaskCanceledException)
        { ReportSurveyorDriverError98("Driver refused: ",error); }
    }

    private void AcknowledgeSurveyorDriverLoading98()
    {
        if (_svDriverQueuedEditor98 is null || _svDriverFeedbackPainted98) return;
        _svDriverFeedbackPainted98 = true;
        Console.WriteLine($"loading: Surveyor F2 tap to Driver loading frame submitted: {System.Diagnostics.Stopwatch.GetElapsedTime(_svDriverTapTicks98).TotalMilliseconds:F1} ms");
    }

    // ---- overlays: rulers, cameras, selection areas, curve radius -------------------------------------------------
    private void SurveyorLine96(Vector2 a, Vector2 b, float width, Vector4 colour)
    {
        var d = b - a; if (d.LengthSquared < 1e-4f) return;
        var n = new Vector2(-d.Y, d.X).Normalized() * (width * .5f);
        _ui!.Triangle(a - n, a + n, b + n, colour); _ui.Triangle(a - n, b + n, b - n, colour);
    }
    private float SurveyorGround96(float east, float north) => TerrainHeightAt(east, -north) ?? 0;
    private void SurveyorWorldPath96(IReadOnlyList<Vector3> points, float width, Vector4 colour)
    {
        Vector2? last = null;
        foreach (var p in points)
        {
            var s = ProjectSurveyorUi96(p);
            if (s is { } now && last is { } previous) SurveyorLine96(previous, now, width, colour);
            last = s;
        }
    }
    private void SurveyorBoxOutline96(Vector2 a, Vector2 b, Vector4 colour, float density)
    {
        var points = new List<Vector3>();
        void Edge(Vector2 from, Vector2 to)
        {
            int steps = Math.Max(1, (int)((to - from).Length / 10f));
            for (int i = 0; i <= steps; i++) { var p = Vector2.Lerp(from, to, i / (float)steps); points.Add(new(p.X, SurveyorGround96(p.X, p.Y) + .6f, -p.Y)); }
        }
        Edge(new(a.X, a.Y), new(b.X, a.Y)); Edge(new(b.X, a.Y), new(b.X, b.Y)); Edge(new(b.X, b.Y), new(a.X, b.Y)); Edge(new(a.X, b.Y), new(a.X, a.Y));
        SurveyorWorldPath96(points, 2.2f * density, colour);
    }
    internal static string SurveyorRulerLabel97f11(Vector3 a, Vector3 b, int scale, bool imperial)
    {
        // ARM 0x158520 uses north, east, height order, reciprocal sqrt,
        // then the working-scale conversion at 0x89b038.
        static float AxisDifference(float first, float second)
        {
            float aBoard = MathF.Floor(first / 720f);
            float bBoard = MathF.Floor(second / 720f);
            float aLocal = first - aBoard * 720f;
            float bLocal = second - bBoard * 720f;
            return aLocal - (bLocal + (bBoard - aBoard) * 720f);
        }
        float north = AxisDifference(-a.Z, -b.Z), east = AxisDifference(a.X, b.X), height = a.Y - b.Y;
        float square = north * north + east * east + height * height;
        float metres = square == 0 ? 0 : square * (1f / MathF.Sqrt(square));
        var row = SurveyorScaleRows97f11[scale];
        float amount = metres / BitConverter.UInt32BitsToSingle(row.ScaleBits);
        if (imperial) amount *= BitConverter.UInt32BitsToSingle(0x4051f948);
        var format = SurveyorDialogs96.Strings[imperial ? "$conv_fmt_scale_text_feet" : "$conv_fmt_scale_text_metres"];
        return format.Replace("$(AMOUNT)", amount.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture), StringComparison.Ordinal)
            .Replace("$(SCALE)", SurveyorDialogs96.Strings[row.Label], StringComparison.Ordinal);
    }

    private void DrawSurveyorOverlays96(SurveyorEditorDesktop desktop, float density)
    {
        if (_ui is null || _camera is null) return;
        DrawSurveyorBrush98(desktop,density);
        var extras = desktop.Extras96;
        var yellow = new Vector4(1f, .86f, .25f, 1f); var white = Vector4.One;
        foreach (var ruler in desktop.DisplayRulers96())
        {
            var a = SurveyorExtras96.V(ruler.A); var b = SurveyorExtras96.V(ruler.B);
            if(_surveyorWorldHelpers98 is not { RulerTriangles:>0 })DrawSurveyorRulerRibbon98(a,b);
            var anchor = Vector3.Lerp(a, b, .5f);
            if ((a - _camera.Position).LengthSquared < (anchor - _camera.Position).LengthSquared) anchor = a;
            if ((b - _camera.Position).LengthSquared < (anchor - _camera.Position).LengthSquared) anchor = b;
            anchor.Y = (TerrainHeightAt(anchor.X, anchor.Z) ?? anchor.Y) + 2;
            if (ProjectSurveyorUi96(anchor) is { } mid)
            {
                float run = new Vector2(b.X - a.X, b.Z - a.Z).Length;
                string scaleName = extras.Names.GetValueOrDefault("route:scale", "");
                int scale = uint.TryParse(extras.Names.GetValueOrDefault("route:scaleIndex"), out uint index) &&
                    index < SurveyorScaleRows97f11.Length ? (int)index :
                    Math.Max(0, Array.FindIndex(SurveyorScaleRows97f11, row =>
                        SurveyorDialogs96.Strings.GetValueOrDefault(row.Label, row.Label) == scaleName));
                string label = SurveyorRulerLabel97f11(a, b, scale,
                    extras.Names.GetValueOrDefault("route:units", "metric") == "imperial");
                if (run > 1)
                    label += "  " + ((b.Y - a.Y) / run * 100).ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + "%";
                float tw = _ui.AndroidTextWidth(label, density * .8f);
                _ui.Rect(mid.X - tw / 2 - 4 * density, mid.Y - 20 * density, tw + 8 * density, 16 * density, new Vector4(0, 0, 0, .6f));
                _ui.AndroidText(mid.X - tw / 2, mid.Y - 19 * density, label, white, density * .8f);
            }
        }
        for (int i = 0; i < desktop.CameraPoints98.Count; i++)
        {
            var camera = desktop.CameraPoints98[i];
            if (ProjectSurveyorUi96(SurveyorExtras96.V(desktop.DisplayCameraPosition96(i))) is not { } s) continue;
            float size = 22 * density;
            if(_surveyorWorldHelpers98 is not { CameraMeshesDrawn:>0 })
            {
                if (Art("hud_sv96_cameraview_icon.png") is { } icon) _ui.Image(icon, s.X - size / 2, s.Y - size / 2, size, size, Vector4.One);
                else _ui.Rect(s.X - size / 2, s.Y - size / 2, size, size, new Vector4(.2f, .5f, .9f, .9f));
            }
            string type = SurveyorExtras96.CameraTypes[Math.Clamp(camera.Type, 0, SurveyorExtras96.CameraTypes.Length - 1)];
            _ui.AndroidText(s.X + size / 2 + 2 * density, s.Y - 8 * density, type, white, density * .7f);
        }
        if (desktop.Selection96 is { } sel) SurveyorBoxOutline96(sel.A, sel.B, desktop.SelectionKind96 == "disp" ? new Vector4(.4f, .8f, 1f, 1f) : desktop.SelectionKind96 == "paint" ? new Vector4(.5f, 1f, .4f, 1f) : yellow, density);
        if (desktop.PastePreview98 is { } paste) SurveyorBoxOutline96(paste.A, paste.B, yellow, density);
        if (desktop.BoxDrag96 is { } start) SurveyorBoxOutline96(new(MathF.Min(start.X, desktop.BoxDragEnd96.X), MathF.Min(start.Y, desktop.BoxDragEnd96.Y)), new(MathF.Max(start.X, desktop.BoxDragEnd96.X), MathF.Max(start.Y, desktop.BoxDragEnd96.Y)), white, density);
        if (desktop.CurveRadius96 is { } curve && ProjectSurveyorUi96(curve.Point + Vector3.UnitY * 2) is { } cs)
        {
            string label = curve.Radius >= 100000 ? "Straight" : "R " + curve.Radius.ToString("0", System.Globalization.CultureInfo.InvariantCulture) + " m";
            float tw = _ui.AndroidTextWidth(label, density);
            _ui.Rect(cs.X - tw / 2 - 5 * density, cs.Y - 24 * density, tw + 10 * density, 20 * density, new Vector4(0, 0, 0, .7f));
            _ui.AndroidText(cs.X - tw / 2, cs.Y - 22 * density, label, yellow, density);
        }
    }

    private UiImage? SurveyorPreview96(string name) => name.StartsWith("sv96p:", StringComparison.Ordinal) ? SurveyorPreviewImage96(name) : null;

    // ---- menu bar: Environment button --------------------------------------------------------------------------------
    private void DrawSurveyorEnvironmentButton96(float w, float d)
    {
        var c = _shellControls.FirstOrDefault(v => v.Id == "editor-host:sv96-environment");
        if (c is null) return;
        bool hot = UiHover(c) || UiDown(c);
        SkinSlice("hud_elements.png", c.X, c.Y, c.W, c.H, hot ? 21 : 0, 75, 21, 21, 4, 4, 5, 5, d);
        float tw = _ui!.AndroidTextWidth("Environment", d);
        _ui.AndroidText(c.X + (c.W - tw) / 2, c.Y + 4 * d, "Environment", Vector4.One, d);
    }
}
#endif
