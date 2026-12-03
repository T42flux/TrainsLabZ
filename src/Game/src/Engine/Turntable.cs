using System.Text.Json;
using OpenTK.Mathematics;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

/// <summary>Record63 F01 prototype: one connected outlet ray of a turntable.
/// <see cref="NearEnd"/> is the endpoint on the deck ring, <see cref="RayYawDeg"/>
/// its direction from the pivot in the track yaw convention
/// (atan2(x, -z), the same convention as <see cref="TrackNetwork.YawDeg"/>).
/// <see cref="NearEdges"/> lists the network edges adjacent at that endpoint
/// (the first edge of the outlet's source chain).</summary>
public sealed class TurntableOutlet
{
    public required uint Handle { get; init; }
    public required string Kind { get; init; }
    public required int NearKnot { get; init; }
    public required Vector3 NearEnd { get; init; }
    public required Vector3 FarEnd { get; init; }
    public required float RayYawDeg { get; init; }
    public int[] NearEdges { get; set; } = Array.Empty<int>();
}

/// <summary>Record63 F01 prototype: decoded bOtt turntable. All geometry comes
/// from the source-derived map data (special_records.json + link_handles.json);
/// nothing here invents deck geometry. <see cref="DeckA0"/>/<see cref="DeckB0"/>
/// are the saved deck endpoints (the section whose two ends sit on the ring),
/// <see cref="SavedYawDeg"/> its saved A-to-B yaw, and the stop list is the set
/// of distinct outlet ray yaws.</summary>
public sealed class TurntableRecord
{
    public required string Kuid { get; init; }
    public required int RecordOffset { get; init; }
    internal uint? SourceActorId98 { get; init; }
    public NativeDomainKey93? CompoundOwner98 { get; init; }
    internal bool AuthoredGridOpening98 { get; init; }
    internal ClassicLinearTurntable98? Linear98 { get; init; }
    internal float LinearRenderYaw98 { get; init; }
    public required Vector3 Pivot { get; init; }
    public required float SavedYawDeg { get; init; }
    public required int DeckHandle { get; init; }
    public required float RingRadiusM { get; init; }
    public required Vector3 DeckA0 { get; init; }
    public required Vector3 DeckB0 { get; init; }
    public required List<TurntableOutlet> Outlets { get; init; }
    /// <summary>The authored special_records outlet order (deck included): the native
    /// per-outlet spec identity order (tracko1..trackoN-1, last = tracki1).</summary>
    public IReadOnlyList<uint> AuthoredOutletOrder { get; init; } = Array.Empty<uint>();
    public int[] DeckEdges { get; set; } = Array.Empty<int>();
    public List<float> StopYawsDeg { get; set; } = new();

    // Ordered angle arrays from the original mobile-1, mobile-2 and Android turntable configs.
    // ANG1 0x37423c uses these local angles, including stops without a road.
    private float[]? RouteSourceStopAngles98 { get; init; }
    internal ReadOnlySpan<float> AuthoredStopAngles98 => RouteSourceStopAngles98 is { } source ? source : Kuid switch
    {
        "-1:100385" => [0f, 10f, 20f, 30f, 40f, 50f, 60f, 180f, 190f, 200f, 210f, 220f, 230f, 240f],
        "-1:100506" => [0f, 165f, 180f, 345f],
        "-1:100568" => [0f, 10f, 20f, 30f, 35f, 40f, 50f, 60f, 180f, 190f, 200f, 210f, 215f, 220f, 230f, 240f],
        "-1:101239" => [0f, 10f, 20f, 30f, 40f, 50f, 60f, 180f, 190f, 200f, 210f, 220f, 230f, 240f],
        _ => [],
    };

    public float DeckLengthM => (DeckB0 - DeckA0).Length;

    /// <summary>Decode every bOtt record of a registered map. Returns an empty
    /// list when the map has no special_records.json (e.g. British).</summary>
    public static List<TurntableRecord> LoadFromMap(SceneAssets assets)
    {
        string path = Path.Combine(assets.AssetsDir, "maps", assets.MapId,
            "special_records.json");
        var result = new List<TurntableRecord>();
        if (!File.Exists(path))
            return result;
        byte[] source = assets.NativeRemainingPlan93 is not null
            ? NativeEffectiveMetadata93.Read(assets, NativeEffectiveMetadata93.DirectoryFor(assets), "special_records.json")
            : File.ReadAllBytes(path);
        HighlandCompoundDriver98.ValidateTableBank(assets,source);
        using JsonDocument doc = JsonDocument.Parse(source);
        if (doc.RootElement.ValueKind != JsonValueKind.Array)
            throw new InvalidDataException("special_records.json is not an array");
        SourceLinkEdgeIndex88? index = null;
        foreach (JsonElement row in doc.RootElement.EnumerateArray())
        {
            if (!row.TryGetProperty("classification", out JsonElement cls) ||
                cls.GetString() != "turntable")
                continue;
            // One read-only authored topology index per decode; every outlet
            // still validates its own endpoints, style, edge ordering and length.
            result.Add(Decode(assets, row, index ??= new SourceLinkEdgeIndex88(assets)));
        }
        return result;
    }

