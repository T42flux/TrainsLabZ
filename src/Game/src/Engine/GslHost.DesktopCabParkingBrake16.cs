namespace TrainzLab.Engine;

public sealed partial class GslHost
{
    private bool ApplyDesktopCabParkingBrake16(TrainVehicle car,CabControlRuntime cabin,
        CabControlRuntime.Control control,float value)
    {
        if(!DesktopCabInteraction16.IsParkingBrake(cabin.Source.Kuid,control.Source))return false;
        var world=NativeServiceWorld??throw new InvalidOperationException("Parking brake has no current world.");
        world.ApplyDesktopCabParkingBrake16(car,DesktopCabInteraction16.ParkingBrakeRequest(control,value));
        return true;
    }

    private void ReadDesktopCabParkingBrake16(TrainVehicle car,CabControlRuntime cabin)
    {
        if(!cabin.Controls.TryGetValue("parking_brake",out var control)||
            !DesktopCabInteraction16.IsParkingBrake(cabin.Source.Kuid,control.Source))return;
        if(NativeServiceWorld?.CabParkingBrakeApplied16(car) is bool applied)
            control.SetValue(applied?control.Maximum:control.Minimum);
    }
}
