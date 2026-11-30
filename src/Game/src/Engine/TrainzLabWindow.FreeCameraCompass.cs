using OpenTK.Mathematics;
using OpenTK.Windowing.GraphicsLibraryFramework;

namespace TrainzLab.Engine;

/// <summary>Window wiring for the original free-roam world-space compass tool.
///
/// <para>The tool is the shipped Surveyor 3-D view compass (<see cref="FreeRoamCompass"/>):
/// a translucent yellow rose with N/E/S/W lying flat on the ground (N is world
/// north) plus the upright green Z-axis marker standing on its centre. It is
/// visible only while the Free-roaming view owns the camera (both the moving roam
/// and the locked-position look). On entry it appears on open ground near the
/// camera, clear of the consist and the rails; a right-click on the ground then
/// selects the terrain movement destination. Moving the held pointer retargets it;
/// Rotate retains primary-click/tap-to-place without translation.</para>
///
/// <para>Decode note: the shipped Surveyor settings register exactly these controls
/// - <c>show-compass/</c> ("Show compass in 3D view", default on),
/// <c>compass-speed/</c> (0..100, default 50; the original turns the compass
/// toward a new orientation at that speed - Decode) and <c>compass-movement-style/</c> ("Compass
/// movement (keys, mouse.)", desktop only). The mobile free-camera HUD carries no
/// compass bitmap of its own; the HUD rose the port drew in r8
/// (<c>Surveyor/GUI/Minimap_Compass.tga</c>, the minimap panel's rose) was the
/// wrong element for this view and is no longer drawn in driver free-roam.</para></summary>
public sealed partial class TrainzLabWindow
{
    private readonly FreeRoamCompass _freeRoamCompass = new();
    private MouseButton? _freeCameraCompassButton;
    private Vector2 _freeCameraCompassPressPosition;
    private bool _freeCameraCompassDragged;
    private int _freeCameraCompassPlaces;
    private double _freeCameraLastNavigationTime=double.NegativeInfinity;
    private TerrainNavigation? _freeCameraTerrainPicker;
    private TrainzLab.Assets.TerrainData? _freeCameraTerrainPickSource;

    /// <summary>Left-click / tap-to-move threshold in pixels, matching the camera
    /// gesture's own tap discrimination so a turn drag never moves the tool.</summary>
    private const float FreeCameraCompassTapSlop = 3f;

    // -------------------------------------------------------------- acceptance
    internal bool FreeRoamCompassVisible => _freeRoamCompass.Visible;
    internal bool FreeRoamCompassPlaced => _freeRoamCompass.Placed;
    internal bool FreeRoamCompassDrawn => _freeRoamCompass.Drawn;
    internal bool FreeRoamCompassOccluded => _freeRoamCompass.Occluded;
    internal Vector3 FreeRoamCompassPosition => _freeRoamCompass.Position;
    internal Vector3 FreeRoamCompassArrowBase => _freeRoamCompass.ArrowBase;
    internal Vector3 FreeRoamCompassArrowTop => _freeRoamCompass.ArrowTop;
    internal float FreeRoamCompassRoseNorthZ => _freeRoamCompass.RoseNorthZ;
    internal float FreeRoamCompassRoseSouthZ => _freeRoamCompass.RoseSouthZ;
    internal float FreeRoamCompassRoseEastX => _freeRoamCompass.RoseEastX;
    internal float FreeRoamCompassRoseWestX => _freeRoamCompass.RoseWestX;
    internal int FreeRoamCompassRoseVertexHash => _freeRoamCompass.RoseVertexHash;
    internal float FreeRoamCompassGroundError => _freeRoamCompass.MaxGroundError;
    internal float FreeRoamCompassVertexHeightRange => _freeRoamCompass.VertexHeightRange;
    internal float FreeRoamCompassTerrainHeightRange => _freeRoamCompass.TerrainHeightRange;
    internal float FreeRoamCompassDiameter => _freeRoamCompass.GroundDiameter;
    internal float FreeRoamCompassLift => _freeRoamCompass.GroundLift;
    internal int FreeRoamCompassTriangleCount => _freeRoamCompass.TriangleCount;
    internal int FreeRoamCompassPlaceCount => _freeCameraCompassPlaces;
    internal bool FreeRoamCompassDepthTest => _freeRoamCompass.DepthTestEnabled;
    internal bool FreeRoamCompassDepthWrite => _freeRoamCompass.DepthWriteEnabled;
    internal bool FreeRoamCompassAssetsBound =>
        _freeRoamCompass.RingTextureBound && _freeRoamCompass.ArrowTextureBound;
    internal static string FreeRoamCompassRingAsset => FreeRoamCompass.RingAssetFile;
    internal static string FreeRoamCompassNorthArrowAsset => FreeRoamCompass.NorthArrowAssetFile;