    private static TurntableRecord Decode(SceneAssets assets, JsonElement row, SourceLinkEdgeIndex88 index)
    {
        string kuid = row.GetProperty("kuid").GetString()!;
        int offset = row.GetProperty("offset").GetInt32();
        JsonElement pos = row.GetProperty("position");
        Vector3 pivot = new(pos[0].GetSingle(), pos[1].GetSingle(),
            pos[2].GetSingle());
        _ = row.TryGetProperty("rotationRad", out _);

        var sections = new List<(uint Handle, string Kind, Vector3 A, Vector3 B,
            int KnotA, int KnotB)>();
        // The authored outlet order (deck included): the native per-outlet spec-run order is
        // tracko1..tracko<N-1> for every outlet but the last, whose spec record is tracki1.
        var authoredOrder = new List<uint>();
        foreach (JsonElement o in row.GetProperty("outlets").EnumerateArray())
        {
            uint handle = o.GetProperty("handle").GetUInt32();
            authoredOrder.Add(handle);
            LinkHandle? lh = index.Find(assets, handle);
            if (lh is null)
                throw new InvalidDataException(
                    $"turntable {kuid}: outlet {handle} has no link_handles record");
            sections.Add((handle, lh.Kind, ToVector(lh.A), ToVector(lh.B),
                lh.KnotA, lh.KnotB));
        }

        float Horiz(Vector3 p) =>
            MathF.Sqrt(MathF.Pow(p.X - pivot.X, 2) + MathF.Pow(p.Z - pivot.Z, 2));

        float minNear = sections.Min(s => MathF.Min(Horiz(s.A), Horiz(s.B)));
        var deck = row.TryGetProperty("deck_handle98", out var deckHandle)
            ? sections.Single(s => s.Handle == deckHandle.GetUInt32())
            : sections.First(s => MathF.Abs(Horiz(s.A) - Horiz(s.B)) < 0.05f && Horiz(s.A) < minNear + 0.1f);
        float ring = 0.5f * (Horiz(deck.A) + Horiz(deck.B));
        Vector3 deckA0 = Horiz(deck.A) < Horiz(deck.B) ? deck.A : deck.B;
        Vector3 deckB0 = Horiz(deck.A) < Horiz(deck.B) ? deck.B : deck.A;
        // Saved deck yaw in the track convention (atan2(x, -z)); the
        // special_records yawDeg field is an export artifact (181.67 vs the
        // geometric 178.33 for AU1), so it is deliberately not used.
        float savedYaw = TrackNetwork.YawDeg(deckB0 - deckA0);

        float[]? routeSourceStops = null;
        bool authoredGridOpening = false;
        ClassicLinearTurntable98? linear = null;
        float linearRenderYaw = 0f;
#if TRAINZLAB_SURVEYOR_90S1
        if (row.TryGetProperty("native_compound_fresh98", out var freshSource) && freshSource.GetBoolean() &&
            assets.NativeRemainingPlan93?.Source.Obs.Actors.TryGetValue(new NativeDomainKey93(
                row.GetProperty("native_source_member").GetString()!, row.GetProperty("native_source_id").GetUInt32()),
                out var sourceActor) == true &&
            assets.LocalAddons98.RigidCompounds98.GetValueOrDefault(sourceActor.Resource)?.Rotary is { } rotary)
        {
            if (sourceActor.Tag != 0x74744f62 ||
                !NativeObsPopulation93.CompositeMergeTrackIds98(sourceActor).SequenceEqual(authoredOrder) ||
                authoredOrder[rotary.DeckSpan] != deck.Handle)
                throw new InvalidDataException("Turntable stop authority differs from its saved deck.");
            routeSourceStops = rotary.Angles;
            authoredGridOpening = rotary.Opening.HasValue;
            linear = rotary.Linear;
            linearRenderYaw = MathHelper.RadiansToDegrees(BitConverter.UInt32BitsToSingle(sourceActor.YawBits));
        }
#endif
        var sweptEndpoints = linear?.Stops.SelectMany(stop =>
        {
            Vector3 displacement = linear.DeckDisplacement(stop, linearRenderYaw);
            return new[] { deckA0 + displacement, deckB0 + displacement };
        }).ToArray();
        bool ReachesDeck(Vector3 point) => sweptEndpoints?.Any(end => ClassicLinearTurntable98.CanJoin(point, end)) == true;

        var sectionHandles = sections.Select(s => s.Handle).ToHashSet();
        var outletRows = new List<(uint Handle, string Kind, Vector3 Near,
            Vector3 Far, int NearKnot)>();
        var ringKnots = new HashSet<int>();
        foreach (var s in sections)
        {
            bool aNear = Horiz(s.A) < Horiz(s.B);
            if (linear is not null)
            {
                if (s.Handle == deck.Handle) continue;
                bool aJoins = ReachesDeck(s.A), bJoins = ReachesDeck(s.B);
                if (!aJoins && !bJoins) continue; // Authored extensions remain ordinary rail.
                if (aJoins && bJoins)
                    throw new InvalidDataException("Classic traverser outlet has two moving-deck ends.");
                aNear = aJoins;
            }
            ringKnots.Add(aNear ? s.KnotA : s.KnotB);
            if (s.Handle == deck.Handle)
                continue;
            outletRows.Add((s.Handle, s.Kind, aNear ? s.A : s.B,
                aNear ? s.B : s.A, aNear ? s.KnotA : s.KnotB));
        }
        foreach (LinkHandle h in assets.LinkHandles)
        {
            if (sectionHandles.Contains(h.Handle) || h.Class != "rail")
                continue;
            if (!ringKnots.Contains(h.KnotA) && !ringKnots.Contains(h.KnotB))
                continue;
            Vector3 a = ToVector(h.A), b = ToVector(h.B);
            bool aNear = linear is null ? Horiz(a) < Horiz(b) : ringKnots.Contains(h.KnotA);
            outletRows.Add((h.Handle, h.Kind, aNear ? a : b, aNear ? b : a,
                aNear ? h.KnotA : h.KnotB));
        }

        var outlets = new List<TurntableOutlet>();
        foreach (var o in outletRows)
        {
            Vector3 rel = o.Near - pivot;
            float ray = TrackNetwork.YawDeg(rel);
            var outlet = new TurntableOutlet
            {
                Handle = o.Handle,
                Kind = o.Kind,
                NearKnot = o.NearKnot,
                NearEnd = o.Near,
                FarEnd = o.Far,
                RayYawDeg = ray,
            };
            try
            {
                outlet.NearEdges = TrackNetwork.ResolveHandleSourceEdges(
                    assets, o.Handle, out _, index);
            }
            catch (InvalidDataException)
            {
                outlet.NearEdges = Array.Empty<int>();
            }
            outlets.Add(outlet);
        }

        if (assets.MapId == NorthbayFreeDrive98.MapId && kuid == "63290:38201")
        {
            const string northbayTrack = "627a1e2a12f018e6dd2662f384cfb4731426e56cdec805ba357f1e9f3e55b7c5";
            const string northbayObjects = "4d5aa9dd2606abc394391ba6cb852644ec02beceab4ea76349037fa00b38f7eb";
            string original = Path.Combine(assets.AssetsDir, "maps", assets.MapId, "native-source", "route", "mapfile.obs");
            var edited = assets.NativeRemainingPlan93?.Source;
            bool hasOriginalTrack = assets.AuthoredRoute?.Sha256 == northbayTrack ||
                assets.HasVerifiedRouteOnlyPopulation98 && edited is not null &&
                edited.OriginalHashes["route/mapfile.trk"] == northbayTrack &&
                edited.OriginalHashes["route/mapfile.obs"] == edited.Hashes["route/mapfile.obs"] &&
                assets.NativeCompletion93?.Original.AuthoredRoute is { } sourceTrack &&
                sourceTrack.Sha256 == northbayTrack && assets.AuthoredRoute is { } activeTrack &&
                SameAuthoredTableTrack98(sourceTrack, activeTrack, authoredOrder);
            bool hasOriginalActor = offset == 340124;
            if (!hasOriginalActor && assets.HasVerifiedRouteOnlyPopulation98 && edited is not null &&
                row.TryGetProperty("originalSourceOffset98", out var sourceOffset) && sourceOffset.GetInt32() == 340124 &&
                row.TryGetProperty("native_source_member", out var sourceMember) && sourceMember.GetString() == "route/mapfile.obs" &&
                row.TryGetProperty("native_source_id", out var sourceId) && sourceId.GetUInt32() == 6539 &&
                edited.Obs.Actors.TryGetValue(new NativeDomainKey93("route/mapfile.obs", 6539), out var actor))
                hasOriginalActor = offset == actor.IdOffset + 4;
            if (!hasOriginalTrack || !hasOriginalActor || row.GetProperty("recordId").GetUInt32() != 6539 ||
                deck.Handle != 998 || !authoredOrder.SequenceEqual(new uint[] { 990, 991, 992, 996, 997, 998 }) ||
                UserSessionSourceCoordinator93.HashFile(original, 4 * 1024 * 1024) != northbayObjects)
                throw new InvalidDataException("Northbay's original turntable and stop authority differ.");
            // The exact 63290:38201:0 config angle list (811168ef...db310).
            routeSourceStops = [0f, 20f, 160f, 180f, 200f, 340f];
        }
        var record = new TurntableRecord
        {
            Kuid = kuid,
            RecordOffset = offset,
            SourceActorId98 = row.TryGetProperty("recordId", out var sourceId98) ? sourceId98.GetUInt32() : null,
            RouteSourceStopAngles98 = routeSourceStops,
            AuthoredGridOpening98 = authoredGridOpening,
            Linear98 = linear,
            LinearRenderYaw98 = linearRenderYaw,
            CompoundOwner98 = row.TryGetProperty("native_compound_fresh98", out var fresh) && fresh.GetBoolean()
                ? new NativeDomainKey93(row.GetProperty("native_source_member").GetString()!, row.GetProperty("native_source_id").GetUInt32())
                : null,
            Pivot = pivot,
            SavedYawDeg = savedYaw,
            DeckHandle = (int)deck.Handle,
            RingRadiusM = ring,
            DeckA0 = deckA0,
            DeckB0 = deckB0,
            Outlets = outlets,
            AuthoredOutletOrder = authoredOrder,
        };
        try
        {
            record.DeckEdges = TrackNetwork.ResolveHandleSourceEdges(assets,
                deck.Handle, out _, index);
        }
        catch (InvalidDataException)
        {
            record.DeckEdges = Array.Empty<int>();
        }
        record.StopYawsDeg = outlets.Select(o => o.RayYawDeg)
            .Select(y => MathF.Round(y, 3))
            .Distinct()
            .OrderBy(y => y)
            .ToList();
        return record;
    }

