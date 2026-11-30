using OpenTK.Mathematics;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

/// <summary>One decoded junction/frog traversal by one vehicle bogie.
///
/// The event is the native <c>0x54D8C4</c>/<c>0x54E7F4</c> gate: a per-<c>oBogey</c>
/// TrackStretch (edge) transition through a junction whose decoded complexity is greater
/// than one, followed by the speed-band clip selection. It is NOT a train-front vertex
/// crossing, a gap-sign change, a <see cref="Train.NextJunctionDistance"/> jump or a
/// wheel/rail contact event.
///
/// <see cref="IncomingEdge"/> is the cached previous stretch and <see cref="Edge"/> the
/// current stretch. <see cref="Identity"/> names the junction, both stretches and the
/// owning car/bogie. A transition below 10 km/h is still returned (so the caller can see
/// that the gate fired) but has <see cref="ClipId"/> null: the executed native path
/// resolves no sample there.
///
/// <see cref="Gain"/> is the port's per-bogie <c>oBogey+0x2AC</c> state. The writer/ramp
/// source of the native field was not decoded; the port keeps an explicit per-bogie value
/// (default 1.0) and passes it through unchanged, as the executed function does.</summary>
public readonly record struct NativeJunctionPass(
    double Time,int TrainKey,int Vertex,int IncomingEdge,float SpeedMps,
    Vector3 Position,string Identity)
{
    /// <summary>Zero-based vehicle ordinal inside the train.</summary>
    public int VehicleIndex { get; init; }
    /// <summary>Zero-based bogie ordinal inside the car (front contact then rear contact).</summary>
    public int BogieIndex { get; init; }
    /// <summary>The current TrackStretch after the transition.</summary>
    public int Edge { get; init; }
    /// <summary>Decoded junction complexity of <see cref="Vertex"/> (port: degree - 1).</summary>
    public int Complexity { get; init; }
    /// <summary>Resolved clip id (<c>fx_points1..6</c> / <c>fx_junction_bump</c>); null
    /// below 10 km/h where the native functions resolve no sample.</summary>
    public string? ClipId { get; init; }
    /// <summary>1..6 for <c>wheels_over_points</c>; 0 for the bump.</summary>
    public int PointsVariant { get; init; }
    public float ReferenceDistance { get; init; }
    public float MaximumDistance { get; init; }
    public float Gain { get; init; }
    public float Pitch { get; init; }
    public int Priority { get; init; }
    /// <summary>The car source key (consist:vehicle) for the report/ledger.</summary>
    public string VehicleKey { get; init; }
}

/// <summary>The production event source for the decoded junction/frog one-shots
/// <c>sounds/junction/bump.wav</c> and <c>sounds/junction/wheels_over_points_1..6.wav</c>.
///
/// Executed native contract (joint-consumers-study final section):
///  * gate: <c>oBogey</c> TrackStretch transition, adjacency through <c>0x5FF854</c>,
///    junction complexity <c>0x5EFD20</c> &gt; 1 (a plain degree-2 TrackStretch knot is
///    complexity 1 and silent);
///  * &gt;= 40 km/h: <c>sounds/junction/bump.wav</c>, ref 40 / max 210 / priority 5;
///  * 10..&lt;40 km/h: <c>wheels_over_points_N.wav</c> with
///    <c>N = 1 + clamp(int((kmh-10)/5), 0, 5)</c>, ref 25 / max 210 / priority 5;
///  * &lt;10 km/h: no sample;
///  * both families use the per-bogie gain <c>oBogey+0x2AC</c>, set no pitch, and fire one
///    one-shot per bogie per transition (cached stretch prevents a replay).
///
/// Trigger source: the bogie pivot pose is derived exactly like
/// <see cref="VehicleTrackGeometry.Bogie"/> (<see cref="TrackNetwork.Advance"/> from the
/// fitted car pose by the authored contact offset and the car's nose sign). That is a
/// TrackStretch per bogie, not the train front. One difference is named: the native function
/// keeps two axle-item stretches at &plusmn;2.5 m inside each oBogey and uses the
/// <c>+0x291</c> two-item alternator; the port collapses those two axle items to the one
/// bogie pivot transition, which is the same one-shot-per-bogie-per-transition result.
///
/// Gates that are not modelled (named unverified): <c>oBogey+0x282</c> bit 2,
/// <c>Vehicle+0x9B0</c>, <c>Vehicle+0xB5F</c>, global <c>0xF118BC</c>/<c>0xF1D770</c>, and
/// the exact source of the <c>+0x2AC</c> gain ramp.</summary>
public sealed class NativeJunctionAudioOwner
{
    /// <summary>Executed native threshold: at and above this km/h the bump is used.</summary>
    public const float BumpMinimumKmh = 40f;
    /// <summary>Executed native threshold: below this km/h the junction path is silent.</summary>
    public const float PointsMinimumKmh = 10f;
    /// <summary>Width of one <c>wheels_over_points</c> band in km/h.</summary>
    public const float PointsBandKmh = 5f;
    /// <summary>Executed native voice priority for both junction clip families.</summary>
    public const int JunctionPriority = 5;
    /// <summary>Executed native reference distance for <c>wheels_over_points_1..6</c>.</summary>
    public const float PointsReferenceDistance = 25f;
    /// <summary>Executed native reference distance for <c>bump.wav</c>.</summary>
    public const float BumpReferenceDistance = 40f;
    /// <summary>Executed native maximum distance for both junction clip families.</summary>
    public const float JunctionMaximumDistance = 210f;
    public const int PointsVariantCount = 6;

