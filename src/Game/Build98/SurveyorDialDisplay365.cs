#if TRAINZLAB_SURVEYOR_90S1
namespace TrainzLab.Engine.Surveyor.EditorIntegration;

internal readonly record struct SurveyorMarkedDialFrame365(float KnobPhase, float MarkPhase)
{
    // ANG1 IDial::Draw uses the prior display phase for the knob matrix.
    // It then advances +0x11c toward the input's +0x120 before selecting slot 3/4.
    internal static SurveyorMarkedDialFrame365 Advance(float before, float target) =>
        new(before, before + (target - before) * .2f);

    internal bool Lights(float phase) => phase <= (MarkPhase - .5f) * 1.02f + .5f;
}

public sealed partial class SurveyorEditorDesktop
{
    private readonly Dictionary<SurveyorOriginalElement93, SurveyorMarkedDialFrame365> _markedDialFrames365 = new();
    private bool _sampleDialPaint365;

    internal void BeginSurveyorDialPaint365() => _sampleDialPaint365 = true;

    private void SnapSurveyorMarkedDial365(SurveyorOriginalElement93 element, float phase)
    {
        if (element.Marks is { Length: >= 4 })
            _markedDialFrames365[element] = new(phase, phase);
    }

    private SurveyorMarkedDialFrame365 SurveyorMarkedDial365(SurveyorOriginalElement93 element,
        float target, bool paint)
    {
        if (!_markedDialFrames365.TryGetValue(element, out var frame)) frame = new(target, target);
        if (paint) _markedDialFrames365[element] = frame = SurveyorMarkedDialFrame365.Advance(frame.MarkPhase, target);
        return frame;
    }
}
#endif
