using System.Text.Json;

namespace TrainzLab.Engine;

internal static class HaltTrain98
{
    internal const string Asset = "401543:1090";
    internal const string MenuLabel = "Halt Train";
}

internal sealed record DirectHaltTrainWait98(uint Manager, string Vehicle, uint DriverIdentity, string Properties,
    ulong After, bool InitiallyStopped, ulong? Delivered = null)
{
    internal bool Complete => InitiallyStopped || Delivered is not null;

    internal DirectHaltTrainWait98 Observe(NativeScriptRouter.Delivery delivery)
    {
        var message = delivery.Message;
        if (Complete || delivery.Sequence <= After || message.Destination != Manager) return this;
        if ((message.Major, message.Minor) == ("Train", "StoppedMoving") && message.Source == Manager ||
            (message.Major, message.Minor) == ("Schedule", "Abort"))
            return this with { Delivered = delivery.Sequence };
        return this;
    }

    internal bool ValidFence(ulong observed, ulong routerSequence) =>
        observed <= routerSequence && After <= routerSequence &&
        (Delivered is not { } sequence || (!InitiallyStopped && sequence > After && sequence <= observed));
}

public sealed partial class GslHost
{
    private Dictionary<string, DirectHaltTrainWait98> directHaltTrainWaits98 = new(StringComparer.Ordinal);

    private InProcessDriverEffect83 ApplyHaltTrain98(DriverAssignment driver, DriverCommandState command, string phase)
    {
        if (phase == "end")
        {
            directHaltTrainWaits98.Remove(driver.IdentityKey);
            return new(InProcessDriverEffectState83.Completed);
        }
        var world = NativeServiceWorld ?? throw new InvalidOperationException("Halt Train has no native world.");
        if (phase == "begin")
        {
            if (driver.VehicleKey is not { } vehicle || !world.TryCurrentQuickDriveVehicle(vehicle, out _, out _))
                return new(InProcessDriverEffectState83.NotStarted); // Original BeginExecute requires Driver.GetTrain().
            var router = NativePostedRouter ?? throw new InvalidOperationException("Halt Train has no native message router.");
            if (driver.NativeScriptIdentity is not { } actor || directHaltTrainWaits98.ContainsKey(driver.IdentityKey))
                throw new InvalidDataException("Halt Train needs its unique source driver and active command.");
            var train = world.DirectDriverManager83(driver);
            uint manager = train.Clone?.ManagerIdentity ?? train.Train.NativeIdentity;
            ulong after = router.Sequence;
            StopDirectDriverForPermit83(manager); // CONTROL_SCRIPT, then DCC throttle zero.
            // Original Train.IsStopped at 0x563bf4 reads the manager's +0x1ec byte.
            directHaltTrainWaits98.Add(driver.IdentityKey, new(manager, vehicle, actor,
                JsonSerializer.Serialize(command.Properties), after, train.ManagerGraph.State.Stop != 0));
        }
        if (!directHaltTrainWaits98.TryGetValue(driver.IdentityKey, out var wait) ||
            wait.Vehicle != driver.VehicleKey || wait.DriverIdentity != driver.NativeScriptIdentity ||
            !SameExecutingCommandProperties83(command.Properties, wait.Properties))
            throw new InvalidDataException("Halt Train lost its original driver or command properties.");
        return new(wait.Complete ? InProcessDriverEffectState83.Completed : InProcessDriverEffectState83.Running);
    }

    private void ObserveHaltTrain98(NativeScriptRouter.Delivery delivery)
    {
        if (directHaltTrainWaits98.Count == 0 ||
            (delivery.Message.Major, delivery.Message.Minor) is not (("Train", "StoppedMoving") or ("Schedule", "Abort"))) return;
        foreach (var (driver, wait) in directHaltTrainWaits98.ToArray())
        {
            var next = wait.Observe(delivery);
            if (!ReferenceEquals(next, wait)) directHaltTrainWaits98[driver] = next;
        }
    }

