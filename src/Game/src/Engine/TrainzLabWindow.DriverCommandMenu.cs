using OpenTK.Mathematics;
using OpenTK.Windowing.GraphicsLibraryFramework;
namespace TrainzLab.Engine;
public sealed partial class TrainzLabWindow
{
    // Historical fixture constants; production uses native DriverDp geometry.
    internal const float CmdMenuX=152,CmdMenuW=248,CmdMenuTop=86,CmdMenuRowH=39.5f,CmdMenuTextX=168;
    internal const int CmdMenuCoupleRow=11,CmdMenuDecoupleRow=12,CmdMenuRunAroundRow=13;
    internal static readonly string[] DriverCommandMenuLabels=["View Details...","Drive","Move to Train...","Get off Train","Assign To Player >","Navigate To >","Navigate To Trackmark >","Navigate Via Trackmark >","Drive Schedule","Load","Unload","Couple >","Decouple >","Run Around Train","Wait for >","Notify"];
    internal static readonly float[] DriverCommandMenuRowTops=[104,160,234,274,315,375,414,452,494,532,572,611,650,690,729,768];
    private bool _driverCommandMenuOpen;
    private int _driverCommandSubmenu;
    private int? _driverCommandEditIndex;
    internal bool DriverCommandMenuOpen=>_driverCommandMenuOpen;
    internal int DriverCommandSubmenu=>_driverCommandSubmenu;
    internal int? DriverCommandEditIndex=>_driverCommandEditIndex;
    internal (float X,float Y,float W,float RowPitch) DriverCommandMenuMetrics=>_commandPanels78.Count>0?(_commandPanels78[0].X,_commandPanels78[0].Y,_commandPanels78[0].W,30*DriverDp):(CmdMenuX,CmdMenuTop,CmdMenuW,CmdMenuRowH);
    internal void OpenDriverCommandMenu()=>OpenSourceCommandMenu78();
    internal void OpenDriverQueueCommandMenu(int index)
    {
        if(ActiveUiDriver()is not{}driver||index<driver.Index||index>driver.Commands.Count)return;
        OpenSourceCommandMenu78(index);if(_driverCommandMenuOpen)_driverCommandEditIndex=index;
    }
    internal void CloseDriverCommandMenu()
    {
        CancelSourceCommandDrag78();
        _commandMarkerPressed78=false;
        if(_driverCommandMenuOpen&&_gslHost is{Available:true}host)host.CloseDriverMenu78(out _);
        _driverCommandMenuOpen=false;_driverCommandSubmenu=0;_driverCommandEditIndex=null;
        _commandPanels78.Clear();_commandMenuDriver78=null;_commandMenuVehicle78=null;_commandMenuGesture78=false;
        ResetSourceCommandHover78();
        _commandMoveDriver78=null;_commandMovePressed78=null;
    }
    private bool DismissSourceCommandMove98()
    {
        if(_commandMoveDriver78 is null)return false;
        _commandMoveDriver78=null;_commandMovePressed78=null;
        return true;
    }
    private void LayoutDriverCommandMenu(float w,float h)=>LayoutSourceCommandMenu78(w,h);
    private void DrawDriverCommandMenu(float w,float h)=>DrawSourceCommandMenu78(w,h);
    private void TickDriverCommandMenuInput()
    {
        if(_shellState is not(ShellStateKind.Driver or ShellStateKind.Paused))return;
        TickSourceCommandHover78();
        if(_commandDragDriver78 is not null&&(!DriverHudVisible||ActiveUiDriver()?.IdentityKey!=_commandDragDriver78.IdentityKey))CancelSourceCommandDrag78();
        if(_driverCommandMenuOpen&&MouseState.ScrollDelta.Y!=0)
        {
            var panel=_commandPanels78.LastOrDefault(p=>p.Contains(UiPointer));
            if(panel is not null){panel.Scroll=Math.Clamp(panel.Scroll-MouseState.ScrollDelta.Y*60*DriverDp,0,panel.MaxScroll);_shellClickConsumed=true;}
        }
        if(!_pointerRouter.SecondaryPressed)return;
        UiControl? portrait=_shellControls.FirstOrDefault(c=>c.Id=="hud-driver");
        if(portrait is null||!UiHover(portrait))return;
        if(_driverCommandMenuOpen)CloseDriverCommandMenu();else OpenDriverCommandMenu();
    }
}
