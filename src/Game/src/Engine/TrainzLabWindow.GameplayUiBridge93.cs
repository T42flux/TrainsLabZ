using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private SessionNavigationView93[] _objectiveNavigationSnapshot93 = Array.Empty<SessionNavigationView93>();
    private void PublishStockObjectiveNavigation93(string? selectedVehicleKey)
    {
        _objectiveNavigationSnapshot93=Array.Empty<SessionNavigationView93>();
        if(_shellState is not(ShellStateKind.Driver or ShellStateKind.Paused)||selectedVehicleKey is null||_shellSession is null||_gslHost is null||
            UserSessionSourceCoordinator93.IsUser(_shellSession))return;
        _objectiveNavigationSnapshot93=_gslHost.ReadStockObjectiveNavigation93(_shellSession.Id,selectedVehicleKey).ToArray();
    }

    // Call after OpenBrowserTutorials121 has populated _shellSessions. Refresh
    // when re-entering the tutorial page; never perform disk reads in tile paint.
    private void RefreshTutorialCompletion93()
    {
        var sessions = _shellSessions.ToDictionary(s => s.Id, s => s.SourceIdentity, StringComparer.Ordinal);
        _tutorialCompletion93 = TutorialCompletion93.Snapshot(GameplayAchievementStorePath83, sessions);
    }

    // Root calls under its existing world fence, using the actual loaded session
    // document and selected physical member key. No goal mutation occurs here.
    private void PublishObjectiveNavigation93(SessionNavigationDocument93? definitions, string? selectedVehicleKey)
    {
        _objectiveNavigationSnapshot93 = Array.Empty<SessionNavigationView93>();
        if (_shellState is not (ShellStateKind.Driver or ShellStateKind.Paused) ||
            selectedVehicleKey is null || _shellSession is null || _gslHost is null) return;
        if(definitions is { } document && document.RouteId==_shellSession.RouteId && document.SessionId==_shellSession.Id)
            _objectiveNavigationSnapshot93 = _gslHost.ReadSessionNavigation93(
                _shellSession.Id, document.Points, selectedVehicleKey).ToArray();
        var derived=_gslHost.ReadStockObjectiveNavigation93(_shellSession.Id,selectedVehicleKey);
        if(derived.Count==0)return;
        if(_objectiveNavigationSnapshot93.Length==0) _objectiveNavigationSnapshot93=derived.ToArray();
        else
        {
            var explicitTargets=_objectiveNavigationSnapshot93.Select(marker=>marker.TargetKey).ToHashSet(StringComparer.Ordinal);
            _objectiveNavigationSnapshot93=_objectiveNavigationSnapshot93.Concat(
                derived.Where(marker=>!explicitTargets.Contains(marker.TargetKey))).ToArray();
        }
    }

    // Root supplies its current viewport/near-plane projection. Paint consumes
    // only the copied snapshot; it cannot read or advance session/world owners.
    private void DrawPublishedObjectiveNavigation93(Func<Vector3, Vector2?> project)
    {
        foreach (var marker in _objectiveNavigationSnapshot93)
        {
            var location = marker.Location;
            var world = new Vector3((float)location.X, (float)location.Y, (float)location.Z);
            if (!float.IsFinite(world.X) || !float.IsFinite(world.Y) || !float.IsFinite(world.Z) ||
                marker.DistanceMetres > float.MaxValue || project(world) is not { } screen) continue;
            DrawObjectiveNavigation93(marker.Icon.ToString().ToLowerInvariant(), screen,
                (float)marker.DistanceMetres, true);
        }
    }
}
