using OpenTK.Mathematics;

namespace TrainzLab.Engine;

internal static class MapRoamPlacement93
{
    internal readonly record struct Placement(Vector3 Pivot,Vector3 Eye,float Yaw,float Pitch,bool GroundKnown);

    internal static Placement? Create(Vector2 location,float? ground,float fallbackHeight,
        float yaw,float pitch,float distance,Func<float,float,float?>? eyeGround=null)
    {
        if(!float.IsFinite(location.X)||!float.IsFinite(location.Y))return null;
        bool known=ground is{} g&&float.IsFinite(g);
        float height=known?ground!.Value:float.IsFinite(fallbackHeight)?fallbackHeight:0;
        yaw=float.IsFinite(yaw)?yaw:0;
        pitch=float.IsFinite(pitch)?Math.Clamp(pitch,-MathF.PI*.5f,-.15f):-.6f;
        distance=float.IsFinite(distance)?Math.Clamp(distance,NativeRoamingCamera.MinimumDollyDistance,
            NativeRoamingCamera.NormalMaximumDollyDistance):40f;
        Vector3 pivot=new(location.X,height,location.Y);
        Vector3 forward=new(MathF.Cos(pitch)*MathF.Cos(yaw),MathF.Sin(pitch),MathF.Cos(pitch)*MathF.Sin(yaw));
        Vector3 eye=pivot-forward*distance;
        if(eyeGround?.Invoke(eye.X,eye.Z)is{} floor&&float.IsFinite(floor))eye.Y=MathF.Max(eye.Y,floor+1.8f);
        if(!float.IsFinite(eye.X)||!float.IsFinite(eye.Y)||!float.IsFinite(eye.Z))return null;
        return new(pivot,eye,yaw,pitch,known);
    }
}