    internal float? FreeRoamCompassTerrainHeight(float x, float z) => TerrainHeightAt(x, z);

    /// <summary>The decoded line-of-sight predicate, exposed to the acceptance so a
    /// blocked and a clear placement can both be proved.</summary>
    internal bool FreeRoamCompassSightBlocked(Vector3 eye, Vector3 point)
        => FreeRoamCompass.SightBlocked(eye, point, TerrainHeightAt,
            _freeRoamCompass.GroundDiameter * .5f);

    private float? TerrainHeightAt(float x, float z)
    {
#if TRAINZLAB_SURVEYOR_90S1
        if (_shellState == ShellStateKind.Surveyor && _surveyorEditor90 is { } editor)
            return editor.TerrainForDesktop.Current.Terrain.SampleSurfaceHeight(x, z);
#endif
        return _scene?.Assets.Terrain.SampleSurfaceHeight(x, z);
    }

    // ------------------------------------------------------------------ input
    /// <summary>Per-frame left-click handling for the world compass. A press starts
    /// a candidate placement; moving past the tap slop turns it into a camera drag
    /// (already handled by <see cref="UpdateFreeCameraPointer"/>) and never places
    /// the tool. Release without a drag places it at the terrain point under the
    /// pointer.</summary>
    private void UpdateFreeRoamCompassPointer()
    {
        if(ContinuousMapUsesPlanarInput93)
        {_freeCameraCompassButton=null;_freeCameraCompassDragged=false;return;}
        // Terrain movement selects and retains the compass destination on press/hold.
        // The release-only primary-click/tap placer belongs to Rotate.
        if(FreeCameraRoaming)return;
        if (!FreeCameraActive)
        {
            _freeCameraCompassButton = null;
            _freeCameraCompassDragged = false;
            return;
        }
        bool blocked = DriverCameraKeyboardBlocked96 || DriverWorldPointerBlocked96 || !_shellFocus || (_debug?.Visible ?? false) ||
            _shellSettingsOpen;
        bool overUi = _ui is not null && UiControlAt(UiPointer) is not null;
        // AVD-5: compass placement comes from the same pointer router as the camera and
        // HUD, so a touch tap in Rotate mode places the tool exactly like a left click.
        bool pressed = !blocked && !overUi && !_shellClickConsumed && _pointerRouter.Pressed;
        bool down = !blocked && _pointerRouter.Down;
        FreeRoamCompassPointer(pressed, down, _pointerRouter.Pixel);
    }

    /// <summary>The one press/release consumer, shared by the live mouse path and the
    /// scenario fixture so a check never drives a test-only setter.</summary>
    private void FreeRoamCompassPointer(bool pressed, bool down, Vector2 position)
    {
        if (!FreeCameraActive)
        {
            _freeCameraCompassButton = null;
            _freeCameraCompassDragged = false;
            return;
        }
        if (pressed)
        {
            _freeCameraCompassButton = MouseButton.Left;
            _freeCameraCompassPressPosition = position;
            _freeCameraCompassDragged = false;
            return;
        }
        if (_freeCameraCompassButton is null)
            return;
        if ((position - _freeCameraCompassPressPosition).Length > FreeCameraCompassTapSlop)
            _freeCameraCompassDragged = true;
        if (down)
            return;
        _freeCameraCompassButton = null;
        if (_freeCameraCompassDragged)
            return;
        PlaceFreeRoamCompassAtScreen(position);
    }

