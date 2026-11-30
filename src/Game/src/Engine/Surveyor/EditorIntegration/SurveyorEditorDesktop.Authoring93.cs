#if TRAINZLAB_SURVEYOR_90S1
using System;
using TrainzLab.Engine.Surveyor.SceneIntegration;

namespace TrainzLab.Engine.Surveyor.EditorIntegration;

public sealed partial class SurveyorEditorDesktop
{
    public SurveyorAuthoring93 Authoring93=>_editor.Authoring93;
    private SurveyorAutosave93? _recoveryOwner93;
    private System.Collections.Generic.IReadOnlyList<SurveyorRecoveryRow93> _recoveryRows93=Array.Empty<SurveyorRecoveryRow93>();
    private string? _listedRecovery93;
    private bool _recoveryListed93;
    public uint? SelectedTrackPoint93=>_trackPoint18;
    public float EditorPanelLeft93=>_panelLeft;
    public bool SplineControlsActive93=>(_panel90==Panel90.Track||_panel90==Panel90.Objects&&SplineMode96)&&!_authoringOpen93; // build97-fix10: + Objects spline mode
    public void BindRecoveryOwner93(SurveyorAutosave93 owner){_recoveryOwner93=owner;_recoveryListed93=false;_recoveryRows93=Array.Empty<SurveyorRecoveryRow93>();}
    private void AppendRecoveryControls93(System.Collections.Generic.List<TrainzLab.Engine.Surveyor.ManagedS1.SurveyorS1Control> controls,float width,float height)
    {
        if(_panel90!=Panel90.Files||_recoveryOwner93 is not{}owner)return;float scale=MathF.Min(width/1258,height/720);
        void Refresh()
        {
            try{_recoveryRows93=owner.ListRecoveries();}
            catch(Exception error)when(InputError(error)||error is UnauthorizedAccessException){_recoveryRows93=Array.Empty<SurveyorRecoveryRow93>();Status="Recovery list unavailable; existing files preserved: "+error.Message;}
            _listedRecovery93=owner.LastRecoveryPath;_recoveryListed93=true;
        }
        if(!_recoveryListed93||_listedRecovery93!=owner.LastRecoveryPath)Refresh();
        void Button(string id,string label,float y,Action action,bool enabled=true)
        {controls.Add(new(id,label,12*scale,y*scale,650*scale,30*scale,enabled&&!_modal,false));if(enabled&&!_modal)_actions[id]=()=>{Cancel();EndTextEntry90();action();};}
        Button("editor-recovery-refresh93","Refresh autosave recoveries",138,Refresh);
        Button("editor-recovery-retry93","Retry paused autosave",172,owner.Retry,owner.Paused);
        int index=0;foreach(var row in _recoveryRows93.Take(3))
        {var selected=row;Button("editor-recovery-open93-"+index,"Recovery "+row.Utc.ToString("u")+(row.Error is null?"":" — "+row.Error),214+index++*34,()=>RequestedOpenBundle90=owner.RequireRecoveryForOpen(selected.Path),row.Error is null);}
        if(_editor.RecoveryNeedsManualSave93)Button("editor-recovery-unsaved93","Recovered work is unsaved: Save a manual copy before leaving.",342,()=>{},false);
        if(owner.Status.Length>0)Button("editor-recovery-status93",owner.Status,382,()=>{},false);
    }
    public string RuleMetadataStatus93=>_editor.RuleMetadataStatus93;
    public void BindAuthoringRuleMetadata93()=>_editor.BindAuthoringRuleMetadata93();
    public void RebindLegacyNavigationMarkers93(System.Collections.Generic.IReadOnlyDictionary<string,string> actualTargetKeysByMarkerId)=>_editor.RebindLegacyNavigationMarkers93(actualTargetKeysByMarkerId);
    public SurveyorPreferences93 Preferences93=>_editor.Preferences93??throw new InvalidOperationException("Surveyor preferences are not bound.");
    public void BindPreferences93(SurveyorPreferences93 preferences){_editor.BindPreferences93(preferences);RestoreLastSceneryAsset93();}
    private void RestoreLastSceneryAsset93()
    {
        var saved = _editor.Preferences93?.Values;
        if (saved?.DefaultToLastUsedAssets != true) saved = null;
        if (OriginalMode93 || _trackAsset18 is null) RestoreSplinePalette98(saved);
        if (saved is null) return;
        if (Asset is null && PaletteKey98(saved.LastSceneryContent,saved.LastSceneryPackedUser) is { } scenery &&
            _editor.Palette.Any(asset=>asset.Key==scenery)) Asset=scenery;
        if (_paintAsset18 is null && PaletteKey98(saved.LastGroundContent,saved.LastGroundPackedUser) is { } ground &&
            _editor.GroundPalette18.Contains(ground)) _paintAsset18=ground;
    }
    private string ContextInformation93(string text)=>_editor.Preferences93?.Values.LimitContextualInformation==true?"":text;
    /// <summary>Use the exact fitted terrain hit already used by native placement.
    /// No flat-plane or supplied screen-coordinate destination is saved.</summary>
    public bool PlaceNavigationMarker93(SurveyorWorldRay actualRay,string id,string objectiveId,string sourceRuleKey,
        SurveyorNavigationIcon93 icon,string targetEntityId,string completionAssociation)
    {
        if(_modal||!SessionScope)return false;CancelNativePointer93();if(Ground(actualRay) is null){Status="No current terrain hit; marker placement remains armed.";return false;}
        var target=Authoring93.CanonicalNavigationTargetLocation93(targetEntityId)??throw new InvalidOperationException("Choose a source-backed canonical target; a terrain position is not an object identity.");
        Authoring93.UpsertMarker(new(id,objectiveId,sourceRuleKey,icon,target.X,target.Y,target.Z,targetEntityId,completionAssociation));return true;
    }
    public static string NavigationHelp93=>"In Session tools choose a navigation icon, select its source objective rule and completion association, then place it on the route. Edit its destination or target in Properties and save the session. Forward/left/right guide direction; Stop marks a stopping objective; Turnaround requests reversal; Load/Unload mark cargo operations; Couple/Decouple mark consist operations. The marker follows the real objective and disappears when that objective completes; placing an icon does not complete the objective.";
}
#endif
