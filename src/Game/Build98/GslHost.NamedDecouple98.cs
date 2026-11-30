namespace TrainzLab.Engine;

public sealed partial class GslHost
{
    private sealed record DirectNamedDecouple98(uint Train, string? Vehicle, uint? VehicleIdentity,
        bool StopDelivered);

    private Dictionary<string, DirectNamedDecouple98> _namedDecouples98 = new(StringComparer.Ordinal);

    private InProcessDriverEffect83 ApplyNamedDecouple98(
        TrainSim world, DriverAssignment driver, DriverCommandState command, bool begin)
    {
        if (!_namedDecouples98.TryGetValue(driver.IdentityKey, out var pending))
        {
            if (driver.VehicleKey is null && begin)
                return new(InProcessDriverEffectState83.NotStarted);
            var train = world.DirectDriverManager83(driver);
            var trainId = train.Clone?.ManagerIdentity ?? train.Train.NativeIdentity;
            string name = PropertyStringInProcess83(command.Properties, "vehicleName");
            var vehicle = world.NativeWorld!.MovementWorldOrder.SingleOrDefault(car =>
                car.Name == name && world.TryCurrentQuickDriveVehicle(car.SourceKey, out _, out _));
            if (begin) world.DirectDriverControl83(trainId, NativeTrainControl.Script, 0);
            pending = new(trainId, vehicle?.SourceKey, vehicle?.NativeIdentity, train.ManagerGraph.State.Stop != 0);
            _namedDecouples98.Add(driver.IdentityKey, pending);
        }
        if (!pending.StopDelivered)
            return new(InProcessDriverEffectState83.Running, "Waiting for the originating Train to stop.");

        world.DirectDriverHandBrake83(pending.Train, true);
        if (pending.Vehicle is not { } key || !world.TryCurrentQuickDriveVehicle(key, out var target, out _) ||
            target.NativeIdentity != pending.VehicleIdentity)
            throw new InvalidDataException("Decouple could not resolve its original vehicle: " +
                PropertyStringInProcess83(command.Properties, "vehicleName"));
        int end = world.DirectDriverDirectionRelative83(target) ? 1 : 2;
        bool changed = world.DirectDriverUncouple83(target, end);
        if (changed)
            WindowInProcess83("driver-consist-changed83", ArgumentsInProcess83(
                new { driver = driver.IdentityKey, operation = "decoupled", vehicle = key }));
        return new(InProcessDriverEffectState83.Completed,
            changed ? "The requested coupling was split." : "The requested endpoint is already free.");
    }

    private void ObserveNamedDecoupleStop98(NativeScriptRouter.Delivery delivery)
    {
        var message = delivery.Message;
        if (message.Major != "Train" || message.Minor != "StoppedMoving" || _namedDecouples98.Count == 0)
            return;
        foreach (var pair in _namedDecouples98.ToArray())
            if (!pair.Value.StopDelivered && pair.Value.Train == message.Source &&
                (message.Destination == 0 || message.Destination == pair.Value.Train))
                _namedDecouples98[pair.Key] = pair.Value with { StopDelivered = true };
    }

    private Dictionary<string, DirectNamedDecouple98> PrepareNamedDecouples98(
        Dictionary<string, DirectNamedDecouple98>? saved, Dictionary<string, DriverCommandState> active)
    {
        if (saved is null) return new(StringComparer.Ordinal);
        if (saved.Count > active.Count)
            throw new InvalidDataException("Too many saved Decouple command owners.");
        var native = ActiveInProcessRestoreContext83?.Document.Native;
        var trains = native is null
            ? RequestRestoreWorld83().NativeWorld!.Managers.Select(m => m.Clone?.ManagerIdentity ?? m.Train.NativeIdentity)
            : native.Trains.Select(t => t.NativeIdentity).Concat(native.Clones.Select(c => c.ManagerIdentity));
        var trainIds = trains.ToHashSet();
        foreach (var (driver, continuation) in saved)
        {
            if (!active.TryGetValue(driver, out var command) || command.Kuid != "-3:10082" ||
                continuation is null || !trainIds.Contains(continuation.Train) ||
                (continuation.Vehicle is null) != (continuation.VehicleIdentity is null))
                throw new InvalidDataException("Saved Decouple has no originating Train or queue head.");
            if (continuation.Vehicle is { } key && RequestRestoreCar83(key).Car.NativeIdentity != continuation.VehicleIdentity)
                throw new InvalidDataException("Saved Decouple has a different vehicle identity.");
        }
        return new(saved, StringComparer.Ordinal);
    }
}