    // -------------------------------------------------------------- placement
    /// <summary>Place the tool at the terrain point under a screen position. Only the
    /// free-camera view owns the tool, so a click anywhere else is ignored.</summary>
    private bool PlaceFreeRoamCompassAtScreen(Vector2 screen)
    {
        if (!FreeCameraActive)
            return false;
        if (!TryPickCompassGround(screen, out Vector3 point))
        {
            _driverNotice = "Free-roam compass: no ground under the pointer.";
            return false;
        }
        PlaceFreeRoamCompassAt(point);
        return true;
    }

    /// <summary>Place the tool on the terrain at a world point (the same consumer the
    /// left-click uses; also the scenario's deterministic placement path).</summary>
    private bool PlaceFreeRoamCompassAt(Vector3 point)
        => PlaceFreeRoamCompassWorldAt98(point, refreshFade: true);

    private bool PlaceFreeRoamCompassWorldAt98(Vector3 point, bool refreshFade)
    {
        float? ground = EditorCompassOwner93?TerrainHeightAt(point.X, point.Z):ContinuousTerrainHeight93(point.X, point.Z);
        if (ground is not float height)
            return false;
        _freeRoamCompass.Place(new Vector3(point.X, height, point.Z),EditorCompassOwner93?TerrainHeightAt:ContinuousTerrainHeight93);
        if (refreshFade) _freeCameraLastNavigationTime = _shellWall.Elapsed.TotalSeconds;
        _freeCameraCompassPlaces++;
        _driverNotice = $"Free-roam compass moved to {point.X:0}, {point.Z:0}. " +
            "The rose N is world north; the upright green Z marks the Z axis. Left-click the ground to move it.";
        return true;
    }