    private static bool SameAuthoredTableTrack98(AuthoredRouteData original, AuthoredRouteData active,
        IReadOnlyList<uint> sectionHandles)
    {
        var endpoints = new HashSet<uint>();
        foreach (uint handle in sectionHandles)
        {
            if (!original.Links.TryGetValue(handle, out var before) ||
                !active.Links.TryGetValue(handle, out var after) ||
                before.Start != after.Start || before.End != after.End || before.Kuid != after.Kuid ||
                before.Kind != after.Kind || before.Flags != after.Flags ||
                !before.Children.SequenceEqual(after.Children) ||
                !SameLabel(before.BridgeLabel, after.BridgeLabel))
                return false;
            endpoints.Add(before.Start);
            endpoints.Add(before.End);
        }
        foreach (uint endpoint in endpoints)
        {
            if (!original.Knots.TryGetValue(endpoint, out var before) ||
                !active.Knots.TryGetValue(endpoint, out var after) ||
                before.Point.Sector != after.Point.Sector ||
                !SamePoint(before.Point.Position, after.Point.Position) ||
                !before.Handles.SequenceEqual(after.Handles) ||
                !before.Groups.SequenceEqual(after.Groups))
                return false;
        }
        return true;

        static bool SameLabel(IReadOnlyList<byte>? a, IReadOnlyList<byte>? b) =>
            a is null ? b is null : b is not null && a.SequenceEqual(b);

        static bool SamePoint(Vector3 a, Vector3 b) =>
            BitConverter.SingleToInt32Bits(a.X) == BitConverter.SingleToInt32Bits(b.X) &&
            BitConverter.SingleToInt32Bits(a.Y) == BitConverter.SingleToInt32Bits(b.Y) &&
            BitConverter.SingleToInt32Bits(a.Z) == BitConverter.SingleToInt32Bits(b.Z);
    }

    private static Vector3 ToVector(float[] v) => new(v[0], v[1], v[2]);
}

/// <summary>Record63 F01 prototype: turntable runtime over the real graph.
///
/// Design (see findings.md):
///  - the deck is the source chain whose two ends sit on the ring;
///  - stops are the distinct outlet ray yaws, connected dynamically:
///    <see cref="ITurntableNetwork.RouteAt"/> opens exactly the aligned
///    connections and gates every other transition at a deck/ring vertex;
///  - rotation moves the deck's live endpoints about the vertical axis through
///    the pivot; vehicles standing on deck edges keep their (edge, s) poses and
///    therefore rotate with the deck;
///  - a rotation is refused while a train straddles the deck (unsafe) or while
///    the deck is locked; entry/exit is gated while the deck moves.
/// </summary>
public sealed class TurntableNetwork : ITurntableNetwork
{
    public sealed class Table
    {
        public required TurntableRecord Record { get; init; }
        public int[] DeckEdges { get; set; } = Array.Empty<int>();
        public bool[] EdgeFlipped { get; set; } = Array.Empty<bool>();
        public float[] EdgeStart { get; set; } = Array.Empty<float>();
        public int FirstEdge { get; set; }
        public int LastEdge { get; set; }
        public int StaticA { get; set; }
        public int StaticB { get; set; }

        public float DeltaDeg;                       // rotation from the saved pose
        public float TargetDeltaDeg;
        private float _linearFrame98;
        internal int LinearTargetStop98;
        internal Vector3 LinearDisplacement98 { get; private set; }
        internal float LinearFrame98
        {
            get => _linearFrame98;
            set
            {
                if (_linearFrame98 == value) return;
                _linearFrame98 = value;
                LinearDisplacement98 = Record.Linear98?.DeckDisplacement(value, Record.LinearRenderYaw98) ?? Vector3.Zero;
            }
        }
        public float SignedVelocityDegPerSec;
        public bool Moving;
        public bool Locked;
        public int TargetStop = -1;
        public string? LastReason;

        public float YawDeg => Record.SavedYawDeg + DeltaDeg;
        public float DeckLengthM => Record.DeckLengthM;
    }

    // fix2, exact original law (libtrainz_ang1gs MOTurntable): the spec loader (0x37423c) gives a turntable
    // whose config has an "angle" stop list (both original turntables do) a constant 0.1 rad/s, stops converted
    // from degrees, looping, full circle 2*pi. The per-frame step (0x36fea8) moves min(|remaining|, speed*dt)
    // toward the target: no acceleration or braking, full speed at once, last step exactly the remainder.
    // (Was a 1.5 deg/s prototype with a 0.5 deg/s^2 ramp.)
    public const float OriginalRotationRadPerSec = 0.1f;
    public const float MaxRotationDegPerSec = OriginalRotationRadPerSec * (180f / MathF.PI);
    public const float AlignmentToleranceDeg = 0.05f;

