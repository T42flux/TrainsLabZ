using TrainzLab.Assets;
using TrainzLab.Engine.Surveyor.Native;
using CarzBinding = TrainzLab.Assets.ClassicSourceGroundTextures98.ClassicCarzAssetBinding98.Binding;

namespace TrainzLab.Engine;

internal sealed class ClassicRoadTrafficDriver98(
    ClassicRoadTrafficBinding98 binding, InProcessCrossingRuntime83? crossings, IReadOnlySet<int> crossingIndices,
    NativeNormalSession session, ClassicRoadTrafficDriver98.Roster? roster = null)
{
    internal sealed record Roster(bool DriveOnRight, IReadOnlyList<SurveyorNativeKuid> Slots,
        IReadOnlyDictionary<SurveyorNativeKuid, CarzBinding> Models);
    internal readonly record struct Draw(ClassicRoadTrafficDraw98 Pose, CarzBinding Model);

    private ClassicRoadTrafficWorld98? _world;
    private readonly HashSet<uint> _attached = new();
    private (int East, int North)? _sourceCell;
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
        if (crossings is not null)
            foreach (var state in states)
                if (crossingIndices.Contains(state.Index) && crossings.TryRoadAutomatic98(state.Index, out bool automatic))
                    binding.Graph.AdvanceCrossing(state.Index, automatic, state.Near, elapsed);

        if (roster is { Slots.Count: > 0 } traffic)
        {
            if (_world is null)
            {
                var slots = new ClassicRoadTrafficModel98[traffic.Slots.Count];
                for (int i = 0; i < slots.Length; i++)
                {
                    var key = traffic.Slots[i];
                    if (!traffic.Models.TryGetValue(key, out var model) || model.Owner.Key != key)
                        throw new InvalidDataException("Classic road roster contains a slot without its exact admitted model.");
                    slots[i] = new(key, model.Owner.MinimumHeight, model.Owner.MaximumHeight);
                }
                _world = new(binding.Graph, slots, traffic.DriveOnRight,
                    session.SoundScriptRange, session.SoundScriptInteger);
            }
            if (_sourceCell != cell)
            {
                // This route's geometry is prepared at startup. Enter and leave the road source
                // as its native camera spatial membership changes.
                foreach (var span in binding.Spans)
                {
                    if (binding.Graph.Registered(span.Handle))
                    {
                        if (_attached.Add(span.Handle)) _world.Attach(span);
                    }
                    else if (_attached.Remove(span.Handle)) _world.Detach(span.Handle);
                }
                _sourceCell = cell;
            }
            _world.Advance(elapsed);
        }
    }

    internal IEnumerable<Draw> Draws()
    {
        if (_world is null || roster is null) yield break;
        foreach (var pose in _world.Draws()) yield return new(pose, roster.Models[pose.Model]);
    }
}

public sealed partial class TrainzLabWindow
{
    private static ClassicRoadTrafficDriver98.Roster? BindClassicRoadRoster98(SceneAssets assets)
    {
        var route = ClassicSourceGroundTextures98.ReadRouteTraffic98(assets.AssetsDir, assets.MapId);
        var loaded = assets.LocalAddons98;
        if (route is null || route.Cars.Length == 0 || loaded.Carz98.Count == 0) return null;

        var eligible = AssetLoader.ImportedContentBuiltIns98(assets.AssetsDir);
        eligible.UnionWith(loaded.ValidatedDisplayKeys98);
        eligible.UnionWith(loaded.Carz98.Keys);
        var newest = eligible.Where(key => key.User > 0).GroupBy(key => (key.User, key.Content))
            .ToDictionary(family => family.Key, family => family.MaxBy(key => key.Version));
        var slots = new List<SurveyorNativeKuid>();
        var models = new Dictionary<SurveyorNativeKuid, CarzBinding>();
        foreach (var request in route.Cars)
        {
            var physical = request;
            if (request.User > 0 && newest.TryGetValue((request.User, request.Content), out var update) &&
                update.Version >= request.Version) physical = update;
            if (!loaded.Carz98.TryGetValue(physical, out var model)) continue;
            slots.Add(physical);
            models.TryAdd(physical, model);
        }
        return new(route.DriveOnRight, slots, models);
    }

    private void UpdateClassicRoadTraffic98()
    {
        if (_nativeSession is not { Suspended: false, Origin: NativeNormalSessionOrigin.Fresh } session || _scene is not { } scene ||
            _gslHost is not { IsInProcess83: true, Available: true } host)
            return;
        var crossings = host.RoadCrossingRuntime98;
        if (!session.RoadTrafficFramePrepared98 || !ReferenceEquals(session.RoadTrafficCrossingOwner98, crossings))
        {
            session.RoadTrafficFramePrepared98 = true;
            session.RoadTrafficCrossingOwner98 = crossings;
            session.RoadTrafficFrame98 = null;
            var inputs = crossings?.BindRoadCrossings98(session.Route.Source) ?? [];
            var definitions = new Dictionary<string, ClassicRoadTrafficDefinition98>(StringComparer.Ordinal);
            foreach (var link in scene.Assets.LinkHandles)
                if (link.Class == "road" && scene.Assets.SplineAssets.TryGetValue(link.Kuid, out var asset) &&
                    asset.RoadTraffic98 is { } traffic)
                    definitions[link.Kuid] = traffic;
            var roster = definitions.Values.Any(traffic => traffic.EffectiveRateSeconds != 0f)
                ? BindClassicRoadRoster98(scene.Assets) : null;
            if (inputs.Length != 0 || roster is { Slots.Count: > 0 })
            {
                var road = ClassicRoadTrafficBinding98.FromRoute(scene.Assets, session.Route, definitions, inputs);
                session.RoadTrafficFrame98 = new(road, crossings, inputs.Select(crossing => crossing.Index).ToHashSet(), session, roster);
            }
        }
        if (session.RoadTrafficFrame98 is { } driver && NativeDriverCameraOwner() is { } camera)
            driver.Step(camera.Position, host.Crossings, host.LastAcknowledgedVmClock);
    }
}
