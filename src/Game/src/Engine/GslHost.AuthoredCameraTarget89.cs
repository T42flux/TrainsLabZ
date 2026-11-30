namespace TrainzLab.Engine;

public sealed partial class GslHost
{
    public TrainVehicle? ResolveAuthoredCameraVehicle89(SourceCameraTarget89 target)
    {
        if(target.Kind!="vehicle"||target.ObjectType!="traincar")
            throw new InvalidDataException("Unsupported original Vehicle camera handler type: "+target.ObjectType);
        var world=NativeServiceWorld??throw new InvalidOperationException("Camera target lookup has no actual source world.");
        var native=world.NativeWorld??throw new InvalidOperationException("Camera target lookup has no actual native vehicle ledger.");
        var matches=native.MovementWorldOrder.Where(c=>DirectSessionObjectName83(c.SourceKey,c.Name)==target.Name).Distinct().ToArray();
        if(matches.Length>1)throw new InvalidDataException("Original camera Vehicle name is ambiguous: "+target.Name);
        return matches.SingleOrDefault();
    }

    public GslRouteObject? ResolveAuthoredCameraJunction89(SourceCameraTarget89 target)
    {
        if(target.Kind!="junction"||target.ObjectType!="junction")
            throw new InvalidDataException("Unsupported original Junction camera handler type: "+target.ObjectType);
        if(NativeServiceWorld is null)throw new InvalidOperationException("Junction camera lookup has no actual source world.");
        var matches=RouteObjects.Where(o=>o.Kind=="junction_lever"&&DirectSessionObjectName83(o.VmKey,o.MapName)==target.Name).ToArray();
        if(matches.Length>1)throw new InvalidDataException("Original camera Junction name is ambiguous: "+target.Name);
        return matches.SingleOrDefault();
    }

    public string AuthoredCameraVehicleName89(TrainVehicle vehicle)
        =>DirectSessionObjectName83(vehicle.SourceKey,vehicle.Name);
    public string AuthoredCameraJunctionName89(GslRouteObject junction)
        =>DirectSessionObjectName83(junction.VmKey,junction.MapName);
}
