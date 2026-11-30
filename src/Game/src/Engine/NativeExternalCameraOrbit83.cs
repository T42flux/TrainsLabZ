using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>Desktop drag changes the retained train orbit directly. Rebuilding
/// the orbit from a separately updated render camera can feed a capture warp or
/// a train-follow heading back into the next input sample.</summary>
public static class NativeExternalCameraOrbit83
{
    public static Vector3 Drag(Vector3 offset,float dx,float dy,float sensitivity)
    {
        if(!float.IsFinite(dx)||!float.IsFinite(dy)||!float.IsFinite(sensitivity)||
            !float.IsFinite(offset.X)||!float.IsFinite(offset.Y)||!float.IsFinite(offset.Z))return offset;
        float radius=offset.Length;
        if(radius<.001f)return offset;
        Vector3 forward=-offset/radius;
        float yaw=MathF.Atan2(forward.Z,forward.X)+dx*sensitivity;
        float pitch=Math.Clamp(MathF.Asin(Math.Clamp(forward.Y,-1,1))-dy*sensitivity,-1.5f,-.01f);
        return -new Vector3(MathF.Cos(pitch)*MathF.Cos(yaw),MathF.Sin(pitch),
            MathF.Cos(pitch)*MathF.Sin(yaw))*radius;
    }
}
