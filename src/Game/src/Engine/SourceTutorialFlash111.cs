using System.Globalization;
using System.Text.Json;

namespace TrainzLab.Engine;

/// <summary>DriverModule source flash service, recovered from asset -16:10240
/// SHA3827aebfdda385bc6b8697bfc457764d85dec019934467184e1bdb9ac9a76a23.
/// Main posts Timer/Tick with .5f; each delivery toggles once, subtracts .5f,
/// then posts the next .5f tick. It never catches up missing timer deliveries.
/// This typed owner consumes the installed router clock; Window owns painting.
/// </summary>
public sealed class SourceTutorialFlash111
{
    public const uint TickMilliseconds=500;
    public sealed record Request(string SessionId,int RuleIndex,string ClassName,
        string Panel,string? Icon,bool Timed,float Duration,bool Start);
    public sealed record State(int Version,uint ClockWord,uint NextTickWord,bool Initialized,
        Request? Operation,bool FlashValue,bool PaintVisible,float Remaining,long Ticks,long Accepted,long Busy);
    private uint clockWord,nextTickWord;
    private bool initialized,flashValue=true,paintVisible;
    private float remaining;
    private Request? operation;
    private long ticks,accepted,busy;

    public bool Active=>operation is not null;
    public bool PaintVisible=>paintVisible&&Active;
    public Request? Operation=>operation;
    public static bool HasConcreteTarget(Request request)=>request.ClassName switch
    {
        "FlashHUDPanelRule"=>request.Icon is null&&request.Panel is
            "panel-speed-time-display" or "panel-cabin-controls" or "driver-main-menu",
        "FlashHUDIcon"=>request.Panel=="driver-main-menu"&&DriverMenuIcon(request.Icon)>=0||
            (request.Panel,request.Icon) is ("panel-camera-controls","chase_View") or ("panel-camera-controls","free_roaming_View"),
        _=>false
    };
    internal static int DriverMenuIcon(string? item)=>item switch
    {
        "exit"=>0,"pause"=>1,"save"=>2,"performance"=>3,"metric-imp"=>4,"find"=>5,"help"=>6,_=>-1
    };
    public SourceTutorialFlash111(uint clock=0){Initialize(clock);}
    private void Initialize(uint clock)
    {clockWord=clock&NativePostedMessages.TimeMask;nextTickWord=unchecked(clockWord+TickMilliseconds)&NativePostedMessages.TimeMask;initialized=true;}
    public State Capture()=>new(1,clockWord,nextTickWord,initialized,operation,flashValue,paintVisible,remaining,ticks,accepted,busy);
    public static SourceTutorialFlash111 Prepare(State? saved)
    {
        if(saved is null)return new(); // Older presentation/1 saves have no flash owner.
        if(saved.Version!=1||(saved.ClockWord&~NativePostedMessages.TimeMask)!=0||(saved.NextTickWord&~NativePostedMessages.TimeMask)!=0||
            !saved.Initialized||!float.IsFinite(saved.Remaining)||saved.Ticks<0||saved.Accepted<0||saved.Busy<0||
            saved.Operation is null&&(saved.PaintVisible||saved.Remaining!=0)||saved.Operation is{}request&&
            (string.IsNullOrWhiteSpace(request.SessionId)||request.RuleIndex<0||request.ClassName is not("FlashHUDPanelRule" or "FlashHUDIcon")||
             string.IsNullOrWhiteSpace(request.Panel)||request.ClassName=="FlashHUDIcon"&&string.IsNullOrWhiteSpace(request.Icon)||
             request.ClassName=="FlashHUDPanelRule"&&request.Icon is not null||!HasConcreteTarget(request)||
             !float.IsFinite(request.Duration)||request.Duration<0||!request.Start||saved.Remaining>request.Duration||
             saved.Remaining<-.5f||!request.Timed&&saved.Remaining!=0))
            throw new InvalidDataException("Invalid original tutorial flash checkpoint.");
        return new(){clockWord=saved.ClockWord,nextTickWord=saved.NextTickWord,initialized=saved.Initialized,
            operation=saved.Operation,flashValue=saved.FlashValue,paintVisible=saved.PaintVisible,
            remaining=saved.Remaining,ticks=saved.Ticks,accepted=saved.Accepted,busy=saved.Busy};
    }
    public void Advance(uint actualPostedClockWord)
    {
        actualPostedClockWord&=NativePostedMessages.TimeMask;
        if(!initialized)Initialize(actualPostedClockWord);
        clockWord=actualPostedClockWord;
        // NativePostedMessages.PromoteDue also compares due <= current. Keep
        // that original clock-word policy, including its wrap boundary.
        if(nextTickWord>clockWord)return;
        ticks++;nextTickWord=unchecked(clockWord+TickMilliseconds)&NativePostedMessages.TimeMask;
        if(operation is not{}request)return;
        if(!request.Timed||remaining>0)
        {
            // HandleFlashingPanel/HighlightButtonBarElement uses FlashValue;
            // Browser icon SetElementProperty("value") uses !FlashValue.
            paintVisible=request.Icon is null||request.Panel=="driver-main-menu"?flashValue:!flashValue;
            flashValue=!flashValue;if(request.Timed)remaining-=.5f;
        }
        else Reset();
    }
    public bool Apply(Request request)
    {
        if(!request.Start)
        {
            if(operation is null)return false;
            if(operation.Panel!=request.Panel||operation.Icon!=request.Icon)return false;
            Reset();return true;
        }
        if(operation is not null){busy++;return false;} // Original LibraryCall returns false while busy.
        operation=request;remaining=request.Duration;flashValue=true;paintVisible=false;accepted++;return true;
    }
    private void Reset(){operation=null;remaining=0;flashValue=true;paintVisible=false;}