    private Dictionary<string, DirectHaltTrainWait98> PrepareHaltTrainWaits98(
        Dictionary<string, DirectHaltTrainWait98>? saved, Dictionary<string, DriverCommandState> executing, ulong observed)
    {
        saved ??= new(StringComparer.Ordinal);
        if (saved.Count > 4096) throw new InvalidDataException("Too many saved Halt Train command owners.");
        var candidate = ActiveInProcessRestoreContext83;
        Dictionary<string, DirectDriveSchedule83>? nested = directDriveSchedules83;
        if (candidate is not null && executing.Values.Any(head => head.Kuid == "-3:10186"))
        {
            nested = null;
            var checkpoint = InProcessCheckpoint83.ReadVerifiedDocument(candidate.Document.VmStatics!);
            if (checkpoint.Sections.TryGetValue("train-schedules", out var section))
                nested = (section.State.GetProperty("commands").Deserialize<DirectDriveSchedule83[]>(
                    new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? []).ToDictionary(c => c.Driver, StringComparer.Ordinal);
        }
        var leaves = executing.Select(entry =>
            (Driver: entry.Key, Leaf: entry.Value.Kuid == "-3:10186" ? nested?.GetValueOrDefault(entry.Key)?.Child : entry.Value))
            .Where(entry => entry.Leaf?.Kuid == HaltTrain98.Asset)
            .ToDictionary(entry => entry.Driver, entry => entry.Leaf!, StringComparer.Ordinal);
        if (!leaves.Keys.ToHashSet(StringComparer.Ordinal).SetEquals(saved.Keys))
            throw new InvalidDataException("Saved Halt Train wait differs from the active command heads.");
        if (saved.Count == 0) return new(StringComparer.Ordinal);
        var router = candidate?.Document.Native?.World.SourceScriptRouter ??
            (candidate is null ? NativePostedRouter?.Capture() : null) ??
            throw new InvalidDataException("Saved Halt Train has no exact candidate message router.");
        var drivers = (_restoringPlayerDriverOwner78 ?? DriversInProcess83).Drivers;
        foreach (var (key, wait) in saved)
        {
            var driver = drivers.SingleOrDefault(row => row.IdentityKey == key && row.SourceVmOwned && row.Running);
            if (wait is null || driver is null || wait.InitiallyStopped || wait.Manager is 0 or uint.MaxValue || wait.DriverIdentity is 0 or uint.MaxValue ||
                wait.Vehicle != driver.VehicleKey || wait.DriverIdentity != driver.NativeScriptIdentity || wait.Properties is null ||
                !wait.ValidFence(observed, router.Sequence) ||
                !SameExecutingCommandProperties83(leaves[key].Properties, wait.Properties) ||
                !RestoreHaltTrainManager98(wait, RequestRestoreCar83(wait.Vehicle).Manager, candidate?.Document.Native))
                throw new InvalidDataException("Saved Halt Train has a foreign driver, manager, command or completion packet.");
        }
        return new(saved, StringComparer.Ordinal);
    }

    private static bool RestoreHaltTrainManager98(DirectHaltTrainWait98 wait, uint currentManager, SnapshotNativeContinuation? native)
    {
        if (currentManager == wait.Manager) return true;
        if (native is null) return false;
        // An active source wait remains subscribed to its original manager.
        var origin = native.Trains.SingleOrDefault(row => !row.Consumed && row.NativeIdentity == wait.Manager);
        return origin is not null && native.Clones.Any(clone => clone.Activated && !clone.Retired &&
            clone.ManagerIdentity == currentManager && clone.SourceConsistIndex == origin.ConsistIndex &&
            clone.Members.Contains(wait.Vehicle) &&
            origin.Members.Concat(clone.Members).ToHashSet(StringComparer.Ordinal)
                .SetEquals(clone.PreSplitOrder.Select(row => row.Car)));
    }
}
