using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.Native;
using CarzBinding = TrainzLab.Assets.ClassicSourceGroundTextures98.ClassicCarzAssetBinding98.Binding;

namespace TrainzLab.Engine;

internal sealed class ClassicRoadTrafficDriver98(
    ClassicRoadTrafficBinding98 binding, InProcessCrossingRuntime83 crossings, IReadOnlySet<int> crossingIndices,
    ClassicRoadTrafficDriver98.Roster? roster = null)
{
    internal sealed record Roster(bool DriveOnRight, IReadOnlyList<CarzBinding> Models);
    internal readonly record struct Draw(ClassicRoadTrafficDraw98 Pose, CarzBinding Model);

    private readonly Dictionary<SurveyorNativeKuid, CarzBinding>? _models = roster?.Models.ToDictionary(model => model.Owner.Key);
    private ClassicRoadTrafficWorld98? _world;
    private (int East, int North)? _cell;
    private double? _clock;

    internal ClassicRoadTrafficBinding98 Binding => binding;

    internal void Step(NativeSpatialPosition camera, IReadOnlyList<GslCrossingState> states, double clock)
    {
        // Original 0x67cd36 takes the signed sector and truncated local XY. The altitude is separate.
        var cell = (East: camera.SectorX * 36 - (int)(camera.X * -.05f),
            North: camera.SectorY * 36 - (int)(camera.Y * -.05f));
        if (_cell != cell)
        {
            binding.Graph.UpdateSpatial(cell.East, cell.North, 1300f);
            _cell = cell;
        }

        float elapsed = _clock is { } previous ? (float)(clock - previous) : 0f;
        if (_clock.HasValue && elapsed <= 0f) return;
        _clock = clock;
        foreach (var state in states)
            if (crossingIndices.Contains(state.Index) && crossings.TryRoadAutomatic98(state.Index, out bool automatic))
                binding.Graph.AdvanceCrossing(state.Index, automatic, state.Near, elapsed);

        if (_models is { Count: > 0 } models && roster is { } traffic)
        {
            _world ??= new(binding.Spans, binding.Graph, models.Keys.ToArray(), traffic.DriveOnRight);
            _world.Advance(elapsed);
        }
    }

    internal IEnumerable<Draw> Draws()
    {
        if (_world is null || _models is null) yield break;
        foreach (var pose in _world.Draws()) yield return new(pose, _models[pose.Model]);
    }
}

public sealed partial class TrainzLabWindow
{
    private void UpdateClassicRoadTraffic98()
    {
        if (_nativeSession is not { Suspended: false, Origin: NativeNormalSessionOrigin.Fresh } session || _scene is not { } scene ||
            _gslHost is not { IsInProcess83: true, Available: true } host ||
            host.RoadCrossingRuntime98 is not { } crossings)
            return;
        if (!ReferenceEquals(session.RoadTrafficCrossingOwner98, crossings))
        {
            session.RoadTrafficCrossingOwner98 = crossings;
            session.RoadTrafficFrame98 = null;
            var inputs = crossings.BindRoadCrossings98(session.Route.Source);
            if (inputs.Length != 0)
            {
                // No positive rate or model from an unadmitted source enters a normal Driver world.
                var road = ClassicRoadTrafficBinding98.FromRoute(scene.Assets, session.Route,
                    new Dictionary<string, ClassicRoadTrafficDefinition98>(), inputs);
                session.RoadTrafficFrame98 = new(road, crossings, inputs.Select(crossing => crossing.Index).ToHashSet());
            }
        }
        if (session.RoadTrafficFrame98 is { } driver && NativeDriverCameraOwner() is { } camera)
            driver.Step(camera.Position, host.Crossings, host.LastAcknowledgedVmClock);
    }
}
