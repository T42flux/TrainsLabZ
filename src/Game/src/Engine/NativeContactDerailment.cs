namespace TrainzLab.Engine;

/// <summary>0x540074's overlap branch, before its candidate/separation result.
/// Both actual 0x53a714 receivers run in caller/candidate order, including when
/// the first receiver refuses its own world/track permission. No speed or
/// realism threshold belongs to this contact predicate.</summary>
public static class NativeContactDerailment
{
    public static void Apply(TrainSim world,TrainVehicle caller,TrainVehicle candidate,bool overlap)
    {
        if(!overlap)return;
        world.TryNativeDerailAdmission(caller,0);
        world.TryNativeDerailAdmission(candidate,0);
    }
}
