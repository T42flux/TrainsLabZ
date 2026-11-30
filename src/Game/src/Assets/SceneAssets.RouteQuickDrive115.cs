using TrainzLab.Engine;

namespace TrainzLab.Assets;

public sealed partial class SceneAssets
{
    public NativeRouteQuickDriveIdentity115? RouteQuickDrive115 {get;private set;}
    internal void BindRouteQuickDrive115(IReadOnlyList<ConsistInfo> modelEvidence)
    {
        if(AuthoredSession is not null||Consists.Count!=0||NativeVehicleInitialInputs is not null)
            throw new InvalidDataException("A route-only world cannot carry an authored profile population.");
        // Exported parts remain immutable catalogue/template evidence. They are
        // not scene actors, native managers, authored seeds or initial car inputs.
        _exportedConsists=modelEvidence;
        RouteQuickDrive115=NativeRouteQuickDriveIdentity115.Create(this);
    }
}
