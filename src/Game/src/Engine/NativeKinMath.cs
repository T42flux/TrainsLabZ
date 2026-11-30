using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public readonly record struct NativeKinPose(Vector3 Translation,Quaternion Rotation);

/// <summary>Original KIN100 frame99b338 and parent conversion9919c0,
/// using the operation order of190ebc/13023c. These are native quaternion
/// storage coordinates, distinct from the renderer's row-vector basis.</summary>
public static class NativeKinMath
{
    public static NativeKinPose NormalizeV100(Vector3 translation,Quaternion source,float scale=1)
    {
        float x=-source.X,y=-source.Y,z=-source.Z,w=source.W;
        float square=y*y;square+=x*x;square+=z*z;square+=w*w;
        float length=MathF.Sqrt(square);
        return new(new(translation.X*scale,translation.Y*scale,translation.Z*scale),
            new(x/length,y/length,z/length,w/length));
    }

    public static Quaternion Multiply(Quaternion a,Quaternion b)
    {
        float x=a.Y*b.Z-a.Z*b.Y;x+=b.X*a.W;x+=a.X*b.W;
        float y=a.Z*b.X-b.Z*a.X;y+=b.Y*a.W;y+=a.Y*b.W;
        float z=b.Y*a.X-a.Y*b.X;z+=b.Z*a.W;z+=a.Z*b.W;
        float dot=a.Y*b.Y;dot+=a.X*b.X;dot+=a.Z*b.Z;
        return new(x,y,z,a.W*b.W-dot);
    }

    public static Vector3 Rotate(Quaternion q,Vector3 v)
    {
        float yy=q.Y+q.Y,zz=q.Z+q.Z,xx=q.X+q.X,x2=q.X*xx;
        float x=v.Y*(yy*q.X+q.W*q.Z*-2);
        x+=v.X*(1-(q.Y*yy+q.Z*zz));x+=v.Z*(zz*q.X+yy*q.W);
        float z=v.Y*(q.Y*zz+q.W*xx);
        z+=v.X*(zz*q.X+q.W*q.Y*-2);z+=v.Z*(1-(q.Y*yy+x2));
        float y=v.Y*(1-(q.Z*zz+x2));
        y+=v.X*(yy*q.X+zz*q.W);y+=v.Z*(q.Y*zz+q.W*q.X*-2);
        return new(x,y,z);
    }

    public static NativeKinPose ParentRelative(NativeKinPose child,NativeKinPose parent)
    {
        Quaternion inverse=new(-parent.Rotation.X,-parent.Rotation.Y,-parent.Rotation.Z,parent.Rotation.W);
        Vector3 delta=new(child.Translation.X-parent.Translation.X,
            child.Translation.Y-parent.Translation.Y,child.Translation.Z-parent.Translation.Z);
        return new(Rotate(inverse,delta),Multiply(inverse,child.Rotation));
    }

    /// <summary>Original98fd50 shortest-path interpolation. The source uses
    /// double libm acos/sin with explicit float conversion points; it does not
    /// normalize the result or clamp the dot product.</summary>
    public static Quaternion Interpolate(Quaternion a,Quaternion b,float amount)
    {
        float dot=b.Y*a.Y;dot+=a.X*b.X;dot+=b.Z*a.Z;dot+=b.W*a.W;
        if(dot<0){dot=-dot;b=new(-b.X,-b.Y,-b.Z,-b.W);}
        float before;
        if(1-dot<=1e-6f)before=1-amount;
        else
        {
            float angle=(float)Math.Acos((double)dot);
            float denominator=(float)Math.Sin((double)angle);
            before=(float)Math.Sin((double)angle*(1-(double)amount))/denominator;
            amount=(float)Math.Sin((double)(amount*angle))/denominator;
        }
        return new(amount*b.X+before*a.X,amount*b.Y+before*a.Y,
            amount*b.Z+before*a.Z,amount*b.W+before*a.W);
    }

    /// <summary>994124's unbound-channel/full-weight branch. Actual model
    /// rest binding, root masks, scale channels and target lifetime are separate.</summary>
    public static NativeKinPose Sample(NativeKinPose a,NativeKinPose b,float amount)
    {
        float before=1-amount;
        return new(new(a.Translation.X*before+b.Translation.X*amount,
            a.Translation.Y*before+b.Translation.Y*amount,
            a.Translation.Z*before+b.Translation.Z*amount),Interpolate(a.Rotation,b.Rotation,amount));
    }
}