    private sealed class BogieState
    {
        public int Edge = -1;
        public float Gain = 1f;
        public bool Seen;
    }

    private readonly TrackNetwork _network;
    private readonly Dictionary<(int TrainKey,int VehicleIndex,int BogieIndex),BogieState> _bogies = [];
    private double _time;
    private NativeJunctionPass? _lastPass;

    public NativeJunctionAudioOwner(TrackNetwork network)
    {
        _network = network ?? throw new ArgumentNullException(nameof(network));
    }

    /// <summary>Number of junction transitions that selected a clip (10 km/h and above).</summary>
    public int Passes { get; private set; }
    /// <summary>Number of decoded junction transitions observed at any speed.</summary>
    public int Transitions { get; private set; }
    /// <summary>Transitions below 10 km/h (the executed silent band).</summary>
    public int SilentTransitions { get; private set; }
    public int BumpPasses { get; private set; }
    public int PointsPasses { get; private set; }
    public NativeJunctionPass? LastPass => _lastPass;
    public double Time => _time;

    public int SwitchVertices
    {
        get
        {
            int count = 0;
            for (int vertex = 0; vertex < _network.VertexCount; vertex++)
                if (_network.IsSwitch(vertex)) count++;
            return count;
        }
    }

    /// <summary>Advance the owner's clock by the caller's frame step.</summary>
    public void Advance(float dt)
    {
        if (float.IsFinite(dt) && dt > 0f) _time += dt;
    }

    /// <summary>Port projection of the decoded junction complexity <c>0x5EFD20</c>.
    /// A plain two-way TrackStretch knot (degree 2) returns 1; a fitted junction with
    /// three or more incident stretches returns 2 or more. The executed gate is
    /// <c>complexity &gt; 1</c>, so every <see cref="TrackNetwork.IsSwitch"/> vertex passes
    /// and every plain knot is silent. The native field names behind the count were not
    /// type-confirmed; this is the port's connection-count projection.</summary>
    public int JunctionComplexity(int vertex) => _network.Degree(vertex) - 1;

    /// <summary>Executed <c>N = 1 + clamp(int((kmh-10)/5),0,5)</c>; 0 for the bump and
    /// for the silent band. The arithmetic uses the same double <c>3.6</c> conversion as
    /// the native path (float m/s promoted to double).</summary>
    public static int PointsVariant(float speedMps)
    {
        double kmh = Math.Abs((double)speedMps) * 3.6;
        if (kmh < PointsMinimumKmh || kmh >= BumpMinimumKmh) return 0;
        return 1 + Math.Clamp((int)((kmh - PointsMinimumKmh) / PointsBandKmh), 0, 5);
    }

    /// <summary>The exact resolved clip id for a speed, or null in the &lt;10 km/h band.</summary>
    public static string? SelectClip(float speedMps)
    {
        double kmh = Math.Abs((double)speedMps) * 3.6;
        if (kmh < PointsMinimumKmh) return null;
        if (kmh >= BumpMinimumKmh) return NativeProductionAudio.JunctionBumpClip;
        return PointsClip(PointsVariant(speedMps));
    }

    public static string PointsClip(int variant) => "fx_points" + variant;
    public static IReadOnlyList<string> PointsClipIds { get; } =
        Enumerable.Range(1, PointsVariantCount).Select(PointsClip).ToArray();

    /// <summary>Set the port's per-bogie <c>oBogey+0x2AC</c> gain state. The value is passed
    /// through unchanged by the native function; the port clamps only to the OpenAL gain
    /// domain. A captured 0.0 is a valid silent value.</summary>
    public void SetBogieGain(int trainKey,int vehicleIndex,int bogieIndex,float gain)
    {
        if (!float.IsFinite(gain))
            throw new ArgumentOutOfRangeException(nameof(gain),"bogie gain must be finite");
        var state = State(trainKey,vehicleIndex,bogieIndex);
        state.Gain = Math.Clamp(gain,0f,1f);
    }

    public float GetBogieGain(int trainKey,int vehicleIndex,int bogieIndex) =>
        State(trainKey,vehicleIndex,bogieIndex).Gain;

