#if TRAINZLAB_SURVEYOR_90S1
using System;
using System.Diagnostics;
using TrainzLab.Engine.Surveyor.EditorIntegration;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private readonly Stopwatch _surveyorHostWall28=Stopwatch.StartNew();
    private ScenerySoundEnvironment27? _surveyorApplicationEnvironment28;
    private SurveyorEditorEnvironment28? _surveyorEnvironment28;
    private sealed record SurveyorBorrowedClock93(double Hours,double Rate,double? AuthoredRate,DateOnly Date,string Source);
    private SurveyorBorrowedClock93? _surveyorBorrowedClock93;
    private void RestoreSurveyorBorrowedClock93()
    {
        if(_surveyorBorrowedClock93 is not{}clock)return;
        _environment.SetTimeOfDay(clock.Hours,clock.Source);_environment.SetAuthoredRateIndex(clock.AuthoredRate);_environment.Rate=clock.Rate;_environment.SetDate(clock.Date);
        _surveyorBorrowedClock93=null;
    }
    private void InitializeSurveyorApplicationEnvironment28()
    {
        _surveyorApplicationEnvironment28??=ScenerySoundEnvironment27.AtApplicationStartup(
            _surveyorHostWall28.Elapsed.TotalMilliseconds,()=>_surveyorHostWall28.Elapsed.TotalSeconds);
    }
    private SurveyorEditorEnvironment28 CreateSurveyorEnvironment28(SurveyorEditorSession editor,SurveyorContent90 content,out bool createdAudio,SurveyorDormantSceneryScope26? dormant26=null)
    {
        InitializeSurveyorApplicationEnvironment28();createdAudio=false;
        if(_scene is null||_renderer is null||_camera is null||_sim is not null||_nativeSession is not null)
            throw new InvalidOperationException("Editor environment needs actual exclusive Scene/Renderer/camera before Driver adoption.");
        if(_audio is null)
        {
            try{_audio=new AudioEngine(_options.AssetsDir);createdAudio=true;}
            catch(Exception error){DebugLog.Add(DebugSeverity.Warning,"editor-audio","Actual audio backend unavailable: "+error.Message);}
        }
        // Same current shell sound policy as Driver, without starting Driver.
        _audio?.SetMasterVolume(_shellSettings.SoundVolume);_audio?.SetSpatialSound(_shellSettings.Sound3D);
        var context=new SurveyorEnvironmentContent28(_options.AssetsDir,content.SceneAssetsRoot,content.Resources,
            content.SceneObs,content.Mapping,content.Assembly,content.Pins[content.Mapping],dormant26,editor.JunctionRecovery28);
        _surveyorBorrowedClock93=new(_environment.TimeOfDayHours,_environment.Rate,_environment.AuthoredRateIndex,_environment.WorldDate,_environment.Source);
        try
        {
            var host=new SurveyorEnvironmentHost28(_scene,_renderer,_camera,_environment,_audio,context,_clock,editor.Authoring93,AdvanceSurveyorDiurnal97f11);
            return new SurveyorEditorEnvironment28(editor,host,_surveyorApplicationEnvironment28!);
        }
        catch{RestoreSurveyorBorrowedClock93();throw;}
    }
    private void UpdateSurveyorEnvironment28(float seconds)
    {
        ApplySurveyorCreateSession93();
        BindAdditionalSurveyorSettings93();
        TickSurveyorRecovery93();
        if(_shellState!=ShellStateKind.Surveyor||_surveyorEnvironment28 is not{}environment)return;
        try{environment.Tick(seconds);}
        catch(Exception error)when(SurveyorInputFailure90(error))
        {_shellMessage="Editor environment update failed; repair publication: "+error.Message;}
    }
    private string SurveyorEnvironmentOwnership28=>"scene:source-editor gpu:scene+ui audio:"+
        (_surveyorEnvironment28?.Status28.AudioPolicy??"initializing")+" vm:off cursor:editor controls:editor";
}
#endif
