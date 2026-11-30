#if TRAINZLAB_SURVEYOR_90S1
using TrainzLab.Engine.Surveyor.ManagedS1;

namespace TrainzLab.Engine.Surveyor.EditorIntegration;

public sealed partial class SurveyorEditorSession
{
    private const string PriorityRouteObs98 = "route/mapfile.obs";
    private const string PrioritySessionObs98 = "session/profile.obs";
    private IReadOnlyDictionary<string,byte[]>? _priorityOriginalObs98;

    private sealed record PriorityPeer98(SurveyorEditorActor Actor, uint? Stored, bool Writable);

    private IReadOnlyList<PriorityPeer98> TrackPriorityPeers98(SurveyorEditorActor selected)
    {
        RefreshNativeTrainRouteUi93();
        var binding = _trainRoute93!;
        if (_priorityOriginalObs98 is null)
        {
            var original = _baseline.EncodeFiles();
            _priorityOriginalObs98 = new Dictionary<string,byte[]>
            {
                [PriorityRouteObs98]=original[PriorityRouteObs98], [PrioritySessionObs98]=original[PrioritySessionObs98]
            };
        }
        var current = new Dictionary<string,byte[]>
        {
            [PriorityRouteObs98]=_expected.Route, [PrioritySessionObs98]=_expected.Session
        };
        var population = new NativeObsPopulation93(_priorityOriginalObs98,current);
        var key = new NativeDomainKey93(selected.Session ? PrioritySessionObs98 : PriorityRouteObs98,selected.Id);
        if (!population.Actors.TryGetValue(key,out var marker) || !TrackPriorityMarkerState98.IsPriorityMarker(marker.Resource))
            throw new InvalidOperationException("Select an AI Routing Priority Marker.");
        if (marker.Coordinate is not { Edge: >= 0 } coordinate || !binding.Source.Links.ContainsKey((uint)coordinate.Edge))
            throw new InvalidOperationException("The Priority Marker has no live rail.");

        var specs = new Dictionary<uint,(int OwnerId,int SpecIndex,string SpecName)>();
        var assets = _actualScene18.Assets;
        string map = Path.Combine(assets.AssetsDir,"maps",assets.MapId);
        if (population.Actors.Values.Any(actor => actor.Tag == DriverIndustryRuntimeSource98.Tag))
        {
            var (industries,portals) = DriverIndustryRuntimeSource98.Merge(NativeIndustrySource83.Load(map),
                NativeIndustrySource83.LoadPortals(map),population,
                _trackBanks20.LayerReferences().ToDictionary(row => row.Id,row => row.Layer),binding.Source,assets.AssetsDir);
            foreach (var industry in industries.Industries.Concat(portals.Industries))
            foreach (var track in industry.AllTracks922)
            foreach (uint handle in track.Handles)
                specs.TryAdd(handle,(industry.RecordOffset,track.Index,track.Name));
        }
        foreach (var table in population.Actors.Values.Where(actor => actor.Tag == 0x74744f62))
        {
            var outlets = NativeObsPopulation93.CompositeMergeTrackIds98(table);
            int owner = DriverIndustryRuntimeSource98.ActorOffset(table.Key);
            for (int index=0;index<outlets.Count;index++)
                specs.TryAdd(outlets[index],(owner,index,index == outlets.Count-1 ? "tracki1" : $"tracko{index+1}"));
        }
        var definition = NativeTrackLineDefinition.Build((uint)coordinate.Edge,
            TrainSim.TrackDefinitionServices(binding,handle => specs.TryGetValue(handle,out var spec) ? spec : null));
        var spans = definition.Items.Select(item => item.Source.Handle).ToHashSet();
        var peers = new List<PriorityPeer98>();
        // Use the same serialized bank/row order as Driver's native OBS population.
        foreach (var peer in population.Actors.Values)
        {
            if (!TrackPriorityMarkerState98.IsPriorityMarker(peer.Resource) ||
                peer.Coordinate is not { Edge: >= 0 } onRail || !spans.Contains((uint)onRail.Edge)) continue;
            bool session = peer.Key.Member == PrioritySessionObs98;
            peers.Add(new(new(session,peer.Key.Id),TrackPriorityMarkerState98.Read(peer.Record.Capture()),
                (session ? _allowSession : _allowRoute) && (LayerFlagsCached97f10(peer.Layer)&6) == 0));
        }
        return peers;
    }

    private static uint EffectiveTrackPriority98(IEnumerable<uint?> values)
        => values.LastOrDefault(value => value is > 0) ?? NativeTrainPriorityNumber.Default;

    internal uint TrackPriority98(SurveyorEditorActor actor)
    {
        Ready(false);
        return EffectiveTrackPriority98(TrackPriorityPeers98(actor).Select(peer => peer.Stored));
    }

    internal void SetTrackPriority98(SurveyorEditorActor actor, uint value)
    {
        Ready();
        if (value is < 1 or > 3) throw new ArgumentOutOfRangeException(nameof(value));
        _ = EditableTrackside98(actor);
        var peers = TrackPriorityPeers98(actor);
        if (EffectiveTrackPriority98(peers.Select(peer => peer.Stored)) == value) return;
        if (EffectiveTrackPriority98(peers.Select(peer => peer.Writable ? value : peer.Stored)) != value)
            throw new InvalidOperationException("A marker later on this track line is in a locked, hidden, or read-only layer.");
        var changes = peers.Where(peer => peer.Writable && peer.Stored != value).ToArray();
        var route = changes.Where(peer => !peer.Actor.Session).Select(peer => peer.Actor.Id).ToArray();
        var session = changes.Where(peer => peer.Actor.Session).Select(peer => peer.Actor.Id).ToArray();
        if (route.Length == 0 || session.Length == 0)
        {
            bool useSession = session.Length != 0;
            Change(useSession ? Domain.Session : Domain.Route,TrackPriorityMarkerState98.Title,
                () => Source(useSession).ApplyTrackPriority98(useSession ? session : route,value));
            return;
        }
        Change(Domain.ObsPair98,TrackPriorityMarkerState98.Title,SetBothBanks,3);

        void SetBothBanks()
        {
            bool routeCommitted = false;
            _route.BeginStroke();
            try
            {
                _session.BeginStroke();
                _route.ApplyTrackPriority98(route,value);
                _session.ApplyTrackPriority98(session,value);
                _route.EndStroke();
                routeCommitted = true;
                _session.EndStroke();
            }
            catch (Exception error)
            {
                var failures=new List<Exception> { error };
                void Restore(Action restore)
                {
                    try { restore(); }
                    catch (Exception failure) { failures.Add(failure); }
                }
                if (_session.StrokeOpen) Restore(_session.CancelStroke);
                if (_route.StrokeOpen) Restore(_route.CancelStroke);
                else if (routeCommitted) Restore(_route.Undo);
                if (failures.Count>1) throw new AggregateException("Track Priority OBS rollback failed.",failures);
                throw;
            }
        }
    }
}
#endif