    private readonly List<Table> _tables = new();
    private readonly Dictionary<int, Table> _deckEdgeOwner = new();
    private TrackNetwork? _network;
    // build97-fix6 (Outback lag): every step of every route walk (junction arrows, junction sounds, AI routing) asked
    // every turntable whether it routes the step, with linear searches of each deck chain and outlet chain. Only a deck
    // or outlet edge, or a deck's static end vertex, can give anything but Pass/false, so ordinary track returns at once
    // with the same result. The index is immutable once built (read from the world worker and the main thread).
    private sealed class RouteIndex97f6
    {
        internal readonly HashSet<int> Edges = new(), Ends = new(); internal int Serial;
        // build97-fix7: flat flags, one array read per route step (it runs at every vertex of every car's geometry walk).
        internal bool[] EdgeFlags = Array.Empty<bool>(), EndFlags = Array.Empty<bool>();
        internal bool Edge(int e) => (uint)e < (uint)EdgeFlags.Length && EdgeFlags[e];
        internal bool End(int v) => (uint)v < (uint)EndFlags.Length && EndFlags[v];
        internal void Seal() { EdgeFlags = Flags(Edges); EndFlags = Flags(Ends); }
        private static bool[] Flags(HashSet<int> set)
        {
            int max = -1; foreach (int i in set) if (i > max) max = i;
            var flags = new bool[max + 1]; foreach (int i in set) if (i >= 0) flags[i] = true;
            return flags;
        }
    }
    private volatile RouteIndex97f6? _routeIndex97f6;
    private int _attachSerial97f6;
    private RouteIndex97f6 RouteIndexFor97f6()
    {
        var index = _routeIndex97f6;
        if (index is not null && index.Serial == _attachSerial97f6) return index;
        var built = new RouteIndex97f6 { Serial = _attachSerial97f6 };
        foreach (Table t in _tables)
        {
            foreach (int e in t.DeckEdges) built.Edges.Add(e);
            foreach (var o in t.Record.Outlets) foreach (int e in o.NearEdges) built.Edges.Add(e);
            built.Ends.Add(t.StaticA); built.Ends.Add(t.StaticB);
        }
        built.Seal(); // build97-fix7
        _routeIndex97f6 = built;
        return built;
    }

    public TurntableNetwork(IEnumerable<TurntableRecord> records)
    {
        foreach (TurntableRecord r in records)
            _tables.Add(new Table { Record = r });
    }

    public IReadOnlyList<Table> Tables => _tables;

    public void Attach(TrackNetwork network)
    {
        _network = network;
        _attachSerial97f6++; // build97-fix6: rebuild the route index after the deck chains are re-ordered
        foreach (Table t in _tables)
        {
            (int[] chain, bool[] flipped, int aVertex, int bVertex) =
                OrderChain(network, t.Record);
            if (chain.Length != t.Record.DeckEdges.Length)
                throw new InvalidDataException(
                    $"turntable {t.Record.Kuid}: deck chain is not a path " +
                    $"({chain.Length} of {t.Record.DeckEdges.Length} edges)");
            t.DeckEdges = chain;
            t.EdgeFlipped = flipped;
            t.EdgeStart = new float[chain.Length];
            t.FirstEdge = chain[0];
            t.LastEdge = chain[^1];
            t.StaticA = aVertex;
            t.StaticB = bVertex;
            float start = 0f;
            for (int i = 0; i < chain.Length; i++)
            {
                t.EdgeStart[i] = start;
                start += network.Edge(chain[i]).Length;
                _deckEdgeOwner[chain[i]] = t;
            }
            if (MathF.Abs(start - t.Record.DeckLengthM) > 0.25f)
                throw new InvalidDataException(
                    $"turntable {t.Record.Kuid}: deck chain length {start:F3} " +
                    $"does not match the saved span {t.Record.DeckLengthM:F3}");
        }
        network.Turntables = this;
    }

    /// <summary>Order the deck source chain from the A0 end to the B0 end,
    /// recording for every edge whether its stored A endpoint faces B0 (the
    /// walk entered it at its B). Edge positions are measured from the chain
    /// A0 end, never from a possibly reversed stored direction.</summary>
    private static (int[] Edges, bool[] Flipped, int AVertex, int BVertex)
        OrderChain(TrackNetwork network, TurntableRecord record)
    {
        var set = record.DeckEdges.ToHashSet();
        var count = new Dictionary<int, int>();
        foreach (int e in record.DeckEdges)
        {
            foreach (int v in new[] { network.Edge(e).A, network.Edge(e).B })
                count[v] = count.GetValueOrDefault(v) + 1;
        }
        List<int> ends = count.Where(kv => kv.Value == 1)
            .Select(kv => kv.Key).ToList();
        if (ends.Count != 2)
            throw new InvalidDataException(
                $"turntable {record.Kuid}: deck chain has {ends.Count} end " +
                "vertices (expected 2)");
        int aVertex = (network.Vertex(ends[0]) - record.DeckA0).Length <
            (network.Vertex(ends[1]) - record.DeckA0).Length ? ends[0] : ends[1];
        int bVertex = aVertex == ends[0] ? ends[1] : ends[0];
        var edges = new List<int>();
        var flipped = new List<bool>();
        int current = aVertex;
        while (set.Count > 0)
        {
            int next = -1;
            bool flip = false;
            foreach (int e in set)
            {
                TrackNetwork.EdgeInfo info = network.Edge(e);
                if (info.A == current)
                {
                    next = e;
                    flip = false;
                    break;
                }
                if (info.B == current)
                {
                    next = e;
                    flip = true;
                    break;
                }
            }
            if (next < 0)
                break;
            edges.Add(next);
            flipped.Add(flip);
            set.Remove(next);
            current = flip ? network.Edge(next).A : network.Edge(next).B;
        }
        return (edges.ToArray(), flipped.ToArray(), aVertex, bVertex);
    }

    /// <summary>Distance along the deck chain from the A0 end for pose S on a
    /// chain edge (accounts for source edge direction).</summary>
    private float DistanceFromA(Table t, int index, float s)
    {
        float length = _network!.Edge(t.DeckEdges[index]).Length;
        return t.EdgeFlipped[index]
            ? t.EdgeStart[index] + (length - s)
            : t.EdgeStart[index] + s;
    }

    public bool IsDeckEdge(int edge) => _deckEdgeOwner.ContainsKey(edge);

    private Vector3 LiveEnd(Table t, bool aEnd)
    {
        Vector3 saved = aEnd ? t.Record.DeckA0 : t.Record.DeckB0;
        if (t.Record.Linear98 is not null)
        {
            Vector3 translated = saved + t.LinearDisplacement98;
            foreach (var outlet in t.Record.Outlets)
                if (ClassicLinearTurntable98.CanJoin(translated, outlet.NearEnd)) return outlet.NearEnd;
            return translated;
        }
        Vector3 rel = saved - t.Record.Pivot;
        float radius = MathF.Sqrt(rel.X * rel.X + rel.Z * rel.Z);
        float baseYaw = MathF.Atan2(rel.X, -rel.Z);
        float yaw = baseYaw + MathHelper.DegreesToRadians(t.DeltaDeg);
        return t.Record.Pivot + new Vector3(radius * MathF.Sin(yaw), rel.Y,
            -radius * MathF.Cos(yaw));
    }

    public Vector3 LiveA(Table t) => LiveEnd(t, true);
    public Vector3 LiveB(Table t) => LiveEnd(t, false);

