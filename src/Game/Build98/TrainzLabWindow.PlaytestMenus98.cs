namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private (float X, float Y, float Width, float Height, float Density) AchievementsMainFrame98(SourceAchievements78 page)
    {
        float original = AchievementsDensity78;
        // Windows uses a smaller main window. Native page units, text wrapping and award sizing are retained.
        float density = OperatingSystem.IsWindows() ? original * .8f : original;
        float width = page.Rect[2] - page.Rect[0], height = page.Rect[3] - page.Rect[1];
        float inset = (original - density) * .5f;
        return (page.Rect[0] * original + width * inset, page.Rect[1] * original + height * inset,
            width * density, height * density, density);
    }

    private bool SurveyorRestoreDock98
    {
        get
        {
#if TRAINZLAB_SURVEYOR_90S1
            return _shellState == ShellStateKind.Surveyor && _surveyorEditor90 is not null && !_surveyorDiscard90;
#else
            return false;
#endif
        }
    }

    private bool SurveyorShellOverlay98 => SurveyorRestoreDock98 &&
        (_shellSettingsOpen || _driverSettingsOpen || _sourceHelpOpen78 || AchievementsOwnsInput98);

    private void DrawSettingsBackdrop98(float width, float height)
    {
#if TRAINZLAB_SURVEYOR_90S1
        if (_shellState == ShellStateKind.Surveyor && _surveyorEditor90 is not null)
        {
            DrawEditorWorldAndChrome98(width, height);
            DrawUiThumbsticks93();
            return;
        }
#endif
        if (_scene is not null) DrawFrozenDriverHud(width, height);
        else if (BrowserPage) DrawBrowser(width, height, false);
        else _ui!.Rect(0, 0, width, height, new(.02f, .03f, .05f, 1));
    }

#if TRAINZLAB_SURVEYOR_90S1
    private bool SurveyorPanelCovered98 => _svMenuOpen93 || SurveyorDialogBlocksWorld97f11 ||
        _shellSettingsOpen || _driverSettingsOpen || _sourceHelpOpen78 || AchievementsOwnsInput98;

    private void DrawEditorWorldAndChrome98(float width, float height)
    {
        DrawSurveyorTrackmarkNames98(width, height);
        DrawSurveyorCouplers98(width, height);
        DrawSurveyorSplineControls93(width, height);
        DrawSurveyorOriginal93(width, height);
    }

    private void LayoutSurveyorSettingsBackdrop98(float width, float height)
    {
        if (_shellState != ShellStateKind.Surveyor || _surveyorEditor90 is null) return;
        LayoutSurveyorEditor90(width, height);
        _shellControls.Clear();
        _shellPanels.Clear();
    }

    private void LayoutSurveyorShell98(float width, float height)
    {
        LayoutSurveyorEditor90(width, height);
        if (AchievementsOwnsInput98)
        {
            // The dialog gets pointer input while Surveyor still draws its authored tools.
            _shellControls.Clear();
        }
        LayoutSourceAchievements78(width, height);
        LayoutMinimizedWindows98(width, height);
    }
#endif
}
