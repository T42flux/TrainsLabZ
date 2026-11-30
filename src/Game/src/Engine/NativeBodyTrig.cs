namespace TrainzLab.Engine;

/// <summary>Captured Android libm.so sinf/cosf, including its 24-bit
/// large-argument reduction. Floating-point status flags are not emulated.</summary>
public static class NativeBodyTrig
{
    public const uint MaximumAngleBits = 0x7f7fffff;
    public static bool Supports(float angle)
        => (BitConverter.SingleToUInt32Bits(angle) & 0x7fffffff) <= MaximumAngleBits;

    public static float Sin(float angle)
    {
        uint bits = BitConverter.SingleToUInt32Bits(angle) & 0x7fffffff;
        if (bits > MaximumAngleBits) return NonFinite(angle);
        if (bits <= 0x3f490fda)
            return bits < 0x39800000 ? angle : SinKernel(angle);
        if (bits <= 0x4016cbe3)
            return angle > 0 ? CosKernel((double)angle - 1.5707963267948966)
                : -CosKernel((double)angle + 1.5707963267948966);
        if (bits <= 0x407b53d1)
            return SinKernel((angle > 0 ? 3.141592653589793 : -3.141592653589793) - angle);
        if (bits <= 0x40afeddf)
            return angle > 0 ? -CosKernel((double)angle - 4.71238898038469)
                : CosKernel((double)angle + 4.71238898038469);
        if (bits <= 0x40e231d5)
            return SinKernel((double)angle + (angle > 0 ? -6.283185307179586 : 6.283185307179586));
        var (quadrant, remainder) = Reduce(angle, bits);
        return (quadrant & 3) switch { 0 => SinKernel(remainder), 1 => CosKernel(remainder),
            2 => NegativeSinKernel(remainder), _ => -CosKernel(remainder) };
    }

    public static float Cos(float angle)
    {
        uint bits = BitConverter.SingleToUInt32Bits(angle) & 0x7fffffff;
        if (bits > MaximumAngleBits) return NonFinite(angle);
        if (bits <= 0x3f490fda)
            return bits < 0x39800000 ? 1f : CosKernel(angle);
        if (bits < 0x4016cbe4)
            return SinKernel(angle > 0 ? 1.5707963267948966 - angle : (double)angle + 1.5707963267948966);
        if (bits <= 0x407b53d1)
            return -CosKernel((double)angle + (angle > 0 ? -3.141592653589793 : 3.141592653589793));
        if (bits < 0x40afede0)
            return SinKernel(angle > 0 ? (double)angle - 4.71238898038469 : -4.71238898038469 - angle);
        if (bits <= 0x40e231d5)
            return CosKernel((double)angle + (angle > 0 ? -6.283185307179586 : 6.283185307179586));
        var (quadrant, remainder) = Reduce(angle, bits);
        return (quadrant & 3) switch { 0 => CosKernel(remainder), 1 => NegativeSinKernel(remainder),
            2 => -CosKernel(remainder), _ => SinKernel(remainder) };
    }

    private static float NonFinite(float angle)
    {
        uint bits = BitConverter.SingleToUInt32Bits(angle);
        return BitConverter.UInt32BitsToSingle((bits & 0x7fffffff) == 0x7f800000
            ? 0x7fc00000 : bits | 0x00400000);
    }

    private static (int Quadrant, double Remainder) Reduce(float angle, uint bits)
    {
        if (bits <= 0x4dc90fda)
        {
            double n = 6755399441055744.0;
            n += (double)angle * 0.6366197723675814;
            n += -6755399441055744.0;
            double remainder = angle;
            remainder += n * -1.5707963109016418;
            remainder += n * -1.5893254773528196e-8;
            return ((int)n, remainder);
        }
        int exponent = (int)(bits >> 23) - 150;
        double x = BitConverter.UInt32BitsToSingle(bits - (uint)(exponent << 23));
        var reduced = LargeReduce(x, exponent);
        return angle < 0 ? (-reduced.Quadrant, -reduced.Remainder) : reduced;
    }

    // Original __kernel_rem_pio2 with nx=1, precision=0 (the float callers).
    // Tables are read from the captured library, not generated approximations.
    private static readonly int[] TwoOverPi = {
        10680707,7228996,1387004,2578385,16069853,12639074,9804092,4427841,
        16666979,11263675,12935607,2387514,4345298,14681673,3074569,13734428,
        16653803,1880361,10960616,8533493,3062596,8710556,7349940,6258241,
        3772886,3769171,3798172,8675211,12450088,3874808,9961438,366607,
        15675153,9132554,7151469,3571407,2607881,12013382,4155038,6285869,
        7677882,13102053,15825725,473591,9065106,15363067,6271263,9264392,
        5636912,4652155,7056368,13614112,10155062,1944035,9527646,15080200,
        6658437,6231200,6832269,16767104,5075751,3212806,1398474,7579849,6349435,12618859 };
    private static readonly double[] PiOverTwo = { 1.570796251296997,
        7.549789415861596e-8,5.390302529957765e-15,3.282003415807913e-22,
        1.270655753080676e-29,1.2293330898111133e-36,2.7337005381646456e-44,2.1674168387780482e-51 };

