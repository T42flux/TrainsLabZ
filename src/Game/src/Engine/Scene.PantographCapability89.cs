namespace TrainzLab.Engine;

public sealed partial class Scene
{
    private NativePantographCapability89? _pantographCapability89;
    public bool TryNativePantographCapability89(TrainVehicle car,out bool authored)
    {
        authored=false;
        // The actual world/model owns admission; never borrow another vehicle's resource.
        if(_vehicleAnimations is not {} catalogue||_vehicleAnimationWorld?.VehicleAnimation(car) is null)return false;
        if(_pantographCapability89 is null||_pantographCapability89.SourceSha256!=catalogue.MetadataSha256)
            _pantographCapability89=new(catalogue);
        return _pantographCapability89.TryGet(car.Spec.Traincar,out authored);
    }
}
