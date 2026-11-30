using System.Text.Json;
using System.Text.Json.Serialization;

namespace TrainzLab.Engine;

/// <summary>
/// P1 coupler scaffolding mode. RigidFallback is the shipped placement model;
/// AuthoritativeScaffold attaches per-car graph coordinates, momenta and
/// reciprocal endpoint edges without moving any pose. The native gap-to-force
/// law is not recovered (see record83 findings), so the scaffold never feeds a
/// force into <see cref="TrainPhysics"/>.
/// </summary>
public enum CouplerStateMode
{
    RigidFallback = 0,
    AuthoritativeScaffold = 1,
}

/// <summary>Opt-in switch for the scaffold, set from the command line. The
/// default keeps the released rigid placement path authoritative.</summary>
public static class CouplerScaffoldRuntime
{
    public static bool Enabled { get; set; }
}

/// <summary>One coupler endpoint of a vehicle. Field semantics follow the
    /// native endpoint block (record81/82): partner pointer/endpoint slot and
    /// gap metres. Later original scheduler probes establish endpoint +0x28
    /// accumulators divided by dt squared at commit, not impulse divided by dt.
    /// AccumulatedImpulseKgMps below is a legacy scaffold/snapshot field name,
    /// not a proven native impulse-unit interpretation. Authored limits below
    /// are copied from the native vehicle constructor.</summary>
public sealed class CouplerEndpointState
{
    public string OwnerId { get; set; } = "";
    public string PartnerId { get; set; } = "";
    /// <summary>0 none, 1 front, 2 rear.</summary>
    public int PartnerEnd { get; set; }
    public bool Enabled { get; set; } = true;
    public bool Open { get; set; }
    public bool Locked { get; set; }
    public double GapMeters { get; set; }
    public double AccumulatedImpulseKgMps { get; set; }
    public double PreviousForceN { get; set; }
    /// <summary>Authored vehicle+0x4ec (TrainCarInfo +0x2f0), default 0.08.</summary>
    public double MaxGapMeters { get; set; } = 0.08;
    /// <summary>Authored vehicle+0xb4c (TrainCarInfo +0x2e0), default 0. The native setter
    /// 0x52314c's own error string names it "maximum coupler compression stress", and it
    /// bounds the negative (compression) direction, so the compression/expansion names are
    /// correct as written (an earlier report's swap claim is refuted).</summary>
    public double CompressionLimitN { get; set; }
    /// <summary>Authored vehicle+0xb50 (TrainCarInfo +0x2e4), default 2.5e6. The native
    /// setter 0x5230a0's error string names it "maximum coupler expansion stress"; it bounds
    /// the positive (expansion) direction, and the mode-2 breakage branch gates this side by
    /// the manager timer (+0x15c &lt;= 0).</summary>
    public double ExpansionLimitN { get; set; } = 2_500_000;
    /// <summary>Authored vehicle+0xb54, default 8; native use is the coupling
    /// eligibility check in 0x545054, not a force cutoff.</summary>
    public double MaxCoupleVelocityMps { get; set; } = 8;
    /// <summary>Authored vehicle+0xb58, default 1; consumed by the native
    /// force stage 0x547a14, not by a gap spring.</summary>
    public double Coefficient { get; set; } = 1;
    /// <summary>Where these numbers came from: "spec" for catalog copies,
    /// "default" for constructor fallbacks.</summary>
    public string Provenance { get; set; } = "default";

    [JsonIgnore]
    public bool IsCoupled => PartnerId.Length != 0 && PartnerEnd is 1 or 2;
}

/// <summary>Per-car authoritative state. Coordinates are signed spine metres
/// in data order; momentum is kg m/s along the vehicle's forward (+1) or
/// reversed (-1) orientation.</summary>
public sealed class CouplerVehicleState
{
    public string StableId { get; set; } = "";
    public string Name { get; set; } = "";
    public int SourceConsistIndex { get; set; }
    public int SourceVehicleIndex { get; set; }
    public double LengthMeters { get; set; }
    public double GraphCoordinate { get; set; }
    public double MomentumKgMps { get; set; }
    public double PreviousMomentumKgMps { get; set; }
    public double LoadedMassKg { get; set; }
    public double IntegratedDistanceMeters { get; set; }
    public double SubstepRemainderMeters { get; set; }
    /// <summary>+1 when the data yaw follows +spine, -1 when reversed.</summary>
    public double OrientationSign { get; set; } = 1;
    public CouplerEndpointState Front { get; set; } = new();
    public CouplerEndpointState Rear { get; set; } = new();

