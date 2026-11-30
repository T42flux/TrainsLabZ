using System.Text.Json;
using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private sealed record CompiledPresentationState83(Dictionary<string,bool> HudPanels,
        Dictionary<string,string> Completions,bool CustomHud,bool CabHud,bool ControlModeLocked,
        bool DerailModeLocked,double? EndAt,uint[] FadeWords,
        string? ControlSelection,double? RestartPromptAt,int? RestartBrowser,bool RestartRequested,
        SourceTutorialFlash111.State? TutorialFlash=null,
        [property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        string? QuickDriveCabGroup=null,
        [property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
        string? QuickDriveCabAchievement=null,
        [property:System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingDefault)]
        bool CouplerStrainHud=false);
    private sealed record PreparedTutorialPresentation111(CompiledPresentationState83 State,SourceTutorialFlash111 Flash);

    private CompiledPresentationState83 ReadCompiledPresentationState83()=>new(
        _compiledHudPanels83,_compiledWindowCompletions83,_compiledCustomHud83,_compiledCabHud83,
        _compiledControlModeLocked83,_compiledDerailModeLocked83,_compiledEndSessionAt83,
        _compiledFadeOverlay83.CaptureWords(),_compiledControlSelectionCheckpoint83,
        _compiledRestartPromptAt83,_compiledRestartBrowser83,_compiledRestartRequested83,_tutorialFlash111.Capture(),
        string.IsNullOrEmpty(_quickDriveCabGroup98)?null:_quickDriveCabGroup98,
        string.IsNullOrEmpty(_quickDriveCabAchievement98)?null:_quickDriveCabAchievement98,_couplerStrainVisible98);
    private JsonElement CaptureCompiledPresentation83()=>JsonSerializer.SerializeToElement(ReadCompiledPresentationState83());
    private object ReadLiveCompiledPresentation83()=>new PreparedTutorialPresentation111(ReadCompiledPresentationState83(),_tutorialFlash111);
    private object PrepareCompiledPresentation83(JsonElement saved)
    {
        var state=saved.Deserialize<CompiledPresentationState83>()??throw new InvalidDataException("Missing presentation checkpoint.");
        if(state.HudPanels is null||state.Completions is null||state.HudPanels.Count>1024||state.Completions.Count>4096||
            state.HudPanels.Any(p=>string.IsNullOrEmpty(p.Key))||state.Completions.Any(p=>string.IsNullOrEmpty(p.Key)||p.Value is null)||
            state.FadeWords is not{Length:9}||state.FadeWords.Any(v=>!float.IsFinite(BitConverter.UInt32BitsToSingle(v)))||
            BitConverter.UInt32BitsToSingle(state.FadeWords[8])<0||state.EndAt is{}due&&(!double.IsFinite(due)||due<0)||
            state.RestartPromptAt is{}promptAt&&(!double.IsFinite(promptAt)||promptAt<0)||state.RestartBrowser is <=0||
            state.ControlSelection is{}key&&!state.Completions.ContainsKey(key))
            throw new InvalidDataException("Invalid direct presentation checkpoint.");
        // Deserialization owns all arrays and dictionaries. No live UI/audio
        // effects occur until the host's complete prepare transaction succeeds.
        return new PreparedTutorialPresentation111(state,SourceTutorialFlash111.Prepare(state.TutorialFlash));
    }
    private void PublishCompiledPresentation83(object prepared)
    {
        var candidate=(PreparedTutorialPresentation111)prepared;
        var s=candidate.State;_tutorialFlash111=candidate.Flash;
        _compiledHudPanels83=s.HudPanels;_compiledWindowCompletions83=s.Completions;
        SettleAuthoredDriverMenu98();
        _compiledCustomHud83=s.CustomHud;_compiledCabHud83=s.CabHud;
        _compiledControlModeLocked83=s.ControlModeLocked;_compiledDerailModeLocked83=s.DerailModeLocked;
        _quickDriveCabGroup98=s.QuickDriveCabGroup;_quickDriveCabAchievement98=s.QuickDriveCabAchievement;
        _compiledEndSessionAt83=s.EndAt;_compiledFadeOverlay83.RestoreWords(s.FadeWords);
        _compiledControlSelectionCheckpoint83=s.ControlSelection;
        _compiledRestartPromptAt83=s.RestartPromptAt;_compiledRestartBrowser83=s.RestartBrowser;
        _compiledRestartRequested83=s.RestartRequested;
        SetCouplerStrainVisibility98(s.CouplerStrainHud);
    }
}
