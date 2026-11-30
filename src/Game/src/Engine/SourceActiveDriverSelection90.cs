namespace TrainzLab.Engine;

// Same single active-driver authority as existing GslTrainFeed/GetActiveDriver,
// not LINQ.Single over every roster driver carried into a merged consist.
internal static class SourceActiveDriverSelection90
{
    internal static DriverAssignment? Select(TrainSim world,object manager)
    {
        ArgumentNullException.ThrowIfNull(world);
        switch(manager)
        {
            case Train train when world.Trains.Contains(train)&&!train.Consumed:
                // Existing normal feed publishes THIS designated slot. Do not
                // replace a null slot with another member's driver/asset/label.
                return train.Driver;
            case NativeManagerClone clone when world.IsSplitCloneActive(clone):
                // Exact existing clone feed order and powered-member admission.
                // Source provenance is not its current physical driver owner.
                return world.NativeDrivers.Drivers.FirstOrDefault(d=>d.VehicleKey is{}key&&
                    clone.Members.Any(c=>c.SourceKey==key&&c.Spec?.Powered==true));
            default:
                throw new InvalidDataException("Source driver predicate has no current native Train/clone owner.");
        }
    }
}
