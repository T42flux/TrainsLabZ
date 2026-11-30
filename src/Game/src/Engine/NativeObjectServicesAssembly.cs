using TrainzLab.Assets;

namespace TrainzLab.Engine;

/// <summary>Assembles the gate-1 object services from the game's real sources.
///
/// This is the composition-side counterpart of the host checks: identities bound over the
/// loaded route objects, classification words from the map's authored asset table, the
/// restriction speeds from the authored speedboard source, signal policy from the live VM
/// aspect feed, and signal notifications with the real message router. Facing and Obstacle
/// are still required providers - they are passed in, never fabricated.
///
/// The supplied <see cref="NativeMapObjectIdentityMap"/> is the one scene-load ledger: this
/// method binds one entry per real placed object (native +0x10 id from the SAME
/// <see cref="NativeTrackObjectIdentities"/> table, own +0x68 pose from world_pos), and both
/// the Identity member and the identity-target world position resolve through it.</summary>
public static class NativeObjectServicesAssembly
{
    public sealed record Report<T>(
        NativeManagerSourceServices<T>.ObjectServices Services,
        int Placed, int BoundIdentities, int LedgerObjects, int UnboundSignals, int FeedObjects,
        int SpeedTable)
        where T : notnull;

    /// <summary>Compatibility overload for component hosts that scan one object in isolation:
    /// the state-free obstacle producer is wrapped with a manager/state it ignores, so the
    /// production manager-aware path stays the one the normal session binds.</summary>
    public static Report<T> Build<T>(
        NativeTrackObjectIdentities identities,
        NativeMapObjectIdentityMap mapObjects,
        IReadOnlyDictionary<string, TracksideObject> placed,
        NativeAuthoredClassification classification,
        NativeSignalAspectFeed feed,
        NativeSignalNotificationProducer notifications,
        NativeContactNodeOwner contacts,
        Action<NativeManagerTrackContacts.Track, string> contactMessage,
        Action<string, NativeManagerTrackContacts.Track> beforeContactErase,
        IReadOnlyDictionary<string, float> speedboardSpeeds,
        Func<NativeTrackObjectIterator.State, string, bool> facing,
        Func<string, NativeManagerSpeedDemand.Obstacle> obstacle,
        IReadOnlyDictionary<string, ulong>? vehicleFlags = null,
        Func<string, uint>? vehicleIdentity = null,
        IReadOnlyDictionary<string, ulong>? extraClassifications = null,
        Func<string,(ulong Word,uint Identity)?>? currentVehicle = null) where T : notnull
    {
        ArgumentNullException.ThrowIfNull(obstacle);
        return Build<T>(identities, mapObjects, placed, classification, feed, notifications, contacts,
            contactMessage, beforeContactErase, speedboardSpeeds, facing,
            (_, _, routeId) => obstacle(routeId), vehicleFlags, vehicleIdentity,
            extraClassifications,currentVehicle);
    }

