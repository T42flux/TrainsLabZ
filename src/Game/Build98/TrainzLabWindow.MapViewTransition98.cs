using OpenTK.Mathematics;
#if TRAINZLAB_SURVEYOR_90S1
using TrainzLab.Engine.Surveyor.EditorIntegration;
#endif

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private bool _chaseMapTransition98;
    private bool _chaseMapReturning98;

    private MapViewTransitionSettings98 MapViewTransitionSettings98ForDriver =>
        _shellState is ShellStateKind.Driver or ShellStateKind.Paused && _gslHost is not null
            ? _gslHost.MapViewTransition98 : MapViewTransitionSettings98.DriverDefault;

    private float MapViewDollySpeed98(ContinuousMapController93 owner)
    {
        if (!_chaseMapTransition98 && !owner.FullMap &&
            owner.Radius <= NativeRoamingCamera.NormalMaximumDollyDistance &&
            owner.RequestedRadius <= NativeRoamingCamera.NormalMaximumDollyDistance) return 1f;
        var settings = MapViewTransitionSettings98ForDriver;
        return (owner.RequestedRadius < owner.Radius ? settings.ZoomInPercent : settings.ZoomOutPercent) / 100f;
    }

    private void SelectDriverCameraFromMenu98(string mode)
    {
        if (mode == "Map view" && TryBeginChaseMapTransition98()) return;
        SelectDriverCamera(mode);
    }

    private bool TryBeginChaseMapTransition98()
    {
        if (_driverCameraMode != "Chase view" || _camera is null || _scene is null ||
            !MapViewTransitionSettings98ForDriver.FromChase) return false;
        if (_chaseMapTransition98)
        {
            _driverCameraOpen = false;
            return true;
        }

        Vector3 pivot;
        if (ActiveUiMembers() is { Count: > 0 })
            pivot = _camera.Position + _camera.Forward * _driverCameraOffset.Length;
        else if (!TryPickCompassGround(new Vector2(ClientSize.X * .5f, ClientSize.Y * .5f), out pivot))
            pivot = _scene.TerrainCentre;
        if (!_nativeRoamingCamera.Adopt(_camera.Position, _camera.Yaw, _camera.Pitch, pivot) ||
            !EnsureContinuousMapOwner93()) return false;

        _chaseMapTransition98 = true;
        BeginMapFollow98(CurrentMapFollowVehicle98());
        _continuousMap93!.RequestFullMap();
        _driverCameraOpen = _driverMenuOpen = _driverToolsOpen = _driverCameraDragging = false;
        ReleaseCabControlPointer89();
        CancelFreeCameraGesture();
        return true;
    }

#if TRAINZLAB_SURVEYOR_90S1
    private void EditMapViewTransition98(SurveyorAuthoring93 draft, SurveyorRule93 rule, SvDialog96 profile,
        Action restore, Action<string, IReadOnlyList<string>, Action<int>, Action, int> choose)
    {
        const string chaseCaption = "Use transition from Chase View";
        const string inCaption = "Zoom-in speed";
        const string outCaption = "Zoom-out speed";
        const string chaseKey = "map-transition/chase";
        const string inKey = "map-transition/zoom-in";
        const string outKey = "map-transition/zoom-out";
        var settings = MapViewTransitionRule98.Read(rule.Instance);
        var page = HudOptionsPage98(MapViewTransitionRule98.Title, profile, restore);
        int[] speeds = MapViewTransitionRule98.Speeds;
        string[] labels = speeds.Select(value => value + "%").ToArray();
        page.Ok = () =>
        {
            try
            {
                draft.SetTypedRuleInstance98(rule.SourceKey, MapViewTransitionRule98.Asset,
                    MapViewTransitionRule98.Edit(rule.Instance, settings));
            }
            finally { restore(); }
        };
        page.Commands[chaseKey] = () =>
        {
            settings = settings with { FromChase = !settings.FromChase };
            Describe();
        };
        page.Commands[inKey] = () => choose(inCaption, labels, index =>
        {
            settings = settings with { ZoomInPercent = speeds[index] };
            Describe();
        }, Describe, Array.IndexOf(speeds, settings.ZoomInPercent));
        page.Commands[outKey] = () => choose(outCaption, labels, index =>
        {
            settings = settings with { ZoomOutPercent = speeds[index] };
            Describe();
        }, Describe, Array.IndexOf(speeds, settings.ZoomOutPercent));
        Describe();

        void Describe()
        {
            page.RuleParagraphs98 =
            [
                [new(chaseCaption, new(chaseKey, chaseCaption, 0), settings.FromChase, SourceCheckbox: true)],
                [new(inCaption + "  "), new(settings.ZoomInPercent + "%", new(inKey, inCaption, 0))],
                [new(outCaption + "  "), new(settings.ZoomOutPercent + "%", new(outKey, outCaption, 0))]
            ];
            ShowSurveyorDialog96(page);
        }
    }
#endif
}
