using System.Text.Json;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

/// <summary>Authored speedboard placement from the map's own 2Ost records.
///
/// Why the trackside export could not supply it: the speed signs carry no authored track
/// handle in `trackside_scripts.json`, so the trackside pipeline dropped them. The source
/// attachment record for the same 2Ost instance is not missing that coordinate at all:
/// `source_attachments.json` carries `handle`, `distance` and `forward` with
/// <c>positionSource = "saved-track-coordinate-and-asset-offset"</c>, i.e. the object's own
/// authored link/distance/orientation, on every shipped map (Outback 88, USA 83, British 49).
/// Joining those records to the generated `speedboards.json` (same `recordOffset`) therefore
/// yields a real authored placement and the authored limit, with no projected or inferred
/// position.
///
/// Track marks (2Ost records whose asset states no limit) are kept out of the scan: their
/// classification word is not recovered and no speed is stored for them. They are counted,
/// never defaulted.</summary>
public sealed record NativeSpeedboardPlacementResult(
    IReadOnlyList<NativeAuthoredPlacement> Placements,
    int Trackmarks,
    int Joined,
    int Refused)
{
    public int Signs => Placements.Count;
}

public static class NativeSpeedboardPlacements
{
    public const string AttachmentsFileName = "source_attachments.json";
    public const string AttachmentsSchema = "native-source-attachments/1";

