namespace TrainzLab.Engine;

/// <summary>Captured Android libm powf arithmetic used by the control tick.
/// Positive finite bases and finite exponents through 2^27 are implemented.
/// Other domains require their original owning library service.</summary>
public static class NativeControlPower
{
    private static float F(uint bits)=>BitConverter.UInt32BitsToSingle(bits);
    private static uint U(float value)=>BitConverter.SingleToUInt32Bits(value);
    private static float High(float value,uint mask=0xfffff000)=>F(U(value)&mask);
    public static bool Supports(float x,float y)=>float.IsFinite(x)&&(U(x)&0x80000000)==0&&float.IsFinite(y)&&MathF.Abs(y)<=134217728f;
    public static float Pow(float x,float y)
    {
        if(!Supports(x,y))throw new ArgumentOutOfRangeException(nameof(x),"Unrecovered library power domain");
        if(x==1||y==0)return 1;
        if(y==1)return x;
        if(y==-1)return 1/x;
        if(y==2)return x*x;
        if(y==.5f)return MathF.Sqrt(x);
        if(x==0)return y<0?float.PositiveInfinity:0;
        uint ix=U(x);int exponent=-127;
        if(ix<0x800000){x*=16777216f;ix=U(x);exponent=-151;}
        exponent+=(int)(ix>>23);
        uint mantissa=ix&0x7fffff,normalized=mantissa|0x3f800000;int k=0;
        if(mantissa>=0x1cc472)
        {if(mantissa<0x5db3d7)k=1;else{normalized-=0x800000;exponent++;}}
        float s4=F(normalized),bp=k==0?1:1.5f;
        float s8=1f/(s4+bp),s10=s4-bp;
        uint th=((normalized>>1)&0xdffff000)|0x20000000;
        th+=(uint)(k<<21)+0x400000;
        float s12=s10*s8,s14=s12*s12;
        float s3=F(0x3e6c3255)+s14*F(0x3e53f142);
        float s1=F(0x3e8ba305)+s14*s3;
        s3=F(0x3eaaaaab)+s14*s1;
        s1=F(th);float s6=s1-bp,s5=High(s12);
        s10-=s1*s5;
        float s7=F(0x3edb6db7)+s14*s3;
        s4-=s6;s6=F(0x3f19999a);
        s10-=s4*s5;
        s6+=s14*s7;s4=s14*s14;s8*=s10;s10=s5*s5;s4*=s6;
        s6=s12+s5;s4+=s6*s8;
        s6=s10+3f;s6+=s4;s6=High(s6);
        s14=s6-3f;s10=s14-s10;s4-=s10;s10=F(0xb8f623c6);
        s4*=s12;s12=exponent;s4+=s8*s6;s6*=s5;s8=s6+s4;s8=High(s8);
        s6=s8-s6;s10*=s8;s4-=s6;s6=F(0x3f76384f);s10+=s4*s6;
        s4=F(0x3f764000)*s8;s6=k==0?0:F(0x35d1cfdc);s8=s6+s10;
        s10=k==0?0:F(0x3f15c000);s6=s4+s8;s6+=s10;s6+=s12;s6=High(s6);
        s12=s6-s12;s10=s12-s10;s4=s10-s4;
        s8-=s4;s10=High(y);s4=y-s10;s4*=s6;s4+=s8*y;
        float high=s10*s6;float z=high+s4;
        if(z>128||(z==128&&s4+F(0x3338aa3c)>z-high))return float.PositiveInfinity;
        if(z<-150||(z==-150&&s4<=z-high))return 0;
        int n=0;uint iz=U(z),absolute=iz&0x7fffffff;
        if(absolute>0x3f000000)
        {
            int shift=(int)(absolute>>23)-126;
            uint rounded=iz+(0x800000u>>shift);
            int exp=(int)((rounded&0x7fffffff)>>23)-127;
            uint integerBits=rounded&~(0x7fffffu>>exp);
            n=(int)(((rounded&0x7fffff)|0x800000)>>(23-exp));if(z<0)n=-n;
            high-=F(integerBits);
        }
        s6=High(s4+high,0xffff8000);float s2=s6-high;s2=s4-s2;
        s2*=F(0x3f317218);s2+=s6*F(0x35bfbe8c);s4=s6*F(0x3f317200);
        s6=s4+s2;s8=s6*s6;s4=s6-s4;s2-=s4;s2+=s6*s2;
        s12=F(0xb5ddea0e)+s8*F(0x3331bb4c);
        s10=F(0x388ab355)+s8*s12;s12=F(0xbb360b61)+s8*s10;
        s10=F(0x3e2aaaab)+s8*s12;s12=s6-s8*s10;
        s8=(s6*s12)/(s12-2f);s2=s8-s2;s2-=s6;
        float value=1f-s2;
        int adjusted=unchecked((int)U(value)+(n<<23));
        return adjusted>>23>0?F(unchecked((uint)adjusted)):MathF.ScaleB(value,n);
    }
}
