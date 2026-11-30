namespace TrainzLab.Engine;

public sealed partial class TrainSim
{
    internal uint NativeBogieEffectSector(TrainVehicle car)
        =>NativeSparkSystem.RigidOwnerSector(_nativeRigidHistory.GetValueOrDefault(car));
    private Action<TrainVehicle>? _nativeBogieRetirement;
    internal void BindNativeBogieRetirement(Action<TrainVehicle> retire)
    {
        if(_nativeBogieRetirement is not null)throw new InvalidOperationException("Native bogie destructor owner is already bound.");
        _nativeBogieRetirement=retire??throw new ArgumentNullException(nameof(retire));
    }
}
