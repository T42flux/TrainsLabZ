namespace TrainzLab.Engine;

/// <summary>Authored script-operated red tail coronas have their own end policy.
/// Show only at an exposed trailing physical end; never throw a headlamp beam.</summary>
internal static class VehicleTailLampPolicy930
{
    internal static int ActiveEnd(bool power,byte orientation,bool frontReference,bool rearReference)
        =>!power?0:orientation==0?(rearReference?0:2):(frontReference?0:1);
}
