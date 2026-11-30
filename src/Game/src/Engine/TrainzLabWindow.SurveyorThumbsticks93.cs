#if TRAINZLAB_SURVEYOR_90S1
using System;
using OpenTK.Mathematics;
using TrainzLab.Engine.Surveyor.EditorIntegration;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    // UI is the sole touch/paint owner and registers its actual producer. The
    // backend declares this field once; no shared UI source copy is needed.
    // Producer must return ZERO after release/cancel/focus/modal/close, and must
    // not allocate or read Driver/F20 state. Move:+Xright/+Yforward; Look:+Xright/+Ydown.
    private Func<(Vector2 Move,Vector2 Look)>? _surveyorThumbstickProducer93;
    private Action? _cancelSurveyorThumbsticks93;
    private void CancelSurveyorThumbsticks93()=>_cancelSurveyorThumbsticks93?.Invoke();
    private bool ReadAppliedSurveyorThumbsticks93()
        =>_surveyorDesktop90?.Preferences93.Values.ThumbstickNavigation??_surveyorUiPreferences93?.Values.ThumbstickNavigation??false;
    private void BindSurveyorThumbstickSettings93()
    {
        if(_surveyorUiPreferences93 is null||_surveyorUiPreferenceDraft93 is null||_surveyorThumbstickProducer93 is null||_cancelSurveyorThumbsticks93 is null)
        {_surveyorSettingBindings93.Remove("thumbsticks");return;}
        if(!_surveyorSettingBindings93.ContainsKey("thumbsticks"))
            _surveyorSettingBindings93["thumbsticks"]=new(
                ()=>_surveyorUiPreferenceDraft93?.ThumbstickNavigation==true?1:0,
                value=>_surveyorUiPreferenceDraft93=(_surveyorUiPreferenceDraft93??throw new InvalidOperationException("No active Surveyor settings draft.")) with{ThumbstickNavigation=value!=0},
                FinishAdditionalSurveyorPreferences93,0,1,1,value=>value!=0?"On":"Off");
    }
    private void ReadActualSurveyorThumbsticks93(ref Vector3 movement,float seconds)
    {
        if(_camera is null||!ReadAppliedSurveyorThumbsticks93()||_surveyorThumbstickProducer93 is not{}producer){CancelSurveyorThumbsticks93();return;}
        var axes=producer();movement+=SurveyorThumbstickNavigation93.Movement(_camera,axes.Move);
        Vector2 look=SurveyorThumbstickNavigation93.LookDelta(axes.Look,seconds);
        if(look!=Vector2.Zero)_camera.ApplyMouseDelta(look.X,look.Y);
    }
}
#endif