    internal Vector3 PlaceLinearDeckPoint98(Table t, Vector3 point)
    {
        Vector3 savedAxis = t.Record.DeckB0 - t.Record.DeckA0;
        float arc = Vector3.Dot(point - t.Record.DeckA0, savedAxis) / savedAxis.LengthSquared;
        return point + Vector3.Lerp(LiveA(t) - t.Record.DeckA0, LiveB(t) - t.Record.DeckB0, arc);
    }

    private float EndYaw(Table t, bool aEnd)
    {
        Vector3 saved = aEnd ? t.Record.DeckA0 : t.Record.DeckB0;
        Vector3 rel = saved - t.Record.Pivot;
        float baseYaw = MathF.Atan2(rel.X, -rel.Z);
        return MathHelper.RadiansToDegrees(baseYaw) + t.DeltaDeg;
    }

    public bool SampleDeck(int edge, float s, out Vector3 position, out Vector3 tangent)
    {
        position = default;
        tangent = Vector3.UnitZ;
        if (!_deckEdgeOwner.TryGetValue(edge, out Table? t))
            return false;
        int index = Array.IndexOf(t.DeckEdges, edge);
        if (index < 0)
            return false;
        Vector3 a = LiveA(t);
        Vector3 b = LiveB(t);
        Vector3 span = b - a;
        float length = span.Length;
        if (length < 1e-6f)
            return false;
        Vector3 chainTangent = span / length;
        position = a + chainTangent * DistanceFromA(t, index, s);
        // TrackPose.S increases from the stored edge A to B, including on a
        // segment whose storage order is opposite the live deck chain.
        tangent = t.EdgeFlipped[index] ? -chainTangent : chainTangent;
        return true;
    }

    public bool ProjectDeck(int edge, Vector3 point, out float distance, out float s)
    {
        distance = 0f;
        s = 0f;
        if (!SampleDeck(edge, 0f, out Vector3 a, out Vector3 u))
            return false;
        float len = _network!.Edge(edge).Length;
        Vector3 ab = u * len;
        float t0 = ab.LengthSquared > 1e-9f
            ? Math.Clamp(Vector3.Dot(point - a, ab) / ab.LengthSquared, 0f, 1f)
            : 0f;
        Vector3 projection = a + ab * t0;
        distance = (point - projection).Length;
        s = t0 * len;
        return true;
    }

    // ------------------------------------------------------------ connection

    public TurntableOutlet? OutletForEdge(Table t, int edge)
    {
        // A route walk calls this even for ordinary track. Keep first-match
        // source order without allocating a predicate/iterator at every edge.
        var outlets=t.Record.Outlets;
        for(int i=0;i<outlets.Count;i++)
            if(Array.IndexOf(outlets[i].NearEdges,edge)>=0)return outlets[i];
        return null;
    }

    /// <summary>First source-chain edge of the outlet (the one at the ring).</summary>
    public int NearEdgeOf(Table t, TurntableOutlet o)
    {
        int best = o.NearEdges[0];
        float bestDistance = float.MaxValue;
        foreach (int e in o.NearEdges)
        {
            TrackNetwork.EdgeInfo info = _network!.Edge(e);
            float da = (_network.Vertex(info.A) - o.NearEnd).Length;
            float db = (_network.Vertex(info.B) - o.NearEnd).Length;
            float d = MathF.Min(da, db);
            if (d < bestDistance)
            {
                bestDistance = d;
                best = e;
            }
        }
        return best;
    }

    private TurntableOutlet? OutletForVertex(Table t, int vertex)
    {
        if (_network is null)
            return null;
        foreach (TurntableOutlet o in t.Record.Outlets)
        {
            if (o.NearEdges.Length == 0)
                continue;
            int e = NearEdgeOf(t, o);
            TrackNetwork.EdgeInfo info = _network.Edge(e);
            Vector3 a = _network.Vertex(info.A);
            Vector3 b = _network.Vertex(info.B);
            bool nearIsA = (a - o.NearEnd).Length < (b - o.NearEnd).Length;
            if (nearIsA ? info.A == vertex : info.B == vertex)
                return o;
        }
        return null;
    }

    public int EndAlignedToOutlet(Table t, TurntableOutlet outlet)
    {
        if (t.Record.Linear98 is not null)
        {
            Vector3 offset = t.LinearDisplacement98;
            if (ClassicLinearTurntable98.CanJoin(t.Record.DeckA0 + offset, outlet.NearEnd)) return 0;
            if (ClassicLinearTurntable98.CanJoin(t.Record.DeckB0 + offset, outlet.NearEnd)) return 1;
            return -1;
        }
        for (int end = 0; end < 2; end++)
        {
            float delta = Wrap180(EndYaw(t, end == 0) - outlet.RayYawDeg);
            if (MathF.Abs(delta) <= AlignmentToleranceDeg)
                return end;
        }
        return -1;
    }

    private TurntableOutlet? OutletAlignedToEnd(Table t, int end)
    {
        foreach (TurntableOutlet o in t.Record.Outlets)
            if (EndAlignedToOutlet(t, o) == end)
                return o;
        return null;
    }

    public TurntableRouting RouteAt(int vertex, int incomingEdge,
        out int nextEdge, out sbyte nextDir, out string reason)
    {
        nextEdge = -1;
        nextDir = 0;
        reason = "";
        if (_network is null)
            return TurntableRouting.Pass;
        var route97f6 = RouteIndexFor97f6(); // build97-fix6
        if (!route97f6.Edge(incomingEdge) && !route97f6.End(vertex)) // build97-fix7: flat flags
            return TurntableRouting.Pass;
        foreach (Table t in _tables)
        {
            bool incomingIsDeck = Array.IndexOf(t.DeckEdges, incomingEdge) >= 0;
            if (incomingIsDeck)
            {
                int end = vertex == t.StaticA ? 0 : vertex == t.StaticB ? 1 : -1;
                if (end < 0)
                    continue;   // interior deck vertex: ordinary continuation
                if (t.Moving)
                {
                    reason = $"turntable {t.Record.Kuid}: deck is moving";
                    t.LastReason = reason;
                    return TurntableRouting.Blocked;
                }
                TurntableOutlet? outlet = OutletAlignedToEnd(t, end);
                if (outlet is null)
                {
                    reason = $"turntable {t.Record.Kuid}: deck end " +
                        $"{(end == 0 ? "A" : "B")} disconnected " +
                        $"(yaw {Wrap360(EndYaw(t, end == 0)):F2} deg)";
                    t.LastReason = reason;
                    return TurntableRouting.Blocked;
                }
                nextEdge = NearEdgeOf(t, outlet);
                nextDir = DirAtEnd(t, end, true);
                return TurntableRouting.Forced;
            }
            TurntableOutlet? fromOutlet = OutletForEdge(t, incomingEdge);
            if (fromOutlet is not null)
            {
                int nearEdge = NearEdgeOf(t, fromOutlet);
                int nearVertex = NearVertexOf(nearEdge, fromOutlet.NearEnd);
                if (vertex != nearVertex)
                    continue;   // mid-outlet chain: ordinary continuation
                int end = EndAlignedToOutlet(t, fromOutlet);
                if (end >= 0 && !t.Moving)
                {
                    nextEdge = end == 0 ? t.FirstEdge : t.LastEdge;
                    nextDir = DirAtEnd(t, end, true);
                    return TurntableRouting.Forced;
                }
                reason = t.Moving
                    ? $"turntable {t.Record.Kuid}: deck is moving"
                    : $"turntable {t.Record.Kuid}: deck not aligned with " +
                      $"{fromOutlet.Kind} {fromOutlet.Handle} " +
                      $"(ray {Wrap360(fromOutlet.RayYawDeg):F2} deg)";
                t.LastReason = reason;
                return TurntableRouting.Blocked;
            }
            if (vertex == t.StaticA || vertex == t.StaticB)
            {
                reason = $"turntable {t.Record.Kuid}: deck disconnected";
                t.LastReason = reason;
                return TurntableRouting.Blocked;
            }
        }
        return TurntableRouting.Pass;
    }

