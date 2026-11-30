namespace TrainzLab.Engine;

/// <summary>build97 game-UI corrections measured against the original screens (see compose97.py section 3).</summary>
public sealed partial class TrainzLabWindow
{
    /// <summary>Driver camera drop-down row pitch in toolbar units (original: 72 px at 1440 px screen height).</summary>
    private const float CameraMenuRow97 = 38.2f;

    /// <summary>Driver drop-down rows the original draws with the native Android font (main menu, camera, help).</summary>
    private static bool AndroidMenuRow97(UiControl c) =>
        c.Id.StartsWith("hud-view-") || c.Id.StartsWith("hud-help-") ||
        c.Id is "hud-options" or "hud-achievements" or "hud-menu-save" or "hud-menu-load" or "hud-find" or "hud-exit-driver" or "hud-menu-exit";
}
