#if TRAINZLAB_SURVEYOR_90S1
namespace TrainzLab.Engine.Surveyor.EditorIntegration;

public sealed partial class SurveyorEditorDesktop
{
    private float _drawerOffset98, _advancedPhase350;
    private (int Start, int Count) _drawerVisualRange98;
    private SurveyorOriginalVisual93[] _closingDrawer98 = Array.Empty<SurveyorOriginalVisual93>();
    private float _closingShift98, _closingWidth98;
    private int _closingDrawerGroup98 = -1;
    private float _closingTabLeft98;
    internal bool DrawerSettled98 => _drawerOffset98 == 0 && _closingDrawer98.Length == 0;

    private void ChangeDrawer98(int next)
    {
        if (next == _group93) return;
        if (ActiveGroup93 is { } prior && _drawerVisualRange98.Count > 0)
        {
            _closingDrawer98 = _visuals93.GetRange(_drawerVisualRange98.Start, _drawerVisualRange98.Count).ToArray();
            _closingWidth98 = MathF.Max(0, (prior.W - _drawerOffset98) * UiDensity93);
            _closingShift98 = 0f;
            _closingDrawerGroup98 = _group93;
            _closingTabLeft98 = OriginalPanelLeft93 - 32 * UiDensity93;
        }
        _drawerVisualRange98 = default;
        _drawerOffset98 = next >= 0 && next < Groups93.Length ? Groups93[next].W + 1 : 0f;
    }

    internal void AdvanceDrawer98(float seconds)
    {
        // ANG1 0x70abec advances the right-hand group toward its target by
        // min(1, elapsed * 5) and snaps the last unit at the open edge.
        float blend = Math.Clamp(seconds * 5f, 0f, 1f);
        float advancedTarget = _advanced93 ? 1f : -.01f;
        _advancedPhase350 += (advancedTarget - _advancedPhase350) * blend;
        if (!_advanced93 && _advancedPhase350 < .001f) _advancedPhase350 = -.01f;
        _drawerOffset98 += -_drawerOffset98 * blend;
        if (_drawerOffset98 < 1f) _drawerOffset98 = 0f;
        if (_closingDrawer98.Length != 0)
        {
            _closingShift98 += (_closingWidth98 + UiDensity93 - _closingShift98) * blend;
            if (_closingShift98 >= _closingWidth98)
            {
                _closingDrawer98 = Array.Empty<SurveyorOriginalVisual93>();
                _closingDrawerGroup98 = -1;
            }
        }
    }

    private void LayoutClosingDrawer98()
    {
        foreach (var visual in _closingDrawer98)
            _visuals93.Add(visual with { X = visual.X + _closingShift98 });
    }

    private float DrawerTabLeft98(int group, bool active, float panel, float closed, float density) =>
        active ? panel - 32 :
        group == _closingDrawerGroup98 ? MathF.Min(closed, (_closingTabLeft98 + _closingShift98) / density) : closed;
}
#endif
