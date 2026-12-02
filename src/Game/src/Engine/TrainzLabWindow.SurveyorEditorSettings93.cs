#if TRAINZLAB_SURVEYOR_90S1
using System;
using System.IO;
using OpenTK.Mathematics;
using TrainzLab.Engine.Surveyor.EditorIntegration;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private SurveyorAutosave93? _surveyorAutosave93;
    private long _surveyorAutosaveStatus93;
    private void InitializeSurveyorRecovery93(SurveyorEditorSession editor,SurveyorEditorDesktop desktop,SurveyorContent90 content)
    {
        var document=editor.Authoring93.Snapshot();var context=new SurveyorRecoveryContext93(document.RouteId,document.SessionId,document.SourceSha256,document.ClassicLocalSessionId98);
        var owner=new SurveyorAutosave93(Path.Combine(PlayerDataLayout98.Editing(_options.StateDir), "autosaves"),
            context, PlayerDataLayout98.UnmigratedAutosaves(_options.StateDir));
        if(content.Recovery93 is{}metadata)
        {
            metadata.Context.Require(document);editor.MarkRecoveredUnsaved93();
            var state=editor.CaptureRecoveryState93();if(state.FingerprintHash==metadata.FingerprintHash&&content.AuthoringEnvelope93 is{}path)owner.ObserveVerifiedRecovery93(path,state.FingerprintHash);
        }
        desktop.BindRecoveryOwner93(owner);_surveyorAutosave93=owner;_surveyorAutosaveStatus93=0;
    }
    private void TickSurveyorRecovery93()
    {
        if(_surveyorAutosave93 is not{}owner||_surveyorEditor90 is not{}editor||_surveyorDesktop90 is not{}desktop||_shellState!=ShellStateKind.Surveyor)return;
        bool eligible=!editor.HasFault&&!editor.InStroke&&!editor.Authoring93.PreviewActive&&!desktop.ModalOpen&&!desktop.TextEntryActive90&&
            !_surveyorDiscard90&&!_shellSettingsOpen&&!_driverSettingsOpen&&!_pointerRouter.Down&&_surveyorHostCapture90 is null&&!_surveyorPointer90;
        if (eligible) desktop.PublishEditorTools97f11();
        owner.Tick(_surveyorHostWall28.Elapsed.TotalSeconds,desktop.Preferences93.Values.AutosaveIntervalMinutes,editor.ManualSaveGeneration93,eligible,
            editor.CaptureRecoveryState93,(path,metadata)=>editor.SaveRecoveryDirectory93(path,metadata));
        if(owner.StatusRevision!=_surveyorAutosaveStatus93)
        {_surveyorAutosaveStatus93=owner.StatusRevision;if(!editor.HasFault&&(owner.Paused||owner.Status.StartsWith("Autosave recovery written:",StringComparison.Ordinal)))_shellMessage=owner.Status;}
    }
    // Root calls inside the active Shell UI batch, BEFORE generic editor controls
    // and before navigation Help. The port uses the same application clock
    // for its drawn spline rings as for the other Surveyor visual effects.
    private void DrawSurveyorSplineControls93(float width,float height)
    {
        if(_shellState!=ShellStateKind.Surveyor||_surveyorEditor90 is not{HasFault:false} editor||_surveyorDesktop90 is not{}desktop||
            _camera is null||_ui is null||_shellSettingsOpen||_driverSettingsOpen||_surveyorDiscard90||_surveyorNavigationHelp93||ClientSize.X<=0||ClientSize.Y<=0)return;
        var helpers = desktop.VisibleSplineHelpers98;
        bool drawRibbon = desktop.SplineControlsActive93;
        if (helpers == SurveyorEditorDesktop.SplineHelpers98.None && !drawRibbon) return;
        var values=desktop.Preferences93.Values;float angle=(float)SurveyorEditorSettings93.ControlAngle(values.SplinePointRotation,_surveyorHostWall28.Elapsed.TotalSeconds);
        var matrix=_camera.ViewMatrix*_camera.ProjectionMatrix(ClientSize.X/(float)ClientSize.Y);float scale=MathF.Min(width/1258,height/720),radius=6*scale;
        var controls97f10=editor.CaptureSplineControls93();
        if (drawRibbon) DrawSplineRibbon97f10(matrix,width,height);
        if (helpers == SurveyorEditorDesktop.SplineHelpers98.None) return;
        foreach(var point in controls97f10)
        {
            if (!desktop.ShowsSplineControl98(point, _camera.Position, helpers)) continue;
            var anchor = new Vector3((float)point.X, point.RingHeight98, (float)point.Z);
            var clip=Vector4.TransformRow(new Vector4(anchor,1),matrix);if(clip.W<=0)continue;
            var ndc=clip.Xyz/clip.W;if(ndc.Z< -1||ndc.Z>1||ndc.X< -1.3f||ndc.X>1.3f||ndc.Y< -1.3f||ndc.Y>1.3f)continue; // build97-fix10: rings reach past their centre
            float x=(ndc.X+1)*.5f*width,y=(1-ndc.Y)*.5f*height;if(x>=desktop.EditorPanelLeft93+40)continue;
            bool selected = desktop.SelectedTrackPoint93 == point.Id || desktop.TrackChain97f10.Contains(point.Id);
            var tint = SplineIndicatorTint98(point.StretchFlags98, point.KnotFlags98);
            if(DrawSplineRing97f10(matrix,anchor,angle,tint,width,height,desktop.EditorPanelLeft93,out bool ringSubmitted)){}
            else{
            int dots=values.SplineEditingDetail==0?4:12;
            for(int i=0;i<dots;i++){float phase=angle+MathF.Tau*i/dots;float size=(selected?3:2)*scale;_ui.Rect(x+MathF.Cos(phase)*radius-size/2,y+MathF.Sin(phase)*radius-size/2,size,size,tint);}
            }
            if (point.HeightIndicator98 && ringSubmitted)
                DrawSplineHeightIndicators98(matrix,anchor,point.HeightDelta98,_camera.Forward,tint,width,height);
            if(selected&&values.SplineEditingDetail==2)_ui.AndroidText(x+9*scale,y-8*scale,point.Id+" / "+point.IncidentLinks+" source links",tint,scale*.7f);
        }
    }
}
#endif
