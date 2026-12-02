namespace TrainzLab.Engine;

/// <summary>Claude, 2 December 2026 (user report: the stray electric icon still works on the Garratt). The DCC HUD
/// Pantographs button is the electric current-collector control. A steam locomotive can still carry authored
/// "pantograph" slots that are not collectors: the Northbay Garratt 44700:8442:7 names its crew asset 44700:57201:0
/// (kind "pantograph") in its "pantograph" tag and mounts it on a.pant0/a.pant1. The HUD button therefore counts only
/// cars without steam traction, so a steam locomotive shows the same disabled button as the stock steam engines.
/// The slots, their animation and the Driver Controls End/keypad-1 toggle are unchanged.</summary>
public sealed partial class TrainzLabWindow
{
    private static bool SteamTraction98(TrainVehicle car) =>
        car.Spec.PreparedSteam98 is not null ||
        string.Equals(car.Spec.Engine?.Kind, "steam-engine", StringComparison.OrdinalIgnoreCase);

    private bool ActiveTrainHasHudPantographs98() => _sim is { } world &&
        ActiveUiMembers().Any(car => !SteamTraction98(car) && world.VehicleAnimation(car)?.HasPantographs98 == true);

    private string? SteamPantographHudReason98() => _sim is { } world &&
        ActiveUiMembers().Any(car => SteamTraction98(car) && world.VehicleAnimation(car)?.HasPantographs98 == true)
            ? "Steam locomotive: no electric pantographs." : null;
}