    private sbyte DirAtEnd(Table t, int end, bool forward)
    {
        if (_network is null)
            return 1;
        int edge = end == 0 ? t.FirstEdge : t.LastEdge;
        TrackNetwork.EdgeInfo info = _network.Edge(edge);
        int ownVertex = end == 0 ? t.StaticA : t.StaticB;
        bool dirPositive = forward ? info.A == ownVertex : info.B == ownVertex;
        return dirPositive ? (sbyte)1 : (sbyte)-1;
    }

    public bool TryEnterEdge(int nextEdge, int vertex, bool movingForwardSpine,
        out TrackPose pose)
    {
        pose = default;
        if (_network is null)
            return false;
        if (!RouteIndexFor97f6().Edge(nextEdge)) return false; // build97-fix6/fix7
        foreach (Table t in _tables)
        {
            if (Array.IndexOf(t.DeckEdges, nextEdge) >= 0)
            {
                TurntableOutlet? outlet = OutletForVertex(t, vertex);
                int end = outlet is null ? -1 : EndAlignedToOutlet(t, outlet);
                if (end < 0)
                    return false;
                int edge = end == 0 ? t.FirstEdge : t.LastEdge;
                int ownVertex = end == 0 ? t.StaticA : t.StaticB;
                pose = EnterThrough(edge, ownVertex, movingForwardSpine);
                return true;
            }
            TurntableOutlet? fromOutlet = OutletForEdge(t, nextEdge);
            if (fromOutlet is not null)
            {
                int end = vertex == t.StaticA ? 0 : vertex == t.StaticB ? 1 : -1;
                if (end < 0)
                    return false;
                int edge = NearEdgeOf(t, fromOutlet);
                int nearVertex = NearVertexOf(edge, fromOutlet.NearEnd);
                pose = EnterThrough(edge, nearVertex, movingForwardSpine);
                return true;
            }
        }
        return false;
    }

    private int NearVertexOf(int edge, Vector3 nearEnd)
    {
        TrackNetwork.EdgeInfo info = _network!.Edge(edge);
        Vector3 a = _network.Vertex(info.A);
        Vector3 b = _network.Vertex(info.B);
        return (a - nearEnd).Length < (b - nearEnd).Length ? info.A : info.B;
    }

    private TrackPose EnterThrough(int edge, int vertex, bool movingForwardSpine)
    {
        TrackNetwork.EdgeInfo e = _network!.Edge(edge);
        bool dirPositive = movingForwardSpine ? e.A == vertex : e.B == vertex;
        return new TrackPose
        {
            Edge = edge,
            Dir = dirPositive ? (sbyte)1 : (sbyte)-1,
            S = dirPositive
                ? (movingForwardSpine ? 0f : e.Length)
                : (movingForwardSpine ? e.Length : 0f),
        };
    }

    // ---------------------------------------------------------------- motion

    public static float Wrap180(float deg)
    {
        deg %= 360f;
        if (deg > 180f) deg -= 360f;
        if (deg < -180f) deg += 360f;
        return deg;
    }

    public static float Wrap360(float deg)
    {
        deg %= 360f;
        if (deg < 0f) deg += 360f;
        return deg;
    }

    public float AngularDistanceDeg(Table t, float stopYaw)
        => MathF.Abs(Wrap180(EndYaw(t, false) - stopYaw));

    public int GetStopPosition(Table t)
    {
        if (t.Record.Linear98 is not null) return t.LinearTargetStop98;
        int best = 0;
        float bestDistance = float.MaxValue;
        for (int i = 0; i < t.Record.StopYawsDeg.Count; i++)
        {
            float d = AngularDistanceDeg(t, t.Record.StopYawsDeg[i]);
            if (d < bestDistance)
            {
                bestDistance = d;
                best = i;
            }
        }
        return best;
    }

    /// <summary>Nearest deck delta (unwrapped from the current delta) that puts
    /// the deck's positive (B) end exactly on the stop ray. The opposite deck
    /// end lands 180 deg away, which is the other orientation of the same
    /// physical stop.</summary>
    public float TargetDeltaForStop(Table t, int stopIndex)
    {
        float stopYaw = t.Record.StopYawsDeg[
            Math.Clamp(stopIndex, 0, t.Record.StopYawsDeg.Count - 1)];
        return NearestUnwrapped(t.DeltaDeg, stopYaw - t.Record.SavedYawDeg);
    }

    private static float NearestUnwrapped(float current, float target)
    {
        float diff = Wrap180(target - current);
        if (diff == 180f) diff = -180f; // fix2: original 0x3730d8 tie goes the negative way
        return current + diff;
    }

    public enum Containment
    {
        None,
        Partial,
        Contained,
    }

    public Containment CheckContainment(Table t, Train train)
    {
        int onDeck = 0;
        foreach (TrainVehicle v in train.Vehicles)
            if (Array.IndexOf(t.DeckEdges, v.Pose.Edge) >= 0)
                onDeck++;
        if (onDeck == 0)
            return Containment.None;
        if (onDeck < train.Vehicles.Count)
            return Containment.Partial;
        foreach (TrainVehicle v in train.Vehicles)
        {
            int index = Array.IndexOf(t.DeckEdges, v.Pose.Edge);
            float centre = DistanceFromA(t, index, v.Pose.S);
            if (centre - v.Length * 0.5f < -1e-3f ||
                centre + v.Length * 0.5f > t.DeckLengthM + 1e-3f)
                return Containment.Partial;
        }
        return Containment.Contained;
    }

    public sealed class CommandResult
    {
        public bool Accepted { get; init; }
        public required string Reason { get; init; }
        public int StopIndex { get; init; }
        public float TargetYawDeg { get; init; }
    }

    public CommandResult MoveToStop(Table t, int stopIndex, IEnumerable<Train> trains)
    {
        if (t.Record.Linear98 is not null) return MoveToAuthoredStop98(t, stopIndex, trains);
        if (t.Record.StopYawsDeg.Count == 0)
            return new CommandResult
            {
                Accepted = false,
                Reason = "turntable has no decoded stops",
                StopIndex = -1,
            };
        stopIndex = ((stopIndex % t.Record.StopYawsDeg.Count) +
            t.Record.StopYawsDeg.Count) % t.Record.StopYawsDeg.Count;
        return BeginTurntableMove98(t, stopIndex, TargetDeltaForStop(t, stopIndex), trains, authored: false);
    }

