using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private Train? _driverTrainPick;
    private string? _driverTrainPickVehicleKey;
    private string? _driverTrainPickedVehicleKey;
    private Vector2 _driverTrainPickPress;

    // Pick the drawn vehicle, then resolve its CURRENT owner. Source consist
    // indices alone are wrong after splitting or coupling trains.
    private bool TryPickDriverTrain(Vector2 pixel,out Train? picked)
    {
        picked=null;
        _driverTrainPickedVehicleKey=null;
        if(_scene is null || _sim is null || _camera is null ||
            _shellState is not (ShellStateKind.Driver or ShellStateKind.Paused))return false;
        float w=Math.Max(1,ClientSize.X),h=Math.Max(1,ClientSize.Y);
        float tan=MathF.Tan(MathHelper.DegreesToRadians(_camera.EffectiveFovDegrees)*.5f);
        Vector3 up=Vector3.Normalize(Vector3.Cross(_camera.Right,_camera.Forward));
        Vector3 ray=Vector3.Normalize(_camera.Forward+_camera.Right*((pixel.X/w*2-1)*tan*w/h)+up*((1-pixel.Y/h*2)*tan));
        float nearest=float.PositiveInfinity;
        if(TryPickCompassGround(pixel,out Vector3 ground))nearest=(ground-_camera.Position).Length+.15f;
        foreach(Train train in _sim.Trains)
        {
            if(train.Consumed)continue;
            foreach(TrainVehicle car in train.Vehicles)
            {
                if(car.SourceConsistIndex<0 || car.SourceConsistIndex>=_scene.Consists.Count)continue;
                var consist=_scene.Consists[car.SourceConsistIndex];
                if(consist.Hidden || car.SourceVehicleIndex<0 || car.SourceVehicleIndex>=consist.VehiclePartStarts.Length)continue;
                int start=consist.VehiclePartStarts[car.SourceVehicleIndex],count=consist.VehiclePartCounts[car.SourceVehicleIndex];
                for(int part=start;part<start+count;part++)
                {
                    var draw=consist.Parts[part];if(draw.Hidden)continue;
                    Matrix4 inverse=Matrix4.Invert(draw.Model);
                    Vector3 origin=Vector4.TransformRow(new Vector4(_camera.Position,1),inverse).Xyz;
                    Vector3 direction=Vector4.TransformRow(new Vector4(ray,0),inverse).Xyz;
                    if(RayVehicleBox(origin,direction,draw.LocalMin,draw.LocalMax,out float distance) && distance<nearest)
                    {nearest=distance;picked=train;_driverTrainPickedVehicleKey=car.SourceKey;}
                }
            }
        }
        return picked is not null;
    }

    private static bool RayVehicleBox(Vector3 origin,Vector3 direction,Vector3 min,Vector3 max,out float distance)
    {
        float near=0,far=float.PositiveInfinity;
        for(int axis=0;axis<3;axis++)
        {
            float d=direction[axis],o=origin[axis];
            if(MathF.Abs(d)<1e-8f){if(o<min[axis]||o>max[axis]){distance=0;return false;}continue;}
            float a=(min[axis]-o)/d,b=(max[axis]-o)/d;
            if(a>b)(a,b)=(b,a);
            near=MathF.Max(near,a);far=MathF.Min(far,b);
            if(near>far){distance=0;return false;}
        }
        distance=near;return far>=0;
    }
}
