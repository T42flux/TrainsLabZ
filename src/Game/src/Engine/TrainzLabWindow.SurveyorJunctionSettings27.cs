#if TRAINZLAB_SURVEYOR_90S1
using System;
using TrainzLab.Engine.Surveyor.EditorIntegration;
namespace TrainzLab.Engine;
public sealed partial class TrainzLabWindow
{
    private void BindSurveyorJunctionSetting27()
    {
        const string key="automatic-junction-placement";
        if(_surveyorUiPreferences93 is null||_surveyorUiPreferenceDraft93 is null){_surveyorSettingBindings93.Remove(key);return;}
        if(_surveyorSettingBindings93.ContainsKey(key))return;
        _surveyorSettingBindings93[key]=new(
            ()=>(_surveyorUiPreferenceDraft93?.AutomaticJunctionPlacement??SurveyorEditorSettings93.DefaultAutomaticJunctionPlacement)?1:0,
            value=>_surveyorUiPreferenceDraft93=(_surveyorUiPreferenceDraft93??throw new InvalidOperationException("No active Surveyor settings draft.")) with{AutomaticJunctionPlacement=value!=0},
            FinishAdditionalSurveyorPreferences93,0,1,1,value=>value!=0?"On":"Off");
        // Apply persists the ordinary shared draft. AuthorJunctionTrack27 reads
        // the owning editor's APPLIED preference on actual Create/Connect only;
        // Cancel and unsaved drafts cannot change native authoring behavior.
    }
}
#endif