    private CommandResult BeginTurntableMove98(Table t, int stopIndex, float target,
        IEnumerable<Train> trains, bool authored)
    {
        if (t.Locked)
            return new CommandResult
            {
                Accepted = false,
                Reason = $"turntable {t.Record.Kuid}: deck locked",
                StopIndex = stopIndex,
            };
        foreach (Train train in trains)
        {
            if (CheckContainment(t, train) != Containment.None && MathF.Abs(train.Speed) > .01f)
                return new CommandResult { Accepted = false, Reason = "Stop the train before rotating the turntable", StopIndex = stopIndex };
            if (CheckContainment(t, train) == Containment.Partial)
                return new CommandResult
                {
                    Accepted = false,
                    Reason = $"turntable {t.Record.Kuid}: train " +
                        $"{train.Name} partially on the deck (unsafe to rotate)",
                    StopIndex = stopIndex,
                };
        }
        if (t.Record.Linear98 is not null)
        {
            t.LinearTargetStop98 = stopIndex;
            t.Moving = target != t.LinearFrame98;
            t.LastReason = null;
            return new CommandResult { Accepted = true, Reason = "accepted", StopIndex = stopIndex,
                TargetYawDeg = Wrap360(t.YawDeg) };
        }
        // The existing save stores a connected-road index, or -1 when there
        // is none. The authored script index is recovered from the target angle.
        t.TargetStop = authored ? -1 : stopIndex;
        t.TargetDeltaDeg = target;
        t.Moving = !authored || target != t.DeltaDeg;
        if (!t.Moving) t.SignedVelocityDegPerSec = 0f;
        t.LastReason = null;
        return new CommandResult
        {
            Accepted = true,
            Reason = "accepted",
            StopIndex = stopIndex,
            TargetYawDeg = Wrap360(t.Record.SavedYawDeg + target),
        };
    }

    internal int GetAuthoredStop98(Table t)
    {
        if (t.Record.Linear98 is not null) return t.LinearTargetStop98;
        var angles = t.Record.AuthoredStopAngles98;
        if (angles.IsEmpty) return GetStopPosition(t);
        // ANG1 +0x4b0 is the selected target even while +0x4b4 is moving.
        // Existing saves already keep both angles. Manual road angles that
        // have no exact index use the closest authored stop.
        float angle = t.Moving ? t.TargetDeltaDeg : t.DeltaDeg;
        int best = 0;
        float bestDistance = float.PositiveInfinity;
        for (int index = 0; index < angles.Length; index++)
        {
            float distance = MathF.Abs(Wrap180(angle - angles[index]));
            if (distance < bestDistance)
            {
                bestDistance = distance;
                best = index;
            }
        }
        return best;
    }

    internal CommandResult MoveToAuthoredStop98(Table t, int index, IEnumerable<Train> trains)
    {
        if (t.Record.Linear98 is { } linear)
        {
            if ((uint)index >= (uint)linear.Stops.Count)
                return new CommandResult { Reason = "traverser stop index is out of range", StopIndex = index };
            float stop = linear.Stops[index];
            if (t.LinearFrame98 == stop)
                return new CommandResult { Accepted = true, Reason = "traverser already at requested stop", StopIndex = index,
                    TargetYawDeg = Wrap360(t.YawDeg) };
            return BeginTurntableMove98(t, index, stop, trains, authored: true);
        }
        var angles = t.Record.AuthoredStopAngles98;
        if (angles.IsEmpty) return MoveToStop(t, index, trains);
        // ANG1 0x3730d8 ignores an out-of-range index or a zero remaining arc.
        if ((uint)index >= (uint)angles.Length)
            return new CommandResult { Reason = "turntable stop index is out of range", StopIndex = index };
        float current = Wrap360(t.DeltaDeg);
        float requested = angles[index];
        float target = t.DeltaDeg + AuthoredShortestArc98(current, requested);
        if (target == t.DeltaDeg)
            return new CommandResult { Accepted = true, Reason = "turntable already at requested angle", StopIndex = index,
                TargetYawDeg = Wrap360(t.YawDeg) };
        return BeginTurntableMove98(t, index, target, trains, authored: true);
    }

    private static float AuthoredShortestArc98(float current, float requested)
    {
        // ANG1 decides the shorter direction in binary32 radians. Rounding
        // makes some nominal half turns prefer the positive direction.
        float radiansPerDegree = BitConverter.UInt32BitsToSingle(0x3c8efa35);
        float fullCircle = BitConverter.UInt32BitsToSingle(0x40c90fdb);
        float live = current * radiansPerDegree;
        float goal = requested * radiansPerDegree;
        bool negative = live <= goal
            ? (live + fullCircle) - goal <= goal - live
            : live - goal <= goal + (fullCircle - live);
        return negative ? -Wrap360(current - requested) : Wrap360(requested - current);
    }

    internal CommandResult MoveToAdjacentAuthoredStop98(Table t, bool next, IEnumerable<Train> trains)
    {
        if (t.Record.Linear98 is not null)
            return MoveToAuthoredStop98(t, t.LinearTargetStop98 + (next ? 1 : -1), trains);
        var angles = t.Record.AuthoredStopAngles98;
        if (angles.IsEmpty) return MoveDirectional(t, next, false, trains);
        // ANG1 0x373b78 and 0x3737e4 step the target index first, then
        // compute a signed arc from the live angle in the requested direction.
        int index = (GetAuthoredStop98(t) + (next ? 1 : angles.Length - 1)) % angles.Length;
        float delta = next ? Wrap360(angles[index] - t.DeltaDeg) : -Wrap360(t.DeltaDeg - angles[index]);
        return BeginTurntableMove98(t, index, t.DeltaDeg + delta, trains, authored: true);
    }

    public CommandResult MoveToNextStop(Table t, IEnumerable<Train> trains)
        => MoveDirectional(t, true, false, trains);

    public CommandResult MoveToPrevStop(Table t, IEnumerable<Train> trains)
        => MoveDirectional(t, false, false, trains);

    /// <summary>Manual rotation visits both deck-end alignments, including a
    /// road reachable by the opposite end. Script stop indices stay distinct.</summary>
    public CommandResult MoveToAdjacentAlignment(Table t, bool next, IEnumerable<Train> trains)
        => MoveDirectional(t, next, true, trains);

