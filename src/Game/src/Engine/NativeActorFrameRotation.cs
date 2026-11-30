using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>0x9f4d80 quaternion-frame publication, with original inverse and
/// vector rotation (0x130310/0x13023c). No quaternion renormalization is added.</summary>
public static class NativeActorFrameRotation
{
    public static Quaternion Inverse(Quaternion q)
    {
        float norm=q.Y*q.Y;norm+=q.X*q.X;norm+=q.Z*q.Z;norm+=q.W*q.W;
        return new(-q.X/norm,-q.Y/norm,-q.Z/norm,q.W/norm);
    }

    public static Vector3 Rotate(Quaternion q, Vector3 v)
    {
        float z2=q.Z+q.Z,y2=q.Y+q.Y,x2=q.X+q.X;
        float yz=q.Y*z2,xy=y2*q.X,zx=z2*q.X;
        float xx=q.X*x2,yy=q.Y*y2,zz=q.Z*z2;
        float a=xy+q.W*(q.Z*-2f),b=yz+q.W*x2,c=zx+q.W*(q.Y*-2f);
        float d=xy+z2*q.W,e=zx+y2*q.W,f=yz+q.W*(q.X*-2f);
        float x=v.Y*a;x+=v.X*(1f-(yy+zz));x+=v.Z*e;
        float y=v.Y*(1f-(zz+xx));y+=v.X*d;y+=v.Z*f;
        float z=v.Y*b;z+=v.X*c;z+=v.Z*(1f-(yy+xx));
        return new(x,y,z);
    }

    public static void Publish(NativeActorFrameState frame, Vector3 origin,
        Quaternion previous, Quaternion current, Action<NativeActorFrameState,uint> notifyDirty)
    {
        if((frame.Flags&2)==0)
        {
            frame.Position=Rotate(Inverse(previous),frame.Position-origin);
            frame.Position=Rotate(current,frame.Position)+origin;
        }
        foreach(var child in frame.Children)child.Flags|=0xf;
        frame.Flags|=0x29;
        notifyDirty(frame,0x39);
    }
}
