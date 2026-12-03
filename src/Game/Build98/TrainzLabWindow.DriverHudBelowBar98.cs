namespace TrainzLab.Engine;

/// <summary>Claude, 2 Dec 2026 (user: "outer edge buttons, ect that are either cut off or the wrong size"). The two
/// telemetry boxes (SPEED/LIMIT/TIME and Next Limit...) are placed at fixed viewport fractions: the first box's top is
/// 90/1440 of the height, 3 pixels below the original 87-pixel toolbar (36.25 x 2.4) at 3020x1440. The toolbar grows
/// with the HUD scale, so above 1.0 its bottom passed the boxes and the first box covered the bar's lower edge under
/// the right-hand buttons (8 pixels at 1600x720 with HUD scale 1.25). The boxes now start no higher than the bar's
/// bottom plus the original gap. At HUD scale 1 the bar never reaches that fraction (for any window up to about 2.1:1),
/// so the measured reference placement is unchanged.</summary>
public sealed partial class TrainzLabWindow
{
    /// <summary>Lowest top (UI units) for the first telemetry box this frame; 0 when the toolbar is off screen.</summary>
    private static float s_driverHudTopFloor98;

    private void UpdateDriverHudTopFloor98(float w, float h) =>
        s_driverHudTopFloor98 = AuthoredDriverMenuOnScreen98
            ? ToolbarPanelTop98 + 3f * DriverHudNativeScale(w, h)
            : 0f;
}