    private CommandResult MoveDirectional(Table t, bool next, bool bothEnds, IEnumerable<Train> trains)
    {
        if (t.Record.Linear98 is not null) return MoveToAdjacentAuthoredStop98(t, next, trains);
        // Repeated presses advance the pending destination. An opposite press
        // uses the live angle, so a moving deck can brake and reverse.
        float origin=t.Moving && MathF.Sign(t.TargetDeltaDeg-t.DeltaDeg)==(next?1:-1)
            ? t.Record.SavedYawDeg+t.TargetDeltaDeg : t.YawDeg;
        var candidates = t.Record.StopYawsDeg.SelectMany((yaw,index) => bothEnds
            ? new[] {(Yaw:yaw,Index:index),(Yaw:yaw+180,Index:index)}
            : new[] {(Yaw:yaw,Index:index)});
        var target = candidates.Select(c => (c.Index, Delta: next
                ? Wrap360(c.Yaw-origin) : -Wrap360(origin-c.Yaw)))
            .Where(c => MathF.Abs(c.Delta) > AlignmentToleranceDeg)
            .OrderBy(c => MathF.Abs(c.Delta)).ToArray();
        if(target.Length==0) return new CommandResult {Accepted=false,Reason="turntable has no other decoded alignment",StopIndex=-1};
        var chosen=target[0];
        var result = MoveToStop(t,chosen.Index,trains);
        if (!result.Accepted) {t.LastReason=result.Reason;return result;}
        t.TargetDeltaDeg=origin-t.Record.SavedYawDeg+chosen.Delta;
        string reason=$"rotating {(next?"clockwise":"anticlockwise")} to {Wrap360(t.Record.SavedYawDeg+t.TargetDeltaDeg):F1} deg";
        t.LastReason=reason;
        return new CommandResult {Accepted=true,Reason=reason,StopIndex=chosen.Index,
            TargetYawDeg=Wrap360(t.Record.SavedYawDeg+t.TargetDeltaDeg)};
    }

    public bool HoldsTrain(Train train) => _tables.Any(t => t.Moving && CheckContainment(t,train)!=Containment.None);

    public bool CanMoveToNextStop(Table t) => !t.Locked && (t.Record.Linear98 is { } linear
        ? t.LinearTargetStop98 + 1 < linear.Stops.Count : t.Record.StopYawsDeg.Count > 1);

    public bool CanMoveToPrevStop(Table t) => !t.Locked && (t.Record.Linear98 is not null
        ? t.LinearTargetStop98 > 0 : t.Record.StopYawsDeg.Count > 1);

    public bool IsMoving(Table t) => t.Moving;

    public CommandResult SetLocked(Table t, bool locked)
    {
        if (locked && t.Moving)
            return new CommandResult
            {
                Accepted = false,
                Reason = $"turntable {t.Record.Kuid}: cannot lock while moving",
                StopIndex = t.TargetStop,
            };
        t.Locked = locked;
        return new CommandResult
        {
            Accepted = true,
            Reason = locked ? "locked" : "unlocked",
            StopIndex = GetStopPosition(t),
        };
    }

    /// <summary>Advance every moving deck. Call once per frame before the
    /// train sim so the vehicle world poses follow the live deck geometry.</summary>
    public void Tick(float dt)
    {
        foreach (Table t in _tables)
        {
            if (!t.Moving)
            {
                t.SignedVelocityDegPerSec = 0f;
                continue;
            }
            if (t.Record.Linear98 is { } linear)
            {
                float target = linear.Stops[t.LinearTargetStop98];
                float distance = target - t.LinearFrame98;
                float step = dt * linear.Rate;
                t.LinearFrame98 = MathF.Abs(distance) <= step ? target : t.LinearFrame98 + MathF.CopySign(step, distance);
                t.Moving = t.LinearFrame98 != target;
                continue;
            }
            float remaining = t.TargetDeltaDeg - t.DeltaDeg;
            if (MathF.Abs(remaining) < 1e-5f)
            {
                t.DeltaDeg = t.TargetDeltaDeg;
                t.Moving = false;
                t.SignedVelocityDegPerSec = 0f;
                continue;
            }
            // Original 0x36fea8: constant speed toward the target (a reversal is immediate, as in the
            // original); the step that reaches the target is exactly the remainder.
            float limit = MaxRotationDegPerSec * dt;
            if (MathF.Abs(remaining) <= limit)
            {
                t.DeltaDeg = t.TargetDeltaDeg;
                t.Moving = false;
                t.SignedVelocityDegPerSec = 0f;
            }
            else
            {
                float direction = MathF.Sign(remaining);
                t.DeltaDeg += direction * limit;
                t.SignedVelocityDegPerSec = direction * MaxRotationDegPerSec;
            }
        }
    }

    // ------------------------------------------------------------ persistence

    public sealed class DeckState
    {
        public int Version { get; set; } = 1;
        public string Kuid { get; set; } = "";
        public float YawDeg { get; set; }
        public bool Locked { get; set; }
        public int StopIndex { get; set; } = -1;
        [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public float? LinearFrame98 { get; set; }
        [System.Text.Json.Serialization.JsonIgnore(Condition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        public bool? LinearMoving98 { get; set; }
    }

    public DeckState CaptureState(Table t) => new()
    {
        Version = 1,
        Kuid = t.Record.Kuid,
        YawDeg = Wrap360(t.YawDeg),
        Locked = t.Locked,
        StopIndex = GetStopPosition(t),
        LinearFrame98 = t.Record.Linear98 is null ? null : t.LinearFrame98,
        LinearMoving98 = t.Record.Linear98 is null ? null : t.Moving,
    };

    public bool ValidateState(Table t, DeckState state, out string error)
    {
        error = "";
        if (state.Version != 1)
        {
            error = $"unknown turntable state version {state.Version}; " +
                "refusing to apply (fail closed)";
            return false;
        }
        if (state.Kuid != t.Record.Kuid)
        {
            error = $"turntable state kuid {state.Kuid} does not match " +
                $"{t.Record.Kuid}";
            return false;
        }
        bool hasLinearState = state.LinearFrame98.HasValue || state.LinearMoving98.HasValue;
        if (t.Record.Linear98 is { } linear
            ? state.LinearFrame98 is not float frame || state.LinearMoving98 is not bool moving ||
                !linear.ValidState(frame, state.StopIndex, moving) || moving && state.Locked ||
                state.YawDeg != Wrap360(t.Record.SavedYawDeg)
            : hasLinearState)
        {
            error = "turntable state differs from the authored traverser motion";
            return false;
        }
        if (!float.IsFinite(state.YawDeg))
        {
            error = "turntable state yaw is not finite";
            return false;
        }
        return true;
    }

    public bool RestoreState(Table t, DeckState state, out string error)
    {
        if (!ValidateState(t, state, out error)) return false;
        float delta = Wrap180(state.YawDeg - Wrap360(t.Record.SavedYawDeg));
        t.DeltaDeg = delta;
        t.TargetDeltaDeg = delta;
        t.LinearFrame98 = state.LinearFrame98 ?? 0f;
        t.LinearTargetStop98 = t.Record.Linear98 is null ? 0 : state.StopIndex;
        t.Moving = state.LinearMoving98 ?? false;
        t.SignedVelocityDegPerSec = 0f;
        t.Locked = state.Locked;
        t.LastReason = null;
        return true;
    }

    public static string SerializeState(DeckState state) =>
        JsonSerializer.Serialize(state);

    public static DeckState? DeserializeState(string json, out string error)
    {
        error = "";
        try
        {
            DeckState? state = JsonSerializer.Deserialize<DeckState>(json);
            if (state is null)
            {
                error = "empty turntable state";
                return null;
            }
            return state;
        }
        catch (JsonException e)
        {
            error = $"invalid turntable state json: {e.Message}";
            return null;
        }
    }
}
