using System;

namespace TrainzLab.Engine;

/// <summary>Shared native manager-state restore used by both the normal window candidate
/// loader and the separate-process continuation checker, so the two cannot keep different
/// manager restoration implementations. The real owner is the train's existing
/// GameplayEngineControls graph (composition attaches the same object as NativeManager); no
/// fresh graph is invented here.
///
/// Validation happens before any store: blocking-row visibility bytes are 0/1, distances are
/// finite and non-negative, object words are not the invalid sentinel, membership serial and
/// declared count are non-negative with the declared count no larger than the restored
/// membership, and the train length is finite/non-negative. A nonzero saved manager identity
/// must match the train's restored identity and is refused otherwise. Legacy zero-identity
/// saves restore the recorded rows without inventing an identity.</summary>
public static class NativeSnapshotRestore
{
    public static void Apply(Train train, SnapshotNativeManagerState snapshot)
    {
        ArgumentNullException.ThrowIfNull(train);
        ArgumentNullException.ThrowIfNull(snapshot);
        if (snapshot.FrontBlockSeen > 1 || snapshot.RearBlockSeen > 1 ||
            !double.IsFinite(snapshot.FrontBlockDistance) ||
            !double.IsFinite(snapshot.RearBlockDistance) ||
            snapshot.FrontBlockDistance < 0 || snapshot.RearBlockDistance < 0 ||
            snapshot.FrontBlockObject == uint.MaxValue ||
            snapshot.RearBlockObject == uint.MaxValue ||
            snapshot.MembershipSerial < 0 || snapshot.DeclaredMemberCount < 0 ||
            snapshot.DeclaredMemberCount > train.Vehicles.Count ||
            !float.IsFinite(snapshot.TrainLength) || snapshot.TrainLength < 0)
            throw new InvalidDataException("Invalid saved native manager state");
        if (snapshot.ManagerId == uint.MaxValue)
            throw new InvalidDataException("Invalid saved manager identity");
        if (snapshot.ManagerId != 0)
        {
            if (train.NativeIdentity == 0)
                throw new InvalidDataException(
                    "Saved manager identity has no matching restored train identity");
            if (train.NativeIdentity != snapshot.ManagerId)
                throw new InvalidDataException(
                    "Saved manager identity does not match its train identity");
        }
        var graph = train.Physics.EngineControls.Graph;
        NativeSnapshotState.Restore(graph.State, snapshot);
        train.NativeManager = graph;
    }
}
