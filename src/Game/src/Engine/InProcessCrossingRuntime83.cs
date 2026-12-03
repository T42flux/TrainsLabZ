using System.Security.Cryptography;
using System.Text.Json;

namespace TrainzLab.Engine;

/// <summary>The source Crossing native's automatic barrier decisions, translated
/// directly from attached rail zones and current complete train extents. This owns
/// decisions only; the existing window retains barrier animation and audio lifetime.</summary>
internal sealed class InProcessCrossingRuntime83
{
    internal sealed record Saved(int Index, bool Automatic, int State);
    private sealed class Owner
    {
        public required int Index;
        public bool Automatic = true;
        public int State;
        public readonly Dictionary<int,List<(double Start,double End)>> Zones = new();
    }
    private readonly InProcessRouteRegistry83.SourceGraph graph;
    private readonly List<Owner> owners = new();
    private Dictionary<int, (Owner Owner, JsonElement Source)>? roadOwners98;
    public string SourceSha256 { get; }
    public string? EffectiveGraphProof53 {get;}
    public long Frames { get; private set; }

    public InProcessCrossingRuntime83(InProcessRouteRegistry83 registry, string mapDirectory)
    {
        registry.EffectiveTrackInput53?.RequireForCrossings53(mapDirectory);
        graph = registry.RegistrationGraph;EffectiveGraphProof53=registry.EffectiveTrackInput53?.EffectiveGraphProof53;
        byte[] source = File.ReadAllBytes(Path.Combine(mapDirectory, "crossing_data.json"));
        SourceSha256 = Convert.ToHexString(SHA256.HashData(source)).ToLowerInvariant();
        using var document = JsonDocument.Parse(registry.EffectiveTrackInput53?.Assets93.NativeRemainingPlan93?.Scenery.Document("crossing_data.json")??source);
        if (document.RootElement.GetProperty("schema").GetString() != "trainzlab-crossing-data/1")
            throw new InvalidDataException("Unknown source crossing-zone schema.");
        var instances = document.RootElement.GetProperty("instances").EnumerateArray().ToArray();
        var activation93=CrossingActivation93.Load(mapDirectory);
        foreach (var registration in registry.Objects.Where(o => o.Kind == "crossing"))
        {
            var owner = new Owner { Index = registration.Index };
            JsonElement? matched = null; double best = double.PositiveInfinity;
            foreach (var candidate in instances)
            {
                if (candidate.TryGetProperty("native_compound_fresh98", out var fresh) && fresh.GetBoolean())
                {
                    string key = "route:compound-crossing:" + candidate.GetProperty("native_source_member").GetString() +
                        ":" + candidate.GetProperty("native_source_id").GetUInt32();
                    if (registration.VmKey == key) { matched = candidate; break; }
                    continue;
                }
                if (registration.VmKey.StartsWith("route:compound-crossing:", StringComparison.Ordinal)) continue;
                var pos = candidate.GetProperty("pos_gl");
                double dx = pos[0].GetDouble()-registration.Position[0], dz = pos[2].GetDouble()-registration.Position[2];
                double distance = Math.Sqrt(dx*dx+dz*dz);
                if (distance <= 3 && distance < best) { best = distance; matched = candidate; }
            }
            if (matched is { } instance)
            {
                if (instance.TryGetProperty("native_compound_fresh98", out var native) && native.GetBoolean() &&
                    instance.TryGetProperty("native_automatic_crossing98", out var automatic) && automatic.GetBoolean() &&
                    instance.TryGetProperty("trigger_pairs", out _) &&
                    instance.GetProperty("attached").EnumerateArray().Any(row =>
                        row.TryGetProperty("rail", out var roadRail) && roadRail.ValueKind == JsonValueKind.False))
                {
                    roadOwners98 ??= new();
                    roadOwners98.Add(owner.Index, (owner, instance.Clone()));
                }
                float approach93=CrossingActivation93.Distance(instance.GetProperty("kuid").GetString()!,activation93);
                foreach (var attachment in instance.GetProperty("attached").EnumerateArray())
                {
                    if (!attachment.TryGetProperty("rail", out var rail) || rail.ValueKind != JsonValueKind.True ||
                        !attachment.TryGetProperty("mid", out var midpoint)) continue;
                    var anchor53=midpoint.EnumerateArray().Select(v=>v.GetDouble()).ToArray();
                    var (edge,t)=registry.EffectiveTrackInput53 is{}current53
                        ?graph.Snap53(anchor53,current53.CrossingEdges53(attachment.GetProperty("handle").GetUInt32()))
                        :graph.Snap(anchor53);
                    foreach (int direction in new[] { 1, -1 })
                        foreach (var segment in graph.SegmentsFrom(edge, t, direction, approach93))
                        {
                            if (!owner.Zones.TryGetValue(segment.Edge, out var ranges)) owner.Zones.Add(segment.Edge, ranges = new());
                            ranges.Add((segment.Start, segment.End));
                        }
                }
            }
            owners.Add(owner);
        }
    }

    internal ClassicRoadTrafficGraph98.Crossing[] BindRoadCrossings98(TrainzLab.Assets.AuthoredRouteData current)
    {
        if (roadOwners98 is null) return [];
        // Original MOCrossing construction at 0x514d70 initializes phase 2. The binary visual
        // checkpoint has no saved road phase, so it is never used to restore that field.
        return roadOwners98.Values.Select(row => ClassicRoadTrafficBinding98.CrossingFromSource(
            row.Owner.Index, row.Source, current, ClassicRoadTrafficGraph98.CrossingPhase.Closed))
            .OfType<ClassicRoadTrafficGraph98.Crossing>().ToArray();
    }

