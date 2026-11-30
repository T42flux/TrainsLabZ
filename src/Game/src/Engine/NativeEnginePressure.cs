namespace TrainzLab.Engine;

/// <summary>Original generic setting89aea8/89aed8 and physical pressure
/// selector896544. The setting conversion is two ordered binary64 products;
/// its getter uses a separately stored literal, not their recomputed product.</summary>
public static class NativeEnginePressure
{
    private static readonly double SettingFactor=BitConverter.UInt64BitsToDouble(0x3fc28f5c28f5c28f);
    private static readonly double PressureFactor=BitConverter.UInt64BitsToDouble(0x3f126dc0cdbb0956);
    private static readonly double ReadFactor=BitConverter.UInt64BitsToDouble(0x3ee56097f8e333ca);
    public static double FromSetting(float value)
        =>FromSetting((double)value);
    public static double FromSetting(double value)
    {double scaled=value*SettingFactor;return scaled*PressureFactor;}
    public static float ToSetting(double pressure)=>(float)(pressure/ReadFactor);
    public static double Maximum(double script,double trainCylinder,double independentCylinder)
    {
        // Original VCMPE/VMOVPL selects the left operand on unordered input.
        // Math.Max would instead propagate a NaN script minimum.
        double pressure=!(trainCylinder<independentCylinder)?trainCylinder:independentCylinder;
        return !(pressure<script)?pressure:script;
    }
}
