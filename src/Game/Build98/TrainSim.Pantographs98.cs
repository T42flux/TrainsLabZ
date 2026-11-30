namespace TrainzLab.Engine;

/// <summary>Build 98: binds the decoded +0xbc0/+0xbc4 specification-mask owners only for cars whose animation model has
/// pantograph slots (NativeVehicleAnimationModel.Pantograph98.cs). Every other car keeps the captured absent owners.</summary>
public sealed partial class TrainSim
{
    private readonly Dictionary<TrainVehicle, NativeVehicleSpecificationMaskOwners> _pantographMasks98 = [];

    private void RegisterPantographMasks98(TrainVehicle car, NativeVehicleSpecificationMaskOwners masks)
    {
        _pantographMasks98[car] = masks;
        BindPantographMasks98(car);
    }

    private void BindPantographMasks98(TrainVehicle car)
    {
        if (!_pantographMasks98.TryGetValue(car, out var masks) ||
            !_vehicleAnimations.TryGetValue(car, out var model) || !model.HasPantographs98) return;
        NativeVehicleAnimationModel.MarkPantographTraincar98(car.Spec.Traincar);
        masks.SetFirst((_, value) => model.SetPantograph98(0, value != 0));
        masks.SetSecond((_, value) => model.SetPantograph98(1, value != 0));
    }
}
