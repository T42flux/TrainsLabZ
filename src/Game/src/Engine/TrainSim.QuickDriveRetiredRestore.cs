namespace TrainzLab.Engine;

public sealed partial class TrainSim
{
    /// <summary>Cold constructor owners for retained cars of released managers,
    /// including consumed authored/created Trains and retained clone sources.
    /// The consumed Train is not admitted to the frame schedule. This runs
    /// before saved per-car logical/rigid state is applied, so no constructor
    /// can overwrite a restored flag or physical owner later.</summary>
    internal void PrepareQuickDriveRetiredCloneOwners(SnapshotNativeContinuation snapshot)
    {
        if(AuthoredGeometry is null||AuthoredControls is null)
            throw new InvalidOperationException("Restore retired clone owners after native composition.");
        foreach(var index in snapshot.Clones.Where(row=>row.Retired)
            .Select(row=>row.SourceConsistIndex)
            .Concat(snapshot.QuickDriveOrigins.Select(origin=>origin.SourceConsistIndex))
            .Concat(snapshot.Trains.Where(row=>row.Consumed).Select(row=>row.ConsistIndex)).Distinct())
        {
            var source=Trains.Single(train=>train.ConsistIndex==index);
            if(!source.Consumed)continue; // Existing live source owns its records already.
            var missing=source.Vehicles.Where(car=>!_vehicleRecords.ContainsKey(car)).ToArray();
            if(missing.Length>0)
                BuildVehicleRecords(source,source.Physics.EngineControls.Graph.EngineControls,
                    out _,AuthoredControls.Owners,missing);
            // Source scans and member HasRegistry retain the same real registry
            // context/listener services even though this manager is released.
            _=ManagerRegistryPublication(source,AuthoredGeometry.Route);
        }
    }
}
