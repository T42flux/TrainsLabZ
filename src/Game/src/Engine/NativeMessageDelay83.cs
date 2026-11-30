namespace TrainzLab.Engine;

/// <summary>Original Router8f0bf8/GameObject901990 PostMessage seconds ABI:
/// binary32 multiply by1000, then ARM VCVT.U32.F32 truncation/saturation.
/// The posted router owns its separate30-bit delay packing.</summary>
public static class NativeMessageDelay83
{
    public static uint Milliseconds(float seconds)
    {
        float scaled=seconds*1000f;
        if(!(scaled>0))return 0; // Includes NaN and negative infinity.
        if(scaled>=4294967296f)return uint.MaxValue;
        return (uint)scaled;
    }
}
