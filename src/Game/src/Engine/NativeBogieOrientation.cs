using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>Independent bogie look helper 0x54ce48, then parent-local
/// conversion 0x54e450. Mesh reversal negates X only, as the original does.</summary>
public static class NativeBogieOrientation
{
    public static Quaternion FromContacts(Vector3 front, Vector3 rear)
    {
        Vector3 forward=rear-front;
        float square=forward.Y*forward.Y;
        square+=forward.X*forward.X; square+=forward.Z*forward.Z;
        float negativeZero=BitConverter.UInt32BitsToSingle(0x80000000);
        float reciprocal=square==0 ? negativeZero : 1f/MathF.Sqrt(square);
        float z=forward.Z*reciprocal,x=forward.X*reciprocal,y=forward.Y*reciprocal;
        float yz=z*0f,sy=yz-x,sz=y*0f,sx=y-yz;
        sz=-sz+x*0f;
        float sideSquare=sy*sy;sideSquare+=sx*sx;sideSquare+=sz*sz;
        float ux,uy,uz;
        if(sideSquare==0 || (double)(sideSquare*(1f/MathF.Sqrt(sideSquare)))<=.0001)
        { sx=1;sy=0;sz=0;ux=negativeZero;uy=-1;uz=negativeZero; }
        else
        {
            reciprocal=1f/MathF.Sqrt(sideSquare);
            sz*=reciprocal;sy*=reciprocal;sx*=reciprocal;
            uy=x*sz;ux=z*sy;uz=y*sx;
            ux=-(-ux+y*sz);uy=-(-uy+z*sx);uz=-(-uz+x*sy);
        }
        Span<float> matrix93=stackalloc float[]{sx,sy,sz,x,y,z,ux,uy,uz};
        return NativeBodyOrientation.FromMatrix(matrix93);
    }

    public static Quaternion Relative(Quaternion body,Quaternion independent,bool reversed)
    {
        var result=NativeBodyOrientation.Multiply(NativeActorFrameRotation.Inverse(body),independent);
        if(reversed)result.X=-result.X;
        return result;
    }
}