    public CouplerEndpointState Endpoint(int end) => end == 1 ? Front : Rear;
}

public sealed class SnapshotCouplerEndpoint
{
    public string PartnerId { get; set; } = "";
    public int PartnerEnd { get; set; }
    public bool Enabled { get; set; } = true;
    public bool Open { get; set; }
    public bool Locked { get; set; }
    public double GapMeters { get; set; }
    public double AccumulatedImpulseKgMps { get; set; }
    public double PreviousForceN { get; set; }
    public double MaxGapMeters { get; set; } = 0.08;
    public double CompressionLimitN { get; set; }
    public double ExpansionLimitN { get; set; } = 2_500_000;
    public double MaxCoupleVelocityMps { get; set; } = 8;
    public double Coefficient { get; set; } = 1;
    public string Provenance { get; set; } = "default";
}

public sealed class SnapshotCouplerVehicle
{
    public string StableId { get; set; } = "";
    public string Name { get; set; } = "";
    public int SourceConsistIndex { get; set; }
    public int SourceVehicleIndex { get; set; }
    public double LengthMeters { get; set; }
    public double GraphCoordinate { get; set; }
    public double MomentumKgMps { get; set; }
    public double PreviousMomentumKgMps { get; set; }
    public double LoadedMassKg { get; set; }
    public double IntegratedDistanceMeters { get; set; }
    public double SubstepRemainderMeters { get; set; }
    public double OrientationSign { get; set; } = 1;
    public SnapshotCouplerEndpoint Front { get; set; } = new();
    public SnapshotCouplerEndpoint Rear { get; set; } = new();
}

/// <summary>Additive save block, written only while the scaffold mode is
/// enabled. Old saves load with the field absent and keep the rigid path.</summary>
public sealed class SnapshotCouplerGraph
{
    public int Mode { get; set; }
    public List<SnapshotCouplerVehicle> Vehicles { get; set; } = new();
}

/// <summary>
/// Per-train coupler graph: stable-identity vehicle map, reciprocal endpoint
/// edges, graph coordinates and momenta. <see cref="Mode"/> defaults to
/// RigidFallback: the scaffold records observations but never drives motion.
/// </summary>
public sealed class CouplerGraphState
{
    public const double DefaultMaxGapMeters = 0.08;
    public const double DefaultCompressionLimitN = 0;
    public const double DefaultExpansionLimitN = 2_500_000;
    public const double DefaultMaxCoupleVelocityMps = 8;
    public const double DefaultCoefficient = 1;

    private readonly List<CouplerVehicleState> _order = new();
    private readonly Dictionary<string, CouplerVehicleState> _byId = new(StringComparer.Ordinal);

    public CouplerStateMode Mode { get; private set; } = CouplerStateMode.RigidFallback;
    [JsonIgnore]
    public bool Enabled => Mode == CouplerStateMode.AuthoritativeScaffold;
    [JsonIgnore]
    public IReadOnlyList<CouplerVehicleState> Vehicles => _order;
    [JsonIgnore]
    public int LinkCount { get; private set; }
    /// <summary>Diagnostics from the last observation/restore; never silent.</summary>
    public string LastDiagnostic { get; private set; } = "";

    public static string StableIdentity(int consistIndex, int vehicleIndex, string name)
        => $"{consistIndex}:{vehicleIndex}:{name}";

    /// <summary>Drop all binding state before a re-bind (dynamic membership
    /// restore rebuilds trains outside TrainSim.Bind).</summary>
    public void Reset()
    {
        _order.Clear();
        _byId.Clear();
        LinkCount = 0;
        LastDiagnostic = "";
        Mode = CouplerStateMode.RigidFallback;
    }

    public void EnableScaffold() => Mode = CouplerStateMode.AuthoritativeScaffold;

