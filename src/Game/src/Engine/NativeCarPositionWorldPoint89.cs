using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>Original13f4cc/8645d8 point arithmetic, then56646c native+2m.
/// Inputs are the CURRENT car's native source endpoint spatials, never adjacent
/// rendered centres. Source ratio/sector/raw-flag behavior is not normalized.</summary>
public static class NativeCarPositionWorldPoint89
{
    public static NativeVehicleTrackPoint OnTrack(NativeVehicleTrackPoint front,NativeVehicleTrackPoint rear,float offset,float span)
    {
        float ratio=offset/span;
        int east=unchecked((short)rear.Coordinates.Sector)-unchecked((short)front.Coordinates.Sector);
        int north=unchecked((short)(rear.Coordinates.Sector>>16))-unchecked((short)(front.Coordinates.Sector>>16));
        Vector3 a=front.Coordinates.Position,b=rear.Coordinates.Position;
        float sectorX=east*720f,sectorY=north*720f;
        float x=b.X+sectorX,y=b.Y+sectorY,z=b.Z+0f;
        x-=a.X;y-=a.Y;z-=a.Z;
        x*=ratio;y*=ratio;z*=ratio;
        x=a.X+x;y=a.Y+y;z=a.Z+z;
        return new(new(front.Coordinates.Sector,new Vector3(x,y,z)),0);
    }

    public static NativeVehicleTrackPoint CameraTarget(NativeVehicleTrackPoint worldPoint)
    {
        Vector3 p=worldPoint.Coordinates.Position;p.Z=p.Z+2f;
        return new(new(worldPoint.Coordinates.Sector,p),worldPoint.RawFlag);
    }

    public static Vector3 RenderTarget(NativeVehicleTrackPoint worldPoint)
        =>NativeNormalReadback.RenderPosition(CameraTarget(worldPoint).Coordinates);
}
