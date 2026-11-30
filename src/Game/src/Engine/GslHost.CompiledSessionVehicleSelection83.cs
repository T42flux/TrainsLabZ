namespace TrainzLab.Engine;

public sealed partial class GslHost
{
    private static void ValidateCompiledSessionVehicles83(TrainSim world,IReadOnlyList<TrainVehicle> vehicles)
    {
        // Use the same live physical population as SelectCompiledSessionVehicles83.
        // Split members no longer belong to the source Train's Vehicles list.
        var current=new HashSet<TrainVehicle>(ReferenceEqualityComparer.Instance);
        foreach(var train in world.Trains.Where(t=>!t.Consumed))current.UnionWith(train.Vehicles);
        foreach(var clone in world.ActiveCloneManagers.Where(world.IsSplitCloneActive))current.UnionWith(clone.Members);
        // Admission is complete before the first spec/control/traction mutation.
        foreach(var car in vehicles)
            if(!current.Contains(car))throw new InvalidDataException("Physics rule selected a foreign vehicle.");
    }
}
