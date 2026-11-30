namespace TrainzLab.Engine;

/// <summary>build94 Create Route (Routes browser): opens the Surveyor on the selected route in route
/// scope as "New Route" (same model as build93-fix1 Create Session); Save publishes it as the
/// player's own route edit, installed routes stay protected.</summary>
public sealed partial class TrainzLabWindow
{
    private bool _surveyorCreateRoute94;
#if TRAINZLAB_SURVEYOR_90S1
    private void BeginSurveyorCreateRoute94()
    {
        _surveyorCreateSession93 = false;
        _surveyorCreateRoute94 = true; BeginSurveyor90(true);
        if (_surveyorPending90 is null) _surveyorCreateRoute94 = false;
    }
    private void ApplySurveyorCreateRoute94()
    {
        if (!_surveyorCreateRoute94 || _surveyorEditor90 is not { } editor) return;
        _surveyorCreateRoute94 = false;
        try
        {
            editor.Authoring93.SetProperties(global::TrainzLab.Engine.Surveyor.EditorIntegration.SurveyorScope93.Route, new("New Route", ""));
            string from = _shellRoute?.Name ?? "the selected route";
            _shellMessage = "New Route started from " + from + "; Save publishes it as your own route.";
        }
        catch (Exception error) when (error is InvalidOperationException or InvalidDataException or ArgumentException)
        { _shellMessage = "New route name not applied: " + error.Message; }
    }
#endif
}
