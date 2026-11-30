namespace TrainzLab.Engine;

public sealed partial class GslHost
{
    private TrainVehicle? ResolveDriverSetupVehicle98(TrainSim world,DirectDriverDefinition83 definition)
    {
        // The original Timer receiver looks up the authored name at delivery.
        // Older saved definitions and generated defaults carry a source key.
        if (definition.RouterVehicle98 is not { } selector)
            return definition.Vehicle is { } key && world.TryCurrentQuickDriveVehicle(key,out var saved,out _) ? saved : null;
        if (selector.Length == 0) return null;

        TrainVehicle? found = null;
        foreach (var car in world.NativeWorld!.MovementWorldOrder)
        {
            if (car.SourceKey != selector && DirectSessionObjectName83(car.SourceKey,car.Name) != selector) continue;
            if (!world.TryCurrentQuickDriveVehicle(car.SourceKey,out var current,out _)) continue;
            if (found is not null) throw new InvalidDataException("DriverSetup vehicle name is ambiguous: " + selector);
            found = current;
        }
        return found;
    }

    private void ValidatePendingDriverSetupVehicle98(string sourceKey)
    {
        if (ActiveInProcessRestoreContext83?.Document.Native is { } saved)
        {
            // Old snapshots stored the vehicle key before the Timer. It is
            // still a valid authored reference if native deletion consumed it.
            // Nothing in DriverSetup may publish it as a live location.
            if (saved.Vehicles.Any(row => row.Id == sourceKey && row.NativeIdentity != 0 && row.MotionBlockerWord >= 1) &&
                (saved.World.DeletedVehicles?.Contains(sourceKey) == true || saved.World.ManagerReleases.Any(release =>
                    release.CleanupMessages == 1 && release.Members.Contains(sourceKey)))) return;
        }
        else if (ActiveInProcessRestoreContext83 is null && RequestRestoreWorld83().RetiredDriverSetupVehicle98(sourceKey)) return;

        _ = RequestRestoreCar83(sourceKey);
    }
}

public sealed partial class TrainSim
{
    internal bool RetiredDriverSetupVehicle98(string sourceKey) => _deletedSourceVehicles83.Contains(sourceKey) ||
        _managerReleaseEvents.Any(release => release.CleanupMessages == 1 && release.Members.Contains(sourceKey));
}
