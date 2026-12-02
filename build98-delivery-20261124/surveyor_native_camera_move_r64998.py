"""Supplier edits added with wq.py."""

edit('SurveyorNativeCameraEdit98.cs', r'''        internal static SurveyorNativeCoordinate Coordinate(Vector3 world)
        {
            if (!float.IsFinite(world.X) || !float.IsFinite(world.Y) || !float.IsFinite(world.Z))
                throw new ArgumentException("Camera coordinate must be finite.");
            double sx = Math.Floor(world.X / 720d), sy = Math.Floor(-world.Z / 720d);
            float east = (float)(world.X - sx * 720d), north = (float)(-world.Z - sy * 720d);''',
    r'''        internal static SurveyorNativeCoordinate Coordinate(Vector3 world) => Coordinate(world.X, -world.Z, world.Y);

        internal static Vector3 Delta(SurveyorNativeCoordinate from, SurveyorNativeCoordinate to) =>
            new((to.SectorX - from.SectorX) * 720f + (to.X - from.X), to.Z - from.Z,
                -((to.SectorY - from.SectorY) * 720f + (to.Y - from.Y)));

        internal static SurveyorNativeCoordinate MoveEye(SurveyorNativeCoordinate eye, SurveyorNativeCoordinate target)
        {
            // ANG1 0x48385c backs the actor two metres away from the aim, using
            // the view eye as the start. Add in the eye's sector before wrapping.
            var direction = Delta(eye, target);
            float square = direction.Z * direction.Z + direction.X * direction.X + direction.Y * direction.Y;
            if (square == 0f) return eye;
            var unit = direction * (1f / MathF.Sqrt(square));
            return Coordinate(eye.SectorX * 720d + (eye.X - (unit.X + unit.X)),
                eye.SectorY * 720d + (eye.Y + (unit.Z + unit.Z)), eye.Z - (unit.Y + unit.Y));
        }

        private static SurveyorNativeCoordinate Coordinate(double worldEast, double worldNorth, float height)
        {
            if (!double.IsFinite(worldEast) || !double.IsFinite(worldNorth) || !float.IsFinite(height))
                throw new ArgumentException("Camera coordinate must be finite.");
            double sx = Math.Floor(worldEast / 720d), sy = Math.Floor(worldNorth / 720d);
            float east = (float)(worldEast - sx * 720d), north = (float)(worldNorth - sy * 720d);''')

edit('SurveyorNativeCameraEdit98.cs', r'''            return SurveyorNativeCoordinate.FromLocal((short)sx, (short)sy, east, north, world.Y);''',
    r'''            return SurveyorNativeCoordinate.FromLocal((short)sx, (short)sy, east, north, height);''')

edit('SurveyorNativeCameraEdit98.cs', r'''                Change(session ? Domain.Session : Domain.Route, "Move camera",
                    () => source.MoveCamera98(id, camera with { Eye = position, Target = target }));''',
    r'''                ChangeCameraPose98(session, id, camera with { Eye = position, Target = target });''')

edit('SurveyorNativeCameraEdit98.cs', r'''                Change(session ? Domain.Session : Domain.Route, "Delete camera", () => source.DeleteCamera98(id));
        }''',
    r'''                Change(session ? Domain.Session : Domain.Route, "Delete camera", () => source.DeleteCamera98(id));
        }

        internal void MoveCameraFromTerrain98(bool session, uint id, SurveyorNativeCoordinate eye, SurveyorNativeCoordinate target)
        {
            Ready();
            var camera = Source(session).ReadCamera98(id);
            Destination(session, camera.Layer);
            LoadedPosition(target);
            if (eye != camera.Eye || target != camera.Target)
                ChangeCameraPose98(session, id, camera with { Eye = eye, Target = target });
        }

        private void ChangeCameraPose98(bool session, uint id, SurveyorCameraFrame98 camera) =>
            Change(session ? Domain.Session : Domain.Route, "Move camera", () => Source(session).MoveCamera98(id, camera));''')