    private static (int Quadrant, double Remainder) LargeReduce(double x, int exponent)
    {
        const double two24 = 16777216.0, twoMinus24 = 5.960464477539063e-8;
        const int initial = 3;
        int jv = Math.Max(0, (exponent - 3) / 24), q0 = exponent - 24 * (jv + 1), jz = initial;
        var q = new double[20]; var iq = new int[20]; var fq = new double[20];
        for (int i = 0; i <= initial; i++) q[i] = x * TwoOverPi[jv + i];
        int n, ih; double z;
        while (true)
        {
            z = q[jz];
            for (int i = 0, j = jz; j > 0; i++, j--)
            {
                double carry = (int)(twoMinus24 * z);
                iq[i] = (int)(z - two24 * carry);
                z = q[j - 1] + carry;
            }
            z = Math.ScaleB(z, q0);
            z -= 8 * Math.Floor(z * .125);
            n = (int)z; z -= n; ih = 0;
            if (q0 > 0)
            {
                int high = iq[jz - 1] >> (24 - q0);
                n += high; iq[jz - 1] -= high << (24 - q0);
                ih = iq[jz - 1] >> (23 - q0);
            }
            else if (q0 == 0) ih = iq[jz - 1] >> 23;
            else if (z >= .5) ih = 2;
            if (ih > 0)
            {
                n++; int carry = 0;
                for (int i = 0; i < jz; i++)
                {
                    int value = iq[i];
                    if (carry == 0 && value != 0) { carry = 1; iq[i] = 0x1000000 - value; }
                    else if (carry != 0) iq[i] = 0xffffff - value;
                }
                if (q0 > 0) iq[jz - 1] &= q0 == 1 ? 0x7fffff : 0x3fffff;
                if (ih == 2) { z = 1 - z; if (carry != 0) z -= Math.ScaleB(1.0, q0); }
            }
            if (z == 0)
            {
                int residual = 0;
                for (int i = jz - 1; i >= initial; i--) residual |= iq[i];
                if (residual == 0)
                {
                    int extra = 1;
                    while (iq[initial - extra] == 0) extra++;
                    for (int i = jz + 1; i <= jz + extra; i++) q[i] = x * TwoOverPi[jv + i];
                    jz += extra; continue;
                }
            }
            break;
        }
        if (z == 0)
        {
            jz--; q0 -= 24;
            while (iq[jz] == 0) { jz--; q0 -= 24; }
        }
        else
        {
            z = Math.ScaleB(z, -q0);
            if (z >= two24)
            {
                double carry = (int)(z * twoMinus24);
                iq[jz] = (int)(z - two24 * carry); jz++; q0 += 24; iq[jz] = (int)carry;
            }
            else iq[jz] = (int)z;
        }
        double scale = Math.ScaleB(1.0, q0);
        for (int i = jz; i >= 0; i--) { q[i] = scale * iq[i]; scale *= twoMinus24; }
        for (int i = jz; i >= 0; i--)
        {
            double sum = 0;
            for (int k = 0; k <= initial && k <= jz - i; k++) sum += PiOverTwo[k] * q[i + k];
            fq[jz - i] = sum;
        }
        double result = 0;
        for (int i = jz; i >= 0; i--) result += fq[i];
        return (n & 7, ih == 0 ? result : -result);
    }

    private static float NegativeSinKernel(double x)
    {
        double square=x*x;
        double first=-0.16666666641626524; first+=square*0.008333329385889463;
        double second=-0.00019839334836096632; second+=square*2.718311493989822e-06;
        double negativeCube=-(x*square), cube=x*square, fourth=square*square;
        x=first*negativeCube-x;
        x-=fourth*cube*second;
        return (float)x;
    }

    private static float SinKernel(double x)
    {
        double square = x * x;
        double first = -0.16666666641626524;
        first += square * 0.008333329385889463;
        double second = -0.00019839334836096632;
        second += square * 2.718311493989822e-06;
        double cube = x * square;
        double fourth = square * square;
        x += cube * first;
        double seventh = cube * fourth;
        x += seventh * second;
        return (float)x;
    }

    private static float CosKernel(double x)
    {
        double square = x * x;
        double result = 1;
        result += square * -0.499999997251031;
        double second = -0.001388676377460993;
        second += square * 2.439044879627741e-05;
        double fourth = square * square;
        result += fourth * 0.04166662332373906;
        double sixth = square * fourth;
        result += sixth * second;
        return (float)result;
    }
}
