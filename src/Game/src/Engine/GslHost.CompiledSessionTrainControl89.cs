namespace TrainzLab.Engine;

public sealed partial class TrainSim
{
    internal void TurnaroundAuthoredTrain98(NativeProductionWorld.Manager manager)
    {
        // Train::Turnaround preserves the reverser. The driver command of
        // the same name additionally changes the reverser and the stop gate.
        if (manager.Clone is { } clone) TurnaroundQuickDriveClone(clone);
        else TurnaroundNativeManager(manager.Train);
    }
}

public sealed partial class GslHost
{
    private CompiledSessionEffectResult83 ApplyAuthoredTrainControl98(CompiledSessionEffectRequest83 request)
    {
        var world = NativeServiceWorld ?? throw new InvalidOperationException("No actual authored native world.");
        var native = world.NativeWorld ?? throw new InvalidOperationException("TrainControl has no current native manager registry.");
        var properties = request.Properties;
        string name = CompiledSessionProperties83.Text(properties, "train");
        var targets = native.Managers.SelectMany(manager => manager.Members)
            .Where(car => car.Name == name || car.SourceKey == name).Distinct().ToArray();
        if (targets.Length == 0) return new(true, RemainsActive: true);
        if (targets.Length > 1) throw new InvalidDataException("TrainControl target name is ambiguous: " + name);

        uint identity = world.NativeManagerIdentityOf(targets[0]);
        var owner = world.ResolveNativePriorityManager(identity);
        if (!owner.Members.Any(car => ReferenceEquals(car, targets[0])))
            throw new InvalidDataException("TrainControl vehicle lost its canonical current manager.");

        int command = checked((int)CompiledSessionProperties83.Number(properties, "cmd", 1));
        if (command == 1)
        {
            world.DirectDriverControl83(identity, checked((int)CompiledSessionProperties83.Number(properties, "automode", NativeTrainControl.Manual)));
            NotifyDirectAchievementActivity83(cab: false);
        }
        else if (command == 2) world.TurnaroundAuthoredTrain98(owner);

        if (CompiledSessionProperties83.Flag(properties, "stoptrain"))
        {
            world.DirectDriverDccOnly83(identity, 0f);
            NotifyDirectAchievementActivity83(cab: false);
        }
        compiledSessionsBaseCalls83++;
        return new(true);
    }
}
