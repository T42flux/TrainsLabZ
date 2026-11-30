namespace TrainzLab.Engine;

public sealed partial class TrainSim
{
    /// <summary>Only actual released native members whose movement owner is
    /// retired are destroyed request receivers. A derailment or changed/split
    /// manager alone does not destroy that physical car's cab/product owner.</summary>
    internal IReadOnlySet<string> DirectReleasedRequestCars83()
    {
        var released=_managerReleaseEvents.SelectMany(e=>e.Members).ToHashSet(StringComparer.Ordinal);
        var live=(NativeWorld?.Managers??[])
            .Where(m=>m.Clone is{}clone?IsSplitCloneActive(clone):!m.Train.Consumed)
            .SelectMany(m=>m.Members).ToHashSet();
        return Trains.SelectMany(t=>t.Vehicles).Concat(QuickDriveRetainedCloneTombstones.SelectMany(c=>c.Members))
            .Concat(NativeWorld?.MovementWorldOrder??[]).Distinct()
            .Where(car=>released.Contains(car.SourceKey)&&!live.Contains(car)&&car.SourceGeometry?.Motion.MotionBlockerWord>=1)
            .Select(car=>car.SourceKey).ToHashSet(StringComparer.Ordinal);
    }
}