    /// <summary>Load the authored speed sign placements for one map.
    ///
    /// A speed sign whose 2Ost record cannot be joined to its saved authored coordinate is
    /// refused by name: a projected position would be a placement the source does not state.
    /// The returned placements use the speedboard classification word and the record's own
    /// forward bit as the raw direction the facing test compares.</summary>
    public static NativeSpeedboardPlacementResult Load(string mapDirectory, AuthoredRouteData route)
        =>LoadEffective93(mapDirectory,route,null);
    public static NativeSpeedboardPlacementResult Load(SceneAssets assets,AuthoredRouteData route)
        =>LoadEffective93(NativeEffectiveMetadata93.DirectoryFor(assets),route,assets);
    private static NativeSpeedboardPlacementResult LoadEffective93(string mapDirectory,AuthoredRouteData route,SceneAssets? assets)
    {
        if(assets?.NativeRemainingPlan93 is not null&&!ReferenceEquals(assets.AuthoredRoute,route))throw new InvalidDataException("Current speedboard registry borrowed another native route.");
        ArgumentException.ThrowIfNullOrEmpty(mapDirectory);
        ArgumentNullException.ThrowIfNull(route);
        string path = Path.Combine(mapDirectory, AttachmentsFileName);
        if (assets?.NativeRemainingPlan93 is null && !File.Exists(path))
            throw new FileNotFoundException(
                "Map '" + mapDirectory + "' ships no " + AttachmentsFileName +
                " (the authored track coordinates for the 2Ost speed signs).", path);
        byte[] source = NativeEffectiveMetadata93.Read(assets,mapDirectory,AttachmentsFileName);
        using var doc = JsonDocument.Parse(source);
        JsonElement root = doc.RootElement;
        bool highland = assets?.NativeRemainingPlan93 is null &&
            root.TryGetProperty("routeKuid", out var routeKuid) &&
            routeKuid.GetString() == HighlandProfile4Placement98.RouteKuid;
        if (highland &&
            (PreparedLocalVehicleStore98.Hash(source) != "46118f9e2f5c086d842bbdff9a4e84dfa3059e2bca404bc058374921d274a5f6" ||
             root.GetProperty("trackSha256").GetString() != route.Sha256))
            throw new InvalidDataException("Highland speedboards do not belong to the retained Trackside5 bank.");
        string schema = root.TryGetProperty("schema", out var schemaElement)
            ? schemaElement.GetString() ?? "" : "";
        if (schema != AttachmentsSchema)
            throw new InvalidDataException(
                "Unsupported source attachment schema '" + schema + "', expected '" +
                AttachmentsSchema + "' in " + path + ".");
        var records = new Dictionary<(bool Session, int Offset), (uint Handle, float Distance, bool Forward, string Kuid)>();
        foreach (JsonElement row in root.GetProperty("instances").EnumerateArray())
        {
            if (!row.TryGetProperty("tag", out var tag) || tag.GetString() != "2Ost")
                continue;
            bool session = assets?.NativeRemainingPlan93 is not null &&
                row.TryGetProperty("bank", out var bank93) && bank93.GetString() == "session";
            if (!row.TryGetProperty("recordOffset", out var offsetRow) ||
                offsetRow.ValueKind != JsonValueKind.Number ||
                !offsetRow.TryGetInt32(out int offset))
                continue;
            if (highland)
            {
                float distance = row.GetProperty("resolvedDistance").GetSingle();
                bool forward = row.GetProperty("resolvedForward").GetBoolean();
                if (BitConverter.SingleToUInt32Bits(distance) != row.GetProperty("distanceWord").GetUInt32() ||
                    row.GetProperty("facingByte").GetByte() != (forward ? 1 : 0))
                    throw new InvalidDataException("Highland speedboard has inconsistent saved coordinate words: " + offset);
                records.Add((false, offset), (row.GetProperty("resolvedHandle").GetUInt32(), distance, forward,
                    row.GetProperty("kuid").GetString()!));
                continue;
            }
            // The saved authored coordinate is the authoritative placement. A record that
            // does not carry it is not silently given one.
            if (!row.TryGetProperty("handle", out var handleRow) ||
                !row.TryGetProperty("distance", out var distanceRow) ||
                !row.TryGetProperty("forward", out var forwardRow))
                throw new InvalidDataException(
                    "2Ost record " + offset + " in " + path + " has no saved authored " +
                    "coordinate (handle/distance/forward).");
            string kuid = row.TryGetProperty("kuid", out var kuidRow)
                ? kuidRow.GetString() ?? "" : "";
            if(assets?.NativeRemainingPlan93 is not null&&row.TryGetProperty("resolvedHandle",out var resolved93))
                records.Add((session, offset),(resolved93.GetUInt32(),row.GetProperty("resolvedDistance").GetSingle(),row.GetProperty("resolvedForward").GetBoolean(),kuid));
            else records[(session, offset)]=(handleRow.GetUInt32(),distanceRow.GetSingle(),forwardRow.GetBoolean(),kuid);
        }
        IReadOnlyList<NativeSpeedboard> boards = assets is null?NativeSpeedboards.Load(mapDirectory):NativeSpeedboards.Load(assets);
        var placements = new List<NativeAuthoredPlacement>();
        int trackmarks = 0, joined = 0, refused = 0;
        foreach (NativeSpeedboard board in boards)
        {
            bool session = board.Id.StartsWith("speedboard:native:session:", StringComparison.Ordinal);
            if (!records.TryGetValue((session, board.RecordOffset), out var record))
                throw new InvalidDataException(
                    "Speedboard '" + board.Id + "' (record " + board.RecordOffset +
                    ") has no saved authored coordinate in " + path + "; refusing to project one.");
            if (!string.Equals(record.Kuid, board.AssetKuid, StringComparison.Ordinal))
                throw new InvalidDataException(
                    "Speedboard '" + board.Id + "' kuid " + board.AssetKuid +
                    " does not match its saved 2Ost record kuid " + record.Kuid + ".");
            joined++;
            if (board.SpeedMps is not { } speed)
            {
                // A track mark: authored placement, but the classification word for that kind
                // is not recovered and no limit is stored, so it cannot enter the scan.
                trackmarks++;
                continue;
            }
            if (speed <= 0f)
            {
                refused++;
                continue;
            }
            if (record.Handle > int.MaxValue || !route.Links.ContainsKey(record.Handle))
                throw new InvalidDataException(
                    "Speedboard '" + board.Id + "' saved handle " + record.Handle +
                    " is not an authored link of this route.");
            placements.Add(new NativeAuthoredPlacement(board.Id,
                new NativeTrackCoordinate((int)record.Handle, record.Distance, record.Forward),
                NativeAuthoredClassification.SpeedboardWord,
                record.Forward ? (byte)1 : (byte)0, speed));
        }
        return new NativeSpeedboardPlacementResult(placements, trackmarks, joined, refused);
    }
}

/// <summary>The production producer for <c>ObjectServices.Obstacle</c> (native 0x57f010's
/// ordered obstacle record).
///
/// The recovered consumer reads these fields from the candidate object and then decides the
/// demand; this class supplies them from the same owners the registry publishes, keyed by the
/// manager doing the scan:
/// <list type="bullet">
/// <item><c>Flags</c>: the authored classification word (signal 0x1805, rail end 0x9805,
/// speedboard 0x2005, vehicle 0x87040815) - never a name-derived guess;</item>
/// <item><c>Facing</c>: the live 0x5ff854 test over the query iterator state
/// (<see cref="NativeAuthoredFacing"/>);</item>
/// <item><c>Speed</c>: the authored restriction limit for a speedboard, zero for the other
/// placed objects and for vehicles (no stored limit);</item>
/// <item><c>HasSignalSpec/SignalAspect/SignalPolicy</c>: the applied aspect store joined by the
/// authored record id. An object the GSL host has not decided has no applied aspect, so its
/// HasSignalSpec is false and the consumer takes its no-signal branch; the absence is counted,
/// never turned into a fabricated stop or clear;</item>
/// <item><c>SameManager</c>: whether a vehicle candidate belongs to the scanning manager (the
/// other manager's cars are the occupied-block obstruction);</item>
/// <item><c>FrontSpan/RearSpan</c>: the candidate car's own authored coupler offsets.</item>
/// </list></summary>
public sealed class NativeAuthoredObstacles
{
    /// <summary>One candidate car's obstruction facts, read lazily from the live owners.</summary>
    public sealed record VehicleFacts(uint ManagerIdentity, bool HasVehicleSpecification,
        float FrontSpan, float RearSpan);

