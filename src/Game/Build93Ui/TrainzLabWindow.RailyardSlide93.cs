namespace TrainzLab.Engine;

public sealed partial class TrainzLabWindow
{
    private float _railyardPanelFraction93=1;
    private bool _railyardCollapseTarget93;
    private bool? _railyardNextInfo93;
    private float RailyardPanelClosedFraction93=>MobileRailyardActive87&&ShellUiW>0
        ?Math.Clamp(1-MobileRailyardGeometry87(ShellUiW,ShellUiH).X/ShellUiW,0,1)
        :_railyardInfo?1-(RailyardInfoLeft+.15f):1-260f/3020;
    private float RailyardPanelShift93(float width)=>_railyardPanelFraction93*width;
    private static bool RailyardSlidingControl93(string id)=>id.StartsWith("railyard-row-",StringComparison.Ordinal)||
        id.StartsWith("railyard-favorite-",StringComparison.Ordinal)||id.StartsWith("railyard-sort-",StringComparison.Ordinal)||
        id.StartsWith("railyard-scroll-",StringComparison.Ordinal)||id is "railyard-info-up" or "railyard-info-down" or "railyard-collapse";
    private void OpenRailyardPanel93()
    {_railyardCollapsed=false;_railyardCollapseTarget93=false;_railyardNextInfo93=null;_railyardPanelFraction93=RailyardPanelClosedFraction93;}
    private void SwitchRailyardInformation93()
    {
        if(_railyardNextInfo93.HasValue){_railyardNextInfo93=null;_railyardCollapseTarget93=false;return;}
        if(_railyardCollapsed){_railyardInfo=!_railyardInfo;_railyardInfoScroll=0;OpenRailyardPanel93();return;}
        // Retain the old panel through its closing slide, then admit the new
        // panel through the same clipped opening path. Never cut it out early.
        _railyardNextInfo93=!_railyardInfo;_railyardCollapseTarget93=true;ResetRailyardInput93();
    }
    private void ToggleRailyardPanel93()
    {
        _railyardCollapseTarget93=!_railyardCollapseTarget93;
        if(!_railyardCollapseTarget93)_railyardCollapsed=false;
        ResetRailyardInput93();
    }
    private void UpdateRailyardSlide93(double seconds)
    {
        if(_railyardPreview is null||!double.IsFinite(seconds)||seconds<=0)return;
        // Original clip @23.80..24.25 list closing: +358/604 pixels
        // over .45s (~1.32 viewport widths/s); @25.30..25.70 Info opening:
        // -241/604 over .40s (~1 viewport width/s). Use those measured
        // linear rates, not an invented fixed-duration easing curve.
        float end=RailyardPanelClosedFraction93;
        _railyardPanelFraction93=AdvanceRailyardSlide93(_railyardPanelFraction93,_railyardCollapseTarget93,_railyardInfo,seconds,end);
        if(_railyardCollapseTarget93&&_railyardPanelFraction93>=end)
        {
            if(_railyardNextInfo93 is bool info)
            {_railyardInfo=info;_railyardInfoScroll=0;OpenRailyardPanel93();}
            else _railyardCollapsed=true;
        }
    }
    internal static float AdvanceRailyardSlide93(float fraction,bool closed,bool info,double seconds,float closedFraction=1)
    {
        if(!double.IsFinite(seconds)||seconds<=0)return fraction;
        float step=(float)seconds*(info?1f:4f/3f);
        return Math.Clamp(fraction+(closed?step:-step),0,closedFraction);
    }
}
