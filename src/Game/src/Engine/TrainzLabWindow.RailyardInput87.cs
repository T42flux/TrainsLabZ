using OpenTK.Mathematics;

namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private bool _railyardThumbCapture88;
    private bool _railyardThumbInfo88;
    private int _railyardThumbPointer88=-1;
    private float _railyardThumbGrab88;

    // One logical-pixel geometry owner for paint and hit/capture. No second DPI conversion.
    private (float X,float Y,float W,float H,float Top,float Travel,int Max) RailyardThumbGeometry88(float w,float h)
    {
        string prefix=_railyardInfo?"railyard-info-":"railyard-scroll-";
        var up=_shellControls.FirstOrDefault(c=>c.Id==prefix+"up");
        var bottom=_shellControls.FirstOrDefault(c=>c.Id==prefix+"down");
        if(up is null||bottom is null)return(0,0,0,0,0,0,0);
        float x=up.X,width=up.W,height=up.H,top=up.Y+up.H;
        float travel=MathF.Max(0,bottom.Y-top-height);int max,position;
        bool mobile=MobileRailyardActive87;
        int infoLines=_railyardInfo&&_railyardPreview?.Selected is {} info
            ? PrepareRailyardInfoLines98(info.InformationText98,mobile?3.3f:RailyardCppWrapDensity93).Count : 0;
        if(mobile)
        {
            var g=MobileRailyardGeometry87(w,h);float d=g.D;
            max=_railyardInfo?Math.Max(0,infoLines-Math.Max(1,(int)((g.H-24*d)/(20*d)))):
                Math.Max(0,_railyardRows.Count-g.Count);
        }
        else
        {
            if(_railyardInfo)
            {
                float maximum=Math.Max(0,infoLines*RailyardInfoPitch-DesktopRailyardInfoScrollExtent98(w,h));
                max=(int)MathF.Ceiling(maximum/RailyardInfoPitch);
            }
            else
            {
                max=Math.Max(0,_railyardRows.Count-RailyardVisibleRows);
            }
        }
        position=_railyardInfo?_railyardInfoScroll:_railyardScroll;
        float fraction=max>0?Math.Clamp(position/(float)max,0,1):0;
        return(x,top+travel*fraction,width,height,top,travel,max);
    }
    private bool HandleRailyardThumbPointer88(Vector2 point,bool pressed,bool down)
    {
        bool eligible=_shellState==ShellStateKind.Railyard&&_railyardPreview is not null&&
            !_railyardCollapsed&&!_railyardCollapseTarget93&&_railyardPanelFraction93<=0&&!SourceHelpOwnsInput78&&_shellFocus&&!_pointerRouter.Cancelled&&!_mobileTouch136.SuppressTap;
        if(!eligible||(_railyardThumbCapture88&&_railyardThumbInfo88!=_railyardInfo))
        {
            if(_railyardThumbCapture88)_uiPressedControl=_uiPressActivatedControl=null;
            _railyardThumbCapture88=false;_railyardThumbPointer88=-1;return false;
        }
        var g=RailyardThumbGeometry88(ShellUiW,ShellUiH);
        if(pressed)
        {
            _railyardThumbCapture88=false;_railyardThumbPointer88=-1;
            // Track taps share the thumb's travel, not the whole panel height.
            // Centre the thumb at the tap; retain the original grab offset when
            // the pointer actually started inside the thumb.
            if(g.Max<=0||g.Travel<=0||point.X<g.X||point.X>=g.X+g.W||point.Y<g.Top||point.Y>=g.Top+g.Travel+g.H)return false;
            _railyardThumbCapture88=true;_railyardThumbInfo88=_railyardInfo;
            bool thumb=point.Y>=g.Y&&point.Y<g.Y+g.H;
            _railyardThumbGrab88=thumb?point.Y-g.Y:g.H*.5f;
            _railyardThumbPointer88=_pointerRouter.PrimaryPointerId;
            if(_railyardThumbPointer88<0)
                _railyardThumbPointer88=_pointerRouter.PrimaryFrame87.FirstOrDefault(e=>e.Phase==PointerPhase.Down).PointerId;
            _railyardListCapture87=false;
        }
        if(!_railyardThumbCapture88)return false;
        int active=_pointerRouter.PrimaryPointerId;
        if(active>=0&&active!=_railyardThumbPointer88)
        {_railyardThumbCapture88=false;_railyardThumbPointer88=-1;_uiPressedControl=_uiPressActivatedControl=null;return true;}
        if(!pressed||point.Y<g.Y||point.Y>=g.Y+g.H)
        {
            float fraction=Math.Clamp((point.Y-_railyardThumbGrab88-g.Top)/MathF.Max(.001f,g.Travel),0,1);
            int position=(int)MathF.Round(fraction*g.Max,MidpointRounding.AwayFromZero);
            if(_railyardThumbInfo88)_railyardInfoScroll=Math.Clamp(position,0,g.Max);
            else _railyardScroll=Math.Clamp(position,0,g.Max);
        }
        _uiPressedControl=_uiPressActivatedControl=null;_shellClickConsumed=true;
        if(!down){_railyardThumbCapture88=false;_railyardThumbPointer88=-1;}
        return true;
    }

    private bool _railyardListCapture87,_railyardListMoved87;
    private Vector2 _railyardListPress87;
    private int _railyardListStart87;
    private float _railyardListPitch87;

    // Coordinates are logical UICanvas points, identical to LayoutRailyard.
    // Both the mouse primary and Android's primary finger reach this handler.
    private bool HandleRailyardListPointer87(Vector2 point,UiControl? hit,bool pressed,bool down)
    {
        if(HandleRailyardThumbPointer88(point,pressed,down))return true;
        if(_shellState!=ShellStateKind.Railyard||_railyardPreview is null||
            _railyardCollapsed||_railyardInfo||_railyardCollapseTarget93||_railyardPanelFraction93>0||SourceHelpOwnsInput78||
            !_shellFocus||_pointerRouter.Cancelled||_mobileTouch136.SuppressTap)
        {
            if(_railyardListCapture87)_uiPressedControl=_uiPressActivatedControl=null;
            _railyardListCapture87=false;return false;
        }
        if(pressed)
        {
            _railyardListCapture87=false;
            // Do not steal scrollbar arrows, sort headers, or bottom controls.
            if(hit?.Id.StartsWith("railyard-row-",StringComparison.Ordinal)==true||
                hit?.Id.StartsWith("railyard-favorite-",StringComparison.Ordinal)==true)
            {
                _railyardListCapture87=true;_railyardListMoved87=false;
                _railyardListPress87=point;_railyardListStart87=_railyardScroll;
                _railyardListPitch87=MathF.Max(1,hit!.H);
            }
        }
        if(!_railyardListCapture87)return false;
        _railyardListMoved87|=UiMovementExceedsTapSlop98(point,_railyardListPress87);
        if(!_railyardListMoved87)
        {
            if(!down)_railyardListCapture87=false;
            return false; // Ordinary short click still selects the original KUID.
        }
        int rows=(int)MathF.Round((_railyardListPress87.Y-point.Y)/_railyardListPitch87);
        _railyardScroll=Math.Clamp(_railyardListStart87+rows,0,Math.Max(0,_railyardRows.Count-RailyardVisibleRows));
        // Clear on first drag AND release: scrolling never selects a recycled row
        // or toggles the favorite control which happened to own the initial press.
        _uiPressedControl=_uiPressActivatedControl=null;_shellClickConsumed=true;
        if(!down)_railyardListCapture87=false;
        return true;
    }
}
