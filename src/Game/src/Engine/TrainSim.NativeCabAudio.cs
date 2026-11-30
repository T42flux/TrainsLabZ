namespace TrainzLab.Engine;

public sealed partial class TrainSim
{
    /// <summary>Original5e4de8 parent policy, using5658c8(manager,1).
    /// A missing script wrapper is not replaced with DriverAssignment!=null.</summary>
    public bool NativeCabSoundsEligible(TrainVehicle car)
    {
        if(!CabEngineOwners(car,out _,out var manager,out var owner))return true;
        bool manual=manager.ControlType==1||(manager.ControlType==3&&manager.ForceEnabled==0);
        return DriverOwnerFor(owner).IsLive()&&manual&&manager.Mode==2;
    }
}
