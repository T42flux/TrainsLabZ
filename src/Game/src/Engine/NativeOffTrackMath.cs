using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>Original rigid-body library adapters. Axis-angle0x5622ec uses
/// its scalar directly (including the caller's0.636619687 multiplier).
/// Slerp0x5621c8 does not normalize the result or clamp its dot product.</summary>
public static class NativeOffTrackMath
{
    private static float F(uint value)=>BitConverter.UInt32BitsToSingle(value);
    private static float Ratio(float square)
    {
        float p=F(0xbd2f13ba);p+=square*F(0xbc0dd36b);
        float first=F(0x3e2aaa75);first+=square*p;
        float denominator=1;denominator+=square*F(0xbf34e5ae);
        return square*first/denominator;
    }
    /// <summary>Captured Android asinf at0x2f275b8: float rational
    /// polynomial, then double sqrt/reconstruction for abs(x)>=.5.</summary>
    public static float Asin(float value)
    {
        uint bits=BitConverter.SingleToUInt32Bits(value),magnitude=bits&0x7fffffff;
        if(magnitude==0x3f800000)return(float)((double)value*1.5707963267948966);
        if(magnitude>0x3f800000)return float.NaN;
        if(magnitude<0x3f000000)
        {if(magnitude<0x39800000)return value;return value+Ratio(value*value)*value;}
        float square=(1-MathF.Abs(value))*.5f;
        double root=Math.Sqrt((double)square);root+=root*(double)Ratio(square);
        float result=(float)(1.5707963267948966+root*-2);
        return (bits&0x80000000)!=0?-result:result;
    }
    /// <summary>Captured Android acosf at0x2f26f10. All reconstruction
    /// arithmetic is binary32, including the split sqrt near positive1.</summary>
    public static float Acos(float value)
    {
        uint bits=BitConverter.SingleToUInt32Bits(value),magnitude=bits&0x7fffffff;
        float halfHigh=F(0x3fc90fda),halfLow=F(0x33a22168),piHigh=F(0x40490fda);
        if(magnitude==0x3f800000)return bits==0x3f800000?0:(halfLow+halfLow)+piHigh;
        if(magnitude>0x3f800000)return float.NaN;
        if(magnitude<0x3f000000)
        {if(magnitude<=0x32800000)return halfHigh+halfLow;float low=halfLow-Ratio(value*value)*value;return halfHigh-(value-low);}
        if((bits&0x80000000)!=0)
        {float square=(value+1)*.5f,root=MathF.Sqrt(square);float w=Ratio(square)*root-halfLow;return piHigh+(root+w)*-2;}
        else
        {
            float square=(1-value)*.5f,root=MathF.Sqrt(square);
            float high=F(BitConverter.SingleToUInt32Bits(root)&0xfffff000);
            float correction=(square-high*high)/(root+high);correction+=Ratio(square)*root;
            float result=high+correction;return result+result;
        }
    }
    public static Quaternion AxisAngle(Vector3 axis,float value)
    {
        float sin=NativeBodyTrig.Sin(value*.5f),cos=NativeBodyTrig.Cos(value*.5f);
        return new(axis.X*sin,axis.Y*sin,axis.Z*sin,cos);
    }
    public static Quaternion Slerp(Quaternion previous,Quaternion current,float amount)
    {
        float dot=current.Y*previous.Y;dot+=previous.X*current.X;
        dot+=current.Z*previous.Z;dot+=current.W*previous.W;
        if(dot<0){dot=-dot;current=new(-current.X,-current.Y,-current.Z,-current.W);}
        float before;
        if(1-dot<=1e-6f)before=1-amount;
        else
        {
            float angle=Acos(dot),sin=NativeBodyTrig.Sin(angle);
            before=NativeBodyTrig.Sin(angle*(1-amount))/sin;
            amount=NativeBodyTrig.Sin(angle*amount)/sin;
        }
        return new(amount*current.X+before*previous.X,amount*current.Y+before*previous.Y,
            amount*current.Z+before*previous.Z,amount*current.W+before*previous.W);
    }
}
