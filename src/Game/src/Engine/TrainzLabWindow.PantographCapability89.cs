namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private TrainVehicle? _pantographReasonCar89;
    private string? _pantographReasonName89;
    private bool _pantographReasonKnown89,_pantographReasonAuthored89;
    private string _pantographReason89="No current original vehicle is selected.";
    private string PantographHudDisabledReason89()
    {
        var train=ActiveShellTrain();
        var car=SelectedNativeRouteCameraVehicle();
        if(car is null&&train is not null)
        {
            foreach(var candidate in train.Vehicles)
                if(candidate.SourceKey==train.Driver?.VehicleKey){car=candidate;break;}
            if(car is null&&train.Vehicles.Count>0)car=train.Vehicles[Math.Clamp(train.FrontVehicleIndex,0,train.Vehicles.Count-1)];
        }
        if(car is null)return "No current original vehicle is selected.";
        bool authored=false;
        bool known=_scene?.TryNativePantographCapability89(car,out authored)==true;
        if(!ReferenceEquals(_pantographReasonCar89,car)||_pantographReasonName89!=car.Name||_pantographReasonKnown89!=known||_pantographReasonAuthored89!=authored)
        {
            _pantographReasonCar89=car;_pantographReasonName89=car.Name;_pantographReasonKnown89=known;_pantographReasonAuthored89=authored;
            _pantographReason89=NativePantographCapability89.DisabledReason(car.Name,car.Spec.Traincar,known,authored);
        }
        return _pantographReason89;
    }
}
