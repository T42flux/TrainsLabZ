using System.Text.Json;

namespace TrainzLab.Engine;

public sealed partial class GslHost
{
    private Dictionary<string, NavigationSet98> _navigationSets98 = new(StringComparer.Ordinal);
    private const string NavigationContact98 = "port-navpoint-contact";

    private CompiledSessionEffectResult83 ApplyNavigationRule98(CompiledSessionEffectRequest83 request)
    {
        var values = request.Properties;
        if (request.ClassName == NavigationRules98.DisplayClass)
        {
            var display = NavigationRules98.ReadDisplay(values);
            if (display.Id.Length == 0) return new(true);
            if (_navigationSets98.ContainsKey(display.Id)) return new(true, RemainsActive: true);

            var descriptor = compiledSessions83!.Catalog.SessionMap[request.SessionId].Rule(request.RuleIndex)!;
            var points = new List<NavigationBoundPoint98>();
            foreach (var point in display.Points)
            {
                if (point.Trackmark.Length == 0) continue;
                string routeId;
                try { routeId = OriginalNamedTrackMark146(point.Trackmark); }
                catch (Exception ex) when (ex is InvalidDataException or KeyNotFoundException) { continue; }
                string text = descriptor.NavigationSessionStrings98?.GetValueOrDefault(point.TextToken)
                    ?? GetCompiledSessionString83(request.SessionId, request.RuleIndex, point.TextToken);
                points.Add(new(routeId, point.Trackmark, (SessionNavigationIcon93)point.Icon, text));
            }
            _navigationSets98.Add(display.Id, new(display.Id, display.Train, display.Mode, points.ToArray()));
            PublishNavigationContacts98();
            return new(true, RemainsActive: true);
        }

        string set = CompiledSessionProperties83.Text(values, "set");
        if (request.ClassName == NavigationRules98.CheckClass)
        {
            bool complete = _navigationSets98.TryGetValue(set, out var current) && current.Complete;
            bool expected = CompiledSessionProperties83.Flag(values, "check");
            return new(true, RemainsActive: set.Length == 0 || expected != complete);
        }

        if (set.Length != 0)
        {
            if (request.ClassName == NavigationRules98.ClearClass) _navigationSets98.Remove(set);
            else if (_navigationSets98.TryGetValue(set, out var current))
                _navigationSets98[set] = current with { Visible = CompiledSessionProperties83.Flag(values, "state") };
            PublishNavigationContacts98();
        }
        return new(true);
    }

    private bool EvaluateNavigationDisplay98(CompiledSessionConditionRequest83 request)
    {
        string id = CompiledSessionProperties83.Text(request.Properties, "id");
        return _navigationSets98.TryGetValue(id, out var set) && set.Points.Length != 0 && set.Complete;
    }

    private void PublishNavigationContacts98()
    {
        if (NativeTriggerEvents is not { } triggers) return;
        triggers.SetNavigationContacts98(_navigationSets98.Values.Where(set => set.Visible)
            .SelectMany(set => set.Points).Where(point => !point.Visited)
            .Select(point => point.RouteId));
    }

    private void ObserveNavigationContact98(CompiledRuleEvent83 packet)
    {
        if (packet.Major != "TrackMark" || packet.Minor != NavigationContact98 ||
            NativeServiceWorld?.MapObjectIdentities is not { } map ||
            !map.TryFromNativeId(packet.Source, out string routeId)) return;
        var manager = ConditionManagers83().FirstOrDefault(owner => ConditionManagerIdentity83(owner) == packet.Destination);
        if (manager is null) return;
        if (!routeId.StartsWith("route:", StringComparison.Ordinal)) routeId = "route:" + routeId;
        bool changed = false;
        foreach (var set in _navigationSets98.Values.ToArray())
        {
            if (!MatchesNavigationTrain98(set, manager)) continue;
            var after = set.Visit(routeId);
            if (ReferenceEquals(after, set)) continue;
            _navigationSets98[set.Id] = after;
            changed = true;
            if (NativePostedRouter is { } router)
            {
                uint sender = AdmitInProcessServiceActor83(CameraLibraryKey98, "DriverModule", CameraLibrarySha98);
                foreach (var point in set.Points.Where(point => !point.Visited && point.RouteId == routeId))
                {
                    WindowInProcess83("navigation-point-complete98", default);
                    router.Post(sender, 0, "nav-set-complete", set.Id + "-" + point.Trackmark);
                }
                if (after.Complete) router.Post(sender, 0, "nav-set-complete", set.Id);
            }
        }
        if (changed) PublishNavigationContacts98();
    }

    internal IReadOnlyList<NavigationSet98> ReadNavigationSets98(string selectedVehicleKey)
    {
        if (_navigationSets98.Count == 0 || NativeServiceWorld?.NativeWorld is not { } world ||
            !selectedVehicleKey.StartsWith("vehicle:", StringComparison.Ordinal)) return [];
        ReadOnlySpan<char> sourceKey = selectedVehicleKey.AsSpan(8);
        var managers = world.Managers;
        for (int i = 0; i < managers.Count; i++)
        {
            var manager = managers[i];
            var members = manager.Members;
            for (int j = 0; j < members.Count; j++)
                if (members[j].SourceKey is { } key && sourceKey.SequenceEqual(key.AsSpan()))
                    return _navigationSets98.Values.Where(set => set.Visible && MatchesNavigationTrain98(set, manager)).ToArray();
        }
        return [];
    }

    private static bool MatchesNavigationTrain98(NavigationSet98 set, NativeProductionWorld.Manager manager) =>
        set.Train.Length == 0 || manager.Members.Any(car => car.Name == set.Train);
    private NavigationSet98[]? CaptureNavigationSets98() =>
        _navigationSets98.Count == 0 ? null : _navigationSets98.Values.ToArray();

    private static Dictionary<string, NavigationSet98> PrepareNavigationSets98(NavigationSet98[]? state)
    {
        var sets = new Dictionary<string, NavigationSet98>(StringComparer.Ordinal);
        foreach (var set in state ?? [])
        {
            if (set.Id.Length == 0 || (uint)set.Mode >= 3 || !sets.TryAdd(set.Id, set) ||
                set.Points.Any(point => point.RouteId.Length == 0 || !Enum.IsDefined(point.Icon)))
                throw new InvalidDataException("Invalid session navigation checkpoint.");
        }
        return sets;
    }
}
