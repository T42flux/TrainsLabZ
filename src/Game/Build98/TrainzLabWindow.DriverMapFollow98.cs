using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private TrainVehicle? _mapFollowVehicle98;
    private Vector2 _mapFollowPosition98;
    private bool MapZoomFollowsTrain98 => _mapFollowVehicle98 is not null &&
        (_chaseMapTransition98 || _mapCameraModeBeforeOverlay == "Chase view");

    private void PanDriverMapByUser98(Vector2 centre)
    {
        if (centre == _mapCentre) return;
        if (_chaseMapTransition98 || _mapCameraModeBeforeOverlay == "Chase view")
            _continuousZoomWorld93 = _continuousZoomPixel93 = null;
        _mapFollowVehicle98 = null;
        if (DriverMapVisible && _mapCameraModeBeforeOverlay == "Chase view")
            _mapCameraModeBeforeOverlay = "Free roaming view";
        else if (_chaseMapTransition98)
        {
            // The current blend already owns this pose. Continue with that
            // controller so moving the map doesn't jump to a stale free pose.
            _chaseMapTransition98 = _chaseMapReturning98 = false;
            _driverCameraMode = "Free roaming view";
            _continuousMapSwitch93 = true;
            if (_freeCameraMode == FreeCameraMode.Off) _freeCameraMode = _freeCameraRememberedMode;
        }
        if (_continuousMap93 is { Active: true }) PanContinuousMap93(centre);
        else _mapCentre = centre;
    }

    private IEnumerable<(object Manager,IReadOnlyList<TrainVehicle> Members)> DriverMapConsists98()
    {
        if (_sim is not { } sim) yield break;
        foreach (var train in sim.Trains)
            if (!train.Consumed) yield return (train,train.Vehicles);
        foreach (var clone in sim.ActiveCloneManagers)
            if (sim.IsSplitCloneActive(clone)) yield return (clone,clone.Members);
    }

    private string DriverMapCloneLabel98(NativeManagerClone clone)
    {
        var sim=_sim!;
        var target=new NativeQuickDriveRouteTarget(sim,clone,clone.ManagerIdentity);
        return sim.QuickDriveRouteDriver(target)?.Name??clone.Name;
    }

    private void SelectDriverMapVehicle10(string key, object pressedOwner)
    {
        if (_sim is not { } world) return;
        if (world.NativeWorld is not null)
        {
            if (!world.TryCurrentQuickDriveVehicle(key, out var car, out var manager)) return;
            if (manager is NativeManagerClone clone)
            {
                var target = new NativeQuickDriveRouteTarget(world, clone, clone.ManagerIdentity);
                if (world.TryQuickDriveRouteMembers(target, out var members))
                {
                    ClearSourceMapObjectCamera89();
                    SelectNativeClone98(target, members, key);
                    FollowMapSelection98(car);
                }
                return;
            }
            if (manager is Train nativeTrain)
            {
                ClearSourceMapObjectCamera89();
                SelectActiveTrain(world.Trains.IndexOf(nativeTrain), key);
                FollowMapSelection98(car);
            }
            return;
        }
        if (pressedOwner is Train train && !train.Consumed && world.Trains.Contains(train) &&
            train.Vehicles.FirstOrDefault(car => car.SourceKey == key) is { } legacyCar)
        {
            ClearSourceMapObjectCamera89();
            SelectActiveTrain(world.Trains.IndexOf(train), key);
            FollowMapSelection98(legacyCar);
        }
    }

    private void FollowMapSelection98(TrainVehicle car)
    {
        _mapCameraModeBeforeOverlay = "Chase view";
        _continuousZoomWorld93 = _continuousZoomPixel93 = null;
        BeginMapFollow98(car);
    }

    private void BeginMapFollow98(TrainVehicle? car)
    {
        _mapFollowVehicle98 = car;
        if (car is null) return;
        Vector3 position = MapCarPosition(car);
        _mapFollowPosition98 = new(position.X, position.Z);
    }

    private string? CaptureMapFollow10()
        => DriverMapVisible && _sim?.NativeWorld is not null && _mapFollowVehicle98 is { } car &&
            _activeSelectedVehicleKey == car.SourceKey && ActiveUiMembers().Contains(car) ? car.SourceKey : null;

    private void RestoreDriverMapView10(SnapshotUi saved)
    {
        _mapFollowVehicle98 = null;
        if (!DriverMapVisible) return;
        if (saved.MapViewport10 is { } viewport)
        {
            _mapCentre = new(viewport.East, viewport.South);
            _mapScale = viewport.Scale;
            _mapHeading = viewport.Heading;
        }
        if (saved.MapFollowVehicle10 is { } key && _activeSelectedVehicleKey == key &&
            ActiveUiMembers().FirstOrDefault(vehicle => vehicle.SourceKey == key) is { } car)
            BeginMapFollow98(car);
    }

    private TrainVehicle? CurrentMapFollowVehicle98()
    {
        if (_cameraService.MapObjectTarget89 is not null) return null;
        var members = ActiveUiMembers();
        foreach (var member in members)
            if (member.SourceKey == _activeSelectedVehicleKey) return member;
        return null;
    }

    private void UpdateMapFollow98(Vector2? transitionCentre = null)
    {
        if (_mapFollowVehicle98 is not {} car) return;
        var selected = CurrentMapFollowVehicle98();
        if (!ReferenceEquals(selected, car))
        {
            // Selection changes rebase the movement sample at the same map
            // view. A manual pan has already released follow above this path.
            BeginMapFollow98(selected);
            return;
        }

        Vector3 position = MapCarPosition(car);
        Vector2 next = new(position.X, position.Z);
        Vector2 delta = next - _mapFollowPosition98;
        _mapFollowPosition98 = next;
        if (delta == Vector2.Zero) return;
        if (transitionCentre is { } pivot && _continuousMap93 is { Active: true } transition)
        {
            // Before the stable projection, only the continuous pivot owns
            // the view centre. Keep the moving car under the Chase orbit.
            transition.Pan(pivot + delta, TerrainHeightAt);
            return;
        }
        Vector2 centre = _mapCentre + delta;
        if (_continuousMap93 is { Active: true }) PanContinuousMap93(centre);
        else _mapCentre = centre;
    }
}
