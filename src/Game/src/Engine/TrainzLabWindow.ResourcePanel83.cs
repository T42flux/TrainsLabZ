using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private string? _resourcePressedVehicle83;
    private Vector2 _resourcePress83;
    private string? _sourceWorldHoverVehicle83,_sourceWorldHoverContext83;
    private bool hoverPickValid931;
    private Vector2 hoverPoint931;
    private Matrix4 hoverView931;
    private TrainSim? hoverWorld931;
    private int hoverGeneration931;
    // Reuse the existing source-HTML layout/paint/link/window pointer consumer.
    // Every image, href and instruction string is the actual MiscTools output.
    private IEnumerable<SourceSessionBrowser83> SourceResourceBrowsers83
    {
        get
        {
            if(_gslHost?.MiscTools83State?.ResourcePanel is not{}resource)yield break;
            if(resource.Panel is{}p)yield return new(p.Id,p.Visible,p.Rect,"",p.Style,[0,0],p.CloseEnabled,p.ScrollEnabled,
                null,false,0,p.Version,"447264:1103","",p.Html,p.Images,"misc-resource83");
            if(resource.Tooltip is{}tip)yield return new(tip.Id,tip.Visible,tip.Rect,"",tip.Style,[0,0],false,false,
                null,false,0,tip.Version,"447264:1103","",tip.Html,tip.Images,"misc-resource-tooltip83");
        }
    }
    private bool TryResourceBrowserAction83(string operation,int id,string? value)
    {
        if(_gslHost?.MiscTools83State?.ResourcePanel?.Panel is not{}page||page.Id!=id)return false;
        string action=operation switch{"url"=>"resource-url","close"=>"resource-close",_=>throw new InvalidDataException("Unsupported source resource Browser action.")};
        if(!_gslHost.ActivateResourcePanel83(action,id,page.Version,out string? error,value))PlayerMessage(error??"The original resource Browser changed.");
        PrepareSourceMiscTools83();return true;
    }
    private bool HandleSourceResourceWorldPointer83(Vector2 point,UiControl? hit,bool pressed,bool down)
    {
        if(_gslHost?.MiscTools83State?.ResourcePanel is not{Panel:{}page,TargetObserver:true}||DriverUiOwnsInput||DriverMapVisible)
        {_resourcePressedVehicle83=null;return false;}
        if(hit is not null){_resourcePressedVehicle83=null;return false;}
        if(pressed)
        {
            _resourcePressedVehicle83=CommodityVehicleAt78(point);
            if(_resourcePressedVehicle83 is null)return false;
            _resourcePress83=point;_junctionTap.Cancel();CancelFreeCameraGesture();
        }
        if(_resourcePressedVehicle83 is not{}vehicle)return false;
        _shellClickConsumed=true;
        if((point-_resourcePress83).Length>PointerRouter.JunctionTapSlopPixels)
        {_resourcePressedVehicle83=null;return true;}
        if(down)return true;
        _resourcePressedVehicle83=null;
        if(CommodityVehicleAt78(point)!=vehicle)return true;
        if(!_gslHost.ActivateResourcePanel83("resource-left-click",page.Id,page.Version,out string? error,vehicle:vehicle))
            PlayerMessage(error??"The original resource target changed.");
        else _sessionDirty=true;
        return true;
    }
    private void UpdateSourceResourceHover83(Vector2 point)
    {
        if(_gslHost?.MiscTools83State is not{Managed:true}state){hoverPickValid931=false;return;}
        if(_sourceWorldHoverContext83!=state.Context)
        {_sourceWorldHoverContext83=state.Context;_sourceWorldHoverVehicle83=null;hoverPickValid931=false;}
        // Original popup lifetime counter f117c8 suppresses transitions and
        // preserves the input controller's previous hit until popups close.
        if(state.Open||_driverMenuOpen||_driverCameraOpen||_driverToolsOpen||_driverHelpOpen||_driverCommandMenuOpen)
        {hoverPickValid931=false;return;}
        var view=_camera?.ViewMatrix??default;int generation=_sim?.MembershipGeneration??-1;
        bool allowed=SessionBrowserUiAllowed83&&!DriverUiOwnsInput&&!DriverMapVisible&&UiControlAt(point)is null;
        if(allowed&&hoverPickValid931&&hoverPoint931==point&&hoverView931==view&&ReferenceEquals(hoverWorld931,_sim)&&hoverGeneration931==generation)return;
        hoverPickValid931=true;hoverPoint931=point;hoverView931=view;hoverWorld931=_sim;hoverGeneration931=generation;
        string? current=SessionBrowserUiAllowed83&&!DriverUiOwnsInput&&!DriverMapVisible&&UiControlAt(point)is null?CommodityVehicleAt78(point):null;
        if(current==_sourceWorldHoverVehicle83)return;
        if(_gslHost.ActivateResourcePanel83("resource-hover",0,0,out string? error,vehicle:current,previousVehicle:_sourceWorldHoverVehicle83))
            _sourceWorldHoverVehicle83=current;
        else PlayerMessage(error??"The original source world hover changed.");
    }
}