    /// <summary>On entering the free-camera view the tool appears on open ground in
    /// front of the camera, so it is present (and visible) without any extra input;
    /// every later position comes from a left-click. Probe points are tried from the
    /// lower centre outward and rejected when the picked ground lies under the
    /// consist or the terrain hides it from the camera, so the first appearance is
    /// never buried under the train it was placed beside.</summary>
    private void InitialiseFreeRoamCompass()
    {
        if (_freeRoamCompass.Placed || _camera is null || ClientSize.X <= 0 || ClientSize.Y <= 0)
            return;
        // The old first choice was a fixed 10 m forward / 9 m sideways. Its
        // projection can be below or beside the viewport (the original AVD mode
        // captures contain only a clipped sliver). Pick visible terrain first;
        // never change the camera pose to make the tool visible. This is an entry
        // usability correction, not a decoded native default placement rule.
        foreach (Vector2 fraction in new[] {
            new Vector2(.50f,.50f), new Vector2(.50f,.60f),
            new Vector2(.50f,.72f), new Vector2(.40f,.60f),
            new Vector2(.60f,.60f), new Vector2(.30f,.66f),
            new Vector2(.70f,.66f) })
        {
            if (!TryPickCompassGround(new Vector2(ClientSize.X * fraction.X,
                    ClientSize.Y * fraction.Y), out Vector3 point) ||
                FreeRoamCompassGroundUsedByStock(point) ||
                FreeRoamCompassGroundOnTrack(point) ||
                FreeRoamCompassSightBlocked(_camera.Position,
                    point + Vector3.UnitY * _freeRoamCompass.GroundLift) ||
                !FreeRoamCompassFitsView(point))
                continue;
            if (PlaceFreeRoamCompassAt(point)) return;
        }
        // First choice: open ground beside/in front of the camera, so the tool is
        // immediately readable on entering the view (the original frame shows it
        // close to the player, not far down the track) and its flat rose is not
        // buried under the ballast mesh.
        Vector3 forward = new(_camera.Forward.X, 0f, _camera.Forward.Z);
        Vector3 side = _camera.Right;
        side = new Vector3(side.X, 0f, side.Z);
        if (forward.LengthSquared > 1e-4f && side.LengthSquared > 1e-4f)
        {
            forward = Vector3.Normalize(forward);
            side = Vector3.Normalize(side);
            Vector3 eye = _camera.Position;
            Vector3[] candidates =
            {
                eye + forward * 10f + side * 9f,
                eye + forward * 10f - side * 9f,
                eye + forward * 14f,
                eye + forward * 8f + side * 6f,
                eye - forward * 10f + side * 9f,
                eye + side * 12f,
            };
            foreach (Vector3 candidate in candidates)
            {
                if (TerrainHeightAt(candidate.X, candidate.Z) is not float candidateHeight)
                    continue;
                Vector3 ground = new(candidate.X, candidateHeight, candidate.Z);
                if (FreeRoamCompassGroundUsedByStock(ground))
                    continue;
                if (FreeRoamCompassGroundOnTrack(ground))
                    continue;
                if (FreeRoamCompassSightBlocked(eye, ground + Vector3.UnitY * _freeRoamCompass.GroundLift))
                    continue;
                if (FreeRoamCompassFitsView(ground) && PlaceFreeRoamCompassAt(ground))
                    return;
            }
        }
        (float X, float Y)[] probes =
        {
            (ClientSize.X * .50f, ClientSize.Y * .72f),
            (ClientSize.X * .30f, ClientSize.Y * .66f),
            (ClientSize.X * .70f, ClientSize.Y * .66f),
            (ClientSize.X * .16f, ClientSize.Y * .58f),
            (ClientSize.X * .84f, ClientSize.Y * .58f),
            (ClientSize.X * .50f, ClientSize.Y * .55f),
            (ClientSize.X * .50f, ClientSize.Y * .50f),
        };
        Vector3 fallback = default;
        bool haveFallback = false;
        foreach ((float x, float y) in probes)
        {
            if (!TryPickCompassGround(new Vector2(x, y), out Vector3 point))
                continue;
            if (!haveFallback)
            {
                fallback = point;
                haveFallback = true;
            }
            if (FreeRoamCompassSightBlocked(_camera.Position,
                    point + Vector3.UnitY * _freeRoamCompass.GroundLift))
                continue;
            if (FreeRoamCompassGroundUsedByStock(point) || !FreeRoamCompassFitsView(point))
                continue;
            if (PlaceFreeRoamCompassAt(point))
                return;
        }
        if (haveFallback && PlaceFreeRoamCompassAt(fallback))
            return;
        Vector3 centre = _scene?.TerrainCentre ?? Vector3.Zero;
        if (TerrainHeightAt(centre.X, centre.Z) is float height)
            _freeRoamCompass.Place(new Vector3(centre.X, height, centre.Z), TerrainHeightAt);
    }

