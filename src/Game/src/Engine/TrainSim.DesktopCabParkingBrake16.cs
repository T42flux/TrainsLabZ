namespace TrainzLab.Engine;

public sealed partial class TrainSim
{
    /// <summary>Desktop parking-lever readback from the real per-car native stop/
    /// handbrake receiver, not a wheel pose or application-only physics flag.</summary>
    public bool? CabParkingBrakeApplied16(TrainVehicle car)
        =>NativeWorld is{}world&&world.MovementWorldOrder.Contains(car)&&
          _vehicleRecords.TryGetValue(car,out var record)?record.GuardFlag()!=0:null;

    internal void ApplyDesktopCabParkingBrake16(TrainVehicle car,bool requested)
    {
        if(NativeWorld is not{}world||!world.MovementWorldOrder.Contains(car)||!_vehicleRecords.ContainsKey(car))
            throw new InvalidOperationException("Parking brake has no live physical receiver.");
        uint identity=NativeManagerIdentityOf(car);
        var manager=ResolveNativePriorityManager(identity);var state=manager.ManagerGraph.State;
        if(!manager.Members.Contains(car)||!NativeTrainControl.AllowsUserControl((int)state.ControlType,
            DriverOwnerFor(manager.Key).IsLive(),state.ForceEnabled==1))
            throw new InvalidOperationException("Current native manager does not permit parking-brake input.");
        if(requested&&NativeMovementStopReceiver.Request(state.Demand,state.SignedSpeed,1)==0)
            throw new InvalidOperationException("Release power and stop before applying the parking brake.");
        // Intentional desktop binding to the existing CURRENT manager's real
        // Train.SetHandBrake path, including split clones and native member writes.
        DirectDriverHandBrake83(identity,requested);
        if(CabParkingBrakeApplied16(car)!=requested)
            throw new InvalidOperationException("The native parking/handbrake receiver did not commit the request.");
    }
}
