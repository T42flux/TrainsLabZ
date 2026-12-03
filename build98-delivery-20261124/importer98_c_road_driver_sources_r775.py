"""Bind prepared ordinary-road rates, roster and spatial lifetimes to the normal Driver."""

edit("LocalKuidAddons98.cs", '''    internal int BuiltInMeshCount98 { get; set; } = int.MaxValue;
''', '''    internal int BuiltInMeshCount98 { get; set; } = int.MaxValue;
    internal readonly HashSet<SurveyorNativeKuid> ValidatedDisplayKeys98 = new();
''')

edit("LocalKuidAddons98.cs", '''        var seen = new HashSet<SurveyorNativeKuid>();
        // Legacy rows keep their ordering and existing material/mesh IDs.
''', '''        var seen = loaded.ValidatedDisplayKeys98;
        // Legacy rows keep their ordering and existing material/mesh IDs.
''')

edit("NativeNormalSession.cs", '''    internal InProcessCrossingRuntime83? RoadTrafficCrossingOwner98 { get; set; }
''', '''    internal bool RoadTrafficFramePrepared98 { get; set; }
    internal InProcessCrossingRuntime83? RoadTrafficCrossingOwner98 { get; set; }
''')

edit("ClassicRoadTrafficDriver98.cs", '''    ClassicRoadTrafficBinding98 binding, InProcessCrossingRuntime83 crossings, IReadOnlySet<int> crossingIndices,
    NativeNormalSession session, ClassicRoadTrafficDriver98.Roster? roster = null)
''', '''    ClassicRoadTrafficBinding98 binding, InProcessCrossingRuntime83? crossings, IReadOnlySet<int> crossingIndices,
    NativeNormalSession session, ClassicRoadTrafficDriver98.Roster? roster = null)
''')

edit("ClassicRoadTrafficDriver98.cs", '''    private ClassicRoadTrafficWorld98? _world;
    private (int East, int North)? _cell;
''', '''    private ClassicRoadTrafficWorld98? _world;
    private readonly HashSet<uint> _attached = new();
    private (int East, int North)? _sourceCell;
    private (int East, int North)? _cell;
''')

edit("ClassicRoadTrafficDriver98.cs", '''        foreach (var state in states)
            if (crossingIndices.Contains(state.Index) && crossings.TryRoadAutomatic98(state.Index, out bool automatic))
                binding.Graph.AdvanceCrossing(state.Index, automatic, state.Near, elapsed);
''', '''        if (crossings is not null)
            foreach (var state in states)
                if (crossingIndices.Contains(state.Index) && crossings.TryRoadAutomatic98(state.Index, out bool automatic))
                    binding.Graph.AdvanceCrossing(state.Index, automatic, state.Near, elapsed);
''')

edit("ClassicRoadTrafficDriver98.cs", '''            _world.Advance(elapsed);
''', '''            if (_sourceCell != cell)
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
''')

edit("ClassicRoadTrafficDriver98.cs", '''public sealed partial class TrainzLabWindow
{
    private void UpdateClassicRoadTraffic98()
''', '''public sealed partial class TrainzLabWindow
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
''')

edit("ClassicRoadTrafficDriver98.cs", '''        if (_nativeSession is not { Suspended: false, Origin: NativeNormalSessionOrigin.Fresh } session || _scene is not { } scene ||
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
                session.RoadTrafficFrame98 = new(road, crossings, inputs.Select(crossing => crossing.Index).ToHashSet(), session);
            }
        }
''', '''        if (_nativeSession is not { Suspended: false, Origin: NativeNormalSessionOrigin.Fresh } session || _scene is not { } scene ||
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
''')
