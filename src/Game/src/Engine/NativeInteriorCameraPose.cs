using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>Original oCameraInterior0x55aeb4 default-camera branch. The
/// attachment world position and vehicle/interior attitudes are actual owning
/// inputs; no body-height or front-offset estimate belongs to this operation.</summary>
public readonly record struct NativeInteriorCameraPose(Vector3 Position,Quaternion Orientation,float LookPitch)
{
    /// <summary>Original Vehicle0x51d470, used by camera target0x555a20.
    /// P2 belongs to the shared live sway oscillator; magnitude/lateral are
    /// the native FirstPost publications, not newly sampled random values.</summary>
    public static float CabinRoll(float swayP2,float publishedMagnitude,float lateral)
    {
        float value=swayP2-.5f;
        value*=publishedMagnitude;
        value*=BitConverter.UInt32BitsToSingle(0x38d1b717);
        float limit=BitConverter.UInt32BitsToSingle(0x3d4ccccd);
        if(value>limit)value=limit;
        else if(value< -limit)value= -limit;
        return value+lateral;
    }
    public static NativeInteriorCameraPose Sample(Vector3 attachmentWorld,
        Quaternion bodyOrientation,Quaternion interiorAdjustment,Vector3 eyeNative,
        float cameraYaw,float cameraPitch,float lookYaw=0,float lookPitch=0)
    {
        Quaternion frame=NativeBodyOrientation.Multiply(bodyOrientation,interiorAdjustment);
        Vector3 offset=NativeActorFrameRotation.Rotate(frame,eyeNative);
        Vector3 position=new(attachmentWorld.X+offset.X,attachmentWorld.Y+offset.Y,attachmentWorld.Z+offset.Z);
        float halfPi=BitConverter.UInt32BitsToSingle(0x3fc90fdb);
        float sum=lookPitch+cameraPitch;
        if(sum>halfPi){lookPitch=halfPi-cameraPitch;sum=lookPitch+cameraPitch;}
        if(sum< -halfPi)lookPitch= -halfPi-cameraPitch;
        float x=lookPitch+BitConverter.UInt32BitsToSingle(0x4096cbe4);
        x+=cameraPitch;
        float z=lookYaw+cameraYaw;
        Quaternion local=NativeBodyEuler.FromAngles(new(x,halfPi+halfPi,z),NativeBodyTrig.Sin,NativeBodyTrig.Cos);
        return new(position,NativeBodyOrientation.Multiply(frame,local),lookPitch);
    }
    public Vector3 ForwardRender=>NativeVehicleRenderPlacement.ToRender(NativeActorFrameRotation.Rotate(Orientation,-Vector3.UnitZ));
    public Vector3 UpRender=>NativeVehicleRenderPlacement.ToRender(NativeActorFrameRotation.Rotate(Orientation,Vector3.UnitY));
}
