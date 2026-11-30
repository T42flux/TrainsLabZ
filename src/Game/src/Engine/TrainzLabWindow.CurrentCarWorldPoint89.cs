using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private Vector3 CurrentCarWorldCameraPoint89(TrainVehicle current,float offset,float span)
    {
        var world=_sim??throw new InvalidOperationException("Current CarPosition has no source world.");
        NativeVehicleTrackPoint point;
        // Original Vehicle virtual+164=51e670 reads DERAIL+9b0. It is not
        // camera mode, orientation, nearest car, or a source rail-centre choice.
        if(world.DerailState(current).Read())
        {
            if(!world.TryGetNativeOffTrack(current,out var actor))
                throw new InvalidDataException("Derailed camera car has no admitted native actor spatial owner.");
            // The actual off-track actor publication uses this owner, not its
            // retained track centre: NativeNormalReadback.OffTrack17..22 and
            // TrainSim.NativeOffTrack85..87 publish Sector/ActorPosition,raw0.
            point=new(new(actor.Sector,actor.ActorPosition),0);
        }
        else
        {
            var source=current.SourceGeometry??throw new InvalidDataException("Current camera car has no original source geometry.");
            var geometry=world.AuthoredGeometry?.Geometry??throw new InvalidOperationException("Camera endpoint producer has no source route.");
            // Original53b4e4/53c6c8 producers: +FrontCoupler / -RearCoupler,
            // retaining native sectors/local floats and raw projected flags.
            var front=geometry.Point(source,NativeVehiclePoint.FrontCoupler);
            var rear=geometry.Point(source,NativeVehiclePoint.RearCoupler);
            point=NativeCarPositionWorldPoint89.OnTrack(front,rear,offset,span);
        }
        return NativeCarPositionWorldPoint89.RenderTarget(point);
    }
}
