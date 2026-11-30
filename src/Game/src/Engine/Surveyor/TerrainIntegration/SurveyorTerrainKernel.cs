using System;
using System.Runtime.CompilerServices;

namespace TrainzLab.Engine.Surveyor.TerrainIntegration;

/// <summary>Finite editor subset of original1867c4/186a50/15cda0: strict-circle
/// weight, separate binary32 operations, clamp[-3000,3000], numeric-equal no-write.
/// Original NaN/alternate FPSCR behavior is NOT invented as safe editor input.</summary>
public static class SurveyorTerrainKernel
{
    [MethodImpl(MethodImplOptions.NoInlining)] private static float Product(float a,float b)=>a*b;
    [MethodImpl(MethodImplOptions.NoInlining)] private static float Sum(float a,float b)=>a+b;
    public static float Difference(float vertexLocal,int vertexSector,float centerLocal,int centerSector)
        =>Sum(vertexLocal,-Sum(centerLocal,Product(centerSector-vertexSector,720)));
    public static float? Weight(float dx,float dy,float radius)
    {
        if(!float.IsFinite(dx)||!float.IsFinite(dy)||!float.IsFinite(radius)||radius<=0)throw new ArgumentException("Finite XY and positive radius required by this editor subset.");
        float distance2=Sum(Product(dx,dx),Product(dy,dy)),radius2=Product(radius,radius);
        if(!(distance2<radius2))return null;
        return Sum(1,-Product(1/radius,MathF.Sqrt(distance2)));
    }
    public static uint Adjust(uint oldHeightBits,float weight,float scale)
    {
        float old=BitConverter.UInt32BitsToSingle(oldHeightBits);
        if(!float.IsFinite(old)||!float.IsFinite(weight)||!float.IsFinite(scale))throw new ArgumentException("Nonfinite original operation requires its original native owner; not silently normalized.");
        float value=Sum(old,Product(weight,scale));value=Math.Clamp(value,-3000,3000);
        // Original numeric comparison skips setter/dirty writes, including±0.
        return value==old?oldHeightBits:BitConverter.SingleToUInt32Bits(value);
    }
}
