#if TRAINZLAB_SURVEYOR_90S1
using OpenTK.Mathematics;

namespace TrainzLab.Engine;

/// <summary>build97-fix4 (user: "environment tab on top right is always there, which it shouldn't"). In the original
/// Surveyor the "Environment" button on the top bar is the MINIMIZED Environment window: a minimized Trainz window becomes a
/// top-bar tab (Surveyor-reference/Environment/Screenshot_2026-10-20-20-19-01-932 shows it while the Topology tools are used;
/// Track-and-Junctions/Screenshot_2026-09-30-17-18-36-953 has no such tab). The Environment window now has the original
/// minimize button left of its close X; minimizing keeps its state, frees the editor (not modal) and shows the tab; the tab or
/// Main menu > Edit Environment restores it; closing it (X / tick) removes the tab. Leaving the Surveyor drops it.</summary>
public sealed partial class TrainzLabWindow
{
    private SvDialog96? _svEnvironmentMinimized97f4;
    private object? _svEnvironmentMinimizedDesktop97f4;

    /// <summary>The minimized Environment window of the current Surveyor session, if any.</summary>
    private SvDialog96? MinimizedSurveyorEnvironment97f4
    {
        get
        {
            if (_svEnvironmentMinimized97f4 is not null && !ReferenceEquals(_svEnvironmentMinimizedDesktop97f4, _surveyorDesktop90))
            { _svEnvironmentMinimized97f4 = null; _svEnvironmentMinimizedDesktop97f4 = null; }
            return _svEnvironmentMinimized97f4;
        }
    }

    private void MinimizeSurveyorEnvironment97f4()
    {
        if (_svDialog96 is not { } dialog || dialog.Def.Name != "EditWorld") return;
        dialog.Focus = null;
        _svEnvironmentMinimized97f4 = dialog; _svEnvironmentMinimizedDesktop97f4 = _surveyorDesktop90;
        _svDialog96 = null; _svDialogDrag96 = null;
        try { _surveyorDesktop90?.SetModal(false); } catch (Exception error) when (SurveyorInputFailure90(error)) { _shellMessage = error.Message; }
    }

    private void RestoreSurveyorEnvironment97f4()
    {
        if (MinimizedSurveyorEnvironment97f4 is not { } dialog || SurveyorDialogBlocksWorld97f11) return;
        _svEnvironmentMinimized97f4 = null; _svEnvironmentMinimizedDesktop97f4 = null;
        ShowSurveyorDialog96(dialog);
    }

    /// <summary>Main menu > Edit Environment: restore the minimized window instead of opening a second one.</summary>
    private void OpenOrRestoreSurveyorEnvironment97f4()
    {
        if (_svDialog96 is { Def.Name: "EditWorld" }) return;
        if (MinimizedSurveyorEnvironment97f4 is not null) RestoreSurveyorEnvironment97f4();
        else OpenSurveyorDialog96("EditWorld", null);
    }
}
#endif
