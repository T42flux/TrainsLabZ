namespace TrainzLab.Engine;

public sealed partial class TrainSim
{
    /// <summary>Read under the existing simulation/publication fence. Resolves ONLY
    /// current canonical identities; no nearest-track/name fallback or cached pose.</summary>
    public SessionNavigationLocation93? ResolveSessionNavigationTarget93(string key)
    {
        if (NativeWorld is not { } world || string.IsNullOrWhiteSpace(key)) return null;
        if (key.StartsWith("vehicle:", StringComparison.Ordinal))
        {
            string source = key[8..];
            TrainVehicle? selected;
            if (LiveVehicleContacts is { } contacts)
                selected = contacts.VehicleWithSourceKey(source);
            else
            {
                selected = null;
                foreach (var car in world.MovementWorldOrder)
                {
                    if (!string.Equals(car.SourceKey, source, StringComparison.Ordinal)) continue;
                    if (selected is not null) return null;
                    selected = car;
                }
            }
            if (selected is null || selected.SourceGeometry is null || AuthoredGeometry is null ||
                IsDeferredVehicle(selected) || ManagerOfCar(selected) is null) return null;
            return SessionNavigationCoordinates93.World(PositionOf(selected));
        }
        return SessionNavigationCoordinates93.ResolveMapTarget(key, MapObjectIdentities);
    }
}
