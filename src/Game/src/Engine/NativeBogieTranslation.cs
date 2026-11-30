using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>Nonzero Bogey translation mode in 0x54e4cc. Both positions must
/// already be in the owner's common sector frame. The body sample supplied by
/// the original is lowered by binary32 0.1 m; source/actor binding owns that
/// sampling, rather than silently adding it to an application's rail support.</summary>
public static class NativeBogieTranslation
{
    // 0x3072b4 is a transposed quaternion matrix, not an inverse quaternion.
    // In particular, it must not normalize or divide a non-unit quaternion.
    public static Vector3 ToParent(Quaternion q, Vector3 v)
    {
        float z2=q.Z+q.Z,y2=q.Y+q.Y,x2=q.X+q.X;
        float yz=q.Y*z2,xy=y2*q.X,zx=z2*q.X;
        float xx=q.X*x2,yy=q.Y*y2,zz=q.Z*z2;
        float a=yz+q.W*(q.X*-2f),b=xy+z2*q.W,c=zx+y2*q.W;
        float d=xy+q.W*(q.Z*-2f),e=zx+q.W*(q.Y*-2f),f=yz+q.W*x2;
        float x=v.Y*b; x+=v.X*(1f-(yy+zz)); x+=v.Z*e;
        float y=v.Y*(1f-(zz+xx)); y+=v.X*d; y+=v.Z*f;
        float z=v.Y*a; z+=v.X*c; z+=v.Z*(1f-(yy+xx));
        return new(x,y,z);
    }

    public static Vector3 Relative(Vector3 bogieWorld,Vector3 bodyWorldLowered,
        Quaternion parent,Vector3 attachmentOffset,bool reversed)
    {
        var relative=ToParent(parent,bogieWorld-bodyWorldLowered)+attachmentOffset;
        if(reversed){relative.X=-relative.X;relative.Y=-relative.Y;}
        return relative;
    }
}