    internal bool TryRoadAutomatic98(int index, out bool automatic)
    {
        automatic = false;
        if (roadOwners98 is null || !roadOwners98.TryGetValue(index, out var road)) return false;
        automatic = road.Owner.Automatic;
        return true;
    }

    public IReadOnlyList<Saved> Capture() => owners.Select(o => new Saved(o.Index, o.Automatic, o.State)).ToArray();
    public void Restore(IReadOnlyList<Saved> saved)
    {
        if (saved.Count != owners.Count || saved.Select(s => s.Index).Distinct().Count() != saved.Count ||
            saved.Any(s => s.State is not (0 or 1)) || !saved.Select(s => s.Index).SequenceEqual(owners.Select(o => o.Index)))
            throw new InvalidDataException("Saved crossing owners differ from the current source population.");
        for (int i = 0; i < owners.Count; i++) { owners[i].Automatic = saved[i].Automatic; owners[i].State = saved[i].State; }
    }
    public void SetAutomatic(int index, bool automatic) => Get(index).Automatic = automatic;
    public void SetState(int index, int state)
    {
        if (state is not (0 or 1)) throw new ArgumentOutOfRangeException(nameof(state));
        Get(index).State = state;
    }
    private Owner Get(int index) => owners.SingleOrDefault(o => o.Index == index)
        ?? throw new InvalidDataException("No current canonical crossing owns index " + index);

    private readonly List<List<InProcessRouteRegistry83.SourceGraph.Segment>> extentPool93 = new();
    // build97-fix6: this frame's train segments by edge (lists reused; only the ones filled this frame are cleared).
    private readonly Dictionary<int,List<InProcessRouteRegistry83.SourceGraph.Segment>> segmentsByEdge97f6 = new();
    private readonly List<List<InProcessRouteRegistry83.SourceGraph.Segment>> filled97f6 = new();
    public GslCrossingState[] Step(IReadOnlyList<GslTrainFeed> trains)
    {
        // build93-fix1: per-train segment lists are reused between steps.
        while (extentPool93.Count < trains.Count) extentPool93.Add(new());
        var extents = extentPool93; int used93 = 0;
        foreach (var train in trains)
        {
            var segments = extentPool93[used93++]; segments.Clear();
            foreach (var vehicle in train.Vehicles)
            {
                if(!vehicle.RailAvailable)
                {
                    // A canonical detached actor still exists in the train,
                    // but its removed track registration occupies no rail zone.
                    if(vehicle.Edge!=-1||BitConverter.SingleToUInt32Bits(vehicle.T)!=0||vehicle.Dir!=0||
                        !float.IsFinite(vehicle.Length)||vehicle.Length<=0)
                        throw new InvalidDataException("Crossing observation has an invalid detached rail tuple.");
                    continue;
                }
                graph.ValidateVehicleCoordinate53(vehicle.Edge, vehicle.T);
                double length = Math.Max(vehicle.Length, 1), half = length*.5;
                if (!double.IsFinite(length)) throw new InvalidDataException("Crossing observation has an invalid vehicle length.");
                int travel = vehicle.Dir < 0 ? -1 : 1;
                var rear = graph.PointAtDistance(vehicle.Edge, vehicle.T, -travel, half);
                if (rear is { } start) graph.SegmentsInto93(start.Edge, start.T, travel, length, segments);
                else graph.SegmentsInto93(vehicle.Edge, vehicle.T, travel, half, segments);
            }
        }
        // build97-fix6 (Outback lag): index the frame's train segments by edge once; each crossing then looks only at
        // the edges of its own zones (was every crossing x every segment of every train). Same pairs, same result.
        foreach (var list97f6 in filled97f6) list97f6.Clear();
        filled97f6.Clear();
        for (int e93 = 0; e93 < used93; e93++)
            foreach (var segment in extents[e93])
            {
                if (!segmentsByEdge97f6.TryGetValue(segment.Edge, out var list97f6)) segmentsByEdge97f6[segment.Edge] = list97f6 = new();
                if (list97f6.Count == 0) filled97f6.Add(list97f6);
                list97f6.Add(segment);
            }
        var result = new GslCrossingState[owners.Count];
        for (int i = 0; i < owners.Count; i++)
        {
            Owner owner = owners[i]; bool near = false;
            if (owner.Automatic && owner.Zones.Count != 0)
            {
                foreach (var (edge97f6, zones) in owner.Zones)
                {
                    if (!segmentsByEdge97f6.TryGetValue(edge97f6, out var onEdge97f6) || onEdge97f6.Count == 0) continue;
                    foreach (var segment in onEdge97f6)
                    {
                        foreach (var zone in zones)
                            if (segment.Start < zone.End-1e-9 && zone.Start < segment.End-1e-9) { near = true; break; }
                        if (near) break;
                    }
                    if (near) break;
                }
                owner.State = near ? 1 : 0;
            }
            result[i] = new() { Index = owner.Index, Closed = owner.State == 1, Near = near };
        }
        Frames++;
        return result;
    }
}
