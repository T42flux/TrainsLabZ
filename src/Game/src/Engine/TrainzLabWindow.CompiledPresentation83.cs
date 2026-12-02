using System.Text.Json;
using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private Dictionary<string,bool> _compiledHudPanels83=new(StringComparer.Ordinal);
    private Dictionary<string,string> _compiledWindowCompletions83=new(StringComparer.Ordinal);
    private bool _compiledCustomHud83=true,_compiledCabHud83=true;
    private bool _compiledControlModeLocked83,_compiledDerailModeLocked83;
    private string? _quickDriveCabGroup98,_quickDriveCabAchievement98;

    private (bool Allowed,string DisplayName) ReadQuickDriveCab98()
    {
        if(string.IsNullOrEmpty(_quickDriveCabGroup98)||_quickDriveCabGroup98=="-1:4294967295"||
            string.IsNullOrEmpty(_quickDriveCabAchievement98)||_quickDriveCabAchievement98=="\u001f")
            return (true,"");
        var (progress,name)=_compiledPresentationHost83?.ReadQuickDriveRequirement98(
            _quickDriveCabGroup98,_quickDriveCabAchievement98)??(0f,"");
        return (progress>=1f,name.Length==0?"none":name);
    }
    private double? _compiledEndSessionAt83;
    private double? _compiledRestartPromptAt83;
    private int? _compiledRestartBrowser83;
    private bool _compiledRestartRequested83;
    private NativeSourceScenarioOverlay83 _compiledFadeOverlay83=new();
    private GslHost? _compiledPresentationHost83;

    private bool CompiledHudPanelVisible83(string key)
        =>!_compiledHudPanels83.TryGetValue(key,out bool visible)||visible;
    // DriverModule/Phone use Train.GetAllowsUserControl for both paint and hit
    // owners. Resolve the selected physical member, including a split clone.
    private bool SelectedDriverAllowsUserControl115
    {
        get
        {
            var members=ActiveUiMembers();
            if(_sim is null||members.Count==0)return false;
            if(!_sim.CanPlayerControlMembers93(members))return false;
            if(_sim.NativeWorld is null)return ActiveShellTrain()?.ControlOwner==TrainControlOwner.Manual;
            var owner=_sim.ResolveNativePriorityManager(_sim.NativeManagerIdentityOf(members[0]));
            var state=owner.ManagerGraph.State;
            return NativeTrainControl.AllowsUserControl((int)state.ControlType,
                _sim.DriverOwnerFor(owner.Key).IsLive(),state.ForceEnabled==1);
        }
    }
    private bool CompiledBottomRightVisible83=>SelectedDriverAllowsUserControl115&&CompiledHudPanelVisible83("panel-bottom-right")&&
        CompiledHudPanelVisible83(_sim?.NativeDriverMode==1?"panel-cabin-controls":"panel-dcc-controls")&&
        (_sim?.NativeDriverMode!=1||_compiledCabHud83);

    private void BindCompiledPresentation83(GslHost host)
    {
        CompleteRestoredCameraSelection149();
        if(!ReferenceEquals(_compiledPresentationHost83,host))
        {
            _compiledPresentationHost83=host;
            SetCouplerStrainVisibility98(false);
            host.CouplerStrainVisibility98=SetCouplerStrainVisibility98;
            host.CouplerStrainBreak98=ObserveCouplerStrainBreak98;
            host.QuickDriveDerailHelp98=ObserveQuickDriveDerailment98;
            _compiledHudPanels83=new(StringComparer.Ordinal);_compiledWindowCompletions83=new(StringComparer.Ordinal);
            SettleAuthoredDriverMenu98();
            _compiledCustomHud83=true;_compiledCabHud83=true;
            _compiledControlModeLocked83=false;_compiledDerailModeLocked83=false;
            _quickDriveCabGroup98=_quickDriveCabAchievement98=null;
            _compiledEndSessionAt83=null;_compiledRestartPromptAt83=null;_compiledRestartBrowser83=null;
            _compiledRestartRequested83=false;_compiledControlSelectionCheckpoint83=null;
            Interlocked.Exchange(ref _ruleSessionLoad98,null);
            _compiledFadeOverlay83=new();ResetTutorialFlash111();
            host.BindInProcessPresentationCheckpoint83(CaptureCompiledPresentation83,
                PrepareCompiledPresentation83,ReadLiveCompiledPresentation83,PublishCompiledPresentation83);
        }
        var randomSession = _nativeSession ?? throw new InvalidOperationException("No native session RNG.");
        host.CompiledSessionRandomRange83 = randomSession.SoundScriptRange;
        host.CompiledSessionRandomInteger98 = randomSession.SoundScriptInteger;
        host.CompiledSessionEffectSink83=ApplyCompiledPresentation83;
        host.CompiledSessionConditionSink83=ReadCompiledPresentationCondition83;
        host.CompiledSessionCheckpointSink83=key=>_compiledWindowCompletions83.GetValueOrDefault(key);
        host.CompiledDriverSetupCamera83=ApplyDirectDriverSetupCamera83;
        host.InProcessWindowRequest83=ApplyInProcessWindow83;
        host.EnsureCompiledTriggers(_compiledTriggerHost83??=new CompiledTriggerWindowHost83(this));
        if(host.IsInProcess83)BindDirectMiscCameraWindow83(host);
    }

    private CompiledSessionEffectResult83 ApplyCompiledPresentation83(CompiledSessionEffectRequest83 request)
    {
        if(request.ClassName==LoadSessionRule98.Class)return QueueRuleSessionLoad98(request.Properties);
        JsonElement p=request.Properties;
        double N(string key,double fallback=0)=>CompiledSessionProperties83.Number(p,key,fallback);
        bool B(string key,bool fallback=false)=>CompiledSessionProperties83.Flag(p,key,fallback);
        string S(string key,string fallback="")=>CompiledSessionProperties83.Text(p,key,fallback);
        object Set(string method,object args)=>ApplyNativeWorldService(method,JsonSerializer.SerializeToElement(args));
        void Time(string prefix)
        {
            double hours=N(prefix+"hour",12),minutes=N(prefix+"mins");
            int authoredRate=checked((int)N(prefix+"rate",1));
            double fraction=(hours*60+minutes)/1440-.5;fraction-=Math.Floor(fraction);
            Set("world-time",new{value=(float)fraction});
            Set("world-time-rate",new{index=authoredRate>0?authoredRate-1:authoredRate});
        }
        switch(request.ClassName)
        {
            case "QuickDrive":
                Set("world-dcc",new{enabled=B("defaultodcc",true)});
                Set("world-derail",new{level=checked((int)N("defaultderailmentrealism",1))});
                int units=checked((int)N("defaultdriverunits",2));
                if(units!=2)_shellSettings.MetricUnits=units==1;
                _quickDriveTipsEnabled=B("showonscreenhelp",true);
                _quickDriveCabGroup98=S("cab-requirement-kuid");
                _quickDriveCabAchievement98=S("cab-requirement-name");
                _compiledControlModeLocked83=B("lockcontrolmode");
                _compiledDerailModeLocked83=B("lockderailmentrealism");
                if(CompiledSessionProperties83.Find(p,"startup-timehour") is not null||
                    CompiledSessionProperties83.Find(p,"startup-timemins") is not null||
                    CompiledSessionProperties83.Find(p,"startup-timerate") is not null)
                {
                    float hour=(float)N("startup-timehour",10),minutes=(float)N("startup-timemins");
                    float clock=hour<12f?.5f+hour/24f+minutes/1440f:(hour-12f)/24f+minutes/1440f;
                    int rate=checked((int)N("startup-timerate",1));
                    Set("world-time",new{value=clock});
                    Set("world-time-rate",new{index=rate==0?0:rate-1});
                }
                else Time("startup-time");
                if(!B("dspatinit"))OpenQuickDriveOptions();
                return new(true);
            case "StartupOptions":
                int choice=checked((int)N("startupoptions.controlmethod",1));
                if(choice is 0 or 1)Set("world-dcc",new{enabled=choice==1});
                else if(choice!=2)throw new InvalidDataException("Unknown authored control choice.");
                Set("world-derail",new{level=checked((int)N("startupoptions.derailtype"))});
                Set("world-weather",new{kind=checked((int)N("startupoptions.weathertype")),mode=checked((int)N("startupoptions.changeability"))});
                int startupUnits=checked((int)N("startupoptions.usemetric",2));
                if(startupUnits!=2)_shellSettings.MetricUnits=startupUnits==1;
                _quickDriveTipsEnabled=B("startupoptions.showonscreenhelp",true);
                Time("startupoptions.");
                if(choice==2)
                {
                    string key="control-mode:"+request.SessionId+":"+request.RuleIndex;
                    _compiledWindowCompletions83[key]="waiting";
                    _compiledControlSelectionCheckpoint83=key;_quickDriveTab=0;OpenQuickDriveOptions();
                    return new(true,AwaitCheckpoint:key);
                }
                return new(true);
            case "DisplayCustomHUD":_compiledCustomHud83=B("displaycustomhud.showhud",true);return new(true);
            case "CabControlsHUD":_compiledCabHud83=B("cabcontrolshud.enabledstate",true);return new(true);
            case DriverHudRules98.MainMenuClass:
                SetAuthoredDriverMenu98(DriverHudRules98.ShowMainMenu(p));
                return new(true);
            case DriverHudRules98.IconClass:
                ApplyAuthoredDriverIconRule98(p);
                return new(true);
            case "ShowHideHUDPanel":
                if(SourceHudOptions98.Panel(SourceHudOptions98.PanelIndex(p)) is { } panel)
                    _compiledHudPanels83[panel]=B(SourceHudOptions98.ShowPanelKey);
                return new(true);
            case "ShowHideMinimap":
                SetAuthoredDriverMap98(B("genericboolhandler.boolvalue"));
                return new(true);
            case "MinimapOptions":
                var checks=SourceHudOptions98.MapSettings(p);
                for(int index=0;index<checks.Length;index++)
                    _shellSettings.MapDisplayOptions[SourceHudOptions98.MapItems[index].Setting]=checks[index];
                return new(true);
            case "FlashHUDIcon":
            case "FlashHUDPanelRule":return ApplyTutorialFlash111(request);
            case "SetCameraRule":return ApplyCompiledCameraRule83(request);
            case "Fade":return ApplyAuthoredFade98(p);
            case "EndScenario":
                double duration=Math.Max(0,N("endscenariorule.fadetime"));
                StartCompiledFade83(new(0,0,0,1),duration);
                if(B("endscenariorule.restart"))
                {
                    _compiledRestartPromptAt83=PresentationNow97f9+5; // build97-fix9: real time (was the world clock)
                    return new(true,WaitSeconds:5);
                }
                _compiledEndSessionAt83=PresentationNow97f9+duration; // build97-fix9: menu once fully dark
                return new(true,WaitSeconds:duration);
            case "PlayWaveRule":return ApplyPlayWave98(p);
            default:throw new InvalidOperationException("No concrete presentation effect for "+request.ClassName+".");
        }
    }

    private string? _compiledControlSelectionCheckpoint83;
    private void CompleteCompiledControlSelection83()
    {
        if(_compiledControlSelectionCheckpoint83 is not{}key)return;
        _compiledWindowCompletions83[key]="completed";_compiledControlSelectionCheckpoint83=null;
    }

    private bool? ReadCompiledPresentationCondition83(CompiledSessionConditionRequest83 request)
    {
        if(request.ClassName=="WaitMinimapScreen")
        {
            var p=CompiledSessionProperties83.Find(request.Properties,"waitminimap/")??request.Properties;
            return DriverMapVisible==CompiledSessionProperties83.Flag(p,"genericboolhandler.boolvalue",true);
        }
        return null;
    }

    private CompiledSessionEffectResult83 ApplyCompiledCameraRule83(CompiledSessionEffectRequest83 request)
    {
        if(request.CameraCall is null)
            throw new InvalidDataException("Original SetCameraRule requires its selected-group logical emitter.");
        // Actual camera/world-target service implementation is owned by UI.
        return ApplySourceAuthoredCameraCall89(request);
    }

    private void StartCompiledFade83(Vector4 target,double seconds)
    {
        if(!double.IsFinite(seconds)||seconds<0||!float.IsFinite(target.X)||!float.IsFinite(target.Y)||
            !float.IsFinite(target.Z)||!float.IsFinite(target.W))throw new InvalidDataException("Invalid authored fade.");
        _compiledFadeOverlay83.Set(target.X,target.Y,target.Z,target.W,checked((float)seconds));
    }
    private void DrawCompiledPresentation83(float width,float height)
    {
        DrawTutorialFlash111(width,height);
        if(_compiledFadeOverlay83.NativePaintVisible)
            _ui?.Rect(0,0,width,height,new(_compiledFadeOverlay83.Red,_compiledFadeOverlay83.Green,
                _compiledFadeOverlay83.Blue,_compiledFadeOverlay83.Alpha));
    }
    private void AdvanceCompiledPresentation83()
    {
        if(AdvanceRuleSessionLoad98())return;
        AdvanceTutorialFlash111();
        AdvanceCouplerStrain98(_environment.TotalSimSeconds);
        if(_compiledRestartRequested83)
        {
            var session=_shellSession??throw new InvalidOperationException("The source restart has no current session.");
            _compiledRestartRequested83=false;_compiledRestartBrowser83=null;
            StartCompiledFade83(Vector4.Zero,0);BeginShellLoad(session);return;
        }
        if(_compiledRestartPromptAt83 is{}promptAt&&PresentationNow97f9>=promptAt)
        {
            _compiledRestartPromptAt83=null;
            using var catalog=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(_options.AssetsDir,"backend","script-assets-v1.json")));
            string prompt=catalog.RootElement.GetProperty("assets").GetProperty("-19:12198:0")
                .GetProperty("config").GetProperty("string-table").GetProperty("session_restart_prompt").GetString()
                ??throw new InvalidDataException("Original session restart prompt is absent.");
            float density=DriverDp;int x=checked((int)(ShellUiW/density-380)/2),y=checked((int)(ShellUiH/density-80)/2);
            _compiledRestartBrowser83=(_gslHost??throw new InvalidOperationException("No source restart Browser owner."))
                .OpenDirectSessionBrowser83("-19:12198","session_restart_prompt","<html><body>"+prompt+"</body></html>",
                    [x,y,x+380,y+80],0,[5,7],false,false,owner:"EndScenario");
        }
        if(_compiledEndSessionAt83 is not{}at||PresentationNow97f9<at)return;
        _compiledEndSessionAt83=null;ReturnToMenu();
    }
    private void ObserveCompiledBrowserAction83(string operation,int id,string? value)
    {
        if(operation!="button"||_compiledRestartBrowser83!=id)return;
        _compiledRestartBrowser83=null;
        if(value=="ok")_compiledRestartRequested83=true;
        else _compiledEndSessionAt83=PresentationNow97f9;
    }
}