    /// <summary>Observe one bogie's current TrackStretch. The first observation only caches
    /// the stretch (no event). A later different stretch that shares a junction vertex with
    /// complexity &gt; 1 returns one pass and updates the cache, so a repeat observation of
    /// the same stretch is silent. Plain degree-2 transitions update the cache and return
    /// null.</summary>
    public NativeJunctionPass? ObserveBogie(int trainKey,int vehicleIndex,int bogieIndex,
        int edge,float speedMps,Vector3 position,string vehicleKey,float? gain=null)
    {
        if ((uint)edge >= (uint)_network.EdgeCount)
            return null;
        var state = State(trainKey,vehicleIndex,bogieIndex);
        if (gain is float authored && float.IsFinite(authored))
            state.Gain = Math.Clamp(authored,0f,1f);
        if (!state.Seen)
        {
            state.Edge = edge;
            state.Seen = true;
            return null;
        }
        if (state.Edge == edge) return null;
        int previous = state.Edge;
        state.Edge = edge;
        int vertex = SharedVertex(previous,edge);
        if (vertex < 0 || !_network.IsSwitch(vertex)) return null;
        int complexity = JunctionComplexity(vertex);
        if (complexity <= 1) return null;
        Transitions++;
        string? clip = SelectClip(speedMps);
        int variant = PointsVariant(speedMps);
        if (clip is null) SilentTransitions++;
        else
        {
            Passes++;
            if (variant == 0) BumpPasses++;
            else PointsPasses++;
        }
        var pass = new NativeJunctionPass(_time,trainKey,vertex,previous,
            MathF.Abs(speedMps),position,
            Identity(vertex,previous,edge,vehicleIndex,bogieIndex))
        {
            VehicleIndex = vehicleIndex,
            BogieIndex = bogieIndex,
            Edge = edge,
            Complexity = complexity,
            ClipId = clip,
            PointsVariant = variant,
            ReferenceDistance = variant == 0 ? BumpReferenceDistance : PointsReferenceDistance,
            MaximumDistance = JunctionMaximumDistance,
            Gain = state.Gain,
            Pitch = 1f,
            Priority = JunctionPriority,
            VehicleKey = vehicleKey,
        };
        _lastPass = pass;
        return pass;
    }

    /// <summary>Observe every bogie of a train. This is the production trigger: each car's
    /// authored front/rear contact is advanced to its bogie pivot pose and that pose's
    /// TrackStretch is compared with the cached stretch of the same bogie. The train front
    /// pose is not read. <paramref name="passes"/> receives every junction transition,
    /// including the &lt;10 km/h silent band (its <see cref="NativeJunctionPass.ClipId"/> is
    /// null), so the caller can separate the gate from playback.</summary>
    public void Observe(Train train,List<NativeJunctionPass> passes)
    {
        ArgumentNullException.ThrowIfNull(train);
        ArgumentNullException.ThrowIfNull(passes);
        float speed = train.Speed;
        for (int vehicleIndex = 0; vehicleIndex < train.Vehicles.Count; vehicleIndex++)
        {
            TrainVehicle vehicle = train.Vehicles[vehicleIndex];
            var (front,rear) = VehicleContactSpan.Select(vehicle.SourceParts);
            int noseSign = vehicle.Reversed ? 1 : -1;
            ObserveContact(vehicleIndex,front,0);
            ObserveContact(vehicleIndex,rear,1);

            void ObserveContact(int index,ConsistPartData? part,int bogieIndex)
            {
                if (part is null) return;
                TrackPose pivot = _network.Advance(vehicle.Pose,noseSign*part.Offset.Z);
                if (ObserveBogie(train.ConsistIndex,index,bogieIndex,pivot.Edge,speed,
                        _network.PositionAt(pivot),vehicle.SourceKey) is { } pass)
                    passes.Add(pass);
            }
        }
    }

    /// <summary>Reset a vehicle slot (for a restored/teleported car): the next observation
    /// only caches the stretch, so a restore jump cannot fire a junction one-shot.</summary>
    public void ForgetVehicle(int trainKey,int vehicleIndex)
    {
        var keys = _bogies.Keys
            .Where(k => k.TrainKey == trainKey && k.VehicleIndex == vehicleIndex).ToArray();
        foreach (var key in keys) _bogies.Remove(key);
    }

    private BogieState State(int trainKey,int vehicleIndex,int bogieIndex)
    {
        var key = (trainKey,vehicleIndex,bogieIndex);
        if (!_bogies.TryGetValue(key,out BogieState? state))
            _bogies[key] = state = new BogieState();
        return state;
    }

    private int SharedVertex(int previousEdge,int edge)
    {
        TrackNetwork.EdgeInfo previous = _network.Edge(previousEdge);
        TrackNetwork.EdgeInfo current = _network.Edge(edge);
        if (previous.A == current.A || previous.A == current.B) return previous.A;
        if (previous.B == current.A || previous.B == current.B) return previous.B;
        return -1;
    }

    private string Identity(int vertex,int previousEdge,int edge,int vehicleIndex,int bogieIndex) =>
        _network.JunctionLabel(vertex)+"/edge "+previousEdge+"->"+edge+
        "/car "+vehicleIndex+" bogie "+bogieIndex;
}
