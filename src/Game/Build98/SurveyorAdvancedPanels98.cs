#if TRAINZLAB_SURVEYOR_90S1
namespace TrainzLab.Engine.Surveyor.EditorIntegration;

public sealed partial class SurveyorEditorDesktop
{
    // Surveyor/Groups.txt egroup declarations 0,1 / 4,5 / 6,7 / 6,8.
    private float AdvancedFrameHeight98(SurveyorOriginalGroup93 group) => group.Com switch
    {
        "M_TP" => 310,
        "M_OB" => 100,
        "M_TK" when TrackMode96 == 0 => 124,
        "M_TK" when TrackMode96 == 2 => 70,
        _ => 0
    };

    private void LayoutAdditionalTrackTools98(float panelLeft, float top, float width, Visual93 visual, Hit93 hit)
    {
        // Keep the authored Track or Trackmark frame at the screen edge. The port's
        // additional operations stay in a companion frame clear of it and the tabs.
        float left = panelLeft - width - 4;
        visual("panel", left, top, width, 54);
        hit("sv93-port:panel-block", left, top, width, 54, null);

        void Button(string id, string label, float x, float y, float w, Action run, bool on = false)
        {
            // Build 98: the shared texture 6291 wide button (on while selected, hovered or held) and a label fitted
            // inside the button's rim ("Connect" ran over the 58-unit face).
            visual("sv98-text-button", x, y, w, 22, null, id, on);
            visual("textfit98", x + 6, y + 3, w - 12, 16, null, label);
            hit(id, x, y, w, 22, run, true, on);
        }

        void ToolButton(string id, string label, float x, SurveyorEditorTool tool)
            => Button(id, label, x, top + 4, 58, () => { ClearTrackDraft90(); SetTool(tool); }, Tool == tool);

        ToolButton("sv93-port:connect", "Connect", left + 6, SurveyorEditorTool.TrackConnect);
        ToolButton("sv93-port:disconnect", "Split", left + 66, SurveyorEditorTool.TrackDisconnect);
        ToolButton("sv93-port:curve", "Curve", left + 126, SurveyorEditorTool.TrackCurve);
        Button("sv93-port:finish", "Finish", left + 126, top + 28, width - 132, ClearTrackDraft90);
    }
}
#endif