    private readonly Func<string, ulong> flags;
    private readonly Func<string, float> speed;
    private readonly NativeAuthoredFacing facing;
    private readonly NativeSignalAspectFeed signals;
    private readonly Func<string, VehicleFacts?> vehicles;
    private readonly Func<string, uint> identity;

    public long Produced { get; private set; }
    public long SignalsProduced { get; private set; }
    public long SpeedboardsProduced { get; private set; }
    public long VehiclesProduced { get; private set; }
    public long SignalSpecifications { get; private set; }
    public long UndecidedSignals { get; private set; }
    /// <summary>Facing speedboards whose authored limit was applied to a demand scan.</summary>
    public long SpeedboardLimitsApplied { get; private set; }
    public string? LastSpeedboardId { get; private set; }
    public float LastSpeedboardLimit { get; private set; }
    /// <summary>Other managers' cars seen as an occupied block in a demand scan.</summary>
    public long OtherManagerVehicles { get; private set; }
    /// <summary>Facing signals with an applied aspect (a real signal-spec decision).</summary>
    public long FacingSignals { get; private set; }

    public NativeAuthoredObstacles(Func<string, ulong> flags, Func<string, float> speed,
        NativeAuthoredFacing facing, NativeSignalAspectFeed signals,
        Func<string, VehicleFacts?> vehicles, Func<string, uint> identity)
    {
        this.flags = flags ?? throw new ArgumentNullException(nameof(flags));
        this.speed = speed ?? throw new ArgumentNullException(nameof(speed));
        this.facing = facing ?? throw new ArgumentNullException(nameof(facing));
        this.signals = signals ?? throw new ArgumentNullException(nameof(signals));
        this.vehicles = vehicles ?? throw new ArgumentNullException(nameof(vehicles));
        this.identity = identity ?? throw new ArgumentNullException(nameof(identity));
    }

    /// <summary>The decoded record for one candidate, from the live iterator state and the
    /// manager that is scanning. The manager identity is the caller's: it is what makes the
    /// 0x40000 same-manager test meaningful.</summary>
    public NativeManagerSpeedDemand.Obstacle Produce(uint managerIdentity,
        NativeTrackObjectIterator.State state, string routeId)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (string.IsNullOrEmpty(routeId))
            throw new InvalidDataException("An obstacle candidate has no authored id.");
        ulong words = flags(routeId);
        bool isVehicle = (words & 0x40000) != 0;
        VehicleFacts? facts = isVehicle ? vehicles(routeId) : null;
        bool hasSpecification = facts?.HasVehicleSpecification == true;
        bool sameManager = isVehicle && facts is not null && facts.ManagerIdentity == managerIdentity;
        bool hasSignalSpec = false;
        uint aspect = 0, policy = 0;
        if ((words & NativeAuthoredClassification.SignalBit) != 0)
        {
            if (signals.TryAspect(routeId, out NativeSignalAspect store) && store.HasApplied)
            {
                hasSignalSpec = true;
                aspect = store.State;
                policy = store.Policy;
                SignalSpecifications++;
            }
            else
            {
                UndecidedSignals++;
            }
        }
        float limit = speed(routeId);
        bool faces = facing.Facing(state, routeId);
        if ((words & 0x2000) != 0)
        {
            SpeedboardsProduced++;
            if (faces && limit > 0f)
            {
                SpeedboardLimitsApplied++;
                LastSpeedboardId = routeId;
                LastSpeedboardLimit = limit;
            }
        }
        if ((words & NativeAuthoredClassification.SignalBit) != 0)
        {
            SignalsProduced++;
            if (faces && hasSignalSpec) FacingSignals++;
        }
        if (isVehicle)
        {
            VehiclesProduced++;
            if (!sameManager) OtherManagerVehicles++;
        }
        Produced++;
        return new NativeManagerSpeedDemand.Obstacle(
            Identity: identity(routeId),
            Flags: words, Facing: faces, Speed: limit,
            HasSignalSpec: hasSignalSpec, SignalAspect: aspect, SignalPolicy: policy,
            SameManager: sameManager, HasVehicleSpec: hasSpecification,
            FrontSpan: facts?.FrontSpan ?? 0f, RearSpan: facts?.RearSpan ?? 0f);
    }
}
