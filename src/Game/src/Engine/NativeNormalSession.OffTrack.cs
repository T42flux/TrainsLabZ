using OpenTK.Mathematics;
using TrainzLab.Assets;

namespace TrainzLab.Engine;

public sealed partial class NativeNormalSession
{
    private static void BindOffTrackOwners(TrainSim world,SceneAssets assets,NativeSessionRandom random)
    {
        var profiles=new NativeTrainCarShapeSpecification(assets.AssetsDir);
        var terrain=new NativeOffTrackTerrain(assets.AuthoredTerrain
            ??throw new InvalidDataException("Off-track terrain owner is unavailable."));
        world.BindNativeOffTrack(new NativeOffTrackServices(terrain,random.Range),car=>
        {
            profiles.TryGetForTraincar(car.Spec.Traincar, out var profile);
            profile ??= assets.PreparedVehicles98.FirstOrDefault(vehicle => vehicle.Template.Kuid == car.Spec.Traincar)?.Shape;
            if (profile is null)
                throw new NotSupportedException("Original loaded TrainCarSpec bounds are unavailable for "+car.Spec.Traincar);
            var geometry=car.SourceGeometry??throw new InvalidDataException("Off-track car has no source owner.");
            var body=geometry.Body??world.AuthoredGeometry!.Geometry.EnsureBody(geometry);
            static Vector3 Loaded(System.Numerics.Vector3 value)=>new(value.X,value.Y,value.Z);
            static Vector3 Unwrap(NativeSectorPoint point)=>new(
                point.Position.X+(short)point.Sector*720f,
                point.Position.Y+(short)(point.Sector>>16)*720f,point.Position.Z);
            var actor=Unwrap(body.Centre.Coordinates);
            var retained=Unwrap(geometry.Points.CapturePoints()[(int)NativeVehiclePoint.Centre].Coordinates);
            return NativeOffTrackShape.FromSpecification(Loaded(profile.LoadedMinimum),
                Loaded(profile.LoadedMaximum),Loaded(profile.LoadedCentre))
                .CreateState(0,actor,body.Orientation,retained);
        });
    }
}
