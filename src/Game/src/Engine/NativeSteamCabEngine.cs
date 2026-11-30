namespace TrainzLab.Engine;

/// <summary>SteamControls virtual20/24/28 key dispatch8824a0,
/// 881970/881a74. Steam overrides do not fall back to generic896428/8964b4.
/// Values remain in source units and arithmetic order, including query mutations.</summary>
public static class NativeSteamCabEngine
{
    private static int Truncate(float value)=>float.IsNaN(value)?0:value>=2147483648f?int.MaxValue:value<=-2147483648f?int.MinValue:(int)value;
    private static float ArithmeticResult(double value)=>double.IsNaN(value)?BitConverter.UInt32BitsToSingle(0x7fc00000):(float)value;
    public static bool GetSetting(NativeSteamControlOwner owner,string key,out float value)
    {
        switch(key)
        {
            case "regulator":value=(float)owner.RegulatorDemand;return true;
            case "reverser":value=(owner.Mechanical.Cutoff*4f)/3f;return true;
            case "injector":value=(float)owner.Injector1;return true;
            case "injector2":value=(float)owner.Injector2;return true;
            case "steam-blower":value=(float)owner.Thermal.Firebox[2];return true;
            default:value=0;return false;
        }
    }
    public static bool SetSetting(NativeSteamControlOwner owner,string key,float value)
    {
        switch(key)
        {
            case "regulator":owner.RegulatorDemand=value;owner.Thermal.Regulator[4]=value;return true;
            case "reverser":owner.Mechanical.Cutoff=(float)Truncate(value*75f)/100f;return true;
            case "injector":owner.Injector1=value;return true;
            case "injector2":owner.Injector2=value;return true;
            case "steam-blower":owner.BlowerDemand=value;owner.Thermal.Firebox[2]=value;return true;
            default:return false;
        }
    }
    public static bool GetParameter(NativeSteamControlOwner owner,string key,out float value)
    {
        var f=owner.Thermal.Firebox;
        switch(key)
        {
            case "steam-boiler-liquid-percent":value=owner.WaterLevel()*100f;return true;
            case "fire-temperature":value=(float)f[8];return true;
            case "steam-piston-cycle":value=(float)owner.Wheels.State[1];return true;
            case "max-fire-temperature":value=(float)owner.Specification[0x2b0];return true;
            case "coal-mass":value=(float)f[0];return true;
            case "max-coal-mass":value=ArithmeticResult(f[0]/(f[0]/f[10]));return true;
            case "coal-level":value=ArithmeticResult(f[0]/f[10]);return true;
            case "steam-boiler-pressure":value=(float)NativeEnginePressure.FromSetting(owner.Thermal.BoilerPressure()/1000);return true;
            case "steam-chest-pressure":value=(float)NativeEnginePressure.FromSetting(owner.Thermal.ChestPressure()/1000);return true;
            // min-fire-temperature is interned but is absent from8824a0.
            default:value=0;return false;
        }
    }
}