edit('SurveyorNativeCameraEdit98.cs', r'''        private void BeginCameraMove98(int index)
        {''',
    r'''        internal bool NativeCameraMoveActive98 { get; private set; }
        internal Func<SurveyorExtras96.CameraPoint, bool>? AdoptNativeCameraMove98 { get; set; }
        internal Action<Vector3>? RetargetNativeCameraMove98 { get; set; }
        private (SurveyorNativeCoordinate Eye, SurveyorNativeCoordinate Target)? _cameraDraftNativePose98;

        internal void PublishNativeCameraMove98(Vector3 eye, Vector3 target, bool firstPointerMove = false)
        {
            if (!NativeCameraMoveActive98 || (!firstPointerMove && !_cameraDraftNativePose98.HasValue)) return;
            var aim = SurveyorCameraRecord98.Coordinate(target);
            var actorEye = SurveyorCameraRecord98.MoveEye(SurveyorCameraRecord98.Coordinate(eye), aim);
            _cameraDraftNativePose98 = (actorEye, aim);
            _cameraDraftPosition96 = [actorEye.SectorX * 720f + actorEye.X, actorEye.Z, -(actorEye.SectorY * 720f + actorEye.Y)];
        }

        private void ClearNativeCameraMove98()
        {
            NativeCameraMoveActive98 = false;
            _cameraDraftNativePose98 = null;
        }

        private void BeginCameraMove98(int index)
        {''')

edit('SurveyorNativeCameraEdit98.cs', r'''            if (camera.NativeId.HasValue) _editor.RequireCameraLayerEditable98(camera.NativeSession, camera.NativeLayer);
            _cameraDrag96 = index;''',
    r'''            if (camera.NativeId.HasValue)
            {
                _editor.RequireCameraLayerEditable98(camera.NativeSession, camera.NativeLayer);
                if (AdoptNativeCameraMove98?.Invoke(camera) != true)
                {
                    Status = "Surveyor camera is unavailable.";
                    return;
                }
                CameraType96 = camera.Type;
                NativeCameraMoveActive98 = true;
            }
            _cameraDrag96 = index;''')

edit('SurveyorEditorDesktop.Tools96.cs', r'''        finally { _rulerDraft96 = null; _cameraDraftPosition96 = null; _pointer96 = false;''',
    r'''        finally { ClearNativeCameraMove98(); _rulerDraft96 = null; _cameraDraftPosition96 = null; _pointer96 = false;''')

edit('SurveyorEditorDesktop.Tools96.cs', r'''            if (_waterBody96 is not null) WaterHeight = _waterHeightBeforeMove98;
            _rulerDraft96 = null; _cameraDraftPosition96 = null; _pointer96 = false;''',
    r'''            if (_waterBody96 is not null) WaterHeight = _waterHeightBeforeMove98;
            ClearNativeCameraMove98();
            _rulerDraft96 = null; _cameraDraftPosition96 = null; _pointer96 = false;''')

edit('SurveyorEditorDesktop.Tools96.cs', r'''            case "MCAM":
            {
                if (!moved) return;
                var hit = Hit96(ray); if (hit is null || _cameraDrag96 < 0 || _cameraDrag96 >= CameraPoints98.Count) return;
                _cameraDraftPosition96 = SurveyorExtras96.A(hit.Position + Vector3.UnitY * 3f); return;
            }''',
    r'''            case "MCAM":
            {
                if (!moved && !_cameraDraftNativePose98.HasValue) return;
                var hit = Hit96(ray); if (hit is null || _cameraDrag96 < 0 || _cameraDrag96 >= CameraPoints98.Count) return;
                if (NativeCameraMoveActive98) RetargetNativeCameraMove98?.Invoke(hit.Position);
                else _cameraDraftPosition96 = SurveyorExtras96.A(hit.Position + Vector3.UnitY * 3f);
                return;
            }''')

edit('SurveyorEditorDesktop.Tools96.cs', r'''            var camera = CameraPoints98[_cameraDrag96];
            if (!position.AsSpan().SequenceEqual(camera.Position)) MoveCamera98(camera, position);''',
    r'''            var camera = CameraPoints98[_cameraDrag96];
            if (_cameraDraftNativePose98 is { } nativePose && camera.NativeId is uint id)
                _editor.MoveCameraFromTerrain98(camera.NativeSession, id, nativePose.Eye, nativePose.Target);
            else if (!position.AsSpan().SequenceEqual(camera.Position)) MoveCamera98(camera, position);''')

edit('NativeRoamingCamera.cs', r'''    public Func<Vector3, float, float?>? TerrainClearanceHeight { get; set; }
''',
    r'''    public Func<Vector3, float, float?>? TerrainClearanceHeight { get; set; }

    // The Surveyor Camera Move flag (+0x6c) bypasses eye clearance blending.
    internal bool ImmediateEyeClearance { get; set; }
''')

edit('NativeRoamingCamera.cs', r'''        float blend = _smoothedEyeHeight < minimum ? .3f : .1f;''',
    r'''        float blend = ImmediateEyeClearance ? 1f : _smoothedEyeHeight < minimum ? .3f : .1f;''')