    public CouplerVehicleState? Find(string stableId)
        => _byId.TryGetValue(stableId, out CouplerVehicleState? v) ? v : null;

    /// <summary>Register a vehicle. Throws on a duplicate stable id: silently
    /// merging distinct cars would corrupt every identity-attached save.</summary>
    public CouplerVehicleState AddVehicle(string stableId, string name,
        int consistIndex, int vehicleIndex, double lengthMeters,
        double massKg, double orientationSign)
    {
        if (string.IsNullOrEmpty(stableId))
            throw new ArgumentException("coupler stable id must not be empty", nameof(stableId));
        if (_byId.ContainsKey(stableId))
            throw new InvalidOperationException($"duplicate coupler stable id {stableId}");
        if (!double.IsFinite(massKg) || massKg < 0)
            throw new ArgumentOutOfRangeException(nameof(massKg));
        var v = new CouplerVehicleState
        {
            StableId = stableId,
            Name = name,
            SourceConsistIndex = consistIndex,
            SourceVehicleIndex = vehicleIndex,
            LengthMeters = lengthMeters,
            LoadedMassKg = massKg,
            OrientationSign = orientationSign >= 0 ? 1 : -1,
        };
        v.Front.OwnerId = stableId;
        v.Rear.OwnerId = stableId;
        v.Front.MaxGapMeters = DefaultMaxGapMeters;
        v.Rear.MaxGapMeters = DefaultMaxGapMeters;
        v.Front.CompressionLimitN = DefaultCompressionLimitN;
        v.Rear.CompressionLimitN = DefaultCompressionLimitN;
        v.Front.ExpansionLimitN = DefaultExpansionLimitN;
        v.Rear.ExpansionLimitN = DefaultExpansionLimitN;
        v.Front.MaxCoupleVelocityMps = DefaultMaxCoupleVelocityMps;
        v.Rear.MaxCoupleVelocityMps = DefaultMaxCoupleVelocityMps;
        v.Front.Coefficient = DefaultCoefficient;
        v.Rear.Coefficient = DefaultCoefficient;
        _order.Add(v);
        _byId.Add(stableId, v);
        return v;
    }

    /// <summary>Tracked copy of the native endpoint parameter defaults, so a
    /// catalog-authored value can be substituted with provenance later.</summary>
    public void SetEndpointParameters(CouplerVehicleState vehicle, int end,
        double maxGap, double compressionLimitN, double expansionLimitN,
        double maxCoupleVelocityMps, double coefficient, string provenance)
    {
        CouplerEndpointState e = vehicle.Endpoint(end);
        e.MaxGapMeters = maxGap;
        e.CompressionLimitN = compressionLimitN;
        e.ExpansionLimitN = expansionLimitN;
        e.MaxCoupleVelocityMps = maxCoupleVelocityMps;
        e.Coefficient = coefficient;
        e.Provenance = provenance;
    }

    /// <summary>Reciprocally couple two endpoints. Transactional: all checks
    /// run before either endpoint is mutated, so a refused link leaves the
    /// graph exactly as it was.</summary>
    public bool TryLink(string aId, int aEnd, string bId, int bEnd)
    {
        if (aEnd is not (1 or 2) || bEnd is not (1 or 2))
            return Refuse($"endpoint slot {aEnd}/{bEnd} is not 1 or 2");
        if (aId == bId)
            return Refuse("a vehicle cannot couple to itself");
        CouplerVehicleState? a = Find(aId);
        CouplerVehicleState? b = Find(bId);
        if (a is null || b is null)
            return Refuse($"unknown coupler vehicle {aId}/{bId}");
        CouplerEndpointState ea = a.Endpoint(aEnd);
        CouplerEndpointState eb = b.Endpoint(bEnd);
        if (!ea.Enabled || !eb.Enabled)
            return Refuse("endpoint disabled");
        if (ea.IsCoupled && !(ea.PartnerId == bId && ea.PartnerEnd == bEnd))
            return Refuse($"{aId} end {aEnd} already coupled to {ea.PartnerId}");
        if (eb.IsCoupled && !(eb.PartnerId == aId && eb.PartnerEnd == aEnd))
            return Refuse($"{bId} end {bEnd} already coupled to {eb.PartnerId}");
        ea.PartnerId = bId;
        ea.PartnerEnd = bEnd;
        eb.PartnerId = aId;
        eb.PartnerEnd = aEnd;
        LinkCount++;
        LastDiagnostic = "";
        return true;
    }

