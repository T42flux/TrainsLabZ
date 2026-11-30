namespace TrainzLab.Engine;

public sealed partial class TrainSim
{
    public NativeVehicleTractionState? TractionControl(TrainVehicle car)
        =>_controlOwners.TryGetValue(car,out var control)?control.Traction:null;
    private NativeVehicleTractionState BindNativeTractionOwner(TrainVehicle car,NativeVehicleControlOwner control,float maximum)
    {
        var owner=control.Traction;
        if(owner is null)
        {
            owner=new(maximum);
            // Older saves carried these aliases inside Steam/Motor snapshots.
            // Seed them before installing the new additive pending snapshot.
            if(control.Steam is {} oldSteam)
            {owner.Normal=oldSteam.ContactNormal;owner.Sanded=oldSteam.ContactSanded;owner.Slip=oldSteam.SlipFriction;owner.Momentum=oldSteam.SlipRecovery;}
            else if(control.Motor is {} oldMotor){owner.Sanded=oldMotor.ContactSanded;owner.Slip=oldMotor.SlipFactor;}
            control.Traction=owner;
        }
        else if(BitConverter.SingleToUInt32Bits(owner.DefaultMaximum)!=BitConverter.SingleToUInt32Bits(maximum))
            throw new InvalidDataException("Source traction specification changed for "+car.SourceKey);
        if(control.Steam is {} steam)steam.Traction=owner;
        if(control.Motor is {} motor)motor.Traction=owner;
        return owner;
    }
    public bool TrySetNativeVehicleTraction(TrainVehicle car,string method,float value)
        =>SetNativeVehicleTraction(car,method,value)==NativeVehicleTractionState.SetResult.Applied;
    public NativeVehicleTractionState.SetResult SetNativeVehicleTraction(TrainVehicle car,string method,float value)
    {
        if(NativeWorld is null||TractionControl(car)is not {} owner)return NativeVehicleTractionState.SetResult.MissingOwner;
        var permission=VehiclePermission(car);
        return owner.Set(method,value,permission.Active,permission.Authorised);
    }
}
