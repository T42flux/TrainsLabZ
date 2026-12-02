#if TRAINZLAB_SURVEYOR_90S1
using OpenTK.Mathematics;
using TrainzLab.Engine.Surveyor.EditorIntegration;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private static readonly float[] SurveyorExitPillX98 = { 125, 574, 838 };
    private static readonly string[] SurveyorExitPillIds98 = { "editor-host:discard", "editor-host:save-exit", "editor-host:continue" };
    private static readonly string[] SurveyorExitPillLabels98 = { "Don't Save", "Save", "Cancel" };
    private string? _svExitEnvelope98;
    private Action? _svExitAfterSave98;
    private bool _svExitWaitingForManual98;

    private void ClearSurveyorExitSave98()
    {
        _svExitEnvelope98=null;
        _svExitAfterSave98=null;
        if (!_svExitWaitingForManual98) return;
        _svExitWaitingForManual98=false;
        _surveyorDiscard90=_surveyorWindowClose90=false;
        _surveyorReopen90=null;
        _surveyorDesktop90?.SetModal(false);
    }

    private void CancelSurveyorExit98()
    {
        _svExitWaitingForManual98=false;
        ClearSurveyorExitSave98();
        _surveyorDiscard90=_surveyorWindowClose90=false;
        _surveyorReopen90=null;
        _surveyorDesktop90?.SetModal(false);
    }

    private bool HoldSurveyorExitForManualSave98(SurveyorEditorSession editor, bool closeWindow, string? reopen = null)
    {
        if (_svExitWaitingForManual98)
        {
            if (closeWindow) _svExitAfterSave98=() => CompleteCleanSurveyorExit98(editor,true);
            return true;
        }
        if (_svExitEnvelope98 is not null) return true;
        if (_svLatestManualSave98 is not { Published: null } pending ||
            pending.Generation != editor.ManualSaveGeneration93 || _surveyorDesktop90 is not { } desktop)
            return false;
        _svExitWaitingForManual98=true;
        _surveyorDiscard90=true;
        _surveyorWindowClose90=closeWindow;
        desktop.SetModal(true);
        _svExitEnvelope98=pending.Envelope;
        _svExitAfterSave98=() => CompleteCleanSurveyorExit98(editor,closeWindow,reopen);
        _shellMessage="Finishing the saved session publication...";
        return true;
    }

    private void CompleteCleanSurveyorExit98(SurveyorEditorSession editor, bool closeWindow, string? reopen = null)
    {
        if (!ReferenceEquals(_surveyorEditor90,editor) || editor.HasFault || editor.HasUnsavedChanges) return;
        if (reopen is not null)
        {
            ReopenRequestedSurveyor98(reopen);
            return;
        }
        _closedRosworthGeometry97f11=editor.CaptureDriverGeometry97f11();
        SetShellState(ShellStateKind.MainMenu,"close-source-editor");
        if (closeWindow) Close();
    }

    private void ReopenRequestedSurveyor98(string path)
    {
        try { ReopenSurveyorBundle90(path); }
        catch (Exception error) when (SurveyorInputFailure90(error))
        {
            CancelSurveyorExit98();
            ReportSurveyorDriverError98("Editor entry refused: ",error);
        }
    }

    private static (float X, float Y, float Scale) SurveyorExitFrame98(float width, float height)
    {
        float scale = MathF.Min(width / 3020, height / 1440);
        return ((width - 1198 * scale) / 2, (height - 463 * scale) / 2, scale);
    }

    private void LayoutSurveyorExit98(float width, float height, SurveyorEditorDesktop desktop)
    {
        var (x, y, scale) = SurveyorExitFrame98(width, height);
        desktop.UiDensity93 = SurveyorOriginalDensity93(width);
        desktop.Layout(width,height);
        void Exit()
        {
            if (_surveyorReopen90 is { } reopen) { ReopenRequestedSurveyor98(reopen); return; }
            bool close = _surveyorWindowClose90;
            _surveyorDiscardAuthorized90 = true;
            SetShellState(ShellStateKind.MainMenu, "editor-confirmed-exit");
            if (close) Close();
        }
        void Save()
        {
            if (_svExitEnvelope98 is not null || _surveyorEditor90 is not { HasFault: false }) return;
            desktop.SetModal(false);
            string? envelope=SaveSurveyorCopy98();
            desktop.SetModal(true);
            if (envelope is null) return;
            if (_surveyorCurrentContent90 is { RouteOnly98: true } || IsHighlandEditorCheckpoint98()) { Exit(); return; }
            _svExitEnvelope98=envelope;
            _svExitAfterSave98=Exit;
        }
        Action[] actions = { Exit, Save, CancelSurveyorExit98 };
        for (int i = 0; i < actions.Length; i++)
            AddControl(new UiControl
            {
                Id = SurveyorExitPillIds98[i], Text = SurveyorExitPillLabels98[i], HitOnly = true,
                Enabled = i == 2 || !_svExitWaitingForManual98 &&
                    (i != 1 || _svExitEnvelope98 is null && _surveyorEditor90 is { HasFault: false }),
                X = x + SurveyorExitPillX98[i] * scale, Y = y + 260 * scale,
                W = 217 * scale, H = 59 * scale, OnClick = actions[i]
            });
        AddControl(new UiControl
        {
            Id = "editor-host:exit-close98", HitOnly = true, X = x + 1125 * scale,
            Y = y + 14 * scale, W = 48 * scale, H = 48 * scale, OnClick = CancelSurveyorExit98
        });
    }

    private void DrawSurveyorExit98(float width, float height)
    {
        var (x, y, scale) = SurveyorExitFrame98(width, height);
        _ui!.Rect(0,0,width,height,new Vector4(0,0,0,.5f));
        NativeInsetDialogFrame(x, y, 1198 * scale, 463 * scale, 2.4f * scale);
        NativeNoEntryIcon(x + 114 * scale, y + 144 * scale, 77 * scale);
        bool replace = _surveyorReopen90 is not null;
        string question = replace ? "Save changes before opening the selected route?" :
            "Do you wish to save changes before leaving Surveyor?";
        if (_svExitWaitingForManual98)
            _ui.AndroidText(x + 213 * scale, y + 143 * scale,"Finishing the saved session publication...",Vector4.One,2.4f*scale);
        else
        {
            _ui.AndroidText(x + 213 * scale, y + 143 * scale,question,Vector4.One,2.4f*scale);
            _ui.AndroidText(x + 213 * scale, y + 182 * scale,"Unsaved changes will be lost.",Vector4.One,2.4f*scale);
        }
        for (int i = 0; i < SurveyorExitPillIds98.Length; i++)
        {
            var control = _shellControls.FirstOrDefault(c => c.Id == SurveyorExitPillIds98[i]);
            if (control is null) continue;
            NativePill(control.X, control.Y, control.W, control.H, scale,
                _surveyorHostCapture90 == control.Id ? 1.1f : 1f);
            float textWidth = _ui.AndroidTextWidth(control.Text,2.4f*scale);
            _ui.AndroidText(control.X + (control.W - textWidth) / 2, control.Y + 12 * scale,
                control.Text, control.Enabled ? Vector4.One : new Vector4(.5f, .5f, .5f, 1),
                2.4f * scale);
        }
        NativeStandardDialogButton("editor-host:exit-close98", x + 1125 * scale, y + 14 * scale, 48 * scale, 96);
    }
}
#endif
