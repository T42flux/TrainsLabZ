using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>The moving-car tail of54225c. The original angle is between
/// front-centre and centre-rear after zeroing native up, in radians; it is
/// separate from the30.5m chord curve-degrees resistance query.</summary>
public static class NativeVehicleDerailWarning
{
    /// <summary>5f7434 normalizes each vector in binary32, then clamps the
    /// dot product before acosf. The zero-vector normalization factor is0.</summary>
    public static float Angle(Vector3 a,Vector3 b)
    {
        static Vector3 Normalize(Vector3 v)
        {
            float square=v.Y*v.Y;square+=v.X*v.X;square+=v.Z*v.Z;
            float inverse=square==0?0f:1f/MathF.Sqrt(square);
            return new(v.X*inverse,v.Y*inverse,v.Z*inverse);
        }
        a=Normalize(a);b=Normalize(b);
        float dot=a.Y*b.Y;dot+=a.X*b.X;dot+=a.Z*b.Z;
        if(dot<=-1)return BitConverter.UInt32BitsToSingle(0x40490fdb);
        if(dot>=1)return 0;
        return OriginalAcos(dot);
    }

    // Captured Bionic acosf at02f26f10, including its actual coefficient bits
    // and pio2_lo data owner02f3f010. Host MathF.Acos differs by1ulp for some
    // declared inputs, so the original binary32 polynomial is retained.
    // The algorithm is the SunPro/FreeBSD e_acosf family. Copyright(C)1993
    // Sun Microsystems, Inc. Permission to use, copy, modify and distribute
    // this software is freely granted provided this notice is preserved.
    private static float OriginalAcos(float x)
    {
        static float F(uint bits)=>BitConverter.UInt32BitsToSingle(bits);
        static float R(float z)
        {
            float p=F(0xbd2f13ba)+z*F(0xbc0dd36b);
            p=F(0x3e2aaa75)+z*p;p=z*p;
            float q=1f+z*F(0xbf34e5ae);
            return p/q;
        }
        float hi=F(0x3fc90fda),lo=F(0x33a22168);
        uint bits=BitConverter.SingleToUInt32Bits(x),absolute=bits&0x7fffffff;
        if(absolute<0x3f000000)
        {
            if(absolute<=0x32800000)return hi+lo;
            float r=R(x*x);
            float correction=lo-r*x;
            return hi-(x-correction);
        }
        if((bits&0x80000000)!=0)
        {
            float z=(x+1f)*.5f,s=MathF.Sqrt(z);
            float w=R(z)*s-lo;
            return F(0x40490fda)-2f*(s+w);
        }
        else
        {
            float z=(1f-x)*.5f,s=MathF.Sqrt(z);
            float df=F(BitConverter.SingleToUInt32Bits(s)&0xfffff000);
            float c=(z-df*df)/(s+df);
            float w=c+R(z)*s;
            float result=df+w;
            return result+result;
        }
    }

    public static float Angle(NativeSectorPoint centre,NativeSectorPoint front,NativeSectorPoint rear)
    {
        Vector3 a=NativePortDirection.Difference(front,centre);
        Vector3 b=NativePortDirection.Difference(centre,rear);
        a.Z=0;b.Z=0;
        return Angle(a,b);
    }

    public static bool ShouldAdmit(int level,float speed,float angle,byte managerForceEnabled)
    {
        if(level==0||!(speed>.1f)||managerForceEnabled!=0)return false;
        float product=MathF.Abs(angle*speed);
        return level==1?product>10f:level==2&&product>5f;
    }
}