    /// <summary>Conservative screen bounds of the world tool, including the upright
    /// marker. Unlike Drawn (which reports a submitted GL draw), these bounds prove
    /// that initial placement is inside the viewport. Existing user placements are
    /// never moved when the camera turns or the view is re-entered.</summary>
    private bool TryFreeRoamCompassBounds(Vector3 ground,
        out (float X, float Y, float W, float H) bounds)
    {
        bounds = default;
        if (_camera is null || ClientSize.X <= 0 || ClientSize.Y <= 0) return false;
        Matrix4 vp = _camera.ViewMatrix * _camera.ProjectionMatrix(ClientSize.X / (float)ClientSize.Y);
        float minX = float.PositiveInfinity, minY = float.PositiveInfinity;
        float maxX = float.NegativeInfinity, maxY = float.NegativeInfinity;
        float half = _freeRoamCompass.GroundDiameter * .5f;
        foreach (float dx in new[] { -half, half })
            foreach (float dz in new[] { -half, half })
                foreach (float rise in new[] { 0f, _freeRoamCompass.ArrowHeight })
                {
                    float floor = TerrainHeightAt(ground.X + dx, ground.Z + dz) ?? ground.Y;
                    Vector4 clip = Vector4.TransformRow(new Vector4(ground.X + dx,
                        floor + _freeRoamCompass.GroundLift + rise, ground.Z + dz, 1f), vp);
                    if (clip.W <= _camera.Near) return false;
                    float x = (clip.X / clip.W + 1f) * .5f * ClientSize.X;
                    float y = (1f - clip.Y / clip.W) * .5f * ClientSize.Y;
                    if (!float.IsFinite(x) || !float.IsFinite(y)) return false;
                    minX = MathF.Min(minX, x); minY = MathF.Min(minY, y);
                    maxX = MathF.Max(maxX, x); maxY = MathF.Max(maxY, y);
                }
        bounds = (minX, minY, maxX - minX, maxY - minY);
        return true;
    }

    private bool FreeRoamCompassFitsView(Vector3 ground)
        => TryFreeRoamCompassBounds(ground, out var b) &&
            b.X >= ClientSize.X * .10f && b.X + b.W <= ClientSize.X * .90f &&
            b.Y >= ClientSize.Y * .10f && b.Y + b.H <= ClientSize.Y * .82f &&
            b.W >= ClientSize.X * .005f && b.H >= ClientSize.Y * .01f;

    /// <summary>True when the ground point sits on the rails (the flat rose would be
    /// buried under the ballast mesh); only the initial placement avoids it - a
    /// deliberate left-click may put the tool anywhere.</summary>
    private bool FreeRoamCompassGroundOnTrack(Vector3 point)
        => _network is not null && _network.Project(point, railOnly: true).Distance < 3.2f;

    /// <summary>True when a ground point lies inside the footprint of any consist in
    /// the session (the initial compass probe must not land under the train).</summary>
    private bool FreeRoamCompassGroundUsedByStock(Vector3 point)
    {
        if (_sim is null || _network is null)
            return false;
        const float clearance = 12f;
        foreach (Train train in _sim.Trains)
            foreach (TrainVehicle vehicle in train.Vehicles)
            {
                Vector3 world = _network.PositionAt(vehicle.Pose);
                if ((world - point).LengthSquared < clearance * clearance)
                    return true;
            }
        return false;
    }

