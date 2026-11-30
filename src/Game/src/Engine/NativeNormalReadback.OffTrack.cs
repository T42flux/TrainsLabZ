using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>Separate actor publication for off-track owners. Rail projection
/// and drawn-rail body/bogie fitting must not move a free rigid actor.</summary>
public interface INativeOffTrackActorSink
{
    Vector3 PublishNativeOffTrackActor(int consistIndex,int vehicleIndex,
        Vector3 position,Quaternion orientation,bool visible);
}

public sealed partial class NativeNormalReadback
{
    private Car UpdateOffTrackCar(Car car,NativeOffTrackState state,out bool advanced)
    {
        var point=new NativeSectorPoint(state.Sector,state.ActorPosition);
        Vector3 position=RenderPosition(point);
        advanced=car.Published&&car.NativePosition!=position;
        car.Changed=!car.Published||advanced;
        car.PreviousNativePosition=car.NativePosition;car.NativePosition=position;
        car.Body=new(new(point,0),state.ActorOrientation,0);
        car.Coordinate=car.Geometry.Coordinate;
        car.ProjectionError=0;car.AttitudeDeviationDegrees=0;
        // Retain the last application support coordinate for content identity
        // and endpoint UI consumers. It does not produce the actor transform.
        if(!car.PoseValid){car.Pose=car.Vehicle.Pose;car.PoseValid=true;}
        if(_sink is INativeOffTrackActorSink freeSink)
        {
            car.PublishedPosition=freeSink.PublishNativeOffTrackActor(car.Vehicle.SourceConsistIndex,
                car.Vehicle.SourceVehicleIndex,position,state.ActorOrientation,true);ActorsPublished++;
        }
        else if(_sink is not null)
            throw new InvalidOperationException("Native actor sink lacks off-track publication.");
        else car.PublishedPosition=position;
        car.Published=true;car.Publications++;return car;
    }
}
