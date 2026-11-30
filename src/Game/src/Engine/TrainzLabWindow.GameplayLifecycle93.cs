namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    // The final EndScenario fade belongs to Driver, never the menu that follows.
    // Call before ShellUnloadWorld's early return so repeated/partial teardown is safe.
    private void ResetGameplayPresentation93()
    {
        _objectiveNavigationSnapshot93 = Array.Empty<SessionNavigationView93>();
        _compiledEndSessionAt83 = null;
        _compiledRestartPromptAt83 = null;
        _compiledRestartBrowser83 = null;
        _compiledRestartRequested83 = false;
        _compiledPresentationHost83 = null;
        _compiledFadeOverlay83 = new();
        _compiledHudPanels83.Clear();
        _compiledWindowCompletions83.Clear();
        _compiledCustomHud83 = _compiledCabHud83 = true;
        _compiledControlModeLocked83 = _compiledDerailModeLocked83 = false;
        _compiledControlSelectionCheckpoint83 = null;
        ResetTutorialFlash111();
    }
}