    /// <summary>Actual FlashHUD*.Pause property flow. The icon names come from
    /// the original rule asset string table, never a guessed numeric mapping.
    /// The rules SetComplete(true) after LibraryCall; duration belongs to this
    /// owner and does not become a rule wait or a fabricated command result.</summary>
    public static Request? Decode(CompiledSessionEffectRequest83 request,JsonElement originalStrings)
    {
        if(request.Kind!=CompiledSessionEffectKind83.Flash||request.ClassName is not("FlashHUDIcon" or "FlashHUDPanelRule"))
            throw new InvalidDataException("Not an original tutorial flash request.");
        var p=request.Properties;
        int mode=checked((int)CompiledSessionProperties83.Number(p,"radiobuttongrouphandler.currentselection",-1));
        if(mode is not (0 or 1))return null;
        string key=mode==0?"time/item/":"onoff/item/";
        var explicitGroups=CompiledSessionProperties83.Find(p,"checklistgrouphandler.subhandlers");
        var selected=(explicitGroups is { } group?CompiledSessionProperties83.Find(group,key):null)
            ??CompiledSessionProperties83.Find(p,key);
        if(selected is not { } item)return null;
        int index=checked((int)CompiledSessionProperties83.Number(item,"enumeratedpropertyhandler.itemindex",-1));
        var items=CompiledSessionProperties83.Find(item,"enumeratedpropertyhandler.itemslist");
        if(index<0||items is not { ValueKind:JsonValueKind.Object } panels||
            !panels.TryGetProperty(index.ToString(CultureInfo.InvariantCulture),out var panelValue))return null;
        string panel=CompiledSessionProperties83.Scalar(panelValue);
        if(string.IsNullOrEmpty(panel))return null;
        string? icon=null;
        bool icons=request.ClassName=="FlashHUDIcon";
        if(icons)
        {
            int sub=checked((int)CompiledSessionProperties83.Number(item,"enumeratedmultipropertyhandler.subitemindex",-1));
            if(sub<0||!originalStrings.TryGetProperty(panel+"-item"+sub.ToString(CultureInfo.InvariantCulture),out var value))
                return null;
            icon=value.GetString();
            if(string.IsNullOrEmpty(icon))return null;
        }
        string durationKey=icons?"flashhudicontimehandler.duration":"flashhudpanelrule.duration";
        float duration=mode==0?checked((float)CompiledSessionProperties83.Number(item,durationKey)):0;
        if(!float.IsFinite(duration)||duration<0)throw new InvalidDataException("Invalid source flash duration.");
        bool start=mode==0||CompiledSessionProperties83.Flag(item,icons?"flashhudiconrule.startstop":"flashhudpanelonoffhandler.startstop");
        return new(request.SessionId,request.RuleIndex,request.ClassName,panel,icon,mode==0,duration,start);
    }
}