edit('TrainzLabWindow.Surveyor96.cs', r'''using TrainzLab.Engine.Surveyor.EditorIntegration;
using TrainzLab.Engine.Surveyor.SceneIntegration;''',
    r'''using TrainzLab.Engine.Surveyor.EditorIntegration;
using TrainzLab.Engine.Surveyor.Native;
using TrainzLab.Engine.Surveyor.SceneIntegration;''')

edit('TrainzLabWindow.Surveyor96.cs', r'''    private Vector2 _svMiddleLast96;
    private const float SurveyorMaxDolly96 = 2000f;''',
    r'''    private Vector2 _svMiddleLast96;
    private double? _svCameraMoveFirstPointer98;
    private const float SurveyorMaxDolly96 = 2000f;''')

edit('TrainzLabWindow.Surveyor96.cs', r'''        _svRoam96.TerrainClearanceHeight = (eye, radius) => RoamingTerrainClearance(eye, radius);
        _svRoam96.Tick''',
    r'''        _svRoam96.TerrainClearanceHeight = (eye, radius) => RoamingTerrainClearance(eye, radius);
        _svRoam96.ImmediateEyeClearance = _surveyorDesktop90?.NativeCameraMoveActive98 == true;
        _svRoam96.Tick''')

edit('TrainzLabWindow.Surveyor96.cs', r'''        _camera.Position = _svRoam96.Eye; _camera.Yaw = _svRoam96.Yaw; _camera.Pitch = _svRoam96.Pitch;
        _svRoamEye96 = _camera.Position; _svRoamYaw96 = _camera.Yaw; _svRoamPitch96 = _camera.Pitch;
    }
    private void SuspendSurveyorRoamInput98''',
    r'''        _camera.Position = _svRoam96.Eye; _camera.Yaw = _svRoam96.Yaw; _camera.Pitch = _svRoam96.Pitch;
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

    private void SuspendSurveyorRoamInput98''')

edit('TrainzLabWindow.Surveyor96.cs', r'''        desktop.CameraPose96 = () => (_camera?.Position ?? Vector3.Zero, _camera?.Yaw ?? 0, _camera?.Pitch ?? 0);
        desktop.CaptureBookmarkCamera98''',
    r'''        desktop.CameraPose96 = () => (_camera?.Position ?? Vector3.Zero, _camera?.Yaw ?? 0, _camera?.Pitch ?? 0);
        desktop.AdoptNativeCameraMove98 = AdoptSurveyorCameraMove98;
        desktop.RetargetNativeCameraMove98 = RetargetSurveyorCameraMove98;
        desktop.CaptureBookmarkCamera98''')

edit('TrainzLabWindow.SurveyorEditor90.cs', r'''            if(pressed)
            {
                if (desktop.BeginAdvancedFilterDrag98(ui.X,ui.Y,_shellWall.Elapsed.TotalSeconds)) return;
                _surveyorPointer90=desktop.PointerDown(ui.X,ui.Y,ray);
            }
            else if(down&&_surveyorPointer90)desktop.PointerMove96(ui.X,ui.Y,ray);''',
    r'''            bool nativeCameraPointerCovered = desktop.NativeCameraMoveActive98 && (host is not null || !SurveyorWorldPoint96(ui));
            if(pressed)
            {
                if (desktop.BeginAdvancedFilterDrag98(ui.X,ui.Y,_shellWall.Elapsed.TotalSeconds)) return;
                _surveyorPointer90=desktop.PointerDown(ui.X,ui.Y,ray);
            }
            else if(down&&_surveyorPointer90&&!nativeCameraPointerCovered)desktop.PointerMove96(ui.X,ui.Y,ray);''')

edit('TrainzLabWindow.SurveyorEditor90.cs', r'''                if (_surveyorPointer90 && !filterDrop) desktop.PointerRelease97f11(ui.X, ui.Y, ray);
                _surveyorPointer90 = false;''',
    r'''                if (_surveyorPointer90 && !filterDrop)
                {
                    if (nativeCameraPointerCovered) desktop.PointerUp();
                    else desktop.PointerRelease97f11(ui.X, ui.Y, ray);
                }
                _surveyorPointer90 = false;''')

edit('NativeRoamingCamera.cs', r'''        float blend = ImmediateEyeClearance ? 1f : _smoothedEyeHeight < minimum ? .3f : .1f;
        _smoothedEyeHeight += (wanted-_smoothedEyeHeight)*blend;''',
    r'''        if (ImmediateEyeClearance) _smoothedEyeHeight = wanted;
        else
        {
            float blend = _smoothedEyeHeight < minimum ? .3f : .1f;
            _smoothedEyeHeight += (wanted-_smoothedEyeHeight)*blend;
        }''')
