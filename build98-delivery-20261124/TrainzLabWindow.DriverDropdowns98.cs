namespace TrainzLab.Engine;

/// <summary>Claude, 2 Dec 2026 (user: "the lighter menu behind popups text that seems wrongly placed"). The Driver
/// top-bar drop-downs are the original's popup menus, which sit above every open window. The port laid out their
/// rows before the QuickDrive, aux, Find Object and session windows, so a row over such a window lost the click to it,
/// and it painted the Main menu, Help and Camera views plates before those windows but the row text after them, so
/// the text floated over the QuickDrive window without its lighter plate. The open drop-down now comes last in the hit
/// order (modal confirm and save-name dialogs still follow it) and paints in a final HUD layer, plate and rows
/// together. The Tools and QuickDrive menus keep their own final painters and only move in the hit order.</summary>
public sealed partial class TrainzLabWindow
{
    /// <summary>A row (or the Main menu's hit block) of the open top-bar drop-down, the same sets
    /// <see cref="DismissToolbarOutside"/> keeps open.</summary>
    private bool DriverToolbarDropdownControl98(UiControl c) =>
        (_driverMenuOpen && c.Id is "overlay-main-block92" or "hud-options" or "hud-achievements" or "hud-menu-save" or
            "hud-menu-load" or "hud-find" or "hud-exit-driver" or "hud-menu-exit") ||
        (_driverCameraOpen && c.Id.StartsWith("hud-view-", StringComparison.Ordinal)) ||
        (_driverHelpOpen && c.Id.StartsWith("hud-help-", StringComparison.Ordinal)) ||
        (_driverToolsOpen && c.Id.StartsWith("tools-", StringComparison.Ordinal)) ||
        (_quickDriveMenuOpen && c.Id is "quickdrive-menu-entry" or "quickdrive-restore");

    /// <summary>Move the open drop-down's controls to the end of the hit order, keeping their own order. A QuickDrive,
    /// Find Object or aux window turns the HUD into backdrop art; a drop-down that is open when such a window comes
    /// up (restoring it from its minimized tab leaves the menus open) is drawn above it, so its controls come back
    /// from the backdrop and take the click too. The modal confirm and save-name dialogs are laid out after this and
    /// still own every control.</summary>
    private void RaiseDriverToolbarDropdowns98()
    {
        if (!(_driverMenuOpen || _driverCameraOpen || _driverHelpOpen || _driverToolsOpen || _quickDriveMenuOpen)) return;
        var raised = _driverBackdropControls.FindAll(DriverToolbarDropdownControl98);
        _driverBackdropControls.RemoveAll(DriverToolbarDropdownControl98);
        foreach (var control in _shellControls)
            if (DriverToolbarDropdownControl98(control) && !raised.Contains(control)) raised.Add(control);
        if (raised.Count == 0) return;
        _shellControls.RemoveAll(DriverToolbarDropdownControl98);
        _shellControls.AddRange(raised);
    }

    /// <summary>HUD paint layer: 0 the base HUD, 1 the dialogs and their controls, 2 the open Main menu, Help or
    /// Camera views drop-down (its plate is drawn at the start of layer 2). The Tools and QuickDrive menu rows keep
    /// their layers; their final painters already draw above the dialogs.</summary>
    private int DriverHudLayer98(UiControl c) =>
        (_driverMenuOpen && c.Id is "hud-options" or "hud-achievements" or "hud-menu-save" or "hud-menu-load" or
            "hud-find" or "hud-exit-driver" or "hud-menu-exit") ||
        (_driverCameraOpen && c.Id.StartsWith("hud-view-", StringComparison.Ordinal)) ||
        (_driverHelpOpen && c.Id.StartsWith("hud-help-", StringComparison.Ordinal))
            ? 2 : DriverOverlayControl92(c) ? 1 : 0;
}
