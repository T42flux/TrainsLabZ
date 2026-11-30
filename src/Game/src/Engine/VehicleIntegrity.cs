namespace TrainzLab.Engine;

public sealed partial class TrainSim
{
    // The current local engine has no network permission owner. Absence is
    // permitted by native 0x1419c0. A service may explicitly provide restriction;
    // AI/manual ownership is not a substitute for native client authorisation.
    public Func<TrainVehicle,(bool Active,bool Authorised)> VehiclePermission { get; set; }
        = _ => (false,false);

    public bool ApplyVehicleCommand(GslHost.VehicleCommand command)
    {
        if(command.Method is "SetCouplingMask" or "SetDecouplingMask")
        {
            if(command.IntegerValue is not int mask||!TryCurrentNativeCouplerVehicle119(command.Key,out var car,out _))return false;
            return SetNativeVehicleCouplerMask119(car,mask,command.Method=="SetDecouplingMask");
        }
        if(command.Method is "Train.SetCouplingMask" or "Train.SetDecouplingMask" or "Train.ShowInConsistMenu")
        {
            const string prefix="native-train:";
            if(command.IntegerValue is not int value||!command.Key.StartsWith(prefix,StringComparison.Ordinal)||
                !uint.TryParse(command.Key[prefix.Length..],out uint identity))return false;
            if(command.Method=="Train.ShowInConsistMenu"){ShowNativeTrainInConsistMenu119(identity,value!=0);return true;}
            return SetNativeTrainCouplerMask119(identity,value,command.Method=="Train.SetDecouplingMask");
        }
        var matches=Trains.Where(t=>!t.Consumed).SelectMany(t=>t.Vehicles)
            .Where(v=>v.SourceKey==command.Key).ToArray();
        if(matches.Length!=1) return false;
        var vehicle=matches[0];
        // These three original wrappers directly write the receiver's fields;
        // they have no brake-repair client permission gate.
        if(command.Method is "SetPitchBasedOnTrack" or "SetPitchBasedOnSpeed" or "SetRollBasedOnTrack" or "SetCabinSwayAmount")
            return float.IsFinite(command.Value) && vehicle.BodyInputs.Apply(command.Method,command.Value);
        if(command.Method is "SetWheelslipMomentumMultiplier" or "SetTractionMultiplier" or "SetSandingTractionMultiplier" or "SetWheelslipTractionMultiplier" or "SetMaximumTractiveEffort")
            return TrySetNativeVehicleTraction(vehicle,command.Method,command.Value);
        var permission=VehiclePermission(vehicle);
        if(permission.Active&&!permission.Authorised) return false;
        var state=vehicle.Dynamics??=new VehiclePhysicsState {Spec=vehicle.Spec};
        var air=state.Air??=new PneumaticBrake(vehicle.Spec.Engine);
        switch(command.Method)
        {
            case "SetHighBeams":
                vehicle.Highbeam=command.Value!=0f;
                return true;
            case "SetIsDitchFlashing":
                vehicle.DitchFlashing=command.Value!=0f;
                return true;
            case "SetBrakePipeEfficiency":
                return air.TrySetPipeIntegrity(command.Value,permission.Active,permission.Authorised);
            case "RepairCoupler":
                state.CouplerCapabilities|=command.Front?1:2;
                air.OnCouplerRepair();
                return true;
            case "SetCouplerBreakageEnabled":
                // Native 0x522dcc (the VM/Soup setter) writes vehicle+0xb5d. The value is a
                // binary32 payload; any nonzero value enables the breakage branch.
                vehicle.ModeGate.Receiver(command.Value!=0f?(byte)1:(byte)0);
                return true;
            default:return false;
        }
    }
}
