namespace TrainzLab.Engine;

public sealed partial class GslHost
{
    private TrainSim? inProcessRetirementWorld83;
    private int inProcessRetirementGeneration83=-1,inProcessRetirementReleases83=-1;

    private void RetireInProcessVehicleOwners83()
    {
        var world=NativeServiceWorld??throw new InvalidOperationException("No physical retirement owner is bound.");
        if(ReferenceEquals(inProcessRetirementWorld83,world)&&inProcessRetirementGeneration83==world.MembershipGeneration&&
           inProcessRetirementReleases83==world.ManagerReleases)return;
        var retired=world.DirectReleasedRequestCars83();
        foreach(string key in retired)
        {
            inProcessProductFilters83.Remove(key);
            inProcessCabScripts83.Remove(key);
            inProcessCabAnimations83.Remove(key);
        }
        // Cache only this derived native-release observation. Native membership,
        // tombstones, identities and delayed source messages remain untouched.
        inProcessRetirementWorld83=world;inProcessRetirementGeneration83=world.MembershipGeneration;
        inProcessRetirementReleases83=world.ManagerReleases;
    }
}