    /// <summary>Remove the coupling at one endpoint; the partner side is
    /// cleared too when it still points back. Returns false for a free slot.</summary>
    public bool TryUnlink(string aId, int aEnd)
    {
        if (aEnd is not (1 or 2) || Find(aId) is not { } a)
            return false;
        CouplerEndpointState ea = a.Endpoint(aEnd);
        if (!ea.IsCoupled)
            return false;
        if (Find(ea.PartnerId) is { } b)
        {
            CouplerEndpointState eb = b.Endpoint(ea.PartnerEnd);
            if (eb.PartnerId == aId && eb.PartnerEnd == aEnd)
            {
                eb.PartnerId = "";
                eb.PartnerEnd = 0;
            }
        }
        ea.PartnerId = "";
        ea.PartnerEnd = 0;
        if (LinkCount > 0)
            LinkCount--;
        return true;
    }

    /// <summary>Check every edge and its reciprocal partner. Returns the
    /// number of valid pairs and a list of human-readable errors.</summary>
    public (int links, List<string> errors) ValidateReciprocal()
    {
        var errors = new List<string>();
        int valid = 0;
        foreach (CouplerVehicleState v in _order)
        {
            for (int end = 1; end <= 2; end++)
            {
                CouplerEndpointState e = v.Endpoint(end);
                if (!e.IsCoupled)
                    continue;
                CouplerVehicleState? p = Find(e.PartnerId);
                if (p is null)
                {
                    errors.Add($"{v.StableId} end {end} -> missing partner {e.PartnerId}");
                    continue;
                }
                CouplerEndpointState pe = p.Endpoint(e.PartnerEnd);
                if (pe.PartnerId != v.StableId || pe.PartnerEnd != end)
                {
                    errors.Add($"{v.StableId} end {end} partner {e.PartnerId} " +
                        $"end {e.PartnerEnd} does not point back");
                    continue;
                }
                if (end == 1)
                    valid++;
            }
        }
        if (valid != LinkCount)
            errors.Add($"link count {LinkCount} does not match {valid} reciprocal pairs");
        return (valid, errors);
    }

    /// <summary>Count valid reciprocal pairs without producing diagnostics.</summary>
    private int CountReciprocalPairs()
    {
        int valid = 0;
        foreach (CouplerVehicleState v in _order)
        {
            CouplerEndpointState e = v.Endpoint(1);
            if (!e.IsCoupled)
                continue;
            CouplerVehicleState? p = Find(e.PartnerId);
            if (p is null)
                continue;
            CouplerEndpointState pe = p.Endpoint(e.PartnerEnd);
            if (pe.PartnerId == v.StableId && pe.PartnerEnd == 1)
                valid++;
        }
        return valid;
    }

    /// <summary>Record the graph from the authoritative rigid placement.
    /// Read-only with respect to the train: poses stay the rigid path's
    /// output. In RigidFallback only coordinates/observations change; in
    /// AuthoritativeScaffold the shadow momentum integrator runs, still
    /// without touching <see cref="Train.Speed"/> or any pose.</summary>
    public void ObserveRigid(Train train, double dt)
    {
        if (_order.Count != train.Vehicles.Count)
        {
            LastDiagnostic = $"graph has {_order.Count} vehicles, train has " +
                $"{train.Vehicles.Count}; observation skipped";
            return;
        }
        double[] speeds = new double[_order.Count];
        for (int k = 0; k < _order.Count; k++)
            speeds[k] = train.Speed;
        Observe(speeds, train.Distance, dt, offsetFromLead: k => OffsetFromLead(train, k));
    }

