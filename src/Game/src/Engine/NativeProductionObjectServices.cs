namespace TrainzLab.Engine;

/// <summary>The production construction site for the per-manager
/// <see cref="NativeManagerSourceServices{T}.ObjectServices"/> record.
///
/// Why this exists: the record was only ever built in research hosts, so the native
/// source-services chain had no place to be assembled in the game. This class is that
/// place. It binds the members whose behaviour is decoded end to end and makes every
/// other member an explicit, required input, so a caller cannot get a working-looking
/// service by omission:
///
/// | member | state |
/// |---|---|
/// | Identity | bound - the scene-load ledger entry's native id for the placed object (<see cref="NativeMapObjectIdentityMap"/>, whose ids come from <see cref="NativeTrackObjectIdentities"/>) |
/// | SignalPolicy | bound - the decided aspect joined through the host records (<see cref="NativeSignalAspectFeed"/>) |
/// | SignalNotification | bound - the four decoded messages (<see cref="NativeSignalNotificationProducer"/>) |
/// | Flags | bound - `NativeAuthoredClassification` over the placed-object table (authored asset word, rail-end blocking rule) |
/// | Speed, Facing, Obstacle | required provider, decoded consumers but no producer yet. `Near` and `SelectedDirection` are not members: the decoded consumer computes both from state it already has. |
/// | ContactNode, EnsureLength | required provider - supply a `NativeContactNodeOwner`'s Lookup/EnsureLength; the owner needs the route length source and the identity pool |
/// | ContactMessage, BeforeContactErase | required provider - contact transition sinks |
///
/// The caller that assembles this record owns the single scene-load ledger and passes its
/// Identity and ObjectPositionByIdentity closures through <c>identityOverride</c> and
/// <c>objectPosition</c>; the record never builds a second identity/position table of its own.
///
/// Two refusals are deliberate:
///
/// * `SignalPolicy` for an object with no decided aspect throws naming the object instead
///   of returning 0. Policy 0 is "stop" to the consumer, so a default here would silently
///   brake trains at signals the host never decided.
/// * `Identity` for an unplaced object throws the identity owner's own naming error rather
///   than returning 0, which would key a real contact table to a non-object.
///
/// Nothing in this class invents a restriction speed, a facing or an obstacle. Those
/// arrive through <see cref="PendingProviders"/> or not at all. The classification word is
/// no longer among them: it is produced from authored asset data.</summary>
public static class NativeProductionObjectServices
{
    /// <summary>Members whose producers are not recovered yet. Every one is required;
    /// the assembly binds them as given and never substitutes a value.</summary>
    public sealed class PendingProviders
    {
        /// <summary>Original 0x5ff854 facing test over the iterator state.</summary>
        public required Func<NativeTrackObjectIterator.State, string, bool> Facing { get; init; }
        /// <summary>The ordered obstacle record the speed-demand scan consumes. Either this
        /// state-free shape or the manager-aware <see cref="ObstacleForManager"/> must be
        /// supplied: the production manager scan uses the manager-aware one so the decoded
        /// same-manager test is evaluated against the scanning manager.</summary>
        public Func<string, NativeManagerSpeedDemand.Obstacle>? Obstacle { get; init; }
        /// <summary>The manager-aware obstacle producer (production path).</summary>
        public Func<uint, NativeTrackObjectIterator.State, string,
            NativeManagerSpeedDemand.Obstacle>? ObstacleForManager { get; init; }
        /// <summary>Contact node lookup for a coordinate (0x567428's node owner).</summary>
        public required Func<NativeManagerContactProduction.Coordinate,
            NativeManagerContactProduction.Node?> ContactNode { get; init; }
        /// <summary>Fills a contact node's length from the route and sets its flags.</summary>
        public required Action<NativeManagerContactProduction.Node> EnsureLength { get; init; }
        /// <summary>Contact transition sink (EnterTrack / InnerEnterTrack / LeaveTrack).</summary>
        public required Action<NativeManagerTrackContacts.Track, string> ContactMessage { get; init; }
        /// <summary>Runs before a contact entry is erased.</summary>
        public required Action<string, NativeManagerTrackContacts.Track> BeforeContactErase { get; init; }
    }

