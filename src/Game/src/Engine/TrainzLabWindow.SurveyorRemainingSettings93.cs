#if TRAINZLAB_SURVEYOR_90S1
using System;
using System.Text.Json;
using TrainzLab.Engine.Surveyor.EditorIntegration;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    // Dedicated Surveyor declaration. Root/UI own the existing camera's real
    // Tick caller and consume this ONLY in the actual editor state.
    private Func<float>? _readSurveyorCompassSpeed93;
    private bool _surveyorResetHelpDraft93;
    private void BindRemainingSurveyorSettings93()
    {
        _readSurveyorCompassSpeed93??=ReadAppliedSurveyorCompassSpeed93;
        if(_surveyorUiPreferences93 is null||_surveyorUiPreferenceDraft93 is null)
        {_surveyorSettingBindings93.Remove("compass-speed");_surveyorSettingBindings93.Remove("reset-help");_surveyorResetHelpDraft93=false;return;}
        if(!_surveyorSettingBindings93.ContainsKey("compass-speed"))
            _surveyorSettingBindings93["compass-speed"]=new(
                ()=>_surveyorUiPreferenceDraft93?.CompassSpeed??SurveyorEditorSettings93.DefaultCompassSpeed,
                value=>_surveyorUiPreferenceDraft93=(_surveyorUiPreferenceDraft93??throw new InvalidOperationException("No active Surveyor settings draft.")) with{CompassSpeed=checked((int)value)},
                FinishAdditionalSurveyorPreferences93,SurveyorEditorSettings93.MinimumCompassSpeed,SurveyorEditorSettings93.MaximumCompassSpeed,SurveyorEditorSettings93.CompassSpeedStep,
                value=>value.ToString("0",System.Globalization.CultureInfo.InvariantCulture));
        LoadQuickDriveHelpPreferences111();
        if(!_quickDriveHelpPreferenceWritable111||_quickDriveHelpPreferencePath111 is null)
        {_surveyorSettingBindings93.Remove("reset-help");return;}
        if(!_surveyorSettingBindings93.ContainsKey("reset-help"))
            _surveyorSettingBindings93["reset-help"]=new(
                ()=>_surveyorResetHelpDraft93?1:0,value=>_surveyorResetHelpDraft93=value!=0,
                FinishAdditionalSurveyorPreferences93,0,1,1,value=>value!=0?"Reset on Apply":"Off");
    }
    private float ReadAppliedSurveyorCompassSpeed93()
        =>_surveyorDesktop90?.Preferences93.Values.CompassSpeed??_surveyorUiPreferences93?.Values.CompassSpeed??SurveyorEditorSettings93.DefaultCompassSpeed;
    private void FinishRemainingSurveyorSettings93(bool accept)
    {
        if(!accept){_surveyorResetHelpDraft93=false;return;}
        if(!_surveyorResetHelpDraft93)return;
        ResetActualDismissedHelp93();_surveyorResetHelpDraft93=false; // Original GS resets this one-shot checkbox after SetProperties.
    }
    private void ResetActualDismissedHelp93()
    {
        LoadQuickDriveHelpPreferences111();
        if(!_quickDriveHelpPreferenceWritable111||_quickDriveHelpPreferencePath111 is null)
            throw new InvalidOperationException("Dismissed-help reset refused by the actual preference owner; existing file preserved.");
        bool saved=false;
        SurveyorHelpReset93.Apply(_quickDriveHiddenHelp111,()=>saved=SaveQuickDriveHelpPreferences111(),()=>
        {
            if(!saved||_quickDriveHelpPreferenceBytes111 is null)return false;
            using var document=JsonDocument.Parse(_quickDriveHelpPreferenceBytes111);
            return document.RootElement.GetProperty("schema").GetString()=="source-help-popups111/1"&&document.RootElement.GetProperty("hidden").GetArrayLength()==0;
        });
        _quickDriveTipsDismissed=false;_quickDriveTipDontShow111=false;
        // Do NOT close an active modal, erase tutorial/achievement progress,
        // reset first-show rule lifecycle or manufacture a popup request.
    }
}
#endif
