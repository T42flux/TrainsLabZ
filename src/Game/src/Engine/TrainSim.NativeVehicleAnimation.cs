using TrainzLab.Assets;

namespace TrainzLab.Engine;

public sealed partial class TrainSim
{
    private VehicleAnimationCatalogue? _vehicleAnimationCatalogue;
    private NativeVehicleVisibilityCatalogue? _vehicleVisibilityCatalogue;
    private readonly Dictionary<TrainVehicle,NativeVehicleAnimationModel> _vehicleAnimations=[];
    public IReadOnlyDictionary<TrainVehicle,NativeVehicleAnimationModel> NativeVehicleAnimations=>_vehicleAnimations;

    /// <summary>Immutable CPU resources may be bound before cold restoration;
    /// this never marks a model ready or touches GL/audio.</summary>
    public void ConfigureVehicleAnimations(VehicleAnimationCatalogue? catalogue)=>ConfigureVehicleAnimations(catalogue,null);
    public void ConfigureVehicleAnimations(VehicleAnimationCatalogue? catalogue,NativeVehicleVisibilityCatalogue? visibility)
    {
        if(catalogue is null)return;
        if(_vehicleAnimationCatalogue is {} prior&&(prior.MetadataSha256!=catalogue.MetadataSha256||
            prior.MeshSlots.MetadataSha256!=catalogue.MeshSlots.MetadataSha256))
            throw new InvalidDataException("Cannot replace a live world's original animation catalogue.");
        _vehicleAnimationCatalogue??=catalogue;
        if(_vehicleVisibilityCatalogue is {} before&&visibility is {} after&&before.MetadataSha256!=after.MetadataSha256)
            throw new InvalidDataException("Cannot replace a live world's original visibility catalogue.");
        _vehicleVisibilityCatalogue??=visibility;
        foreach(var car in _controlOwners.Keys)EnsureNativeVehicleAnimation(car);
        if(_vehicleVisibilityCatalogue is not null)
            foreach(var model in _vehicleAnimations.Values)model.ConfigureVisibility(_vehicleVisibilityCatalogue);
    }
    private void EnsureNativeVehicleAnimation(TrainVehicle car)
    {
        if(_vehicleAnimations.ContainsKey(car)||_vehicleAnimationCatalogue is not {} catalogue||
            catalogue.Find(car.Spec.Traincar) is not {} definition)return;
        catalogue.BindOriginalParts(definition,car.SourceParts);
        var model = new NativeVehicleAnimationModel(catalogue, definition, _vehicleVisibilityCatalogue, car.SourceParts);
        model.BindProducts(car.Dynamics?.Products);
        _vehicleAnimations.Add(car,model);var control=_controlOwners[car];control.AnimationModel=model;BindPantographMasks98(car);
        // No source-ready flag write: NativeMeshActivation owns the model flag
        // only when the actual Scene commits every required GPU resource.
        var list=_bogeyLists[car];list.Items.Clear();
        foreach(var b in definition.Bogies)
        {
            var owner=model.Bogies[b.Ordinal];
            list.Items.Add(new(){Name=definition.Parts[b.Parts[0]].Name,Ordinal=b.Ordinal,
                PartNames=b.Parts.Select(i=>definition.Parts[i].Name).ToArray(),
                Animation=owner.Animation,SteamChuff=b.DirectDrive,
                AnimationDistance=owner.SignedAnimationDistance});
        }
    }
    private NativeVehicleSecondaryControl.Body? NativeSecondaryBody(TrainVehicle car)
    {
        if(!_motionSamples.TryGetValue(car,out var body))return null;
        var owner=_controlOwners[car];double additional=0;
        // Original89a338 seeds+48=0; the DCC phases retain it. In physical
        // mode2 original89c740 writes the actual unapplied wheel impulse.
        if(owner.SharedControls?.Mode==2)
            additional=owner.Steam?.Realistic.UnappliedImpulse??owner.Motor?.Physics.UnappliedImpulse??0;
        return new(body.MomentumKgMps,additional);
    }
    public NativeVehicleAnimationModel? VehicleAnimation(TrainVehicle car)=>_vehicleAnimations.GetValueOrDefault(car);
}