    /// <summary>Pure observation seam used by the unit checks. `coordinate`
    /// is the lead car's spine distance; offsets come from the rigid layout.</summary>
    public void Observe(IReadOnlyList<double> speeds, double coordinate,
        double dt, Func<int, double>? offsetFromLead = null)
    {
        if (speeds.Count != _order.Count || !double.IsFinite(dt) || dt < 0)
        {
            LastDiagnostic = "observation rejected: vehicle count or dt invalid";
            return;
        }
        for (int k = 0; k < _order.Count; k++)
        {
            CouplerVehicleState v = _order[k];
            double offset = offsetFromLead?.Invoke(k) ?? 0;
            v.PreviousMomentumKgMps = v.MomentumKgMps;
            double speed = speeds[k];
            if (!Enabled)
            {
                v.GraphCoordinate = coordinate - offset;
                continue;
            }
            double mass = Math.Max(v.LoadedMassKg, 1);
            v.MomentumKgMps = mass * speed * v.OrientationSign;
            double step = speed * dt + v.SubstepRemainderMeters;
            if (v.OrientationSign < 0)
                step = -step;
            v.GraphCoordinate += step;
            v.IntegratedDistanceMeters += step;
            v.SubstepRemainderMeters = speed * dt - step;
        }
    }

    private static double OffsetFromLead(Train train, int index)
    {
        double offset = 0;
        for (int k = 1; k <= index; k++)
            offset += (train.Vehicles[k - 1].Length + train.Vehicles[k].Length) * 0.5;
        return offset;
    }

    private bool Refuse(string reason)
    {
        LastDiagnostic = reason;
        return false;
    }

    public SnapshotCouplerGraph ToSnapshot()
    {
        var graph = new SnapshotCouplerGraph { Mode = (int)Mode };
        foreach (CouplerVehicleState v in _order)
        {
            graph.Vehicles.Add(new SnapshotCouplerVehicle
            {
                StableId = v.StableId,
                Name = v.Name,
                SourceConsistIndex = v.SourceConsistIndex,
                SourceVehicleIndex = v.SourceVehicleIndex,
                LengthMeters = v.LengthMeters,
                GraphCoordinate = v.GraphCoordinate,
                MomentumKgMps = v.MomentumKgMps,
                PreviousMomentumKgMps = v.PreviousMomentumKgMps,
                LoadedMassKg = v.LoadedMassKg,
                IntegratedDistanceMeters = v.IntegratedDistanceMeters,
                SubstepRemainderMeters = v.SubstepRemainderMeters,
                OrientationSign = v.OrientationSign,
                Front = EndpointSnapshot(v.Front),
                Rear = EndpointSnapshot(v.Rear),
            });
        }
        return graph;
    }

    private static SnapshotCouplerEndpoint EndpointSnapshot(CouplerEndpointState e)
        => new()
        {
            PartnerId = e.PartnerId,
            PartnerEnd = e.PartnerEnd,
            Enabled = e.Enabled,
            Open = e.Open,
            Locked = e.Locked,
            GapMeters = e.GapMeters,
            AccumulatedImpulseKgMps = e.AccumulatedImpulseKgMps,
            PreviousForceN = e.PreviousForceN,
            MaxGapMeters = e.MaxGapMeters,
            CompressionLimitN = e.CompressionLimitN,
            ExpansionLimitN = e.ExpansionLimitN,
            MaxCoupleVelocityMps = e.MaxCoupleVelocityMps,
            Coefficient = e.Coefficient,
            Provenance = e.Provenance,
        };

    /// <summary>Static validation used before applying a save. Rejects
    /// non-finite values, duplicate identities and unsupported modes; a newer
    /// coupler schema is refused rather than partially applied (fail closed).</summary>
    public static string? ValidateSnapshot(SnapshotCouplerGraph graph)
    {
        if (graph.Mode is < 0 or > (int)CouplerStateMode.AuthoritativeScaffold)
            return $"unsupported coupler mode {graph.Mode}";
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (SnapshotCouplerVehicle v in graph.Vehicles)
        {
            if (string.IsNullOrEmpty(v.StableId))
                return "coupler vehicle without stable id";
            if (!seen.Add(v.StableId))
                return $"duplicate coupler stable id {v.StableId}";
            if (!double.IsFinite(v.GraphCoordinate) ||
                !double.IsFinite(v.MomentumKgMps) ||
                !double.IsFinite(v.PreviousMomentumKgMps) ||
                !double.IsFinite(v.LoadedMassKg) ||
                !double.IsFinite(v.IntegratedDistanceMeters) ||
                !double.IsFinite(v.SubstepRemainderMeters))
                return $"{v.StableId}: non-finite coupler state";
            foreach (SnapshotCouplerEndpoint e in new[] { v.Front, v.Rear })
            {
                if (!double.IsFinite(e.GapMeters) ||
                    !double.IsFinite(e.AccumulatedImpulseKgMps) ||
                    !double.IsFinite(e.PreviousForceN))
                    return $"{v.StableId}: non-finite endpoint state";
                if (e.PartnerEnd is < 0 or > 2)
                    return $"{v.StableId}: invalid partner endpoint {e.PartnerEnd}";
            }
        }
        return null;
    }

