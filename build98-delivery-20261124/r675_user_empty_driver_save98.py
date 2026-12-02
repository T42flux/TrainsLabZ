"""Supplier edits added with wq.py."""

edit('NormalSavedIdentities.cs', r'''public static Result Validate(SessionSnapshotDoc doc)''',
    r'''public static Result Validate(SessionSnapshotDoc doc) => Validate(doc, verifiedEditedUserSource: false);

    internal static Result Validate(SessionSnapshotDoc doc, bool verifiedEditedUserSource)''')

edit('NormalSavedIdentities.cs', r'''                if (doc.Schema != "trainzlab-session/1" || doc.FormatVersion != 1 || !doc.DynamicMembership || doc.Trains.Count != 0 ||
                    doc.Identity is not { RouteQuickDrive115: {} route } identity ||
                    !string.IsNullOrEmpty(identity.SessionKuid) ||
                    string.IsNullOrWhiteSpace(route.MapId) || string.IsNullOrWhiteSpace(route.RouteKuid) ||
                    route.MapId != identity.MapId || route.RouteKuid != identity.RouteKuid ||
                    route.NativeDefaultsSha256 != NativeRouteQuickDriveIdentity115.NativeDefaultsCodeSha256 ||
                    route.RouteSha256 is not { Length: 64 } || !route.RouteSha256.All(Uri.IsHexDigit) ||
                    route.RouteSha256 != identity.AuthoredRouteSha256 ||
                    doc.Native is not { Version: SnapshotNativeContinuation.CurrentVersion,
                        Schema: "trainzlab-native-continuation/1", UnifiedControlOrientation: true,
                        VehicleCount: 0, Vehicles.Count: 0, Trains.Count: 0, Managers.Count: 0,
                        Clones.Count: 0, QuickDriveOrigins.Count: 0, World.ObjectIdentities.Count: >0 } native ||
                    native.RouteSha256 != route.RouteSha256 || native.VehicleInputsSha256 != string.Empty ||
                    ceiling == 0 || native.IdentityCeiling != ceiling || native.World.IdentityCeiling != ceiling)
                    throw new InvalidDataException("Saved identity ceiling without saved identities");''',
    r'''                if (doc.Schema != "trainzlab-session/1" || doc.FormatVersion != 1 || !doc.DynamicMembership || doc.Trains.Count != 0 ||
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
                    throw new InvalidDataException("Saved identity ceiling without saved identities");''')

edit('NormalSessionCandidateService.cs', r'''        NativeRailPoseMap? nativePoses=null;
        if(doc.Native''',
    r'''        NativeRailPoseMap? nativePoses=null;
        bool verifiedEditedUserSource = false;
        if(doc.Native''')

edit('NormalSessionCandidateService.cs', r'''                if(migration.RouteSha256!=assets.AuthoredRoute?.Sha256||migration.VehicleInputsSha256!=edited93.Vehicles.SourceSha256)throw new InvalidDataException("Saved edited native vehicle/route source fingerprints differ.");''',
    r'''                if(migration.RouteSha256!=assets.AuthoredRoute?.Sha256||migration.VehicleInputsSha256!=edited93.Vehicles.SourceSha256)throw new InvalidDataException("Saved edited native vehicle/route source fingerprints differ.");
                verifiedEditedUserSource = doc.UserSession93 is { Version: 1, Base: not null };''')

edit('NormalSessionCandidateService.cs', r'''var savedIds=NormalSavedIdentities.Validate(doc);''',
    r'''var savedIds=NormalSavedIdentities.Validate(doc, verifiedEditedUserSource);''')