    public static Report<T> Build<T>(
        NativeTrackObjectIdentities identities,
        NativeMapObjectIdentityMap mapObjects,
        IReadOnlyDictionary<string, TracksideObject> placed,
        NativeAuthoredClassification classification,
        NativeSignalAspectFeed feed,
        NativeSignalNotificationProducer notifications,
        NativeContactNodeOwner contacts,
        Action<NativeManagerTrackContacts.Track, string> contactMessage,
        Action<string, NativeManagerTrackContacts.Track> beforeContactErase,
        IReadOnlyDictionary<string, float> speedboardSpeeds,
        Func<NativeTrackObjectIterator.State, string, bool> facing,
        Func<uint, NativeTrackObjectIterator.State, string, NativeManagerSpeedDemand.Obstacle> obstacle,
        IReadOnlyDictionary<string, ulong>? vehicleFlags = null,
        Func<string, uint>? vehicleIdentity = null,
        IReadOnlyDictionary<string, ulong>? extraClassifications = null,
        Func<string,(ulong Word,uint Identity)?>? currentVehicle = null) where T : notnull
    {
        ArgumentNullException.ThrowIfNull(identities);
        ArgumentNullException.ThrowIfNull(mapObjects);
        ArgumentNullException.ThrowIfNull(placed);
        ArgumentNullException.ThrowIfNull(classification);
        ArgumentNullException.ThrowIfNull(feed);
        ArgumentNullException.ThrowIfNull(notifications);
        ArgumentNullException.ThrowIfNull(contacts);
        ArgumentNullException.ThrowIfNull(contactMessage);
        ArgumentNullException.ThrowIfNull(beforeContactErase);
        ArgumentNullException.ThrowIfNull(speedboardSpeeds);
        ArgumentNullException.ThrowIfNull(facing);
        ArgumentNullException.ThrowIfNull(obstacle);
        var vehicleWords = vehicleFlags ??
            (IReadOnlyDictionary<string, ulong>)new Dictionary<string, ulong>();
        var extraWords = extraClassifications ??
            (IReadOnlyDictionary<string, ulong>)new Dictionary<string, ulong>();
        int bound = identities.Bind(placed.Keys);
        // The scene-load ledger: one entry per real placed map object, with the object's
        // own +0x10 id from the SAME table ObjectServices.Identity reads and its own
        // +0x68 pose from the authored world_pos. The ledger owner never allocates an id;
        // a second scene-load pass over an already bound route id keeps its entry.
        int ledgerObjects = 0;
        foreach (var pair in placed.OrderBy(pair => pair.Key, StringComparer.Ordinal))
        {
            // MOJunction's primary+68 pose retains its own source sectors and
            // low binary32 words. Its dedicated target owner binds this same
            // identity below, including the embedded receiver's primary pointer.
            if(pair.Value.Kind=="junction")continue;
            if (mapObjects.TryEntry(pair.Key, out _))
                continue;
            if (!identities.TryFor(pair.Key, out uint placedIdentity))
                throw new InvalidDataException(
                    "The identity table has no id for placed scene object '" + pair.Key + "'.");
            NativeSpatialPosition pose =
                NativeMapObjectIdentityMap.PoseFromAuthoredWorldPosition(pair.Value.WorldPosition);
            string nativeClass =
                NativeMapObjectIdentityMap.NativeClassForAuthoredKind(pair.Value.Kind);
            mapObjects.BindNew(pair.Key, placedIdentity, pose, nativeClass);
            ledgerObjects++;
        }
        // The scanner reads the restriction store for every scanned object. The captured
        // original has 0 in vehicle +0x3a0 on all 81 cars and the non-restriction route
        // objects likewise carry no restriction, so known objects that are not speedboards
        // answer the captured zero; an unknown id still throws.
        // Vehicles are registry entries too: their identity is the car's allocated native
        // identity, read lazily because identities are allocated after the map objects bind.
        Func<string, uint> identity = routeId =>
        {
            // A placed map object's identity is the scene-load ledger's entry for that
            // route id; the ledger in turn holds the id it was bound from this same table.
            // Routing it here keeps one owner: the map and ObjectServices cannot fork.
            if (placed.ContainsKey(routeId) || mapObjects.IsUnloaded(routeId))
                return mapObjects.Resolve(routeId).NativeId;
            if (vehicleWords.ContainsKey(routeId) && vehicleIdentity is not null)
            {
                uint value = vehicleIdentity(routeId);
                return value != 0 ? value : throw new InvalidOperationException(
                    "Vehicle '" + routeId + "' has no allocated native identity yet.");
            }
            if(currentVehicle?.Invoke(routeId)is{} live)
                return live.Identity!=0?live.Identity:throw new InvalidOperationException(
                    "Admitted vehicle '"+routeId+"' has no allocated native identity.");
            // Authored objects that are not in the scene-load map ledger because they have no
            // decoded native MapObject class (the 2Ost speed signs) still take their native
            // identity from the same session identity table the registry was bound from.
            if (extraWords.ContainsKey(routeId))
                return identities.For(routeId);
            throw new KeyNotFoundException(
                "No native identity is bound for authored object '" + routeId + "'.");
        };
        Func<string, float> speed = routeId =>
        {
            if (speedboardSpeeds.TryGetValue(routeId, out float speedValue))
                return speedValue;
            if (placed.ContainsKey(routeId) || vehicleWords.ContainsKey(routeId)||extraWords.ContainsKey(routeId)||currentVehicle?.Invoke(routeId)is not null)
                return 0f;
            throw new KeyNotFoundException(
                "No placed object or vehicle '" + routeId + "' has a restriction speed.");
        };
        // The scanner asks flags for registry entries; vehicles are registry entries too, so
        // their captured word must answer here rather than being refused as unplaced.
        var withVehicles = new Dictionary<string, TracksideObject>(placed, StringComparer.Ordinal);
        Func<string, ulong> flags = routeId =>
        {
            if (withVehicles.TryGetValue(routeId, out TracksideObject? placedObject))
                return classification.ForObject(placedObject);
            if (vehicleWords.TryGetValue(routeId, out ulong word))
                return word;
            if(currentVehicle?.Invoke(routeId)is{} live)return live.Word;
            if (extraWords.TryGetValue(routeId, out ulong extra))
                return extra;
            throw new KeyNotFoundException(
                "No placed map object or vehicle '" + routeId + "' to classify.");
        };
        // Native identity -> the same live ledger entry's +0x68 pose for the identity-target
        // distance branch. The id is resolved back through the ledger (TryFromNativeId), so
        // the stored target id and its pose always come from one entry; there is no second
        // position table that could disagree with it.
        Func<uint, NativeSpatialPosition> objectPosition = objectIdentity =>
            mapObjects.TryFromNativeId(objectIdentity, out string objectRouteId) &&
            mapObjects.TryPose(objectRouteId, out NativeSpatialPosition objectPose)
                ? objectPose
                : throw new KeyNotFoundException(
                    "No live scene-load map object has native identity " + objectIdentity +
                    " for the identity-target distance branch (+0x68). The object was never " +
                    "placed, was unloaded, or its binding was replaced.");
        var services = NativeProductionObjectServices.Build<T>(identities, feed, notifications,
            classification, withVehicles, speedboardSpeeds, new NativeProductionObjectServices.PendingProviders
            {
                Facing = facing,
                ObstacleForManager = obstacle,
                ContactNode = contacts.Lookup,
                EnsureLength = contacts.EnsureLength,
                ContactMessage = contactMessage,
                BeforeContactErase = beforeContactErase,
            }, flags, speed, identity, objectPosition);
        return new(services, placed.Count, bound, ledgerObjects, feed.UnboundSignals,
            feed.DecidedObjects, speedboardSpeeds.Count);
    }
}
