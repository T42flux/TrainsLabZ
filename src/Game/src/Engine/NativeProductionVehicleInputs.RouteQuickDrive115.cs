using TrainzLab.Assets;

namespace TrainzLab.Engine;

public sealed partial class NativeProductionVehicleInputs
{
    public static NativeProductionVehicleInputs RouteOnlyBase115(TrainSim world,SceneAssets assets)
    {
        (assets.RouteQuickDrive115??throw new InvalidDataException("No route-only admission identity.")).Validate(assets);
        if(assets.AuthoredSession is not null||assets.Consists.Count!=0||assets.NativeVehicleInitialInputs is not null||
            world.Trains.SelectMany(t=>t.Vehicles).Any(c=>c.AuthoredSeed is not null||!world.ValidateQuickDriveVehicleOrigin(c)))
            throw new InvalidDataException("Route-only admission contains foreign authored vehicles.");
        return new NativeProductionVehicleInputs([],new());
    }
}

public sealed partial class TrainSim
{
    internal NativeRouteQuickDriveIdentity115? RouteQuickDriveDomain115 {get;private set;}
    internal void BindRouteQuickDriveDomain115(SceneAssets assets)
    {
        var identity=assets.RouteQuickDrive115??throw new InvalidDataException("No route-only world identity.");
        identity.Validate(assets);
        if(assets.Consists.Count!=0&&!assets.HasVerifiedRouteOnlyPopulation98||
            assets.AuthoredSession is not null||assets.NativeVehicleInitialInputs is not null||
            RouteQuickDriveDomain115 is not null&&RouteQuickDriveDomain115!=identity)
            throw new InvalidDataException("Contradictory route-only world domain.");
        RouteQuickDriveDomain115=identity;
    }
}