    /// <summary>Assemble the object services. <typeparamref name="T"/> is the member type
    /// the surrounding source services use; it only parameterises the record.</summary>
    public static NativeManagerSourceServices<T>.ObjectServices Build<T>(
        NativeTrackObjectIdentities identities,
        NativeSignalAspectFeed signals,
        NativeSignalNotificationProducer notifications,
        NativeAuthoredClassification classification,
        IReadOnlyDictionary<string, TracksideObject> placed,
        IReadOnlyDictionary<string, float> speedboardSpeeds,
        PendingProviders providers,
        Func<string, ulong>? flagsOverride = null,
        Func<string, float>? speedOverride = null,
        Func<string, uint>? identityOverride = null,
        Func<uint, NativeSpatialPosition>? objectPosition = null)
        where T : notnull
    {
        ArgumentNullException.ThrowIfNull(identities);
        ArgumentNullException.ThrowIfNull(signals);
        ArgumentNullException.ThrowIfNull(notifications);
        ArgumentNullException.ThrowIfNull(classification);
        ArgumentNullException.ThrowIfNull(placed);
        ArgumentNullException.ThrowIfNull(speedboardSpeeds);
        ArgumentNullException.ThrowIfNull(providers);
        Validate(providers);
        return new()
        {
            Identity = identityOverride ?? (routeId => identities.For(routeId)),
            ObjectPositionByIdentity = objectPosition,
            Flags = flagsOverride ?? classification.FlagsFor(placed),
            Speed = speedOverride ?? (routeId =>
                speedboardSpeeds.TryGetValue(routeId, out float speed)
                    ? speed
                    : throw new KeyNotFoundException(
                        "No authored restriction speed for object '" + routeId + "': it is " +
                        "not a speedboard with a stated limit in the map's speedboards.json. " +
                        "Returning a default would invent a restriction.")),
            Facing = providers.Facing,
            SignalPolicy = routeId => signals.TryPolicy(routeId, out uint policy)
                ? policy
                : throw new KeyNotFoundException(
                    "No decided signal aspect for route object '" + routeId +
                    "': the GSL host has not decided this signal, so no policy exists. "
                    + "Returning 0 would claim 'stop'."),
            SignalNotification = notifications.Handler,
            Obstacle = providers.Obstacle ?? (routeId =>
                throw new NotSupportedException(
                    "The state-free obstacle producer was not supplied for '" + routeId +
                    "'; the production manager scan uses the manager-aware producer.")),
            ObstacleForManager = providers.ObstacleForManager,
            // The applied aspect store's own policy, or null when no aspect was decided.
            // The scanner uses this to skip an undecided signal rather than default it.
            TrySignalPolicy = routeId => signals.TryPolicy(routeId, out uint decided)
                ? decided : null,
            SignalNotificationForManager = notifications.HandlerFor,
            ContactNode = providers.ContactNode,
            EnsureLength = providers.EnsureLength,
            ContactMessage = providers.ContactMessage,
            BeforeContactErase = providers.BeforeContactErase,
        };
    }

    /// <summary>A member without its producer is refused by name at assembly time. The
    /// record's required properties stop a compiler omission, but a caller can still pass
    /// null; a null here would surface later as a NullReferenceException in the scan, so it
    /// is refused with the member's own name instead.</summary>
    private static void Validate(PendingProviders providers)
    {
        _ = providers.Facing ?? throw new ArgumentNullException(nameof(providers.Facing),
            "No producer bound for ObjectServices.Facing (the 0x5ff854 facing test over the "
            +"iterator state; boundary owners are not supplied yet).");
        if (providers.Obstacle is null && providers.ObstacleForManager is null)
            throw new ArgumentNullException(nameof(providers.Obstacle),
                "No producer bound for ObjectServices.Obstacle (the ordered obstacle record the "
                +"speed-demand scan consumes).");
        _ = providers.ContactNode ?? throw new ArgumentNullException(nameof(providers.ContactNode),
            "No producer bound for ObjectServices.ContactNode.");
        _ = providers.EnsureLength ?? throw new ArgumentNullException(nameof(providers.EnsureLength),
            "No producer bound for ObjectServices.EnsureLength.");
        _ = providers.ContactMessage ?? throw new ArgumentNullException(nameof(providers.ContactMessage),
            "No producer bound for ObjectServices.ContactMessage.");
        _ = providers.BeforeContactErase ?? throw new ArgumentNullException(
            nameof(providers.BeforeContactErase),
            "No producer bound for ObjectServices.BeforeContactErase.");
    }
}
