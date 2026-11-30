namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private (float Power,float Reverser) ReadCabPower92(TrainVehicle car)
    {
        var world=_sim!;var regulator=world.GetNativeEngineSetting(car,"regulator");
        var power=regulator.HasValue?regulator:world.GetNativeEngineSetting(car,"throttle");
        var notches=world.GetNativeEngineParam(car,"throttle-notches");
        float max=regulator.HasValue?1:notches.HasValue&&notches.Value>0?notches.Value:8;
        var reverser=world.GetNativeEngineSetting(car,"reverser");
        return(power.HasValue?Math.Clamp(power.Value/max,0,1):0,reverser.HasValue?reverser.Value:float.NaN);
    }
    private void FollowPhysicalCabInput92(TrainVehicle car,(float Power,float Reverser) before)
    {
        _sessionDirty=true;
        if(_sim?.NativeDriverMode!=0)return; // Cab HUD reads actual engine settings directly.
        var after=ReadCabPower92(car);
        if(after==before)return;
        bool steam=_sim.GetNativeEngineSetting(car,"regulator").HasValue;
        float sign=float.IsFinite(after.Reverser)?steam?MathF.Sign(after.Reverser):
            after.Reverser<.5f?-1:after.Reverser>1.5f?1:0:_driverLastDccSign;
        // DCC puts its engine reverser in neutral at zero demand. A later
        // POWER swipe must use the retained DCC direction, like the HUD dial,
        // rather than multiplying the demand by that transient neutral zero.
        // An explicit reverser change to neutral still stops the train, and
        // full Cab mode returned above keeps its physical reverser semantics.
        if(sign==0&&after.Power>0&&after.Power!=before.Power&&after.Reverser==before.Reverser)
            sign=_driverLastDccSign;
        // Explicit input goes through the existing manual/AI permission gate and
        // SendControl publication, not a second per-frame writer fighting scripts.
        SetDriverDcc(sign*after.Power);
        NoteCabLeverDcc92Fix4(); // fix4: this change came from the lever itself; leave it where the player put it
    }
    private static bool DriverOverlayControl92(UiControl c)
        =>c.Id.StartsWith("quick-")||c.Id.StartsWith("env-")||c.Id.StartsWith("aux-")||
          c.Id.StartsWith("tools-")||c.Id.StartsWith("hud-menu-")||c.Id.StartsWith("hud-view-")||
          c.Id.StartsWith("hud-help-")||c.Id.StartsWith("hud-find-")||c.Id.StartsWith("hud-found-")||
          c.Id is "hud-options" or "hud-achievements" or "hud-find" or "hud-exit-driver" or "hud-menu-exit";
}
