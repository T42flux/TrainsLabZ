namespace TrainzLab.Engine;

/// <summary>Cabin.FireAddCoal5e7294/5e73a8 and881ef8 scalar policy.
/// The request divisor is the binary64 promotion of original binary32 .86;
/// the added-mass multiplier is the distinct binary64 literal .86.</summary>
public static class NativeSteamShovel83
{
    public static float RequestedUnits(double shovelMass)
    {
        double ratio=shovelMass/0.8600000143051147;
        if(ratio<1)return 1;
        int count=double.IsNaN(ratio)?0:ratio>=2147483648d?int.MaxValue:ratio<=-2147483648d?int.MinValue:(int)ratio;
        return count;
    }
    public static float AddedMass(float available)=>(float)((double)available*.86);
}

public sealed partial class TrainSim
{
    /// <summary>Original Cabin.FireAddCoal5e71f8 for the actual cabin-parent
    /// vehicle. Missing parent/steam owner or exhausted source coal returns
    /// false. The original manual receiver does not advance the automatic timer.</summary>
    public bool FireAddCoal83(TrainVehicle car)
    {
        // The source Cabin parent/control checks do not require an on-track
        // coordinate. A live derailed steam vehicle can still accept coal.
        if(car is null||NativeWorld is null||!NativeWorld.MovementWorldOrder.Contains(car)||
            !_controlOwners.TryGetValue(car,out var control)||control.Steam is not{}steam)return false;
        float request=NativeSteamShovel83.RequestedUnits(steam.Specification[0x2c0]);
        float available=ConsumeNativeSteamProduct(car,control,"load-coal",request);
        // Original reloads the current SteamControls after the resource callback.
        if(!(available>0)||!_controlOwners.TryGetValue(car,out var reloaded)||reloaded.Steam is not{}currentSteam)return false;
        currentSteam.Thermal.AddCoal(NativeSteamShovel83.AddedMass(available));return true;
    }
}
