using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    // Backend supplies the APPLIED value from its existing shared preference
    // owner. A Settings draft never changes this live visual before Apply.
    private Func<bool>? _readSurveyorShowCompass93;
    private bool _editorCompassWasVisible93;
    private bool EditorCompassOwner93
    {
        get
        {
#if TRAINZLAB_SURVEYOR_90S1
            return _shellState==ShellStateKind.Surveyor&&_surveyorEditor90 is{HasFault:false};
#else
            return false;
#endif
        }
    }
    private bool EditorCompassVisible93=>EditorCompassOwner93&&(_readSurveyorShowCompass93?.Invoke()??true);

    private void RefreshEditorCompass93()
    {
#if TRAINZLAB_SURVEYOR_90S1
        if (!EditorCompassVisible93 || _camera is null || ClientSize.X <= 0 || ClientSize.Y <= 0)
        {
            _editorCompassWasVisible93 = false;
            return;
        }
        if (!_svRoam96.IsAdopted) return;

        // Native 0x3e5f74 draws at the desired ground pivot with a one-second
        // navigation fade. Camera easing must not re-arm that fade.
        Vector3 pivot = _svRoam96.DesiredGroundPivot;
        Vector3 placed = _freeRoamCompass.Position;
        bool groundChanged = TerrainHeightAt(pivot.X, pivot.Z) is float floor &&
            MathF.Abs(floor + _freeRoamCompass.GroundLift - placed.Y) > .0001f;
        bool reveal = !_editorCompassWasVisible93 || !_freeRoamCompass.Placed;
        if (reveal || placed.X != pivot.X || placed.Z != pivot.Z || groundChanged)
            // On mobile the display switch gates painting, while the shared
            // navigation timer retains the time last written by an input.
            PlaceFreeRoamCompassWorldAt98(pivot, refreshFade: reveal && !OperatingSystem.IsAndroid());
        _editorCompassWasVisible93 = true;
#endif
    }
}
