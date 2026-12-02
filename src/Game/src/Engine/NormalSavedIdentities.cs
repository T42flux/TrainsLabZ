using System;

namespace TrainzLab.Engine;

/// <summary>Shared validation of the saved durable identity domains used by a normal
/// session candidate. The normal window loader and the headless restore check both call this,
/// so the two cannot keep different duplicate/ceiling rules.
///
/// Every nonzero per-car identity and every saved manager identity is validated: invalid
/// sentinels are refused, a repeated identity across either domain is refused, a recorded
/// ceiling must cover the highest saved identity, identities without a ceiling are refused and
/// a ceiling without any owning identity is refused. A current empty route-only native
/// world may retain its separate map-object identity table and the shared pool ceiling;
/// these do not become application car/manager identities. Legacy zero identities stay
/// out of the application set.</summary>
public static class NormalSavedIdentities
{
    public sealed record Result(HashSet<uint> Identities, uint? Ceiling);

    public static Result Validate(SessionSnapshotDoc doc) => Validate(doc, verifiedEditedUserSource: false);

    internal static Result Validate(SessionSnapshotDoc doc, bool verifiedEditedUserSource)
    {
        ArgumentNullException.ThrowIfNull(doc);
        var identities = new HashSet<uint>();
        foreach (uint id in doc.Trains.SelectMany(t => t.Vehicles)
                     .Select(v => v.NativeIdentity)
                     .Concat(doc.Trains.Where(t => t.NativeManager is not null)
                         .Select(t => t.NativeManager!.ManagerId)))
        {
            if (id == 0) continue;
            if (id == uint.MaxValue)
                throw new InvalidDataException("Invalid saved native identity");
            if (!identities.Add(id))
                throw new InvalidDataException("Saved native identity reused across cars/managers");
        }
        if (doc.IdentityCeiling is { } ceiling)
        {
            if (identities.Count == 0)
            {
                // A genuinely empty application roster can still own a native map
                // identity table. CaptureContinuation and the save writer persist
                // the SAME allocator ceiling in all three places; never reset it or
                // invent a car/manager identity to satisfy the application-only rule.
                if (doc.Schema != "trainzlab-session/1" || doc.FormatVersion != 1 || !doc.DynamicMembership || doc.Trains.Count != 0 ||
                    doc.Native is not { Version: SnapshotNativeContinuation.CurrentVersion,
                        Schema: "trainzlab-native-continuation/1", UnifiedControlOrientation: true,
                        VehicleCount: 0, Vehicles.Count: 0, Trains.Count: 0, Managers.Count: 0,
                        Clones.Count: 0, QuickDriveOrigins.Count: 0, World.ObjectIdentities: not null } native ||
                    ceiling == 0 || native.IdentityCeiling != ceiling || native.World.IdentityCeiling != ceiling)
                    throw new InvalidDataException("Saved identity ceiling without saved identities");
                if (!verifiedEditedUserSource &&
                    (doc.Identity is not { RouteQuickDrive115: {} route } identity ||
                    !string.IsNullOrEmpty(identity.SessionKuid) ||
                    string.IsNullOrWhiteSpace(route.MapId) || string.IsNullOrWhiteSpace(route.RouteKuid) ||
                    route.MapId != identity.MapId || route.RouteKuid != identity.RouteKuid ||
                    route.NativeDefaultsSha256 != NativeRouteQuickDriveIdentity115.NativeDefaultsCodeSha256 ||
                    route.RouteSha256 is not { Length: 64 } || !route.RouteSha256.All(Uri.IsHexDigit) ||
                    route.RouteSha256 != identity.AuthoredRouteSha256 ||
                    native.World.ObjectIdentities.Count == 0 ||
                    native.RouteSha256 != route.RouteSha256 || native.VehicleInputsSha256 != string.Empty))
                    throw new InvalidDataException("Saved identity ceiling without saved identities");
                var owned = new HashSet<uint>();
                foreach (var pair in native.World.ObjectIdentities)
                    if (string.IsNullOrEmpty(pair.Key) || pair.Value == 0 || pair.Value >= ceiling || !owned.Add(pair.Value))
                        throw new InvalidDataException("Invalid saved native-only object identity ownership/ceiling");
                // Saved-asset identity validation precedes this check. Native world
                // restoration still validates/rebinds the actual source object owners.
                return new Result(identities, ceiling);
            }
            if (ceiling == 0)
                throw new InvalidDataException("Invalid saved identity ceiling");
            uint floor = identities.Max();
            if (ceiling < floor)
                throw new InvalidDataException(
                    $"Saved identity ceiling {ceiling} is below the highest saved identity {floor}");
        }
        else if (identities.Count > 0)
            throw new InvalidDataException("Saved native identities without a ceiling");
        return new Result(identities, doc.IdentityCeiling);
    }
}
