using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private string? _uiRepeatArrow93;
    private double _uiRepeatArrowAt93;
    private readonly record struct UiArrowStamp93(object? Scene,object? Sim,object? Rows,object? Session,string? Route,
        string Camera,string FindType,string FindQuery,string? Aux,string List,int Tab,int Consist,string? Vehicle,int ModalFlags);
    private UiArrowStamp93? _uiRepeatStamp93;
    private UiArrowStamp93 UiArrowContext93()=>new(_scene,_sim,_shellSessions,_shellSession,_shellRoute?.Id,
        _driverCameraMode,_driverFindType,_driverFindQuery,_driverAuxWindow,BrowserListKey78,_quickDriveTab,_consistIndex,_activeSelectedVehicleKey,
        (_shellSettingsOpen?1:0)|(_driverSettingsOpen?2:0)|(SourceHelpOwnsInput78?4:0)|(DriverConfirmOpen?8:0)|
        (_driverSaveNameOpen?16:0)|(_browserPopup?32:0)|(_driverHelpOpen?64:0)|(_driverMenuOpen?128:0)|
        (_driverCameraOpen?256:0)|(_driverToolsOpen?512:0)|(QuickDriveNestedOpen111?1024:0)|
        (_quickDriveMinimized?2048:0)|(_quickDriveConsistListOpen111?4096:0)|(DriverFindVisible98?8192:0));
    private void ResetUiArrowRepeat93(){_uiRepeatArrow93=null;_uiRepeatArrowAt93=0;_uiRepeatStamp93=null;}
    private void ValidateUiArrowLease93()
    {
        if(_uiRepeatArrow93 is not{} arrow||_uiRepeatStamp93 is not{} stamp||stamp==UiArrowContext93())return;
        if(_uiPressedControl==arrow)_uiPressedControl=null;
        if(_uiPressActivatedControl==arrow)_uiPressActivatedControl=null;
        ResetUiArrowRepeat93();
    }
    private static bool RepeatingListArrow93(string id)=>id is "hud-find-prev" or "hud-find-next" or
        "browser-list-scrollup" or "browser-list-scrolldown" or "route-save93-up" or "route-save93-down"||
        id.StartsWith("quick-",StringComparison.Ordinal)&&(id.EndsWith("-scrollup",StringComparison.Ordinal)||id.EndsWith("-scrolldown",StringComparison.Ordinal));
    private void RepeatUiArrow93(UiControl? hit,Vector2 point)
    {
        // Railyard has its separate preview/list owner; train controls, settings
        // decisions and junction/coupler actions must NEVER enter this family.
        if(hit is not{Enabled:true}||hit.Id!=_uiPressedControl||!RepeatingListArrow93(hit.Id)||_mobileTouch136.SuppressTap)
        {ResetUiArrowRepeat93();return;}
        double now=_shellWall.Elapsed.TotalSeconds;
        if(_uiRepeatArrow93!=hit.Id){_uiRepeatArrow93=hit.Id;_uiRepeatArrowAt93=now+.35;_uiRepeatStamp93=UiArrowContext93();return;}
        if(now<_uiRepeatArrowAt93)return;
        _uiRepeatArrowAt93=now+.08;_uiPressActivatedControl=hit.Id;
        var context=UiArrowContext93();string arrow=hit.Id;
        ShellDispatchClick(hit,point);
        // Existing scroll setters deliberately clear recycled ROW presses. A
        // repeat-owned ARROW must survive that setter, but never a context/UI/
        // world replacement or an authoritative cancellation during dispatch.
        var current=UiControlAt(point);
        if(_uiRepeatArrow93==arrow&&_uiRepeatStamp93==context&&_shellFocus&&!_pointerRouter.Cancelled&&!_mobileTouch136.SuppressTap&&context==UiArrowContext93()&&
            UiPointerDown&&current is{Enabled:true}&&current.Id==arrow)
        {_uiPressedControl=arrow;_uiPressActivatedControl=arrow;}
        else ResetUiArrowRepeat93();
    }
}