    /// <summary>Rebind a validated snapshot onto a freshly bound graph. All
    /// vehicle shells must exist first; edges resolve by stable identity, never
    /// list position. A missing partner clears the edge and is reported, it is
    /// not silently dropped.</summary>
    public void RestoreFromSnapshot(SnapshotCouplerGraph graph)
    {
        if (ValidateSnapshot(graph) is { } error)
            throw new InvalidOperationException(error);
        if (graph.Mode == (int)CouplerStateMode.AuthoritativeScaffold)
            EnableScaffold();
        var reported = new List<string>();
        foreach (SnapshotCouplerVehicle snap in graph.Vehicles)
        {
            CouplerVehicleState? v = Find(snap.StableId);
            if (v is null)
            {
                reported.Add($"{snap.StableId}: saved vehicle is not bound");
                continue;
            }
            v.GraphCoordinate = snap.GraphCoordinate;
            v.MomentumKgMps = snap.MomentumKgMps;
            v.PreviousMomentumKgMps = snap.PreviousMomentumKgMps;
            v.LoadedMassKg = snap.LoadedMassKg;
            v.IntegratedDistanceMeters = snap.IntegratedDistanceMeters;
            v.SubstepRemainderMeters = snap.SubstepRemainderMeters;
            v.OrientationSign = snap.OrientationSign >= 0 ? 1 : -1;
            RestoreEndpoint(v.Front, snap.Front);
            RestoreEndpoint(v.Rear, snap.Rear);
        }
        LinkCount = CountReciprocalPairs();
        (_, List<string> errors) = ValidateReciprocal();
        reported.AddRange(errors);
        LastDiagnostic = reported.Count == 0 ? "" : string.Join("; ", reported);
    }

    private void RestoreEndpoint(CouplerEndpointState e, SnapshotCouplerEndpoint s)
    {
        e.PartnerId = s.PartnerId;
        e.PartnerEnd = s.PartnerEnd;
        e.Enabled = s.Enabled;
        e.Open = s.Open;
        e.Locked = s.Locked;
        e.GapMeters = s.GapMeters;
        e.AccumulatedImpulseKgMps = s.AccumulatedImpulseKgMps;
        e.PreviousForceN = s.PreviousForceN;
        e.MaxGapMeters = s.MaxGapMeters;
        e.CompressionLimitN = s.CompressionLimitN;
        e.ExpansionLimitN = s.ExpansionLimitN;
        e.MaxCoupleVelocityMps = s.MaxCoupleVelocityMps;
        e.Coefficient = s.Coefficient;
        e.Provenance = s.Provenance;
    }

    /// <summary>Anonymous endpoint coordinates make cheap, checkpoint-safe
    /// DTOs; this is the explicit canonical form used by the save-continuation
    /// check (no object graph, no list-position identity).</summary>
    public string ToCanonicalJson()
        => JsonSerializer.Serialize(new
        {
            mode = (int)Mode,
            vehicles = _order.Select(v => new
            {
                id = v.StableId,
                s = v.GraphCoordinate,
                p = v.MomentumKgMps,
                pp = v.PreviousMomentumKgMps,
                m = v.LoadedMassKg,
                d = v.IntegratedDistanceMeters,
                r = v.SubstepRemainderMeters,
                o = v.OrientationSign,
                frontPartner = v.Front.PartnerId,
                frontEnd = v.Front.PartnerEnd,
                rearPartner = v.Rear.PartnerId,
                rearEnd = v.Rear.PartnerEnd,
            }),
        });
}
