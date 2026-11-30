using System.Text.Json;
using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private SourceTutorialFlash111 _tutorialFlash111=new();
    private readonly Dictionary<string,JsonElement> _tutorialFlashStrings111=new(StringComparer.Ordinal);
    private string? _tutorialFlashDrawnTarget111;
    private long _tutorialFlashPaints111;
    private uint TutorialFlashClock111=>_sim?.SourcePostedRouter?.Posted.ClockWord??0;
    private void ResetTutorialFlash111()=>_tutorialFlash111=new(TutorialFlashClock111);
    private void AdvanceTutorialFlash111()
    {
        // The real router is advanced by the normal GSContext path. Paused
        // servicing supplies zero elapsed, so flash phase and duration freeze.
        if(_gslHost is{IsInProcess83:true}&&_sim?.SourcePostedRouter is not null)
            _tutorialFlash111.Advance(TutorialFlashClock111);
    }
    private JsonElement TutorialFlashStrings111(string className)
    {
        if(_tutorialFlashStrings111.TryGetValue(className,out var cached))return cached;
        string key=className=="FlashHUDIcon"?"-18:1213:0":"-18:1214:0";
        using var doc=JsonDocument.Parse(File.ReadAllBytes(Path.Combine(_options.AssetsDir,"backend","script-assets-v1.json")));
        var asset=doc.RootElement.GetProperty("assets").GetProperty(key);
        if(asset.GetProperty("scriptClass").GetString()!=className)throw new InvalidDataException("Flash source asset identity differs.");
        return _tutorialFlashStrings111[className]=asset.GetProperty("config").GetProperty("string-table").Clone();
    }
    private CompiledSessionEffectResult83 ApplyTutorialFlash111(CompiledSessionEffectRequest83 request)
    {
        var command=SourceTutorialFlash111.Decode(request,TutorialFlashStrings111(request.ClassName));
        // Pause completes the original rule even if no target was selected or
        // DriverModule declines the selected panel.
        if(command is null||!SourceTutorialFlash111.HasConcreteTarget(command))return new(true);
        if(command.Panel=="panel-cabin-controls"&&(!CabHudActive||!SelectedDriverAllowsUserControl115||CabHudVehicle() is null||!command.Start))
            return new(true);
        AdvanceTutorialFlash111();
        bool accepted=_tutorialFlash111.Apply(command);
        // The original icon-on branch enables the owner and then returns false.
        if(command.Panel=="driver-main-menu"&&command.Icon is not null&&!command.Timed&&command.Start)accepted=false;
        DebugLog.Add(DebugSeverity.Info,"tutorial-flash",$"{request.SessionId}/{request.RuleIndex}: {command.Panel}/{command.Icon??"panel"}; timed={command.Timed}; duration={command.Duration:R}; start={command.Start}; libraryAccepted={accepted}");
        _sessionDirty=true;
        // Original Pause ignores the LibraryCall return and SetComplete(true).
        // Busy/ignored is recorded above and never becomes a successful flash.
        return new(true);
    }
    private string? TutorialFlashControl111(SourceTutorialFlash111.Request operation)
        =>(operation.Panel,operation.Icon) switch
        {
            ("panel-camera-controls","chase_View")=>"hud-view-1",
            ("panel-camera-controls","free_roaming_View")=>"hud-view-3",
            ("driver-main-menu","help")=>"hud-help",
            _=>null
        };
    // The menu entries paint only when their actual UI controls are visible.
    // Units and video options share the port's existing Options row.
    private static readonly string[] DriverFlashMenuControls98=
        ["hud-exit-driver","driver-pause","hud-menu-save","hud-options","hud-options","hud-find","hud-help"];
    private static bool DriverFlashMenuControl98(SourceTutorialFlash111.Request operation,string id)
    {
        int item=SourceTutorialFlash111.DriverMenuIcon(operation.Icon);
        return item>=0?DriverFlashMenuControls98[item]==id:DriverFlashMenuControls98.Contains(id);
    }
    private bool FlashMenuRow98(string id)=>_tutorialFlash111.PaintVisible&&
        _tutorialFlash111.Operation is { Panel:"driver-main-menu" } operation&&DriverFlashMenuControl98(operation,id);
    private void DrawTutorialFlash111(float width,float height)
    {
        _tutorialFlashDrawnTarget111=null;
        if(_ui is null||!_tutorialFlash111.PaintVisible||_tutorialFlash111.Operation is not{}operation||
            _shellState is not(ShellStateKind.Driver or ShellStateKind.Paused))return;
        if(operation.Panel=="driver-main-menu")
        {
            foreach(var target in _shellControls)
            {
                if(!target.Enabled||!DriverFlashMenuControl98(operation,target.Id))continue;
                if(target.Icon is { } active)
                    _ui.ImageAdditive(active,target.X,target.Y,target.W,target.H,Vector4.One);
                _tutorialFlashDrawnTarget111=operation.Icon is null?operation.Panel:target.Id;
                _tutorialFlashPaints111++;
            }
            return;
        }
        if(operation.Icon is null)
        {
            if(!DriverHudVisible||!CompiledHudPanelVisible83(operation.Panel))return;
            bool cab=operation.Panel=="panel-cabin-controls";
            var bounds=DriverSpeedPanelBounds(width,height);
            if(cab)
            {
                if(!CabHudActive||!SelectedDriverAllowsUserControl115||CabHudVehicle() is not { } vehicle||_sim is null)return;
                float density=2.4f*DriverHudTransform(width,height).Item3;
                float top=CompiledHudPanelVisible83("panel-speed-time-display")?
                    DriverHudTransform(width,height).Item2+CabStatsTop20261105*density:bounds.Y;
                bool steam=_sim.GetNativeEngineType(vehicle) is { HasValue:true } type&&type.Value==2f;
                bounds=(bounds.X,top,bounds.W,(steam?CabStatsSteamH20261105:CabStatsDieselH20261105)*density);
            }
            var image=Art(cab?"profile-rules/hud-cabin-controls-flash.png":"hud_tutorial_source_panel_speed_flash111.png")
                ??throw new InvalidDataException("Original flash panel image is absent.");
            // Original DriverFlashPanel.html contains its source white/alpha
            // bitmap. Reuse that exact bitmap over the actual live HUD plate.
            _ui.Image(image,bounds.X,bounds.Y,bounds.W,bounds.H,Vector4.One);
            _tutorialFlashDrawnTarget111=operation.Panel;_tutorialFlashPaints111++;return;
        }
        string? id=TutorialFlashControl111(operation);
        var control=_shellControls.SingleOrDefault(c=>c.Id==id);
        if(control is null)return;
        // Source Browser.value / HighlightButtonBarElement targets the actual
        // control. Its original icon is redrawn additively; no replacement glow
        // shape, automatic menu opening or control action is manufactured.
        UiImage? icon=control.Icon;
        if(icon is null&&operation.Panel=="panel-camera-controls")
        {
            string source=operation.Icon=="chase_View"?"1106":"1108";
            icon=Art("hud_source_kuid_447264_"+source+"_icon.png");
            if(icon is not null)_ui.ImageAdditive(icon,control.X+12*control.FontScale,control.Y+6*control.FontScale,
                32*control.FontScale,32*control.FontScale,Vector4.One);
        }
        else if(icon is not null)_ui.ImageAdditive(icon,control.X,control.Y,control.W,control.H,Vector4.One);
        if(icon is not null){_tutorialFlashDrawnTarget111=id;_tutorialFlashPaints111++;}
    }
}
