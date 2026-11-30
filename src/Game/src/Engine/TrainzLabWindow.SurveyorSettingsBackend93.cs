#if TRAINZLAB_SURVEYOR_90S1
using System;
using TrainzLab.Engine.Surveyor.EditorIntegration;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private bool _additionalSurveyorPreferencesBound93;
    private static readonly string[] AdditionalSurveyorSettingKeys93={"context-information","last-used-assets","spline-rotation","spline-detail","autosave","show-compass"};
    // The existing Shell update calls UpdateSurveyorEnvironment28 every frame,
    // including Settings. Register actual bindings there without a competing
    // SettingsUi supplier or a dependency on opening a route first.
    private void BindAdditionalSurveyorSettings93()
    {
        // Root declares/consumes this callback only in real editor state. Never
        // expose an unsaved Settings draft to the live compass renderer/input.
        _readSurveyorShowCompass93??=ReadAppliedSurveyorShowCompass93;
        BindRemainingSurveyorSettings93();
        BindSurveyorThumbstickSettings93();
        BindSurveyorJunctionSetting27();
        if(_surveyorUiPreferences93 is null||_surveyorUiPreferenceDraft93 is null)
        {
            foreach(string key in AdditionalSurveyorSettingKeys93)_surveyorSettingBindings93.Remove(key);
            _additionalSurveyorPreferencesBound93=false;return;
        }
        if(_additionalSurveyorPreferencesBound93&&_surveyorSettingBindings93.ContainsKey("context-information")&&_surveyorSettingBindings93.ContainsKey("last-used-assets")&&_surveyorSettingBindings93.ContainsKey("spline-rotation")&&_surveyorSettingBindings93.ContainsKey("spline-detail")&&_surveyorSettingBindings93.ContainsKey("autosave")&&_surveyorSettingBindings93.ContainsKey("show-compass"))return;
        _surveyorSettingBindings93["context-information"]=new(
            ()=>_surveyorUiPreferenceDraft93?.LimitContextualInformation==true?1:0,
            value=>_surveyorUiPreferenceDraft93=(_surveyorUiPreferenceDraft93??throw new InvalidOperationException("No active Surveyor settings draft.")) with{LimitContextualInformation=value!=0},
            FinishAdditionalSurveyorPreferences93,0,1,1,value=>value!=0?"On":"Off");
        _surveyorSettingBindings93["last-used-assets"]=new(
            ()=>_surveyorUiPreferenceDraft93?.DefaultToLastUsedAssets==true?1:0,
            value=>_surveyorUiPreferenceDraft93=(_surveyorUiPreferenceDraft93??throw new InvalidOperationException("No active Surveyor settings draft.")) with{DefaultToLastUsedAssets=value!=0},
            FinishAdditionalSurveyorPreferences93,0,1,1,value=>value!=0?"On":"Off");
        _surveyorSettingBindings93["spline-rotation"]=new(
            ()=>_surveyorUiPreferenceDraft93?.SplinePointRotation==true?1:0,
            value=>_surveyorUiPreferenceDraft93=(_surveyorUiPreferenceDraft93??throw new InvalidOperationException("No active Surveyor settings draft.")) with{SplinePointRotation=value!=0},
            FinishAdditionalSurveyorPreferences93,0,1,1,value=>value!=0?"On":"Off");
        _surveyorSettingBindings93["spline-detail"]=new(
            ()=>_surveyorUiPreferenceDraft93?.SplineEditingDetail??SurveyorEditorSettings93.DefaultSplineDetail,
            value=>_surveyorUiPreferenceDraft93=(_surveyorUiPreferenceDraft93??throw new InvalidOperationException("No active Surveyor settings draft.")) with{SplineEditingDetail=checked((int)value)},
            FinishAdditionalSurveyorPreferences93,SurveyorEditorSettings93.MinimumSplineDetail,SurveyorEditorSettings93.MaximumSplineDetail,1,value=>SurveyorEditorSettings93.SplineDetailLabel(checked((int)value)));
        _surveyorSettingBindings93["autosave"]=new(
            ()=>_surveyorUiPreferenceDraft93?.AutosaveIntervalMinutes??SurveyorEditorSettings93.DefaultAutosaveMinutes,
            value=>_surveyorUiPreferenceDraft93=(_surveyorUiPreferenceDraft93??throw new InvalidOperationException("No active Surveyor settings draft.")) with{AutosaveIntervalMinutes=checked((int)value)},
            FinishAdditionalSurveyorPreferences93,SurveyorEditorSettings93.MinimumAutosaveMinutes,SurveyorEditorSettings93.MaximumAutosaveMinutes,SurveyorEditorSettings93.AutosaveStepMinutes,value=>SurveyorEditorSettings93.AutosaveLabel(checked((int)value)));
        _surveyorSettingBindings93["show-compass"]=new(
            ()=>(_surveyorUiPreferenceDraft93?.ShowCompass??SurveyorEditorSettings93.DefaultShowCompass)?1:0,
            value=>_surveyorUiPreferenceDraft93=(_surveyorUiPreferenceDraft93??throw new InvalidOperationException("No active Surveyor settings draft.")) with{ShowCompass=value!=0},
            FinishAdditionalSurveyorPreferences93,0,1,1,value=>value!=0?"On":"Off");
        _additionalSurveyorPreferencesBound93=true;
    }
    private bool ReadAppliedSurveyorShowCompass93()
    {
        // An active editor's existing owner is authoritative even if a global
        // Settings dialog had previously loaded a separate Main-menu owner.
        return _surveyorDesktop90?.Preferences93.Values.ShowCompass??_surveyorUiPreferences93?.Values.ShowCompass??SurveyorEditorSettings93.DefaultShowCompass;
    }
    private void FinishAdditionalSurveyorPreferences93(bool accept)
    {
        if(!accept){_surveyorUiPreferenceDraft93=_surveyorUiPreferences93?.BeginEdit();FinishRemainingSurveyorSettings93(false);return;}
        var owner=_surveyorUiPreferences93??throw new InvalidOperationException("No Surveyor preferences owner.");
        var draft=_surveyorUiPreferenceDraft93??throw new InvalidOperationException("No Surveyor preference draft.");
        // Current UI applies the shared draft centrally first. This fallback
        // preserves actual persistence if callback ordering changes, once only.
        if(draft!=owner.Values)owner.Apply(draft);
        FinishRemainingSurveyorSettings93(true);
    }
}
#endif