    /// <summary>Terrain ray pick from the render camera through a screen pixel. The
    /// first rendered-terrain crossing wins, so the tool lands on the ground the
    /// player sees rather than behind a ridge.</summary>
    private bool TryPickCompassGround(Vector2 screen, out Vector3 point)
    {
        point = default;
        if (_camera is null || _scene is null)
            return false;
#if TRAINZLAB_SURVEYOR_90S1
        if (_shellState == ShellStateKind.Surveyor && _surveyorEditor90 is { } editor)
        {
            var boards = editor.TerrainForDesktop.Current.NativeBoards;
            return NativeRoamingGroundPick88.Pick(_camera, ClientSize.X, ClientSize.Y, screen,
                (sector, local) => boards.TryGetValue(sector, out var board)
                    ? board.Height(local.X, local.Y) : null, out point);
        }
#endif
        if(FreeCameraRoaming && !_quickDrivePlacementOpen && _scene.Assets.AuthoredTerrain is {} nativeGround88)
            return NativeRoamingGroundPick88.Pick(_camera,ClientSize.X,ClientSize.Y,screen,
                (sector,local)=>nativeGround88.Grids.TryGetValue(sector,out var grid)
                    ?grid.Board.Height(local.X,local.Y):null,out point);
        float width = MathF.Max(1f, ClientSize.X);
        float height = MathF.Max(1f, ClientSize.Y);
        float ndcX = screen.X / width * 2f - 1f;
        float ndcY = 1f - screen.Y / height * 2f;
        float tanHalf = MathF.Tan(MathHelper.DegreesToRadians(
            Math.Clamp(_camera.EffectiveFovDegrees, 1f, 179f)) * .5f);
        Vector3 up = Vector3.Normalize(Vector3.Cross(_camera.Right, _camera.Forward));
        Vector3 direction = Vector3.Normalize(_camera.Forward +
            _camera.Right * (ndcX * tanHalf * width / height) + up * (ndcY * tanHalf));
        if (!float.IsFinite(direction.X) || !float.IsFinite(direction.Y) ||
            !float.IsFinite(direction.Z))
            return false;
        Vector3 origin = _camera.Position;
        if (TerrainHeightAt(origin.X, origin.Z) is float eyeGround && origin.Y < eyeGround)
            return false;
        // Ray stepping can jump over the first ridge, and its binary search used
        // the next section's height in unloaded gaps. Intersect the rendered
        // triangles instead: the nearest real surface wins, with no invented
        // plane across a missing section and no unrelated 4 km picking limit.
        var terrain = _scene.Assets.Terrain;
        // build97-fix13: built on a worker when Driver starts; the exact section scan answers until it is ready.
        if (TerrainPicker97f13.Enabled && (_shellState is ShellStateKind.Driver or ShellStateKind.Paused))
            return TerrainPicker97f13For(terrain).Pick(origin, direction, _camera.Far, out point);
        if (!ReferenceEquals(terrain, _freeCameraTerrainPickSource))
        {
            _freeCameraTerrainPickSource = terrain;
            _freeCameraTerrainPicker = new TerrainNavigation(terrain);
        }
        return _freeCameraTerrainPicker!.Pick(origin, direction, _camera.Far, out point);
    }

    // ----------------------------------------------------------------- render
    /// <summary>The 3-D pass, issued right after the scene and the junction overlay
    /// so the depth buffer already holds terrain, scenery and stock.</summary>
    private void DrawFreeRoamCompassWorld()
    {
        if (_camera is null || ClientSize.X <= 0 || ClientSize.Y <= 0)
        {
            _freeRoamCompass.Visible = false;
            _freeRoamCompass.Update(null, TerrainHeightAt);
            return;
        }
        RefreshEditorCompass93();
        _freeRoamCompass.Visible = FreeCameraActive||EditorCompassVisible93;
        // Native compass draw0x3e5f74: desired pivot, linear one-second fade
        // since the last navigation/explicit refresh, with zero baseline alpha.
        _freeRoamCompass.Opacity=Math.Clamp(1f-(float)(_shellWall.Elapsed.TotalSeconds-
            _freeCameraLastNavigationTime),0f,1f);
        // fix8: the ground rose is rebuilt (about 2,000 terrain height samples) only while it is actually visible;
        // after its one-second fade it costs nothing per frame. Update(null) clears the per-frame facts as before.
        if (_freeRoamCompass.Opacity > 0f) _freeRoamCompass.Update(_camera,EditorCompassOwner93?TerrainHeightAt:ContinuousTerrainHeight93);
        else _freeRoamCompass.Update(null, TerrainHeightAt);
        _freeRoamCompass.Draw(_camera, ClientSize.X, ClientSize.Y);
    }

    private void SyncFreeRoamCompassVisibility()
    {
        _freeRoamCompass.Visible = FreeCameraActive||EditorCompassVisible93;
        if (FreeCameraActive && !_freeRoamCompass.Placed)
            InitialiseFreeRoamCompass();
    }

    private void ResetFreeRoamCompass()
    {
        _freeCameraTerrainPicker = null;
        _freeCameraTerrainPickSource = null;
        _freeRoamCompass.Clear();
        _freeRoamCompass.Visible = false;
        _freeCameraCompassButton = null;
        _freeCameraCompassDragged = false;
        _freeCameraCompassPlaces = 0;
        _freeCameraLastNavigationTime=double.NegativeInfinity;
        _editorCompassWasVisible93=false;
    }
}
