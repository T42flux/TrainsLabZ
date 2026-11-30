using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private const string QuickDriveRestore98 = "quickdrive-restore";
    private const string AchievementsRestore98 = "achievements78-restore";
    private const string FindRestore98 = "hud-find-restore";

    private bool DriverRestoreDock98 => _shellState is ShellStateKind.Driver or ShellStateKind.Paused;
    private bool UsesRestoreDock98 => DriverRestoreDock98 || BrowserPage || SurveyorRestoreDock98;
    private bool DriverFindVisible98 => _driverFindOpen && !_driverFindMinimized;
    private bool AchievementsOwnsInput98 => _achievements78 is { } page &&
        (page.Award is not null || page.MainVisible && (!_achievementsMinimized97 || !UsesRestoreDock98));

    private static bool IsRestoreControl98(string? id)
        => id is QuickDriveRestore98 or AchievementsRestore98 or FindRestore98;

    private void RestoreAchievements98()
    {
        _achievementsMinimized97 = false;
        _browserPopup = false;
        if (DriverRestoreDock98) CloseDriverToolbarMenus();
    }

    private void RestoreFindObject98()
    {
        CloseDriverToolbarMenus();
        _driverFindMinimized = false;
    }

    private void LayoutMinimizedWindows98(float w, float h)
    {
        if (!UsesRestoreDock98 || DriverRestoreDock98 && (!_authoredDriverMenuWanted98 || !AuthoredDriverMenuOnScreen98))
            return;
        var bounds = RemainingMobileScale87
            ? RemainingUiScale87.QuickMenu(w, h, MobileUiMetricWidth87(w), MobileUiMetricHeight87(h)).Restore
            : (X: w * 2200 / 3020f, Y: h * 12 / 1440f, W: w * 265 / 3020f, H: h * 62 / 1440f);
        int slot = 0;

        void Tab(string id, string title, Action restore)
        {
            DriverButton(id, title, bounds.X - slot * bounds.W, bounds.Y, bounds.W, bounds.H, restore);
            _shellControls[^1].HitOnly = true;
            slot++;
        }

        if (DriverRestoreDock98 && _quickDriveMinimized)
            Tab(QuickDriveRestore98, "QuickDrive", OpenQuickDriveOptions);
        if (_achievementsMinimized97 && _achievements78 is { MainVisible: true })
            Tab(AchievementsRestore98, "Achievements", RestoreAchievements98);
        if (DriverRestoreDock98 && _driverFindOpen && _driverFindMinimized)
            Tab(FindRestore98, "Find Object", RestoreFindObject98);
    }

    private void DrawMinimizedWindows98()
    {
        if (_ui is not { } ui) return;
        foreach (var tab in _shellControls)
        {
            if (!IsRestoreControl98(tab.Id)) continue;
            float density = 2.4f * tab.H / 62f;
            DrawQuickDriveMenuButton922(tab, density);
            float titleDensity = MathF.Min(density,
                density * tab.W / (ui.AndroidTextWidth(tab.Text, density) + 4 * density));
            float textW = ui.AndroidTextWidth(tab.Text, titleDensity);
            float quickDriveBias = tab.Id == QuickDriveRestore98 ? tab.H / 62f : 0;
            ui.AndroidText(tab.X + (tab.W - textW) / 2 + quickDriveBias,
                tab.Y + 12.2f * tab.H / 62f + 7 * (density - titleDensity),
                tab.Text, Vector4.One, titleDensity);
        }
    }
}
